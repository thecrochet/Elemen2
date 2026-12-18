using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The POWERS page of the cabinet menu.
//
//   LEFT  : the selected power, live (PowersStage films the real ball with its VFX amplified) and its name.
//   RIGHT : one row per power: a small icon, the name, what it does, and a percentage.
//
// What a row shows:
//   OWNED                      -> icon, name, what it does, 100%
//   owned but not in this level-> same, dimmed, "[OFFLINE IN THIS LEVEL]"
//   given by a gate (this run) -> same, "GATE" instead of a percentage
//   its world is open, not won -> [ENCRYPTED] + finished levels of that world in % (stops at 99% until you win the power)
//   its world not reached yet  -> [ENCRYPTED], no percentage, nothing given away
//   Aether                     -> always [ENCRYPTED] until it is owned
//
// "World reached" = one of its levels is finished, OR its Hub Lock is open, OR you are playing one of its levels.
//
// SETUP: GameObject > Elemento > UI > Powers Panel builds it inside the menu. Every text, color and world
// is in the Powers list below: change them here, no code needed.
public class PowersPanel : MonoBehaviour
{
    private enum State { Owned, Offline, Gate, Progress, Hidden }

    [System.Serializable]
    public class Power
    {
        [Tooltip("None = the base electricity (wall jump). Aether = the last power, not designed yet.")]
        public PowerUpType Type = PowerUpType.None;

        public string Name = "ION SURGE";

        [Tooltip("What it does, the small line under the name.")]
        public string Description = "WALL JUMP";

        [Tooltip("The element color: the thin bar and the small accents. The text stays terminal blue.")]
        public Color Accent = Color.white;

        [Tooltip("The world that leads to this power (its finished levels give the percentage). Empty = no percentage.")]
        public WorldData World;

        [Tooltip("The Id of the Hub Lock that opens this world (Fire, Earth, Air, Water). Empty = not used.")]
        public string HubLockId = "";
    }

    [System.Serializable]
    public class Row
    {
        public Button Button;
        public Image Back;
        public Image[] Frame;
        public TMP_Text Cursor;
        public RawImage Icon;
        public TMP_Text Glyph;
        public TMP_Text Name;
        public TMP_Text Description;
        public TMP_Text Percent;
        public Image BarBack;
        public Image Bar;
    }

    [Header("Powers, in list order")]
    public Power[] Powers =
    {
        new Power { Type = PowerUpType.None,   Name = "ION SURGE",     Description = "WALL JUMP",           Accent = new Color(1f, 0.85f, 0.3f) },
        new Power { Type = PowerUpType.Fire,   Name = "THERMAL BURST", Description = "DASH",                Accent = new Color(1f, 0.45f, 0.1f),  HubLockId = "Fire" },
        new Power { Type = PowerUpType.Earth,  Name = "SEISMIC DROP",  Description = "GROUND POUND",        Accent = new Color(0.8f, 0.5f, 0.25f), HubLockId = "Earth" },
        new Power { Type = PowerUpType.Air,    Name = "VORTEX LIFT",   Description = "DOUBLE JUMP + GLIDE", Accent = new Color(0.8f, 0.95f, 1f),  HubLockId = "Air" },
        new Power { Type = PowerUpType.Water,  Name = "OSMOTIC SHIFT", Description = "GRAVITY INVERSION",   Accent = new Color(0.3f, 0.85f, 1f),  HubLockId = "Water" },
        new Power { Type = PowerUpType.Aether, Name = "AETHER",        Description = "UNKNOWN",             Accent = new Color(0.6f, 0.2f, 1f) }
    };

    [Header("Locked rows")]
    public string EncryptedLabel = "[ENCRYPTED]";

    [Tooltip("The block written after the label. If the font has no such character, # is used.")]
    public string BlockCharacter = "▒";

    [Range(1, 12)] public int BlockCount = 4;

    [Tooltip("Characters the flickering icon (and the scrambled blocks) pick from.")]
    public string GlyphCharacters = "?#%&@$*/\\<>=+";

    [Tooltip("Changes per second of the scramble and the flicker. Off when FLASHING EFFECTS is off.")]
    [Min(1f)] public float ScrambleSpeed = 12f;

    [Header("Left side")]
    [Tooltip("On = the keys of the power are written under its name (small and faint).")]
    public bool ShowControls = false;

    [Tooltip("Line under the name of a world in progress. {0} = the percentage.")]
    public string DecryptingLine = "DECRYPTING {0}%";

    public string NoSignalLine = "NO SIGNAL";

