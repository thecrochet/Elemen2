using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Anything that changes during the level and must come back when the player respawns
// (pickups, breakable objects...) implements this and registers itself with the RespawnManager.
//
// Think of it like a video game "save":
//   - CommitState() = SAVE the current state (at the start of the level, and at each checkpoint)
//   - ResetObject() = LOAD the last saved state (at each respawn)
public interface IResettable
{
    void CommitState();
    void ResetObject();
}

// What killed the ball. The shield (HelpItems) only stops a Hazard.
public enum DeathCause
{
    Hazard,   // spikes, saws, fire, lasers, explosions...
    Crush,    // squeezed by a moving block (CrushDetector)
    Void      // fell out of the level (Kill Y, Kill Top Y)
}

// Handles death, respawn and checkpoints for the whole level. One per scene.
//
// Design (pillar 2): the level restarts IN PLACE. No scene reload, nothing is created or
// destroyed, so the player is running again in a fraction of a second.
public class RespawnManager : MonoBehaviour
{
    // other scripts (Hazard, Checkpoint, pickups...) find the manager through this
    public static RespawnManager Instance { get; private set; }

    // ------------------------------------------------------------------
    // SETTINGS
    // ------------------------------------------------------------------
    public CC_ELEMENTO Player;

    // Where the player starts the level, and which way he faces after EVERY respawn.
    // Put the player on this spot in the scene too.
    public Transform SpawnPoint;

    // Time between death and running again. The slider stops at 0.5 on purpose:
    // that is the maximum allowed by the pillars.
    [Range(0f, 0.5f)] public float RespawnDelay = 0.25f;

    // If the player falls below this height, he dies (set it under the lowest platform)
    public float KillY = -30f;
    // Same for the top of the level (a character with flipped gravity falls UP). Set it above your highest ceiling.
    public float KillTopY = 100f;

    // Optional: a ParticleSystem placed in the scene (Play On Awake OFF, Looping OFF).
    // We move and replay the same one every death, so nothing is created while playing.
    public ParticleSystem DeathEffect;

    // Optional: instant manual respawn (for example the R key). Great for testing.
    public InputActionReference RestartAction;

    // ------------------------------------------------------------------
    // INFO FOR THE UI (later): shows the player his progress
    // ------------------------------------------------------------------
    public int Attempts { get; private set; }

    // Called after every real respawn (start of the level or checkpoint). Not called after a "reboot" (HelpItems).
    public event System.Action NewTry;

    // For the trials (TrialRun). Static: the listener lives longer than the scene.
    public static event System.Action PlayerKilled;     // a real death, counted once (never a quiet fall of the hub)
    public static event System.Action RestartPressed;   // the restart button, alive or dead

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // The Debug Menu (F1) > Can't die: hazards do nothing, a fall brings the player back with no death counted
    public static bool DebugCantDie { get; set; }

    // The Debug Menu > Fly: nothing can touch the ball, it can go anywhere
    public static bool DebugUntouchable { get; set; }

    // Where a fall brings the player with Can't die (DebugPlayerTools: the last solid ground). false or empty = the checkpoint.
    public static System.Func<bool> DebugCatchFall { get; set; }
#endif

    // time since the last respawn
    public float RunTime => Time.time - _runStartTime;

    // ------------------------------------------------------------------
    // PRIVATE VARIABLES
    // ------------------------------------------------------------------
    // created once with room for 64 objects, so adding to it won't allocate while playing
    private readonly List<IResettable> _resettables = new List<IResettable>(64);

    // the "save": where we come back and with which power
    private Vector3 _spawnPosition;
    private Quaternion _spawnRotation;
    private PowerUpType _checkpointPower;
    private Checkpoint _activeCheckpoint;

    private bool _isDead;
    private bool _locked;   // true once the level is complete
    private bool _quietFall;   // hub only: HubVoidFade runs this fall, it decides when the player comes back
    private float _respawnTime;
    private float _runStartTime;
    private PowerUpType _powerAtDeath;   // only used by the "reboot" item: the run goes on with the same power

