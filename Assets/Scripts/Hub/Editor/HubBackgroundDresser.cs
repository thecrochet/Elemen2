#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Menu: Elemento > Hub > Build Hub Background Props / Clear Hub Background Props
// Generates a 360-degree distant Tron "island cities" rim, overhead Aether megastructures,
// and an abyssal void below (zero floor plane) under HUB_BG_PROPS in HUB.unity.
public static class HubBackgroundDresser
{
    // ------------------------------------------------------------------
    // TUNABLE GENERATION CONSTANTS (retweak and rebuild in 1 second)
    // ------------------------------------------------------------------
    public const int Seed = 87;
    public const float RingInnerRadius = 230f;
    public const float RingOuterRadius = 460f;
    public const float ScaleMultiplier = 1.0f;
    public const float DensityMultiplier = 1.4f;

    // ------------------------------------------------------------------
    // PATHS & NAMES
    // ------------------------------------------------------------------
    private const string HubScenePath = "Assets/Scenes/Hub/HUB.unity";
    private const string RootName = "HUB_BG_PROPS";
    private const string MatFolder = "Assets/ART/Materials/Hub/BG/";
    private const string NeonGridShaderName = "Elemento/NeonGrid";
    private const string UndoName = "Build Hub Background Props";

    // Compass angles (atan2(z, x) in degrees) measured from HUB.unity portals & interiors:
    //   Earth (+X, +Z) = +45 deg, Fire (-X, +Z) = +135 deg, Air (-X, -Z) = -135 deg, Water (+X, -Z) = -45 deg
    private const float FireAngleDeg = 135f;
    private const float EarthAngleDeg = 45f;
    private const float AirAngleDeg = -135f;
    private const float WaterAngleDeg = -45f;

    private static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
    private static readonly int GridColorId = Shader.PropertyToID("_GridColor");
    private static readonly int FillColorId = Shader.PropertyToID("_FillColor");
    private static readonly int CoreWhiteId = Shader.PropertyToID("_CoreWhite");
    private static readonly int GlowStrengthId = Shader.PropertyToID("_GlowStrength");
    private static readonly int EdgeWidthId = Shader.PropertyToID("_EdgeWidth");
    private static readonly int GlowWidthId = Shader.PropertyToID("_GlowWidth");
    private static readonly int FadeStartId = Shader.PropertyToID("_FadeStart");
    private static readonly int FadeEndId = Shader.PropertyToID("_FadeEnd");
    private static readonly int ZoneLightId = Shader.PropertyToID("_ZoneLight");
    private static readonly int LightGroupId = Shader.PropertyToID("_LightGroup");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int AccentColorId = Shader.PropertyToID("_AccentColor");
    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    private static readonly int FalloffId = Shader.PropertyToID("_Falloff");
    private static readonly int DriftSpeedId = Shader.PropertyToID("_DriftSpeed");
    private static readonly int DriftDirId = Shader.PropertyToID("_DriftDir");
    private static readonly int GridScaleId = Shader.PropertyToID("_GridScale");
    private static readonly int MoteSizeId = Shader.PropertyToID("_MoteSize");

    private struct PlacedProp
    {
        public Vector3 Position;
        public float RadiusXZ;
    }

    private struct MaterialSet
    {
        public Material Fire;
        public Material Earth;
        public Material Air;
        public Material Water;
        public Material Aether;
        public Material Abyss;
        public Material HorizonGlow;
        public Material HorizonHaze;
        public Material VoidDust;
    }

    private static readonly string[] FirePrefabs =
    {
        "Assets/Prefabs/Props/Fire/BG_Heatsink_Fins.prefab",
        "Assets/Prefabs/Props/Fire/BG_ThermalPipe_Vertical.prefab",
        "Assets/Prefabs/Props/Fire/BG_WarningBar_Frame.prefab",
        "Assets/Prefabs/Props/BG_ChipMonolith.prefab",
        "Assets/Prefabs/Props/BG_RAMStick_Tower.prefab",
        "Assets/Prefabs/Props/BG_ServerRack_Tall.prefab",
    };

    private static readonly string[] EarthPrefabs =
    {
        "Assets/Prefabs/Props/Earth/BG_HeavyMonolith_Stack.prefab",
        "Assets/Prefabs/Props/Earth/BG_DrivePlatter_Ring.prefab",
        "Assets/Prefabs/Props/Earth/BG_Pillar_Cracked.prefab",
        "Assets/Prefabs/Props/Earth/BG_SecurityGate_Frame.prefab",
        "Assets/Prefabs/Props/BG_ChipMonolith.prefab",
        "Assets/Prefabs/Props/BG_RAMStick_Tower.prefab",
        "Assets/Prefabs/Props/BG_ServerRack_Tall.prefab",
    };

