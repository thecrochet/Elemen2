using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.XInput;

// The stick sensitivity chosen by the player, saved on this computer, ONE VALUE PER KIND OF PAD.
// So a PlayStation pad can stay on 8 while the Xbox pad stays on 5.
// Not a component: nothing to place in a scene. StickSensitivityRow (menu) writes it, StickSensitivity (player) reads it.
public static class StickSettings
{
    public const int Min = 1;
    public const int Max = 10;
    public const int Normal = 5;   // 5 = exactly the Inspector value of CC_ELEMENTO

    public enum PadKind { PlayStation, Xbox, Other }

    private static readonly string[] Keys = { "Opt_Stick_PlayStation", "Opt_Stick_Xbox", "Opt_Stick_Other" };
    private static readonly string[] Names = { "PS", "XBOX", "PAD" };

    // kept in memory, so the player script never reads PlayerPrefs during the game (0 = not read yet)
    private static readonly int[] Cache = new int[3];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        for (int i = 0; i < Cache.Length; i++) Cache[i] = 0;
    }

    public static PadKind KindOf(Gamepad pad)
    {
        if (pad is DualShockGamepad) return PadKind.PlayStation;   // PS4 and PS5 pads
        if (pad is XInputController) return PadKind.Xbox;          // every Xbox pad, and pads that imitate one
        return PadKind.Other;
    }

    public static string NameOf(PadKind kind) => Names[(int)kind];

    public static int Get(PadKind kind)
    {
        int i = (int)kind;
        if (Cache[i] == 0) Cache[i] = Mathf.Clamp(PlayerPrefs.GetInt(Keys[i], Normal), Min, Max);
        return Cache[i];
    }

    public static void Set(PadKind kind, int value)
    {
        int i = (int)kind;
        Cache[i] = Mathf.Clamp(value, Min, Max);
        PlayerPrefs.SetInt(Keys[i], Cache[i]);
    }
}
