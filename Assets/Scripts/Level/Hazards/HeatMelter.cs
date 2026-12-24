using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

// HEAT MELTER v2: the heat wave EATS every prefab it touches.
//
// ONE component for the whole boss level. Put it on its own root object (for example "BossSystems/HeatMelter"),
// NOT inside Environment or PROPS: the Level Builder may clear those, never an object that has a component.
//
// WHAT GETS EATEN
//   Every prefab inside the containers named in "Root Names" (the ones the Level Builder fills:
//   Environment, Hazards, Interactables, Platforms, Collectibles, PROPS). One table row = one prefab = one bite.
//   Plain empty groups (A/B sub-groups of the table) are walked into, they are never eaten themselves.
//   So a level you rebuild from the Sketcher is covered at once: nothing to drag, nothing to tag.
//   "Extra Roots" adds containers by hand (drag them in), for things you placed yourself.
//
// HOW A BITE LOOKS (three kinds, chosen for you)
//   1) Blocks with the HeatMelt material (shader "Elemento/NeonGridHeatMelt"): the SHADER melts them square by
//      square. This script only switches them off once they are fully gone (After Shader Melt).
//   2) Solid things (a collider you can stand on or hit): they wait until the front has passed their RIGHT edge,
//      then shrink to nothing over "Bite Distance". Fair: nothing vanishes under the ball before the front kills it.
//      A NeonBlock with another material melts like before (its picture squashes and sinks, Sink Depth).
//   3) Things you can't stand on (props, orbs, diamonds, trigger hazards): eaten as soon as the front TOUCHES them,
//      across their width.
//   Then the object is switched off. Optional: an ember burst and a crunch sound at each bite.
//
// RESPAWN (nothing to save)
//   Everything is computed from where the front is right now. After a death the wave goes back, so every object
//   in front of it comes back by itself, with its size. Only objects THIS script switched off are switched back on
//   (a diamond you collected stays collected).
//
// NEVER EATEN
//   Objects with a "HeatProof" component (add it in the Inspector to protect one object), and every object that
//   runs the level itself: CameraZone, Checkpoint, LevelGoal, LevelStart, LevelExitSequence, PowerUnlockCeremony,
//   HeatWave. Checkpoints and Flow are not in the default Root Names anyway.
//
// THE REBUILD (end of the boss)
//   After HeatWave.CoolDown(), the melt line (HeatWave.MeltX) runs back to the left behind the celebration's light wave.
//   Everything this script ate is in front of the line again, so it comes back exactly like after a death:
//   solid things grow back, shader blocks are switched on and the shader regrows their squares. Nothing to set up here.
//   (Objects under BossSystems are never eaten: the portal, the light wave and the reveal view live there.)
//
// Right-click the component title > "List what will be eaten" prints the list in the Console (Play mode or not).
public class HeatMelter : MonoBehaviour
{
    [Header("What can be eaten")]
    [Tooltip("Root containers, by name, searched in the scene at Start. These are the Level Builder's containers.")]
    public string[] RootNames = { "Environment", "Hazards", "Interactables", "Platforms", "Collectibles", "PROPS" };

    [Tooltip("Optional: more containers, dragged here by hand.")]
    [FormerlySerializedAs("Roots")]
    public Transform[] ExtraRoots = new Transform[0];

    [Header("Bite")]
    [Tooltip("Units the front travels while a solid thing shrinks to nothing, after it passed the thing's right edge.")]
    [FormerlySerializedAs("MeltDistance")]
    [Min(0.1f)] public float BiteDistance = 3f;

    [Tooltip("How far the picture of a NeonBlock sinks while it melts (blocks without the HeatMelt material).")]
    public float SinkDepth = 2f;

    [Tooltip("Blocks with the HeatMelt material: switched off this many units after the front passed their right edge. " +
             "Keep it bigger than the material's Melt Depth + Burn Band (8 + 2), so the shader has finished.")]
    [Min(0f)] public float AfterShaderMelt = 11f;

    [Tooltip("The shader name that melts by itself.")]
    public string MeltShaderName = "Elemento/NeonGridHeatMelt";

    [Header("Bite feedback (optional)")]
    [Tooltip("A particle system in the scene (Simulation Space = World, Emission rate 0, Play On Awake on). " +
             "It emits a burst at each bite. Empty = no burst.")]
    public ParticleSystem BiteBurst;

    [Tooltip("Particles per bite for a 1 x 1 object. Bigger objects get more (up to x4).")]
    [Min(0)] public int BurstCount = 14;

    [Tooltip("A crunch, played once per bite (Play On Awake OFF). Empty = silent.")]
    public AudioSource BiteSound;

    [Tooltip("At most one crunch every this many seconds (a row of blocks would be noisy).")]
    [Min(0f)] public float MinSoundGap = 0.12f;