    // Awake runs before every Start, so the Instance is ready when the pickups register
    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Start()
    {
        Attempts = 1;
        _runStartTime = Time.time;

        // the first "save" is the start of the level
        _spawnPosition = SpawnPoint.position;
        _spawnRotation = SpawnPoint.rotation;
        _checkpointPower = Player.StartingPower;
    }

    // Objects register themselves in their Start. At that moment they are still in their
    // starting state, so we save it right away (this works whatever the Start order is).
    // Called by LevelManager when the level is complete: no more deaths, respawns or checkpoints
    // until the next scene loads.
    public void Lock()
    {
        _locked = true;
    }

    public void Register(IResettable resettable)
    {
        _resettables.Add(resettable);
        resettable.CommitState();
    }

    public void Unregister(IResettable resettable)
    {
        _resettables.Remove(resettable);
    }

    private void Update()
    {
        // level complete: nothing can reset the run anymore
        if (_locked) return;

        // menu open (time frozen): the restart key must not respawn the player behind it
        if (Time.timeScale == 0f) return;

        // the ball is between life and death (Aether rewind): nothing else may decide for it
        if (AetherRewind.IsOpen) return;

        // manual respawn = instant, even while dead
        if (RestartAction != null && RestartAction.action.WasPressedThisFrame())
        {
            // hub races only (HubRace): the button restarts the race
            if (RestartOverride != null && RestartOverride()) return;

            // hub only: the ball comes back softly (levels have no HubVoidFade)
            if (HubVoidFade.Instance != null && HubVoidFade.Instance.TakeRestart()) return;

            RestartPressed?.Invoke();
            Respawn();
            return;
        }

        if (_isDead)
        {
            // a quiet fall ends when HubVoidFade says so
            if (_quietFall) return;

            // the short delay is over: back to the last solid ground (reboot item), or to the last checkpoint
            if (Time.time >= _respawnTime)
            {
                if (HelpItems.Instance != null && HelpItems.Instance.TryTakeReboot(out Vector3 ground))
                    Reboot(ground);
                else
                    Respawn();
            }
            return;
        }

        // fell out of the level
        if (Player.transform.position.y < KillY || Player.transform.position.y > KillTopY)
        {
            // hub only: a soft fade instead of a death
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (DebugUntouchable) return;
#endif
            if (HubVoidFade.Instance != null && HubVoidFade.Instance.TakeFall()) return;

            KillPlayer(DeathCause.Void);
        }
    }

    // ------------------------------------------------------------------
    // QUIET FALL (hub only, called by HubVoidFade): the same death and respawn, with no sound and no burst.
    // HubVoidFade chooses the moment of the respawn instead of Respawn Delay.
    // ------------------------------------------------------------------
    // false = the player is already dead, or the level is complete
    public bool BeginQuietFall()
    {
        if (_isDead || _locked) return false;

        _isDead = true;
        _quietFall = true;
        Player.Die(true);
        return true;
    }

    // Also used for a quiet restart (nobody died). It always brings the player back: he must never stay dead.
    public void FinishQuietFall()
    {
        _quietFall = false;
        Respawn(true);
    }

    // Called by Checkpoint when the player touches it.
    // Returns true only if it is a NEW checkpoint.
    public bool SetCheckpoint(Checkpoint checkpoint)
    {
        if (_isDead || _locked || checkpoint == _activeCheckpoint) return false;

        _activeCheckpoint = checkpoint;

        // SAVE: where to come back, which power we have, and the state of every object
        _spawnPosition = checkpoint.Position;
        if (checkpoint.TurnBall) _spawnRotation = checkpoint.Facing;
        _checkpointPower = Player.CurrentPower;

        for (int i = 0; i < _resettables.Count; i++)
            _resettables[i].CommitState();

        return true;
    }

    // The checkpoint item (HelpItems): the same save as a checkpoint, at a place chosen by the player.
    // A normal checkpoint reached later replaces it. false = refused (dead, or the level is complete).
    public bool SetPlantedCheckpoint(Vector3 position)
    {
        if (_isDead || _locked) return false;

        _spawnPosition = position;
        _checkpointPower = Player.CurrentPower;

        for (int i = 0; i < _resettables.Count; i++)
            _resettables[i].CommitState();

        return true;
    }

