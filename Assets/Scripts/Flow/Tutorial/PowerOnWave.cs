using UnityEngine;

// PowerOnWave: a wave of light that runs out from a point and powers the level on, in order.
// It is drawn by the NeonGrid shader from a few global values, so no object of the level needs a script.
//   - floors, walls, slopes: a bright line runs along them, and what is behind it stays lit
//   - props (materials with Light Group = 1): the whole object flickers on when the wave reaches it, each a bit late (a cascade)
// In a level with a TutorialLightDirector it lights the dark world. In a normal level only the bright front is seen.
//
// Put one in the scene and drag it into PowerUnlockCeremony > Wave. It is off until Play is called, and off again when the scene closes.
[DisallowMultipleComponent]
public class PowerOnWave : MonoBehaviour
{
    [Header("The run")]
    [Tooltip("How far the wave goes (world units). It must reach the far end of the level.")]
    [Min(1f)] public float Reach = 420f;
    [Tooltip("Seconds to get there.")]
    [Min(0.1f)] public float Duration = 4f;
    [Tooltip("1 = steady speed. 2 = slow at first, then faster and faster.")]
    [Range(1f, 4f)] public float SpeedUp = 1.7f;

    [Header("The front")]
    [Tooltip("Cold white-cyan.")]
    [ColorUsage(false, true)] public Color FrontColor = new Color(0.75f, 1f, 1.15f, 1f);
    [Tooltip("Length of the bright part behind the front (world units).")]
    [Min(0.1f)] public float FrontLength = 16f;
    [Tooltip("Strength of the bright part.")]
    [Min(0f)] public float FrontStrength = 3f;

    [Header("Props")]
    [Tooltip("A prop wakes up at most this late after the wave (world units of the wave). Each prop has its own delay.")]
    [Min(0f)] public float PropDelay = 25f;

    [Header("Far camera")]
    [Tooltip("On = what is lit ignores the distance fade of NeonGrid, so the whole level stays visible when the camera is very far.")]
    public bool SeenFromFar = true;

    public bool IsPlaying { get; private set; }

    // Where the wave started and how far its front is now (world units). Read by HeatWave to rebuild the melted level.
    public Vector3 Origin => _origin;
    public float Radius { get; private set; }

    private static readonly int WaveId = Shader.PropertyToID("_ElementoWave");
    private static readonly int LookId = Shader.PropertyToID("_ElementoWaveLook");
    private static readonly int TintId = Shader.PropertyToID("_ElementoWaveTint");

    private Vector3 _origin;
    private float _time;

    // Shader globals survive "Enter Play Mode without domain reload": always start switched off
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetGlobals()
    {
        Shader.SetGlobalVector(LookId, Vector4.zero);
    }

    private void OnDisable()
    {
        IsPlaying = false;
        Shader.SetGlobalVector(LookId, Vector4.zero);
    }

    public void Play(Vector3 origin)
    {
        if (!isActiveAndEnabled || IsPlaying) return;

        IsPlaying = true;
        _origin = origin;
        _time = 0f;
        Radius = 0f;
        Sfx.Play(SfxType.PowerOnWave);

        Shader.SetGlobalVector(WaveId, new Vector4(origin.x, origin.y, origin.z, 0f));
        Shader.SetGlobalVector(TintId, new Vector4(FrontColor.r, FrontColor.g, FrontColor.b, PropDelay));
        Shader.SetGlobalVector(LookId, new Vector4(1f, FrontLength, FrontStrength, SeenFromFar ? 1f : 0f));
    }

    private void Update()
    {
        if (!IsPlaying) return;

        // it keeps running a bit after the end, so the bright front and the last props are past the last object
        float last = Duration * 1.5f;
        if (_time >= last) return;

        _time = Mathf.Min(_time + Time.deltaTime, last);
        float radius = Reach * Mathf.Pow(_time / Duration, SpeedUp);
        Radius = radius;
        Shader.SetGlobalVector(WaveId, new Vector4(_origin.x, _origin.y, _origin.z, radius));
    }
}
