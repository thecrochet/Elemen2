using UnityEngine;

// Everything one power's card shows: texts, status lines, control hint and its diagram rig.
// One asset per power (Create > Elemento > Power Card Data). The Power Card in the scene lists them.
//
// The LEFT diagram is a small prefab (a "rig": ball, prop, arcs, ring, crosshair) filmed by its own camera.
// Each power gets its own rig, because each power moves differently (wall jump, dash, ground pound...).
// To make a new one: duplicate Rig_IonSurge, move the arcs/props, drag it in "Diagram Rig" below.
[CreateAssetMenu(menuName = "Elemento/Power Card Data", fileName = "PowerCard_New")]
public class PowerCardData : ScriptableObject
{
    [System.Serializable]
    public struct StatusLine
    {
        [Tooltip("Left text, all caps (SURFACE ADHESION)")]
        public string Label;

        [Tooltip("Text in the small pill on the right (ON, STABLE...). Empty = no pill")]
        public string Badge;

        [Tooltip("Shows this line in the warning colour (yellow) instead of cyan")]
        public bool Warning;
    }

    public enum HintKey { None, Move, Jump, Dash, GroundPound, GravityFlip, Glide }

    // One piece of the bottom hint: an optional key box, then a word.
    // HOLD [→] + [A] JUMP ON WALL  =  (None, "HOLD") (Move, "+") (Jump, "JUMP ON WALL")
    [System.Serializable]
    public struct HintPart
    {
        [Tooltip("The key shown in a square. None = only the word")]
        public HintKey Key;

        [Tooltip("Text in the square on keyboard. Empty = read from the player's Input Action (Move always needs one)")]
        public string KeyboardText;

        [Tooltip("Text in the square on gamepad. Empty = read from the player's Input Action (A, B, X, Y)")]
        public string GamepadText;

        [Tooltip("The word after the square")]
        public string Word;
    }

    [Header("Which power")]
    [Tooltip("The gate element that opens this card. None = the Base gate of the tutorial (wall jump)")]
    public PowerUpType Element = PowerUpType.None;

    [Header("Header")]
    public string Title = "ION SURGE";
    public string Subtitle = "// NEW POWER";
    public string LabCode = "LAB // ARCADE_02";
    public string FileCode = "FILE: PW-01 / UNSTABLE";
    public string FigureLabel = "FIG.01 — POWER DIAGRAM";

    [Tooltip("The title's look for this power (bevel + glow colour). Empty = the Power Card's own Title Material")]
    public Material TitleMaterial;

    [Header("Left: diagram")]
    [Tooltip("The rig prefab filmed on the left. Empty = the left side stays empty")]
    public PowerDiagramRig DiagramRig;

    [Header("Right: data / status")]
    public string StatusTitle = "DATA // STATUS";
    public string ChargeLabel = "NEUTRON CHARGE";

    [Tooltip("ON = always show Fixed Charge (the tutorial Base gate = 50). OFF = worked out from the level number (LevelManager)")]
    public bool UseFixedCharge = false;

    [Range(0, 100)] public int FixedCharge = 50;

    public StatusLine[] StatusLines =
    {
        new StatusLine { Label = "E-SHELL", Badge = "UNSTABLE", Warning = true },
        new StatusLine { Label = "SURFACE ADHESION", Badge = "ON", Warning = false },
    };

    [TextArea(2, 4)] public string Note = "Maintains charge on conductive surfaces.";

    [Header("Bottom: control hint")]
    public HintPart[] Hint =
    {
        new HintPart { Key = HintKey.None, Word = "HOLD" },
        new HintPart { Key = HintKey.Move, KeyboardText = "→", GamepadText = "→", Word = "+" },
        new HintPart { Key = HintKey.Jump, Word = "JUMP ON WALL" },
    };

    [Header("Footer")]
    public string FooterLeft = "NEON ARCADE LAB — EXPERIMENTAL DIVISION";
    public string FooterRight = "© LAB SYSTEM v2.4 // STABLE";

    [Header("Colour")]
    [Tooltip("Charge %, charge bar, and the warning lines if they have no colour of their own (#FFD966 for the base electricity)")]
    public Color Accent = new Color(1f, 0.851f, 0.4f, 1f);

    [Tooltip("The right end of the charge bar (orange to yellow...). Alpha 0 = the whole bar takes the Accent")]
    public Color BarEndColour = new Color(1f, 0.851f, 0.4f, 0f);

    [Tooltip("The icon and pill of the warning lines. Alpha 0 = they take the Accent")]
    public Color WarningColour = new Color(1f, 0.851f, 0.4f, 0f);
}