    // ------------------------------------------------------------------
    // HUB RACES (called by HubRace only): a return point that is not a Checkpoint
    // ------------------------------------------------------------------
    // Set during a race: asked first when Restart is pressed. true = the race took care of it.
    public System.Func<bool> RestartOverride { get; set; }

    // Where the player comes back, to put it back exactly as it was after a race
    public struct ReturnPoint
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public PowerUpType Power;
        public Checkpoint Checkpoint;
    }

    public ReturnPoint GetReturnPoint()
    {
        return new ReturnPoint { Position = _spawnPosition, Rotation = _spawnRotation, Power = _checkpointPower, Checkpoint = _activeCheckpoint };
    }

    public void SetReturnPoint(ReturnPoint point)
    {
        _spawnPosition = point.Position;
        _spawnRotation = point.Rotation;
        _checkpointPower = point.Power;
        _activeCheckpoint = point.Checkpoint;
    }

    // The state of the objects is NOT saved here: a death puts them back as they were at the last CommitAll or Checkpoint
    public void SetReturnPoint(Vector3 position, Quaternion rotation)
    {
        SetReturnPoint(new ReturnPoint { Position = position, Rotation = rotation, Power = Player.CurrentPower });
    }

    // SAVE every object as it is now
    public void CommitAll()
    {
        for (int i = 0; i < _resettables.Count; i++)
            _resettables[i].CommitState();
    }

    // Brings the player to this place now, alive (also while he is dead). The return point does not change.
    public void RespawnAt(Vector3 position, Quaternion rotation, bool quiet)
    {
        RespawnTo(position, rotation, Player.CurrentPower, quiet);
    }

    // Called by hazards
    public void KillPlayer()
    {
        KillPlayer(DeathCause.Hazard);
    }

    public void KillPlayer(DeathCause cause)
    {
        // already dead: a second hazard touching us in the same moment must not count twice
        if (_isDead || _locked) return;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (DebugUntouchable) return;

        if (DebugCantDie)
        {
            float height = Player.transform.position.y;
            if (height < KillY || height > KillTopY)
            {
                if (DebugCatchFall == null || !DebugCatchFall()) Respawn(true);
            }
            return;
        }
#endif

        // the shield item takes the hit
        if (HelpItems.Instance != null && HelpItems.Instance.BlocksDeath(cause)) return;

        // AETHER (Temporal Reflux): with a charge, the death waits. AetherRewind calls KillPlayer again if the player
        // does nothing. While the rewind is open, every other death is ignored.
        if (AetherRewind.Instance != null && AetherRewind.Instance.TakeDeath()) return;

        // hub only: a hazard at the return point, while the ball was still forming. The fade ends, then a normal death.
        if (HubVoidFade.Instance != null) HubVoidFade.Instance.Cancel();

        _isDead = true;
        _respawnTime = Time.time + RespawnDelay;
        _powerAtDeath = Player.CurrentPower;

        Player.Die();

        if (DeathEffect != null)
        {
            DeathEffect.transform.position = Player.transform.position;
            DeathEffect.Play();
        }

        PlayerKilled?.Invoke();
    }

    // The reboot item: only the ball comes back. The level, the clock and the attempts go on as they were.
    private void Reboot(Vector3 position)
    {
        _isDead = false;
        Player.Respawn(position, _spawnRotation, _powerAtDeath);
    }

    private void Respawn(bool quiet = false)
    {
        RespawnTo(_spawnPosition, _spawnRotation, _checkpointPower, quiet);
        if (NewTry != null) NewTry();
    }

    private void RespawnTo(Vector3 position, Quaternion rotation, PowerUpType power, bool quiet)
    {
        _isDead = false;
        _quietFall = false;

        // 1) the player goes back to the last checkpoint (or the start), with the power he had there
        Player.Respawn(position, rotation, power, quiet);

        // 2) LOAD: every object goes back to its last saved state (a plain for loop = no garbage)
        for (int i = 0; i < _resettables.Count; i++)
            _resettables[i].ResetObject();

        // 3) new attempt, the timer restarts
        Attempts++;
        _runStartTime = Time.time;
    }
}