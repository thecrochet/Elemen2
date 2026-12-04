#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// EDITOR ONLY. GameObject > Elemento > Water > ... builds the Water world objects.
// Every menu first SAYS what it will create and asks. Ctrl+Z removes the object.
// New materials (only if missing, never overwritten), in Assets/Art/Materials/Level:
// M_Conveyor, M_Level_Vapor, M_Level_Ice_Pad, M_Coolant, M_Leak_Calm, M_Leak_Electric
public static class ElementoWaterBuilders
{
    private const string BreakFxPath = "Assets/Prefabs/VFX/Level/Interactables/FX_BreakBurst.prefab";

    [MenuItem("GameObject/Elemento/Water/Conveyor Panel", false, 45)]
    private static void CreateConveyor(MenuCommand command)
    {
        if (!Ask("Conveyor Panel", "- A solid panel 6 x 1 with arrows on its front\n- Material M_Conveyor if missing")) return;

        GameObject root = NewRoot("ConveyorPanel", command);
        GameObject visual = NewCube("Visual", root.transform, ElementoMaterials.Find("M_Level_Cyan", "Elemento/NeonGrid"));

        NeonBlock block = root.AddComponent<NeonBlock>();
        block.Visual = visual.transform;

        ConveyorPanel belt = root.AddComponent<ConveyorPanel>();
        belt.Arrows = NewQuad("Arrows", root.transform, ConveyorMaterial());
        belt.Apply();

        Selection.activeGameObject = root;
    }

    [MenuItem("GameObject/Elemento/Water/Vapor Pad (to ceiling)", false, 46)]
    private static void CreateVapor(MenuCommand command)
    {
        CreatePad(command, GravityPad.PadType.Vapor);
    }

    [MenuItem("GameObject/Elemento/Water/Ice Pad (to ground)", false, 47)]
    private static void CreateIce(MenuCommand command)
    {
        CreatePad(command, GravityPad.PadType.Ice);
    }

    private static void CreatePad(MenuCommand command, GravityPad.PadType type)
    {
        if (!Ask(type + " Pad", "- A thin trigger pad 3 wide (not solid: put it on a floor or ceiling)\n- Its material if missing")) return;

        bool vapor = type == GravityPad.PadType.Vapor;

        Material material = vapor
            ? GridColors("M_Level_Vapor", new Color(2.2f, 1.6f, 3.2f), new Color(0.05f, 0.03f, 0.08f))
            : GridColors("M_Level_Ice_Pad", new Color(1.2f, 2.6f, 3.2f), new Color(0.02f, 0.08f, 0.12f));

        GameObject root = NewRoot(type + "Pad", command);
        GravityPad pad = root.AddComponent<GravityPad>();   // adds the Box Collider
        pad.Type = type;
        pad.Visual = NewCube("Visual", root.transform, material).transform;
        pad.Apply();

        Selection.activeGameObject = root;
    }

    [MenuItem("GameObject/Elemento/Water/Coolant Pool (swim zone)", false, 48)]
    private static void CreateSwimPool(MenuCommand command)
    {
        CreatePool(command, WaterZone.PoolMode.Swim);
    }

    [MenuItem("GameObject/Elemento/Water/Coolant Pool (float zone)", false, 49)]
    private static void CreateFloatPool(MenuCommand command)
    {
        CreatePool(command, WaterZone.PoolMode.Float);
    }

    private static void CreatePool(MenuCommand command, WaterZone.PoolMode mode)
    {
        string what = mode == WaterZone.PoolMode.Swim
            ? "- WaterZone 12 x 8, SWIM mode: every Jump press is a stroke"
            : "- WaterZone 12 x 8, FLOAT mode: normal jumps, weak gravity, slow movement, hold Jump = bigger jump";

        if (!Ask("Coolant Pool (" + mode + ")", what + "\n- A see-through quad (no collider)\n- Material M_Coolant (or M_Coolant_Float) if missing, needs Coolant.shader")) return;

        GameObject root = NewRoot("CoolantPool_" + mode, command);
        WaterZone zone = root.AddComponent<WaterZone>();
        zone.Mode = mode;

        Material material;

        if (mode == WaterZone.PoolMode.Float)
        {
            zone.GravityScale = 0.35f;
            zone.MaxSinkSpeed = 5f;
            zone.JumpScale = 0.85f;
            zone.MoveSpeedScale = 0.7f;

            material = MakeMaterial("M_Coolant_Float", "Elemento/Coolant", out bool isNew);

            if (isNew)
            {
                TintFloatPool(material);
            }
        }
        else
        {
            material = MakeMaterial("M_Coolant", "Elemento/Coolant", out _);
        }

        zone.Visual = NewQuad("Visual", root.transform, material);
        zone.Apply();

        Selection.activeGameObject = root;
    }

