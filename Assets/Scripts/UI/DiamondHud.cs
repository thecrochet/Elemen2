using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The diamond counter of the HUD: 3 small diamonds under the Core Chip (top left).
//
//   Lit slots = the diamonds of this level you already own + the new ones you carry in this run.
//   Example: 1 owned, you take a new one -> 2 lit slots.
//
//   - Taking again a diamond you already own changes nothing (it is never counted twice).
//   - If you die before a checkpoint, the new diamond goes back in the level and its slot turns off again.
//   - Hidden at the finish (the End Card shows its own diamonds) and in scenes with no diamonds (the tutorial).
//
// This script only SHOWS things. Taking and saving a diamond stays in Diamond.cs.
// Built for you by Elemento > UI > Build Diamond Counter.
// It makes no garbage: the diamonds are searched once, when the level starts.
public class DiamondHud : MonoBehaviour
{
    [Header("Parts (filled by the builder)")]
    public CanvasGroup Group;

    [Tooltip("The slots, left to right. They are scaled for the pop.")]
    public RectTransform[] Slots = new RectTransform[3];

    [Tooltip("The thin contour of each slot (always visible).")]
    public Image[] Outlines = new Image[3];

    [Tooltip("The full centre of each slot (visible only when the slot is lit).")]
    public Image[] Fills = new Image[3];

    [Tooltip("The optional speedrun timer that sits under the chip. When it is shown, the counter moves below it.")]
    public NeonTimer SpeedrunTimer;

    [Header("Place (pixels, from the top left corner of the screen)")]
    [Tooltip("Where the counter is when the speedrun timer is hidden. Move it HERE, not with the Rect Transform.")]
    public Vector2 Position = new Vector2(90f, -180f);

    [Tooltip("Where the counter is when the speedrun timer is shown.")]
    public Vector2 PositionWithTimer = new Vector2(90f, -214f);

    [Tooltip("Distance between two diamonds.")]
    [Min(0f)] public float Spacing = 34f;

    [Header("Look")]
    public Color LitColor = new Color(0.35f, 0.95f, 1f, 1f);

    [Tooltip("The contour of a diamond you do not have yet.")]
    public Color EmptyColor = new Color(0.35f, 0.95f, 1f, 0.25f);

    [Tooltip("A new diamond starts in this color, then settles to Lit Color (not used when Flashes is OFF in the options).")]
    public Color PopColor = Color.white;

    [Range(0f, 1f)] public float Opacity = 0.9f;

    [Header("Feel")]
    [Tooltip("Size of the slot when a new diamond lands in it (1 = no pop).")]
    [Min(1f)] public float PopScale = 1.6f;

    [Tooltip("Seconds the pop takes to settle.")]
    [Min(0.01f)] public float PopTime = 0.35f;

    [Tooltip("Seconds a slot takes to turn off after a death.")]
    [Min(0.01f)] public float LoseTime = 0.2f;

    // ------------------------------------------------------------------
    // PRIVATE VARIABLES
    // ------------------------------------------------------------------
    private Diamond[] _diamonds;
    private bool[] _owned;          // already saved when the level started
    private float[] _lit;           // what each slot shows: 0 = empty, 1 = lit
    private float[] _pop;           // 1 = just landed, 0 = settled
    private int _slotCount;         // how many slots this level uses
    private int _count = -1;        // how many are lit
    private bool _animating;
    private bool _softFlashes;      // Flashes OFF in the options
    private RectTransform _rect;

    private void Start()
    {
        _rect = (RectTransform)transform;
        _lit = new float[Slots.Length];
        _pop = new float[Slots.Length];

        // every diamond of the level, and the ones already owned BEFORE this run
        string scene = SceneManager.GetActiveScene().name;
        _diamonds = FindObjectsByType<Diamond>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _owned = new bool[_diamonds.Length];

        for (int i = 0; i < _diamonds.Length; i++)
            _owned[i] = Diamond.IsCollected(scene, _diamonds[i].Id);

        // more diamonds than slots (the hub, later): this small counter can't show them, so it stays hidden
        _slotCount = _diamonds.Length <= Slots.Length ? _diamonds.Length : 0;

        for (int i = 0; i < Slots.Length; i++)
        {
            if (Slots[i] == null) continue;

            Slots[i].gameObject.SetActive(i < _slotCount);
            Slots[i].anchoredPosition = new Vector2((i - (_slotCount - 1) * 0.5f) * Spacing, 0f);
        }

        // the ones you already own are lit at once, without a pop
        _count = CountNow();
        for (int i = 0; i < _slotCount; i++)
            _lit[i] = i < _count ? 1f : 0f;

        Draw();
    }

    private void Update()
    {
        LevelManager level = LevelManager.Instance;
        bool visible = _slotCount > 0 && (level == null || !level.IsFinished);

        if (Group != null) Group.alpha = visible ? Opacity : 0f;
        if (!visible) return;

        // make room for the speedrun timer when the player shows it
        bool timerShown = SpeedrunTimer != null && SpeedrunTimer.isActiveAndEnabled
            && SpeedrunTimer.Group != null && SpeedrunTimer.Group.alpha > 0f;
        Vector2 place = timerShown ? PositionWithTimer : Position;
        if (_rect.anchoredPosition != place) _rect.anchoredPosition = place;

        int count = CountNow();

        if (count != _count)
        {
            _softFlashes = !GameSettings.Flashes;

            // only the new ones pop (a death goes the other way: the slots just fade)
            for (int i = _count; i < count && i < _slotCount; i++)
                _pop[i] = 1f;

            _count = count;
            _animating = true;
        }

        if (_animating) Animate();
    }

    // owned before this run, or carried right now. Each diamond counts once.
    private int CountNow()
    {
        int count = 0;

        for (int i = 0; i < _diamonds.Length; i++)
        {
            if (_owned[i] || (_diamonds[i] != null && _diamonds[i].IsHeld))
                count++;
        }

        return count;
    }

    private void Animate()
    {
        float dt = Time.unscaledDeltaTime;
        _animating = false;

        for (int i = 0; i < _slotCount; i++)
        {
            bool on = i < _count;

            // lights up at once, turns off softly
            _lit[i] = on ? 1f : Mathf.MoveTowards(_lit[i], 0f, dt / LoseTime);
            _pop[i] = on ? Mathf.MoveTowards(_pop[i], 0f, dt / PopTime) : 0f;

            if (_pop[i] > 0f || (!on && _lit[i] > 0f)) _animating = true;
        }

        Draw();
    }

    private void Draw()
    {
        for (int i = 0; i < _slotCount; i++)
        {
            float pop = _pop[i] * _pop[i];
            Color lit = _softFlashes ? LitColor : Color.Lerp(LitColor, PopColor, pop);

            if (Slots[i] != null) Slots[i].localScale = Vector3.one * (1f + (PopScale - 1f) * pop);
            if (Outlines[i] != null) Outlines[i].color = Color.Lerp(EmptyColor, lit, _lit[i]);

            if (Fills[i] != null)
            {
                lit.a *= _lit[i];
                Fills[i].color = lit;
            }
        }
    }
}
