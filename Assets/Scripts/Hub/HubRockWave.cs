using UnityEngine;

// HubRockWave: a row of rocks that blow up one after the other, away from the player (Earth's unlock shot, HubUnlockShot calls Begin).
// Decoration only: the rocks have NO collider and are not DestructibleObjects, the lock does not know them.
//   - world closed           : the rocks are there, behind the pile
//   - Begin()                : each rock bursts when the wave reaches it (its own particles, prepared at start), with a short light
//   - world open / revealed  : no rock
// Built by Elemento > Hub > Build Unlock Shot (D2) > Earth. No allocation per frame.
[DisallowMultipleComponent]
public class HubRockWave : MonoBehaviour
{
    public HubLock Lock;
    [Tooltip("The rocks, from the nearest to the farthest.")]
    public Renderer[] Rocks;
    [Tooltip("The burst of a rock (Looping OFF, Play On Awake OFF). One copy per rock is made at the start, only while the world is closed.")]
    public ParticleSystem Burst;

    [Tooltip("Seconds from the first rock to the last one.")]
    [Min(0f)] public float WaveSeconds = 2.1f;
    [Tooltip("Heard by its real distance to the camera: the wave gets quieter as it goes away.")]
    public SfxType Sound = SfxType.BlockBreak;

    [Header("Light of each burst")]
    [Range(0f, 2f)] public float LightStrength = 0.6f;
    [Min(1f)] public float LightRadius = 12f;
    [Min(0.05f)] public float LightSeconds = 0.6f;

    private ParticleSystem[] _bursts;
    private float[] _at;   // 0 to 1: when the wave reaches each rock
    private int _next;
    private float _time;
    private bool _running;

    private void Awake()
    {
        int count = Rocks != null ? Rocks.Length : 0;
        _at = new float[count];
        if (count == 0 || Rocks[0] == null || Rocks[count - 1] == null)
        {
            if (count > 0) Debug.LogWarning("HubRockWave: the first or the last rock is missing: they all burst together.", this);
            return;
        }

        Vector3 from = Rocks[0].transform.position;
        Vector3 way = Rocks[count - 1].transform.position - from;
        way.y = 0f;
        float length = Mathf.Max(way.sqrMagnitude, 0.01f);
        for (int i = 0; i < count; i++)
        {
            float at = Rocks[i] != null ? Mathf.Clamp01(Vector3.Dot(Rocks[i].transform.position - from, way) / length) : 0f;
            _at[i] = i > 0 ? Mathf.Max(at, _at[i - 1]) : at;
        }
    }

    private void OnEnable()
    {
        if (Lock != null) Lock.Revealed += OnRevealed;
    }

    private void OnDisable()
    {
        if (Lock != null) Lock.Revealed -= OnRevealed;
    }

    // every Awake is done: HubLock has read its save
    private void Start()
    {
        if (!_running) Settle();
    }

    // the copies, once: nothing is created during the shot
    private void MakeBursts()
    {
        if (_bursts != null || Burst == null || Rocks == null) return;

        _bursts = new ParticleSystem[Rocks.Length];
        for (int i = 0; i < Rocks.Length; i++)
            if (Rocks[i] != null) _bursts[i] = Instantiate(Burst, Rocks[i].transform.position, Quaternion.identity, transform);
    }

    // the world is lit with no shot: no rock may stay there
    private void OnRevealed(HubLock hubLock)
    {
        if (!_running) ShowRocks(false);
    }

    public void Begin()
    {
        _running = true;
        _next = 0;
        _time = 0f;
        ShowRocks(true);
    }

    // The end, whatever the moment: open world = no rock, closed world = every rock back
    public void Settle()
    {
        _running = false;
        bool closed = Lock == null || !Lock.IsOpen;
        if (closed) MakeBursts();
        ShowRocks(closed);
    }

    private void Update()
    {
        if (!_running) return;

        while (_next < Rocks.Length && _time >= _at[_next] * WaveSeconds) BlowUp(_next++);
        _time += Time.deltaTime;
        if (_next >= Rocks.Length) _running = false;
    }

    private void BlowUp(int i)
    {
        Renderer rock = Rocks[i];
        if (rock == null) return;

        rock.enabled = false;
        Vector3 place = rock.transform.position;
        Sfx.PlayAt(Sound, place);
        if (_bursts != null && _bursts[i] != null) _bursts[i].Play(true);

        HubLightDirector lights = HubLightDirector.Instance;
        if (lights == null || LightStrength <= 0f) return;
        bool soft = !GameSettings.Flashes;
        lights.Flash(HubLightDirector.FlashUse.Arc, place, LightRadius, LightStrength * (soft ? 0.4f : 1f), LightSeconds, soft);
    }

    private void ShowRocks(bool show)
    {
        if (Rocks == null) return;
        foreach (Renderer rock in Rocks)
            if (rock != null) rock.enabled = show;
    }
}
