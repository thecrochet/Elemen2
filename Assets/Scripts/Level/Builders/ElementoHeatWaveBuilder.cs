#if UNITY_EDITOR
using Elemento.Cinematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// EDITOR ONLY. Builds the LOOK of OVERHEAT.SYS in the scene. Every menu says what it will create and ASKS FIRST.
//
//   GameObject > Elemento > Hazards > Heat Wave (OVERHEAT)               root + wall + embers (first time only)
//   GameObject > Elemento > Hazards > Heat Wave: Build Look A             mouth with triangle teeth
//   GameObject > Elemento > Hazards > Heat Wave: Build Look B             slab wall with a jagged edge and flying cubes
//   GameObject > Elemento > Hazards > Heat Wave: Build Look C             wall of blocks with an eye that opens into a mouth
//
// The Look menus use the selected HeatWave, or the one in the scene. Nothing you made is deleted:
// an older "Mouth" is renamed "Mouth_OLD" and hidden, and materials are only created if they are missing.
// All of it is plain scene objects: tune it by hand afterwards.
public static class ElementoHeatWaveBuilder
{
    private const string MaterialFolder = "Assets/ART/Materials/Level";
    private const string EmberMaterialPath = "Assets/ART/Materials/Particles/P_Square.mat";

    // sizes in world units (the front edge of the wave is at local X = 0, the wall extends to the left)
    private const float BodyWidth = 10f;
    private const float BodyHeight = 70f;
    private const float BodyCenterY = 20f;
    private const float BodyDepth = 3f;
    private const float MouthY = 3.5f;

    // Look A
    private const float MouthWidth = 9f;
    private const int TeethCount = 9;
    private const float ToothHeight = 1.8f;

    // Look B
    private const int RowCount = 40;
    private const float RowBottomY = -12f;
    private const float RowWallWidth = 10f;
    private const int ShardCount = 24;

    // ------------------------------------------------------------------
    // MENU 1: root + wall + embers
    // ------------------------------------------------------------------
    [MenuItem("GameObject/Elemento/Hazards/Heat Wave (OVERHEAT)", false, 30)]
    private static void BuildRoot()
    {
        HeatWave existing = FindWave();

        if (existing != null)
        {
            EditorUtility.DisplayDialog("Heat Wave (OVERHEAT)",
                "A HeatWave already exists in this scene (" + existing.name + "), so nothing was built.\n\n" +
                "Use the menus 'Heat Wave: Build Look A' and 'Heat Wave: Build Look B' to add the looks to it.", "OK");
            return;
        }

        bool ok = EditorUtility.DisplayDialog("Heat Wave (OVERHEAT)",
            "This will create, in the scene:\n\n" +
            "- a new object HeatWave at (-16, 0, 0) with the HeatWave script\n" +
            "- Body: a wall of glass squares, 10 wide and 70 tall, with NO collider\n" +
            "- FX_HeatFront: ONE ember particle system (max 300 particles)\n\n" +
            "It may also create the material M_HeatWave_Wall if it does not exist yet.\n\n" +
            "After that, run 'Heat Wave: Build Look A' (and B if you want it).\n\nContinue?",
            "Build it", "Cancel");

        if (!ok) return;

        GameObject root = new GameObject("HeatWave");
        Undo.RegisterCreatedObjectUndo(root, "Create HeatWave");
        root.transform.position = new Vector3(-16f, 0f, 0f);
        Undo.AddComponent<HeatWave>(root);

        EnsureBody(root.transform);
        BuildEmbers(root.transform);

        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
    }

