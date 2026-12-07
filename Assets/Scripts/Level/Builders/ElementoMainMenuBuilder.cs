#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// EDITOR ONLY. GameObject > Elemento > UI > Main Menu
// Says what it will create, asks, then builds the title screen in the OPEN scene.
// It does not delete or change anything that already exists, and it does not save a prefab or a scene.
public static class ElementoMainMenuBuilder
{
    private static readonly Color Neon = new Color(0.35f, 0.95f, 1f, 1f);

    [MenuItem("GameObject/Elemento/UI/Main Menu", false, 63)]
    private static void Build(MenuCommand command)
    {
        // with several objects selected Unity calls the menu once per object: build only once
        if (command.context != null && command.context != Selection.activeObject) return;

        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Main Menu", "Stop Play mode first.", "OK");
            return;
        }

        List<WorldData> worlds = new List<WorldData>();

        foreach (string guid in AssetDatabase.FindAssets("t:WorldData"))
        {
            WorldData world = AssetDatabase.LoadAssetAtPath<WorldData>(AssetDatabase.GUIDToAssetPath(guid));
            if (world != null) worlds.Add(world);
        }

        SkinCatalog catalog = null;

        foreach (string guid in AssetDatabase.FindAssets("t:SkinCatalog"))
        {
            catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(AssetDatabase.GUIDToAssetPath(guid));
            if (catalog != null) break;
        }

        string message =
            "This will create in the open scene:\n\n" +
            "- MainMenu: a Canvas (Sort Order 50) with the MainMenu script\n" +
            "- a dark screen, and 4 pages: Press Start, Main menu (NEW GAME, CONTINUE, OPTIONS, QUIT), Options, Confirm\n" +
            "- a black fade layer (last child, alpha 0 while you work)\n\n" +
            "It also fills the Worlds list with the " + worlds.Count + " WorldData asset(s) found" +
            (catalog != null ? " and the Shop Catalog '" + catalog.name + "'" : ", and finds no Skin Catalog") + ".\n";

