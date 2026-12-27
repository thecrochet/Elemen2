#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// EDITOR ONLY. Three menus. Each one first LISTS what it will do, and only works after you press the button.
//
//   Elemento > Screen Look > 1 Clean Picture       smooth edges, dithering, vignette, grain, light colour correction
//   Elemento > Screen Look > 2 Build Cabinet Glass the CabinetGlass prefab, inside the Sfx prefab
//
//   Elemento > Screen Look > 3 Clean Picture ON or OFF   switches 1 off and on again, to compare. Your values are kept
//
// All are safe to run again: what already exists is kept, with the values you changed.
public static class CabinetGlassBuilder
{
    private const string ProfilePath = "Assets/Settings/ELEMENTO_NEON.asset";
    private const string SplitProfilePath = "Assets/Settings/CABINET_GLASS_SPLIT.asset";
    private const string MaterialPath = "Assets/ART/Materials/UI/M_CabinetGlass.mat";
    private const string ShaderName = "Elemento/UI/CabinetGlass";
    private const string GlassName = "CabinetGlass";
    private const int GlassOrder = -20;     // under the HUD (0) and the menus (40 and more)

    // the starting values of the clean picture
    private const float VignetteIntensity = 0.22f;
    private const float VignetteSmoothness = 0.45f;
    private const float GrainIntensity = 0.12f;
    private const float Contrast = 8f;
    private const float Saturation = 5f;

    // ------------------------------------------------------------------
    // 1. CLEAN PICTURE
    // ------------------------------------------------------------------
    [MenuItem("Elemento/Screen Look/1 Clean Picture (edges, vignette, grain)")]
    public static void CleanPicture()
    {
        const string title = "Clean Picture";

        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        string rigPath = FindPrefab("CameraRig");

        if (profile == null || rigPath == null)
        {
            EditorUtility.DisplayDialog(title, "Can't find " + (profile == null ? ProfilePath : "the CameraRig prefab") + ".", "OK");
            return;
        }

        bool addVignette = !profile.Has<Vignette>();
        bool addGrain = !profile.Has<FilmGrain>();
        bool addColor = !profile.Has<ColorAdjustments>();

        string list = "In " + rigPath + " (every level and the hub use it):\n"
            + "- SET Anti-aliasing to SMAA, Quality High\n"
            + "- SET Dithering ON\n\n"
            + "In " + ProfilePath + " (shared by every level and the hub):\n"
            + Line(addVignette, "Vignette", "Intensity " + VignetteIntensity + ", Smoothness " + VignetteSmoothness)
            + Line(addGrain, "Film Grain", "Thin 1, Intensity " + GrainIntensity)
            + Line(addColor, "Color Adjustments", "Contrast " + Contrast + ", Saturation " + Saturation)
            + "\nBloom is not changed.\nCtrl+Z can't undo this: use git to go back.";

        if (!EditorUtility.DisplayDialog(title, list, "Do it", "Cancel")) return;

        if (addVignette)
        {
            Vignette vignette = AddTo<Vignette>(profile);
            vignette.intensity.Override(VignetteIntensity);
            vignette.smoothness.Override(VignetteSmoothness);
        }

        if (addGrain)
        {
            FilmGrain grain = AddTo<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(GrainIntensity);
        }

        if (addColor)
        {
            ColorAdjustments color = AddTo<ColorAdjustments>(profile);
            color.contrast.Override(Contrast);
            color.saturation.Override(Saturation);
        }

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        SetUpCamera(rigPath, title, true);
    }

    private static string Line(bool add, string name, string values)
    {
        return add ? "- ADD " + name + ": " + values + "\n" : "- " + name + " is already there: kept as it is\n";
    }

