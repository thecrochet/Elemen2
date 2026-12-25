using UnityEngine;

// The wall breaking in a power diagram: when the tip of a trajectory (DiagramArc) reaches the wall, sparks fly,
// the cracks flash and a hole opens. The wall is whole again when the trajectory starts over.
// It follows the arc itself, so changing the arc's timing keeps both in sync. Unscaled time.
public class DiagramBurst : MonoBehaviour
{
    [System.Serializable]
    public struct Spray
    {
        public ParticleSystem Particles;

        [Tooltip("How many particles at each hit")]
        [Min(0)] public int Count;
    }

    [System.Serializable]
    public struct Piece
    {
        [Tooltip("A part of the slab. It turns around its own origin: put the origin on the edge that stays in place")]
        public Transform Part;

        [Tooltip("How far it moves when the slab breaks, in units")]
        public Vector3 Move;

        [Tooltip("How far it turns, in degrees")]
        public float Turn;
    }

    [Header("When")]
    [Tooltip("The trajectory that breaks the wall")]
    public DiagramArc Arc;

    [Tooltip("Where the wall is along the trajectory (0 = its start, 1 = its end)")]
    [Range(0.01f, 1f)] public float HitAt = 0.45f;

    [Header("What")]
    public Spray[] Sprays;

    [Tooltip("The glowing cracks (hidden until the hit)")]
    public Renderer Cracks;

    [Tooltip("Hidden until the hit (the dark opening in the wall)")]
    public Renderer Hole;

    [Header("Crack flash")]
    [ColorUsage(false, true)] public Color FlashColour = new Color(4f, 2.4f, 0.8f);
    [ColorUsage(false, true)] public Color GlowColour = new Color(1.1f, 0.5f, 0.02f);

    [Tooltip("Seconds from the white-hot flash to the calm glow")]
    [Min(0.05f)] public float FlashTime = 0.45f;

    [Tooltip("How much the glow breathes after the flash (0 = still)")]
    [Range(0f, 0.5f)] public float Breathing = 0.2f;

    [Header("Pieces that swing open (optional: a floor)")]
    public Piece[] Pieces;

    [Tooltip("Seconds for the pieces to swing open")]
    [Min(0.05f)] public float OpenTime = 0.35f;

    [Header("Shockwave (optional)")]
    [Tooltip("Arcs that spread from the hit one after the other, then stay as a faint mark")]
    public Renderer[] Waves;

    [ColorUsage(false, true)] public Color WaveColour = new Color(0.3f, 1.15f, 0.35f);

    [Tooltip("Seconds for one arc to reach its full size")]
    [Min(0.05f)] public float WaveTime = 0.6f;

    [Tooltip("Seconds between two arcs")]
    [Min(0f)] public float WaveGap = 0.1f;

    [Tooltip("Brightness of the arcs once they have spread (0 = they vanish)")]
    [Range(0f, 1f)] public float WaveRest = 0.4f;

    private static readonly int ColourId = Shader.PropertyToID("_Color");
    private MaterialPropertyBlock _block;
    private bool _open;
    private float _time;
    private Vector3[] _piecePositions;
    private Quaternion[] _pieceTurns;

    private void Awake()
    {
        int count = Pieces != null ? Pieces.Length : 0;
        _piecePositions = new Vector3[count];
        _pieceTurns = new Quaternion[count];

        for (int i = 0; i < count; i++)
        {
            if (Pieces[i].Part == null) continue;
            _piecePositions[i] = Pieces[i].Part.localPosition;
            _pieceTurns[i] = Pieces[i].Part.localRotation;
        }
    }

    private void OnEnable()
    {
        if (_block == null) _block = new MaterialPropertyBlock();
        SetOpen(false);
    }

    private void Update()
    {
        if (Arc == null) return;

        bool hit = Arc.Reveal >= HitAt;
        if (hit != _open) SetOpen(hit);
        if (!_open) return;

        _time += Time.unscaledDeltaTime;
        MovePieces(Mathf.Clamp01(_time / OpenTime));
        SpreadWaves();
        if (Cracks == null) return;

        float t = Mathf.Clamp01(_time / FlashTime);
        Color colour = Color.Lerp(FlashColour, GlowColour, 1f - (1f - t) * (1f - t));
        colour *= 1f - Breathing * (0.5f + 0.5f * Mathf.Sin(_time * 9f)) * t;
        colour.a = 1f;

        _block.SetColor(ColourId, colour);
        Cracks.SetPropertyBlock(_block);
    }

    private void SetOpen(bool open)
    {
        _open = open;
        _time = 0f;

        if (Cracks != null) Cracks.enabled = open;
        if (Hole != null) Hole.enabled = open;
        MovePieces(0f);
        if (Waves != null)
            for (int i = 0; i < Waves.Length; i++)
                if (Waves[i] != null) Waves[i].enabled = false;

        if (!open || Sprays == null) return;

        for (int i = 0; i < Sprays.Length; i++)
            if (Sprays[i].Particles != null)
                Sprays[i].Particles.Emit(Sprays[i].Count);
    }

    // 0 = closed, 1 = open
    private void MovePieces(float t)
    {
        t = 1f - (1f - t) * (1f - t) * (1f - t);

        for (int i = 0; i < _piecePositions.Length; i++)
        {
            Transform part = Pieces[i].Part;
            if (part == null) continue;

            part.localPosition = _piecePositions[i] + Pieces[i].Move * t;
            part.localRotation = _pieceTurns[i] * Quaternion.Euler(0f, 0f, Pieces[i].Turn * t);
        }
    }

    private void SpreadWaves()
    {
        if (Waves == null) return;

        for (int i = 0; i < Waves.Length; i++)
        {
            if (Waves[i] == null) continue;

            float t = Mathf.Clamp01((_time - i * WaveGap) / WaveTime);
            if (t <= 0f) continue;

            float spread = 1f - (1f - t) * (1f - t);
            Waves[i].enabled = true;
            Waves[i].transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 1f, spread);

            Color colour = WaveColour;
            colour.a = Mathf.Lerp(1f, WaveRest, t);
            _block.SetColor(ColourId, colour);
            Waves[i].SetPropertyBlock(_block);
        }
    }
}