    // ------------------------------------------------------------------
    // MENU 2: LOOK A
    // ------------------------------------------------------------------
    [MenuItem("GameObject/Elemento/Hazards/Heat Wave: Build Look A (mouth with teeth)", false, 31)]
    private static void BuildLookA()
    {
        HeatWave wave = FindWave();

        if (wave == null)
        {
            EditorUtility.DisplayDialog("Heat Wave: Look A", "No HeatWave found in this scene. Run 'Heat Wave (OVERHEAT)' first.", "OK");
            return;
        }

        Transform oldMouth = wave.transform.Find("Mouth");

        if (oldMouth != null && oldMouth.Find("Core") != null && oldMouth.Find("Maw") == null)
        {
            HeatWaveMouth existingMouth = oldMouth.GetComponent<HeatWaveMouth>();

            if (existingMouth != null && existingMouth.UpperJaw != null && existingMouth.Core != null)
            {
                EditorUtility.DisplayDialog("Heat Wave: Look A", "'" + wave.name + "' already has this Mouth, so nothing was built.", "OK");
                return;
            }
        }

        bool ok = EditorUtility.DisplayDialog("Heat Wave: Look A",
            "This will create, under '" + wave.name + "':\n\n" +
            "- Mouth (HeatWaveMouth script) with a glowing Core and two rows of " + TeethCount + " triangle teeth (UpperJaw, LowerJaw)\n" +
            "- HeatWaveLook (a switch between look A and look B), if it is not there yet\n" +
            "- Body (the wall) only if it is missing\n\n" +
            (oldMouth != null ? "The Mouth that is there now is renamed 'Mouth_OLD' and hidden, not deleted.\n\n" : "") +
            "Materials created if missing: M_HeatWave_Core, M_HeatWave_Tooth.\n\nContinue?",
            "Build it", "Cancel");

        if (!ok) return;

        if (oldMouth != null)
        {
            Undo.RecordObject(oldMouth.gameObject, "Hide old Mouth");
            oldMouth.name = "Mouth_OLD";
            oldMouth.gameObject.SetActive(false);
        }

        Material coreMat = GetOrCreateMaterial("M_HeatWave_Core", "Elemento/NeonParticle", SetupCore);
        Material tooth = GetOrCreateMaterial("M_HeatWave_Tooth", "Elemento/NeonParticle", SetupTooth);

        Transform body = EnsureBody(wave.transform);

        // the camera looks along +Z, so the camera side of the wall is -Z
        GameObject mouthObject = new GameObject("Mouth");
        Undo.RegisterCreatedObjectUndo(mouthObject, "Create Mouth");
        mouthObject.transform.SetParent(wave.transform, false);
        mouthObject.transform.localPosition = new Vector3(-MouthWidth * 0.5f - 0.5f, MouthY, -BodyDepth * 0.5f - 0.05f);

        GameObject core = CreatePrimitive(PrimitiveType.Quad, "Core", mouthObject.transform, coreMat);
        core.transform.localPosition = Vector3.zero;
        core.transform.localScale = new Vector3(MouthWidth, 1.2f, 1f);

        GameObject upper = new GameObject("UpperJaw");
        GameObject lower = new GameObject("LowerJaw");
        Undo.RegisterCreatedObjectUndo(upper, "Create UpperJaw");
        Undo.RegisterCreatedObjectUndo(lower, "Create LowerJaw");
        upper.transform.SetParent(mouthObject.transform, false);
        lower.transform.SetParent(mouthObject.transform, false);
        upper.transform.localPosition = new Vector3(0f, 0.6f, -0.02f);
        lower.transform.localPosition = new Vector3(0f, -0.6f, -0.02f);

        float toothWidth = MouthWidth / TeethCount;

        for (int i = 0; i < TeethCount; i++)
        {
            float x = (i + 0.5f) * toothWidth - MouthWidth * 0.5f;

            // upper teeth hang down (the quad is turned 180 degrees), lower teeth point up
            GameObject up = CreatePrimitive(PrimitiveType.Quad, "Tooth_Up_" + i, upper.transform, tooth);
            up.transform.localPosition = new Vector3(x, ToothHeight * 0.5f, 0f);
            up.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
            up.transform.localScale = new Vector3(toothWidth, ToothHeight, 1f);

            GameObject down = CreatePrimitive(PrimitiveType.Quad, "Tooth_Down_" + i, lower.transform, tooth);
            down.transform.localPosition = new Vector3(x, -ToothHeight * 0.5f, 0f);
            down.transform.localScale = new Vector3(toothWidth, ToothHeight, 1f);
        }

        HeatWaveMouth mouth = Undo.AddComponent<HeatWaveMouth>(mouthObject);
        mouth.UpperJaw = upper.transform;
        mouth.LowerJaw = lower.transform;
        mouth.Core = core.transform;

        HeatWaveLook look = EnsureLook(wave);
        look.LookA = new[] { body.gameObject, mouthObject };
        look.Apply();
        EditorUtility.SetDirty(look);

        Selection.activeGameObject = mouthObject;
        EditorSceneManager.MarkSceneDirty(wave.gameObject.scene);
    }

