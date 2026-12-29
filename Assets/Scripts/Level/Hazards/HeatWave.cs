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
// THE END (the Fire power celebration)
//   CoolDown(): the wave stops for good, its embers and hum fade, the mouth closes and the wall sinks away.
//   Plug it into PowerUnlockCeremony > On Ceremony Start. Then, if "Rebuild Wave" is set, the melt line runs
//   BACK with the celebration's light wave: every melted block grows back (and cools) when the light reaches it.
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

        [Tooltip("The leash while the BALL is in this section: the longest distance it can take before the wave races to catch up. " +
                 "Small = right behind you, big = lots of air. 0 = the general Catch Up Gap below.")]
        [Min(0f)] public float CatchUpGap;

        [Tooltip("How fast the wave closes that distance while the BALL is in this section. Must be higher than Speed to do something. " +
                 "0 = the general Catch Up Speed below.")]
        [Min(0f)] public float CatchUpSpeed;
    }

    // the surge ends when the ball is this much closer than the Catch Up Gap (so the roar does not restart all the time)
    private const float SurgeRelease = 3f;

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

    // OPTIONAL: your own roar, an Audio Source WITH a clip (Play On Awake OFF, Loop OFF).
    // Empty, or no clip = the HeatWaveSurge sound of the Sfx prefab.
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

    [Tooltip("A row must overlap the ball by at least this much, at its top or its bottom, to kill it (world units). " +
             "So a ball standing on a floor at the border of two rows is not killed by the row under the floor. 0 = the smallest touch kills.")]
    [Range(0f, 0.4f)] public float KillHeightMargin = 0.2f;

    // The jagged front (ShardWall). The kill follows the row at the ball's height.
    // Empty = a straight front.
    public HeatWaveShardWall Profile;

    [Header("Block melt")]
    // the melt starts this far from the HeatWave position (set by hand: 12 with the ShardWall)
    public float MeltFrontOffset = 0f;

    [Header("Feedback (all optional)")]
    // an orange image on the left edge of the screen, with a Canvas Group
    public CanvasGroup EdgeGlow;

    // a looping sound: it gets louder and higher when the wave is close.
    // It needs a clip in its Audio Source (SFX_HeatWaveHum_Loop). It follows the SOUND EFFECTS option.
    public AudioSource Hum;
    [Range(0f, 1f)] public float HumMaxVolume = 0.8f;
    public float HumMinPitch = 0.8f;
    public float HumMaxPitch = 1.6f;

    // extra pitch while the wave surges
    public float HumSurgePitch = 0.25f;

    // feedback starts at Far Gap and is at full strength at Near Gap
    public float FarGap = 30f;
    public float NearGap = 4f;

    [Header("Cool down (end of the boss, called by the celebration)")]
    [Tooltip("Seconds for the wave to die: embers, hum and edge glow fade, the mouth closes, the wall sinks.")]
    [Min(0.1f)] public float CoolTime = 2.5f;
    [Tooltip("How far the wall sinks while it dies (world units). 0 = it stays where it is.")]
    [Min(0f)] public float CoolSink = 30f;
    [Tooltip("The PowerOnWave of the celebration. Its light rebuilds the melted blocks as it passes. Empty = they stay melted.")]
    public PowerOnWave RebuildWave;
    [Tooltip("The blocks come back this many units behind the light front (so the light reaches them first).")]
    [Min(0f)] public float RebuildLag = 2f;

    // X of the front edge
    public float FrontX => transform.position.x;

    // 0 = normal, 1 = surging (the wave is racing to catch a ball that is far ahead)
    public float Surge { get; private set; }

    // 0 = calm, 1 = frenzy, smoothed. Read by the mouth and the shard wall.
    public float Intensity { get; private set; }

    // units per second this frame (0 while it waits or the ball is dead)
    public float CurrentSpeed { get; private set; }

    // X of the melt line: the same as the front during the race. During the rebuild it runs back to the left.
    // The blocks (shader and HeatMelter) melt to the LEFT of this line.
    public float MeltX { get; private set; }

    // true once CoolDown was called: the wave never moves or kills again
    public bool IsCooling { get; private set; }

    // the names of the shader globals, looked up once
    private static readonly int FrontXId = Shader.PropertyToID("_HeatFrontX");
    private static readonly int ActiveId = Shader.PropertyToID("_HeatActive");

    private float _delayTimer;
    private float _restartX;
    private bool _hasStartPoint;
    private bool _surgeTarget;
    private bool _wasSurging;

    // cool down
    private float _coolTimer;
    private float _coolStartY;
    private float _coolEmberRate;
    private float _coolHumVolume;
    private float _coolHumPitch;
    private float _coolGlow;

    private void Awake()
    {
        Instance = this;
        _restartX = transform.position.x;
        MeltX = transform.position.x;
    }

    private void OnEnable()
    {
        Shader.SetGlobalFloat(ActiveId, 1f);
        Shader.SetGlobalFloat(FrontXId, MeltX + MeltFrontOffset);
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
        if (IsCooling)
        {
            UpdateCool(Time.deltaTime);
            return;
        }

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
        float step = speed * deltaTime;

        // CATCH UP: the values of the section where the BALL is (the speed above is the one of the section where the WAVE is).
        // The distance is measured from the straight front, so the moving teeth of the wall do not make it tremble.
        float ballX = Player.BallCenterPosition.x;
        float gap = ballX - BallRadius - FrontX;
        CatchUpAt(ballX, out float leash, out float catchUpSpeed);

        // it never slows down, it only gets faster when the ball is far ahead, and this extra speed never brings it
        // closer than the leash: only the normal speed of the zone can do that
        if (leash > 0f && catchUpSpeed > speed)
        {
            if (gap > leash)
                step = Mathf.Max(step, Mathf.Min(catchUpSpeed * deltaTime, gap - leash));

            _surgeTarget = gap > leash || (_wasSurging && gap > leash - SurgeRelease);
        }

        CurrentSpeed = deltaTime > 0f ? step / deltaTime : speed;

        SetX(Mathf.Min(FrontX + step, EndX));
    }

    // where the front really is at the ball's height: the straight line, or the jagged row of Look B
    private float EdgeX()
    {
        float x = FrontX;

        if (Profile != null && Profile.isActiveAndEnabled && Player != null)
        {
            float y = Player.BallCenterPosition.y;
            x += Profile.ForwardOffsetAt(y - BallRadius + KillHeightMargin, y + BallRadius - KillHeightMargin);
        }

        return x;
    }

    // the catch up values at this X: the ones of the zone, or the general ones when the zone has 0
    private void CatchUpAt(float x, out float gap, out float speed)
    {
        gap = CatchUpGap;
        speed = CatchUpSpeed;

        for (int i = 0; i < SpeedZones.Length; i++)
        {
            if (x < SpeedZones[i].FromX) continue;

            gap = SpeedZones[i].CatchUpGap > 0f ? SpeedZones[i].CatchUpGap : CatchUpGap;
            speed = SpeedZones[i].CatchUpSpeed > 0f ? SpeedZones[i].CatchUpSpeed : CatchUpSpeed;
        }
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
        MeltX = x;

        // the blocks read it in their shader: one number for the whole level
        Shader.SetGlobalFloat(FrontXId, x + MeltFrontOffset);
    }

    // ------------------------------------------------------------------
    // THE END: the wave dies, the level is rebuilt
    // ------------------------------------------------------------------
    // Plug into PowerUnlockCeremony > On Ceremony Start (or call it from any script). Safe to call twice.
    public void CoolDown()
    {
        if (IsCooling) return;

        IsCooling = true;
        CurrentSpeed = 0f;
        _surgeTarget = false;
        _coolTimer = 0f;
        _coolStartY = transform.position.y;
        _coolEmberRate = Embers != null ? Embers.emission.rateOverTime.constant : 0f;
        _coolHumVolume = Hum != null ? Hum.volume : 0f;
        _coolHumPitch = Hum != null ? Hum.pitch : 1f;
        _coolGlow = EdgeGlow != null ? EdgeGlow.alpha : 0f;
    }

    private void UpdateCool(float deltaTime)
    {
        _coolTimer += deltaTime;
        float k = Mathf.Clamp01(_coolTimer / CoolTime);
        float smooth = k * k * (3f - 2f * k);

        // the mouth reads these two: it closes and calms down
        Surge = Mathf.MoveTowards(Surge, 0f, deltaTime / CoolTime);
        Intensity = Mathf.MoveTowards(Intensity, 0f, deltaTime / CoolTime);

        if (Embers != null)
        {
            var emission = Embers.emission;
            emission.rateOverTime = Mathf.Lerp(_coolEmberRate, 0f, smooth);
        }

        if (Hum != null)
        {
            Hum.volume = Mathf.Lerp(_coolHumVolume, 0f, smooth);
            Hum.pitch = Mathf.Lerp(_coolHumPitch, HumMinPitch * 0.5f, smooth);   // it winds down like a fan
        }

        if (EdgeGlow != null)
            EdgeGlow.alpha = Mathf.Lerp(_coolGlow, 0f, smooth);

        // the wall sinks away (the X stays, only the picture goes down)
        Vector3 position = transform.position;
        position.y = _coolStartY - CoolSink * smooth;
        transform.position = position;

        // the rebuild: the melt line runs back with the light wave, never forward again
        if (RebuildWave != null && RebuildWave.IsPlaying)
        {
            float x = RebuildWave.Origin.x - Mathf.Max(RebuildWave.Radius - RebuildLag, 0f);
            if (x < MeltX) MeltX = x;
        }

        Shader.SetGlobalFloat(FrontXId, MeltX + MeltFrontOffset);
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
        if (_surgeTarget && !_wasSurging)
        {
            if (SurgeRoar != null && SurgeRoar.clip != null) SurgeRoar.Play();
            else Sfx.Play(SfxType.HeatWaveSurge);

            CameraShake.Play(ShakeMoment.HeatWaveSurge);
        }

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
            Hum.volume = heat * HumMaxVolume * GameSettings.SfxVolume / GameSettings.MaxVolume;
            Hum.pitch = Mathf.Lerp(HumMinPitch, HumMaxPitch, heat) + Surge * HumSurgePitch + Intensity * HumIntensityPitch;
        }
    }

    // SAVE: at the level start and at the checkpoint
    public void CommitState()
    {
        if (IsCooling) return;

        if (_hasStartPoint && Player != null)
            _restartX = Player.BallCenterPosition.x - RestartGap;
    }

    // LOAD: after a death
    public void ResetObject()
    {
        if (IsCooling) return;   // the race is over: nothing goes back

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