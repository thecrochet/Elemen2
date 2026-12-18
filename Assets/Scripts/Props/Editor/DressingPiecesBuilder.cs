#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Builds and updates the shared D1 dressing assets:
// - Per-world materials (CityCarpet, HorizonHaze, DustMotes, FGBlurred) in Assets/ART/Materials/Props/
// - Wires them into Assets/Data/Props/PropWorldPalette.asset
// - Generates reusable CityCarpet mesh assets in Assets/Data/Props/CityCarpetMeshes/
// - Creates BG_CityCarpet, BG_HorizonHaze, and FX_DustMotes prefabs in Assets/Prefabs/Props/
// Safe to run again (idempotent).
public static class DressingPiecesBuilder
{
    public const string MaterialsDir = "Assets/ART/Materials/Props";
    public const string PrefabsDir = "Assets/Prefabs/Props";
    public const string MeshesDir = "Assets/Data/Props/CityCarpetMeshes";
    public const string PalettePath = "Assets/Data/Props/PropWorldPalette.asset";
    public const string DressingSettingsDir = "Assets/Settings/Dressing";

    private struct WorldColorSpec
    {
        public PropWorld World;
        public string Name;
        public Color Edge;
        public Color Window;
        public Color WindowHot;
        public Color GroundTrace;
        public Color Fill;
        public Color GroundFill;
        public Color Fog;
        public Color Haze;
        public Color Dust;
        public Color DustAccent;
        public Color FgEdge;
    }

