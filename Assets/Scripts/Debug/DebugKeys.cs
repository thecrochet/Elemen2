#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine.InputSystem;

// Every key of the cheats, in one place. To change one, change it here: the Debug Menu shows the new name by itself.
//
// ALREADY TAKEN, do not use them (checked Jan 1 2027):
//   F1            the Debug Menu
//   F2 to F9, F11, F12   Run Recorder, Marketing Cam (F7 F8 F9), PlayerLab (F5 F6), FPS text (F3)
//   F10           your screen recording
//   0 to 9        DebugRespawnPoint (8 9 0), PlayerLab, PropPaletteSwitcher, ceremonies (1 to 6)
//   [ ]           warp to a checkpoint
//   W A S D, arrows, Space, Shift, Ctrl, Alt, Tab, Enter, Escape, Backspace, E J Q R X   the game and its menus
//   N R F A Q     the ceremonies, only during their show
public static class DebugKeys
{
    public const Key Menu = Key.F1;
    public const Key Fly = Key.G;
    public const Key Hitboxes = Key.H;
    public const Key HideUI = Key.U;
    public const Key SlowMotion = Key.O;
    public const Key Freeze = Key.K;
    public const Key NextFrame = Key.L;
}
#endif