    private static void TintFloatPool(Material m)
    {
        m.SetColor("_Color", new Color(0.1f, 0.7f, 0.6f, 0.16f));
        m.SetColor("_LineColor", new Color(0.5f, 2.4f, 1.8f, 1f));
    }

    [MenuItem("GameObject/Elemento/Water/Memory Leak (jellyfish)", false, 50)]
    private static void CreateLeak(MenuCommand command)
    {
        if (!Ask("Memory Leak", "- A jellyfish: half dome on a cylinder with 4 thin tentacles, and a kill ring\n- Materials M_Leak_Calm and M_Leak_Electric if missing\n- A copy of FX_BreakBurst, if found")) return;

        Material calm = ShapeColors("M_Leak_Calm", new Color(0.2f, 2.6f, 1.8f), new Color(0f, 0.08f, 0.06f));
        Material electric = ShapeColors("M_Leak_Electric", new Color(3.4f, 2.8f, 0.2f), new Color(0.12f, 0.09f, 0f));

        GameObject root = NewRoot("MemoryLeak", command);
        MemoryLeak leak = root.AddComponent<MemoryLeak>();
        leak.CalmMaterial = calm;
        leak.ElectricMaterial = electric;

        GameObject visual = NewChild("Visual", root.transform);
        leak.Visual = visual.transform;

        var tinted = new System.Collections.Generic.List<Renderer>();

        // the pivot is the base of the dome. The dome is 4 rings, each smaller, so it reads as a half dome.
        float[] radius = { 0.62f, 0.56f, 0.44f, 0.27f };
        float[] length = { 0.12f, 0.12f, 0.12f, 0.1f };
        float y = 0f;

        for (int i = 0; i < radius.Length; i++)
        {
            tinted.Add(NewColumn("Dome_" + i, visual.transform, y, radius[i], length[i], 12, calm).GetComponent<Renderer>());
            y += length[i];
        }

        // the cylinder body under the dome (it stays calm-coloured)
        NewColumn("Body", visual.transform, -0.6f, 0.42f, 0.6f, 12, calm);

        // thin tentacles of different lengths
        for (int i = 0; i < 4; i++)
        {
            float len = i % 2 == 0 ? 0.95f : 0.7f;
            tinted.Add(NewColumn("Tentacle_" + i, visual.transform, -0.6f - len, 0.035f, len, 3, calm, new Vector3(-0.27f + 0.18f * i, 0f, 0f)).GetComponent<Renderer>());
        }

        leak.ElectricParts = tinted.ToArray();
        leak.HeadHeight = y;

        // the ring is built with radius 1, the script scales it to Kill Radius
        GameObject ringRoot = NewChild("Ring", root.transform);
        NeonShapeMesh ring = NewShape("Shape", ringRoot.transform, electric);
        ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ring.Shape = NeonShapeMesh.ShapeType.Ring;
        ring.Sides = 32;
        ring.Radius = 1f;
        ring.InnerRadius = 0.94f;
        ring.Height = 0.05f;
        ring.Build();
        ringRoot.SetActive(false);
        leak.Ring = ringRoot;

        GameObject fx = AssetDatabase.LoadAssetAtPath<GameObject>(BreakFxPath);

        if (fx != null)
        {
            GameObject copy = (GameObject)PrefabUtility.InstantiatePrefab(fx, root.transform);
            copy.name = "BreakEffect";
            copy.transform.localPosition = Vector3.zero;
            leak.BreakEffect = copy.GetComponentInChildren<ParticleSystem>();

            if (leak.BreakEffect != null)
            {
                ParticleSystem.MainModule main = leak.BreakEffect.main;
                main.playOnAwake = false;
            }
        }

        Selection.activeGameObject = root;
    }

