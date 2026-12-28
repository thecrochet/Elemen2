using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// EDITOR ONLY.  Elemento > UI > Build Timer Frame
// Puts the neon frame around the level time, in the LevelUI prefab. Every level gets it through LevelCore.
// It lists everything first and only works after you press Build.
// Safe to run again: it rebuilds its own "TimerFrame" object and keeps your world colors and your materials.
public static class TimerFrameBuilder
{
    private const string Title = "Build Timer Frame";
    private const string PrefabPath = "Assets/Prefabs/UI/LevelUI.prefab";
    private const string FontPath = "Assets/Prefabs/UI/PowerCard/Art/PC_Rajdhani_SemiBold_SDF.asset";
    private const string ShaderName = "Elemento/UI/TimerFrame";
    private const string Folder = "Assets/ART/UI/Timer";
    private const string FrameMaterialPath = Folder + "/M_HUD_TimerFrame.mat";
    private const string DigitMaterialPath = Folder + "/M_HUD_TimerDigits.mat";
    private const string RootName = "TimerFrame";

    // pixels on a 1920 x 1080 screen
    private static readonly Vector2 FrameSize = new Vector2(480f, 136f);
    private const float FrameTop = -4f;         // the image has an empty border for the glow
    private const float DigitsBelowMiddle = 10f;
    private const float DigitFontSize = 60f;
    private const float DigitStretch = 1.18f;   // Rajdhani is narrow: this gives the wide look
    private const float LabelAboveMiddle = 32f;
    private const float LabelFontSize = 19f;

    [MenuItem("Elemento/UI/Build Timer Frame")]
    public static void Build()
    {
        Shader frameShader = Shader.Find(ShaderName);
        Shader textShader = Shader.Find("TextMeshPro/Distance Field");
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);

        if (frameShader == null || textShader == null || font == null)
        {
            EditorUtility.DisplayDialog(Title,
                frameShader == null ? "Can't find the shader " + ShaderName + ". Copy TimerFrame.shader first."
                : font == null ? "Can't find the font " + FontPath + "."
                : "Can't find the TextMeshPro/Distance Field shader.", "OK");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            EditorUtility.DisplayDialog(Title, "Can't find " + PrefabPath + ".", "OK");
            return;
        }

        GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);

        try
        {
            BuildInside(contents, font, frameShader, textShader);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static void BuildInside(GameObject contents, TMP_FontAsset font, Shader frameShader, Shader textShader)
    {
        LevelHUD hud = contents.GetComponentInChildren<LevelHUD>(true);

        if (hud == null || hud.TimerText == null)
        {
            EditorUtility.DisplayDialog(Title, "LevelHUD > Timer Text is empty in LevelUI.", "OK");
            return;
        }

        TMP_Text timer = hud.TimerText;
        Transform parent = timer.transform.parent;
        Transform existing = parent.Find(RootName);
        bool hasFrameMaterial = AssetDatabase.LoadAssetAtPath<Material>(FrameMaterialPath) != null;
        bool hasDigitMaterial = AssetDatabase.LoadAssetAtPath<Material>(DigitMaterialPath) != null;

        string list = "In " + PrefabPath + " (every level gets it through LevelCore):\n\n"
            + (existing != null ? "- DELETE the old " + RootName + " and build it again (your world colors are kept)\n" : "")
            + "- CREATE " + RootName + " behind " + timer.name + ", at the top middle, with the TimerFrame script and a TIME label\n"
            + "- CHANGE " + timer.name + ": Rajdhani font, size " + DigitFontSize + ", stretch " + DigitStretch + ", new place inside the frame\n"
            + "- CHANGE LevelHUD: Fixed Width Digits ON, Two Digit Minutes ON (00:37.42)\n\n"
            + "Materials in " + Folder + ":\n"
            + (hasFrameMaterial ? "- KEEP" : "- CREATE") + " M_HUD_TimerFrame\n"
            + (hasDigitMaterial ? "- KEEP" : "- CREATE") + " M_HUD_TimerDigits\n"
            + "\nNothing else is moved or changed.\n"
            + "The prefab is saved at once (Ctrl+Z can't undo a prefab file: use git to go back).";

        if (!EditorUtility.DisplayDialog(Title, list, "Build", "Cancel"))
            return;

        // your colors survive a rebuild
        TimerFrame old = existing != null ? existing.GetComponent<TimerFrame>() : null;
        string kept = old != null ? JsonUtility.ToJson(old) : null;
        if (existing != null) Object.DestroyImmediate(existing.gameObject);

        if (!Directory.Exists(Folder))
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
        }

        Material frameMaterial = FrameMaterial(frameShader);
        Material digitMaterial = DigitMaterial(textShader, font);

        // ---- the frame, just behind the digits ----
        RectTransform root = Node(RootName, parent, FrameSize);
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
        root.pivot = new Vector2(0.5f, 1f);
        root.anchoredPosition = new Vector2(0f, FrameTop);
        root.SetSiblingIndex(timer.transform.GetSiblingIndex());

        Image image = root.gameObject.AddComponent<Image>();
        image.material = frameMaterial;
        image.raycastTarget = false;

        // ---- the TIME label ----
        RectTransform labelRect = Node("Label", root, new Vector2(120f, 28f));
        labelRect.anchoredPosition = new Vector2(0f, LabelAboveMiddle);

        TextMeshProUGUI label = labelRect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = "TIME";
        label.fontSize = LabelFontSize;
        label.characterSpacing = 4f;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;

        // ---- the digits ----
        RectTransform timerRect = timer.rectTransform;
        timerRect.anchorMin = timerRect.anchorMax = new Vector2(0.5f, 1f);
        timerRect.pivot = new Vector2(0.5f, 0.5f);
        timerRect.sizeDelta = new Vector2(380f, 80f);
        timerRect.anchoredPosition = new Vector2(0f, FrameTop - FrameSize.y * 0.5f - DigitsBelowMiddle);
        timerRect.localScale = new Vector3(DigitStretch, 1f, 1f);

        timer.font = font;
        timer.fontSharedMaterial = digitMaterial;
        timer.enableAutoSizing = false;
        timer.fontSize = DigitFontSize;
        timer.fontStyle = FontStyles.Normal;
        timer.alignment = TextAlignmentOptions.Center;
        timer.textWrappingMode = TextWrappingModes.NoWrap;
        timer.richText = true;   // the fixed width digits need it
        timer.text = "00:00.00";

        hud.FixedWidthDigits = true;
        hud.TwoDigitMinutes = true;

        // ---- the script ----
        TimerFrame frame = root.gameObject.AddComponent<TimerFrame>();
        if (kept != null) JsonUtility.FromJsonOverwrite(kept, frame);
        frame.TimerText = timer;
        frame.Frame = image;
        frame.Label = label;

        // so the prefab does not look white in the editor (the game picks the real color)
        image.color = frame.OtherScenes.Frame;
        label.color = Color.Lerp(frame.OtherScenes.Frame, Color.white, frame.LabelWhite);
        timer.color = frame.OtherScenes.Digits;

        PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath, out bool saved);
        AssetDatabase.SaveAssets();

        if (saved) Debug.Log(Title + ": done, " + PrefabPath + " saved.");
        else Debug.LogWarning(Title + ": the prefab could not be saved.");
    }

    // ------------------------------------------------------------------
    // MATERIALS (made once, then your changes are kept)
    // ------------------------------------------------------------------
    private static Material FrameMaterial(Shader shader)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(FrameMaterialPath);
        if (material != null) return material;

        material = new Material(shader);
        AssetDatabase.CreateAsset(material, FrameMaterialPath);
        return material;
    }

    private static Material DigitMaterial(Shader shader, TMP_FontAsset font)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(DigitMaterialPath);
        if (material != null) return material;

        material = new Material(font.material);
        material.shader = shader;   // the mobile text shader of the font has no glow
        material.SetTexture("_MainTex", font.atlasTexture);
        material.SetFloat("_TextureWidth", font.atlasWidth);
        material.SetFloat("_TextureHeight", font.atlasHeight);
        material.SetFloat("_GradientScale", font.atlasPadding + 1);
        material.SetFloat("_WeightNormal", font.normalStyle);
        material.SetFloat("_WeightBold", font.boldStyle);
        material.EnableKeyword("GLOW_ON");
        material.SetColor("_FaceColor", Color.white);
        material.SetFloat("_GlowOffset", 0f);
        material.SetFloat("_GlowInner", 0.03f);
        material.SetFloat("_GlowOuter", 0.55f);
        material.SetFloat("_GlowPower", 0.4f);
        AssetDatabase.CreateAsset(material, DigitMaterialPath);
        return material;
    }

    private static RectTransform Node(string name, Transform parent, Vector2 size)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
        return rect;
    }
}