    private static readonly WorldColorSpec[] WorldSpecs =
    {
        new WorldColorSpec
        {
            World = PropWorld.Tutorial, Name = "Tutorial",
            Edge = new Color(0.08f, 0.14f, 0.19f, 1f),
            Window = new Color(0.24f, 0.38f, 0.50f, 1f),
            WindowHot = new Color(0.45f, 0.65f, 0.80f, 1f),
            GroundTrace = new Color(0.08f, 0.14f, 0.18f, 1f),
            Fill = new Color(0.008f, 0.011f, 0.016f, 1f),
            GroundFill = new Color(0.008f, 0.011f, 0.018f, 1f),
            Fog = new Color(0.040f, 0.065f, 0.095f, 1f),
            Haze = new Color(0.14f, 0.24f, 0.34f, 1f),
            Dust = new Color(0.32f, 0.48f, 0.62f, 1f),
            DustAccent = new Color(0.58f, 0.76f, 0.90f, 1f),
            FgEdge = new Color(0.10f, 0.16f, 0.22f, 1f)
        },
        new WorldColorSpec
        {
            World = PropWorld.Fire, Name = "Fire",
            Edge = new Color(0.19f, 0.065f, 0.010f, 1f),
            Window = new Color(0.62f, 0.26f, 0.035f, 1f),
            WindowHot = new Color(0.92f, 0.58f, 0.15f, 1f),
            GroundTrace = new Color(0.22f, 0.075f, 0.012f, 1f),
            Fill = new Color(0.014f, 0.007f, 0.005f, 1f),
            GroundFill = new Color(0.012f, 0.007f, 0.008f, 1f),
            Fog = new Color(0.14f, 0.052f, 0.014f, 1f),
            Haze = new Color(0.46f, 0.17f, 0.030f, 1f),
            Dust = new Color(0.72f, 0.34f, 0.06f, 1f),
            DustAccent = new Color(0.95f, 0.68f, 0.24f, 1f),
            FgEdge = new Color(0.20f, 0.070f, 0.012f, 1f)
        },
        new WorldColorSpec
        {
            World = PropWorld.Earth, Name = "Earth",
            Edge = new Color(0.045f, 0.18f, 0.065f, 1f),
            Window = new Color(0.16f, 0.58f, 0.22f, 1f),
            WindowHot = new Color(0.44f, 0.85f, 0.38f, 1f),
            GroundTrace = new Color(0.05f, 0.20f, 0.075f, 1f),
            Fill = new Color(0.007f, 0.014f, 0.008f, 1f),
            GroundFill = new Color(0.007f, 0.013f, 0.010f, 1f),
            Fog = new Color(0.025f, 0.105f, 0.035f, 1f),
            Haze = new Color(0.10f, 0.40f, 0.15f, 1f),
            Dust = new Color(0.20f, 0.64f, 0.26f, 1f),
            DustAccent = new Color(0.50f, 0.88f, 0.44f, 1f),
            FgEdge = new Color(0.055f, 0.18f, 0.070f, 1f)
        },
        new WorldColorSpec
        {
            World = PropWorld.Air, Name = "Air",
            Edge = new Color(0.075f, 0.18f, 0.23f, 1f),
            Window = new Color(0.28f, 0.62f, 0.74f, 1f),
            WindowHot = new Color(0.68f, 0.88f, 0.96f, 1f),
            GroundTrace = new Color(0.08f, 0.19f, 0.25f, 1f),
            Fill = new Color(0.008f, 0.013f, 0.018f, 1f),
            GroundFill = new Color(0.010f, 0.015f, 0.022f, 1f),
            Fog = new Color(0.042f, 0.095f, 0.125f, 1f),
            Haze = new Color(0.16f, 0.38f, 0.48f, 1f),
            Dust = new Color(0.38f, 0.70f, 0.84f, 1f),
            DustAccent = new Color(0.76f, 0.92f, 1.00f, 1f),
            FgEdge = new Color(0.085f, 0.19f, 0.25f, 1f)
        },
        new WorldColorSpec
        {
            World = PropWorld.Water, Name = "Water",
            Edge = new Color(0.035f, 0.12f, 0.24f, 1f),
            Window = new Color(0.14f, 0.48f, 0.82f, 1f),
            WindowHot = new Color(0.42f, 0.78f, 0.96f, 1f),
            GroundTrace = new Color(0.04f, 0.14f, 0.28f, 1f),
            Fill = new Color(0.006f, 0.011f, 0.020f, 1f),
            GroundFill = new Color(0.007f, 0.012f, 0.024f, 1f),
            Fog = new Color(0.022f, 0.070f, 0.140f, 1f),
            Haze = new Color(0.09f, 0.28f, 0.52f, 1f),
            Dust = new Color(0.18f, 0.52f, 0.84f, 1f),
            DustAccent = new Color(0.50f, 0.82f, 0.98f, 1f),
            FgEdge = new Color(0.045f, 0.14f, 0.26f, 1f)
        },
        new WorldColorSpec
        {
            World = PropWorld.Aether, Name = "Aether",
            Edge = new Color(0.16f, 0.055f, 0.24f, 1f),
            Window = new Color(0.55f, 0.20f, 0.76f, 1f),
            WindowHot = new Color(0.84f, 0.50f, 0.96f, 1f),
            GroundTrace = new Color(0.16f, 0.055f, 0.24f, 1f),
            Fill = new Color(0.011f, 0.006f, 0.018f, 1f),
            GroundFill = new Color(0.012f, 0.006f, 0.020f, 1f),
            Fog = new Color(0.085f, 0.026f, 0.130f, 1f),
            Haze = new Color(0.34f, 0.12f, 0.48f, 1f),
            Dust = new Color(0.58f, 0.24f, 0.80f, 1f),
            DustAccent = new Color(0.86f, 0.56f, 0.98f, 1f),
            FgEdge = new Color(0.18f, 0.065f, 0.26f, 1f)
        }
    };

    [MenuItem("Elemento/Props/Build Dressing Pieces (D1)")]
    public static void BuildMenu()
    {
        bool ok = EditorUtility.DisplayDialog(
            "Build Dressing Pieces (D1)",
            "This will create or update:\n" +
            "- 24 per-world materials in Assets/ART/Materials/Props/ (CityCarpet, HorizonHaze, DustMotes, FGBlurred)\n" +
            "- Wire them into Assets/Data/Props/PropWorldPalette.asset\n" +
            "- Create default CityCarpet mesh asset in Assets/Data/Props/CityCarpetMeshes/\n" +
            "- Create/update prefabs BG_CityCarpet, BG_HorizonHaze, FX_DustMotes in Assets/Prefabs/Props/\n\n" +
            "Safe to run again. Proceed?",
            "OK", "Cancel");
        if (!ok) return;

        BuildAll();
    }

