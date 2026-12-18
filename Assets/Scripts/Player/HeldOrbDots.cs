using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// The small glowing dots that circle the ball while it HOLDS an orb (one per element, at most one of each).
//
//   Fire / Air / Water recharge orb, power still READY  -> a dot appears and circles the ball (the extra is held)
//   the extra is spent (dash, triple jump, second flip) -> the dot flies into the ball
//   the power was USED UP                               -> the orb only refills it: the dot appears and goes straight in
//   landing with the extra unused                       -> the dot ghosts out (fades and grows where it was)
//   Earth: slamming an Orb_Earth                        -> an Earth dot circles the ball for the charge time
//                                                          (BallVisuals makes the ball pulse in its Earth skin);
//                                                          the aftershock bounce feeds it in, the timer ghosts it out
//   death / respawn                                     -> every dot disappears
//
// The dots only LOOK: they have no collider and change nothing in the gameplay (CC_ELEMENTO decides everything).
//
// SETUP: select the player and use GameObject > Elemento > Player > Held Orb Dots. It tells you what it creates
// and asks first. Put it on an empty CHILD of the player, with one child per dot (sphere mesh, NO collider,
// a Trail Renderer).
public class HeldOrbDots : MonoBehaviour
{
    [System.Serializable]
    public class Dot
    {
        public PowerUpType Power = PowerUpType.Fire;

        [Tooltip("The dot object (a small sphere mesh, NO collider). It is hidden when nothing is held.")]
        public Transform Root;

        public Renderer Renderer;

        [Tooltip("The short trail behind the dot (optional).")]
        public TrailRenderer Trail;

        [Tooltip("The dot's colour (HDR: above 1 glows with Bloom). The trail uses the same colour.")]
        [ColorUsage(false, true)] public Color Color = Color.white;

        // what the dot is doing right now
        [System.NonSerialized] public int Mode;          // 0 hidden, 1 held (circling), 2 feeding (into the ball), 3 ghost
        [System.NonSerialized] public float Timer;       // time since the mode started
        [System.NonSerialized] public Vector3 From;      // feeding / ghost: where the dot was when it started
        [System.NonSerialized] public Vector3 Out;       // ghost: the way it drifts (away from the ball)
    }

    // the modes (ints, so nothing is boxed or allocated)
    private const int Hidden = 0, Held = 1, Feeding = 2, Ghost = 3;

    [Header("Links")]
    public CC_ELEMENTO Player;

    [Tooltip("What the dots circle around: the ball mesh (BallVisuals > Ball Mesh). Empty = this object.")]
    public Transform Center;

    [Tooltip("Optional: the ball's BallVisuals, so it pops a little when a dot goes into it.")]
    public BallVisuals Visuals;

    public Dot[] Dots;

    [Header("Orbit (3D, like electrons around an atom)")]
    [Tooltip("Distance from the middle of the ball (the ball's radius is 0.5).")]
    public float OrbitRadius = 0.8f;

    [Tooltip("Degrees per second (360 = one full turn per second). Steady, never changes.")]
    public float OrbitSpeed = 300f;

    [Tooltip("How much each orbit leans away from the screen. 0 = flat circle facing the camera (never behind the ball), "
             + "90 = seen edge-on (half the time behind the ball).")]
    [Range(0f, 90f)] public float OrbitTilt = 55f;

    [Tooltip("Size of a dot (the ball is 1). Keep it much smaller than the orb itself so it stays readable.")]
    public float DotSize = 0.16f;

    [Tooltip("Seconds for a new dot to grow in.")]
    public float AppearTime = 0.08f;

    [Header("Use (the dot goes into the ball)")]
    [Tooltip("Seconds for the dot to fly into the ball. Short, just enough to read it.")]
    public float FeedTime = 0.1f;

    [Tooltip("ON: the ball pops a little when the dot arrives.")]
    public bool PopOnFeed = true;

    [Header("Lost (the dot ghosts out)")]
    [Tooltip("Seconds of the ghost (fades out where the dot was).")]
    public float GhostTime = 0.35f;

    [Tooltip("How much bigger the ghost gets while it fades (2 = twice the size).")]
    public float GhostGrow = 2f;

    [Tooltip("Units per second the ghost drifts away from the ball.")]
    public float GhostDrift = 0.8f;

    [Header("Trail")]
    [Tooltip("Seconds of trail behind each dot. Short = a small comet tail.")]
    public float TrailTime = 0.12f;

    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private MaterialPropertyBlock _block;
    private float _angle;
    private bool _anyVisible;
    private bool _warned;

