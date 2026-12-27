using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Modular boss defeat sequence, played on the wide shot of the arena:
///   1) RUMBLE : the boss is nowhere to be seen, the camera trembles more and more
///   2) RISE   : he climbs from under the screen, huge, close to the camera
///   3) LOOM   : he towers over the arena, shaking with rage
///   4) LUNGE  : he throws himself at the lens and fills the screen
///   5) DYING  : the chosen style (Implode, Shatter...), a short freeze, BOOM, back to the arena
/// Zero-GC during playback.
///
/// SIZE: you choose how much of the SCREEN he fills, never a scale. The script measures the boss and the camera,
/// so it looks the same with any boss size, any level length and any reveal distance.
/// </summary>
public class BossDefeatFinale : MonoBehaviour
{
    public enum DefeatStyle
    {
        Implode,
        Shatter,
        InflatePop,
        GlitchDissolve
    }

    [Header("Target")]
    [Tooltip("The boss GameObject to animate and hide on explosion.")]
    public Transform BossRoot;

    [Tooltip("Optional: if set, disabled during the lunge so CoolDown does not fight the lunge transform.")]
    public HeatWave OptionalHeatWave;

    [Tooltip("How the boss dies once it reaches the lens.")]
    public DefeatStyle Style = DefeatStyle.Implode;

    [Header("During the light wave and the reveal")]
    [Tooltip("On (recommended): the boss is invisible until his entrance, so he is not seen waiting, tiny, in a corner of the wide shot. " +
             "Off = he boils where he sank (the settings below).")]
    public bool HideDuringReveal = true;

    [Header("Boil Up (only when Hide During Reveal is off)")]
    [Tooltip("If enabled, the boss vibrates, rises slightly, and pulses while the light wave sweeps the arena.")]
    public bool BoilDuringWave = true;

    [Min(0f)]
    [Tooltip("World-unit jitter amplitude while boiling.")]
    public float BoilJitter = 0.6f;

    [Tooltip("How far upward the boss eases while boiling (world units).")]
    public float BoilRise = 14f;

    [Min(0f)]
    [Tooltip("Color pulse speed while boiling (radians per second).")]
    public float BoilPulseSpeed = 12f;

    [Header("1 - Rumble (before he shows up)")]
    [Min(0f)]
    [Tooltip("Seconds of growing camera tremor on the empty arena. 0 = none.")]
    public float RumbleTime = 0.7f;

    [Min(0f)]
    [Tooltip("Strength of the tremor at its peak (degrees of camera rotation, so it shows even from very far).")]
    public float RumbleDegrees = 0.35f;

    [Header("2 - Rise (from under the screen)")]
    [Min(0.05f)]
    [Tooltip("Seconds to climb into view.")]
    public float RiseTime = 0.9f;

    [Min(2f)]
    [Tooltip("How far from the camera he rises (world units). Keep it below the Fade Start of his material.")]
    public float RiseDistance = 45f;

    [Range(0.1f, 3f)]
    [Tooltip("How much of the screen WIDTH he fills once he is up. 1 = the whole width.")]
    public float RiseScreenFill = 0.7f;

    [Header("3 - Loom (he towers over the arena)")]
    [Min(0f)]
    [Tooltip("Seconds he stays there, shaking, before he attacks.")]
    public float LoomTime = 0.55f;

    [Header("4 - Lunge (at the lens)")]
    [Min(0.05f)]
    [Tooltip("Seconds from the loom to the lens. Short = violent.")]
    public float LungeDuration = 0.65f;

    [Min(1f)]
    [Tooltip("Distance in front of the camera where the boss stops for his dying payoff.")]
    public float StopDistanceFromCamera = 9f;

    [Range(0.1f, 4f)]
    [Tooltip("How much of the screen WIDTH he fills at the lens. Above 1 = he swallows the screen.")]
    public float LungeScreenFill = 1.6f;

    [Header("5 - Dying Payoff (at lens)")]
    [Min(0.05f)]
    [Tooltip("Seconds spent playing the dying style at the lens before hit-stop.")]
    public float DyingDuration = 0.75f;