    public static string BuildAll()
    {
        EnsureFolder(MaterialsDir);
        EnsureFolder(PrefabsDir);
        EnsureFolder(MeshesDir);
        EnsureFolder(DressingSettingsDir);

        Shader cityShader = Shader.Find("Elemento/Props/CityCarpet");
        Shader hazeShader = Shader.Find("Elemento/Props/SoftGlow");
        Shader dustShader = Shader.Find("Elemento/Props/DustMotes");
        Shader fgBlurShader = Shader.Find("Elemento/Props/FGBlurred");
        Shader neonGridShader = Shader.Find("Elemento/NeonGrid");

        if (cityShader == null || hazeShader == null || dustShader == null || fgBlurShader == null || neonGridShader == null)
        {
            string missing = $"Missing shaders: city={cityShader != null} haze={hazeShader != null} dust={dustShader != null} fgBlur={fgBlurShader != null} neonGrid={neonGridShader != null}";
            Debug.LogError("[DressingPiecesBuilder] " + missing);
            return missing;
        }

        PropWorldPalette palette = AssetDatabase.LoadAssetAtPath<PropWorldPalette>(PalettePath);
        if (palette == null)
        {
            Debug.LogError("[DressingPiecesBuilder] PropWorldPalette not found at " + PalettePath);
            return "Missing PropWorldPalette";
        }

        int propsLayer = LayerMask.NameToLayer("Props");
        if (propsLayer < 0) propsLayer = 0;

        Material fireCarpetMat = null;
        Material fireHazeMat = null;
        Material fireDustMat = null;

        // 1. Create/update per-world materials and wire into PropWorldPalette
        for (int i = 0; i < WorldSpecs.Length; i++)
        {
            WorldColorSpec spec = WorldSpecs[i];

            Material carpetMat = CreateOrUpdateMaterial($"{MaterialsDir}/M_CityCarpet_{spec.Name}.mat", cityShader);
            carpetMat.SetColor("_EdgeColor", spec.Edge * 0.85f);
            carpetMat.SetColor("_WindowColor", spec.Window);
            carpetMat.SetColor("_WindowHotColor", spec.WindowHot);
            carpetMat.SetColor("_GroundTraceColor", spec.GroundTrace * 0.85f);
            carpetMat.SetColor("_FillColor", spec.Fill);
            carpetMat.SetColor("_GroundFillColor", spec.GroundFill);
            carpetMat.SetColor("_FogColor", spec.Fog);
            carpetMat.SetColor("_VoidColor", new Color(0.020f, 0.027f, 0.059f, 1f));
            carpetMat.SetFloat("_EdgeWidth", 0.085f);
            carpetMat.SetFloat("_WindowCellW", 0.52f);
            carpetMat.SetFloat("_WindowCellH", 0.46f);
            carpetMat.SetFloat("_WindowDensity", 0.19f);
            carpetMat.SetFloat("_TwinkleSpeed", 0.65f);
            carpetMat.SetFloat("_StreetScale", 9.0f);
            carpetMat.SetFloat("_StreetBrightness", 0.48f);
            carpetMat.SetFloat("_FogStartDist", 50f);
            carpetMat.SetFloat("_FogEndDist", 290f);
            carpetMat.SetFloat("_FogStrength", 0.78f);
            carpetMat.SetFloat("_VoidFadeStart", 0.0f);
            carpetMat.SetFloat("_VoidFadeEnd", 0.34f);
            EditorUtility.SetDirty(carpetMat);

            Material hazeMat = CreateOrUpdateMaterial($"{MaterialsDir}/M_HorizonHaze_{spec.Name}.mat", hazeShader);
            hazeMat.SetColor("_Color", spec.Haze);
            hazeMat.SetFloat("_Opacity", 0.34f);
            hazeMat.SetFloat("_Falloff", 1.85f);
            hazeMat.SetFloat("_Mode", 1f); // HorizonBand
            EditorUtility.SetDirty(hazeMat);

            Material dustMat = CreateOrUpdateMaterial($"{MaterialsDir}/M_DustMotes_{spec.Name}.mat", dustShader);
            dustMat.SetColor("_Color", spec.Dust);
            dustMat.SetColor("_AccentColor", spec.DustAccent);
            dustMat.SetFloat("_Opacity", 0.42f);
            dustMat.SetFloat("_GridScale", 6.8f);
            dustMat.SetFloat("_Density", 0.24f);
            dustMat.SetFloat("_MoteSize", 0.015f);
            dustMat.SetFloat("_DriftSpeed", 0.22f);
            dustMat.SetVector("_DriftDir", new Vector4(0.14f, 0.26f, 0f, 0f));
            dustMat.SetFloat("_TwinkleSpeed", 0.95f);
            dustMat.SetFloat("_LayerSeed", 0f);
            EditorUtility.SetDirty(dustMat);

            Material fgMat = CreateOrUpdateMaterial($"{MaterialsDir}/M_FG_Blur_{spec.Name}.mat", fgBlurShader);
            fgMat.SetColor("_EdgeColor", spec.FgEdge * 1.45f);
            fgMat.SetColor("_FillColor", new Color(0.016f, 0.009f, 0.007f, 1f));
            fgMat.SetFloat("_EdgeWidth", 0.09f);
            fgMat.SetFloat("_GlowWidth", 0.36f);
            fgMat.SetFloat("_GlowStrength", 0.45f);
            fgMat.SetFloat("_FillAlpha", 0.92f);
            EditorUtility.SetDirty(fgMat);

            Material farSkyMat = CreateOrUpdateMaterial($"{MaterialsDir}/M_FarSkyline_{spec.Name}.mat", neonGridShader);
            farSkyMat.SetColor("_EdgeColor", spec.Edge * 0.95f);
            farSkyMat.SetColor("_FillColor", spec.Fill);
            farSkyMat.SetColor("_GridColor", spec.Edge * 0.30f);
            farSkyMat.SetFloat("_EdgeWidth", 0.038f);
            farSkyMat.SetFloat("_CoreWhite", 0.0f);
            farSkyMat.SetFloat("_GlowWidth", 0.18f);
            farSkyMat.SetFloat("_GlowStrength", 0.28f);
            farSkyMat.SetFloat("_TopBoost", 1.0f);
            farSkyMat.SetFloat("_GridAmount", 0.0f);
            farSkyMat.SetFloat("_BackDim", 0.32f);
            farSkyMat.SetFloat("_FadeStart", 210f);
            farSkyMat.SetFloat("_FadeEnd", 420f);
            farSkyMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            farSkyMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            farSkyMat.SetFloat("_FillAlpha", 0.10f);
            farSkyMat.SetFloat("_Cull", 0f); // Off: see-through wireframe like target ref
            farSkyMat.SetFloat("_ZWrite", 0f);
            farSkyMat.SetFloat("_LightGroup", 1f);
            EditorUtility.SetDirty(farSkyMat);

            if (spec.World == PropWorld.Fire)
            {
                fireCarpetMat = carpetMat;
                fireHazeMat = hazeMat;
                fireDustMat = dustMat;
            }

            // Wire into PropWorldPalette
            if (palette.Worlds != null)
            {
                for (int w = 0; w < palette.Worlds.Length; w++)
                {
                    if (palette.Worlds[w].World == spec.World)
                    {
                        var entry = palette.Worlds[w];
                        entry.CityCarpetMaterial = carpetMat;
                        entry.HorizonHazeMaterial = hazeMat;
                        entry.DustMotesMaterial = dustMat;
                        entry.FgBlurredMaterial = fgMat;
                        entry.FarSkylineMaterial = farSkyMat;
                        palette.Worlds[w] = entry;
                        break;
                    }
                }
            }
        }
        EditorUtility.SetDirty(palette);

        // 2. Create default CityCarpet mesh asset (seed 101)
        Mesh defaultCityMesh = GetOrCreateCityMeshAsset(101, 680f, 360f, 1900);

        // 3. Build BG_CityCarpet prefab
        {
            GameObject go = new GameObject("BG_CityCarpet");
            go.layer = propsLayer;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = defaultCityMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = fireCarpetMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var gen = go.AddComponent<CityCarpetGenerator>();
            gen.Seed = 101;
            gen.Width = 620f;
            gen.Depth = 340f;
            gen.BuildingCount = 1500;

            var pt = go.AddComponent<PropPaletteTarget>();
            pt.Band = PropBand.Far;
            pt.CityCarpetRenderers = new Renderer[] { mr };

            PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabsDir}/BG_CityCarpet.prefab");
            Object.DestroyImmediate(go);
        }