    // ------------------------------------------------------------------
    // MENU 3: LOOK B
    // ------------------------------------------------------------------
    [MenuItem("GameObject/Elemento/Hazards/Heat Wave: Build Look B (slab wall + cubes)", false, 32)]
    private static void BuildLookB()
    {
        HeatWave wave = FindWave();

        if (wave == null)
        {
            EditorUtility.DisplayDialog("Heat Wave: Look B", "No HeatWave found in this scene. Run 'Heat Wave (OVERHEAT)' first.", "OK");
            return;
        }

        Transform existing = wave.transform.Find("ShardWall");

        if (existing != null)
        {
            HeatWaveShardWall old = existing.GetComponent<HeatWaveShardWall>();

            if (old != null && old.Rows != null && old.Rows.Length > 0 && old.Shards != null && old.Shards.Length > 0
                && existing.Find("Row_0") != null && existing.Find("Spike_0") == null)
            {
                EditorUtility.DisplayDialog("Heat Wave: Look B", "'" + wave.name + "' already has this ShardWall, so nothing was built.", "OK");
                return;
            }
        }

        bool ok = EditorUtility.DisplayDialog("Heat Wave: Look B",
            "This will create, under '" + wave.name + "':\n\n" +
            "- ShardWall (HeatWaveShardWall script): " + RowCount + " row slabs with a jagged stepping front edge, and " + ShardCount + " small flying cubes\n" +
            "- HeatWaveLook (a switch between look A and look B), if it is not there yet\n\n" +
            "It also sets the 'Profile' slot of the HeatWave, so the kill follows the jagged edge while look B is shown.\n" +
            "The ShardWall starts HIDDEN if look A is the active one: change 'Active' on HeatWaveLook to see it.\n\n" +
            (existing != null ? "The ShardWall that is there now is renamed 'ShardWall_OLD' and hidden, not deleted.\n\n" : "") +
            "Material created if missing: M_HeatWave_Shard.\n\nContinue?",
            "Build it", "Cancel");

        if (!ok) return;

        if (existing != null)
        {
            Undo.RecordObject(existing.gameObject, "Hide old ShardWall");
            existing.name = "ShardWall_OLD";
            existing.gameObject.SetActive(false);
        }

        Material shard = GetOrCreateMaterial("M_HeatWave_Shard", "Elemento/NeonGrid", SetupShard);

        GameObject wall = new GameObject("ShardWall");
        Undo.RegisterCreatedObjectUndo(wall, "Create ShardWall");
        wall.transform.SetParent(wave.transform, false);
        wall.transform.localPosition = Vector3.zero;

        Transform[] rows = new Transform[RowCount];

        for (int i = 0; i < RowCount; i++)
        {
            GameObject row = CreatePrimitive(PrimitiveType.Cube, "Row_" + i, wall.transform, shard);
            row.transform.localPosition = new Vector3(-RowWallWidth * 0.5f, RowBottomY + i + 0.5f, 0f);
            row.transform.localScale = new Vector3(RowWallWidth, 1f, 2.4f);
            rows[i] = row.transform;
        }

        Transform[] shards = new Transform[ShardCount];

        for (int i = 0; i < ShardCount; i++)
        {
            GameObject s = CreatePrimitive(PrimitiveType.Cube, "Shard_" + i, wall.transform, shard);
            s.transform.localPosition = new Vector3(1f, 4f, 0f);
            s.transform.localScale = Vector3.one * 0.4f;
            shards[i] = s.transform;
        }

        HeatWaveShardWall sw = Undo.AddComponent<HeatWaveShardWall>(wall);
        sw.Rows = rows;
        sw.Shards = shards;

        Undo.RecordObject(wave, "Set Heat Wave profile");
        wave.Profile = sw;
        EditorUtility.SetDirty(wave);

        HeatWaveLook look = EnsureLook(wave);
        look.LookB = new[] { wall };
        look.EdgeB = sw;
        look.Apply();
        EditorUtility.SetDirty(look);

        Selection.activeGameObject = look.gameObject;
        EditorSceneManager.MarkSceneDirty(wave.gameObject.scene);
    }

