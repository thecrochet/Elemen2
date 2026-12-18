#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.VFX;

// Menu: Elemento > Hub > Prepare Dark Hub (step 1, before Build Layout)
// Phase D of the hub. It asks first, then:
//   1) creates the new materials in Assets/ART/Materials/Hub (one that exists is kept: your tweaks are safe)
//   2) makes the M_Hub_* block materials really solid (no more see-through sorting problems)
//   3) writes the Phase D blocks in Assets/Data/Hub/HubLayout.asset (conductors, landslide, pins, Water climb)
//   4) creates the prefab Assets/Prefabs/Hub/HubDark.prefab (lights, aurora, motes, conductor pads, cables). Kept if it exists.
// The open scene is not touched. Safe to run again: step 3 puts the Phase D blocks back to the numbers below.
public static class HubDarkBuilder
{
    private const string DataPath = "Assets/Data/Hub/HubLayout.asset";
    private const string MaterialFolder = "Assets/ART/Materials/Hub/";
    private const string PrefabPath = "Assets/Prefabs/Hub/HubDark.prefab";
    private const string MotesPath = "Assets/ART/VFX/Tutorial/VFX_AmbientMotes.vfx";
    private const string SparksPath = "Assets/Prefabs/Props/FX_SparkArc.prefab";
    private const string DashPath = "Assets/Prefabs/LEVEL/Interactables/Variants/DashWall_DashOnly.prefab";
    private const string PoundPath = "Assets/Prefabs/LEVEL/Interactables/Variants/DashWall_PoundOnly.prefab";

    private const float FadeStart = 110f;
    private const float FadeEnd = 340f;

    private static readonly string[] SolidMaterials =
    {
        "M_Hub_Air", "M_Hub_Core", "M_Hub_Core_Purple", "M_Hub_Dim", "M_Hub_Earth", "M_Hub_Fire", "M_Hub_Lava", "M_Hub_Water"
    };

    private static readonly string[] NewMaterials =
    {
        "M_Hub_Cable", "M_Hub_Cable_Pin", "M_Hub_Arc", "M_Hub_ConductorPad", "M_Hub_PinArrow", "M_Hub_Crack", "M_Hub_Aurora"
    };

    // steps and walls that the new Water climb, Earth landslide and Air hatch replace
    private static readonly string[] RemovedEntries =
    {
        "Step_Water_3", "Step_Water_4", "Step_Water_5", "Step_Water_6", "Step_Water_7", "Step_Water_8", "Step_Water_9"
    };

    private static readonly Color Copper = new Color(0.45f, 0.2f, 0.08f, 1f);
    private static readonly Color Lobby = new Color(0.6f, 0.9f, 1f, 1f);
    private static readonly Color Earth = new Color(0.15f, 1f, 0.3f, 1f);
    private static readonly Color Keystone = new Color(0.55f, 1.4f, 0.6f, 1f);
    private static readonly Color Air = new Color(0.75f, 0.85f, 1f, 1f);
    private static readonly Color Water = new Color(0.05f, 0.4f, 1f, 1f);

