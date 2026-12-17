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
//   - The kill line is a straight vertical line at the front. What you see is what kills.
//
// WHAT IS NEW IN THIS VERSION
//   - Every frame it sends the front X to the shaders (_HeatFrontX). Blocks that use the material
//     "Elemento/NeonGridHeatMelt" warm up ahead of the front and dissolve behind it. No script on the blocks.
//   - Surge (0 to 1): goes up while the wave speeds up because the ball is far ahead (Catch Up).
//     The mouth of the wave reads it to open wide. It is only a look, it never changes the kill.
//
// FAIRNESS (same save / load idea as the other moving things)
//   - Level start: it starts where you placed it.
//   - After the checkpoint: it restarts Restart Gap units behind the checkpoint.
//   - So every retry is identical, and the blocks come back by themselves.
//
// SETUP
//   Use GameObject > Elemento > Hazards > Heat Wave (OVERHEAT). It builds the wall, the mouth and the embers
//   under this object. Or put your own picture under it: its RIGHT edge must sit at local X = 0, with no collider.
public class HeatWave : MonoBehaviour, IResettable
{
    [Serializable]
    public struct SpeedZone
    {
        // the zone starts when the front reaches this X
        public float FromX;
        // units per second inside the zone
        public float Speed;
        // 0 = CALM, 1 = FRENZY. Drives the look: jaws open wider and bite faster, the shard edge grinds faster,
        // more embers, a higher hum. It never changes the kill or the speed (the Speed above does that).
        [Range(0f, 1f)] public float Intensity;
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

    [Header("Surge (only the look of the mouth, no effect on the kill)")]
    // seconds the mouth takes to open when the wave speeds up
    [Min(0.01f)] public float SurgeRiseTime = 0.25f;

    // seconds the mouth takes to close again
    [Min(0.01f)] public float SurgeFallTime = 0.8f;

    // optional: a roar that plays once each time the wave starts to surge (Play On Awake OFF, Loop OFF)
    public AudioSource SurgeRoar;

    [Header("Calm / frenzy (look only, set per zone above)")]
    // Intensity before the first zone
    [Range(0f, 1f)] public float DefaultIntensity = 0f;

    // seconds to change from one intensity to the next
    [Min(0.05f)] public float IntensityBlendTime = 1.5f;

    // optional: the ember particle system (FX_HeatFront). Its rate goes from Calm to Frenzy
    public ParticleSystem Embers;
    [Min(0f)] public float CalmEmberRate = 70f;
    [Min(0f)] public float FrenzyEmberRate = 220f;

    // extra hum pitch at full frenzy
    public float HumIntensityPitch = 0.25f;

    [Header("Respawn")]
    // after the checkpoint, the wave restarts this far behind the ball
    [Min(2f)] public float RestartGap = 16f;

    [Header("Kill")]
    // half the width of the ball: it dies when the front touches its back
    public float BallRadius = 0.5f;

    // Look B only: a jagged front. When it is shown, the kill follows the row at the ball's height.
    // Leave empty for a straight front (Look A).
    public HeatWaveShardWall Profile;

    [Header("Block melt")]
    // the melt starts this far from the HeatWave position (HeatWaveLook sets it for you)
    public float MeltFrontOffset = 0f;

    [Header("Feedback (all optional)")]
    // an orange image on the left edge of the screen, with a Canvas Group
    public CanvasGroup EdgeGlow;

    // a looping sound: it gets louder and higher when the wave is close
    public AudioSource Hum;
    [Range(0f, 1f)] public float HumMaxVolume = 0.8f;
    public float HumMinPitch = 0.8f;
    public float HumMaxPitch = 1.6f;

    // extra pitch while the wave surges
    public float HumSurgePitch = 0.25f;

    // feedback starts at Far Gap and is at full strength at Near Gap
    public float FarGap = 30f;
    public float NearGap = 4f;

    // X of the front edge
    public float FrontX => transform.position.x;