    // ------------------------------------------------------------------
    // MENU 4: LOOK C
    // ------------------------------------------------------------------
    [MenuItem("GameObject/Elemento/Hazards/Heat Wave: Build Look C (eye wall)", false, 33)]
    private static void BuildLookC()
    {
        HeatWave wave = FindWave();

        if (wave == null)
        {
            EditorUtility.DisplayDialog("Heat Wave: Look C", "No HeatWave found. Select the HeatWave object first.", "OK");
            return;
        }

        if (wave.transform.Find("EyeWall") != null)
        {
            EditorUtility.DisplayDialog("Heat Wave: Look C",
                "'" + wave.name + "' already has an EyeWall, so nothing was built.\n\nTo build it again, delete the EyeWall object first.", "OK");
            return;
        }

        if (Shader.Find("Elemento/Boss/HeatBossWall") == null || Shader.Find("Elemento/Boss/HeatBossEye") == null)
        {
            EditorUtility.DisplayDialog("Heat Wave: Look C",
                "The two shaders are missing or have an error (HeatBossWall, HeatBossEye). They go in Assets/ART/Shaders/Boss, with their two .hlsl files.\n\nNothing was built.", "OK");
            return;
        }

        bool ok = EditorUtility.DisplayDialog("Heat Wave: Look C",
            "This will create, under '" + wave.name + "':\n\n" +
            "- EyeWall (HeatEyeWall script)\n" +
            "- Blocks: the wall, the frame, the teeth and the cubes in ONE mesh, no collider\n" +
            "- Eye: the plate behind the hole\n" +
            "- Film_Calm and Film_Frenzy: two film players, empty for now\n\n" +
            "Materials created if missing: M_HeatBoss_Blocks, M_HeatBoss_Eye.\n\n" +
            "It also sets HeatWaveLook > Active to C. Looks A and B are hidden, not deleted.\n" +
            "The kill follows the edge you see: the rows of blocks and the eye. They move like the ShardWall of look B (its Jag values are copied).\n\nContinue?",
            "Build it", "Cancel");

        if (!ok) return;

        Material blocksMat = GetOrCreateMaterial("M_HeatBoss_Blocks", "Elemento/Boss/HeatBossWall", KeepShaderValues);
        Material eyeMat = GetOrCreateMaterial("M_HeatBoss_Eye", "Elemento/Boss/HeatBossEye", KeepShaderValues);

        // hidden while it is being wired
        GameObject root = new GameObject("EyeWall");
        root.SetActive(false);
        Undo.RegisterCreatedObjectUndo(root, "Create EyeWall");
        root.transform.SetParent(wave.transform, false);

        GameObject blocks = new GameObject("Blocks", typeof(MeshFilter), typeof(MeshRenderer));
        blocks.transform.SetParent(root.transform, false);
        MeshRenderer blocksRenderer = blocks.GetComponent<MeshRenderer>();
        blocksRenderer.sharedMaterial = blocksMat;
        blocksRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        blocksRenderer.receiveShadows = false;

        GameObject eye = CreatePrimitive(PrimitiveType.Quad, "Eye", root.transform, eyeMat);

        HeatEyeWall wall = root.AddComponent<HeatEyeWall>();
        wall.Wave = wave;
        wall.Player = wave.Player;
        wall.Blocks = blocksRenderer;
        wall.Eye = eye.GetComponent<MeshRenderer>();
        wall.CalmPlayer = CreateFilmPlayer("Film_Calm", root.transform);
        wall.FrenzyPlayer = CreateFilmPlayer("Film_Frenzy", root.transform);

        // the same movement as look B, so the difficulty does not change
        HeatWaveShardWall shardWall = wave.GetComponentInChildren<HeatWaveShardWall>(true);
        if (shardWall != null)
        {
            wall.JagDepth = shardWall.JagDepth;
            wall.Step = shardWall.Step;
            wall.JagSpeed = shardWall.JagSpeed;
            wall.JagScale = shardWall.JagScale;
            wall.FrenzyJagDepthBonus = shardWall.FrenzyJagDepthBonus;
            wall.FrenzyJagSpeedBonus = shardWall.FrenzyJagSpeedBonus;
        }

        HeatWaveLook look = EnsureLook(wave);
        Undo.RecordObject(look, "Show Look C");
        Undo.RecordObject(wave, "Show Look C");
        look.LookC = new[] { root };
        look.EdgeB = shardWall;
        look.EdgeC = wall;
        look.Active = HeatWaveLook.Look.C_EyeWall;
        look.Apply();
        EditorUtility.SetDirty(look);
        EditorUtility.SetDirty(wave);

        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(wave.gameObject.scene);
    }