    private static void SetUpCamera(string rigPath, string title, bool on)
    {
        GameObject rig = PrefabUtility.LoadPrefabContents(rigPath);

        try
        {
            Camera camera = rig.GetComponentInChildren<Camera>(true);
            if (camera == null)
            {
                Debug.LogWarning(title + ": no Camera found in " + rigPath + ". Set Anti-aliasing and Dithering by hand.");
                return;
            }

            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.antialiasing = on ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.dithering = on;

            PrefabUtility.SaveAsPrefabAsset(rig, rigPath, out bool saved);
            if (saved) Debug.Log(title + ": done.");
            else Debug.LogWarning(title + ": " + rigPath + " could not be saved.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(rig);
        }
    }

    // ------------------------------------------------------------------
    // 3. CLEAN PICTURE ON or OFF
    // ------------------------------------------------------------------
    [MenuItem("Elemento/Screen Look/3 Clean Picture ON or OFF")]
    public static void SwitchCleanPicture()
    {
        const string title = "Clean Picture ON or OFF";

        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        string rigPath = FindPrefab("CameraRig");

        if (profile == null || rigPath == null || !profile.TryGet(out Vignette vignette))
        {
            EditorUtility.DisplayDialog(title, "Clean Picture is not set up yet. Run menu 1 first.", "OK");
            return;
        }

        bool on = !vignette.active;
        string list = "Clean Picture is " + (on ? "OFF" : "ON") + " now. Switch it " + (on ? "ON" : "OFF") + "?\n\n"
            + "In " + ProfilePath + ":\n"
            + "- " + (on ? "TICK" : "UNTICK") + " Vignette, Film Grain and Color Adjustments (their values are kept)\n\n"
            + "In " + rigPath + ":\n"
            + "- SET Anti-aliasing to " + (on ? "SMAA High" : "None") + " and Dithering " + (on ? "ON" : "OFF") + "\n\n"
            + "Bloom, Tonemapping and the Cabinet Glass are not changed.";

        if (!EditorUtility.DisplayDialog(title, list, on ? "Switch ON" : "Switch OFF", "Cancel")) return;

        SetActive(vignette, on);
        if (profile.TryGet(out FilmGrain grain)) SetActive(grain, on);
        if (profile.TryGet(out ColorAdjustments color)) SetActive(color, on);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        SetUpCamera(rigPath, title, on);
    }

    private static void SetActive(VolumeComponent component, bool on)
    {
        component.active = on;
        EditorUtility.SetDirty(component);
    }

    // ------------------------------------------------------------------
    // 2. CABINET GLASS
    // ------------------------------------------------------------------
    [MenuItem("Elemento/Screen Look/2 Build Cabinet Glass")]
    public static void BuildGlass()
    {
        const string title = "Build Cabinet Glass";

        Shader shader = Shader.Find(ShaderName);
        string sfxPath = FindPrefab("Sfx");
        string levelUiPath = FindPrefab("LevelUI");

        if (shader == null || sfxPath == null || levelUiPath == null)
        {
            EditorUtility.DisplayDialog(title, "Can't find "
                + (shader == null ? "the shader " + ShaderName : sfxPath == null ? "the Sfx prefab" : "the LevelUI prefab") + ".", "OK");
            return;
        }

        string glassPath = FindPrefab(GlassName) ?? FolderOf(levelUiPath) + "/" + GlassName + ".prefab";

        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        VolumeProfile split = AssetDatabase.LoadAssetAtPath<VolumeProfile>(SplitProfilePath);
        GameObject glass = AssetDatabase.LoadAssetAtPath<GameObject>(glassPath);
        GameObject sfx = AssetDatabase.LoadAssetAtPath<GameObject>(sfxPath);
        bool linked = sfx.GetComponentInChildren<CabinetGlass>(true) != null;

        if (material != null && split != null && glass != null && linked)
        {
            EditorUtility.DisplayDialog(title, "Everything is already built. Nothing to do.\n\n"
                + "To change the look, open " + glassPath + ".", "OK");
            return;
        }

        var steps = new List<string>();
        if (material == null) steps.Add("- CREATE the material " + MaterialPath);
        if (split == null) steps.Add("- CREATE the profile " + SplitProfilePath + " (Chromatic Aberration only)");
        if (glass == null) steps.Add("- CREATE the prefab " + glassPath + " (a Canvas under the HUD, the glass image, a Volume, the CabinetGlass script)");
        if (!linked) steps.Add("- ADD that prefab inside " + sfxPath + ", so every level and the hub have it");

        string list = string.Join("\n", steps) + "\n\nNothing else is moved or changed.\nCtrl+Z can't undo this: use git to go back.";
        if (!EditorUtility.DisplayDialog(title, list, "Build", "Cancel")) return;

        if (material == null)
        {
            EnsureFolder(FolderOf(MaterialPath));
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, MaterialPath);
        }

        if (split == null)
        {
            split = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(split, SplitProfilePath);
            AddTo<ChromaticAberration>(split).intensity.Override(1f);
            EditorUtility.SetDirty(split);
        }

        AssetDatabase.SaveAssets();

        if (glass == null) glass = CreateGlassPrefab(glassPath, material, split);
        if (glass == null)
        {
            Debug.LogWarning(title + ": " + glassPath + " could not be saved.");
            return;
        }

        if (!linked && !LinkToSfx(sfxPath, glass))
        {
            Debug.LogWarning(title + ": " + sfxPath + " could not be saved. Drag " + glassPath + " inside it by hand.");
            return;
        }

        EditorGUIUtility.PingObject(glass);
        Debug.Log(title + ": done. The values are on " + glassPath + ".");
    }

    private static GameObject CreateGlassPrefab(string path, Material material, VolumeProfile split)
    {
        var root = new GameObject(GlassName, typeof(RectTransform));

        try
        {
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = GlassOrder;

            var imageObject = new GameObject("Glass", typeof(RectTransform));
            imageObject.transform.SetParent(root.transform, false);
            RectTransform rect = (RectTransform)imageObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Image image = imageObject.AddComponent<Image>();
            image.material = material;
            image.color = Color.white;
            image.raycastTarget = false;    // it never blocks the mouse

            var volumeObject = new GameObject("ColorSplit");
            volumeObject.transform.SetParent(root.transform, false);
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 50f;
            volume.weight = 0f;
            volume.sharedProfile = split;

            CabinetGlass script = root.AddComponent<CabinetGlass>();
            script.Glass = image;
            script.SplitVolume = volume;

            return PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static bool LinkToSfx(string sfxPath, GameObject glass)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(sfxPath);

        try
        {
            PrefabUtility.InstantiatePrefab(glass, contents.transform);
            PrefabUtility.SaveAsPrefabAsset(contents, sfxPath, out bool saved);
            return saved;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------
    // An override of a profile must be saved INSIDE the profile file
    private static T AddTo<T>(VolumeProfile profile) where T : VolumeComponent
    {
        T component = profile.Add<T>(false);
        component.name = typeof(T).Name;
        component.hideFlags = HideFlags.HideInHierarchy | HideFlags.HideInInspector;
        AssetDatabase.AddObjectToAsset(component, profile);
        return component;
    }

    // The path of the prefab with exactly this name (found by name: some folders exist twice with other capitals)
    private static string FindPrefab(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets(name + " t:Prefab", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(path) == name) return path;
        }

        return null;
    }

    private static string FolderOf(string path)
    {
        return path.Substring(0, path.LastIndexOf('/'));
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;

        string parent = FolderOf(folder);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, folder.Substring(folder.LastIndexOf('/') + 1));
    }
}
#endif