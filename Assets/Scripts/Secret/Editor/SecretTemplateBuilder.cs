using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Elemento > Secret > Build Secret Template
// Makes the template scene of the BAD SECTORS, its materials, and 3 small test levels for the first portal.
// It says what it will create and asks first. It never changes LEVEL_TEMPLATE, a prefab, an old material or the hub.
// Levels made with the Level Table Builder do not need this menu: copied from LEVEL_TEMPLATE_SECRET they have everything.
// A material that already exists is never touched: what you changed in it stays. (Only the blocks that still have the old neon shader get the bricks.)
public static class SecretTemplateBuilder
{
    private const string Menu = "Elemento/Secret/Build Secret Template";
    private const string Normal = "Assets/Scenes/Templates/LEVEL_TEMPLATE.unity";
    private const string Template = "Assets/Scenes/Templates/LEVEL_TEMPLATE_SECRET.unity";
    private const string Folder = "Assets/Scenes/Levels/Secret";
    private const string MaterialFolder = "Assets/ART/Materials/Secret";
    private const string WorldPath = "Assets/Data/Worlds/World_SecretA.asset";
    private const string GlowPath = "Assets/ART/Materials/Level/M_Diamond_Shine.mat";
    private const string PixelShader = "Hidden/Elemento/Secret Pixel";
    private const string SkyShader = "Elemento/SecretSky";
    private const string BlockShader = "Elemento/SecretBlock";
    private const string HoleShader = "Elemento/SecretHole";
    private const string ObjectShader = "Elemento/SecretObject";
    private const string LookFolder = "Assets/Data/Secret";
    private const string LookPath = LookFolder + "/Look_A_Heatsink.asset";
    private const string CrackPath = "Assets/ART/Materials/Level/M_Crack_Worn.mat";
    private const string HoleName = "StartHole";

    // DEAD HEATSINK, amber: from the darkest to the brightest (PAL['amber'] of AI_CONTEXT/refs/secret_look_reference.py)
    private static readonly string[] Amber = { "#050301", "#0d0702", "#190d03", "#2b1705", "#4f2b08", "#8a4e0e", "#cf8a22", "#ffdf7a" };

    // ------------------------------------------------------------------
    // THE 3 TEST LEVELS (world units). Blocks: left, top, width, height.
    // ------------------------------------------------------------------
    private class Room
    {
        public string Name;
        public string Next;
        public Vector4[] Blocks;
        public Vector2[] Spikes;
        public Vector2[] Saws;
        public Vector2 Diamond;
        public Vector2 Portal;
        public Rect View;      // what the camera may show
        public float KillY;
    }

    private static readonly Room[] Rooms =
    {
        new Room
        {
            Name = "SECRETA_L01", Next = "SECRETA_L02", KillY = -20f, View = new Rect(-21f, -6f, 83f, 20f),
            Blocks = new[] { new Vector4(-21, 15, 1, 16), new Vector4(-20, -1, 40, 12), new Vector4(20, 1, 14, 14), new Vector4(39, 1, 22, 14), new Vector4(61, 15, 1, 28) },
            Spikes = new[] { new Vector2(3, -1), new Vector2(12, -1), new Vector2(13, -1), new Vector2(27, 1), new Vector2(46, 1), new Vector2(47, 1) },
            Saws = new Vector2[0], Diamond = new Vector2(36.5f, 4.5f), Portal = new Vector2(57, 2)
        },
        new Room
        {
            Name = "SECRETA_L02", Next = "SECRETA_L03", KillY = -20f, View = new Rect(-21f, -6f, 83f, 20f),
            Blocks = new[] { new Vector4(-21, 15, 1, 16), new Vector4(-20, -1, 20, 12), new Vector4(0, 1, 12, 14), new Vector4(4, 9, 7, 2), new Vector4(16, 3, 12, 16), new Vector4(32, 5, 8, 2), new Vector4(44, 1, 17, 14), new Vector4(61, 15, 1, 28) },
            Spikes = new[] { new Vector2(-4, -1), new Vector2(20, 3), new Vector2(21, 3), new Vector2(50, 1), new Vector2(51, 1) },
            Saws = new[] { new Vector2(6, 1), new Vector2(25, 3) }, Diamond = new Vector2(36, 8), Portal = new Vector2(57, 2)
        },
        new Room
        {
            Name = "SECRETA_L03", Next = "HUB", KillY = -28f, View = new Rect(-21f, -15f, 83f, 26f),
            Blocks = new[] { new Vector4(-21, 12, 1, 40), new Vector4(-20, -1, 18, 1), new Vector4(2, -3, 6, 1), new Vector4(11, -5, 6, 1), new Vector4(20, -7, 6, 1), new Vector4(30, -9, 31, 12), new Vector4(61, 12, 1, 33) },
            Spikes = new[] { new Vector2(-5, -1), new Vector2(38, -9), new Vector2(39, -9), new Vector2(48, -9) },
            Saws = new[] { new Vector2(43, -9) }, Diamond = new Vector2(23, -4), Portal = new Vector2(57, -8)
        }
    };

