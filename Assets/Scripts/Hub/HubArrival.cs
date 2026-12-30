using System;
using System.Collections;
using KinematicCharacterController;
using UnityEngine;
using UnityEngine.InputSystem;

// Coming back from a level: puts the ball beside that world's portal and can reopen its level list.
// ONE per hub scene. Coming from anywhere else (tutorial, pressing Play) uses the normal spawn.
// The hub is dark first: the ball reveals it (HubLightDirector, the short reveal), THEN the list opens. The ball and the pause menu wait.
// Its Returns list is also the list of the worlds you can travel to, in order (LevelSelectTerminal, HubTravel).
[DefaultExecutionOrder(-50)]   // runs before the RespawnManager saves the spawn position
public class HubArrival : MonoBehaviour
{
    [Serializable]
    public class Return
    {
        public WorldData World;
        public Transform Point;
    }

    public static HubArrival Instance { get; private set; }

    public CC_ELEMENTO Player;
    public Transform SpawnPoint;          // the same object the RespawnManager uses
    public Return[] Returns;
    public bool ReopenLevelSelect = true;
    [Tooltip("On = the ball reveals the dark hub first, then the level list opens. Off = lit at once.")]
    public bool RevealFirst = true;

    // what waits for the light
    private bool _lit;
    private bool _locked;
    private InputAction[] _actions;
    private bool[] _actionWasOn;
    private Behaviour[] _menus;
    private bool[] _menuWasOn;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // the scene changes, or this object is switched off in the middle: nothing stays locked
    private void OnDisable()
    {
        Unlock();
    }

    // the place of this world in Returns, -1 = not a world to travel to (or its point is missing)
    public int IndexOf(WorldData world)
    {
        if (world == null || Returns == null) return -1;

        for (int i = 0; i < Returns.Length; i++)
            if (Returns[i] != null && Returns[i].World == world && Returns[i].Point != null) return i;

        return -1;
    }

    // Is there a floor at the point of this world? Fire's point stands on a bridge that only exists once its lock is open:
    // without this, an old save could travel into the void and fall for ever.
    public bool CanLand(WorldData world)
    {
        int index = IndexOf(world);
        return index >= 0 && Physics.Raycast(Returns[index].Point.position + Vector3.up, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
    }

    // Moves the ball to the point of this world, with the soft fade of the hub. arrived: called when the ball starts to come back there.
    public void Travel(WorldData world, Action arrived = null)
    {
        int index = IndexOf(world);
        if (index < 0 || Player == null) return;

        Transform point = Returns[index].Point;
        if (HubVoidFade.Instance != null && HubVoidFade.Instance.TravelTo(point, world.Color, arrived)) return;

        // no fade in this scene (or it is switched off): simply placed
        HubTravel.Place(Player, point);
        if (Player.PlayerCamera != null)
            Player.PlayerCamera.PreviousStateIsValid = false;
        arrived?.Invoke();
    }

    private void Start()
    {
        // the title is on screen (SAVE & RETURN TO MENU, or another save file): the normal spawn, like from Boot.
        // The level list would freeze the time behind it, and PRESS START would never come.
        if (TitleScreen.Current != null) return;

        string last = HubMemory.LastScene;
        if (string.IsNullOrEmpty(last) || Player == null || SpawnPoint == null || Returns == null) return;

        foreach (Return entry in Returns)
        {
            if (entry.World == null || entry.Point == null) continue;

            for (int i = 0; i < entry.World.LevelCount; i++)
            {
                if (entry.World.SceneName(i) != last) continue;

                Arrive(entry, i);
                return;
            }
        }
    }

    private void Arrive(Return entry, int level)
    {
        // an old save may have no trace of a world whose first level was never finished
        HubTravel.MarkReached(entry.World);

        SpawnPoint.SetPositionAndRotation(entry.Point.position, entry.Point.rotation);

        if (Player.TryGetComponent(out KinematicCharacterMotor motor))
            motor.SetPositionAndRotation(entry.Point.position, entry.Point.rotation);

        // the camera jumps there instead of flying across the hub
        if (Player.PlayerCamera != null)
            Player.PlayerCamera.PreviousStateIsValid = false;

        // false = a world is opening right now (its own cinematic): no reveal
        HubLightDirector lights = HubLightDirector.Instance;
        if (RevealFirst && lights != null && lights.RevealShort(() => _lit = true))
        {
            Lock();
            StartCoroutine(WaitForLight(entry, level));
        }
        else OpenList(entry, level);
    }

    private IEnumerator WaitForLight(Return entry, int level)
    {
        while (!_lit) yield return null;

        // cut short by a world that opens: its cinematic found the controls off, it leaves them to us
        while (HubUnlockDirector.Instance != null && HubUnlockDirector.Instance.IsPlaying) yield return null;

        Unlock();
        OpenList(entry, level);
    }

    // the ball, RESTART and the pause menu (Esc / Start)
    private void Lock()
    {
        InputActionReference restart = RespawnManager.Instance != null ? RespawnManager.Instance.RestartAction : null;
        InputActionReference[] used =
        {
            Player.MoveAction, Player.JumpAction, Player.DashAction, Player.GroundPoundAction,
            Player.RunAction, Player.GravityFlipAction, Player.GlideAction, restart
        };

        _actions = new InputAction[used.Length];
        _actionWasOn = new bool[used.Length];
        for (int i = 0; i < used.Length; i++)
        {
            _actions[i] = used[i] != null ? used[i].action : null;
            _actionWasOn[i] = _actions[i] != null && _actions[i].enabled;
            if (_actionWasOn[i]) _actions[i].Disable();
        }

        PauseMenu[] pauses = FindObjectsByType<PauseMenu>(FindObjectsSortMode.None);
        CabinetMenu[] cabinets = FindObjectsByType<CabinetMenu>(FindObjectsSortMode.None);
        _menus = new Behaviour[pauses.Length + cabinets.Length];
        pauses.CopyTo(_menus, 0);
        cabinets.CopyTo(_menus, pauses.Length);
        _menuWasOn = new bool[_menus.Length];
        for (int i = 0; i < _menus.Length; i++)
        {
            _menuWasOn[i] = _menus[i].enabled;
            _menus[i].enabled = false;
        }
        _locked = true;
    }

    private void Unlock()
    {
        if (!_locked) return;
        _locked = false;

        for (int i = 0; i < _actions.Length; i++)
            if (_actionWasOn[i]) _actions[i].Enable();
        for (int i = 0; i < _menus.Length; i++)
            if (_menus[i] != null && _menuWasOn[i]) _menus[i].enabled = true;
    }

    private void OpenList(Return entry, int level)
    {
        if (ReopenLevelSelect && LevelSelectTerminal.Instance != null)
        {
            // a finished level highlights the next one
            bool finished = SaveFile.HasKey("BestTime_" + entry.World.SceneName(level));
            int row = finished ? Mathf.Min(level + 1, entry.World.LevelCount - 1) : level;
            LevelSelectTerminal.Instance.OpenAt(entry.World, Player, row);
        }
    }
}
