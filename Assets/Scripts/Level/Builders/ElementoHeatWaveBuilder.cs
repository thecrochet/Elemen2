#if UNITY_EDITOR
using Elemento.Cinematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// EDITOR ONLY. Builds OVERHEAT.SYS in the scene. Every menu says what it will create and ASKS FIRST.
//
//   GameObject > Elemento > Hazards > Heat Wave (OVERHEAT)               root + embers (first time only)
//   GameObject > Elemento > Hazards > Heat Wave: Build Shard Wall        the sliding slabs, the kill edge and the flying cubes
//   GameObject > Elemento > Hazards > Heat Wave: Add Watchers            the eyes in the slabs and the bright kill line
//
// The menus use the selected HeatWave, or the one in the scene. Nothing you made is deleted,
// and materials are only created if they are missing. All of it is plain scene objects: tune it by hand afterwards.
public static class ElementoHeatWaveBuilder
{
    private const string MaterialFolder = "Assets/ART/Materials/Level";
    private const string EmberMaterialPath = "Assets/ART/Materials/Particles/P_Square.mat";

    // sizes in world units (the front edge of the wave is at local X = 0, the wall extends to the left)
    private const float BodyDepth = 3f;
    private const float MouthY = 3.5f;

    // Look B
    private const int RowCount = 40;
    private const float RowBottomY = -12f;
    private const float RowWallWidth = 10f;
    private const int ShardCount = 24;
    private const float MeltStart = 12f;   // the blocks start to melt this far in front of the wave

    // ------------------------------------------------------------------
    // MENU 1: root + embers
    // ------------------------------------------------------------------
    [MenuItem("GameObject/Elemento/Hazards/Heat Wave (OVERHEAT)", false, 30)]
    private static void BuildRoot()
    {
        HeatWave existing = FindWave();

        if (existing != null)
        {
            EditorUtility.DisplayDialog("Heat Wave (OVERHEAT)",
                "A HeatWave already exists in this scene (" + existing.name + "), so nothing was built.\n\n" +
                "Use 'Heat Wave: Build Shard Wall', then 'Heat Wave: Add Watchers'.", "OK");
            return;
        }

        bool ok = EditorUtility.DisplayDialog("Heat Wave (OVERHEAT)",
            "This will create, in the scene:\n\n" +
            "- a new object HeatWave at (-16, 0, 0) with the HeatWave script\n" +
            "- FX_HeatFront: ONE ember particle system (max 300 particles)\n\n" +
            "After that, run 'Heat Wave: Build Shard Wall', then 'Heat Wave: Add Watchers'.\n\nContinue?",
            "Build it", "Cancel");

        if (!ok) return;

        GameObject root = new GameObject("HeatWave");
        Undo.RegisterCreatedObjectUndo(root, "Create HeatWave");
        root.transform.position = new Vector3(-16f, 0f, 0f);
        Undo.AddComponent<HeatWave>(root);

        BuildEmbers(root.transform);

        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
    }