    // 0 = normal, 1 = surging (the wave is racing to catch a ball that is far ahead)
    public float Surge { get; private set; }

    // 0 = calm, 1 = frenzy, smoothed. Read by the mouth and the shard wall.
    public float Intensity { get; private set; }

    // units per second this frame (0 while it waits or the ball is dead)
    public float CurrentSpeed { get; private set; }

    // the names of the shader globals, looked up once
    private static readonly int FrontXId = Shader.PropertyToID("_HeatFrontX");
    private static readonly int ActiveId = Shader.PropertyToID("_HeatActive");

    private float _delayTimer;
    private float _restartX;
    private bool _hasStartPoint;
    private bool _surgeTarget;
    private bool _wasSurging;

    private void Awake()
    {
        Instance = this;
        _restartX = transform.position.x;
    }

    private void OnEnable()
    {
        Shader.SetGlobalFloat(ActiveId, 1f);
        Shader.SetGlobalFloat(FrontXId, FrontX + MeltFrontOffset);
    }

    private void OnDisable()
    {
        // 0 = the shaders go back to the normal look
        Shader.SetGlobalFloat(ActiveId, 0f);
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

        _surgeTarget = false;
        CurrentSpeed = 0f;

        if (alive && clockRunning)
            Move(Time.deltaTime);

        UpdateSurge(Time.deltaTime);
        UpdateIntensity(Time.deltaTime);

        float gap = Player.BallCenterPosition.x - BallRadius - EdgeX();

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
        float gap = Player.BallCenterPosition.x - BallRadius - EdgeX();

        // it never slows down, it only gets faster when the ball is far ahead
        if (CatchUpGap > 0f && gap > CatchUpGap && CatchUpSpeed > speed)
        {
            speed = CatchUpSpeed;
            _surgeTarget = true;
        }

        CurrentSpeed = speed;

        float x = FrontX + speed * deltaTime;

        SetX(Mathf.Min(x, EndX));
    }

    // where the front really is at the ball's height: the straight line, or the jagged row of Look B
    private float EdgeX()
    {
        float x = FrontX;

        if (Profile != null && Profile.isActiveAndEnabled && Player != null)
        {
            float y = Player.BallCenterPosition.y;
            x += Profile.ForwardOffsetAt(y - BallRadius, y + BallRadius);
        }

        return x;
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

        // the blocks read it in their shader: one number for the whole level
        Shader.SetGlobalFloat(FrontXId, x + MeltFrontOffset);
    }

    private float IntensityAt(float x)
    {
        float intensity = DefaultIntensity;

        for (int i = 0; i < SpeedZones.Length; i++)
        {
            if (x >= SpeedZones[i].FromX)
                intensity = SpeedZones[i].Intensity;
        }

        return intensity;
    }

    private void UpdateIntensity(float deltaTime)
    {
        Intensity = Mathf.MoveTowards(Intensity, IntensityAt(FrontX), deltaTime / Mathf.Max(IntensityBlendTime, 0.05f));
        ApplyEmbers();
    }

    private void ApplyEmbers()
    {
        if (Embers == null) return;

        var emission = Embers.emission;
        emission.rateOverTime = Mathf.Lerp(CalmEmberRate, FrenzyEmberRate, Intensity);
    }

    private void UpdateSurge(float deltaTime)
    {
        float seconds = _surgeTarget ? SurgeRiseTime : SurgeFallTime;
        Surge = Mathf.MoveTowards(Surge, _surgeTarget ? 1f : 0f, deltaTime / Mathf.Max(seconds, 0.01f));

        // the roar plays once, on the frame the surge starts
        if (_surgeTarget && !_wasSurging && SurgeRoar != null)
            SurgeRoar.Play();

        _wasSurging = _surgeTarget;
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
            Hum.pitch = Mathf.Lerp(HumMinPitch, HumMaxPitch, heat) + Surge * HumSurgePitch + Intensity * HumIntensityPitch;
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
        Surge = 0f;
        Intensity = IntensityAt(_restartX);
        _wasSurging = false;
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