    private static string PathOf(Room room) => Folder + "/" + room.Name + ".unity";

    // ------------------------------------------------------------------
    [MenuItem(Menu)]
    private static void Build()
    {
        string missing = Missing();
        if (missing.Length > 0)
        {
            EditorUtility.DisplayDialog("Build Secret Template", "Nothing was changed. Missing:\n\n" + missing, "OK");
            return;
        }

        // the browser demo has its own list of scenes: these levels must not go in it
        UnityEditor.Build.Profile.BuildProfile profile = UnityEditor.Build.Profile.BuildProfile.GetActiveBuildProfile();
        if (profile != null && profile.name.StartsWith("Web"))
        {
            EditorUtility.DisplayDialog("Build Secret Template",
                "Nothing was changed. The active build profile is \"" + profile.name + "\", and the secret levels must stay out of the web demo.\n\n" +
                "Open File > Build Profiles, choose \"Playtest - Windows\", press Switch Profile, then run this again.", "OK");
            return;
        }

        List<string> scenes = new List<string> { Template };
        scenes.AddRange(Rooms.Select(PathOf));
        List<string> there = scenes.Where(File.Exists).ToList();

        string text =
            "CREATES (only what is missing):\n" +
            "- LEVEL_TEMPLATE_SECRET, a copy of LEVEL_TEMPLATE\n" +
            "- SECRETA_L01, L02, L03: 3 small test levels\n" +
            "- 15 materials in " + MaterialFolder + "\n" +
            "- the theme Look_A_Heatsink in " + LookFolder + "\n\n" +
            "CHANGES:\n" +
            "- World_SecretA: 3 levels\n" +
            "- the build list: adds the 3 test levels at the end\n\n" +
            "It does not touch LEVEL_TEMPLATE, the prefabs, the other materials or the hub.";

        bool replace = false;
        if (there.Count == 0)
        {
            if (!EditorUtility.DisplayDialog("Build Secret Template", text, "Create", "Cancel")) return;
        }
        else
        {
            text += "\n\nALREADY THERE:\n- " + string.Join("\n- ", there.Select(Path.GetFileNameWithoutExtension)) +
                    "\n\n\"Replace\" makes these scenes again: everything you did in them is LOST.";
            int choice = EditorUtility.DisplayDialogComplex("Build Secret Template", text, "Only what is missing", "Cancel", "Replace");
            if (choice == 1) return;
            replace = choice == 2;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string before = SceneManager.GetActiveScene().path;

        Dictionary<string, Material> materials = MakeMaterials();

        // no scene file may be open while it is copied
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        try
        {
            if (replace || !File.Exists(Template))
            {
                Copy(Normal, Template);
                Scene scene = EditorSceneManager.OpenScene(Template, OpenSceneMode.Single);
                MakeSecret(scene, materials);
                EditorSceneManager.SaveScene(scene);
            }

            for (int i = 0; i < Rooms.Length; i++)
            {
                string path = PathOf(Rooms[i]);
                if (!replace && File.Exists(path)) continue;
                Copy(Template, path);
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                MakeRoom(scene, Rooms[i], i + 1, materials);
                EditorSceneManager.SaveScene(scene);
            }

            AddToBuildList();

            WorldData world = AssetDatabase.LoadAssetAtPath<WorldData>(WorldPath);
            world.LevelCount = Rooms.Length;
            EditorUtility.SetDirty(world);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            if (!string.IsNullOrEmpty(before) && File.Exists(before)) EditorSceneManager.OpenScene(before, OpenSceneMode.Single);
        }

        Debug.Log("Secret template: done. Open SECRETA_L01 and press Play, or go through the secret portal of the hub.");
    }

    private static string Missing()
    {
        string list = "";
        if (!File.Exists(Normal)) list += "- " + Normal + "\n";
        if (Shader.Find(PixelShader) == null) list += "- SecretPixel.shader\n";
        if (Shader.Find(SkyShader) == null) list += "- SecretSky.shader\n";
        if (Shader.Find(BlockShader) == null) list += "- SecretBlock.shader\n";
        if (Shader.Find(HoleShader) == null) list += "- SecretHole.shader\n";
        if (Shader.Find(ObjectShader) == null) list += "- SecretObject.shader\n";
        if (!File.Exists(CrackPath)) list += "- " + CrackPath + "\n";
        if (!File.Exists(GlowPath)) list += "- " + GlowPath + "\n";
        if (AssetDatabase.LoadAssetAtPath<WorldData>(WorldPath) == null) list += "- " + WorldPath + "\n";
        foreach (string prefab in new[] { "Ground_20x1", "Spike", "Saw", "Diamond" })
            if (Prefab(prefab) == null) list += "- the prefab " + prefab + "\n";
        return list;
    }

    // ------------------------------------------------------------------
    // MATERIALS
    // ------------------------------------------------------------------
    public static Dictionary<string, Material> MakeMaterials()
    {
        MakeFolder(MaterialFolder);
        Dictionary<string, Material> made = new Dictionary<string, Material>();

        made["Level"] = Block("M_Level_Secret", false);
        made["Walls"] = Block("M_Level_Secret_Walls", false);
        made["Ledge"] = Block("M_Ledge_Secret", false);
        made["OneWay"] = Block("M_OneWay_Secret", true);
        made["Sky"] = FromShader("M_SecretSky", SkyShader);
        made["Heatsink"] = FromShader("M_SecretSky_Heatsink", SkyShader, "_Scene", 0f);
        made["Hole"] = FromShader("M_SecretHole", HoleShader);
        made["Pixel"] = FromShader("M_SecretPixel", PixelShader);
        // what is not a brick (the numbers = Kind in SecretObject.shader)
        made["Hazard"] = FromShader("M_Secret_Hazard", ObjectShader, "_Kind", 0f);
        made["Crumble"] = FromShader("M_Secret_Crumble", ObjectShader, "_Kind", 1f);
        made["DashWall"] = FromShader("M_Secret_DashWall", ObjectShader, "_Kind", 2f);
        made["Ball"] = FromShader("M_Secret_Ball", ObjectShader, "_Kind", 3f);
        made["Diamond"] = FromShader("M_Secret_Diamond", ObjectShader, "_Kind", 4f);
        made["DiamondGlow"] = DiamondGlow();
        made["Crack"] = Crack();
        MakeLook(made["Heatsink"]);
        AssetDatabase.SaveAssets();
        return made;
    }

    private static Material Block(string name, bool oneWay)
    {
        Material block = FromShader(name, BlockShader, "_OneWay", oneWay ? 1f : 0f);
        if (block.shader.name == BlockShader) return block;

        // made by the first version of this builder, with the neon lines of the normal levels
        block.shader = Shader.Find(BlockShader);
        block.SetFloat("_OneWay", oneWay ? 1f : 0f);
        block.renderQueue = -1;
        EditorUtility.SetDirty(block);
        return block;
    }

    // the cracks of the normal dash wall, in dark orange
    private static Material Crack()
    {
        string path = MaterialFolder + "/M_Secret_Crack.mat";
        Material there = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (there != null) return there;

        Material made = new Material(AssetDatabase.LoadAssetAtPath<Material>(CrackPath));
        made.SetColor("_Color", new Color(0.6f, 0.13f, 0.01f));
        made.SetColor("_GlowColor", new Color(0.12f, 0.025f, 0f));
        made.SetColor("_WearColor", new Color(0.1f, 0.025f, 0f));
        AssetDatabase.CreateAsset(made, path);
        return made;
    }

    // the glow of the normal diamond, smaller and bluer
    private static Material DiamondGlow()
    {
        string path = MaterialFolder + "/M_Secret_DiamondGlow.mat";
        Material there = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (there != null) return there;

        Material made = new Material(AssetDatabase.LoadAssetAtPath<Material>(GlowPath));
        made.SetColor("_HaloColor", new Color(0.1f, 0.7f, 1.6f));
        made.SetFloat("_HaloStrength", 0.22f);
        made.SetFloat("_HaloSize", 0.7f);
        made.SetFloat("_SparkStrength", 0.6f);
        made.SetFloat("_SparkSize", 0.35f);
        AssetDatabase.CreateAsset(made, path);
        return made;
    }

    // the theme of the first portal. Your changes in it stay.
    private static SecretLook MakeLook(Material background)
    {
        SecretLook there = AssetDatabase.LoadAssetAtPath<SecretLook>(LookPath);
        if (there != null) return there;

        MakeFolder(LookFolder);
        SecretLook look = ScriptableObject.CreateInstance<SecretLook>();
        look.Colors = new Color[Amber.Length];
        for (int i = 0; i < Amber.Length; i++) ColorUtility.TryParseHtmlString(Amber[i], out look.Colors[i]);
        look.Background = background;
        AssetDatabase.CreateAsset(look, LookPath);
        return look;
    }

    private static Material FromShader(string name, string shader, string number = null, float value = 0f)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Material there = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (there != null) return there;

        Material made = new Material(Shader.Find(shader));
        if (number != null) made.SetFloat(number, value);
        AssetDatabase.CreateAsset(made, path);
        return made;
    }

