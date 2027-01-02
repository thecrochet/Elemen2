using UnityEngine;

// The cross of the help items, in the lower left corner (the mirror of the power cross).
//   Left = shield | Down = checkpoint | Right = reboot | Up = kept free for a later item
// Invisible where the items are not allowed, and as long as the player owns none.
public class HelpItemsHud : MonoBehaviour
{
    public HelpItems Items;
    public CanvasGroup Group;
    public HelpItemGraphic[] Slots;

    [Header("Look")]
    [Range(0f, 1f)] public float Opacity = 0.75f;

    [Tooltip("Side to side shake when an item is refused, in pixels.")]
    public float ShakeSize = 6f;
    public float ShakeTime = 0.25f;

    private HelpItem _shaking;
    private float _shake;           // seconds left
    private Vector2[] _places;

    private void Awake()
    {
        _places = new Vector2[Slots.Length];
        for (int i = 0; i < Slots.Length; i++)
            _places[i] = Slots[i].rectTransform.anchoredPosition;

        Group.alpha = 0f;
    }

    private void OnEnable()
    {
        Items.Denied += OnDenied;
    }

    private void OnDisable()
    {
        Items.Denied -= OnDenied;
    }

    private void OnDenied(HelpItem item)
    {
        _shaking = item;
        _shake = ShakeTime;
    }

    private void Update()
    {
        LevelManager level = LevelManager.Instance;
        bool visible = Items.IsAllowed && level != null && !level.IsFinished && OwnsOne();

        Group.alpha = visible ? Opacity : 0f;
        if (!visible) return;

        if (_shake > 0f) _shake = Mathf.Max(0f, _shake - Time.unscaledDeltaTime);

        for (int i = 0; i < Slots.Length; i++)
        {
            HelpItemGraphic slot = Slots[i];
            slot.Show(Items.StateOf(slot.Item), Items.HoldProgress(slot.Item));

            float offset = _shake > 0f && slot.Item == _shaking
                ? Mathf.Sin(_shake * 60f) * ShakeSize * (_shake / Mathf.Max(ShakeTime, 0.01f)) : 0f;

            slot.rectTransform.anchoredPosition = _places[i] + new Vector2(offset, 0f);
        }
    }

    private bool OwnsOne()
    {
        for (int i = 0; i < Slots.Length; i++)
            if (Items.Owns(Slots[i].Item)) return true;

        return false;
    }
}