    private void Awake()
    {
        _block = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        if (Player != null)
            Player.HeldOrbChanged += OnHeldOrbChanged;
    }

    private void OnDisable()
    {
        if (Player != null)
            Player.HeldOrbChanged -= OnHeldOrbChanged;
    }

    private void Start()
    {
        if (Player == null || Dots == null)
        {
            Debug.LogWarning("HeldOrbDots '" + name + "': Player or Dots is missing, the dots stay hidden.", this);
            _warned = true;
            return;
        }

        for (int i = 0; i < Dots.Length; i++)
        {
            Dot dot = Dots[i];
            if (dot.Root == null) continue;

            // the trail takes the dot's colour, from full to nothing (made ONCE here)
            if (dot.Trail != null)
            {
                Color c = dot.Color;
                float max = Mathf.Max(Mathf.Max(c.r, c.g), Mathf.Max(c.b, 1f));
                Color ldr = new Color(c.r / max, c.g / max, c.b / max, 1f);

                Gradient gradient = new Gradient();
                gradient.SetKeys(
                    new[] { new GradientColorKey(ldr, 0f), new GradientColorKey(ldr, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });

                dot.Trail.colorGradient = gradient;
                dot.Trail.time = TrailTime;
                dot.Trail.startWidth = DotSize * 0.8f;
                dot.Trail.endWidth = 0f;
                dot.Trail.emitting = false;
            }

            SetColour(dot, 1f);
            dot.Mode = Hidden;
            dot.Root.gameObject.SetActive(false);
        }
    }

    // CC_ELEMENTO tells us what happened to a held orb
    private void OnHeldOrbChanged(PowerUpType power, HeldOrbChange change)
    {
        Dot dot = Find(power);
        if (dot == null || dot.Root == null) return;

        switch (change)
        {
            case HeldOrbChange.Gained:
                if (dot.Mode != Held)
                    Show(dot, Held);
                break;

            case HeldOrbChange.Refilled:
                // the power was used up: the dot appears and goes straight into the ball
                Show(dot, Feeding);
                dot.From = OrbitPosition(IndexOf(dot));
                break;

            case HeldOrbChange.Used:
                if (dot.Mode == Held)
                    StartFeed(dot);
                break;

            case HeldOrbChange.Lost:
                if (dot.Mode == Held)
                    StartGhost(dot);
                break;

            case HeldOrbChange.Cleared:
                Hide(dot);
                break;
        }
    }

    private void LateUpdate()
    {
        if (_warned || Dots == null) return;

        // dead = the ball is hidden, so are the dots
        if (Player.CurrentState == CharacterState.Dead)
        {
            if (_anyVisible)
            {
                for (int i = 0; i < Dots.Length; i++)
                    Hide(Dots[i]);
            }
            return;
        }

        _angle += OrbitSpeed * Time.deltaTime;
        if (_angle > 360f) _angle -= 360f;

        Vector3 center = CenterPosition();
        float worldToLocal = 1f / Mathf.Max(transform.lossyScale.x, 0.0001f);
        _anyVisible = false;

        for (int i = 0; i < Dots.Length; i++)
        {
            Dot dot = Dots[i];
            if (dot.Root == null) continue;

            // safety net: the dot always matches what the ball really holds
            bool holds = Player.HoldsOrb(dot.Power);
            if (dot.Mode == Held && !holds) StartGhost(dot);
            else if (dot.Mode == Hidden && holds) Show(dot, Held);

            if (dot.Mode == Hidden) continue;

            _anyVisible = true;
            dot.Timer += Time.deltaTime;

            Vector3 position;
            float size;

            if (dot.Mode == Held)
            {
                position = OrbitPosition(i);
                size = DotSize * Mathf.Clamp01(dot.Timer / Mathf.Max(AppearTime, 0.01f));
            }
            else if (dot.Mode == Feeding)
            {
                float t = Mathf.Clamp01(dot.Timer / Mathf.Max(FeedTime, 0.01f));
                float eased = t * t;   // speeds up as it goes in
                position = Vector3.Lerp(dot.From, center, eased);
                size = DotSize * (1f - eased * 0.7f);

                if (t >= 1f)
                {
                    Hide(dot);
                    if (PopOnFeed && Visuals != null)
                        Visuals.Pop();
                    continue;
                }
            }
            else
            {
                float t = Mathf.Clamp01(dot.Timer / Mathf.Max(GhostTime, 0.01f));
                position = dot.From + dot.Out * (GhostDrift * dot.Timer);
                size = DotSize * Mathf.Lerp(1f, GhostGrow, t);

                float fade = 1f - t;
                SetColour(dot, fade * fade);

                if (t >= 1f)
                {
                    Hide(dot);
                    continue;
                }
            }

            dot.Root.position = position;
            dot.Root.localScale = Vector3.one * (size * worldToLocal);
        }
    }

    // ------------------------------------------------------------------
    // ORBIT: each dot has its own tilted circle, turned around the view axis like the rings of an atom
    // ------------------------------------------------------------------
    private Vector3 OrbitPosition(int index)
    {
        int count = Mathf.Max(Dots.Length, 1);

        // the circle's plane: leaned back by OrbitTilt, then turned around the camera axis (Z) per dot
        float spin = 180f / count * index;
        Quaternion plane = Quaternion.AngleAxis(spin, Vector3.forward) * Quaternion.AngleAxis(OrbitTilt, Vector3.right);
        Vector3 u = plane * Vector3.right;
        Vector3 v = plane * Vector3.up;

        // spread the dots around their circles so they never bunch up
        float a = (_angle + 360f / count * index) * Mathf.Deg2Rad;
        return CenterPosition() + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * OrbitRadius;
    }

    private Vector3 CenterPosition()
    {
        return Center != null ? Center.position : transform.position;
    }

    // ------------------------------------------------------------------
    // MODES
    // ------------------------------------------------------------------
    private void Show(Dot dot, int mode)
    {
        int index = IndexOf(dot);

        dot.Mode = mode;
        dot.Timer = 0f;
        SetColour(dot, 1f);

        dot.Root.position = OrbitPosition(index);
        dot.Root.localScale = Vector3.zero;

        if (!dot.Root.gameObject.activeSelf)
            dot.Root.gameObject.SetActive(true);

        if (dot.Trail != null)
        {
            dot.Trail.Clear();   // no streak from where it was last time
            dot.Trail.emitting = true;
        }

        _anyVisible = true;
    }

    private void StartFeed(Dot dot)
    {
        dot.Mode = Feeding;
        dot.Timer = 0f;
        dot.From = dot.Root.position;
    }

    private void StartGhost(Dot dot)
    {
        dot.Mode = Ghost;
        dot.Timer = 0f;
        dot.From = dot.Root.position;

        Vector3 away = dot.From - CenterPosition();
        dot.Out = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.up;

        if (dot.Trail != null)
            dot.Trail.emitting = false;
    }

    private void Hide(Dot dot)
    {
        if (dot.Root == null) return;

        dot.Mode = Hidden;

        if (dot.Trail != null)
        {
            dot.Trail.emitting = false;
            dot.Trail.Clear();
        }

        if (dot.Root.gameObject.activeSelf)
            dot.Root.gameObject.SetActive(false);
    }

    private void SetColour(Dot dot, float brightness)
    {
        if (dot.Renderer == null || _block == null) return;

        _block.SetColor(ColorId, dot.Color * brightness);
        dot.Renderer.SetPropertyBlock(_block);
    }

    private Dot Find(PowerUpType power)
    {
        if (Dots == null) return null;

        for (int i = 0; i < Dots.Length; i++)
            if (Dots[i].Power == power)
                return Dots[i];

        return null;
    }

    private int IndexOf(Dot dot)
    {
        for (int i = 0; i < Dots.Length; i++)
            if (Dots[i] == dot)
                return i;

        return 0;
    }

    // the orbit radius, around the ball
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 1f, 1f, 0.5f);
        Gizmos.DrawWireSphere(CenterPosition(), OrbitRadius);
    }

