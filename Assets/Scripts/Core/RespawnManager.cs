using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Implemented by level objects that snapshot state at checkpoints and restore it on respawn
public interface IResettable
{
    void CommitState();
    void ResetObject();
}

// Manages player death, pit/ceiling bounds, quick-restart, checkpoints, and resetting objects.
public class RespawnManager : MonoBehaviour
{
    public static RespawnManager Instance { get; private set; }

    public CC_ELEMENTO Player;
    public Transform SpawnPoint;
    public InputActionReference RestartAction;

    [Header("Pit Bounds")]
    public float KillY = -30f;
    public float KillTopY = 500f;
    public float RespawnDelay = 0.5f;

    public int Attempts { get; private set; } = 1;

    private Vector3 _checkpointPosition;
    private PowerUpType _checkpointPower;
    private readonly List<IResettable> _resettables = new List<IResettable>();
    private bool _isDying;
    private float _respawnTime;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        _checkpointPosition = SpawnPoint != null ? SpawnPoint.position : Player.transform.position;
        _checkpointPower = Player != null ? Player.StartingPower : PowerUpType.None;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (Player == null || Time.timeScale == 0f) return;

        if (RestartAction != null && RestartAction.action.WasPressedThisFrame())
        {
            if (LevelManager.Instance == null || !LevelManager.Instance.IsFinished)
            {
                KillPlayer();
                return;
            }
        }

        if (_isDying)
        {
            if (Time.time >= _respawnTime)
                DoRespawn();
            return;
        }

        if (Player.CurrentState != CharacterState.Dead && Player.CurrentState != CharacterState.Finished)
        {
            // Kill the player if they fall out of bounds or float past the ceiling
            float y = Player.transform.position.y;
            if (y < KillY || y > KillTopY)
                KillPlayer();
        }
    }

    public void Register(IResettable item)
    {
        if (item == null || _resettables.Contains(item)) return;
        _resettables.Add(item);
        item.CommitState();
    }

    public void Unregister(IResettable item)
    {
        _resettables.Remove(item);
    }

    public void SetCheckpoint(Vector3 position)
    {
        _checkpointPosition = position;
        if (Player != null)
            _checkpointPower = Player.CurrentPower;

        // Snapshot all resettable objects so they stay synced with this checkpoint
        for (int i = 0; i < _resettables.Count; i++)
            _resettables[i].CommitState();
    }

    public void KillPlayer()
    {
        if (_isDying || Player == null) return;
        if (Player.CurrentState == CharacterState.Dead || Player.CurrentState == CharacterState.Finished) return;

        _isDying = true;
        _respawnTime = Time.time + RespawnDelay;
        Player.Die();

        if (LevelManager.Instance != null)
            LevelManager.Instance.OnPlayerDeath();
    }

    private void DoRespawn()
    {
        _isDying = false;
        Attempts++;

        for (int i = 0; i < _resettables.Count; i++)
            _resettables[i].ResetObject();

        Player.Respawn(_checkpointPosition, _checkpointPower);

        if (LevelManager.Instance != null)
            LevelManager.Instance.OnPlayerRespawn();
    }
}