    [Min(0f)]
    [Tooltip("Brief silent freeze-frame right before the explosion.")]
    public float HitStopDuration = 0.10f;

    [ColorUsage(true, true)]
    [Tooltip("Color the boss drains toward during its dying payoff.")]
    public Color DrainColor = new Color(0.85f, 0.92f, 1f, 1f);

    [Min(0.01f)]
    [Tooltip("Target scale multiplier for Implode style.")]
    public float ImplodeMinScale = 0.08f;

    [Min(0.1f)]
    [Tooltip("Peak scale multiplier for InflatePop style.")]
    public float InflateMaxScale = 1.55f;

    [Min(0f)]
    [Tooltip("Tremble amplitude at the lens during the dying payoff.")]
    public float DyingTremble = 0.45f;

    [Header("BOOM & Settle")]
    [Min(0f)]
    [Tooltip("Peak camera shake amplitude at explosion.")]
    public float ShakeStrength = 1.6f;

    [Min(0f)]
    [Tooltip("The same shake in degrees of rotation. This is the part you feel on the wide shot (the arena is hundreds of units away).")]
    public float ShakeDegrees = 1.4f;

    [Min(0f)]
    [Tooltip("Duration of decaying camera shake after explosion.")]
    public float ShakeDuration = 0.55f;

    [Range(0f, 1f)]
    [Tooltip("Shake strength multiplier when GameSettings.Flashes is off.")]
    public float FlashesOffShakeScale = 0.35f;

    [Range(0f, 1f)]
    [Tooltip("Peak white flash alpha at explosion when GameSettings.Flashes is on.")]
    public float ImpactFlashAlpha = 0.85f;

    [Min(0.01f)]
    [Tooltip("Seconds for the impact flash to fade back to zero.")]
    public float ImpactFlashFadeTime = 0.45f;

    [Min(0f)]
    [Tooltip("Seconds held on the wide lit arena after explosion before opening the End Card.")]
    public float PostExplodeHold = 0.65f;

    [Tooltip("Element tint used for the explosion VFX.")]
    public PowerUpType ExplosionTint = PowerUpType.Fire;

    /// <summary>Upper-bound duration of Play() so LevelManager can hold scene loading safely.</summary>
    public float EstimatedTotalDuration =>
        RumbleTime + RiseTime + LoomTime + LungeDuration + DyingDuration + HitStopDuration + Mathf.Max(ShakeDuration, ImpactFlashFadeTime) + PostExplodeHold;

    private static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int HeatBurnColorId = Shader.PropertyToID("_HeatBurnColor");
    private static readonly int TintId = Shader.PropertyToID("_Tint");

    private Renderer[] _renderers;
    private ParticleSystem[] _particles;
    private bool[] _hasEdge;
    private bool[] _hasBase;
    private bool[] _hasColor;
    private bool[] _hasHeatBurn;
    private bool[] _hasTint;
    private Color[] _baseEdge;
    private Color[] _baseBase;
    private Color[] _baseColor;
    private Color[] _baseHeatBurn;
    private Color[] _baseTint;
    private MaterialPropertyBlock _mpb;
    private bool _cached;

    private Vector3 _initialScale = Vector3.one;
    private Vector3 _initialPos;
    private Quaternion _initialRot = Quaternion.identity;
    private Vector3 _localVisualCenter;
    private Vector3 _localVisualSize = Vector3.one;

    // the lens, measured when the finale starts
    private Vector3 _viewPos;
    private Quaternion _viewRot = Quaternion.identity;
    private float _halfWidthPerUnit;    // half of the screen width, 1 unit in front of the camera
    private float _halfHeightPerUnit;

    private bool _boiling;
    private float _boilElapsed;
    private Vector3 _lastBoilOffset;
    private Vector3 _prevPosWithBoil;
    private bool _playing;

    private void Awake()
    {
        if (BossRoot == null)
        {
            Debug.LogWarning("BossDefeatFinale: BossRoot is not assigned.", this);
            return;
        }

        CacheBoss();
    }

    // Start, not Awake: every Awake is done, so a boss that builds or resizes himself in Awake has his final size
    private void Start()
    {
        if (BossRoot != null) MeasureBoss();
    }