        if (Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include) == null)
            message += "- an EventSystem (none found)\n";

        if (Object.FindFirstObjectByType<MainMenu>(FindObjectsInactive.Include) != null)
            message += "\nWARNING: this scene already has a MainMenu.";

        if (Object.FindFirstObjectByType<CabinetMenu>(FindObjectsInactive.Include) != null)
            message += "\nWARNING: a CabinetMenu is in this scene. Remove it, or both react to Escape.";

        message += "\nNothing existing is changed.";

        if (!EditorUtility.DisplayDialog("Build Main Menu?", message, "Create", "Cancel")) return;

        GameObject root = new GameObject("MainMenu", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(root, "Create Main Menu");

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();

        MainMenu menu = root.AddComponent<MainMenu>();
        menu.Worlds = worlds.ToArray();
        menu.ShopCatalog = catalog;

        // ---- the dark screen ----
        GameObject screen = Full("Screen", root.transform);
        menu.ScreenImage = screen.AddComponent<Image>();
        menu.ScreenImage.color = menu.ScreenColor;

        // ---- press start ----
        menu.BootPage = Full("BootPage", screen.transform);
        NewText("Title", menu.BootPage.transform, "ELEMENTO", 180f, 0f, 120f, 1500f, 220f);
        menu.PressStartText = NewText("PressStart", menu.BootPage.transform, "PRESS START", 60f, 0f, -170f, 1000f, 90f);

        // ---- main menu ----
        menu.MainPage = Full("MainPage", screen.transform);
        NewText("Header", menu.MainPage.transform, "C:\\ELEMENTO>", 52f, 0f, 390f, 1500f, 70f);
        menu.InfoText = NewText("Info", menu.MainPage.transform, "NO SAVED GAME FOUND", 36f, 0f, 300f, 1500f, 60f);

        GameObject list = Box("Buttons", menu.MainPage.transform, 0f, 60f, 760f, 380f);
        VerticalLayoutGroup group = list.AddComponent<VerticalLayoutGroup>();
        group.spacing = 12f;
        group.childAlignment = TextAnchor.UpperCenter;
        group.childControlWidth = true;
        group.childControlHeight = false;
        group.childForceExpandHeight = false;

        menu.NewGameButton = NewButton("NewGameButton", list.transform, "NEW GAME", 0f, 0f, 760f);
        menu.ContinueButton = NewButton("ContinueButton", list.transform, "CONTINUE", 0f, 0f, 760f);
        menu.OptionsButton = NewButton("OptionsButton", list.transform, "OPTIONS", 0f, 0f, 760f);
        menu.QuitButton = NewButton("QuitButton", list.transform, "QUIT GAME", 0f, 0f, 760f);

        menu.StatusText = NewText("Status", menu.MainPage.transform, "", 32f, 0f, -260f, 1500f, 120f);

        // ---- options ----
        menu.OptionsPage = Full("OptionsPage", screen.transform);
        NewText("OptionsTitle", menu.OptionsPage.transform, "OPTIONS", 52f, 0f, 390f, 1500f, 70f);
        Transform options = menu.OptionsPage.transform;
        menu.MasterButton = NewButton("MasterButton", options, "MASTER VOLUME", 0f, 240f, 900f);
        menu.SfxButton = NewButton("SfxButton", options, "SOUND EFFECTS", 0f, 150f, 900f);
        menu.MusicButton = NewButton("MusicButton", options, "MUSIC", 0f, 60f, 900f);
        menu.FullscreenButton = NewButton("FullscreenButton", options, "FULLSCREEN", 0f, -30f, 900f);
        menu.TimerButton = NewButton("TimerButton", options, "LEVEL TIMER", 0f, -120f, 900f);
        menu.FlashButton = NewButton("FlashButton", options, "FLASHING EFFECTS", 0f, -210f, 900f);
        menu.OptionsBackButton = NewButton("OptionsBackButton", options, "BACK", 0f, -350f, 360f);

        // ---- confirm ----
        menu.ConfirmPage = Full("ConfirmPage", screen.transform);
        menu.QuestionText = NewText("Question", menu.ConfirmPage.transform, "START A NEW GAME?", 56f, 0f, 120f, 1500f, 220f);
        menu.YesButton = NewButton("YesButton", menu.ConfirmPage.transform, "YES", -220f, -120f, 340f);
        menu.NoButton = NewButton("NoButton", menu.ConfirmPage.transform, "NO", 220f, -120f, 340f);

        // ---- footer (always visible) ----
        NewText("Footer", screen.transform, "ENTER / A : SELECT     ESC / B : BACK     LEFT RIGHT : CHANGE", 26f, 0f, -455f, 1600f, 40f);

        // ---- black fade (always the LAST child, alpha 0 so it does not hide your Scene view) ----
        GameObject fade = Full("Fade", root.transform);
        Image fadeImage = fade.AddComponent<Image>();
        fadeImage.color = Color.black;
        fadeImage.raycastTarget = false;
        menu.FadeGroup = fade.AddComponent<CanvasGroup>();
        menu.FadeGroup.alpha = 0f;
        menu.FadeGroup.blocksRaycasts = false;
        menu.FadeGroup.interactable = false;

        if (Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include) == null)
        {
            GameObject events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Undo.RegisterCreatedObjectUndo(events, "Create EventSystem");
        }

        // visible in the editor: the main page only (the script hides everything else at Play)
        menu.BootPage.SetActive(false);
        menu.OptionsPage.SetActive(false);
        menu.ConfirmPage.SetActive(false);

        EditorUtility.SetDirty(menu);
        Selection.activeGameObject = root;
    }

    // ---------------- helpers ----------------
    private static GameObject Full(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return go;
    }

    // a box placed from the centre of its parent
    private static GameObject Box(string name, Transform parent, float x, float y, float width, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return go;
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, string content, float size,
                                           float x, float y, float width, float height)
    {
        TextMeshProUGUI text = Box(name, parent, x, y, width, height).AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = size;
        text.color = Neon;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private static Button NewButton(string name, Transform parent, string label, float x, float y, float width)
    {
        GameObject go = Box(name, parent, x, y, width, 76f);
        Image image = go.AddComponent<Image>();

        Button button = go.AddComponent<Button>();
        button.targetGraphic = image;

        ColorBlock colors = button.colors;
        colors.normalColor = new Color(Neon.r, Neon.g, Neon.b, 0f);
        colors.selectedColor = Neon;
        button.colors = colors;

        TextMeshProUGUI text = NewText("Label", go.transform, label, 40f, 0f, 0f, width, 76f);
        text.fontStyle = FontStyles.Bold;

        return button;
    }
}
#endif