#if UNITY_EDITOR
    // ------------------------------------------------------------------
    // BUILDER: GameObject > Elemento > Player > Held Orb Dots
    // ------------------------------------------------------------------
    private const string MaterialFolder = "Assets/ART/Materials/Player";
    private const string ShaderName = "Elemento/Player/HeldOrbDot";

    [MenuItem("GameObject/Elemento/Player/Held Orb Dots", false, 40)]
    private static void Build(MenuCommand command)
    {
        // the player: the selected object (or its parent), else the first one in the scene
        CC_ELEMENTO player = null;
        if (Selection.activeGameObject != null)
            player = Selection.activeGameObject.GetComponentInParent<CC_ELEMENTO>();
        if (player == null)
            player = FindFirstObjectByType<CC_ELEMENTO>();

        if (player == null)
        {
            EditorUtility.DisplayDialog("Held Orb Dots", "No CC_ELEMENTO found. Select the player first.", "OK");
            return;
        }

        HeldOrbDots existing = player.GetComponentInChildren<HeldOrbDots>(true);
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            EditorUtility.DisplayDialog("Held Orb Dots",
                "'" + player.name + "' already has Held Orb Dots (selected now). Delete it first to rebuild it.", "OK");
            return;
        }

        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            EditorUtility.DisplayDialog("Held Orb Dots",
                "The shader '" + ShaderName + "' was not found. Put HeldOrbDot.shader in Assets/ART/Shaders/Player first.", "OK");
            return;
        }

        bool ok = EditorUtility.DisplayDialog("Held Orb Dots",
            "This will create, on the player '" + player.name + "':\n\n"
            + "- a child 'HeldOrbDots' with the HeldOrbDots script (linked to the player, the ball mesh and BallVisuals)\n"
            + "- 4 small dots under it: Dot_Fire, Dot_Air, Dot_Water, Dot_Earth\n"
            + "  (sphere mesh, NO collider, no shadows, a short Trail Renderer, hidden until an orb is held)\n\n"
            + "and, only if they don't exist yet, 2 materials in " + MaterialFolder + ":\n"
            + "- M_HeldOrbDot (the dots)\n"
            + "- M_HeldOrbTrail (the trails)\n\n"
            + "Nothing else is changed. Create them?", "Create", "Cancel");

        if (!ok) return;

        Material dotMaterial = MakeMaterial("M_HeldOrbDot", shader, false);
        Material trailMaterial = MakeMaterial("M_HeldOrbTrail", shader, true);

        GameObject holder = new GameObject("HeldOrbDots");
        Undo.RegisterCreatedObjectUndo(holder, "Create Held Orb Dots");
        holder.transform.SetParent(player.transform, false);
        holder.layer = player.gameObject.layer;

        HeldOrbDots dots = holder.AddComponent<HeldOrbDots>();
        dots.Player = player;

        BallVisuals visuals = player.GetComponent<BallVisuals>();
        if (visuals != null)
        {
            dots.Visuals = visuals;
            dots.Center = visuals.BallMesh;
        }

        PowerUpType[] powers = { PowerUpType.Fire, PowerUpType.Air, PowerUpType.Water, PowerUpType.Earth };
        dots.Dots = new Dot[powers.Length];

        for (int i = 0; i < powers.Length; i++)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "Dot_" + powers[i];
            DestroyImmediate(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(holder.transform, false);
            sphere.transform.localScale = Vector3.one * dots.DotSize;
            sphere.layer = player.gameObject.layer;

            MeshRenderer renderer = sphere.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = dotMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            TrailRenderer trail = sphere.AddComponent<TrailRenderer>();
            trail.sharedMaterial = trailMaterial;
            trail.time = dots.TrailTime;
            trail.startWidth = dots.DotSize * 0.8f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.05f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;

            sphere.SetActive(false);

            dots.Dots[i] = new Dot
            {
                Power = powers[i],
                Root = sphere.transform,
                Renderer = renderer,
                Trail = trail,
                Color = DefaultColour(powers[i])
            };
        }

        Selection.activeGameObject = holder;
        EditorUtility.SetDirty(dots);
    }

    // the same edge colours as the orbs (ElementoOrbPadBuilders), so a dot matches the orb it came from
    private static Color DefaultColour(PowerUpType power)
    {
        switch (power)
        {
            case PowerUpType.Fire: return new Color(3.0f, 1.0f, 0.12f);
            case PowerUpType.Air: return new Color(1.5f, 2.5f, 2.1f);
            case PowerUpType.Water: return new Color(0.4f, 1.7f, 3.0f);
            case PowerUpType.Earth: return new Color(1.9f, 1.1f, 0.5f);
        }
        return Color.white;
    }

    // an existing material is never overwritten
    private static Material MakeMaterial(string materialName, Shader shader, bool trail)
    {
        string path = MaterialFolder + "/" + materialName + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        if (!AssetDatabase.IsValidFolder(MaterialFolder))
        {
            if (!AssetDatabase.IsValidFolder("Assets/ART/Materials"))
                AssetDatabase.CreateFolder("Assets/ART", "Materials");
            AssetDatabase.CreateFolder("Assets/ART/Materials", "Player");
        }

        material = new Material(shader);
        material.SetFloat("_UseVertexColor", trail ? 1f : 0f);
        if (trail)
            material.SetColor("_Color", new Color(1.5f, 1.5f, 1.5f, 1f));

        AssetDatabase.CreateAsset(material, path);
        AssetDatabase.SaveAssets();
        return material;
    }
#endif
}