    [Header("Rows look (alpha of the terminal color)")]
    [Range(0f, 1f)] public float SelectedFill = 0.10f;
    [Range(0f, 1f)] public float IdleFill = 0.03f;
    [Range(0f, 1f)] public float SelectedFrame = 0.9f;
    [Range(0f, 1f)] public float IdleFrame = 0.22f;
    [Range(0f, 1f)] public float LockedText = 0.45f;
    [Range(0f, 1f)] public float DescriptionText = 0.55f;

    [Header("Parts (filled by the builder)")]
    public PowersStage Stage;
    public RawImage Preview;
    public TMP_Text PreviewName;
    public TMP_Text PreviewInfo;
    public TMP_Text PreviewGlyph;
    public Image[] PreviewFrame;
    public Row[] Rows;

    public Button FirstRow => Rows != null && Rows.Length > 0 ? Rows[0].Button : null;

    private State[] _states;
    private int[] _percents;
    private string[] _controls;
    private int _selected = -1;
    private int _lastRow;
    private Button _back;
    private Color _text = new Color(0.35f, 0.95f, 1f, 1f);
    private float _flickerTimer;
    private char _block = '#';
    private char[] _scramble;
    private string _lockedName = "";
    private readonly char[] _oneGlyph = new char[1];
    private bool _hooked;

    // ------------------------------------------------------------------
    // CALLED BY THE CABINET MENU
    // ------------------------------------------------------------------
    public void Show(CC_ELEMENTO player, Color textColor, Color screenColor, Button back)
    {
        _text = textColor;
        _back = back;
        HookRows();

        int count = Rows != null ? Mathf.Min(Rows.Length, Powers.Length) : 0;
        _states = new State[count];
        _percents = new int[count];
        _controls = new string[count];

        // a font that cannot draw the block gets #
        TMP_FontAsset font = PreviewName != null ? PreviewName.font : null;
        char wanted = string.IsNullOrEmpty(BlockCharacter) ? '#' : BlockCharacter[0];
        _block = font != null && font.HasCharacter(wanted, true, true) ? wanted : '#';
        _lockedName = EncryptedLabel + " " + new string(_block, BlockCount);
        _scramble = _lockedName.ToCharArray();

        if (Stage != null) Stage.Open(screenColor);

        for (int i = 0; i < count; i++)
        {
            _states[i] = Read(Powers[i], player, out _percents[i]);
            _controls[i] = Controls(Powers[i].Type, player);
            FillRow(i);
        }

        // rows that do not exist in the Powers list are hidden
        for (int i = count; Rows != null && i < Rows.Length; i++)
            if (Rows[i].Button != null) Rows[i].Button.gameObject.SetActive(false);

        SetNavigation(count);

        _selected = -1;
        _lastRow = 0;
        ShowSelection(0);
    }

    public void Hide()
    {
        if (Stage != null) Stage.Close();
        _selected = -1;
    }

    // ------------------------------------------------------------------
    // STATE OF ONE POWER
    // ------------------------------------------------------------------
    private static State Read(Power power, CC_ELEMENTO player, out int percent)
    {
        percent = 0;
        bool owned, saved, gate;

        if (power.Type == PowerUpType.None)
        {
            owned = player != null ? player.OwnsElectricity() : ElectricitySave.Has();
            saved = ElectricitySave.Has();
            gate = false;   // the base look is also the default look: it is never shown as a gate
        }
        else
        {
            owned = player != null ? player.OwnsPower(power.Type) : PowerSave.Has(power.Type);
            saved = PowerSave.Has(power.Type);
            // the tutorial starts as the dark Aether ball: that is a look, not a gate
            gate = !owned && player != null && power.Type != PowerUpType.Aether && player.CurrentPower == power.Type;
        }

        if (owned) { percent = 100; return State.Owned; }
        if (saved) { percent = 100; return State.Offline; }
        if (gate) return State.Gate;

        if (WorldReached(power, out int finished))
        {
            // 99% at most: 100% means the power is yours
            percent = Mathf.Min(99, Mathf.FloorToInt(finished * 100f / Mathf.Max(1, power.World.LevelCount)));
            return State.Progress;
        }

        return State.Hidden;
    }

    private static bool WorldReached(Power power, out int finished)
    {
        finished = 0;
        if (power.World == null) return false;

        // same "finished" test as the level select terminal: a best time exists
        for (int i = 0; i < power.World.LevelCount; i++)
            if (PlayerPrefs.HasKey("BestTime_" + power.World.SceneName(i))) finished++;

        if (finished > 0) return true;

        if (!string.IsNullOrEmpty(power.HubLockId) && PlayerPrefs.GetInt("HubOpen_" + power.HubLockId, 0) == 1)
            return true;

        string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        return !string.IsNullOrEmpty(power.World.ScenePrefix) && scene.StartsWith(power.World.ScenePrefix);
    }

