using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// The TIME ORB: a small gyro ring (gold outer ring + cyan inner ring + a white-gold core) with a soft rising mist.
// Touching it GIVES the player "Seconds" (+0.5 by default): they are taken off the level clock,
// so the player can reach a better star. A NEGATIVE value makes a malus orb (it adds time to the clock).
//
//   - 3 stars must stay possible WITHOUT any orb: orbs are a safety net, not a requirement.
//   - Place bonus orbs slightly OFF the fastest line, malus orbs ON it (a soft hazard to route around).
//   - Touching it hides it. If you die, it comes back (and the clock goes back too),
//     unless you reached the checkpoint after taking it.
//   - No ID, nothing saved: put as many as you want in a level.
//
// THE 3 KINDS are Prefab Variants of the TimeOrb prefab (menu Elemento > Flow > Make Time Orb Variants):
//   TimeOrb        +0.5   gold outer / cyan inner, 4 notches in,   clockwise,         mist rises (cool white)
//   TimeOrb_Big    +1.0   all gold,                8 notches in,   clockwise faster,  mist rises (warm)
//   TimeOrb_Malus  -0.5   red / dark red,          4 spikes OUT,   COUNTER-clockwise, mist SINKS (dull red)
// Spin direction, notches and mist direction tell them apart even for color-blind players.
//
// THE VALUE: change "Seconds" on the PREFAB ASSET (not on one orb in the scene), so every level follows.
[DisallowMultipleComponent]
public class TimeOrb : MonoBehaviour, IResettable
{
    [Header("Bonus")]
    [Tooltip("Seconds GIVEN to the player (taken off the clock). Negative = malus (adds time to the clock). Change it on the prefab asset so every level follows.")]
    public float Seconds = 0.5f;

    [Tooltip("The color the HUD uses for this orb: the flying ring, the glow of the StarCore and the '+0.5' popup.")]
    public Color HudColor = new Color(1f, 0.85f, 0.3f, 1f);

    [Tooltip("The sound played when taken (TimeOrbMalus for the malus).")]
    public SfxType CollectSound = SfxType.TimeOrbCollect;

    [Header("Parts (filled by the menu)")]
    [Tooltip("The whole visual (rings + core). It bobs up and down a little.")]
    public Transform Visual;

    [Tooltip("The pivot of the outer ring. It turns around Z (facing the camera), like a clock.")]
    public Transform OuterRing;

    [Tooltip("The pivot of the inner ring. It turns around Y, the other way, like a gyroscope.")]
    public Transform InnerRing;

    [Tooltip("The mist (looping particles). Stops when taken, restarts when the orb comes back. Empty = it looks for a child named FX_Mist.")]
    public ParticleSystem Mist;

    [Tooltip("Optional: a burst when taken (Play On Awake OFF, Looping OFF).")]
    public ParticleSystem CollectEffect;

    [Header("Motion")]
    [Tooltip("Degrees per second of the outer ring. Negative = clockwise as seen by the camera (bonus), positive = counter-clockwise (malus).")]
    public float OuterSpinSpeed = -90f;

    [Tooltip("Degrees per second of the inner ring (around Y).")]
    public float InnerSpinSpeed = 200f;

    [Tooltip("How high the orb bobs, in units (0 = still).")]
    [Min(0f)] public float BobHeight = 0.05f;

    [Tooltip("Bobs per second.")]
    [Min(0f)] public float BobSpeed = 1.2f;

    // ------------------------------------------------------------------
    // PRIVATE VARIABLES
    // ------------------------------------------------------------------
    private bool _taken;
    private bool _committedTaken;
    private float _phase;            // every orb bobs at its own moment, so a line of orbs never moves in sync
    private Vector3 _visualStart;
    private Renderer[] _renderers;   // found once, so hiding makes no garbage
    private Collider[] _colliders;

    private void Awake()
    {
        _renderers = GetComponentsInChildren<Renderer>(true);
        _colliders = GetComponents<Collider>();
        _phase = transform.position.x * 1.7f + transform.position.y * 0.9f;

        if (Mist == null)
        {
            Transform mist = transform.Find("FX_Mist");
            if (mist != null) Mist = mist.GetComponent<ParticleSystem>();
        }

        if (Visual != null)
            _visualStart = Visual.localPosition;
        else
            Debug.LogWarning("TimeOrb '" + name + "': Visual is empty, the orb won't spin or bob.", this);
    }

