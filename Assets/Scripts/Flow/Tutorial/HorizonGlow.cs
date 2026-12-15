using UnityEngine;

// HorizonGlow: a very faint glowing band far away behind the level, so the void has a bottom and feels deep.
// Put it on a parent object: every MeshRenderer below it is one band (the look of BG_HorizonGlow, shader Elemento/Props/SoftGlow).
//
// How bright:
//   - before the climax: Brightness (a small part of the climax look), times Motes By X of AmbientMotes (pitch black at the start),
//     and a bit more where the ball is in a lit part of the route (the world light of TutorialLightDirector).
//   - at the climax: each band rises to the full Climax look when the light wave reaches it.
//   - the title view: gone (it fades out with the motes).
// Each band gets its own copy of the material at the start, so the material asset is never changed.
//
// MORE / LESS: Brightness (before the climax), Climax Color (the full look).
[DisallowMultipleComponent]
public class HorizonGlow : MonoBehaviour
{
    public AmbientMotes Motes;
    public TutorialLightDirector Lights;

    [Tooltip("The full look of the bands, at the climax. Cold cyan. Above 1 = it blooms.")]
    [ColorUsage(false, true)] public Color ClimaxColor = new Color(0.25f, 0.5f, 0.62f, 1f);
    [Tooltip("Before the climax: this part of the climax look. 0.03 = barely there.")]
    [Range(0f, 0.3f)] public float Brightness = 0.03f;
    [Tooltip("How much the world light of the route adds. The world light is about 0.06 at the end of the walk, 0.16 after the base gate.")]
    [Range(0f, 30f)] public float FollowWorldLight = 10f;
    [Tooltip("Seconds for a band to rise to the climax look once the light wave reaches it.")]
    [Min(0.1f)] public float ClimaxRise = 2.5f;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int WaveId = Shader.PropertyToID("_ElementoWave");
    private static readonly int WaveLookId = Shader.PropertyToID("_ElementoWaveLook");

    private MeshRenderer[] _bands;
    private Material[] _looks;
    private float[] _climax;
    private bool _ready;

    private void Start()
    {
        _bands = GetComponentsInChildren<MeshRenderer>(true);
        if (Motes == null || Lights == null || _bands.Length == 0)
        {
            Debug.LogWarning("HorizonGlow: Motes, Lights or the bands are missing, no horizon.", this);
            enabled = false;
            return;
        }

        _looks = new Material[_bands.Length];
        _climax = new float[_bands.Length];
        for (int i = 0; i < _bands.Length; i++)
        {
            _looks[i] = new Material(_bands[i].sharedMaterial);   // its own copy: the asset is never changed
            _bands[i].sharedMaterial = _looks[i];
            _bands[i].enabled = false;
        }
        _ready = true;
    }

    private void OnDestroy()
    {
        if (_looks == null) return;
        for (int i = 0; i < _looks.Length; i++)
        {
            if (_looks[i] != null) Destroy(_looks[i]);
        }
    }

    private void LateUpdate()
    {
        if (!_ready) return;

        bool waving = Shader.GetGlobalVector(WaveLookId).x > 0.5f;
        Vector4 wave = Shader.GetGlobalVector(WaveId);
        float before = Brightness * Motes.Fade * (1f + FollowWorldLight * Lights.WorldLight);

        for (int i = 0; i < _bands.Length; i++)
        {
            // the wave reached this band: it rises to the climax look
            if (waving && _bands[i].bounds.SqrDistance(wave) < wave.w * wave.w)
                _climax[i] = Mathf.MoveTowards(_climax[i], 1f, Time.deltaTime / ClimaxRise);

            float level = Mathf.Lerp(Mathf.Min(before, 1f), 1f, Mathf.SmoothStep(0f, 1f, _climax[i])) * Motes.TitleLeft;
            bool on = level > 0.0005f;
            if (_bands[i].enabled != on) _bands[i].enabled = on;   // off = not drawn at all
            if (!on) continue;

            // only the color is scaled: the shader also multiplies by alpha, so scaling both would square the level
            Color look = ClimaxColor * level;
            look.a = 1f;
            _looks[i].SetColor(ColorId, look);
        }
    }
}