    private static string Controls(PowerUpType type, CC_ELEMENTO player)
    {
        if (player == null) return "";

        switch (type)
        {
            case PowerUpType.None: return CabinetMenu.KeysText("WALL JUMP", player.JumpAction);
            case PowerUpType.Fire: return CabinetMenu.KeysText("DASH", player.DashAction);
            case PowerUpType.Earth: return CabinetMenu.KeysText("POUND", player.GroundPoundAction);
            case PowerUpType.Water: return CabinetMenu.KeysText("FLIP", player.GravityFlipAction);
            case PowerUpType.Air:
                return CabinetMenu.KeysText("JUMP", player.JumpAction) + "\n" +
                       CabinetMenu.KeysText("GLIDE (HOLD)", player.GlideAction != null ? player.GlideAction : player.JumpAction);
            default: return "";
        }
    }

    private static bool Known(State state) => state != State.Progress && state != State.Hidden;

    // ------------------------------------------------------------------
    // ROWS
    // ------------------------------------------------------------------
    private void FillRow(int i)
    {
        Row row = Rows[i];
        Power power = Powers[i];
        State state = _states[i];
        bool known = Known(state);

        if (row.Button != null) row.Button.gameObject.SetActive(true);

        // icon: a photo of the ball, or a flickering glyph
        Texture icon = known && Stage != null ? Stage.GetIcon(power.Type) : null;
        if (row.Icon != null)
        {
            row.Icon.texture = icon;
            row.Icon.enabled = icon != null;
            row.Icon.color = state == State.Offline ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
        }

        if (row.Glyph != null)
        {
            row.Glyph.enabled = icon == null;
            row.Glyph.text = "?";
            row.Glyph.color = Faded(LockedText);
        }

        if (row.Name != null)
        {
            row.Name.text = known ? power.Name : _lockedName;
            row.Name.color = known && state != State.Offline ? _text : Faded(LockedText);
        }

        if (row.Description != null)
        {
            string line = known ? power.Description : "";
            if (state == State.Offline) line += "   [OFFLINE IN THIS LEVEL]";
            if (state == State.Gate) line += "   [UNTIL LEVEL END]";
            row.Description.text = line;
            row.Description.color = Faded(DescriptionText);
        }

        bool showPercent = state != State.Hidden;
        if (row.Percent != null)
        {
            row.Percent.text = state == State.Gate ? "GATE" : (showPercent ? _percents[i] + "%" : "");
            row.Percent.color = state == State.Owned || state == State.Gate ? _text : Faded(0.6f);
        }

        if (row.BarBack != null)
        {
            row.BarBack.enabled = showPercent && state != State.Gate;
            row.BarBack.color = Faded(0.12f);
        }

        if (row.Bar != null)
        {
            row.Bar.enabled = showPercent && state != State.Gate;

            // the bar is stretched from the left: its right edge sits at the percentage
            RectTransform fill = row.Bar.rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(_percents[i] / 100f, 1f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;

            Color bar = known ? power.Accent : _text;
            bar.a = state == State.Offline ? 0.4f : (known ? 1f : 0.6f);
            row.Bar.color = bar;
        }
    }

    // keyboard / pad: up and down move in the list, down from the last row goes to BACK
    private void SetNavigation(int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (Rows[i].Button == null) continue;

            UnityEngine.UI.Navigation nav = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit };
            nav.selectOnUp = i > 0 ? Rows[i - 1].Button : null;
            nav.selectOnDown = i < count - 1 ? Rows[i + 1].Button : _back;
            Rows[i].Button.navigation = nav;
        }

