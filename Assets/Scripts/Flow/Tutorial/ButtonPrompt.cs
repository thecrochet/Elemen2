using UnityEngine;
using UnityEngine.InputSystem;

// ButtonPrompt: knows which device the player is using RIGHT NOW (keyboard or gamepad),
// and gives the name of the button of an action on that device ("Space" or "A" for Jump).
//
// It is not a component: nothing to place in a scene. TutorialSign, CalloutPrompt and the title's MainMenu use it.
// The names come from the real bindings of the Input Actions asset, so they follow any change made there.
public static class ButtonPrompt
{
    public static bool UsingGamepad { get; private set; }

    // false until the player has touched a keyboard or a gamepad once
    public static bool DeviceKnown { get; private set; }

    // Raised once each time the player goes from the keyboard to a gamepad, or back
    public static event System.Action DeviceChanged;

    // Runs before the first scene loads (also when Unity skips the domain reload): start clean.
    // It must NOT touch InputSystem: at this early moment that wakes the Input System too soon, and in a
    // build its own start-up reset then switches every action off (the ball could not move).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        UsingGamepad = false;
        DeviceKnown = false;
        DeviceChanged = null;
    }

    // Runs once the first scene is loaded, when the Input System is fully started: now we can listen
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Listen()
    {
        InputSystem.onActionChange -= OnActionChange;
        InputSystem.onActionChange += OnActionChange;
        InputSystem.onDeviceChange -= OnDeviceChange;
        InputSystem.onDeviceChange += OnDeviceChange;
    }

    // The last gamepad was unplugged: the names go to the keyboard at once, without waiting for a key.
    // Not during this event but just after it: AutoPause hears the same event and must still see that a pad was in use.
    private static void OnDeviceChange(InputDevice device, InputDeviceChange change)
    {
        if (change != InputDeviceChange.Removed && change != InputDeviceChange.Disconnected) return;
        if (!UsingGamepad || !(device is Gamepad)) return;

        InputSystem.onAfterUpdate -= PadGone;
        InputSystem.onAfterUpdate += PadGone;
    }

    private static void PadGone()
    {
        InputSystem.onAfterUpdate -= PadGone;
        if (UsingGamepad && Gamepad.all.Count == 0) SetDevice(false);
    }

    // Called by the Input System when an action is used. It creates no garbage.
    private static void OnActionChange(object source, InputActionChange change)
    {
        if (change != InputActionChange.ActionPerformed) return;

        InputAction action = source as InputAction;
        if (action == null || action.activeControl == null) return;

        InputDevice device = action.activeControl.device;

        // only a keyboard or a gamepad counts: a mouse that moves a little must not change the signs
        bool gamepad = device is Gamepad;
        if (!gamepad && !(device is Keyboard)) return;
        SetDevice(gamepad);
    }

    // Also called by a screen where few actions are on (PRESS START): it sees every key and button itself
    public static void SetDevice(bool gamepad)
    {
        DeviceKnown = true;
        if (gamepad == UsingGamepad) return;

        UsingGamepad = gamepad;
        if (DeviceChanged != null) DeviceChanged();
    }

    // The short name of the button, for the device in use. Creates a string: call it on a change, not every frame.
    public static string NameOf(InputAction action)
    {
        if (action == null) return "?";

        string device = UsingGamepad ? "<Gamepad>" : "<Keyboard>";

        for (int i = 0; i < action.bindings.Count; i++)
        {
            string path = action.bindings[i].effectivePath;
            if (path != null && path.StartsWith(device, System.StringComparison.OrdinalIgnoreCase))
                return action.GetBindingDisplayString(i);
        }

        // nothing for this device: better the first button than an empty hole in the text
        return action.bindings.Count > 0 ? action.GetBindingDisplayString(0) : "?";
    }
}