    [Range(0f, 0.5f)] public float PitchJitter = 0.12f;

    private enum Kind { ShaderMelt, Solid, Touch }

    private class Piece
    {
        public GameObject Go;
        public Kind Kind;
        public Transform Picture;     // what shrinks: the root, or the NeonBlock's Visual
        public bool IsNeonVisual;
        public Vector3 Position;      // local position and scale of the Picture, as placed
        public Vector3 Scale;
        public float MinX;
        public float MaxX;
        public Vector3 Center;
        public float Size;            // for the burst
        public float Bite;            // 0 = whole, 1 = gone
        public bool EatenByMe;        // this script switched it off
        public bool BurstDone;
    }

    private readonly List<Piece> _pieces = new List<Piece>();
    private float _lastSound = -10f;
    private float _lastFront = float.NaN;
    private bool _quiet;          // this frame: no bursts, no sounds (first frame, or the wave jumped after a death)

    // a window around the front where moving things get their bounds measured again
    private const float LookAhead = 40f;

    private void Start()
    {
        Collect(_pieces);
    }

    private void LateUpdate()
    {
        HeatWave wave = HeatWave.Instance;
        if (wave == null || !wave.isActiveAndEnabled) return;

        // the melt line: the front during the race, then it runs back with the celebration's light (the rebuild)
        float front = wave.MeltX;

        // the wave jumped (level start, respawn): what is already behind it vanishes silently
        _quiet = float.IsNaN(_lastFront) || Mathf.Abs(front - _lastFront) > 5f;
        _lastFront = front;

        for (int i = 0; i < _pieces.Count; i++)
        {
            Piece p = _pieces[i];
            if (p.Go == null) continue;

            // not reached yet and close: measure it again (a moving platform or saw may have moved)
            if (p.Bite <= 0f && !p.EatenByMe && p.Go.activeInHierarchy &&
                p.Kind != Kind.ShaderMelt && p.MinX < front + LookAhead && p.MaxX > front - BiteDistance)
                Measure(p);

            float bite = BiteAt(p, front);

            if (bite >= 1f)
            {
                if (p.Go.activeSelf)
                {
                    if (!p.BurstDone && p.Kind != Kind.ShaderMelt) PlayBite(p);
                    p.Go.SetActive(false);
                    p.EatenByMe = true;
                }
                p.Bite = 1f;
                continue;
            }

            // in front of the wave again (after a death): give back what we ate
            if (p.EatenByMe)
            {
                p.Go.SetActive(true);
                p.EatenByMe = false;
            }

            if (Mathf.Approximately(bite, p.Bite)) continue;

            if (bite > 0f && p.Bite <= 0f && !p.BurstDone && p.Kind != Kind.ShaderMelt) PlayBite(p);
            if (bite <= 0f) p.BurstDone = false;

            p.Bite = bite;
            ApplyPicture(p);
        }
    }

    // 0 = whole, 1 = gone
    private float BiteAt(Piece p, float front)
    {
        switch (p.Kind)
        {
            case Kind.ShaderMelt:
                return front - p.MaxX >= AfterShaderMelt ? 1f : 0f;
            case Kind.Solid:
                return Mathf.Clamp01((front - p.MaxX) / BiteDistance);
            default:
                return Mathf.Clamp01((front - p.MinX) / Mathf.Max(p.MaxX - p.MinX + BiteDistance, 0.1f));
        }
    }

    private void ApplyPicture(Piece p)
    {
        if (p.Kind == Kind.ShaderMelt || p.Picture == null) return;

        float k = 1f - p.Bite;

        if (p.IsNeonVisual)
        {
            // a block: squash and sink (the collider stays, only the picture moves)
            p.Picture.localScale = new Vector3(p.Scale.x, p.Scale.y * k, p.Scale.z);
            p.Picture.localPosition = p.Position + Vector3.down * (SinkDepth * p.Bite);
        }
        else
        {
            // anything else: shrinks to nothing (only the scale, so a moving thing keeps moving)
            p.Picture.localScale = p.Scale * k;
        }
    }

    private void PlayBite(Piece p)
    {
        p.BurstDone = true;
        if (_quiet) return;

        if (BiteBurst != null && BurstCount > 0)
        {
            var emit = new ParticleSystem.EmitParams { position = p.Center, applyShapeToPosition = true };
            BiteBurst.Emit(emit, Mathf.RoundToInt(BurstCount * Mathf.Clamp(p.Size, 1f, 4f)));
        }

        if (Time.time - _lastSound >= MinSoundGap)
        {
            _lastSound = Time.time;

            // your own clip if the Bite Sound has one, otherwise the HeatMeltBite sound of the Sfx prefab
            if (BiteSound != null && BiteSound.clip != null)
            {
                BiteSound.pitch = 1f + Random.Range(-PitchJitter, PitchJitter);
                BiteSound.PlayOneShot(BiteSound.clip);
            }
            else
            {
                Sfx.PlayAt(SfxType.HeatMeltBite, p.Center);
            }
        }
    }

