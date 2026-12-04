#if UNITY_EDITOR
using KinematicCharacterController;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// EDITOR ONLY. GameObject > Elemento > Air > ... builds the Air world objects.
// Every menu first SAYS what it will create and asks. Ctrl+Z removes the object.
// New materials (only if missing, never overwritten): M_Wind and M_Shape_Data in Assets/Art/Materials/Level.
public static class ElementoAirBuilders
{
    private const string CrumbleFxPath = "Assets/Prefabs/VFX/Level/Interactables/FX_Crumble.prefab";

    [MenuItem("GameObject/Elemento/Air/Updraft Fan", false, 40)]
    private static void CreateUpdraft(MenuCommand command)
    {
        if (!Ask("Updraft Fan", "- UpdraftFan (column 3 x 8)\n- Fan picture and wind arrows (no colliders)\n- Material M_Wind if missing")) return;

        GameObject root = NewRoot("UpdraftFan", command);
        UpdraftFan fan = root.AddComponent<UpdraftFan>();

        NewCube("FanBase", root.transform, new Vector3(0f, 0.1f, 0f), new Vector3(3f, 0.2f, 2f), GridMaterial("M_Level_Cyan"));
        fan.Arrows = NewArrows(root.transform);
        fan.Apply();

        Finish(root);
    }

    [MenuItem("GameObject/Elemento/Air/Gust Lane", false, 41)]
    private static void CreateGust(MenuCommand command)
    {
        if (!Ask("Gust Lane", "- GustLane (10 long, 3 wide, blows to the right)\n- Wind arrows (no collider)\n- Material M_Wind if missing")) return;

        GameObject root = NewRoot("GustLane", command);
        GustLane lane = root.AddComponent<GustLane>();
        lane.Arrows = NewArrows(root.transform);
        lane.Apply();

        Finish(root);
    }

    [MenuItem("GameObject/Elemento/Air/Ship Cannon", false, 42)]
    private static void CreateShipCannon(MenuCommand command)
    {
        if (!Ask("Ship Cannon", "- ShipCannon with a solid 1.6 x 1.6 body\n- A barrel (tube, flared nozzle, rear cap) that turns with Direction and kicks back at each shot\n- A platform template 4 x 1 (PhysicsMover)\n- A copy of FX_Crumble as the burst effect, if found")) return;

        GameObject root = NewRoot("ShipCannon", command);
        ShipCannon cannon = root.AddComponent<ShipCannon>();

        GameObject body = NewCube("Body", root.transform, Vector3.zero, new Vector3(1.6f, 1.6f, 1.6f), GridMaterial("M_Level_Cyan"));
        body.AddComponent<BoxCollider>();

        // the barrel: built pointing right, the script turns it with Direction
        GameObject barrel = NewChild("Barrel", root.transform, Vector3.zero);
        cannon.Barrel = barrel.transform;
        Material shape = ElementoMaterials.Find("M_Level_Shape", "Elemento/NeonShape");
        NewPrism("Tube", barrel.transform, 0.5f, 0.4f, 0.45f, shape);
        NewPrism("Nozzle", barrel.transform, 0.9f, 0.62f, 0.15f, shape);   // the flared mouth
        NewPrism("RearCap", barrel.transform, -0.95f, 0.5f, 0.25f, shape);
        cannon.MuzzleDistance = 1.2f;

        GameObject platform = NewChild("Platform", root.transform, Vector3.zero);
        GameObject visual = NewCube("Visual", platform.transform, Vector3.zero, Vector3.one, GridMaterial("M_Level_Cyan"));

        NeonBlock block = platform.AddComponent<NeonBlock>();   // adds the Box Collider
        block.Visual = visual.transform;

        platform.AddComponent<PhysicsMover>();                  // adds the Rigidbody
        cannon.Platform = platform.AddComponent<ShipPlatform>();

        block.Anchor = NeonBlock.AnchorType.Center;
        block.CellSize = 0.5f;
        block.Size = new Vector3Int(8, 2, 4);
        block.Apply();
        platform.transform.localPosition = new Vector3(3.2f, 0f, 0f);

        GameObject fx = AssetDatabase.LoadAssetAtPath<GameObject>(CrumbleFxPath);

        if (fx != null)
        {
            GameObject copy = (GameObject)PrefabUtility.InstantiatePrefab(fx, root.transform);
            copy.name = "BurstEffect";
            cannon.BurstEffect = copy.GetComponentInChildren<ParticleSystem>();

            if (cannon.BurstEffect != null)
            {
                ParticleSystem.MainModule main = cannon.BurstEffect.main;
                main.playOnAwake = false;
            }
        }
        else
        {
            Debug.LogWarning("Elemento: " + CrumbleFxPath + " not found, drag a burst effect into Burst Effect yourself.");
        }

        Finish(root);
    }

    [MenuItem("GameObject/Elemento/Air/Data Shards (Drift)", false, 43)]
    private static void CreateDrift(MenuCommand command)
    {
        CreateShards(command, DataShards.ShardMode.Drift);
    }