        UpdateBackNavigation();
    }

    private void UpdateBackNavigation()
    {
        if (_back == null || Rows == null || Rows.Length == 0) return;

        UnityEngine.UI.Navigation nav = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit };
        nav.selectOnUp = Rows[Mathf.Clamp(_lastRow, 0, Rows.Length - 1)].Button;
        _back.navigation = nav;
    }

    // the mouse selects a row by hovering it (same as the menu buttons)
    private void HookRows()
    {
        if (_hooked || Rows == null) return;
        _hooked = true;

        foreach (Row row in Rows)
        {
            if (row.Button == null) continue;

            Button button = row.Button;
            button.transition = Selectable.Transition.None;   // this script draws the highlight

            EventTrigger trigger = button.GetComponent<EventTrigger>();
            if (trigger == null) trigger = button.gameObject.AddComponent<EventTrigger>();

            EventTrigger.Entry entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            entry.callback.AddListener(_ =>
            {
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(button.gameObject);
            });
            trigger.triggers.Add(entry);
        }
    }

    // ------------------------------------------------------------------
    // SELECTION AND THE LEFT SIDE
    // ------------------------------------------------------------------
    private void Update()
    {
        if (_states == null) return;

        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        int index = RowIndex(selected);

        // on BACK the left side keeps the last row
        if (index >= 0 && index != _selected) ShowSelection(index);

        Animate();
    }

    private void ShowSelection(int index)
    {
        if (_states == null || index < 0 || index >= _states.Length) return;

        _selected = index;
        _lastRow = index;
        UpdateBackNavigation();

        for (int i = 0; i < _states.Length; i++) Highlight(i, i == index);

        Power power = Powers[index];
        State state = _states[index];
        bool known = Known(state);

        if (Preview != null)
        {
            Preview.enabled = known && Stage != null;
            if (Stage != null) Preview.texture = Stage.Preview;
        }

        if (known && Stage != null) Stage.Show(power.Type);

        if (PreviewGlyph != null)
        {
            PreviewGlyph.enabled = !known;
            PreviewGlyph.text = "?";
            PreviewGlyph.color = Faded(0.5f);
        }

        if (PreviewName != null)
        {
            PreviewName.text = known ? power.Name : EncryptedLabel;
            PreviewName.color = known ? _text : Faded(LockedText);
        }

        if (PreviewInfo != null)
        {
            string info;
            if (state == State.Progress) info = string.Format(DecryptingLine, _percents[index]);
            else if (state == State.Hidden) info = NoSignalLine;
            else info = ShowControls ? _controls[index] : "";

            PreviewInfo.text = info;
            PreviewInfo.color = Faded(DescriptionText);
        }

        if (PreviewFrame != null)
        {
            Color accent = known ? power.Accent : _text;
            accent.a = known ? 0.8f : 0.3f;
            foreach (Image corner in PreviewFrame)
                if (corner != null) corner.color = accent;
        }
    }

    private void Highlight(int i, bool on)
    {
        Row row = Rows[i];

        if (row.Back != null) row.Back.color = Faded(on ? SelectedFill : IdleFill);

        if (row.Frame != null)
            foreach (Image line in row.Frame)
                if (line != null) line.color = Faded(on ? SelectedFrame : IdleFrame);

        if (row.Cursor != null)
        {
            row.Cursor.enabled = on;
            row.Cursor.color = _text;
        }

        // a locked row that was scrambling goes back to its calm text
        if (!on && !Known(_states[i]) && row.Name != null) row.Name.text = _lockedName;
    }

    // the glyphs flicker, the selected [ENCRYPTED] blocks scramble
    private void Animate()
    {
        if (!GameSettings.Flashes || string.IsNullOrEmpty(GlyphCharacters)) return;

        _flickerTimer -= Time.unscaledDeltaTime;
        if (_flickerTimer > 0f) return;
        _flickerTimer = 1f / ScrambleSpeed;

        for (int i = 0; i < _states.Length; i++)
        {
            if (Known(_states[i])) continue;

            Row row = Rows[i];
            if (row.Glyph != null && row.Glyph.enabled)
            {
                _oneGlyph[0] = RandomGlyph();
                row.Glyph.SetCharArray(_oneGlyph);
                row.Glyph.alpha = Random.Range(0.25f, 0.7f);
            }

            // only the selected row scrambles: the others stay calm (Highlight puts them back)
            if (i == _selected && row.Name != null && _scramble != null)
            {
                int start = EncryptedLabel.Length + 1;
                for (int c = start; c < _scramble.Length; c++)
                    _scramble[c] = Random.value < 0.5f ? _block : RandomGlyph();

                row.Name.SetCharArray(_scramble);
            }
        }

        if (_selected >= 0 && !Known(_states[_selected]) && PreviewGlyph != null)
        {
            _oneGlyph[0] = RandomGlyph();
            PreviewGlyph.SetCharArray(_oneGlyph);
            PreviewGlyph.alpha = Random.Range(0.2f, 0.6f);
        }
    }

    private char RandomGlyph()
    {
        return GlyphCharacters[Random.Range(0, GlyphCharacters.Length)];
    }

    private int RowIndex(GameObject go)
    {
        if (go == null || Rows == null || _states == null) return -1;

        for (int i = 0; i < _states.Length; i++)
            if (Rows[i].Button != null && Rows[i].Button.gameObject == go) return i;

        return -1;
    }

    private Color Faded(float alpha)
    {
        Color color = _text;
        color.a = alpha;
        return color;
    }
}
