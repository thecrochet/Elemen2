using System;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// OVERHEAT.SYS: a vertical heat front that moves left to right and kills the ball it reaches.
//
// HOW TO READ IT
//   - The X of THIS object is the front edge. Everything to its left is "melted".
//   - Put the object in the scene where the wave must START (for example X = -16).
//   - It moves only while the level clock runs, after Start Delay.
//   - Its speed depends on where the FRONT is (Speed Zones).
//
// FAIRNESS (same save / load idea as the other moving things)
//   - Level start: it starts where you placed it.
//   - After the checkpoint: it restarts Restart Gap units behind the checkpoint.
//   - So every retry is identical.
//
// SETUP
//   HeatWave          this script (no collider needed)
//    +- Visual        optional: your wave picture. Its RIGHT edge must sit at local X = 0. No collider.
public class HeatWave : MonoBehaviour, IResettable
{
    [Serializable]
    public struct SpeedZone
    {
        // the zone starts when the front reaches this X
        public float FromX;
        // units per second inside the zone
        public float Speed;
    }

    public static HeatWave Instance { get; private set; }

    public CC_ELEMENTO Player;

    [Header("Movement")]
    // seconds of clock time before the wave moves (also after each respawn)
    [Min(0f)] public float StartDelay = 1f;

    // used before the first zone
    [Min(0f)] public float DefaultSpeed = 9.5f;

    // keep them sorted by From X, smallest first
    public SpeedZone[] SpeedZones = new SpeedZone[0];

    // the front stops here (the door of the safe room)
    public float EndX = 1110f;

    [Header("Catch up (keeps the pressure, experts can still escape)")]
    // when the ball is further ahead than this, the wave speeds up (0 = never)
    [Min(0f)] public float CatchUpGap = 22f;

    // the speed it uses then. Players who average more than this leave it behind for good
    [Min(0f)] public float CatchUpSpeed = 13.5f;

    [Header("Respawn")]
    // after the checkpoint, the wave restarts this far behind the ball
    [Min(2f)] public float RestartGap = 16f;

    [Header("Kill")]
    // half the width of the ball: it dies when the front touches its back
    public float BallRadius = 0.5f;

    [Header("Feedback (all optional)")]
    // an orange image on the left edge of the screen, with a Canvas Group
    public CanvasGroup EdgeGlow;

    // a looping sound: it gets louder and higher when the wave is close
    public AudioSource Hum;
    [Range(0f, 1f)] public float HumMaxVolume = 0.8f;
    public float HumMinPitch = 0.8f;
    public float HumMaxPitch = 1.6f;

    // feedback starts at Far Gap and is at full strength at Near Gap
    public float FarGap = 30f;
    public float NearGap = 4f;

    // X of the front edge
    public float FrontX => transform.position.x;

    private float _delayTimer;
    private float _restartX;
    private bool _hasStartPoint;

    private void Awake()
    {
        Instance = this;
        _restartX = transform.position.x;
    }

    private void Start()
    {
        if (Player == null)
            Player = FindFirstObjectByType<CC_ELEMENTO>();

        // Register calls CommitState once: that first call keeps the position placed in the scene
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);

        _hasStartPoint = true;

        if (Hum != null)
        {
            Hum.loop = true;
            Hum.volume = 0f;
            Hum.Play();
        }
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);

        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (Player == null) return;

        bool alive = Player.CurrentState != CharacterState.Dead
                     && Player.CurrentState != CharacterState.Finished;

        LevelManager level = LevelManager.Instance;
        bool clockRunning = level == null || level.IsClockRunning;

        if (alive && clockRunning)
            Move(Time.deltaTime);

        float gap = Player.BallCenterPosition.x - BallRadius - FrontX;

        if (alive && gap <= 0f && RespawnManager.Instance != null)
            RespawnManager.Instance.KillPlayer();

        UpdateFeedback(alive ? gap : FarGap);
    }

    private void Move(float deltaTime)
    {
        if (_delayTimer < StartDelay)
        {
            _delayTimer += deltaTime;
            return;
        }

        float speed = SpeedAt(FrontX);
        float gap = Player.BallCenterPosition.x - BallRadius - FrontX;

        // it never slows down, it only gets faster when the ball is far ahead
        if (CatchUpGap > 0f && gap > CatchUpGap)
            speed = Mathf.Max(speed, CatchUpSpeed);

        float x = FrontX + speed * deltaTime;

        SetX(Mathf.Min(x, EndX));
    }

    private float SpeedAt(float x)
    {
        float speed = DefaultSpeed;

        for (int i = 0; i < SpeedZones.Length; i++)
        {
            if (x >= SpeedZones[i].FromX)
                speed = SpeedZones[i].Speed;
        }

        return speed;
    }

    private void SetX(float x)
    {
        Vector3 position = transform.position;
        position.x = x;
        transform.position = position;
    }

    private void UpdateFeedback(float gap)
    {
        // 0 = far away, 1 = right behind you
        float heat = Mathf.InverseLerp(FarGap, NearGap, gap);

        if (EdgeGlow != null)
            EdgeGlow.alpha = heat;

        if (Hum != null)
        {
            Hum.volume = heat * HumMaxVolume;
            Hum.pitch = Mathf.Lerp(HumMinPitch, HumMaxPitch, heat);
        }
    }

    // SAVE: at the level start and at the checkpoint
    public void CommitState()
    {
        if (_hasStartPoint && Player != null)
            _restartX = Player.BallCenterPosition.x - RestartGap;
    }

    // LOAD: after a death
    public void ResetObject()
    {
        SetX(_restartX);
        _delayTimer = 0f;
    }

#if UNITY_EDITOR
    // Scene view: orange = the front, yellow = the speed zones, white = the end
    private void OnDrawGizmos()
    {
        DrawLine(transform.position.x, new Color(1f, 0.45f, 0f));
        DrawLine(EndX, Color.white);

        for (int i = 0; i < SpeedZones.Length; i++)
        {
            DrawLine(SpeedZones[i].FromX, Color.yellow);
            Handles.Label(new Vector3(SpeedZones[i].FromX, 14f, 0f), SpeedZones[i].Speed + " u/s");
        }
    }

    private void DrawLine(float x, Color color)
    {
        Gizmos.color = color;
        Gizmos.DrawLine(new Vector3(x, -10f, 0f), new Vector3(x, 15f, 0f));
    }
#endif
}
