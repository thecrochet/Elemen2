#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

// EDITOR ONLY. GameObject > Elemento > UI > Archive Media Window (add to Cabinet Menu)
// Adds the popup window for Voice / Video / Image notes to a Cabinet Menu that already exists.
// Best used inside the ElementoMenu prefab (double-click it first), so every level and the hub get it.
// Asks first. It never deletes or changes anything else: it only adds the window and fills the
// 'Media Window' slot of the CabinetMenu.
public static class ElementoArchiveMediaBuilder
{
    private static readonly Color Neon = new Color(0.35f, 0.95f, 1f, 1f);

    // window size, inside the cabinet screen (1820 x 980)
    private const float PanelWidth = 1320f;
    private const float PanelHeight = 840f;
    private const float MediaWidth = 1200f;
    private const float MediaHeight = 540f;

    [MenuItem("GameObject/Elemento/UI/Archive Media Window (add to Cabinet Menu)", false, 64)]
    private static void Build(MenuCommand command)
    {
        if (command.context != null && command.context != Selection.activeObject) return;

        CabinetMenu menu = FindMenu();

        if (menu == null)
        {
            EditorUtility.DisplayDialog("Archive Media Window",
                "No Cabinet Menu found.\n\nOpen the ElementoMenu prefab (Assets/Prefabs/UI) by double-clicking it, then run this again.", "OK");
            return;
        }

        if (menu.ArchivePage == null)
        {
            EditorUtility.DisplayDialog("Archive Media Window", "This Cabinet Menu has no Archive Page in its slots.", "OK");
            return;
        }

        if (menu.MediaWindow != null)
        {
            EditorUtility.DisplayDialog("Archive Media Window",
                "This menu already has a Media Window.\n\nTo build it again, delete the 'MediaWindow' object " +
                "and empty the 'Media Window' slot of the CabinetMenu first.", "OK");
            return;
        }

        string message =
            "This will add to '" + menu.name + "' (next to the Archive Page, inside the cabinet Screen):\n\n" +
            "- MediaWindow (switched OFF): a dark layer over the archive (blocks clicks behind it) with the script ArchiveMediaWindow,\n" +
            "  an AudioSource (voice notes + video sound) and a VideoPlayer\n" +
            "- Panel: the framed window (" + PanelWidth + " x " + PanelHeight + ")\n" +
            "- Title, MediaArea (video picture, image picture, live oscilloscope), Caption box, Status line, [X] close button\n\n" +
            "It will also fill the 'Media Window' slot of the CabinetMenu.\n" +
            "Nothing else is changed or deleted.";

        if (!EditorUtility.DisplayDialog("Add Archive Media Window?", message, "Create", "Cancel")) return;

        BuildInto(menu);
        Selection.activeGameObject = menu.MediaWindow.gameObject;

        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null) EditorSceneManager.MarkSceneDirty(stage.scene);
    }

    // Also called by the Cabinet Menu builder for a brand new menu (no question: that one asked already)
    public static ArchiveMediaWindow BuildInto(CabinetMenu menu)
    {
        Undo.RecordObject(menu, "Add Archive Media Window");

        Transform screen = menu.ArchivePage.transform.parent;

        // ---- root: full screen, dark, blocks the clicks to the slots behind ----
        GameObject root = Full("MediaWindow", screen, 0f);
        Undo.RegisterCreatedObjectUndo(root, "Add Archive Media Window");

        Image dim = root.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.72f);
        dim.raycastTarget = true;

        // just under the scanlines, so the lines still pass over the window
        Transform scanlines = screen.Find("Scanlines");
        if (scanlines != null) root.transform.SetSiblingIndex(scanlines.GetSiblingIndex());
        else root.transform.SetAsLastSibling();

        ArchiveMediaWindow window = root.AddComponent<ArchiveMediaWindow>();

        AudioSource source = root.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
        window.VoiceSource = source;

        VideoPlayer video = root.AddComponent<VideoPlayer>();
        video.playOnAwake = false;
        video.isLooping = false;
        video.source = VideoSource.VideoClip;
        video.renderMode = VideoRenderMode.RenderTexture;
        video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        video.audioOutputMode = VideoAudioOutputMode.AudioSource;
        video.controlledAudioTrackCount = 1;
        video.EnableAudioTrack(0, true);
        video.SetTargetAudioSource(0, source);
        window.VideoPlayer = video;

        // ---- the framed window ----
        GameObject panel = Box("Panel", root.transform, 0f, 0f, PanelWidth, PanelHeight);
        Image panelBack = panel.AddComponent<Image>();
        panelBack.color = menu.ScreenColor;
        panelBack.raycastTarget = true;
        Outline outline = panel.AddComponent<Outline>();
        outline.effectColor = Neon;
        outline.effectDistance = new Vector2(3f, 3f);
        window.Panel = panel.GetComponent<RectTransform>();

        // title bar: a thin line under the title, like a window of an old OS
        window.TitleText = NewText("Title", panel.transform, "FILE_01.WAV : TITLE", 40f, -40f, 370f, 1160f, 60f, menu);
        window.TitleText.alignment = TextAlignmentOptions.Left;
        Line(panel.transform, "TitleLine", 0f, 332f, PanelWidth - 40f, 2f, 0.6f);

        window.CloseButton = CloseButton(panel.transform, menu);

        // ---- media area (video, picture and oscilloscope share it) ----
        GameObject area = Box("MediaArea", panel.transform, 0f, 40f, MediaWidth, MediaHeight);
        Image areaBack = area.AddComponent<Image>();
        areaBack.color = new Color(0f, 0f, 0f, 0.55f);
        areaBack.raycastTarget = false;
        Border(area.transform, MediaWidth, MediaHeight, 1f, 0.35f);

        GameObject videoGo = Box("VideoImage", area.transform, 0f, 0f, MediaWidth, MediaHeight);
        window.VideoImage = videoGo.AddComponent<RawImage>();
        window.VideoImage.color = Color.white;
        window.VideoImage.raycastTarget = true;   // a click on the media replays it

        GameObject pictureGo = Box("PictureImage", area.transform, 0f, 0f, MediaWidth - 20f, MediaHeight - 20f);
        window.PictureImage = pictureGo.AddComponent<Image>();
        window.PictureImage.preserveAspect = true;
        window.PictureImage.raycastTarget = false;

        GameObject scopeGo = Box("Oscilloscope", area.transform, 0f, 0f, MediaWidth - 80f, MediaHeight - 120f);
        window.Oscilloscope = scopeGo.AddComponent<OscilloscopeGraphic>();
        window.Oscilloscope.color = Neon;
        window.Oscilloscope.raycastTarget = false;
        window.Oscilloscope.Source = source;

        // ---- caption box (smaller window under the media) ----
        GameObject caption = Box("CaptionBox", panel.transform, 0f, -305f, MediaWidth, 110f);
        Image captionBack = caption.AddComponent<Image>();
        captionBack.color = new Color(Neon.r, Neon.g, Neon.b, 0.04f);
        captionBack.raycastTarget = false;
        Border(caption.transform, MediaWidth, 110f, 1f, 0.3f);

        window.CaptionText = NewText("CaptionText", caption.transform, "DATE / PLACE / WHO IS SPEAKING", 28f, 0f, 0f, MediaWidth - 40f, 100f, menu);
        window.CaptionText.alignment = TextAlignmentOptions.Left;
        window.CaptionText.textWrappingMode = TextWrappingModes.Normal;
        window.CaptionText.enableAutoSizing = true;
        window.CaptionText.fontSizeMin = 20f;
        window.CaptionText.fontSizeMax = 28f;

        // ---- status line ----
        window.StatusText = NewText("Status", panel.transform, "> PLAYING", 26f, 0f, -385f, MediaWidth, 40f, menu);

        menu.MediaWindow = window;
        EditorUtility.SetDirty(menu);

        // switched off: the CabinetMenu opens it
        root.SetActive(false);
        return window;
    }

    private static CabinetMenu FindMenu()
    {
        if (Selection.activeGameObject != null)
        {
            CabinetMenu selected = Selection.activeGameObject.GetComponentInParent<CabinetMenu>(true);
            if (selected != null) return selected;
        }

        PrefabStage prefabStage = PrefabStageUtility.GetCurrentPrefabStage();
        if (prefabStage != null)
            return prefabStage.prefabContentsRoot.GetComponentInChildren<CabinetMenu>(true);

        return Object.FindFirstObjectByType<CabinetMenu>(FindObjectsInactive.Include);
    }

    // ---------------- UI helpers ----------------
    private static Button CloseButton(Transform parent, CabinetMenu menu)
    {
        GameObject go = Box("CloseButton", parent, PanelWidth * 0.5f - 70f, 370f, 100f, 60f);
        Image image = go.AddComponent<Image>();

        Button button = go.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        ColorBlock colors = button.colors;
        colors.normalColor = new Color(Neon.r, Neon.g, Neon.b, 0f);
        colors.highlightedColor = new Color(Neon.r, Neon.g, Neon.b, 0.25f);
        colors.selectedColor = new Color(Neon.r, Neon.g, Neon.b, 0f);
        button.colors = colors;

        TextMeshProUGUI label = NewText("Label", go.transform, "[X]", 36f, 0f, 0f, 100f, 60f, menu);
        label.fontStyle = FontStyles.Bold;
        return button;
    }

    private static GameObject Full(string name, Transform parent, float margin)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(margin, margin);
        rect.offsetMax = new Vector2(-margin, -margin);
        return go;
    }

    private static GameObject Box(string name, Transform parent, float x, float y, float width, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return go;
    }

    private static Image Line(Transform parent, string name, float x, float y, float width, float height, float alpha)
    {
        Image image = Box(name, parent, x, y, width, height).AddComponent<Image>();
        image.color = new Color(Neon.r, Neon.g, Neon.b, alpha);
        image.raycastTarget = false;
        return image;
    }

    private static void Border(Transform parent, float width, float height, float thickness, float alpha)
    {
        Line(parent, "Top", 0f, height * 0.5f, width, thickness, alpha);
        Line(parent, "Bottom", 0f, -height * 0.5f, width, thickness, alpha);
        Line(parent, "Left", -width * 0.5f, 0f, thickness, height, alpha);
        Line(parent, "Right", width * 0.5f, 0f, thickness, height, alpha);
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, string content, float size,
                                           float x, float y, float width, float height, CabinetMenu menu)
    {
        TextMeshProUGUI text = Box(name, parent, x, y, width, height).AddComponent<TextMeshProUGUI>();
        if (menu.Font != null) text.font = menu.Font;
        text.text = content;
        text.fontSize = size;
        text.color = Neon;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }
}
#endif