    // ------------------------------------------------------------------
    // MENU 2: SHARD WALL
    // ------------------------------------------------------------------
    [MenuItem("GameObject/Elemento/Hazards/Heat Wave: Build Shard Wall", false, 32)]
    private static void BuildShardWall()
    {
        HeatWave wave = FindWave();

        if (wave == null)
        {
            EditorUtility.DisplayDialog("Heat Wave: Shard Wall", "No HeatWave found in this scene. Run 'Heat Wave (OVERHEAT)' first.", "OK");
            return;
        }

        Transform existing = wave.transform.Find("ShardWall");

        if (existing != null)
        {
            HeatWaveShardWall old = existing.GetComponent<HeatWaveShardWall>();

            if (old != null && old.Rows != null && old.Rows.Length > 0 && old.Shards != null && old.Shards.Length > 0
                && existing.Find("Row_0") != null && existing.Find("Spike_0") == null)
            {
                EditorUtility.DisplayDialog("Heat Wave: Shard Wall", "'" + wave.name + "' already has this ShardWall, so nothing was built.", "OK");
                return;
            }
        }

        bool ok = EditorUtility.DisplayDialog("Heat Wave: Shard Wall",
            "This will create, under '" + wave.name + "':\n\n" +
            "- ShardWall (HeatWaveShardWall script): " + RowCount + " row slabs with a jagged stepping front edge, and " + ShardCount + " small flying cubes\n" +
            "It also sets the 'Profile' slot of the HeatWave, so the kill follows the jagged edge.\n\n" +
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
        wave.MeltFrontOffset = MeltStart;

        // the embers follow calm / frenzy: connect them if they are not connected yet
        if (wave.Embers == null)
        {
            Transform fx = wave.transform.Find("FX_HeatFront");
            if (fx != null) wave.Embers = fx.GetComponent<ParticleSystem>();
        }

        EditorUtility.SetDirty(wave);

        Selection.activeGameObject = wall;
        EditorSceneManager.MarkSceneDirty(wave.gameObject.scene);
    }

    // ------------------------------------------------------------------
    // MENU 3: WATCHERS
    // ------------------------------------------------------------------
    [MenuItem("GameObject/Elemento/Hazards/Heat Wave: Add Watchers (eyes)", false, 33)]
    private static void AddWatchers()
    {
        HeatWave wave = FindWave();
        HeatWaveShardWall wall = wave != null ? wave.GetComponentInChildren<HeatWaveShardWall>(true) : null;

        if (wall == null)
        {
            EditorUtility.DisplayDialog("Heat Wave: Watchers", "No HeatWave with a ShardWall was found. Select the HeatWave object, or run 'Heat Wave: Build Shard Wall' first.", "OK");
            return;
        }

        if (wall.transform.Find("Watchers") != null)
        {
            EditorUtility.DisplayDialog("Heat Wave: Watchers", "'" + wave.name + "' already has Watchers, so nothing was built.\n\nTo build them again, delete the Watchers object first.", "OK");
            return;
        }

        if (Shader.Find("Elemento/Boss/HeatBossRow") == null || Shader.Find("Elemento/Boss/HeatBossWatchers") == null)
        {
            EditorUtility.DisplayDialog("Heat Wave: Watchers", "The shaders HeatBossRow and HeatBossWatchers are missing. They go in Assets/ART/Shaders/Boss.\n\nNothing was built.", "OK");
            return;
        }

        bool ok = EditorUtility.DisplayDialog("Heat Wave: Watchers",
            "This will create, under '" + wave.name + " / " + wall.name + "':\n\n" +
            "- Watchers (HeatWaveWatchers script)\n" +
            "- Eyes: all the eyes and the bright kill line, in ONE mesh, no collider\n" +
            "- Film_Calm and Film_Frenzy: two film players, empty for now\n\n" +
            "It also gives a new material to the " + wall.Rows.Length + " rows and the " + wall.Shards.Length + " cubes: darker blocks with a bright front.\n" +
            "Materials created if missing: M_HeatBoss_Row, M_HeatBoss_Cube, M_HeatBoss_Watchers. The old M_HeatWave_Shard is kept.\n\n" +
            "The size, the movement and the kill of the wall do not change.\n\nContinue?",
            "Build it", "Cancel");

        if (!ok) return;

        Material rowMat = GetOrCreateMaterial("M_HeatBoss_Row", "Elemento/Boss/HeatBossRow", KeepShaderValues);
        Material cubeMat = GetOrCreateMaterial("M_HeatBoss_Cube", "Elemento/Boss/HeatBossRow", SetupCube);
        Material eyesMat = GetOrCreateMaterial("M_HeatBoss_Watchers", "Elemento/Boss/HeatBossWatchers", KeepShaderValues);

        SetMaterial(wall.Rows, rowMat);
        SetMaterial(wall.Shards, cubeMat);

        GameObject root = new GameObject("Watchers");
        Undo.RegisterCreatedObjectUndo(root, "Create Watchers");
        root.transform.SetParent(wall.transform, false);

        GameObject eyes = new GameObject("Eyes", typeof(MeshFilter), typeof(MeshRenderer));
        eyes.transform.SetParent(root.transform, false);
        MeshRenderer eyesRenderer = eyes.GetComponent<MeshRenderer>();
        eyesRenderer.sharedMaterial = eyesMat;
        eyesRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        eyesRenderer.receiveShadows = false;

        HeatWaveWatchers watchers = root.AddComponent<HeatWaveWatchers>();
        watchers.Wall = wall;
        watchers.Wave = wave;
        watchers.Player = wave.Player;
        watchers.Eyes = eyes.GetComponent<MeshFilter>();
        watchers.CalmPlayer = CreateFilmPlayer("Film_Calm", root.transform);
        watchers.FrenzyPlayer = CreateFilmPlayer("Film_Frenzy", root.transform);

        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(wave.gameObject.scene);
    }

    private static void SetMaterial(Transform[] objects, Material material)
    {
        for (int i = 0; i < objects.Length; i++)
        {
            MeshRenderer r = objects[i] != null ? objects[i].GetComponent<MeshRenderer>() : null;
            if (r == null || material == null) continue;

            Undo.RecordObject(r, "Set boss material");
            r.sharedMaterial = material;
            EditorUtility.SetDirty(r);
        }
    }

    private static CodeVisualPlayer CreateFilmPlayer(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        CodeVisualPlayer player = go.AddComponent<CodeVisualPlayer>();
        player.PlayOnStart = false;   // the HeatWaveWatchers script starts it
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

    // the right values are already in the shader
    private static void KeepShaderValues(Material m) { }

    // the flying cubes: same shader, without the blocks and the bright front of a row
    private static void SetupCube(Material m)
    {
        m.SetFloat("_IsRow", 0f);
    }

    // slabs and cubes before the watchers: darker and redder, a bigger grid, so they read as heavy voxels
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