    // ---------- finding the prefabs ----------

    private void Collect(List<Piece> result)
    {
        result.Clear();
        HashSet<Transform> roots = new HashSet<Transform>();

        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            foreach (string n in RootNames)
                if (!string.IsNullOrEmpty(n) && root.name == n) roots.Add(root.transform);

        if (ExtraRoots != null)
            foreach (Transform t in ExtraRoots)
                if (t != null) roots.Add(t);

        foreach (Transform root in roots)
            Walk(root, result);
    }

    private void Walk(Transform parent, List<Piece> result)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform c = parent.GetChild(i);

            // a plain group (Transform only, with children): look inside, never eat the group itself
            if (c.GetComponents<Component>().Length == 1 && c.childCount > 0)
            {
                Walk(c, result);
                continue;
            }

            if (IsProtected(c.gameObject)) continue;

            Piece p = MakePiece(c.gameObject);
            if (p != null) result.Add(p);
        }
    }

    private static bool IsProtected(GameObject g)
    {
        return g.GetComponentInChildren<HeatProof>(true) != null
               || g.GetComponentInChildren<CameraZone>(true) != null
               || g.GetComponentInChildren<Checkpoint>(true) != null
               || g.GetComponentInChildren<LevelGoal>(true) != null
               || g.GetComponentInChildren<LevelStart>(true) != null
               || g.GetComponentInChildren<LevelExitSequence>(true) != null
               || g.GetComponentInChildren<PowerUnlockCeremony>(true) != null
               || g.GetComponentInChildren<HeatWave>(true) != null
               || g.GetComponentInChildren<HeatMelter>(true) != null;
    }

    private Piece MakePiece(GameObject g)
    {
        Piece p = new Piece { Go = g, Picture = g.transform };

        // which kind of bite
        bool solid = false;
        foreach (Collider col in g.GetComponentsInChildren<Collider>(true))
            if (!col.isTrigger) { solid = true; break; }

        List<Renderer> rends = PictureRenderers(g);
        bool allShader = rends.Count > 0;
        foreach (Renderer r in rends)
        {
            Material m = r.sharedMaterial;
            if (m == null || m.shader == null || m.shader.name != MeltShaderName) { allShader = false; break; }
        }

        p.Kind = allShader ? Kind.ShaderMelt : (solid ? Kind.Solid : Kind.Touch);

        // breakable and crumbling blocks manage their own picture: switched off when eaten, never resized
        bool ownPicture = g.GetComponent<DestructibleObject>() != null || g.GetComponent<CrumblingBlock>() != null;

        NeonBlock block = g.GetComponent<NeonBlock>();
        if (ownPicture) p.Picture = null;
        else if (block != null && block.Visual != null)
        {
            p.Picture = block.Visual;
            p.IsNeonVisual = true;
        }

        if (p.Picture != null)
        {
            p.Position = p.Picture.localPosition;
            p.Scale = p.Picture.localScale;
        }

        Measure(p);
        return p;
    }

    private static List<Renderer> PictureRenderers(GameObject g)
    {
        List<Renderer> list = new List<Renderer>();
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>(false))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer) continue;
            list.Add(r);
        }
        return list;
    }

    // world bounds of the object: its pictures, else its colliders, else its position
    private static void Measure(Piece p)
    {
        bool has = false;
        Bounds b = new Bounds(p.Go.transform.position, Vector3.zero);

        foreach (Renderer r in PictureRenderers(p.Go))
        {
            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }

        if (!has)
            foreach (Collider c in p.Go.GetComponentsInChildren<Collider>(false))
            {
                if (!has) { b = c.bounds; has = true; }
                else b.Encapsulate(c.bounds);
            }

        p.MinX = b.min.x;
        p.MaxX = b.max.x;
        p.Center = b.center;
        p.Size = Mathf.Max(b.size.x * b.size.y, 1f);
    }

    [ContextMenu("List what will be eaten")]
    private void ListWhatWillBeEaten()
    {
        List<Piece> list = new List<Piece>();
        Collect(list);

        int shader = 0, solid = 0, touch = 0;
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        foreach (Piece p in list)
        {
            if (p.Kind == Kind.ShaderMelt) shader++;
            else if (p.Kind == Kind.Solid) solid++;
            else touch++;
            sb.AppendLine("  " + p.Kind + "  " + p.Go.name + "  (x " + p.MinX.ToString("0.#") + " to " + p.MaxX.ToString("0.#") + ")");
        }

        Debug.Log("HeatMelter: " + list.Count + " objects will be eaten. " + shader + " melted by the shader, " +
                  solid + " solid (bite after the front passed), " + touch + " eaten on touch.\n" + sb, this);
    }
}