    // ------------------------------------------------------------------
    // THE TEMPLATE
    // ------------------------------------------------------------------
    private static void MakeSecret(Scene scene, Dictionary<string, Material> materials)
    {
        // no element even if the player owns some. The look of the ball is in ApplyObjects
        CC_ELEMENTO player = In<CC_ELEMENTO>(scene);
        if (player != null) { player.StartingPower = PowerUpType.Aether; Keep(player); }

        LevelLoadout loadout = In<LevelLoadout>(scene);
        if (loadout != null) { loadout.AllowedPowers = PowerMask.None; Keep(loadout); }
        else Debug.LogWarning("Secret template: no LevelLoadout, the powers are not taken away.");

        LevelManager level = In<LevelManager>(scene);
        if (level != null) { level.NextSceneName = "HUB"; level.LevelsInWorld = 3; Keep(level); }

        GameObject root = new GameObject("SecretView");
        SceneManager.MoveGameObjectToScene(root, scene);
        SecretView view = root.AddComponent<SecretView>();

        GameObject sky = GameObject.CreatePrimitive(PrimitiveType.Quad);
        sky.name = "Sky";
        Object.DestroyImmediate(sky.GetComponent<Collider>());
        sky.transform.SetParent(root.transform, false);
        sky.transform.localPosition = new Vector3(0f, 0f, 400f);      // behind everything
        sky.transform.localScale = new Vector3(4000f, 4000f, 1f);
        MeshRenderer quad = sky.GetComponent<MeshRenderer>();
        quad.sharedMaterial = materials["Sky"];
        quad.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        quad.receiveShadows = false;

        view.Sky = quad;
        view.PixelMaterial = materials["Pixel"];
        ApplyLook(scene, materials, 1);
        ApplyObjects(scene, materials);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    // The ball, the hazards and the special blocks. Only materials change, in this scene: no prefab, no size, no collider.
    // The diamonds and the cracks of a wall are not here: SecretView dresses them when the level starts.
    public static void ApplyObjects(Scene scene, Dictionary<string, Material> materials)
    {
        BallVisuals ball = In<BallVisuals>(scene);
        if (ball != null) { ball.AetherMaterial = materials["Ball"]; Keep(ball); }
        else Debug.LogWarning(scene.name + ": no ball found, its look was not changed.");

        SecretView view = In<SecretView>(scene);
        if (view != null)
        {
            view.DiamondMaterial = materials["Diamond"];
            view.DiamondGlowMaterial = materials["DiamondGlow"];
            view.CrackMaterial = materials["Crack"];
            Keep(view);
        }

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            // spikes: the shape that kills is a pyramid
            foreach (Hazard hazard in root.GetComponentsInChildren<Hazard>(true))
                if (hazard.TryGetComponent(out NeonShapeMesh spike) && spike.Shape == NeonShapeMesh.ShapeType.Pyramid) Paint(spike.transform, materials["Hazard"]);
            foreach (RotatingSaw saw in root.GetComponentsInChildren<RotatingSaw>(true)) Paint(saw.Visual, materials["Hazard"]);
            foreach (CrumblingBlock block in root.GetComponentsInChildren<CrumblingBlock>(true)) Paint(block.Visual, materials["Crumble"]);
            foreach (DestructibleObject wall in root.GetComponentsInChildren<DestructibleObject>(true))
                if (wall.TryGetComponent(out NeonBlock bricks)) Paint(bricks.Visual, materials["DashWall"]);
        }
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static void Paint(Transform visual, Material material)
    {
        if (visual == null || !visual.TryGetComponent(out MeshRenderer look)) return;
        look.sharedMaterial = material;
        Keep(look);
    }

    // The theme, and the black hole instead of the arch of the start. It changes nothing else, so it is safe on a level you have worked in.
    public static void ApplyLook(Scene scene, Dictionary<string, Material> materials, int variation)
    {
        SecretView view = In<SecretView>(scene);
        if (view == null) { Debug.LogWarning(scene.name + ": no SecretView, the look was not applied."); return; }

        view.Look = AssetDatabase.LoadAssetAtPath<SecretLook>(LookPath);
        view.Variation = variation;
        Keep(view);
        if (view.Sky != null) { view.Sky.sharedMaterial = materials["Heatsink"]; Keep(view.Sky); }

        LevelStart start = In<LevelStart>(scene);
        if (start == null) { Debug.LogWarning(scene.name + ": no StartPortal, the black hole was not placed."); return; }

        // the old look of the start is only hidden, in this scene: the prefab and the spawn point do not change
        foreach (Renderer old in start.GetComponentsInChildren<Renderer>(true))
        {
            if (old.name == HoleName) continue;
            if (old is ParticleSystemRenderer) { old.gameObject.SetActive(false); Keep(old.gameObject); }
            else { old.enabled = false; Keep(old); }
        }

        Transform hole = start.transform.Find(HoleName);
        if (hole == null)
        {
            GameObject made = GameObject.CreatePrimitive(PrimitiveType.Quad);
            made.name = HoleName;
            Object.DestroyImmediate(made.GetComponent<Collider>());
            hole = made.transform;
            hole.SetParent(start.transform, false);
            hole.localPosition = new Vector3(0f, 1.6f, 3f);      // behind the blocks
            hole.localScale = new Vector3(12f, 12f, 1f);
        }
        MeshRenderer look = hole.GetComponent<MeshRenderer>();
        look.sharedMaterial = materials["Hole"];
        look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        look.receiveShadows = false;
        EditorSceneManager.MarkSceneDirty(scene);
    }

    // ------------------------------------------------------------------
    // A TEST LEVEL
    // ------------------------------------------------------------------
    private static void MakeRoom(Scene scene, Room room, int number, Dictionary<string, Material> materials)
    {
        LevelManager level = In<LevelManager>(scene);
        if (level != null)
        {
            level.NextSceneName = room.Next;
            level.LevelNumberInWorld = number;
            level.EnableStars = false;   // a test level gives no chips
            Keep(level);
        }

        RespawnManager respawn = In<RespawnManager>(scene);
        if (respawn != null) { respawn.KillY = room.KillY; Keep(respawn); }

        LevelCameraBounds bounds = In<LevelCameraBounds>(scene);
        if (bounds != null)
        {
            bounds.gameObject.SetActive(true);
            bounds.transform.position = new Vector3(room.View.center.x, room.View.center.y, 0f);
            bounds.transform.localScale = new Vector3(room.View.width, room.View.height, 10f);
            Keep(bounds.gameObject);
            Keep(bounds.transform);
        }

        LevelGoal goal = In<LevelGoal>(scene);
        if (goal != null)
        {
            GameObject portal = PrefabUtility.GetOutermostPrefabInstanceRoot(goal.gameObject);
            Transform place = portal != null ? portal.transform : goal.transform;
            place.position = new Vector3(room.Portal.x, room.Portal.y, place.position.z);
            Keep(place);
        }
        else Debug.LogWarning(room.Name + ": no finish portal found, it was not moved.");

        SecretView view = In<SecretView>(scene);
        if (view != null) { view.Variation = number; Keep(view); }

        Transform blocks = Group(scene, "Foundation");
        Transform hazards = Group(scene, "Hazards");
        Transform flow = Group(scene, "Flow");

        foreach (Vector4 b in room.Blocks)
        {
            GameObject made = Place("Ground_20x1", blocks, new Vector2(b.x, b.y));
            NeonBlock block = made.GetComponent<NeonBlock>();
            block.Size = new Vector3Int((int)b.z, (int)b.w, 2);
            block.Apply();
            Renderer look = block.Visual.GetComponent<Renderer>();
            look.sharedMaterial = b.z <= 1f ? materials["Walls"] : materials["Level"];
            Keep(block);
            Keep(made.GetComponent<BoxCollider>());
            Keep(block.Visual);
            Keep(look);
        }

        foreach (Vector2 s in room.Spikes) Place("Spike", hazards, s);
        foreach (Vector2 s in room.Saws) Place("Saw", hazards, s);

        // only to see it: it cannot be taken, so nothing goes in the save
        GameObject diamond = Place("Diamond", flow, room.Diamond);
        diamond.name = "Diamond_LookOnly";
        foreach (Collider hit in diamond.GetComponentsInChildren<Collider>(true)) { hit.enabled = false; Keep(hit); }

        ApplyObjects(scene, materials);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static GameObject Place(string prefab, Transform parent, Vector2 at)
    {
        GameObject asset = Prefab(prefab);
        GameObject made = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        made.transform.position = new Vector3(at.x, at.y, asset.transform.position.z);
        Keep(made.transform);
        return made;
    }

    // ------------------------------------------------------------------
    // SMALL TOOLS
    // ------------------------------------------------------------------
    private static void Copy(string from, string to)
    {
        MakeFolder(Path.GetDirectoryName(to).Replace('\\', '/'));
        if (!File.Exists(to))
        {
            if (!AssetDatabase.CopyAsset(from, to)) throw new IOException("Could not copy " + from + " to " + to);
            return;
        }
        File.Copy(from, to, true);   // the same file again: its identity (.meta) stays
        AssetDatabase.ImportAsset(to, ImportAssetOptions.ForceUpdate);
    }

    private static void AddToBuildList()
    {
        List<EditorBuildSettingsScene> list = EditorBuildSettings.scenes.ToList();
        foreach (Room room in Rooms)
        {
            string path = PathOf(room);
            if (!list.Any(s => s.path == path)) list.Add(new EditorBuildSettingsScene(path, true));
        }
        EditorBuildSettings.scenes = list.ToArray();
    }

    private static void MakeFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        MakeFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private static Transform Group(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root.transform;

        GameObject made = new GameObject(name);
        SceneManager.MoveGameObjectToScene(made, scene);
        return made.transform;
    }

    private static T In<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T found = root.GetComponentInChildren<T>(true);
            if (found != null) return found;
        }
        return null;
    }

    // a value changed by a script inside a prefab is only saved in the scene when Unity is told
    private static void Keep(Object changed)
    {
        EditorUtility.SetDirty(changed);
        PrefabUtility.RecordPrefabInstancePropertyModifications(changed);
    }

    private static GameObject Prefab(string name) => Find<GameObject>(name, "t:Prefab");

    private static T Find<T>(string name, string type) where T : Object
    {
        foreach (string guid in AssetDatabase.FindAssets(name + " " + type))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(path) == name) return AssetDatabase.LoadAssetAtPath<T>(path);
        }
        return null;
    }
}