    private static CodeVisualPlayer CreateFilmPlayer(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        CodeVisualPlayer player = go.AddComponent<CodeVisualPlayer>();
        player.PlayOnStart = false;   // the HeatEyeWall starts it
        player.LoopForever = true;
        player.SoundVolume = 0f;
        player.PictureSize = new Vector2Int(960, 540);   // it is small on the screen: a bigger picture would shimmer
        return player;
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------
    private static HeatWave FindWave()
    {
        HeatWave wave = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<HeatWave>() : null;

        if (wave == null)
            wave = Object.FindFirstObjectByType<HeatWave>();

        return wave;
    }

    private static HeatWaveLook EnsureLook(HeatWave wave)
    {
        HeatWaveLook look = wave.GetComponent<HeatWaveLook>();

        if (look == null)
            look = Undo.AddComponent<HeatWaveLook>(wave.gameObject);

        look.Wave = wave;

        // the ember system follows calm / frenzy: connect it if it is not connected yet
        if (wave.Embers == null)
        {
            Transform fx = wave.transform.Find("FX_HeatFront");

            if (fx != null)
            {
                Undo.RecordObject(wave, "Set Heat Wave embers");
                wave.Embers = fx.GetComponent<ParticleSystem>();
                EditorUtility.SetDirty(wave);
            }
        }

        return look;
    }

    private static Transform EnsureBody(Transform root)
    {
        Transform body = root.Find("Body");
        if (body != null) return body;

        Material wall = GetOrCreateMaterial("M_HeatWave_Wall", "Elemento/NeonGrid", SetupWall);

        GameObject go = CreatePrimitive(PrimitiveType.Cube, "Body", root, wall);
        go.transform.localPosition = new Vector3(-BodyWidth * 0.5f, BodyCenterY, 0f);
        go.transform.localScale = new Vector3(BodyWidth, BodyHeight, BodyDepth);
        return go.transform;
    }

    private static GameObject CreatePrimitive(PrimitiveType type, string name, Transform parent, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        go.transform.SetParent(parent, false);

        // the wave kills with the script, never with a collider
        Collider collider = go.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);

        MeshRenderer meshRenderer = go.GetComponent<MeshRenderer>();
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        if (material != null) meshRenderer.sharedMaterial = material;

        return go;
    }

