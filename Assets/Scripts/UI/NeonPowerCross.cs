using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The power reminder: 4 diamonds placed like the gamepad buttons.
//   North = Water (flip) | East = Fire (dash) | South = Air (double jump) | West = Earth (ground pound)
// Lit = ready, grey = used, small dot = not owned, corner dot = an extra held from an orb
// (Fire / Air / Water recharge orb, or the Earth charge from slamming an Orb_Earth).
// Built for you by Elemento > UI > Build Neon HUD.
public class NeonPowerCross : MonoBehaviour
{
    [System.Serializable]
    public class Slot
    {
        public PowerUpType Power;
        public RectTransform Root;
        public GameObject Diamond;     // frame + icon (hidden if the power is not owned)
        public Image Frame;
        public Image Icon;
        public Image NotOwnedDot;
        public Image BonusDot;
        public TMP_Text KeyLabel;
        public Color Color = Color.white;

        [System.NonSerialized] public int State = -1;
        [System.NonSerialized] public float Pop;
    }

    public CanvasGroup Group;
    public Slot[] Slots;

    [Header("Look")]
    [Range(0f, 1f)] public float Opacity = 0.75f;
    public Color SpentColor = new Color(0.35f, 0.4f, 0.52f, 0.7f);
    public float PopSize = 0.25f;
    public float PopTime = 0.18f;

    [Header("Key names (off by default)")]
    // Writes the button next to each diamond, and switches by itself between keyboard and gamepad
    public bool ShowKeyLabels = false;

    private CC_ELEMENTO _player;
    private bool _usingGamepad;
    private int _labelState = -1;    // 0 = hidden, 1 = keyboard, 2 = gamepad

    private void Update()
    {
        LevelManager level = LevelManager.Instance;
        _player = level != null ? level.Player : null;

        bool visible = _player != null && !level.IsFinished;
        Group.alpha = visible ? Opacity : 0f;
        if (!visible) return;

        for (int i = 0; i < Slots.Length; i++)
            Refresh(Slots[i]);

        UpdateLabels();
    }

    private void Refresh(Slot slot)
    {
        bool owned = false, ready = false, bonus = false;

        switch (slot.Power)
        {
            case PowerUpType.Fire:
                owned = _player.HasDashPower;
                ready = _player.DashReady;
                bonus = _player.DashCharges > 0;
                break;
            case PowerUpType.Air:
                owned = _player.HasDoubleJumpPower;
                ready = _player.AirJumpReady;
                bonus = _player.HasExtraAirJump;
                break;
            case PowerUpType.Water:
                owned = _player.HasFlipPower;
                ready = _player.FlipReady;
                bonus = _player.HasExtraFlip;
                break;
            case PowerUpType.Earth:
                // the ground pound is never used up; the corner dot = the Earth charge (aftershock) is held
                owned = _player.HasGroundPoundPower;
                ready = owned;
                bonus = _player.HasAftershock;
                break;
        }

        int state = !owned ? 0 : (!ready ? 1 : (bonus ? 3 : 2));

        if (state != slot.State)
        {
            // a small pop when a power comes back (not on the very first frame)
            if (slot.State >= 0 && state > slot.State)
                slot.Pop = 1f;

            slot.State = state;
            slot.Diamond.SetActive(state > 0);
            slot.NotOwnedDot.enabled = state == 0;
            slot.BonusDot.enabled = state == 3;
            slot.BonusDot.color = slot.Color;

            Color color = state >= 2 ? slot.Color : SpentColor;
            slot.Frame.color = color;
            slot.Icon.color = color;
        }

        if (slot.Pop > 0f)
        {
            slot.Pop = Mathf.MoveTowards(slot.Pop, 0f, Time.unscaledDeltaTime / Mathf.Max(PopTime, 0.01f));
            slot.Root.localScale = Vector3.one * (1f + PopSize * slot.Pop);
        }
    }

    private void UpdateLabels()
    {
        if (ShowKeyLabels) DetectDevice();

        // the label also hides when the power is not owned, so rebuild the number from both
        int wanted = !ShowKeyLabels ? 0 : (_usingGamepad ? 2 : 1);

        if (wanted != _labelState)
        {
            _labelState = wanted;

            for (int i = 0; i < Slots.Length; i++)
                if (wanted != 0)
                    Slots[i].KeyLabel.text = KeyName(ActionOf(Slots[i].Power), wanted == 2 ? "<Gamepad>" : "<Keyboard>");
        }

        for (int i = 0; i < Slots.Length; i++)
            Slots[i].KeyLabel.enabled = wanted != 0 && Slots[i].State > 0;
    }

    private void DetectDevice()
    {
        Gamepad pad = Gamepad.current;

        if (pad != null && (pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.buttonWest.isPressed
            || pad.buttonNorth.isPressed || pad.leftStick.ReadValue().sqrMagnitude > 0.25f
            || pad.dpad.ReadValue().sqrMagnitude > 0.25f))
            _usingGamepad = true;
        else if (Keyboard.current != null && Keyboard.current.anyKey.isPressed)
            _usingGamepad = false;
    }

    private InputActionReference ActionOf(PowerUpType power)
    {
        switch (power)
        {
            case PowerUpType.Fire: return _player.DashAction;
            case PowerUpType.Air: return _player.JumpAction;
            case PowerUpType.Water: return _player.GravityFlipAction;
            default: return _player.GroundPoundAction;
        }
    }

    // reads the real binding, so a rebind in the Input Actions asset shows up by itself
    private static string KeyName(InputActionReference reference, string device)
    {
        if (reference == null) return "";

        foreach (InputBinding binding in reference.action.bindings)
        {
            if (binding.effectivePath != null && binding.effectivePath.StartsWith(device))
                return InputControlPath.ToHumanReadableString(binding.effectivePath,
                    InputControlPath.HumanReadableStringOptions.OmitDevice);
        }

        return "";
    }
}
