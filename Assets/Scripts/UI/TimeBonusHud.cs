using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

// The HUD answer to a Time Orb. It listens to LevelManager.TimeBonusGained and plays, in order:
//   1) a small ring flies from the orb (on screen) into the Core Chip          (Fly To Hud, optional)
//   2) the Core Chip swells a little and glows in the orb's color (CoreChipTriangle.BonusPulse;
//      the old NeonStarCore is still supported when Chip Core is empty)
//   3) a small "+0.5" (or "-0.5" for a malus) rises and fades next to the core (Show Popup, optional)
//   4) the old text timer flashes too, if you still use it                     (Timer Text To Flash, optional)
// Every color comes from the orb (its "Hud Color"), so variants need no HUD change.
// Two orbs taken close together add up in the popup ("+1.0").
//
// Built for you by Elemento > UI > Add Time Orb HUD FX (after Build Neon HUD).
// It makes no garbage per frame: the flying rings are created once and reused.
public class TimeBonusHud : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("The Core Chip triangle of the HUD. The rings fly into it and it pulses when they land. " +
             "When it is set, the old Star Core below is ignored.")]
    public CoreChipTriangle ChipCore;

    [Tooltip("OLD golden StarCore, only used when Chip Core is empty.")]
    public NeonStarCore StarCore;

    [Header("Flying ring")]
    [Tooltip("Off = no flight: the core pulses and the popup shows right away.")]
    public bool FlyToHud = true;

    [Tooltip("The ring images reused for the flight (3 is enough, filled by the builder).")]
    public Image[] Flyers;

    [Tooltip("Seconds from the orb to the core.")]
    [Min(0.05f)] public float FlyTime = 0.45f;

    [Tooltip("Size of the ring when it leaves the orb, then when it lands (pixels of the reference resolution).")]
    public float FlyerStartSize = 44f;
    public float FlyerEndSize = 20f;

    [Tooltip("Degrees per second the ring spins while flying.")]
    public float FlyerSpin = -540f;

    [Header("Popup")]
    [Tooltip("Off = no '+0.5' text, only the glow (keeps the HUD sleek).")]
    public bool ShowPopup = true;

    public TMP_Text Popup;

    [Tooltip("Seconds the popup stays (it fades out over this time).")]
    [Min(0.05f)] public float PopupTime = 0.8f;

    [Tooltip("How far it rises while fading (pixels).")]
    public float PopupRise = 18f;

    [Header("Old text timer (optional)")]
    [Tooltip("The '0:29.59' text, if your level still shows it. It flashes in the orb's color for a moment, then goes back to its own color.")]
    public TMP_Text TimerTextToFlash;
    [Min(0.01f)] public float TimerFlashTime = 0.35f;

    // ------------------------------------------------------------------
    // PRIVATE VARIABLES
    // ------------------------------------------------------------------
    private RectTransform _rect;
    private Camera _uiCamera;            // null for a Screen Space Overlay canvas
    private Camera _worldCamera;

    private float[] _flyT;               // -1 = this ring is free
    private float[] _flySeconds;         // the bonus each ring carries (shown when it lands)
    private Color[] _flyColor;           // the color of the orb it came from
    private Vector2[] _flyStart;

    private float _popupT = -1f;
    private float _popupAmount;
    private float _shownAmount = -1f;
    private string _popupText = "";
    private Vector2 _popupBase;

    private float _timerFlash;
    private Color _timerBaseColor;
    private Color _timerFlashColor;

    private void Awake()
    {
        _rect = (RectTransform)transform;

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas != null)
        {
            Canvas root = canvas.rootCanvas;
            _uiCamera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
        }

        int count = Flyers != null ? Flyers.Length : 0;
        _flyT = new float[count];
        _flySeconds = new float[count];
        _flyColor = new Color[count];
        _flyStart = new Vector2[count];

        for (int i = 0; i < count; i++)
        {
            _flyT[i] = -1f;
            if (Flyers[i] != null) Flyers[i].enabled = false;
        }

        if (Popup != null)
        {
            _popupBase = Popup.rectTransform.anchoredPosition;
            Popup.enabled = false;
        }

        if (TimerTextToFlash != null)
            _timerBaseColor = TimerTextToFlash.color;

        // the new Core Chip wins; the old StarCore is only a fallback
        if (ChipCore != null) _target = ChipCore.transform;
        else if (StarCore != null) _target = StarCore.transform;
        else Debug.LogWarning("TimeBonusHud: Chip Core is empty, the rings have nowhere to fly (the popup still works).", this);
    }

    private Transform _target;

    private void OnEnable()
    {
        LevelManager.TimeBonusGained += OnTimeBonus;
    }

    private void OnDisable()
    {
        LevelManager.TimeBonusGained -= OnTimeBonus;
    }

    private void OnTimeBonus(float seconds, Vector3 worldPosition, Color color)
    {
        color.a = 1f;

        if (!FlyToHud || _target == null || !TryWorldToLocal(worldPosition, out Vector2 start))
        {
            Land(seconds, color);
            return;
        }

        int slot = FreeFlyer();

        if (slot < 0)
        {
            Land(seconds, color);
            return;
        }

        _flyT[slot] = 0f;
        _flySeconds[slot] = seconds;
        _flyColor[slot] = color;
        _flyStart[slot] = start;

        Image flyer = Flyers[slot];
        flyer.color = color;
        flyer.rectTransform.anchoredPosition = start;
        flyer.rectTransform.sizeDelta = new Vector2(FlyerStartSize, FlyerStartSize);
        flyer.enabled = true;
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        UpdateFlyers(dt);
        UpdatePopup(dt);

        if (_timerFlash > 0f && TimerTextToFlash != null)
        {
            _timerFlash = Mathf.MoveTowards(_timerFlash, 0f, dt / TimerFlashTime);
            TimerTextToFlash.color = Color.Lerp(_timerBaseColor, _timerFlashColor, _timerFlash);
        }
    }

    private void UpdateFlyers(float dt)
    {
        if (_flyT.Length == 0) return;

        Vector2 target = Vector2.zero;
        bool hasTarget = _target != null && TryUiToLocal(_target.position, out target);

        for (int i = 0; i < _flyT.Length; i++)
        {
            if (_flyT[i] < 0f) continue;

            _flyT[i] += dt / FlyTime;
            Image flyer = Flyers[i];

            if (_flyT[i] >= 1f || !hasTarget)
            {
                _flyT[i] = -1f;
                flyer.enabled = false;
                Land(_flySeconds[i], _flyColor[i]);
                continue;
            }

            // slow start, fast arrival: the ring gets "sucked" into the core
            float t = _flyT[i];
            float ease = t * t * (3f - 2f * t);
            ease = ease * ease;

            // a light curve upward, so it doesn't look like a straight laser line
            Vector2 position = Vector2.LerpUnclamped(_flyStart[i], target, ease);
            position.y += Mathf.Sin(t * Mathf.PI) * 40f;

            RectTransform rect = flyer.rectTransform;
            rect.anchoredPosition = position;

            float size = Mathf.Lerp(FlyerStartSize, FlyerEndSize, ease);
            rect.sizeDelta = new Vector2(size, size);
            rect.localRotation = Quaternion.Euler(0f, 0f, FlyerSpin * t * FlyTime);
        }
    }

    private void UpdatePopup(float dt)
    {
        if (_popupT < 0f || Popup == null) return;

        _popupT += dt / PopupTime;

        if (_popupT >= 1f)
        {
            _popupT = -1f;
            _popupAmount = 0f;
            Popup.enabled = false;
            return;
        }

        // holds for a moment, then fades
        float alpha = _popupT < 0.4f ? 1f : 1f - (_popupT - 0.4f) / 0.6f;
        Color color = Popup.color;
        color.a = alpha;
        Popup.color = color;
        Popup.rectTransform.anchoredPosition = _popupBase + new Vector2(0f, PopupRise * _popupT);
    }

    // a ring reached the core (or there was no flight)
    private void Land(float seconds, Color color)
    {
        if (ChipCore != null)
            ChipCore.BonusPulse(color);
        else if (StarCore != null)
            StarCore.BonusPulse(color);

        if (TimerTextToFlash != null && TimerTextToFlash.isActiveAndEnabled)
        {
            _timerFlashColor = color;
            _timerFlash = 1f;
        }

        if (!ShowPopup || Popup == null) return;

        // a second orb while the popup is still up adds to it (a bonus and a malus cancel out)
        _popupAmount = _popupT >= 0f ? _popupAmount + seconds : seconds;
        _popupT = 0f;

        // the text only changes when the amount changes (one small string per pickup, never per frame)
        if (!Mathf.Approximately(_popupAmount, _shownAmount))
        {
            _shownAmount = _popupAmount;
            string sign = _popupAmount >= 0f ? "+" : "-";
            _popupText = sign + Mathf.Abs(_popupAmount).ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture);
        }

        Popup.text = _popupText;
        Popup.color = color;    // UpdatePopup fades its alpha from here
        Popup.enabled = true;
    }

    private int FreeFlyer()
    {
        for (int i = 0; i < _flyT.Length; i++)
        {
            if (_flyT[i] < 0f && Flyers[i] != null)
                return i;
        }

        return -1;
    }

    // a point in the level -> a position inside this full-screen rect
    private bool TryWorldToLocal(Vector3 world, out Vector2 local)
    {
        local = Vector2.zero;

        if (_worldCamera == null)
            _worldCamera = Camera.main;

        if (_worldCamera == null) return false;

        Vector3 screen = _worldCamera.WorldToScreenPoint(world);
        if (screen.z < 0f) return false;

        return RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, screen, _uiCamera, out local);
    }

    // a UI element (the core) -> a position inside this full-screen rect
    private bool TryUiToLocal(Vector3 uiWorld, out Vector2 local)
    {
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(_uiCamera, uiWorld);
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, screen, _uiCamera, out local);
    }

