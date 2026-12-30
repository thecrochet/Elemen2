using UnityEngine;
using UnityEngine.VFX;

// HubMotes: a box of tiny floating specks. It uses the graph of the tutorial (VFX_AmbientMotes), without its wisps and its wave.
// One object for the lobby (Zone empty: always a little light, more with each opened world)
// and one per world (Zone = its HubSocketGlow: nothing at all before the world opens, so a closed world stays dead).
// The hats of the music make them twinkle a bit more. Nothing flashes.
[RequireComponent(typeof(VisualEffect))]
[DisallowMultipleComponent]
public class HubMotes : MonoBehaviour
{
    [Tooltip("The world they belong to. Empty = the lobby and the void.")]
    public HubSocketGlow Zone;

    [Tooltip("Size of the box (world units), around this object.")]
    public Vector3 BoxSize = new Vector3(110f, 50f, 110f);
    [Tooltip("The graph holds 4000 at most.")]
    [Range(0, 4000)] public int Count = 1500;
    public Vector2 MoteSize = new Vector2(0.03f, 0.08f);
    public Vector2 MoteSpeed = new Vector2(0.1f, 0.4f);
    [ColorUsage(false, true)] public Color MoteColor = new Color(1f, 1.8f, 2.2f, 1f);

    [Header("Brightness")]
    [Tooltip("Lobby: no world opened. World: not used (closed = 0).")]
    [Range(0f, 2f)] public float DimBrightness = 0.12f;
    [Range(0f, 2f)] public float LitBrightness = 0.5f;
    [Range(0f, 1f)] public float Twinkle = 0.6f;
    [Tooltip("How much the music adds to the brightness.")]
    [Range(0f, 1f)] public float MusicReact = 0.4f;

    private static readonly int MotesEventId = Shader.PropertyToID("OnMotes");
    private static readonly int CountId = Shader.PropertyToID("spawnCount");
    private static readonly int BoxMinId = Shader.PropertyToID("BoxMin");
    private static readonly int BoxSizeId = Shader.PropertyToID("BoxSize");
    private static readonly int MoteSizeId = Shader.PropertyToID("MoteSize");
    private static readonly int MoteSpeedId = Shader.PropertyToID("MoteSpeed");
    private static readonly int MoteColorId = Shader.PropertyToID("MoteColor");
    private static readonly int BrightnessId = Shader.PropertyToID("Brightness");
    private static readonly int ClockId = Shader.PropertyToID("Clock");
    private static readonly int TwinkleId = Shader.PropertyToID("Twinkle");
    private static readonly int WaveId = Shader.PropertyToID("Wave");

    // globals of ElementoMusicEngine
    private static readonly int HighId = Shader.PropertyToID("_AudioHigh");
    private static readonly int MidId = Shader.PropertyToID("_AudioMid");
    private static readonly int ScaleId = Shader.PropertyToID("_AudioVisualScale");

    private VisualEffect _effect;
    private Renderer _renderer;
    private float _music;
    private bool _spawned;

    private void Start()
    {
        _effect = GetComponent<VisualEffect>();
        _renderer = GetComponent<Renderer>();

        if (_effect.visualEffectAsset == null)
        {
            Debug.LogWarning("HubMotes: the graph VFX_AmbientMotes is missing.", this);
            enabled = false;
        }
    }

    private void OnDisable()
    {
        _spawned = false;   // a disabled effect loses its specks
    }

    private void Spawn()
    {
        _spawned = true;
        _effect.SetVector3(BoxMinId, transform.position - BoxSize * 0.5f);
        _effect.SetVector3(BoxSizeId, BoxSize);
        _effect.SetVector2(MoteSizeId, MoteSize);
        _effect.SetVector2(MoteSpeedId, MoteSpeed);
        _effect.SetVector3(MoteColorId, new Vector3(MoteColor.r, MoteColor.g, MoteColor.b));
        _effect.SetFloat(TwinkleId, Twinkle);
        _effect.SetVector4(WaveId, Vector4.zero);

        _effect.Reinit();
        VFXEventAttribute spawn = _effect.CreateVFXEventAttribute();
        spawn.SetFloat(CountId, Mathf.Clamp(Count, 0, 4000));
        _effect.SendEvent(MotesEventId, spawn);
    }

    private void Update()
    {
        float alive = HubLightDirector.Instance != null ? HubLightDirector.Instance.Alive : 0f;
        float brightness = Zone != null ? LitBrightness * Zone.Lit * Uncovered() : Mathf.Lerp(DimBrightness, LitBrightness, alive) * Sky();

        // a closed world: nothing is drawn, nothing is computed
        bool on = brightness > 0.001f;
        _renderer.enabled = on;
        _effect.pause = !on;
        if (!on) return;

        if (!_spawned) Spawn();

        // up fast, down slowly: it breathes, it does not blink
        float heard = Mathf.Clamp01(Shader.GetGlobalFloat(HighId) * 0.6f + Shader.GetGlobalFloat(MidId) * 0.4f);
        _music = Mathf.Lerp(_music, heard, Time.deltaTime * (heard > _music ? 8f : 2f));

        float react = MusicReact * _music * Shader.GetGlobalFloat(ScaleId);
        _effect.SetFloat(BrightnessId, brightness * (1f + react));
        _effect.SetFloat(ClockId, Time.time);
    }

    private static float Sky()
    {
        return HubLightDirector.Instance != null ? HubLightDirector.Instance.SkyLight : 1f;
    }

    // behind the title and during the reveal: nothing before the circle of light is here
    private float Uncovered()
    {
        return HubLightDirector.Instance != null ? HubLightDirector.Instance.UncoveredAt(transform.position) : 1f;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.6f);
        Gizmos.DrawWireCube(transform.position, BoxSize);
    }
#endif
}
