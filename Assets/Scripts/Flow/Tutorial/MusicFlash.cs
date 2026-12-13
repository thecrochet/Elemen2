using Elemento.Audio;
using UnityEngine;

// MusicFlash: the dark machine reacts to the music.
//   a tick (dry, metallic)  = a short spot of light on something close, sometimes with a few sparks
//   a note (slow, lonely)   = a wide, slow glow farther away
// The spots are the "flash points" of TutorialLightDirector (8 at a time, no garbage).
// It lights the props (materials with "Light Group" = 1). Where there is none, it lights the floor ahead.
// The farther the ball went, the more spots per hit.
[DisallowMultipleComponent]
public class MusicFlash : MonoBehaviour
{
    public ElementoMusicEngine Engine;
    public TutorialLightDirector Lights;
    [Tooltip("Gives the progress along the route.")]
    public TutorialMusic Music;
    [Tooltip("Optional: a spark effect (Looping OFF) that is moved to the spot.")]
    public ParticleSystem Sparks;

    [Header("Ticks")]
    [Tooltip("Number of the layer in the track (0 = the first one).")]
    public int TickLayer = 2;
    [Min(0.1f)] public float TickRadius = 7f;
    [Range(0f, 3f)] public float TickStrength = 1f;
    [Min(0.05f)] public float TickTime = 0.45f;
    [Tooltip("A tick lights something between these distances from the ball.")]
    public Vector2 TickDistance = new Vector2(3f, 16f);
    [Range(0f, 1f)] public float SparkChance = 0.35f;

    [Header("Notes")]
    public int NoteLayer = 3;
    [Min(0.1f)] public float NoteRadius = 18f;
    [Range(0f, 3f)] public float NoteStrength = 0.5f;
    [Min(0.05f)] public float NoteTime = 2.6f;
    public Vector2 NoteDistance = new Vector2(12f, 34f);

    [Header("More and more")]
    [Tooltip("Spots per hit at the beginning and at the end of the route.")]
    [Range(1, 4)] public int SpotsAtStart = 1;
    [Range(1, 4)] public int SpotsAtEnd = 3;
    [Tooltip("Strength when the player turned the Flashes option OFF (the ticks are also slower).")]
    [Range(0f, 1f)] public float SoftStrength = 0.35f;

    private static readonly int LightGroupId = Shader.PropertyToID("_LightGroup");

    private Transform _ball;
    private Vector3[] _props;    // the middle of every prop, found once at the start

    private void Start()
    {
        if (Engine == null || Lights == null || Music == null || Lights.Player == null)
        {
            Debug.LogWarning("MusicFlash: Engine, Lights or Music is missing, the machine will not react to the music.", this);
            enabled = false;
            return;
        }

        _ball = Lights.Player.transform;
        FindProps();
    }

    private void OnEnable()
    {
        if (Engine != null) Engine.OnLayerHit += OnLayerHit;
    }

    private void OnDisable()
    {
        if (Engine != null) Engine.OnLayerHit -= OnLayerHit;
    }

    private void FindProps()
    {
        MeshRenderer[] all = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
        var found = new System.Collections.Generic.List<Vector3>();

        foreach (MeshRenderer part in all)
        {
            Material look = part.sharedMaterial;
            if (look != null && look.HasProperty(LightGroupId) && look.GetFloat(LightGroupId) > 0.5f)
                found.Add(part.bounds.center);
        }

        _props = found.ToArray();
    }

    private void OnLayerHit(int layer)
    {
        if (_ball == null) return;   // Start has not run yet

        bool tick = layer == TickLayer;
        if (!tick && layer != NoteLayer) return;

        bool soft = !GameSettings.Flashes;
        float strength = (tick ? TickStrength : NoteStrength) * (soft ? SoftStrength : 1f);
        float seconds = tick ? (soft ? TickTime * 3f : TickTime) : NoteTime;
        float radius = tick ? TickRadius : NoteRadius;
        Vector2 range = tick ? TickDistance : NoteDistance;

        float wanted = Mathf.Lerp(SpotsAtStart, SpotsAtEnd, Music.Progress);
        int spots = Mathf.FloorToInt(wanted + Random.value);   // 1.5 = one time out of two, 2 spots

        for (int i = 0; i < spots; i++)
        {
            Vector3 spot = PickSpot(range.x, range.y);
            Lights.Flash(spot, radius, strength, seconds);

            if (tick && i == 0 && Sparks != null && Random.value < SparkChance)
            {
                Sparks.transform.position = spot;
                Sparks.Emit(6);
            }
        }
    }

    // A random prop at the right distance. All of them have the same chance (one pass, no list).
    private Vector3 PickSpot(float near, float far)
    {
        Vector3 ball = _ball.position;
        Vector3 chosen = ball;
        int count = 0;

        for (int i = 0; i < _props.Length; i++)
        {
            float dx = _props[i].x - ball.x;
            float dy = _props[i].y - ball.y;
            float distance = dx * dx + dy * dy;
            if (distance < near * near || distance > far * far) continue;

            count++;
            if (Random.Range(0, count) == 0) chosen = _props[i];
        }

        if (count > 0) return chosen;

        // no prop here: a point of the floor, more often ahead than behind
        float step = Random.Range(near, far) * (Random.value < 0.75f ? 1f : -1f);
        Vector3 above = new Vector3(ball.x + step, ball.y + 2f + Mathf.Max(0f, step), 0f);
        if (Physics.Raycast(above, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point + Vector3.back;

        return new Vector3(ball.x + step, ball.y, 0f);
    }
}