        // 4. Build BG_HorizonHaze prefab (unit quad scaled by instance to span horizon)
        Mesh quadMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        {
            GameObject go = new GameObject("BG_HorizonHaze");
            go.layer = propsLayer;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = quadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = fireHazeMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.transform.localScale = new Vector3(480f, 95f, 1f);

            var pt = go.AddComponent<PropPaletteTarget>();
            pt.Band = PropBand.Far;
            pt.HorizonHazeRenderers = new Renderer[] { mr };

            PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabsDir}/BG_HorizonHaze.prefab");
            Object.DestroyImmediate(go);
        }

        // 5. Build FX_DustMotes prefab (pure shader quad, zero particles)
        {
            GameObject go = new GameObject("FX_DustMotes");
            go.layer = propsLayer;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = quadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = fireDustMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.transform.localScale = new Vector3(120f, 60f, 1f);

            var pt = go.AddComponent<PropPaletteTarget>();
            pt.Band = PropBand.Mid;
            pt.DustMotesRenderers = new Renderer[] { mr };

            PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabsDir}/FX_DustMotes.prefab");
            Object.DestroyImmediate(go);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "Built 24 materials, wired PropWorldPalette, created BG_CityCarpet, BG_HorizonHaze, FX_DustMotes prefabs.";
    }

    public static Mesh GetOrCreateCityMeshAsset(int seed, float width, float depth, int buildingCount)
    {
        EnsureFolder(MeshesDir);
        string assetPath = $"{MeshesDir}/CityCarpet_Seed{seed}.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        Mesh built = CityCarpetGenerator.CreateCityMesh(seed, width, depth, buildingCount, 1.4f, 4.6f, 1.2f, 9.5f, 0.09f);
        if (existing != null)
        {
            EditorUtility.CopySerialized(built, existing);
            Object.DestroyImmediate(built);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        AssetDatabase.CreateAsset(built, assetPath);
        return built;
    }

    public static VolumeProfile GetOrCreateLevelDoFProfile(string sceneName, float focusDistance = 32f, float focalLength = 105f, float aperture = 1.2f)
    {
        EnsureFolder(DressingSettingsDir);
        string path = $"{DressingSettingsDir}/Profile_DoF_{sceneName}.asset";
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
        }

        if (!profile.TryGet(out DepthOfField dof))
            dof = profile.Add<DepthOfField>(true);

        dof.active = true;
        dof.mode.overrideState = true;
        dof.mode.value = DepthOfFieldMode.Bokeh;
        dof.focusDistance.overrideState = true;
        dof.focusDistance.value = focusDistance;
        dof.focalLength.overrideState = true;
        dof.focalLength.value = focalLength;
        dof.aperture.overrideState = true;
        dof.aperture.value = aperture;
        dof.bladeCount.overrideState = true;
        dof.bladeCount.value = 5;
        dof.bladeCurvature.overrideState = true;
        dof.bladeCurvature.value = 1f;

        EditorUtility.SetDirty(profile);
        return profile;
    }

    private static Material CreateOrUpdateMaterial(string path, Shader shader)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }
        return mat;
    }

    private static void EnsureFolder(string assetPath)
    {
        if (AssetDatabase.IsValidFolder(assetPath)) return;
        string[] parts = assetPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
#endif