    private void Start()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_taken) return;
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;

        // a dead ball or a finished level can't take it
        if (player.CurrentState == CharacterState.Dead) return;

        LevelManager level = LevelManager.Instance;
        if (level != null && level.IsFinished) return;

        _taken = true;
        Sfx.Play(CollectSound);

        if (level != null)
            level.AddTimeBonus(Seconds, transform.position, HudColor);

        if (CollectEffect != null)
        {
            CollectEffect.transform.position = transform.position;
            CollectEffect.Play();
        }

        SetVisible(false);
    }

    private void Update()
    {
        if (_taken || Visual == null) return;

        float dt = Time.deltaTime;

        if (OuterRing != null)
            OuterRing.Rotate(0f, 0f, OuterSpinSpeed * dt, Space.Self);

        if (InnerRing != null)
            InnerRing.Rotate(0f, InnerSpinSpeed * dt, 0f, Space.Self);

        if (BobHeight > 0f)
        {
            float y = Mathf.Sin((Time.time * BobSpeed) * Mathf.PI * 2f + _phase) * BobHeight;
            Visual.localPosition = new Vector3(_visualStart.x, _visualStart.y + y, _visualStart.z);
        }
    }

    // The visuals and the collider are hidden together (the object stays active so the save/load keeps working)
    private void SetVisible(bool visible)
    {
        for (int i = 0; i < _renderers.Length; i++)
        {
            // the particles keep their renderer on: the burst plays after the orb is hidden, the mist fades by itself
            if (_renderers[i] is ParticleSystemRenderer) continue;
            _renderers[i].enabled = visible;
        }

        for (int i = 0; i < _colliders.Length; i++)
            _colliders[i].enabled = visible;

        if (Mist != null)
        {
            if (visible)
            {
                if (!Mist.isPlaying) Mist.Play();
            }
            else
            {
                Mist.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }

    // SAVE (start of the level and at each checkpoint)
    public void CommitState()
    {
        _committedTaken = _taken;
    }

    // LOAD (at each respawn). The clock itself is rewound by the LevelManager, so the bonus goes away too.
    public void ResetObject()
    {
        _taken = _committedTaken;
        SetVisible(!_taken);
    }

    private void OnDrawGizmosSelected()
    {
        SphereCollider trigger = GetComponent<SphereCollider>();
        if (trigger == null) return;

        Gizmos.color = Seconds >= 0f ? new Color(1f, 0.8f, 0.25f, 0.6f) : new Color(1f, 0.25f, 0.3f, 0.6f);
        Gizmos.DrawWireSphere(transform.TransformPoint(trigger.center), trigger.radius * transform.lossyScale.x);
    }

#if UNITY_EDITOR
    // ------------------------------------------------------------------
    // MENU 1: GameObject > Elemento > Flow > Time Orb   (the base orb, in the scene)
    // ------------------------------------------------------------------
    [MenuItem("GameObject/Elemento/Flow/Time Orb", false, 20)]
    private static void CreateTimeOrb(MenuCommand command)
    {
        bool ok = EditorUtility.DisplayDialog("Time Orb",
            "This will create, in the scene:\n\n" +
            "- TimeOrb (Layer 8 Interactable): a trigger Sphere Collider (radius 0.4) and the TimeOrb script (+0.5 s).\n" +
            "- Visual > OuterPivot > OuterRing: a GOLD ring 0.5 wide facing the camera, with 4 small notches (12, 3, 6, 9 o'clock). It turns clockwise.\n" +
            "- Visual > InnerPivot > InnerTilt > InnerRing: a thinner CYAN ring that turns around Y the other way (gyroscope).\n" +
            "- Visual > Core: a tiny white-gold glowing sphere.\n" +
            "- FX_Mist: a few cool-white wisps rising slowly (6 particles max).\n" +
            "- FX_Collect: a gold burst + a ring flash when taken.\n\n" +
            "And, only if they don't exist yet, these materials next to M_Shape_Diamond:\n" +
            "- M_TimeOrb_Gold, M_TimeOrb_Cyan (NeonShape)\n" +
            "- M_TimeOrb_Core (OrbCore)\n" +
            "and next to P_Circle: P_Mist (NeonParticle, a soft blurry circle).\n\n" +
            "Nothing existing is changed. Continue?",
            "Create", "Cancel");

        if (!ok) return;

        Material gold = GetOrMakeShapeMaterial("M_TimeOrb_Gold", new Color(3f, 2.1f, 0.45f), new Color(0.06f, 0.04f, 0.005f), 0.25f, 0.6f);
        Material cyan = GetOrMakeShapeMaterial("M_TimeOrb_Cyan", new Color(1.2f, 2.6f, 3.2f), new Color(0.02f, 0.05f, 0.08f), 0.15f, 0.7f);
        Material core = GetOrMakeCoreMaterial("M_TimeOrb_Core", new Color(2.6f, 2.2f, 1.4f), new Color(3.2f, 2.4f, 0.8f));
        Material mist = GetOrMakeMistMaterial();
        Material circle = ElementoMaterials.Find("P_Circle", "Elemento/NeonParticle");
        Material ringParticle = ElementoMaterials.Find("P_Ring", "Elemento/NeonParticle");

        GameObject root = new GameObject("TimeOrb");
        GameObjectUtility.SetParentAndAlign(root, command.context as GameObject);
        Undo.RegisterCreatedObjectUndo(root, "Create Time Orb");

        SphereCollider trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.4f;

        TimeOrb orb = root.AddComponent<TimeOrb>();

        GameObject visual = Child("Visual", root.transform);
        orb.Visual = visual.transform;

        // ---- the outer ring (Ring shapes lie flat: X = 90 stands them up, facing the camera)
        GameObject outerPivot = Child("OuterPivot", visual.transform);
        orb.OuterRing = outerPivot.transform;

        GameObject outer = Child("OuterRing", outerPivot.transform);
        outer.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        outer.transform.localPosition = new Vector3(0f, 0f, -0.02f);  // the shape grows along its height (toward +Z once stood up): center it
        AddShape(outer, gold, NeonShapeMesh.ShapeType.Ring, 40, 0.25f, 0.04f, 0.205f, 0f);

        for (int i = 0; i < 4; i++)
            AddNotch(outer.transform, "Notch" + i, i * 90f, gold);

        // ---- the inner ring: the pivot turns around Y, the ring leans a little on it
        GameObject innerPivot = Child("InnerPivot", visual.transform);
        orb.InnerRing = innerPivot.transform;

        GameObject innerTilt = Child("InnerTilt", innerPivot.transform);
        innerTilt.transform.localRotation = Quaternion.Euler(0f, 0f, 25f);

        GameObject inner = Child("InnerRing", innerTilt.transform);
        inner.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        inner.transform.localPosition = new Vector3(0f, 0f, -0.0125f);
        AddShape(inner, cyan, NeonShapeMesh.ShapeType.Ring, 32, 0.15f, 0.025f, 0.125f, 0f);

        // ---- the core
        GameObject coreSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        coreSphere.name = "Core";
        DestroyImmediate(coreSphere.GetComponent<Collider>());
        coreSphere.transform.SetParent(visual.transform, false);
        coreSphere.transform.localScale = Vector3.one * 0.09f;
        MeshRenderer coreRenderer = coreSphere.GetComponent<MeshRenderer>();
        coreRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        coreRenderer.receiveShadows = false;
        if (core != null) coreRenderer.sharedMaterial = core;

        // ---- effects
        orb.Mist = MakeMist(root.transform, mist);
        orb.CollectEffect = MakeCollect(root.transform, circle, ringParticle);

        SetLayerRecursive(root, 8);   // Interactable
        Selection.activeGameObject = root;
    }

    // ------------------------------------------------------------------
    // MENU 2: Elemento > Flow > Make Time Orb Variants   (Big + Malus, from the TimeOrb prefab)
    // ------------------------------------------------------------------
    [MenuItem("Elemento/Flow/Make Time Orb Variants")]
    private static void MakeVariants()
    {
        GameObject basePrefab = FindPrefab("TimeOrb");

        if (basePrefab == null || basePrefab.GetComponent<TimeOrb>() == null)
        {
            EditorUtility.DisplayDialog("Time Orb Variants",
                "No prefab named 'TimeOrb' with the TimeOrb script was found.\nMake the base orb a prefab first (Assets/Prefabs/Level/Flow/TimeOrb.prefab).", "OK");
            return;
        }

        string folder = System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(basePrefab)).Replace('\\', '/');
        string bigPath = folder + "/TimeOrb_Big.prefab";
        string malusPath = folder + "/TimeOrb_Malus.prefab";
        bool makeBig = AssetDatabase.LoadAssetAtPath<GameObject>(bigPath) == null;
        bool makeMalus = AssetDatabase.LoadAssetAtPath<GameObject>(malusPath) == null;

        if (!makeBig && !makeMalus)
        {
            EditorUtility.DisplayDialog("Time Orb Variants", "TimeOrb_Big and TimeOrb_Malus already exist in " + folder + ". Delete one to rebuild it.", "OK");
            return;
        }

        bool ok = EditorUtility.DisplayDialog("Make Time Orb Variants",
            "This will create Prefab Variants of TimeOrb in " + folder + ":\n\n" +
            (makeBig ?
            "TimeOrb_Big  (+1.0 s)\n" +
            "- inner ring GOLD too (all gold), 4 extra notches (8 in total)\n" +
            "- spins faster, clockwise; warm mist rising; bright gold-white HUD glow\n\n" : "") +
            (makeMalus ?
            "TimeOrb_Malus  (-0.5 s: adds time to the clock)\n" +
            "- RED outer ring, DARK RED inner ring, red core\n" +
            "- the 4 notches are turned OFF and 4 small spikes pointing OUT are added\n" +
            "- spins COUNTER-clockwise; dull red mist SINKING; red HUD glow; sound TimeOrbMalus; red burst\n\n" : "") +
            "New materials, only if missing (next to M_TimeOrb_Gold): M_TimeOrb_Red, M_TimeOrb_DarkRed (NeonShape), M_TimeOrb_CoreRed (OrbCore).\n\n" +
            "The base TimeOrb prefab is NOT changed. Variants follow it for everything they don't override.",
            "Create", "Cancel");

        if (!ok) return;

        if (makeBig) SaveVariant(basePrefab, bigPath, ConfigureBig);
        if (makeMalus) SaveVariant(basePrefab, malusPath, ConfigureMalus);

        AssetDatabase.SaveAssets();
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(makeMalus ? malusPath : bigPath);
        Debug.Log("Time Orb variants created in " + folder + ".");
    }

    private static void SaveVariant(GameObject basePrefab, string path, System.Action<TimeOrb> configure)
    {
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);

        try
        {
            TimeOrb orb = instance.GetComponent<TimeOrb>();
            configure(orb);
            instance.name = System.IO.Path.GetFileNameWithoutExtension(path);

            // changes made by script on a prefab instance must be recorded, or they are not saved as overrides
            foreach (Transform t in instance.GetComponentsInChildren<Transform>(true))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
                foreach (Component component in t.GetComponents<Component>())
                {
                    if (component != null)
                        PrefabUtility.RecordPrefabInstancePropertyModifications(component);
                }
            }

            // saving an INSTANCE of a prefab as a new asset makes a Prefab Variant
            PrefabUtility.SaveAsPrefabAsset(instance, path);
        }
        finally
        {
            DestroyImmediate(instance);
        }
    }

    private static void ConfigureBig(TimeOrb orb)
    {
        Material gold = GetOrMakeShapeMaterial("M_TimeOrb_Gold", new Color(3f, 2.1f, 0.45f), new Color(0.06f, 0.04f, 0.005f), 0.25f, 0.6f);

        orb.Seconds = 1f;
        orb.HudColor = new Color(1f, 0.95f, 0.6f, 1f);
        orb.OuterSpinSpeed = -140f;
        orb.InnerSpinSpeed = 260f;

        SetMaterial(orb.InnerRing, gold);

        Transform outer = OuterRingShape(orb);
        if (outer != null)
        {
            for (int i = 0; i < 4; i++)
            {
                GameObject notch = AddNotch(outer, "NotchBig" + i, 45f + i * 90f, gold);
                SetLayerRecursive(notch, 8);
            }
        }

        TintMist(orb, new Color(1f, 0.92f, 0.75f, 0.22f), false);
        TintCollect(orb, new Color(1f, 0.92f, 0.55f, 1f));
    }

    private static void ConfigureMalus(TimeOrb orb)
    {
        Material red = GetOrMakeShapeMaterial("M_TimeOrb_Red", new Color(3.2f, 0.45f, 0.55f), new Color(0.08f, 0.01f, 0.01f), 0.25f, 0.5f);
        Material darkRed = GetOrMakeShapeMaterial("M_TimeOrb_DarkRed", new Color(1.5f, 0.12f, 0.22f), new Color(0.04f, 0.005f, 0.01f), 0.2f, 0.3f);
        Material coreRed = GetOrMakeCoreMaterial("M_TimeOrb_CoreRed", new Color(2.4f, 0.7f, 0.6f), new Color(3f, 0.3f, 0.35f));

        orb.Seconds = -0.5f;
        orb.HudColor = new Color(1f, 0.25f, 0.3f, 1f);
        orb.CollectSound = SfxType.TimeOrbMalus;
        orb.OuterSpinSpeed = 90f;     // counter-clockwise: "time going the wrong way"
        orb.InnerSpinSpeed = -200f;

        SetMaterial(orb.OuterRing, red);    // the ring and its notches
        SetMaterial(orb.InnerRing, darkRed);

        if (orb.Visual != null)
        {
            Transform core = orb.Visual.Find("Core");
            if (core != null) SetMaterial(core, coreRed);
        }

        Transform outer = OuterRingShape(orb);
        if (outer != null)
        {
            // a variant can't delete objects of its base, so the notches are turned off
            for (int i = 0; i < 4; i++)
            {
                Transform notch = outer.Find("Notch" + i);
                if (notch != null) notch.gameObject.SetActive(false);
            }

            for (int i = 0; i < 4; i++)
            {
                GameObject spike = AddSpike(outer, "Spike" + i, i * 90f + 45f, red);
                SetLayerRecursive(spike, 8);
            }
        }

        TintMist(orb, new Color(1f, 0.35f, 0.35f, 0.2f), true);
        TintCollect(orb, new Color(1f, 0.25f, 0.3f, 1f));
    }

    private static GameObject FindPrefab(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets(name + " t:Prefab"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == name)
                return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        return null;
    }

    // the object holding the Ring mesh (child of the spinning pivot)
    private static Transform OuterRingShape(TimeOrb orb)
    {
        Transform shape = orb.OuterRing != null ? orb.OuterRing.Find("OuterRing") : null;
        if (shape == null) Debug.LogWarning("Time Orb Variants: 'OuterPivot/OuterRing' not found, notches/spikes skipped.");
        return shape;
    }

    private static void SetMaterial(Transform root, Material material)
    {
        if (root == null || material == null) return;

        foreach (MeshRenderer meshRenderer in root.GetComponentsInChildren<MeshRenderer>(true))
            meshRenderer.sharedMaterial = material;
    }

    private static ParticleSystem FindMist(TimeOrb orb)
    {
        if (orb.Mist != null) return orb.Mist;
        Transform mist = orb.transform.Find("FX_Mist");
        return mist != null ? mist.GetComponent<ParticleSystem>() : null;
    }

    private static void TintMist(TimeOrb orb, Color color, bool sink)
    {
        ParticleSystem mist = FindMist(orb);

        if (mist == null)
        {
            Debug.LogWarning("Time Orb Variants: no FX_Mist found on the base prefab, the mist was not changed.");
            return;
        }

        ParticleSystem.MainModule main = mist.main;
        main.startColor = color;

        if (sink)
        {
            // heavy vapor: born a little above the center, falls slowly through the ring
            ParticleSystem.ShapeModule shape = mist.shape;
            shape.position = new Vector3(0f, 0.12f, 0f);

            ParticleSystem.VelocityOverLifetimeModule velocity = mist.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.28f, -0.16f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        }
    }

    private static void TintCollect(TimeOrb orb, Color color)
    {
        if (orb.CollectEffect == null) return;

        foreach (ParticleSystem ps in orb.CollectEffect.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = ps.main;
            main.startColor = color;
        }
    }

    // ------------------------------------------------------------------
    // SHAPE HELPERS
    // ------------------------------------------------------------------
    private static GameObject Child(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform child in go.transform)
            SetLayerRecursive(child.gameObject, layer);
    }

    // a small square block on the ring band, pointing inward ("angle" in degrees, 0 = 3 o'clock)
    private static GameObject AddNotch(Transform ring, string name, float angleDegrees, Material material)
    {
        float angle = angleDegrees * Mathf.Deg2Rad;
        GameObject notch = Child(name, ring);
        notch.transform.localPosition = new Vector3(Mathf.Cos(angle) * 0.2275f, -0.01f, Mathf.Sin(angle) * 0.2275f);
        notch.transform.localRotation = Quaternion.Euler(0f, -angleDegrees, 0f);   // its X axis points along the radius
        AddShape(notch, material, NeonShapeMesh.ShapeType.Prism, 4, 0.032f, 0.06f, 0f, 45f);
        notch.transform.localScale = new Vector3(1.4f, 1f, 0.7f);
        return notch;
    }

    // a small triangle on the OUTSIDE of the ring band, its tip pointing out (it looks like it hurts)
    private static GameObject AddSpike(Transform ring, string name, float angleDegrees, Material material)
    {
        float angle = angleDegrees * Mathf.Deg2Rad;
        GameObject spike = Child(name, ring);
        spike.transform.localPosition = new Vector3(Mathf.Cos(angle) * 0.258f, -0.005f, Mathf.Sin(angle) * 0.258f);
        spike.transform.localRotation = Quaternion.Euler(0f, -angleDegrees, 0f);
        // 3 sides, offset 0: one corner points along +X = outward
        AddShape(spike, material, NeonShapeMesh.ShapeType.Prism, 3, 0.04f, 0.05f, 0f, 0f);
        spike.transform.localScale = new Vector3(1.3f, 1f, 0.8f);   // a bit longer and thinner = sharper
        return spike;
    }

    private static void AddShape(GameObject go, Material material, NeonShapeMesh.ShapeType type, int sides,
                                 float radius, float height, float innerRadius, float rotationOffset)
    {
        MeshRenderer meshRenderer = go.AddComponent<MeshRenderer>();
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        if (material != null) meshRenderer.sharedMaterial = material;

        NeonShapeMesh shape = go.AddComponent<NeonShapeMesh>();
        shape.Shape = type;
        shape.Sides = sides;
        shape.Radius = radius;
        shape.Height = height;
        shape.InnerRadius = innerRadius;
        shape.RotationOffset = rotationOffset;
        shape.FitBoxCollider = false;
        shape.Build();
    }

    // ------------------------------------------------------------------
    // EFFECT HELPERS
    // ------------------------------------------------------------------
    // FX_Mist: few, slow, rising, cool white, fading in and out. Born on a small circle facing the camera.
    private static ParticleSystem MakeMist(Transform parent, Material material)
    {
        ParticleSystem ps = NewSystem(parent, "FX_Mist", material);

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.duration = 2f;
        main.prewarm = true;            // the mist is already there when the level starts
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 1.9f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.85f, 0.95f, 1f, 0.22f);   // cool white, very see-through
        main.maxParticles = 6;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 3.2f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;   // the Circle shape lies in X/Y: it faces the camera
        shape.radius = 0.16f;
        shape.radiusThickness = 1f;

        // slow rise, a tiny sideways drift (x, y and z must be the same kind of curve: two constants)
        ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.18f, 0.3f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        // grows as it moves
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.5f)));

        // fades in, then out (never pops)
        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
        fade.color = new ParticleSystem.MinMaxGradient(gradient);

        return ps;
    }

    // FX_Collect: dots flying out, and a child ring flash that plays with it
    private static ParticleSystem MakeCollect(Transform parent, Material circle, Material ring)
    {
        Color gold = new Color(1f, 0.8f, 0.25f, 1f);

        ParticleSystem burst = NewSystem(parent, "FX_Collect", circle);
        ParticleSystem.MainModule main = burst.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
        main.startColor = gold;
        main.maxParticles = 16;

        ParticleSystem.EmissionModule emission = burst.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, (short)12) });

        ParticleSystem.ShapeModule shape = burst.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;

        ParticleSystem.ColorOverLifetimeModule fade = burst.colorOverLifetime;
        fade.enabled = true;
        fade.color = FadeOut();

        ParticleSystem flash = NewSystem(burst.transform, "FX_CollectRing", ring);
        ParticleSystem.MainModule flashMain = flash.main;
        flashMain.startLifetime = 0.3f;
        flashMain.startSpeed = 0f;
        flashMain.startSize = 1.2f;
        flashMain.startColor = gold;
        flashMain.maxParticles = 1;

        ParticleSystem.EmissionModule flashEmission = flash.emission;
        flashEmission.rateOverTime = 0f;
        flashEmission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, (short)1) });

        ParticleSystem.ShapeModule flashShape = flash.shape;
        flashShape.enabled = false;

        ParticleSystem.SizeOverLifetimeModule grow = flash.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(1f, 1f)));

        ParticleSystem.ColorOverLifetimeModule flashFade = flash.colorOverLifetime;
        flashFade.enabled = true;
        flashFade.color = FadeOut();

        return burst;
    }

    private static ParticleSystem NewSystem(Transform parent, string name, Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.5f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystemRenderer particleRenderer = go.GetComponent<ParticleSystemRenderer>();
        particleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        particleRenderer.receiveShadows = false;

        if (material != null)
            particleRenderer.sharedMaterial = material;
        else
            Debug.LogWarning("Time Orb builder: no particle material for '" + name + "'. Drag a P_* material into its Renderer.");

        return ps;
    }

    private static ParticleSystem.MinMaxGradient FadeOut()
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        return new ParticleSystem.MinMaxGradient(gradient);
    }

    // ------------------------------------------------------------------
    // MATERIALS (made once, never overwritten)
    // ------------------------------------------------------------------
    private static Material FindExact(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets(name + " t:Material"))
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (material != null && material.name == name)
                return material;
        }

        return null;
    }

    // the folder of an existing material (so the new ones sit with their family), or "Assets"
    private static string FolderOf(string siblingName)
    {
        Material sibling = FindExact(siblingName);
        if (sibling == null) return "Assets";
        return System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(sibling)).Replace('\\', '/');
    }

    private static Material NewMaterial(string name, string shaderName, string siblingName)
    {
        Shader shader = Shader.Find(shaderName);

        if (shader == null)
        {
            Debug.LogWarning("Time Orb builder: shader '" + shaderName + "' not found, '" + name + "' was not created.");
            return null;
        }

        Material material = new Material(shader);
        material.name = name;
        AssetDatabase.CreateAsset(material, FolderOf(siblingName) + "/" + name + ".mat");
        return material;
    }

    private static Material GetOrMakeShapeMaterial(string name, Color edge, Color fill, float fillAlpha, float coreWhite)
    {
        Material existing = FindExact(name);
        if (existing != null) return existing;

        Material material = NewMaterial(name, "Elemento/NeonShape", "M_Shape_Diamond");
        if (material == null) return null;

        material.SetColor("_EdgeColor", edge);
        material.SetColor("_FillColor", fill);
        material.SetFloat("_FillAlpha", fillAlpha);
        material.SetFloat("_CoreWhite", coreWhite);
        material.SetFloat("_EdgeWidth", 0.015f);    // the orb is tiny: thin lines, or the edges eat the whole ring
        material.SetFloat("_GlowWidth", 0.06f);
        material.SetFloat("_GlowStrength", 1f);
        AssetDatabase.SaveAssets();
        return material;
    }

    private static Material GetOrMakeCoreMaterial(string name, Color coreColor, Color rimColor)
    {
        Material existing = FindExact(name);
        if (existing != null) return existing;

        Material material = NewMaterial(name, "Elemento/OrbCore", "M_Shape_Diamond");
        if (material == null) return null;

        material.SetColor("_CoreColor", coreColor);
        material.SetColor("_RimColor", rimColor);
        material.SetFloat("_SwirlAmount", 0.15f);
        material.SetFloat("_PulseAmount", 0.2f);
        material.SetFloat("_PulseSpeed", 4f);
        AssetDatabase.SaveAssets();
        return material;
    }

    // a soft blurry dot: a tiny circle with a very wide, gentle glow (the color comes from the particles)
    private static Material GetOrMakeMistMaterial()
    {
        Material existing = FindExact("P_Mist");
        if (existing != null) return existing;

        Material material = NewMaterial("P_Mist", "Elemento/NeonParticle", "P_Circle");
        if (material == null) return null;

        material.SetFloat("_Shape", 0f);          // circle
        material.SetFloat("_ShapeSize", 0.2f);
        material.SetFloat("_Glow", 1f);
        material.SetFloat("_GlowStrength", 0.7f);
        material.SetColor("_Tint", new Color(1f, 1f, 1f, 1f));
        AssetDatabase.SaveAssets();
        return material;
    }
#endif
}