    [MenuItem("Elemento/Hub/Prepare Dark Hub (step 1)")]
    private static void Prepare()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Dark Hub", "Stop Play mode first.", "OK");
            return;
        }

        HubLayoutData data = AssetDatabase.LoadAssetAtPath<HubLayoutData>(DataPath);
        if (data == null)
        {
            EditorUtility.DisplayDialog("Dark Hub", "Missing " + DataPath, "OK");
            return;
        }

        var wanted = PhaseDEntries();
        bool prefabExists = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;

        string message = "The open scene is NOT touched.\n\n"
            + "CREATE if missing in " + MaterialFolder + ": " + string.Join(", ", NewMaterials) + "\n\n"
            + "CHANGE to solid + fade " + FadeStart + " to " + FadeEnd + ": " + string.Join(", ", SolidMaterials) + "\n\n"
            + "CHANGE HubLayout.asset: every block becomes solid (alpha 1); " + wanted.Count + " Phase D blocks written; removed: "
            + string.Join(", ", RemovedEntries) + "\n\n"
            + (prefabExists ? "KEEP (exists): " : "CREATE: ") + PrefabPath;

        if (!EditorUtility.DisplayDialog("Dark Hub", message, "Prepare", "Cancel"))
            return;

        foreach (string name in NewMaterials)
            GetOrCreate(name);

        foreach (string name in SolidMaterials)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + name + ".mat");
            if (material == null) continue;

            Undo.RecordObject(material, "Prepare Dark Hub");
            MakeHubSolid(material);
            EditorUtility.SetDirty(material);
        }

        Undo.RecordObject(data, "Prepare Dark Hub");
        FillLayout(data, GetOrCreate("M_Hub_Crack"), GetOrCreate("M_Hub_PinArrow"));
        EditorUtility.SetDirty(data);

        if (!prefabExists)
        {
            GameObject root = BuildRoot(GetOrCreate);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Dark Hub: ready. " + data.Entries.Count + " layout entries. Next: open HUB.unity, then Elemento > Hub > Build Layout.");
    }

    // ------------------------------------------------------------------
    // MATERIALS
    // ------------------------------------------------------------------
    public static void MakeHubSolid(Material material)
    {
        HubLayoutBuilder.MakeSolid(material);
        material.SetFloat("_FadeStart", FadeStart);
        material.SetFloat("_FadeEnd", FadeEnd);
    }

    private static Material GetOrCreate(string name)
    {
        string path = MaterialFolder + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = NewMaterial(name);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // The look of each new material (only in memory)
    public static Material NewMaterial(string name)
    {
        Material material;
        switch (name)
        {
            case "M_Hub_Cable":      // amber, like the Fire world
                material = new Material(Shader.Find("Elemento/Hub/HubLine"));
                break;

            case "M_Hub_Cable_Pin":  // green = ground pound
                material = new Material(Shader.Find("Elemento/Hub/HubLine"));
                material.SetColor("_Color", new Color(0.4f, 2.4f, 0.8f, 1f));
                material.SetColor("_DeadColor", new Color(0.015f, 0.08f, 0.03f, 1f));
                break;

            case "M_Hub_Arc":        // cold white-cyan electricity, like the tutorial
                material = new Material(Shader.Find("Elemento/Hub/HubLine"));
                material.SetColor("_Color", new Color(1.5f, 2.9f, 3.8f, 1f));
                material.SetColor("_DeadColor", Color.black);
                material.SetFloat("_WhiteHot", 0.6f);
                material.SetFloat("_Core", 0.14f);
                material.SetFloat("_Fill", 1f);
                material.SetFloat("_PulseStrength", 0f);
                break;

            case "M_Hub_ConductorPad":
                material = new Material(Shader.Find("Elemento/Hub/HubConductorPad"));
                break;

            case "M_Hub_PinArrow":
                material = new Material(Shader.Find("Elemento/Hub/HubConductorPad"));
                material.SetColor("_Color", new Color(0.5f, 2.6f, 0.9f, 1f));
                material.SetFloat("_Arrow", 1f);
                material.SetFloat("_IdleLight", 0.45f);
                break;

            case "M_Hub_Crack":
                material = new Material(Shader.Find("Elemento/Hub/HubCrack"));
                break;

            default:                 // M_Hub_Aurora
                material = new Material(Shader.Find("Elemento/Hub/HubAurora"));
                break;
        }

        material.name = name;
        return material;
    }

    // ------------------------------------------------------------------
    // LAYOUT DATA
    // ------------------------------------------------------------------
    // Public so it can be tried on a copy in memory
    public static void FillLayout(HubLayoutData data, Material cracks, Material arrows)
    {
        data.FadeStart = FadeStart;
        data.FadeEnd = FadeEnd;
        data.DashBlockPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DashPath);
        data.PoundBlockPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PoundPath);
        data.CrackMaterial = cracks;
        data.ArrowMaterial = arrows;

        List<HubLayoutData.Entry> wanted = PhaseDEntries();
        var replaced = new HashSet<string>(RemovedEntries);
        foreach (HubLayoutData.Entry e in wanted)
            replaced.Add(e.Name);

        data.Entries.RemoveAll(e => replaced.Contains(e.Name));
        data.Entries.AddRange(wanted);

        // solid everywhere: no see-through block can hide or show another one in the wrong order
        foreach (HubLayoutData.Entry e in data.Entries)
            e.Colour.a = 1f;
    }

    // A point given along a bridge: d = distance from the middle of the lobby, side = to the right of the way out, y = height
    private static Vector3 Along(Vector2 way, float d, float side, float y)
    {
        way.Normalize();
        return new Vector3(way.x * d + way.y * side, y, way.y * d - way.x * side);
    }

    private static readonly Vector2 ToFire = new Vector2(-1f, 1f);
    private static readonly Vector2 ToEarth = new Vector2(1f, 1f);
    private static readonly Vector2 ToWater = new Vector2(1f, -1f);

    private static List<HubLayoutData.Entry> PhaseDEntries()
    {
        var list = new List<HubLayoutData.Entry>();

        void Add(string name, string group, HubLayoutData.Kind kind, Vector3 position, Vector3 rotation, Vector3 size, Color colour, int crack = 0)
        {
            list.Add(new HubLayoutData.Entry
            {
                Name = name, Group = group, Kind = kind, Position = position, Rotation = rotation, Size = size, Colour = colour, Cracks = crack
            });
        }

        const HubLayoutData.Kind Floor = HubLayoutData.Kind.Floor;
        const HubLayoutData.Kind Step = HubLayoutData.Kind.Step;
        const HubLayoutData.Kind Wall = HubLayoutData.Kind.Wall;
        const HubLayoutData.Kind Dash = HubLayoutData.Kind.DashBlock;
        const HubLayoutData.Kind Pound = HubLayoutData.Kind.PoundBlock;

        // ---- FIRE: pad B stands on this pylon (top 4.5), reached by 2 steps of 1.5 from the spawn side
        Add("Arm_S_Pylon_W", "Lobby", Wall, new Vector3(-15f, 2f, -26f), Vector3.zero, new Vector3(6f, 5f, 6f), Lobby);
        Add("Pylon_Step_1", "Lobby", Step, new Vector3(-7.5f, 0.5f, -26f), Vector3.zero, new Vector3(3f, 2f, 4f), Lobby);
        Add("Pylon_Step_2", "Lobby", Step, new Vector3(-10.5f, 1f, -26f), Vector3.zero, new Vector3(3f, 4f, 4f), Lobby);

        // dead copper strips under the cables (0.05 above the floor)
        Add("Cable_A_Dais", "Fire_Cables", Floor, new Vector3(-2f, 1.05f, 27f), Vector3.zero, new Vector3(12f, 1f, 1f), Copper);
        Add("Cable_A_Floor", "Fire_Cables", Floor, new Vector3(-12.74f, -0.45f, 22.76f), new Vector3(0f, -45f, 0f), new Vector3(12f, 1f, 1f), Copper);
        Add("Cable_A_Bridge", "Fire_Cables", Floor, Along(ToFire, 40.6f, 1f, -0.45f), new Vector3(0f, -45f, 0f), new Vector3(1f, 1f, 31f), Copper);
        Add("Cable_B_Floor", "Fire_Cables", Floor, new Vector3(-15f, -0.45f, -4.5f), Vector3.zero, new Vector3(1f, 1f, 37f), Copper);
        Add("Cable_B_Bridge", "Fire_Cables", Floor, Along(ToFire, 38.2f, -1f, -0.46f), new Vector3(0f, -45f, 0f), new Vector3(1f, 1f, 36f), Copper);

        // ---- EARTH: the landslide. No face is upright (every tilt is 8 degrees or more), so no wall kick anywhere.
        void Rock(string name, float side, float y, float d, Vector3 size, float pitch, float yaw, float roll, int crack = 1)
        {
            Add(name, "Earth_Landslide", Dash, Along(ToEarth, d, side, y), new Vector3(pitch, 45f + yaw, roll), size,
                name == "Slide_Keystone" ? Keystone : Earth, crack);
        }

        Rock("Slide_Keystone", 0f, 2.7f, 50.2f, new Vector3(4f, 6f, 3f), 10f, 5f, -9f, 3);
        Rock("Slide_Front_L", -4.6f, 3f, 51.8f, new Vector3(6f, 7f, 4f), -9f, -12f, 10f);
        Rock("Slide_Front_R", 4.7f, 3.2f, 52f, new Vector3(6f, 7f, 4f), 11f, 10f, -9f);
        Rock("Slide_Side_L", -9.4f, 3f, 53f, new Vector3(6f, 7f, 5f), 12f, 15f, -10f);
        Rock("Slide_Side_R", 9.5f, 2.8f, 52.8f, new Vector3(6f, 7f, 5f), -10f, -14f, 11f);
        Rock("Slide_Back_1", -10.5f, 3.6f, 56f, new Vector3(8f, 11f, 4f), -10f, 8f, 9f);
        Rock("Slide_Back_2", -5.2f, 4.2f, 55.6f, new Vector3(8f, 12f, 4f), 9f, -6f, -10f);
        Rock("Slide_Back_3", 0f, 4f, 56f, new Vector3(8f, 11f, 4f), -11f, 5f, 8f);
        Rock("Slide_Back_4", 5.3f, 4.4f, 55.6f, new Vector3(8f, 12f, 4f), 8f, -9f, -9f);
        Rock("Slide_Back_5", 10.6f, 3.7f, 56f, new Vector3(8f, 11f, 4f), 12f, 7f, 10f);
        Rock("Slide_Top_1", -7.4f, 10.2f, 55.8f, new Vector3(4f, 3f, 4f), 18f, 30f, 14f);
        Rock("Slide_Top_2", 1.6f, 10.4f, 55.8f, new Vector3(3f, 3f, 3f), -25f, 15f, 20f);
        Rock("Slide_Top_3", 8f, 10.4f, 55.8f, new Vector3(4f, 3f, 3f), 15f, -35f, -22f);

        // ---- AIR: a solid hatch on the lid hole, held by 3 pins
        Add("Air_Hatch", "Air_Pins", Floor, new Vector3(-76f, -0.5f, -76f), Vector3.zero, new Vector3(8f, 1f, 8f), Earth);
        Add("Air_Pin_Ledge", "Air_Pins", Step, new Vector3(-92f, 0.5f, -92f), Vector3.zero, new Vector3(6f, 2f, 6f), Air);
        Add("Air_Pin_1", "Air_Pins", Pound, new Vector3(-73.5f, 1f, -88f), Vector3.zero, new Vector3(3f, 2f, 3f), Earth);
        Add("Air_Pin_2", "Air_Pins", Pound, new Vector3(-90f, 1f, -73f), Vector3.zero, new Vector3(3f, 2f, 3f), Earth);
        Add("Air_Pin_3", "Air_Pins", Pound, new Vector3(-92f, 2.5f, -92f), Vector3.zero, new Vector3(3f, 2f, 3f), Earth);

        // ---- WATER: 2 easy steps, 3 double-jump gates (4.7 each), then a 21.5 glide to the landing at 20
        var turned = new Vector3(0f, 135f, 0f);
        Add("Step_Water_1", "Water_Climb", Step, Along(ToWater, 33.28f, 0f, 1.3f), turned, new Vector3(4f, 1f, 4f), Water);
        Add("Step_Water_2", "Water_Climb", Step, Along(ToWater, 40.28f, 0f, 3.1f), turned, new Vector3(4f, 1f, 4f), Water);

        // the octagon of Secret A: every side is a lip tilted 15 degrees, so it cannot be kicked. The lips are 4 high (3 there):
        // a kick off their lower edge then ends 1.7 under the top.
        void Lily(int number, Vector3 top)
        {
            string name = "Water_Lily_" + number;
            Add(name + "_Cap_1", "Water_Climb", Floor, top + Vector3.down * 0.5f, Vector3.zero, new Vector3(7f, 1f, 7f), Water);
            Add(name + "_Cap_2", "Water_Climb", Floor, top + Vector3.down * 0.52f, Vector3.zero, new Vector3(9f, 1f, 5f), Water);
            Add(name + "_Cap_3", "Water_Climb", Floor, top + Vector3.down * 0.54f, Vector3.zero, new Vector3(5f, 1f, 9f), Water);
            for (int i = 0; i < 8; i++)
            {
                Vector3 away = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 4.603f;
                Add(name + "_Lip_" + (i + 1), "Water_Climb", Wall, top + away + Vector3.down * 2.062f, new Vector3(15f, i * 45f, 0f),
                    new Vector3(4f, 4f, 1f), Water);
            }
        }

        // side: plus = right of the way out, the south-west. It keeps them clear of the return ramp, on the other side.
        Lily(1, Along(ToWater, 50.78f, 1.5f, 8.3f));
        Lily(2, Along(ToWater, 57.84f, 13.7f, 13f));
        Lily(3, Along(ToWater, 64.9f, 1.5f, 17.7f));

        return list;
    }

    // ------------------------------------------------------------------
    // THE PREFAB
    // ------------------------------------------------------------------
    // Everything of the dark hub that is not a block. Public so it can be tried in a scene without saving an asset.
    public static GameObject BuildRoot(System.Func<string, Material> get)
    {
        var root = new GameObject("HubDark");

        Child(root, "Lights").AddComponent<HubLightDirector>();

        GameObject aurora = Child(root, "Aurora");
        aurora.AddComponent<MeshFilter>();
        aurora.AddComponent<MeshRenderer>().sharedMaterial = get("M_Hub_Aurora");
        aurora.AddComponent<HubAurora>();

        Motes(root, "Motes_Lobby", new Vector3(0f, 15f, 0f), new Vector3(130f, 60f, 130f), 3000, new Color(1f, 1.8f, 2.2f));
        Motes(root, "Motes_Fire", new Vector3(-120f, 15f, 120f), new Vector3(110f, 36f, 110f), 1500, new Color(2.2f, 0.9f, 0.4f));
        Motes(root, "Motes_Earth", new Vector3(120f, 15f, 120f), new Vector3(110f, 36f, 110f), 1500, new Color(0.6f, 2.1f, 0.8f));
        Motes(root, "Motes_Air", new Vector3(-120f, -12f, -120f), new Vector3(100f, 24f, 100f), 1500, new Color(1.6f, 1.9f, 2.2f));
        Motes(root, "Motes_Water", new Vector3(120f, 35f, -120f), new Vector3(110f, 36f, 110f), 1500, new Color(0.5f, 1.2f, 2.3f));

        // the cables: from each pad to the edge of the gap, side by side on the bridge
        Vector3 turnA = Along(ToFire, 25.1f, 1f, 0.15f);
        Vector3 turnB = new Vector3(-15f, 0.15f, 13.59f);
        HubCable cableA = Cable(root, "Cable_A", get("M_Hub_Cable"),
            new Vector3(3.5f, 1.65f, 27f), new Vector3(-8.2f, 1.65f, 27f), new Vector3(-8.2f, 0.15f, 27f), turnA, Along(ToFire, 56.2f, 1f, 0.15f));
        HubCable cableB = Cable(root, "Cable_B", get("M_Hub_Cable"),
            new Vector3(-15f, 4.65f, -24f), new Vector3(-15f, 4.65f, -22.8f), new Vector3(-15f, 0.15f, -22.8f), turnB, Along(ToFire, 56.2f, -1f, 0.15f));

        Conductor(root, "Conductor_A", new Vector3(5.5f, 1.5f, 27f), 0, cableA, get);
        Conductor(root, "Conductor_B", new Vector3(-15f, 4.5f, -26f), 1, cableB, get);

        // the gap of the Fire bridge
        GameObject bridge = Child(root, "FireBridge");
        HubBridgeSpark spark = bridge.AddComponent<HubBridgeSpark>();
        spark.EdgeA = Child(bridge, "EdgeA").transform;
        spark.EdgeA.position = Along(ToFire, 56.2f, 0f, 0.3f);
        spark.EdgeB = Child(bridge, "EdgeB").transform;
        spark.EdgeB.position = Along(ToFire, 76.4f, 0f, 0.3f);
        spark.Arcs = new[] { Arc(bridge, "Arc_1", get, 1.4f), Arc(bridge, "Arc_2", get, 1.4f) };

        Child(root, "EarthLandslide").AddComponent<HubLandslide>();
        Child(root, "AirHatch").AddComponent<HubDropHatch>();

        Material green = get("M_Hub_Cable_Pin");
        Cable(root, "PinTrace_1", green, new Vector3(-73.5f, 0.15f, -86.4f), new Vector3(-73.5f, 0.15f, -80f));
        Cable(root, "PinTrace_2", green, new Vector3(-88.4f, 0.15f, -73f), new Vector3(-80f, 0.15f, -73f));
        Cable(root, "PinTrace_3", green, new Vector3(-90.4f, 1.65f, -90.4f), new Vector3(-88.8f, 1.65f, -88.8f),
            new Vector3(-88.8f, 0.15f, -88.8f), new Vector3(-80f, 0.15f, -80f));

        return root;
    }

    private static GameObject Child(GameObject parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        return go;
    }

    private static void Motes(GameObject root, string name, Vector3 place, Vector3 size, int count, Color color)
    {
        GameObject go = Child(root, name);
        go.transform.localPosition = place;
        VisualEffect effect = go.AddComponent<VisualEffect>();
        effect.visualEffectAsset = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(MotesPath);
        effect.initialEventName = "";   // the script starts it

        HubMotes motes = go.AddComponent<HubMotes>();
        motes.BoxSize = size;
        motes.Count = count;
        motes.MoteColor = color;
    }

    private static LineRenderer Line(GameObject go, Material material, float width)
    {
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = material;
        line.widthMultiplier = width;
        line.numCornerVertices = 3;
        line.textureMode = LineTextureMode.Stretch;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    private static HubCable Cable(GameObject root, string name, Material material, params Vector3[] points)
    {
        GameObject go = Child(root, name);
        go.SetActive(false);   // so it builds once, with its points
        Line(go, material, 0.4f);
        HubCable cable = go.AddComponent<HubCable>();
        cable.Points = points;
        go.SetActive(true);
        return cable;
    }

    private static HubArc Arc(GameObject parent, string name, System.Func<string, Material> get, float width)
    {
        GameObject go = Child(parent, name);
        Line(go, get("M_Hub_Arc"), width).enabled = false;
        HubArc arc = go.AddComponent<HubArc>();
        arc.Width = width;
        return arc;
    }

    private static void Conductor(GameObject root, string name, Vector3 place, int index, HubCable cable, System.Func<string, Material> get)
    {
        GameObject go = Child(root, name);
        go.transform.localPosition = place;

        BoxCollider box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, 0.8f, 0f);
        box.size = new Vector3(3.6f, 1.6f, 3.6f);

        HubContact contact = go.AddComponent<HubContact>();
        contact.ChargeSeconds = 7f;

        GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(plate.GetComponent<MeshCollider>());
        plate.name = "Plate";
        plate.transform.SetParent(go.transform, false);
        plate.transform.localPosition = new Vector3(0f, 0.07f, 0f);
        plate.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        plate.transform.localScale = new Vector3(4f, 4f, 1f);
        MeshRenderer plateRenderer = plate.GetComponent<MeshRenderer>();
        plateRenderer.sharedMaterial = get("M_Hub_ConductorPad");
        plateRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var sparks = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SparksPath), go.transform);
        sparks.name = "Sparks";
        sparks.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        if (sparks.TryGetComponent(out PropSparkBurst timer)) timer.enabled = false;   // HubConductor decides when

        HubConductor conductor = go.AddComponent<HubConductor>();
        conductor.LightIndex = index;
        conductor.Cable = cable;
        conductor.Plate = plateRenderer;
        conductor.Arc = Arc(go, "Arc", get, 0.3f);
        conductor.Sparks = sparks.GetComponent<ParticleSystem>();
    }
}
#endif