    private static readonly string[] AirPrefabs =
    {
        "Assets/Prefabs/Props/Air/BG_CoolingFan_BladeHub.prefab",
        "Assets/Prefabs/Props/Air/BG_VentGrate_Slats.prefab",
        "Assets/Prefabs/Props/Air/BG_FloatingRack_Open.prefab",
        "Assets/Prefabs/Props/BG_ChipMonolith.prefab",
        "Assets/Prefabs/Props/BG_RAMStick_Tower.prefab",
        "Assets/Prefabs/Props/BG_ServerRack_Tall.prefab",
    };

    private static readonly string[] WaterPrefabs =
    {
        "Assets/Prefabs/Props/Water/BG_CoolantTank_Column.prefab",
        "Assets/Prefabs/Props/Water/BG_CoolantPipe_Bend.prefab",
        "Assets/Prefabs/Props/Water/BG_FrostCrystal_Slab.prefab",
        "Assets/Prefabs/Props/BG_ChipMonolith.prefab",
        "Assets/Prefabs/Props/BG_RAMStick_Tower.prefab",
        "Assets/Prefabs/Props/BG_ServerRack_Tall.prefab",
    };

    private static readonly string[] GapUniversalPrefabs =
    {
        "Assets/Prefabs/Props/BG_FloatingWireCube_Nested.prefab",
        "Assets/Prefabs/Props/BG_CapacitorPillar.prefab",
        "Assets/Prefabs/Props/BG_ChipMonolith.prefab",
    };

    private static readonly string[] AetherPrefabs =
    {
        "Assets/Prefabs/Props/Aether/BG_InvertedTower.prefab",
        "Assets/Prefabs/Props/Aether/BG_NestedHypercube.prefab",
        "Assets/Prefabs/Props/Aether/BG_CoreBus_Radiator.prefab",
    };

    private static readonly string[] AbyssTowerPrefabs =
    {
        "Assets/Prefabs/Props/BG_ChipMonolith.prefab",
        "Assets/Prefabs/Props/BG_RAMStick_Tower.prefab",
        "Assets/Prefabs/Props/BG_ServerRack_Tall.prefab",
        "Assets/Prefabs/Props/BG_CapacitorPillar.prefab",
    };