#if UNITY_EDITOR
    // ------------------------------------------------------------------
    // MENU: Elemento > UI > Add Time Orb HUD FX
    // ------------------------------------------------------------------
    private const string RingSpritePath = "Assets/Art/UI/Neon/HUD_Ring.png";

    [MenuItem("Elemento/UI/Add Time Orb HUD FX")]
    private static void Build()
    {
        // the Core Chip first, the old StarCore only if there is no Core Chip
        CoreChipTriangle chip = Object.FindFirstObjectByType<CoreChipTriangle>();
        NeonStarCore core = chip == null ? Object.FindFirstObjectByType<NeonStarCore>() : null;
        Transform coreTransform = chip != null ? chip.transform : core != null ? core.transform : null;

        if (coreTransform == null)
        {
            EditorUtility.DisplayDialog("Time Orb HUD FX", "No Core Chip (CoreChipTriangle) in the open scene. Run Elemento > UI > Build Core Chip first.", "OK");
            return;
        }

        Transform parent = coreTransform.parent;

        if (parent.Find("TimeBonusFX") != null)
        {
            EditorUtility.DisplayDialog("Time Orb HUD FX", "TimeBonusFX is already here. Delete it first to rebuild.", "OK");
            return;
        }

        LevelHUD hud = Object.FindFirstObjectByType<LevelHUD>();
        bool flashTimer = hud != null && hud.TimerText != null && hud.TimerText.gameObject.activeInHierarchy;

        bool ok = EditorUtility.DisplayDialog("Add Time Orb HUD FX",
            "This will add, next to the StarCore (" + parent.name + "):\n\n" +
            "- TimeBonusFX: a full-screen, click-through layer (its own Canvas) with the TimeBonusHud script.\n" +
            "- Flyer0..2: three small gold rings (the HUD_Ring sprite), hidden until an orb is taken.\n" +
            "- Popup: a small '+0.5' text just right of the StarCore, hidden until a ring lands.\n" +
            (flashTimer ? "- It also links your text timer, so it flashes in the orb's color for a moment.\n" : "") +
            "\nThe StarCore itself is not moved or changed (its new 'Time bonus' settings are on NeonStarCore).\n" +
            "Ctrl+Z undoes it.",
            "Add", "Cancel");

        if (!ok) return;

        Sprite ring = AssetDatabase.LoadAssetAtPath<Sprite>(RingSpritePath);
        if (ring == null)
            Debug.LogWarning("Time Orb HUD FX: " + RingSpritePath + " not found, the flying rings will be plain squares. Drag a ring sprite into Flyer0..2.");

        RectTransform root = new GameObject("TimeBonusFX", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(parent, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.pivot = new Vector2(0.5f, 0.5f);
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        root.SetAsLastSibling();   // drawn on top of the rest of the HUD

        root.gameObject.AddComponent<Canvas>();   // its own Canvas: the moving rings don't redraw the rest of the HUD
        CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        TimeBonusHud fx = root.gameObject.AddComponent<TimeBonusHud>();
        fx.ChipCore = chip;
        fx.StarCore = core;
        fx.Flyers = new Image[3];

        for (int i = 0; i < 3; i++)
        {
            RectTransform flyerRect = new GameObject("Flyer" + i, typeof(RectTransform)).GetComponent<RectTransform>();
            flyerRect.SetParent(root, false);
            flyerRect.anchorMin = flyerRect.anchorMax = new Vector2(0.5f, 0.5f);
            flyerRect.sizeDelta = new Vector2(fx.FlyerStartSize, fx.FlyerStartSize);

            Image image = flyerRect.gameObject.AddComponent<Image>();
            image.sprite = ring;
            image.color = new Color(1f, 0.85f, 0.3f, 1f);
            image.raycastTarget = false;
            image.enabled = false;
            fx.Flyers[i] = image;
        }

        // the popup uses the same corner as the StarCore, just to its right
        RectTransform coreRect = (RectTransform)coreTransform;
        RectTransform popupRect = new GameObject("Popup", typeof(RectTransform)).GetComponent<RectTransform>();
        popupRect.SetParent(root, false);
        popupRect.anchorMin = popupRect.anchorMax = coreRect.anchorMin;
        popupRect.pivot = new Vector2(0f, 0.5f);
        popupRect.anchoredPosition = coreRect.anchoredPosition + new Vector2(coreRect.sizeDelta.x * 0.5f + 6f, 0f);
        popupRect.sizeDelta = new Vector2(110f, 36f);

        TextMeshProUGUI popup = popupRect.gameObject.AddComponent<TextMeshProUGUI>();
        popup.text = "+0.5";
        popup.fontSize = 28f;
        popup.fontStyle = FontStyles.Bold;
        popup.alignment = TextAlignmentOptions.MidlineLeft;
        popup.color = new Color(1f, 0.85f, 0.35f, 1f);
        popup.raycastTarget = false;
        popup.enabled = false;
        fx.Popup = popup;

        if (flashTimer)
            fx.TimerTextToFlash = hud.TimerText;

        Undo.RegisterCreatedObjectUndo(root.gameObject, "Time Orb HUD FX");
        PrefabUtility.RecordPrefabInstancePropertyModifications(fx);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("Time Orb HUD FX added. If LevelUI is a prefab: select it, then Overrides > Apply All, and save the scene.");
    }
#endif
}