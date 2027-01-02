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
// A material that already exists is never touched: what you changed in it stays.
public static class SecretTemplateBuilder
{
    private const string Menu = "Elemento/Secret/Build Secret Template";
    private const string Normal = "Assets/Scenes/Templates/LEVEL_TEMPLATE.unity";
    private const string Template = "Assets/Scenes/Templates/LEVEL_TEMPLATE_SECRET.unity";
    private const string Folder = "Assets/Scenes/Levels/Secret";
    private const string MaterialFolder = "Assets/ART/Materials/Secret";
    private const string WorldPath = "Assets/Data/Worlds/World_SecretA.asset";
    private const string BallPath = "Assets/ART/Materials/Tutorial/M_Ball_BrokenAether.mat";
    private const string PixelShader = "Hidden/Elemento/Secret Pixel";
    private const string SkyShader = "Elemento/SecretSky";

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
            "- 6 materials in " + MaterialFolder + "\n\n" +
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
        if (AssetDatabase.LoadAssetAtPath<WorldData>(WorldPath) == null) list += "- " + WorldPath + "\n";
        foreach (string prefab in new[] { "Ground_20x1", "Spike", "Saw", "Diamond" })
            if (Prefab(prefab) == null) list += "- the prefab " + prefab + "\n";
        foreach (string material in new[] { "M_Level_Aether", "M_Level_Aether_Walls", "M_Ledge_Aether", "M_OneWay_Aether" })
            if (Find<Material>(material, "t:Material") == null) list += "- the material " + material + "\n";
        return list;
    }

    // ------------------------------------------------------------------
    // MATERIALS
    // ------------------------------------------------------------------
    private static Dictionary<string, Material> MakeMaterials()
    {
        MakeFolder(MaterialFolder);
        Dictionary<string, Material> made = new Dictionary<string, Material>();

        // one line = about one big pixel, black inside, dim violet: the ball lights the edges near it
        made["Level"] = Block("M_Level_Secret", "M_Level_Aether", 0.045f);
        made["Walls"] = Block("M_Level_Secret_Walls", "M_Level_Aether_Walls", 0.045f);
        made["Ledge"] = Block("M_Ledge_Secret", "M_Ledge_Aether", 0.05f);
        made["OneWay"] = Block("M_OneWay_Secret", "M_OneWay_Aether", 0.045f);
        made["Sky"] = FromShader("M_SecretSky", SkyShader);
        made["Pixel"] = FromShader("M_SecretPixel", PixelShader);
        AssetDatabase.SaveAssets();
        return made;
    }

    private static Material Block(string name, string like, float line)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Material there = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (there != null) return there;

        Material source = Find<Material>(like, "t:Material");
        Material made = new Material(source.shader);
        made.CopyPropertiesFromMaterial(source);
        made.renderQueue = source.renderQueue;
        made.SetColor("_EdgeColor", new Color(0.5f, 0.2f, 1.05f, 1f));
        made.SetColor("_GridColor", new Color(0.1f, 0.04f, 0.22f, 1f));
        made.SetColor("_FillColor", new Color(0.0025f, 0.0015f, 0.005f, 1f));
        made.SetFloat("_GridAmount", 0f);
        made.SetFloat("_EdgeWidth", line);
        made.SetFloat("_CoreWhite", 0.15f);
        made.SetFloat("_MusicReact", 0f);
        made.SetFloat("_BallGlow", 1.5f);
        AssetDatabase.CreateAsset(made, path);
        return made;
    }

    private static Material FromShader(string name, string shader)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Material there = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (there != null) return there;

        Material made = new Material(Shader.Find(shader));
        AssetDatabase.CreateAsset(made, path);
        return made;
    }

    // ------------------------------------------------------------------
    // THE TEMPLATE
    // ------------------------------------------------------------------
    private static void MakeSecret(Scene scene, Dictionary<string, Material> materials)
    {
        // the dark ball of the tutorial, and no element even if the player owns some
        CC_ELEMENTO player = In<CC_ELEMENTO>(scene);
        if (player != null) { player.StartingPower = PowerUpType.Aether; Keep(player); }

        BallVisuals ball = In<BallVisuals>(scene);
        Material dark = AssetDatabase.LoadAssetAtPath<Material>(BallPath);
        if (ball != null && dark != null) { ball.AetherMaterial = dark; Keep(ball); }
        else Debug.LogWarning("Secret template: the ball of the tutorial was not found, the ball keeps its Aether skin.");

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

        Transform blocks = Group(scene, "Foundation");
        Transform hazards = Group(scene, "Hazards");
        Transform flow = Group(scene, "Flow");
        Material red = Find<Material>("M_Shape_Hazard_Red", "t:Material");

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

        foreach (Vector2 s in room.Spikes) Paint(Place("Spike", hazards, s), red);
        foreach (Vector2 s in room.Saws) Paint(Place("Saw", hazards, s), red);

        // only to see it: it cannot be taken, so nothing goes in the save
        GameObject diamond = Place("Diamond", flow, room.Diamond);
        diamond.name = "Diamond_LookOnly";
        foreach (Collider hit in diamond.GetComponentsInChildren<Collider>(true)) { hit.enabled = false; Keep(hit); }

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

    // same red as the other red hazards
    private static void Paint(GameObject made, Material material)
    {
        if (material == null) return;
        foreach (NeonShapeMesh shape in made.GetComponentsInChildren<NeonShapeMesh>(true))
        {
            if (!shape.TryGetComponent(out Renderer look)) continue;
            look.sharedMaterial = material;
            Keep(look);
        }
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