    // ------------------------------------------------------------------
    // MENU ITEMS & SILENT ENTRY POINT
    // ------------------------------------------------------------------
    [MenuItem("Elemento/Hub/Build Hub Background Props")]
    private static void BuildFromMenu()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Hub Background Props", "Stop Play mode first.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != HubScenePath)
        {
            EditorUtility.DisplayDialog("Hub Background Props",
                "Open " + HubScenePath + " before running this tool.\n(Current scene: " + scene.path + ")", "OK");
            return;
        }

        bool hasExisting = FindRoot(scene) != null;
        string actionText = hasExisting ? "REPLACE existing" : "CREATE new";
        string message =
            "This will " + actionText + " '" + RootName + "' in " + scene.name + ":\n\n" +
            "- Create missing M_HubBG_*.mat files in " + MatFolder + " (existing materials are kept).\n" +
            "- Create 6 folders under " + RootName + ": Rim_Fire, Rim_Earth, Rim_Air, Rim_Water, Overhead_Aether, Abyss_Void.\n" +
            "- Link HubBgQuadrantGlow on each rim/overhead folder to Lock_Fire, Lock_Earth, Lock_Air, Lock_Water, Lock_Core.\n" +
            "- Ring radius: " + RingInnerRadius + ".." + RingOuterRadius + " u (Scale x" + ScaleMultiplier + ", Density x" + DensityMultiplier + ").\n\n" +
            "No existing gameplay objects, prefabs, or shared materials are modified.";

        if (!EditorUtility.DisplayDialog("Hub Background Props", message, "Build", "Cancel"))
            return;

        BuildInternal(scene, useUndo: true);
    }

    [MenuItem("Elemento/Hub/Clear Hub Background Props")]
    private static void ClearFromMenu()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Clear Hub Background Props", "Stop Play mode first.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        GameObject root = FindRoot(scene);
        if (root == null)
        {
            EditorUtility.DisplayDialog("Clear Hub Background Props", "No '" + RootName + "' object found in " + scene.name + ".", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Clear Hub Background Props",
                "Delete '" + RootName + "' and all its children from " + scene.name + "?\n(Undo works.)",
                "Clear", "Cancel"))
            return;

        Undo.DestroyObjectImmediate(root);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[HubBackgroundDresser] Cleared '" + RootName + "' from " + scene.name + ".");
    }

    // Callable from unity-pipeline without modal dialogs.
    public static string BuildSilent()
    {
        if (Application.isPlaying)
            return "ABORT: Stop Play mode first.";

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != HubScenePath)
        {
            if (scene.isDirty)
                return "ABORT: Active scene is dirty: " + scene.path;
            scene = EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
        }

        return BuildInternal(scene, useUndo: false);
    }

    // ------------------------------------------------------------------
    // CORE BUILDER
    // ------------------------------------------------------------------
    private static string BuildInternal(Scene scene, bool useUndo)
    {
        GameObject existing = FindRoot(scene);
        if (existing != null)
        {
            if (useUndo)
                Undo.DestroyObjectImmediate(existing);
            else
                UnityEngine.Object.DestroyImmediate(existing);
        }

        MaterialSet mats = EnsureHubMaterials();
        List<Bounds> playableBounds = CollectPlayableBounds(scene);
        Dictionary<string, HubLock> locks = FindHubLocks();
        Dictionary<string, GameObject> prefabCache = new Dictionary<string, GameObject>();

        GameObject root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        if (useUndo)
            Undo.RegisterCreatedObjectUndo(root, UndoName);

        var rng = new System.Random(Seed);
        var placed = new List<PlacedProp>();

        // 1) Four Elemental Outer-Rim City Clusters + sparse gap silhouettes
        int fireCount = BuildQuadrantRim(root.transform, "Rim_Fire", FireAngleDeg, FirePrefabs, mats.Fire,
            GetLock(locks, "Fire"), new Vector2(-55f, -15f), new Vector2(0.8f, 1.05f),
            playableBounds, placed, prefabCache, rng);

        int earthCount = BuildQuadrantRim(root.transform, "Rim_Earth", EarthAngleDeg, EarthPrefabs, mats.Earth,
            GetLock(locks, "Earth"), new Vector2(-50f, -12f), new Vector2(0.8f, 1.05f),
            playableBounds, placed, prefabCache, rng);

        int airCount = BuildQuadrantRim(root.transform, "Rim_Air", AirAngleDeg, AirPrefabs, mats.Air,
            GetLock(locks, "Air"), new Vector2(-48f, 18f), new Vector2(0.8f, 1.05f),
            playableBounds, placed, prefabCache, rng);

        int waterCount = BuildQuadrantRim(root.transform, "Rim_Water", WaterAngleDeg, WaterPrefabs, mats.Water,
            GetLock(locks, "Water"), new Vector2(-38f, 16f), new Vector2(0.8f, 1.05f),
            playableBounds, placed, prefabCache, rng);

        // 2) Overhead Aether Rim framing HubAurora (center sky stays open)
        int aetherCount = BuildOverheadAether(root.transform, "Overhead_Aether", mats.Aether,
            GetLock(locks, "Core"), playableBounds, placed, prefabCache, rng);

        // 3) Abyssal Void Below (no floor plane: deep towers + faint horizon bands + void dust)
        int abyssCount = BuildAbyssVoid(root.transform, "Abyss_Void", mats,
            playableBounds, placed, prefabCache, rng);

        EditorSceneManager.MarkSceneDirty(scene);

        string summary =
            $"[HubBackgroundDresser] Built {RootName}: " +
            $"Rim_Fire={fireCount}, Rim_Earth={earthCount}, Rim_Air={airCount}, Rim_Water={waterCount}, " +
            $"Overhead_Aether={aetherCount}, Abyss_Void={abyssCount} " +
            $"(Total={fireCount + earthCount + airCount + waterCount + aetherCount + abyssCount}).";
        Debug.Log(summary);
        return summary;
    }

    private static int BuildQuadrantRim(
        Transform root,
        string folderName,
        float centerAngleDeg,
        string[] mainPrefabs,
        Material worldMat,
        HubLock hubLock,
        Vector2 yRange,
        Vector2 heightScaleBias,
        List<Bounds> playableBounds,
        List<PlacedProp> placed,
        Dictionary<string, GameObject> prefabCache,
        System.Random rng)
    {
        Transform folder = CreateFolder(root, folderName);
        AttachQuadrantGlow(folder.gameObject, hubLock, worldMat);

        int mainTarget = Mathf.Max(4, Mathf.RoundToInt(11 * DensityMultiplier));
        int gapTarget = Mathf.Max(1, Mathf.RoundToInt(2 * DensityMultiplier));
        int spawned = 0;

        // Main elemental cluster centered on quadrant compass angle (-32..+32 deg)
        for (int i = 0; i < mainTarget; i++)
        {
            string prefabPath = mainPrefabs[i % mainPrefabs.Length];
            float frac = mainTarget > 1 ? (float)i / (mainTarget - 1) : 0.5f;
            float angleOffset = Mathf.Lerp(-30f, 30f, frac) + Range(rng, -5f, 5f);
            float angleDeg = centerAngleDeg + angleOffset;

            float scale = Range(rng, 3.2f, 5.8f) * ScaleMultiplier;
            float yScale = scale * Range(rng, heightScaleBias.x, heightScaleBias.y);
            float yPos = Range(rng, yRange.x, yRange.y);

            // Behind exact portal corners (within 18 deg of diagonal), push inner radius out past 242u platforms
            float minR = Mathf.Abs(angleOffset) < 18f ? Mathf.Max(RingInnerRadius, 285f) : RingInnerRadius;
            float radius = Mathf.Lerp(minR, RingOuterRadius, (i % 3 == 0) ? Range(rng, 0.05f, 0.45f) : Range(rng, 0.35f, 0.98f));

            if (TryPlaceProp(folder, prefabPath, angleDeg, radius, yPos, new Vector3(scale, yScale, scale),
                    worldMat, playableBounds, placed, prefabCache, rng, faceCenter: true, out GameObject instance))
            {
                spawned++;
                TuneSpecialProp(instance, rng);
            }
        }

        // Sparse universal silhouettes in the cardinal gap (+45 deg clockwise edge of this quadrant)
        float gapCenterDeg = centerAngleDeg + 45f;
        for (int g = 0; g < gapTarget; g++)
        {
            string prefabPath = GapUniversalPrefabs[(g + Mathf.Abs(Mathf.RoundToInt(centerAngleDeg))) % GapUniversalPrefabs.Length];
            float angleDeg = gapCenterDeg + Range(rng, -11f, 11f);
            float scale = Range(rng, 3.0f, 5.0f) * ScaleMultiplier;
            float radius = Range(rng, Mathf.Max(RingInnerRadius, 260f), RingOuterRadius);
            float yPos = Range(rng, -42f, 10f);

            if (TryPlaceProp(folder, prefabPath, angleDeg, radius, yPos, new Vector3(scale, scale, scale),
                    worldMat, playableBounds, placed, prefabCache, rng, faceCenter: true, out GameObject instance))
            {
                spawned++;
                TuneSpecialProp(instance, rng);
            }
        }

        return spawned;
    }

    private static int BuildOverheadAether(
        Transform root,
        string folderName,
        Material aetherMat,
        HubLock coreLock,
        List<Bounds> playableBounds,
        List<PlacedProp> placed,
        Dictionary<string, GameObject> prefabCache,
        System.Random rng)
    {
        Transform folder = CreateFolder(root, folderName);
        AttachQuadrantGlow(folder.gameObject, coreLock, aetherMat);

        int count = Mathf.Max(6, Mathf.RoundToInt(14 * DensityMultiplier));
        int spawned = 0;

        for (int i = 0; i < count; i++)
        {
            string prefabPath = AetherPrefabs[i % AetherPrefabs.Length];
            float angleDeg = (360f * i / count) + Range(rng, -10f, 10f);
            float radius = Range(rng, 225f, 380f);

            bool isInvertedTower = prefabPath.EndsWith("BG_InvertedTower.prefab", StringComparison.Ordinal);
            float yPos = isInvertedTower ? Range(rng, 145f, 185f) : Range(rng, 100f, 158f);
            float scale = Range(rng, 3.2f, 5.4f) * ScaleMultiplier;

            if (TryPlaceProp(folder, prefabPath, angleDeg, radius, yPos, new Vector3(scale, scale, scale),
                    aetherMat, playableBounds, placed, prefabCache, rng, faceCenter: true, out GameObject instance))
            {
                spawned++;
                TuneSpecialProp(instance, rng);
            }
        }

        return spawned;
    }

    private static int BuildAbyssVoid(
        Transform root,
        string folderName,
        MaterialSet mats,
        List<Bounds> playableBounds,
        List<PlacedProp> placed,
        Dictionary<string, GameObject> prefabCache,
        System.Random rng)
    {
        Transform folder = CreateFolder(root, folderName);
        int spawned = 0;

        // 1) Tall lower tower silhouettes stretching deep into pitch black (top <= -42, base down to -180)
        int towerCount = Mathf.Max(6, Mathf.RoundToInt(14 * DensityMultiplier));
        for (int i = 0; i < towerCount; i++)
        {
            string prefabPath = AbyssTowerPrefabs[i % AbyssTowerPrefabs.Length];
            float angleDeg = (360f * i / towerCount) + Range(rng, -12f, 12f);
            float radius = Range(rng, Mathf.Max(RingInnerRadius, 245f), RingOuterRadius - 20f);
            float scale = Range(rng, 3.6f, 5.4f) * ScaleMultiplier;
            float yScale = scale * Range(rng, 1.0f, 1.25f);
            // Place top around Y = -42..-65 so bases plunge deep into -160..-190 without ever poking above platforms
            float approxHeight = 18f * yScale;
            float topY = Range(rng, -68f, -42f);
            float yPos = topY - approxHeight;

            if (TryPlaceProp(folder, prefabPath, angleDeg, radius, yPos, new Vector3(scale, yScale, scale),
                    mats.Abyss, playableBounds, placed, prefabCache, rng, faceCenter: true, out _))
            {
                spawned++;
            }
        }

        // 2) Faint, low-alpha 360-degree horizon emission band around the outer rim (Y = -35..-55)
        const string horizonGlowPath = "Assets/Prefabs/Props/BG_HorizonGlow_B.prefab";
        const string horizonHazePath = "Assets/Prefabs/Props/BG_HorizonHaze.prefab";
        const int bandSegments = 8;
        for (int i = 0; i < bandSegments; i++)
        {
            float angleDeg = 360f * i / bandSegments;
            float radius = 470f;
            float yPos = -48f + (i % 2) * 6f;

            if (SpawnRawProp(folder, horizonGlowPath, angleDeg, radius, yPos,
                    new Vector3(4.5f * ScaleMultiplier, 3.2f * ScaleMultiplier, 1f),
                    mats.HorizonGlow, prefabCache, faceCenter: true, out GameObject glowGo))
            {
                glowGo.name = $"BG_AbyssHorizonGlow_{i:00}";
                spawned++;
            }

            if (i % 2 == 0 && SpawnRawProp(folder, horizonHazePath, angleDeg + 22.5f, 495f, -52f,
                    new Vector3(0.95f * ScaleMultiplier, 0.85f * ScaleMultiplier, 1f),
                    mats.HorizonHaze, prefabCache, faceCenter: true, out GameObject hazeGo))
            {
                hazeGo.name = $"BG_AbyssHorizonHaze_{i:00}";
                spawned++;
            }
        }

        // 3) Sparse downward-drifting void dust (pure-shader quad, zero particles, zero GC)
        // Avoid exact +-90 deg Y-rotations because PropDustMotes samples world XY.
        const string dustPath = "Assets/Prefabs/Props/FX_DustMotes.prefab";
        float[] dustAngles = { 25f, 65f, 115f, 155f, 205f, 245f, 295f, 335f };
        for (int i = 0; i < dustAngles.Length; i++)
        {
            float angleDeg = dustAngles[i];
            float radius = Range(rng, 225f, 290f);
            float yPos = Range(rng, -85f, -52f);

            if (SpawnRawProp(folder, dustPath, angleDeg, radius, yPos,
                    new Vector3(1.4f * ScaleMultiplier, 1.3f * ScaleMultiplier, 1f),
                    mats.VoidDust, prefabCache, faceCenter: true, out GameObject dustGo))
            {
                dustGo.name = $"FX_VoidDust_{i:00}";
                spawned++;
            }
        }

        return spawned;
    }

    // ------------------------------------------------------------------
    // PLACEMENT & CLEANLINESS HELPERS
    // ------------------------------------------------------------------
    private static bool TryPlaceProp(
        Transform parent,
        string prefabPath,
        float angleDeg,
        float initialRadius,
        float yPos,
        Vector3 localScale,
        Material neonMat,
        List<Bounds> playableBounds,
        List<PlacedProp> placed,
        Dictionary<string, GameObject> prefabCache,
        System.Random rng,
        bool faceCenter,
        out GameObject instance)
    {
        instance = null;
        GameObject prefab = LoadPrefab(prefabPath, prefabCache);
        if (prefab == null)
            return false;

        float rad = angleDeg * Mathf.Deg2Rad;
        float dirX = Mathf.Cos(rad);
        float dirZ = Mathf.Sin(rad);
        float propRadiusXZ = Mathf.Max(12f, 5.5f * Mathf.Max(localScale.x, localScale.z));

        float r = Mathf.Max(205f, initialRadius);
        Vector3 candidate = Vector3.zero;
        bool valid = false;

        // Try advancing outward if overlapping playable hub or another placed prop
        for (int attempt = 0; attempt < 8; attempt++)
        {
            candidate = new Vector3(dirX * r, yPos, dirZ * r);
            if (IsClear(candidate, propRadiusXZ, playableBounds, placed))
            {
                valid = true;
                break;
            }
            r += 24f;
            if (r > RingOuterRadius + 40f)
                break;
        }

        if (!valid)
            return false;

        instance = InstantiateAndSanitize(prefab, parent, candidate, angleDeg, localScale, neonMat, faceCenter, rng);
        placed.Add(new PlacedProp { Position = candidate, RadiusXZ = propRadiusXZ });
        return instance != null;
    }

    private static bool SpawnRawProp(
        Transform parent,
        string prefabPath,
        float angleDeg,
        float radius,
        float yPos,
        Vector3 localScale,
        Material overrideMat,
        Dictionary<string, GameObject> prefabCache,
        bool faceCenter,
        out GameObject instance)
    {
        instance = null;
        GameObject prefab = LoadPrefab(prefabPath, prefabCache);
        if (prefab == null)
            return false;

        float rad = angleDeg * Mathf.Deg2Rad;
        Vector3 pos = new Vector3(Mathf.Cos(rad) * radius, yPos, Mathf.Sin(rad) * radius);
        instance = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
        if (instance == null)
            return false;

        instance.transform.position = pos;
        instance.transform.localScale = Vector3.Scale(prefab.transform.localScale, localScale);
        if (faceCenter)
        {
            Vector3 toOrigin = new Vector3(-pos.x, 0f, -pos.z);
            if (toOrigin.sqrMagnitude > 0.001f)
                instance.transform.rotation = Quaternion.LookRotation(toOrigin.normalized, Vector3.up);
        }

        SanitizeInstance(instance, overrideMat, onlyNeonGrid: false);
        return true;
    }

    private static GameObject InstantiateAndSanitize(
        GameObject prefab,
        Transform parent,
        Vector3 pos,
        float angleDeg,
        Vector3 localScale,
        Material neonMat,
        bool faceCenter,
        System.Random rng)
    {
        GameObject instance = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
        if (instance == null)
            return null;

        instance.transform.position = pos;
        instance.transform.localScale = Vector3.Scale(prefab.transform.localScale, localScale);

        if (faceCenter)
        {
            Vector3 toOrigin = new Vector3(-pos.x, 0f, -pos.z);
            Quaternion look = toOrigin.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(toOrigin.normalized, Vector3.up)
                : Quaternion.identity;
            float yawJitter = Range(rng, -22f, 22f);
            instance.transform.rotation = look * Quaternion.Euler(0f, yawJitter, 0f);
        }
        else
        {
            instance.transform.rotation = Quaternion.Euler(0f, angleDeg + Range(rng, -25f, 25f), 0f);
        }

        SanitizeInstance(instance, neonMat, onlyNeonGrid: true);
        return instance;
    }

    private static void SanitizeInstance(GameObject instance, Material overrideMat, bool onlyNeonGrid)
    {
        // Strip any colliders so background props never affect physics or gameplay
        Collider[] colliders = instance.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
            UnityEngine.Object.DestroyImmediate(colliders[i]);

        // Disable shadows on all renderers and apply Hub-only background material
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;

            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;

            if (overrideMat == null) continue;
            if (!onlyNeonGrid)
            {
                if (r is MeshRenderer)
                    r.sharedMaterial = overrideMat;
            }
            else if (r is MeshRenderer && r.sharedMaterial != null &&
                     r.sharedMaterial.shader != null)
            {
                string shaderName = r.sharedMaterial.shader.name;
                if (shaderName == NeonGridShaderName)
                    r.sharedMaterial = overrideMat;
                else if (shaderName == "Elemento/Coolant")
                    r.enabled = false;
            }
        }
    }

    private static void TuneSpecialProp(GameObject instance, System.Random rng)
    {
        if (instance == null) return;

        // Keep cooling fan spinning gently
        if (instance.TryGetComponent<PropSpin>(out var spin))
            spin.Configure(Vector3.forward, Range(rng, 5f, 10f), true);
    }

    private static bool IsClear(Vector3 candidate, float radiusXZ, List<Bounds> playableBounds, List<PlacedProp> placed)
    {
        float distFromOriginXZ = new Vector2(candidate.x, candidate.z).magnitude;
        if (distFromOriginXZ < 200f)
            return false;

        for (int i = 0; i < playableBounds.Count; i++)
        {
            Bounds b = playableBounds[i];
            // Expand playable XZ bounds by prop radius + generous safety margin
            float pad = radiusXZ + 18f;
            if (candidate.x >= b.min.x - pad && candidate.x <= b.max.x + pad &&
                candidate.z >= b.min.z - pad && candidate.z <= b.max.z + pad &&
                candidate.y >= b.min.y - 60f && candidate.y <= b.max.y + 60f)
            {
                return false;
            }
        }

        for (int i = 0; i < placed.Count; i++)
        {
            PlacedProp other = placed[i];
            float dx = candidate.x - other.Position.x;
            float dz = candidate.z - other.Position.z;
            float dy = Mathf.Abs(candidate.y - other.Position.y);
            float minSep = (radiusXZ + other.RadiusXZ) * 0.65f + 10f;
            if (dx * dx + dz * dz < minSep * minSep && dy < 75f)
                return false;
        }

        return true;
    }

    private static List<Bounds> CollectPlayableBounds(Scene scene)
    {
        var boundsList = new List<Bounds>();
        string[] playableNames =
        {
            "HUB_LAYOUT", "Fire_Interior", "Earth_Interior", "Air_Interior", "Water_Interior",
            "FirePortal", "EarthPortal", "AirPortal", "WaterPortal", "CorePortal",
            "SecretPortal", "SkinShop", "CPU_Faces"
        };

        // found at any depth: the hub objects are sorted into folders (World_Fire, Lobby...). Every gravity shaft counts too.
        var nameLookup = new HashSet<string>(playableNames);
        var counted = new HashSet<Renderer>();   // never the same renderer twice
        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            foreach (Transform t in rootGo.GetComponentsInChildren<Transform>(true))
            {
                if (!nameLookup.Contains(t.name) && t.GetComponent<GravityShaft>() == null)
                    continue;

                foreach (Renderer rend in t.GetComponentsInChildren<Renderer>(true))
                {
                    if (counted.Add(rend))
                        boundsList.Add(rend.bounds);
                }
            }
        }
        return boundsList;
    }

    // ------------------------------------------------------------------
    // MATERIALS (create only if missing — never overwrite user tweaks)
    // ------------------------------------------------------------------
    private static MaterialSet EnsureHubMaterials()
    {
        EnsureFolder(MatFolder.TrimEnd('/'));

        var set = new MaterialSet
        {
            Fire = GetOrCreateDeepMaterial(
                "Assets/ART/Materials/Props/M_BG_Deep_Fire.mat",
                MatFolder + "M_HubBG_Fire.mat",
                new Color(0.38f, 0.115f, 0.02f, 1f)),
            Earth = GetOrCreateDeepMaterial(
                "Assets/ART/Materials/Props/M_BG_Deep_Earth.mat",
                MatFolder + "M_HubBG_Earth.mat",
                new Color(0.08f, 0.34f, 0.095f, 1f)),
            Air = GetOrCreateDeepMaterial(
                "Assets/ART/Materials/Props/M_BG_Deep_Air.mat",
                MatFolder + "M_HubBG_Air.mat",
                new Color(0.30f, 0.31f, 0.27f, 1f)),
            Water = GetOrCreateDeepMaterial(
                "Assets/ART/Materials/Props/M_BG_Deep_Water.mat",
                MatFolder + "M_HubBG_Water.mat",
                new Color(0.095f, 0.22f, 0.38f, 1f)),
            Aether = GetOrCreateDeepMaterial(
                "Assets/ART/Materials/Props/M_BG_Deep_Aether.mat",
                MatFolder + "M_HubBG_Aether.mat",
                new Color(0.21f, 0.04f, 0.36f, 1f)),
            Abyss = GetOrCreateDeepMaterial(
                "Assets/ART/Materials/Props/M_BG_Deep_Aether.mat",
                MatFolder + "M_HubBG_Abyss.mat",
                new Color(0.09f, 0.12f, 0.19f, 1f)),
            HorizonGlow = GetOrCreateSoftGlowMaterial(
                "Assets/ART/Materials/Props/M_HorizonGlow_Aether.mat",
                MatFolder + "M_HubBG_HorizonGlow.mat",
                new Color(0.14f, 0.18f, 0.28f, 1f), 0.07f, 2.4f),
            HorizonHaze = GetOrCreateSoftGlowMaterial(
                "Assets/ART/Materials/Props/M_HorizonHaze_Water.mat",
                MatFolder + "M_HubBG_HorizonHaze.mat",
                new Color(0.08f, 0.13f, 0.22f, 1f), 0.045f, 2.0f),
            VoidDust = GetOrCreateDustMaterial(
                "Assets/ART/Materials/Props/M_DustMotes_Water.mat",
                MatFolder + "M_HubBG_VoidDust.mat")
        };

        AssetDatabase.SaveAssets();
        return set;
    }

    private static Material GetOrCreateDeepMaterial(string sourcePath, string destPath, Color edgeColor)
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(destPath);
        if (existing != null)
            return existing;

        if (!AssetDatabase.CopyAsset(sourcePath, destPath))
        {
            Debug.LogError("[HubBackgroundDresser] Failed to clone material: " + sourcePath + " -> " + destPath);
            return AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(destPath);
        if (mat == null) return null;

        Color gridColor = edgeColor * 0.35f;
        gridColor.a = 1f;

        mat.SetColor(EdgeColorId, edgeColor);
        mat.SetColor(GridColorId, gridColor);
        mat.SetColor(FillColorId, new Color(0.001f, 0.001f, 0.002f, 1f));
        mat.SetFloat(CoreWhiteId, 0f);
        mat.SetFloat(GlowStrengthId, 0.15f);
        mat.SetFloat(EdgeWidthId, 0.045f);
        mat.SetFloat(GlowWidthId, 0.18f);
        mat.SetFloat(FadeStartId, 280f);
        mat.SetFloat(FadeEndId, 680f);
        // Bypass HubLightDirector global lobby multiplier so HubBgQuadrantGlow owns the 0.55..1.0 brightness cleanly
        mat.SetFloat(ZoneLightId, 1f);
        mat.SetFloat(LightGroupId, 1f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material GetOrCreateSoftGlowMaterial(string sourcePath, string destPath, Color color, float opacity, float falloff)
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(destPath);
        if (existing != null)
            return existing;

        if (!AssetDatabase.CopyAsset(sourcePath, destPath))
            return AssetDatabase.LoadAssetAtPath<Material>(sourcePath);

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(destPath);
        if (mat == null) return null;

        mat.SetColor(ColorId, color);
        mat.SetFloat(OpacityId, opacity);
        mat.SetFloat(FalloffId, falloff);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material GetOrCreateDustMaterial(string sourcePath, string destPath)
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(destPath);
        if (existing != null)
            return existing;

        if (!AssetDatabase.CopyAsset(sourcePath, destPath))
            return AssetDatabase.LoadAssetAtPath<Material>(sourcePath);

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(destPath);
        if (mat == null) return null;

        mat.SetColor(ColorId, new Color(0.14f, 0.21f, 0.34f, 1f));
        mat.SetColor(AccentColorId, new Color(0.22f, 0.30f, 0.44f, 1f));
        mat.SetFloat(OpacityId, 0.26f);
        mat.SetFloat(DriftSpeedId, 0.22f);
        mat.SetVector(DriftDirId, new Vector4(0.03f, -0.45f, 0f, 0f));
        mat.SetFloat(GridScaleId, 8.5f);
        mat.SetFloat(MoteSizeId, 0.028f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
            return;

        string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
        string leaf = Path.GetFileName(folderPath);
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }

    // ------------------------------------------------------------------
    // SCENE LOOKUPS & MISC
    // ------------------------------------------------------------------
    private static void AttachQuadrantGlow(GameObject folderGo, HubLock hubLock, Material worldMat)
    {
        var glow = folderGo.AddComponent<HubBgQuadrantGlow>();
        glow.Lock = hubLock;
        glow.LockedMultiplier = 0.55f;
        glow.UnlockedMultiplier = 1.0f;
        glow.FadeDuration = 1.8f;
        glow.BaseEdgeColor = worldMat != null && worldMat.HasProperty(EdgeColorId)
            ? worldMat.GetColor(EdgeColorId)
            : new Color(0.35f, 0.35f, 0.35f, 1f);
    }

    private static Transform CreateFolder(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static GameObject FindRoot(Scene scene)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            if (go.name == RootName)
                return go;
        }
        return null;
    }

    private static Dictionary<string, HubLock> FindHubLocks()
    {
        var dict = new Dictionary<string, HubLock>(StringComparer.OrdinalIgnoreCase);
        HubLock[] all = UnityEngine.Object.FindObjectsByType<HubLock>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            HubLock l = all[i];
            if (l != null && !string.IsNullOrEmpty(l.Id))
                dict[l.Id] = l;
        }
        return dict;
    }

    private static HubLock GetLock(Dictionary<string, HubLock> locks, string id)
    {
        if (locks.TryGetValue(id, out HubLock l))
            return l;
        Debug.LogWarning("[HubBackgroundDresser] Could not find HubLock with Id='" + id + "'.");
        return null;
    }

    private static GameObject LoadPrefab(string path, Dictionary<string, GameObject> cache)
    {
        if (cache.TryGetValue(path, out GameObject cached))
            return cached;

        GameObject loaded = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (loaded == null)
            Debug.LogWarning("[HubBackgroundDresser] Missing prefab: " + path);
        cache[path] = loaded;
        return loaded;
    }

    private static float Range(System.Random rng, float min, float max)
    {
        return Mathf.Lerp(min, max, (float)rng.NextDouble());
    }
}
#endif