    // a vertical column (prism) from y up to y + length
    private static GameObject NewColumn(string name, Transform parent, float y, float radius, float length, int sides, Material material, Vector3? offset = null)
    {
        NeonShapeMesh shape = NewShape(name, parent, material);
        shape.transform.localPosition = new Vector3(0f, y, 0f) + (offset ?? Vector3.zero);
        shape.Shape = NeonShapeMesh.ShapeType.Prism;
        shape.Sides = sides;
        shape.Radius = radius;
        shape.Height = length;
        shape.Build();
        return shape.gameObject;
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------
    private static bool Ask(string title, string what)
    {
        return EditorUtility.DisplayDialog("Create " + title + "?", "This will create:\n\n" + what, "Create", "Cancel");
    }

    private static GameObject NewRoot(string name, MenuCommand command)
    {
        GameObject root = new GameObject(name);
        GameObjectUtility.SetParentAndAlign(root, command.context as GameObject);
        Undo.RegisterCreatedObjectUndo(root, "Create " + name);
        return root;
    }

    private static GameObject NewChild(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go;
    }

    private static NeonShapeMesh NewShape(string name, Transform parent, Material material)
    {
        GameObject go = NewChild(name, parent);
        NeonShapeMesh shape = go.AddComponent<NeonShapeMesh>();   // adds the mesh components
        shape.FitBoxCollider = false;
        Dress(go.GetComponent<MeshRenderer>(), material);
        return shape;
    }

    private static GameObject NewCube(string name, Transform parent, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        Dress(go.GetComponent<MeshRenderer>(), material);
        return go;
    }

    private static Transform NewQuad(string name, Transform parent, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        Dress(go.GetComponent<MeshRenderer>(), material);
        return go.transform;
    }

    private static void Dress(MeshRenderer renderer, Material material)
    {
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        if (material != null)
            renderer.sharedMaterial = material;
    }

    private static Material ConveyorMaterial()
    {
        Material m = MakeMaterial("M_Conveyor", "Elemento/DashZone", out bool isNew);

        if (isNew)
        {
            m.SetColor("_Color", new Color(0.3f, 1.2f, 3f, 1f));
            m.SetColor("_HotColor", new Color(1.2f, 2.4f, 3.4f, 1f));
            m.SetColor("_TailColor", new Color(0.05f, 0.4f, 1f, 1f));
            m.SetColor("_FrameColor", new Color(0.3f, 1.2f, 2f, 1f));
            m.SetFloat("_Spacing", 0.6f);
            m.SetFloat("_Speed", 2f);
            m.SetFloat("_TailLength", 0.2f);
            m.SetFloat("_StreakStrength", 0f);
            m.SetFloat("_FadeLength", 0f);
        }

        return m;
    }

    private static Material GridColors(string name, Color edge, Color fill)
    {
        Material m = MakeMaterial(name, "Elemento/NeonGrid", out bool isNew);

        if (isNew)
        {
            m.SetColor("_EdgeColor", edge);
            m.SetColor("_FillColor", fill);
            m.SetColor("_GridColor", edge * 0.3f);
        }

        return m;
    }

    private static Material ShapeColors(string name, Color edge, Color fill)
    {
        Material m = MakeMaterial(name, "Elemento/NeonShape", out bool isNew);

        if (isNew)
        {
            m.SetColor("_EdgeColor", edge);
            m.SetColor("_FillColor", fill);
        }

        return m;
    }

    private static Material MakeMaterial(string name, string shaderName, out bool isNew)
    {
        isNew = false;
        string path = ElementoMaterials.Folder + "/" + name + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (existing != null) return existing;

        Shader shader = Shader.Find(shaderName);

        if (shader == null || !AssetDatabase.IsValidFolder(ElementoMaterials.Folder))
        {
            Debug.LogWarning("Elemento: could not create " + name + " (check the shader " + shaderName + " and the folder " + ElementoMaterials.Folder + ").");
            return null;
        }

        Material material = new Material(shader);
        AssetDatabase.CreateAsset(material, path);
        isNew = true;
        return material;
    }
}
#endif