    // the middle and the size of what we see of him, in the space of BossRoot
    private void MeasureBoss()
    {
        Bounds visualBounds = new Bounds();
        bool hasVisualBounds = false;
        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer vr = _renderers[i];
            if (vr == null || !vr.gameObject.activeInHierarchy || vr is ParticleSystemRenderer) continue;
            if (!hasVisualBounds) { visualBounds = vr.bounds; hasVisualBounds = true; }
            else visualBounds.Encapsulate(vr.bounds);
        }

        if (!hasVisualBounds) return;

        Vector3 scale = BossRoot.lossyScale;
        _localVisualCenter = BossRoot.InverseTransformPoint(visualBounds.center);
        _localVisualSize = new Vector3(
            visualBounds.size.x / Mathf.Max(Mathf.Abs(scale.x), 0.0001f),
            visualBounds.size.y / Mathf.Max(Mathf.Abs(scale.y), 0.0001f),
            visualBounds.size.z / Mathf.Max(Mathf.Abs(scale.z), 0.0001f));
    }

    private void CacheBoss()
    {
        if (_cached || BossRoot == null) return;
        _cached = true;

        _initialPos = BossRoot.position;
        _initialRot = BossRoot.rotation;
        _initialScale = BossRoot.localScale;

        _renderers = BossRoot.GetComponentsInChildren<Renderer>(true);
        _particles = BossRoot.GetComponentsInChildren<ParticleSystem>(true);
        _mpb = new MaterialPropertyBlock();

        int count = _renderers.Length;
        _hasEdge = new bool[count];
        _hasBase = new bool[count];
        _hasColor = new bool[count];
        _hasHeatBurn = new bool[count];
        _hasTint = new bool[count];
        _baseEdge = new Color[count];
        _baseBase = new Color[count];
        _baseColor = new Color[count];
        _baseHeatBurn = new Color[count];
        _baseTint = new Color[count];

        for (int i = 0; i < count; i++)
        {
            Renderer r = _renderers[i];
            if (r == null) continue;

            Material mat = r.sharedMaterial;
            if (mat == null) continue;

            if (mat.HasProperty(EdgeColorId))
            {
                _hasEdge[i] = true;
                _baseEdge[i] = mat.GetColor(EdgeColorId);
            }
            if (mat.HasProperty(BaseColorId))
            {
                _hasBase[i] = true;
                _baseBase[i] = mat.GetColor(BaseColorId);
            }
            if (mat.HasProperty(ColorId))
            {
                _hasColor[i] = true;
                _baseColor[i] = mat.GetColor(ColorId);
            }
            if (mat.HasProperty(HeatBurnColorId))
            {
                _hasHeatBurn[i] = true;
                _baseHeatBurn[i] = mat.GetColor(HeatBurnColorId);
            }
            if (mat.HasProperty(TintId))
            {
                _hasTint[i] = true;
                _baseTint[i] = mat.GetColor(TintId);
            }
        }
    }

    /// <summary>
    /// Called when the arena light wave starts: hides the boss until his entrance (or boils him, if Hide During Reveal is off).
    /// </summary>
    public void BeginBoil()
    {
        if (BossRoot == null || _playing) return;
        if (!_cached) CacheBoss();

        if (HideDuringReveal)
        {
            SetRenderersVisible(false);
            return;
        }

        if (!BoilDuringWave) return;

        _boiling = true;
        _boilElapsed = 0f;
        _lastBoilOffset = Vector3.zero;
        _prevPosWithBoil = BossRoot.position;
    }

    private void LateUpdate()
    {
        if (!_boiling || BossRoot == null) return;

        _boilElapsed += Time.deltaTime;
        float k = Mathf.Clamp01(_boilElapsed / 2.5f);
        float riseProgress = k * k * (3f - 2f * k);

        // Preserve any external Y sink (such as HeatWave.CoolDown) while cleanly offsetting boil.
        Vector3 current = BossRoot.position;
        float baseX = Mathf.Approximately(current.x, _prevPosWithBoil.x) ? current.x - _lastBoilOffset.x : current.x;
        float baseY = Mathf.Approximately(current.y, _prevPosWithBoil.y) ? current.y - _lastBoilOffset.y : current.y;
        float baseZ = Mathf.Approximately(current.z, _prevPosWithBoil.z) ? current.z - _lastBoilOffset.z : current.z;

        float jitterAmp = BoilJitter * (0.35f + 0.65f * riseProgress);
        float jx = Mathf.Sin(_boilElapsed * 47f) * jitterAmp;
        float jy = Mathf.Cos(_boilElapsed * 53f + 0.9f) * jitterAmp * 0.65f;
        float jz = Mathf.Sin(_boilElapsed * 41f + 2.1f) * jitterAmp * 0.35f;

        Vector3 offset = new Vector3(jx, BoilRise * riseProgress + jy, jz);
        Vector3 nextPos = new Vector3(baseX + offset.x, baseY + offset.y, baseZ + offset.z);
        BossRoot.position = nextPos;
        _lastBoilOffset = offset;
        _prevPosWithBoil = nextPos;

        float pulse = 0.5f + 0.5f * Mathf.Sin(_boilElapsed * BoilPulseSpeed);
        ApplyEmberBoost(1f + pulse * 0.85f * riseProgress);
    }

    /// <summary>
    /// Rumble, rise, loom, lunge, dying payoff at the lens, and explosion into the wide lit arena.
    /// </summary>
    public IEnumerator Play(CinemachineCamera cam, Vector3 camBasePos, Quaternion camRot, CanvasGroup flashGroup)
    {
        if (BossRoot == null || _playing)
            yield break;

        if (!_cached) CacheBoss();

        _playing = true;
        _boiling = false;

        if (OptionalHeatWave != null)
            OptionalHeatWave.enabled = false;

        CinemachineBrain brain = cam != null ? CinemachineCore.FindPotentialTargetBrain(cam) : null;
        MeasureLens(brain != null ? brain.OutputCamera : Camera.main, camBasePos, camRot);

        float calm = GameSettings.Flashes ? 1f : FlashesOffShakeScale;
        SetRenderersVisible(false);

        // 1) RUMBLE: nothing on screen, only the tremor that grows
        for (float t = 0f; t < RumbleTime; t += Time.deltaTime)
        {
            float k = t / RumbleTime;
            ShakeCamera(cam, camBasePos, camRot, t, 0f, RumbleDegrees * k * calm);
            yield return null;
        }

        // 2) RISE: from just under the screen to the middle, fast then slower, like something very heavy
        float riseScale = ScaleToFill(RiseScreenFill, RiseDistance);
        float bossHalfHeight = _localVisualSize.y * _initialScale.y * riseScale * 0.5f;
        float below = -(_halfHeightPerUnit * RiseDistance + bossHalfHeight);

        PlaceBoss(riseScale, RiseDistance, below, Vector3.zero);
        SetRenderersVisible(true);

        float riseDur = Mathf.Max(RiseTime, 0.05f);
        for (float t = 0f; t < riseDur; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / riseDur);
            float eased = 1f - (1f - k) * (1f - k) * (1f - k);

            PlaceBoss(riseScale, RiseDistance, below * (1f - eased), Vector3.zero);
            ShakeCamera(cam, camBasePos, camRot, RumbleTime + t, 0f, RumbleDegrees * (1f - 0.6f * k) * calm);
            yield return null;
        }

        // 3) LOOM: he shakes harder and burns brighter
        for (float t = 0f; t < LoomTime; t += Time.deltaTime)
        {
            float k = t / LoomTime;
            Vector3 rage = new Vector3(Mathf.Sin(t * 71f), Mathf.Cos(t * 83f), 0f) * (RiseDistance * 0.012f * k);

            PlaceBoss(riseScale, RiseDistance, 0f, rage);
            ApplyEmberBoost(1f + 0.8f * k);
            ShakeCamera(cam, camBasePos, camRot, RumbleTime + riseDur + t, 0f, RumbleDegrees * 0.4f * calm);
            yield return null;
        }

        // 4) LUNGE: the part of the screen he fills grows faster and faster
        Sfx.Play(SfxType.BossLunge);
        ResetCamera(cam, camBasePos, camRot);

        float lungeDur = Mathf.Max(LungeDuration, 0.05f);
        for (float t = 0f; t < lungeDur; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / lungeDur);
            float moveK = k * k;
            float distance = Mathf.Lerp(RiseDistance, StopDistanceFromCamera, moveK);
            float fill = Mathf.Lerp(RiseScreenFill, LungeScreenFill, moveK);

            PlaceBoss(ScaleToFill(fill, distance), distance, 0f, Vector3.zero);
            yield return null;
        }

        Vector3 lensPoint = _viewPos + _viewRot * Vector3.forward * StopDistanceFromCamera;
        Vector3 lungeEndScale = _initialScale * ScaleToFill(LungeScreenFill, StopDistanceFromCamera);
        BossRoot.localScale = lungeEndScale;
        BossRoot.position = lensPoint - BossRoot.TransformVector(_localVisualCenter);

        // 5) Dying payoff right in front of the lens
        float dyingDur = Mathf.Max(DyingDuration, 0.05f);
        for (float t = 0f; t < dyingDur; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / dyingDur);
            ApplyDrainColor(k);

            float trembleAmp = DyingTremble * k * k;
            Vector3 tremble = new Vector3(
                Mathf.Sin(t * 79f),
                Mathf.Cos(t * 97f),
                Mathf.Sin(t * 61f)) * trembleAmp;

            float scaleMul = 1f;
            bool visible = true;

            switch (Style)
            {
                case DefeatStyle.Implode:
                    scaleMul = Mathf.Lerp(1f, ImplodeMinScale, k * k);
                    break;

                case DefeatStyle.Shatter:
                    scaleMul = Mathf.Lerp(1f, 1.25f, k);
                    tremble *= 1.5f;
                    break;

                case DefeatStyle.InflatePop:
                    scaleMul = Mathf.Lerp(1f, InflateMaxScale, Smooth(k));
                    ApplyDrainColor(k * (0.65f + 0.35f * Mathf.Sin(t * 28f)));
                    break;

                case DefeatStyle.GlitchDissolve:
                    float stepTime = Mathf.Floor(t * 24f);
                    float gx = Mathf.Sin(stepTime * 19.3f);
                    float gy = Mathf.Cos(stepTime * 31.7f);
                    float gz = Mathf.Sin(stepTime * 43.1f);
                    tremble = new Vector3(gx, gy, gz) * (DyingTremble * (0.6f + 1.4f * k));
                    scaleMul = (stepTime % 2f == 0f) ? Mathf.Lerp(1f, 0.55f, k) : Mathf.Lerp(1.1f, 1.35f, k);
                    visible = !(k > 0.45f && ((int)stepTime % 4 == 0));
                    break;
            }

            SetRenderersVisible(visible);
            BossRoot.localScale = lungeEndScale * scaleMul;
            BossRoot.position = lensPoint - BossRoot.TransformVector(_localVisualCenter) + tremble;
            yield return null;
        }

        // Hold final dying pose during tense hit-stop
        SetRenderersVisible(true);
        ApplyDrainColor(1f);
        BossRoot.localScale = lungeEndScale * FinalPreBoomScale();
        BossRoot.position = lensPoint - BossRoot.TransformVector(_localVisualCenter);

        for (float t = 0f; t < HitStopDuration; t += Time.deltaTime)
            yield return null;

        // 6) BOOM
        StopBossParticles();
        BossRoot.gameObject.SetActive(false);

        Sfx.Play(SfxType.BossExplode);
        Vfx.PlayTinted(VfxType.GroundPoundImpact, lensPoint, Quaternion.identity, ExplosionTint);
        Vfx.PlayTinted(VfxType.PowerUpCollect, lensPoint, Quaternion.identity, ExplosionTint);

        bool flashes = GameSettings.Flashes;
        float effectiveShake = flashes ? ShakeStrength : ShakeStrength * FlashesOffShakeScale;

        if (flashes && flashGroup != null)
            flashGroup.alpha = ImpactFlashAlpha;

        float impactTime = Mathf.Max(ShakeDuration, flashes ? ImpactFlashFadeTime : 0f);
        for (float t = 0f; t < impactTime; t += Time.deltaTime)
        {
            if (flashes && flashGroup != null)
            {
                float flashK = Mathf.Clamp01(t / Mathf.Max(ImpactFlashFadeTime, 0.01f));
                flashGroup.alpha = Mathf.Lerp(ImpactFlashAlpha, 0f, flashK);
            }

            if (ShakeDuration > 0f)
            {
                float shakeK = 1f - Mathf.Clamp01(t / ShakeDuration);
                float falloff = shakeK * shakeK;
                ShakeCamera(cam, camBasePos, camRot, t, effectiveShake * falloff, ShakeDegrees * calm * falloff);
            }

            yield return null;
        }

        if (flashes && flashGroup != null)
            flashGroup.alpha = 0f;

        ResetCamera(cam, camBasePos, camRot);

        // 7) Settle on the wide lit arena
        for (float t = 0f; t < PostExplodeHold; t += Time.deltaTime)
            yield return null;

        _playing = false;
    }

    // ---------- the lens ----------

    // how much the camera REALLY shows (its shape, its lens and its gate are all counted)
    private void MeasureLens(Camera view, Vector3 fallbackPos, Quaternion fallbackRot)
    {
        if (view == null)
        {
            _viewPos = fallbackPos;
            _viewRot = fallbackRot;
            _halfHeightPerUnit = 0.33f;
            _halfWidthPerUnit = 0.58f;
            return;
        }

        _viewPos = view.transform.position;
        _viewRot = view.transform.rotation;

        const float probe = 10f;
        Vector3 center = view.ViewportToWorldPoint(new Vector3(0.5f, 0.5f, probe));
        _halfWidthPerUnit = Vector3.Distance(center, view.ViewportToWorldPoint(new Vector3(1f, 0.5f, probe))) / probe;
        _halfHeightPerUnit = Vector3.Distance(center, view.ViewportToWorldPoint(new Vector3(0.5f, 1f, probe))) / probe;
    }

    // the scale multiplier that makes the boss fill this part of the screen width at this distance
    private float ScaleToFill(float fill, float distance)
    {
        float width = Mathf.Max(_localVisualSize.x * Mathf.Abs(_initialScale.x), 0.01f);
        return fill * 2f * _halfWidthPerUnit * distance / width;
    }

    // puts the MIDDLE of the boss in front of the lens, "up" units above the middle of the screen
    private void PlaceBoss(float scale, float distance, float up, Vector3 offset)
    {
        BossRoot.localScale = _initialScale * scale;
        Vector3 point = _viewPos + _viewRot * (new Vector3(0f, up, distance) + offset);
        BossRoot.position = point - BossRoot.TransformVector(_localVisualCenter);
    }

    private static void ShakeCamera(CinemachineCamera cam, Vector3 basePos, Quaternion baseRot, float time, float units, float degrees)
    {
        if (cam == null) return;

        float x = (Mathf.PerlinNoise(time * 32f, 0f) - 0.5f) * 2f;
        float y = (Mathf.PerlinNoise(0f, time * 32f) - 0.5f) * 2f;

        cam.transform.SetPositionAndRotation(
            basePos + baseRot * new Vector3(x * units, y * units, 0f),
            baseRot * Quaternion.Euler(y * degrees, x * degrees, 0f));
    }

    private static void ResetCamera(CinemachineCamera cam, Vector3 basePos, Quaternion baseRot)
    {
        if (cam != null)
            cam.transform.SetPositionAndRotation(basePos, baseRot);
    }

    private float FinalPreBoomScale()
    {
        switch (Style)
        {
            case DefeatStyle.Implode: return ImplodeMinScale;
            case DefeatStyle.Shatter: return 1.25f;
            case DefeatStyle.InflatePop: return InflateMaxScale;
            case DefeatStyle.GlitchDissolve: return 0.7f;
            default: return 1f;
        }
    }

    private void ApplyEmberBoost(float multiplier)
    {
        if (_renderers == null) return;

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer r = _renderers[i];
            if (r == null) continue;

            bool any = false;
            _mpb.Clear();

            if (_hasEdge[i]) { _mpb.SetColor(EdgeColorId, ScaleRgb(_baseEdge[i], multiplier)); any = true; }
            if (_hasBase[i]) { _mpb.SetColor(BaseColorId, ScaleRgb(_baseBase[i], multiplier)); any = true; }
            if (_hasColor[i]) { _mpb.SetColor(ColorId, ScaleRgb(_baseColor[i], multiplier)); any = true; }
            if (_hasHeatBurn[i]) { _mpb.SetColor(HeatBurnColorId, ScaleRgb(_baseHeatBurn[i], multiplier)); any = true; }
            if (_hasTint[i]) { _mpb.SetColor(TintId, ScaleRgb(_baseTint[i], multiplier)); any = true; }

            if (any) r.SetPropertyBlock(_mpb);
        }
    }

    private void ApplyDrainColor(float k)
    {
        if (_renderers == null) return;
        float drain = Mathf.Clamp01(k);

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer r = _renderers[i];
            if (r == null) continue;

            bool any = false;
            _mpb.Clear();

            if (_hasEdge[i]) { _mpb.SetColor(EdgeColorId, Color.Lerp(_baseEdge[i], DrainColor, drain)); any = true; }
            if (_hasBase[i]) { _mpb.SetColor(BaseColorId, Color.Lerp(_baseBase[i], DrainColor, drain)); any = true; }
            if (_hasColor[i]) { _mpb.SetColor(ColorId, Color.Lerp(_baseColor[i], DrainColor, drain)); any = true; }
            if (_hasHeatBurn[i]) { _mpb.SetColor(HeatBurnColorId, Color.Lerp(_baseHeatBurn[i], DrainColor, drain)); any = true; }
            if (_hasTint[i]) { _mpb.SetColor(TintId, Color.Lerp(_baseTint[i], DrainColor, drain)); any = true; }

            if (any) r.SetPropertyBlock(_mpb);
        }
    }

    private void ClearPropertyBlocks()
    {
        if (_renderers == null) return;

        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] != null)
                _renderers[i].SetPropertyBlock(null);
        }
    }

    private void SetRenderersVisible(bool visible)
    {
        if (_renderers == null) return;

        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] != null && _renderers[i].enabled != visible)
                _renderers[i].enabled = visible;
        }
    }

    private void StopBossParticles()
    {
        if (_particles == null) return;

        for (int i = 0; i < _particles.Length; i++)
        {
            if (_particles[i] != null)
                _particles[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private static Color ScaleRgb(Color c, float scale)
    {
        return new Color(c.r * scale, c.g * scale, c.b * scale, c.a);
    }

    private static float Smooth(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    [ContextMenu("Test Finale Now (Play Mode)")]
    private void TestFinaleNow()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("BossDefeatFinale: enter Play Mode before testing.", this);
            return;
        }

        if (BossRoot == null)
        {
            Debug.LogWarning("BossDefeatFinale: assign BossRoot first.", this);
            return;
        }

        if (!_cached) CacheBoss();

        StopAllCoroutines();
        _playing = false;
        _boiling = false;

        BossRoot.gameObject.SetActive(true);
        BossRoot.SetPositionAndRotation(_initialPos, _initialRot);
        BossRoot.localScale = _initialScale;
        SetRenderersVisible(true);
        ClearPropertyBlocks();

        StartCoroutine(RunContextTest());
    }

    private IEnumerator RunContextTest()
    {
        BeginBoil();
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            yield return null;

        CinemachineCamera cam = FindFirstObjectByType<CinemachineCamera>();
        Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
        Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
        if (cam != null)
        {
            cam.Follow = null;
            cam.LookAt = null;
        }

        PowerUnlockCeremony ceremony = FindFirstObjectByType<PowerUnlockCeremony>();
        CanvasGroup flash = ceremony != null ? ceremony.FlashGroup : null;

        yield return Play(cam, camPos, camRot, flash);
    }
}