    [MenuItem("GameObject/Elemento/Air/Data Shards (Stream)", false, 44)]
    private static void CreateStream(MenuCommand command)
    {
        CreateShards(command, DataShards.ShardMode.Stream);
    }

    private static void CreateShards(MenuCommand command, DataShards.ShardMode mode)
    {
        if (!Ask("Data Shards (" + mode + ")", "- DataShards in " + mode + " mode\n- One shard template (2 pyramids, sphere trigger, Hazard)\n- Material M_Shape_Data if missing")) return;

        GameObject root = NewRoot("DataShards_" + mode, command);
        DataShards shards = root.AddComponent<DataShards>();
        shards.Mode = mode;

        if (mode == DataShards.ShardMode.Stream)
            shards.FallSpeed = 2f;

        GameObject template = NewChild("Template", root.transform, Vector3.zero);
        SphereCollider hit = template.AddComponent<SphereCollider>();
        hit.isTrigger = true;
        hit.radius = 0.26f;
        template.AddComponent<Hazard>();

        Material pink = MakeShardMaterial();

        // uneven on purpose, so it does not look like the Diamond collectible
        NewPyramid("Top", template.transform, 0f, 0.55f, pink);
        NewPyramid("Bottom", template.transform, 180f, 0.3f, pink);

        shards.Template = template;
        Finish(root);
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

    private static void Finish(GameObject root)
    {
        Selection.activeGameObject = root;
        EditorUtility.SetDirty(root);
    }

    private static GameObject NewChild(string name, Transform parent, Vector3 position)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        return go;
    }

    // a picture cube, without collider
    private static GameObject NewCube(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        Dress(go.GetComponent<MeshRenderer>(), material);
        return go;
    }

    private static Transform NewArrows(Transform parent)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "Arrows";
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        Dress(go.GetComponent<MeshRenderer>(), MakeWindMaterial());
        return go.transform;
    }

    // an 8-sided column lying along +X (the barrel parts). x = where it starts.
    private static void NewPrism(string name, Transform parent, float x, float radius, float length, Material material)
    {
        GameObject go = NewChild(name, parent, new Vector3(x, 0f, 0f));
        go.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);   // the column's up becomes +X

        NeonShapeMesh shape = go.AddComponent<NeonShapeMesh>();
        shape.Shape = NeonShapeMesh.ShapeType.Prism;
        shape.Sides = 8;
        shape.RotationOffset = 22.5f;
        shape.Radius = radius;
        shape.Height = length;
        shape.FitBoxCollider = false;
        Dress(go.GetComponent<MeshRenderer>(), material);
        shape.Build();
    }

    private static void NewPyramid(string name, Transform parent, float flip, float height, Material material)
    {
        GameObject go = NewChild(name, parent, Vector3.zero);
        go.transform.localRotation = Quaternion.Euler(0f, 0f, flip);

        NeonShapeMesh shape = go.AddComponent<NeonShapeMesh>();   // adds the mesh components
        shape.Shape = NeonShapeMesh.ShapeType.Pyramid;
        shape.Sides = 4;
        shape.Radius = 0.3f;
        shape.Height = height;
        shape.FitBoxCollider = false;
        Dress(go.GetComponent<MeshRenderer>(), material);
        shape.Build();
    }

    private static void Dress(MeshRenderer renderer, Material material)
    {
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        if (material != null)
            renderer.sharedMaterial = material;
    }

    private static Material GridMaterial(string name)
    {
        return ElementoMaterials.Find(name, "Elemento/NeonGrid");
    }

    private static Material MakeWindMaterial()
    {
        Material m = MakeMaterial("M_Wind", "Elemento/DashZone", out bool isNew);

        if (isNew)
        {
            // pale and soft, so wind never looks like the orange dash zone
            m.SetColor("_Color", new Color(0.7f, 1.6f, 1.4f, 1f));
            m.SetColor("_HotColor", new Color(1.8f, 2.4f, 2.2f, 1f));
            m.SetColor("_TailColor", new Color(0.15f, 0.7f, 0.7f, 1f));
            m.SetColor("_FrameColor", new Color(0.3f, 0.9f, 0.8f, 1f));
            m.SetFloat("_Spacing", 1.6f);
            m.SetFloat("_Thickness", 0.06f);
            m.SetFloat("_Speed", 1.8f);
            m.SetFloat("_FrameWidth", 0f);
            m.SetFloat("_Fill", 0.02f);
            m.SetFloat("_GlowStrength", 0.3f);
        }

        return m;
    }

    private static Material MakeShardMaterial()
    {
        Material m = MakeMaterial("M_Shape_Data", "Elemento/NeonShape", out bool isNew);

        if (isNew)
        {
            m.SetColor("_EdgeColor", new Color(3f, 0.15f, 0.9f));
            m.SetColor("_FillColor", new Color(0.12f, 0f, 0.05f));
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