    // ONE particle system for the whole wave: square embers from the front
    private static void BuildEmbers(Transform root)
    {
        GameObject fx = new GameObject("FX_HeatFront", typeof(ParticleSystem));
        Undo.RegisterCreatedObjectUndo(fx, "Create FX_HeatFront");
        fx.transform.SetParent(root, false);
        fx.transform.localPosition = new Vector3(0f, MouthY, -BodyDepth * 0.5f);

        ParticleSystem ps = fx.GetComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 12f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);
        main.gravityModifier = -0.1f;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.4f, 0.08f, 1f), new Color(1f, 0.85f, 0.5f, 1f));

        var emission = ps.emission;
        emission.rateOverTime = 110f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.rotation = new Vector3(0f, 90f, 0f);
        shape.scale = new Vector3(BodyDepth, 28f, 0.6f);

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.35f, 0.05f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(fade);

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

        ParticleSystemRenderer psr = fx.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        psr.receiveShadows = false;

        Material ember = AssetDatabase.LoadAssetAtPath<Material>(EmberMaterialPath);
        if (ember != null)
            psr.sharedMaterial = ember;
        else
            Debug.LogWarning("Heat Wave builder: " + EmberMaterialPath + " was not found, assign the particle material (P_Square) by hand on FX_HeatFront.");
    }

    // ------------------------------------------------------------------
    // MATERIALS (created only if missing, never replaced)
    // ------------------------------------------------------------------
    private static Material GetOrCreateMaterial(string name, string shaderName, System.Action<Material> setup)
    {
        string path = MaterialFolder + "/" + name + ".mat";

        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogWarning("Heat Wave builder: the shader " + shaderName + " was not found, " + name + " was not created.");
            return null;
        }

        Material material = new Material(shader);
        setup(material);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // the wall: a red-orange glass grid
    private static void SetupWall(Material m)
    {
        m.SetColor("_EdgeColor", new Color(3f, 0.45f, 0.06f, 1f));
        m.SetColor("_FillColor", new Color(0.18f, 0.015f, 0f, 1f));
        m.SetColor("_GridColor", new Color(1.8f, 0.3f, 0.04f, 1f));
        m.SetFloat("_GridSize", 0.5f);
        m.SetFloat("_GridAmount", 0.7f);
        m.SetFloat("_GlowStrength", 1f);
        m.SetFloat("_EdgeWidth", 0.05f);
        m.SetFloat("_CoreWhite", 0.6f);
        m.SetFloat("_BackDim", 0.6f);
        m.SetFloat("_SrcBlend", 1f);
        m.SetFloat("_DstBlend", 1f);
        m.SetFloat("_Cull", 0f);
    }

    // the hot light between the teeth (a filled square, stretched)
    private static void SetupCore(Material m)
    {
        m.SetFloat("_Shape", 1f);
        m.SetColor("_Tint", new Color(5f, 1.6f, 0.35f, 1f));
        m.SetFloat("_ShapeSize", 1f);
        m.SetFloat("_Hollow", 0f);
        m.SetFloat("_Glow", 0.3f);
        m.SetFloat("_GlowStrength", 0.8f);
    }

    // a bright triangle
    private static void SetupTooth(Material m)
    {
        m.SetFloat("_Shape", 2f);
        m.SetColor("_Tint", new Color(4f, 1.2f, 0.2f, 1f));
        m.SetFloat("_ShapeSize", 0.9f);
        m.SetFloat("_Hollow", 0f);
        m.SetFloat("_Glow", 0.25f);
        m.SetFloat("_GlowStrength", 0.6f);
    }

    // look C: the right values are already in the shaders
    private static void KeepShaderValues(Material m) { }

    // look B slabs and cubes: darker and redder, a bigger grid, so they read as heavy voxels
    private static void SetupShard(Material m)
    {
        m.SetColor("_EdgeColor", new Color(3.5f, 0.25f, 0.03f, 1f));
        m.SetColor("_FillColor", new Color(0.12f, 0.005f, 0f, 1f));
        m.SetColor("_GridColor", new Color(1.4f, 0.15f, 0.02f, 1f));
        m.SetFloat("_GridSize", 1f);
        m.SetFloat("_GridAmount", 0.4f);
        m.SetFloat("_GlowStrength", 1.2f);
        m.SetFloat("_EdgeWidth", 0.06f);
        m.SetFloat("_CoreWhite", 0.4f);
        m.SetFloat("_BackDim", 0.5f);
        m.SetFloat("_SrcBlend", 1f);
        m.SetFloat("_DstBlend", 1f);
        m.SetFloat("_Cull", 0f);
    }
}
#endif