#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// EDITOR ONLY. GameObject > Elemento > UI > Cabinet Menu
// Asks first, then builds the cabinet menu in the open scene. It does not delete or change
// anything that already exists, and it does not save a prefab: you drag it into Assets/Prefabs/UI.
public static class ElementoCabinetMenuBuilder
{
    private static readonly Color Neon = new Color(0.35f, 0.95f, 1f, 1f);

    private const string LibraryPath = "Assets/Data/NoteLibrary.asset";

    // The old builders of this menu would bring the old look back. They still build the parts used by others, but their menus refuse.
    // menu: null = always refuse, or else only if this menu is already on the slate
    public static bool Refuse(CabinetMenu menu)
    {
        if (menu != null && menu.Slate == null) return false;

        EditorUtility.DisplayDialog("Old builder",
            "This builder is not used any more: it would bring the old look of the menu back.\n\n" +
            "The player menu is Assets/Prefabs/UI/ElementoMenu. To draw its pages again: Elemento > UI > Pause Menu Slate.", "OK");
        return true;
    }

    [MenuItem("GameObject/Elemento/UI/Cabinet Menu", false, 62)]
    private static void Build(MenuCommand command)
    {
        // with several objects selected Unity calls the menu once per object: build only once
        if (command.context != null && command.context != Selection.activeObject) return;

        if (Refuse(null)) return;

        string message =
            "This will create in the open scene:\n\n" +
            "- ElementoMenu: a Canvas (Sort Order 50) with the CabinetMenu script\n" +
            "- Cabinet: the bezel, the screen and scanlines\n" +
            "- 9 pages: Press Start, Main menu, Archive, Reader, Powers, Chips, Controls, Options, Confirm\n" +
            "- the Chips / Diamonds / Files counters (Press Start and Main menu)\n" +
            "- the POWERS panel (live 3D ball on the left, 6 rows on the right) and its PowersStage (switched off)\n" +
            "- the ARCHIVE MEDIA WINDOW (switched off): popup for Voice / Video / Image notes, with an AudioSource and a VideoPlayer\n" +
            "- the 'file recovered' message\n";

        if (AssetDatabase.LoadAssetAtPath<NoteLibrary>(LibraryPath) == null)
            message += "- " + LibraryPath + " with 30 placeholder notes\n";

        if (Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include) == null)
            message += "- an EventSystem (none found)\n";

        if (Object.FindFirstObjectByType<CabinetMenu>(FindObjectsInactive.Include) != null)
            message += "\nWARNING: this scene already has a CabinetMenu.";

        if (Object.FindFirstObjectByType<PauseMenu>(FindObjectsInactive.Include) != null)
            message += "\nWARNING: an old PauseMenu is in this scene. Remove it yourself, or both will open.";

        if (!EditorUtility.DisplayDialog("Build Cabinet Menu?", message, "Create", "Cancel")) return;

        GameObject root = new GameObject("ElementoMenu", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(root, "Create Cabinet Menu");

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();

        CabinetMenu menu = root.AddComponent<CabinetMenu>();

        menu.Notes = LoadOrCreateLibrary();

        // ---- "file recovered" message (before the cabinet, so the open menu covers it) ----
        GameObject toast = Box("Toast", root.transform, 0f, -400f, 820f, 140f);
        Image toastBack = toast.AddComponent<Image>();
        toastBack.color = new Color(0.01f, 0.04f, 0.09f, 0.9f);
        toastBack.raycastTarget = false;
        menu.ToastGroup = toast.AddComponent<CanvasGroup>();
        menu.ToastGroup.alpha = 0f;
        menu.ToastGroup.blocksRaycasts = false;
        menu.ToastText = NewText("ToastText", toast.transform, "FILE_01 FOUND", 34f, 0f, 0f, 800f, 130f);

        // ---- cabinet and screen ----
        GameObject cabinet = Full("Cabinet", root.transform, 0f);
        menu.Cabinet = cabinet;
        menu.Bezel = cabinet.AddComponent<Image>();      // also blocks clicks to what is behind
        menu.Bezel.color = menu.BezelColor;

        GameObject screen = Full("Screen", cabinet.transform, 50f);
        menu.ScreenImage = screen.AddComponent<Image>();
        menu.ScreenImage.color = menu.ScreenColor;
        menu.ScreenImage.raycastTarget = false;
        Outline outline = screen.AddComponent<Outline>();
        outline.effectColor = Neon;
        outline.effectDistance = new Vector2(4f, 4f);

        // ---- press start ----
        menu.BootPage = Full("BootPage", screen.transform, 0f);
        NewText("Title", menu.BootPage.transform, "ELEMENTO", 160f, 0f, 120f, 1500f, 200f);
        menu.PressStartText = NewText("PressStart", menu.BootPage.transform, "PRESS START", 60f, 0f, -170f, 1000f, 90f);

        // ---- main menu ----
        menu.MainPage = Full("MainPage", screen.transform, 0f);
        menu.HeaderText = NewText("Header", menu.MainPage.transform, "C:\\ELEMENTO>", 52f, 0f, 390f, 1500f, 70f);
        menu.InfoText = NewText("Info", menu.MainPage.transform, "CHIPS 0 / 240", 36f, 0f, 280f, 1500f, 110f);

        GameObject list = Box("Buttons", menu.MainPage.transform, 0f, -110f, 760f, 570f);
        VerticalLayoutGroup group = list.AddComponent<VerticalLayoutGroup>();
        group.spacing = 8f;
        group.childAlignment = TextAnchor.UpperCenter;
        group.childControlWidth = true;
        group.childControlHeight = false;
        group.childForceExpandHeight = false;

        menu.ResumeButton = NewButton("ResumeButton", list.transform, "RESUME", 0f, 0f, 760f);
        menu.ArchiveButton = NewButton("ArchiveButton", list.transform, "ARCHIVE", 0f, 0f, 760f);
        menu.PowersButton = NewButton("PowersButton", list.transform, "POWERS", 0f, 0f, 760f);
        menu.CoresButton = NewButton("CoresButton", list.transform, "CHIPS", 0f, 0f, 760f);
        menu.OptionsButton = NewButton("OptionsButton", list.transform, "OPTIONS", 0f, 0f, 760f);
        menu.RestartButton = NewButton("RestartButton", list.transform, "RESTART LEVEL", 0f, 0f, 760f);
        menu.HubButton = NewButton("HubButton", list.transform, "RETURN TO HUB", 0f, 0f, 760f);
        menu.QuitButton = NewButton("QuitButton", list.transform, "QUIT GAME", 0f, 0f, 760f);

        // eight lines have to fit on the screen
        foreach (RectTransform row in list.transform)
            row.sizeDelta = new Vector2(760f, 62f);

        // ---- powers ----
        menu.PowersPage = Full("PowersPage", screen.transform, 0f);
        NewText("PowersTitle", menu.PowersPage.transform, "POWERS", 52f, 0f, 390f, 1500f, 70f);
        menu.PowersText = NewText("PowersText", menu.PowersPage.transform, "...", 32f, 0f, 30f, 1500f, 600f);
        menu.PowersText.enableAutoSizing = true;
        menu.PowersText.fontSizeMin = 22f;
        menu.PowersText.fontSizeMax = 32f;
        menu.PowersBackButton = NewButton("PowersBackButton", menu.PowersPage.transform, "BACK", 0f, -370f, 360f);

        // ---- options ----
        menu.OptionsPage = Full("OptionsPage", screen.transform, 0f);
        NewText("OptionsTitle", menu.OptionsPage.transform, "OPTIONS", 52f, 0f, 390f, 1500f, 70f);
        Transform options = menu.OptionsPage.transform;
        menu.MasterButton = NewButton("MasterButton", options, "MASTER VOLUME", 0f, 240f, 900f);
        menu.SfxButton = NewButton("SfxButton", options, "SOUND EFFECTS", 0f, 150f, 900f);
        menu.MusicButton = NewButton("MusicButton", options, "MUSIC", 0f, 60f, 900f);
        menu.FullscreenButton = NewButton("FullscreenButton", options, "FULLSCREEN", 0f, -30f, 900f);
        menu.TimerButton = NewButton("TimerButton", options, "LEVEL TIMER", 0f, -120f, 900f);
        menu.FlashButton = NewButton("FlashButton", options, "FLASHING EFFECTS", 0f, -210f, 900f);
        menu.OptionsBackButton = NewButton("OptionsBackButton", options, "BACK", 0f, -350f, 360f);

        // ---- archive: the big atom on the left, 30 slots on the right ----
        menu.ArchivePage = Full("ArchivePage", screen.transform, 0f);
        menu.ArchiveTitleText = NewText("ArchiveTitle", menu.ArchivePage.transform, "ARCHIVE", 52f, 0f, 390f, 1500f, 70f);

        GameObject atom = Box("BigAtom", menu.ArchivePage.transform, -430f, 0f, 640f, 640f);
        menu.BigAtom = atom.AddComponent<AtomGraphic>();
        menu.BigAtom.color = Neon;
        menu.BigAtom.raycastTarget = false;

        GameObject slots = Box("Slots", menu.ArchivePage.transform, 400f, 70f, 780f, 450f);
        GridLayoutGroup grid = slots.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(115f, 76f);
        grid.spacing = new Vector2(18f, 16f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 6;
        grid.childAlignment = TextAnchor.MiddleCenter;

        menu.SlotButtons = new Button[NoteLibrary.NoteCount];

        for (int i = 0; i < NoteLibrary.NoteCount; i++)
            menu.SlotButtons[i] = NewButton("Slot" + (i + 1).ToString("00"), slots.transform, "??", 0f, 0f, 115f);

        menu.PreviewText = NewText("Preview", menu.ArchivePage.transform, "", 34f, 400f, -230f, 820f, 100f);
        menu.ArchiveBackButton = NewButton("ArchiveBackButton", menu.ArchivePage.transform, "BACK", 400f, -350f, 360f);

        // ---- reader ----
        menu.ReaderPage = Full("ReaderPage", screen.transform, 0f);
        menu.NoteTitleText = NewText("NoteTitle", menu.ReaderPage.transform, "FILE_01.LOG", 48f, 0f, 380f, 1500f, 80f);
        menu.NoteBodyText = NewText("NoteBody", menu.ReaderPage.transform, "...", 36f, 0f, 20f, 1400f, 580f);
        menu.NoteBodyText.alignment = TextAlignmentOptions.TopLeft;
        menu.NoteBodyText.enableAutoSizing = true;     // a long note shrinks to stay on the screen
        menu.NoteBodyText.fontSizeMin = 24f;
        menu.NoteBodyText.fontSizeMax = 36f;
        menu.PreviousNoteButton = NewButton("PreviousNoteButton", menu.ReaderPage.transform, "< PREV", -450f, -370f, 360f);
        menu.ReaderBackButton = NewButton("ReaderBackButton", menu.ReaderPage.transform, "BACK", 0f, -370f, 360f);
        menu.NextNoteButton = NewButton("NextNoteButton", menu.ReaderPage.transform, "NEXT >", 450f, -370f, 360f);

        // ---- cores ----
        menu.CoresPage = Full("CoresPage", screen.transform, 0f);
        menu.WorldTitleText = NewText("WorldTitle", menu.CoresPage.transform, "WORLD 1", 52f, 0f, 390f, 1500f, 70f);
        menu.TotalText = NewText("Total", menu.CoresPage.transform, "TOTAL CHIPS", 36f, 0f, 320f, 1500f, 50f);

        menu.LeftColumnText = NewText("LeftColumn", menu.CoresPage.transform, "01", 36f, -370f, -10f, 640f, 540f);
        menu.RightColumnText = NewText("RightColumn", menu.CoresPage.transform, "11", 36f, 370f, -10f, 640f, 540f);
        menu.LeftColumnText.alignment = TextAlignmentOptions.Top;
        menu.RightColumnText.alignment = TextAlignmentOptions.Top;
        menu.LeftColumnText.lineSpacing = 20f;
        menu.RightColumnText.lineSpacing = 20f;

        menu.PreviousWorldButton = NewButton("PreviousWorldButton", menu.CoresPage.transform, "< PREV", -450f, -370f, 360f);
        menu.BackButton = NewButton("BackButton", menu.CoresPage.transform, "BACK", 0f, -370f, 360f);
        menu.NextWorldButton = NewButton("NextWorldButton", menu.CoresPage.transform, "NEXT >", 450f, -370f, 360f);

        // ---- confirm ----
        menu.ConfirmPage = Full("ConfirmPage", screen.transform, 0f);
        menu.QuestionText = NewText("Question", menu.ConfirmPage.transform, "ARE YOU SURE?", 56f, 0f, 120f, 1500f, 220f);
        menu.YesButton = NewButton("YesButton", menu.ConfirmPage.transform, "YES", -220f, -120f, 340f);
        menu.NoButton = NewButton("NoButton", menu.ConfirmPage.transform, "NO", 220f, -120f, 340f);

        // ---- footer (always visible) and scanlines (last = on top) ----
        NewText("Footer", screen.transform, "ENTER / A : SELECT     ESC / B : BACK     Q E / LB RB : PREV NEXT     LEFT RIGHT : CHANGE", 26f, 0f, -455f, 1600f, 40f);

        GameObject lines = Full("Scanlines", screen.transform, 0f);
        menu.Scanlines = lines.AddComponent<RawImage>();
        menu.Scanlines.raycastTarget = false;
        menu.Scanlines.color = Color.clear;   // CabinetMenu creates the line texture at Play

        // ---- the new POWERS page (same builder as GameObject > Elemento > UI > Powers Panel) ----
        ElementoPowersPanelBuilder.BuildInto(menu);

        // ---- the popup for Voice / Video / Image notes (same builder as GameObject > Elemento > UI > Archive Media Window) ----
        ElementoArchiveMediaBuilder.BuildInto(menu);

        // ---- the CONTROLS page and the counters (same builder as GameObject > Elemento > UI > Menu Upgrade) ----
        ElementoMenuUpgradeBuilder.BuildInto(menu);

        if (Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include) == null)
        {
            GameObject events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Undo.RegisterCreatedObjectUndo(events, "Create EventSystem");
        }

        // visible in the editor: the main page only (the script hides everything at Play)
        menu.BootPage.SetActive(false);
        menu.CoresPage.SetActive(false);
        menu.ConfirmPage.SetActive(false);
        menu.ArchivePage.SetActive(false);
        menu.ReaderPage.SetActive(false);
        menu.PowersPage.SetActive(false);
        menu.OptionsPage.SetActive(false);

        Selection.activeGameObject = root;
    }

    // Never overwrites: if you already wrote notes, the existing asset is used as it is.
    private static NoteLibrary LoadOrCreateLibrary()
    {
        NoteLibrary library = AssetDatabase.LoadAssetAtPath<NoteLibrary>(LibraryPath);
        if (library != null) return library;

        if (!AssetDatabase.IsValidFolder("Assets/Data"))
            AssetDatabase.CreateFolder("Assets", "Data");

        library = ScriptableObject.CreateInstance<NoteLibrary>();
        library.Notes = new NoteLibrary.Note[NoteLibrary.NoteCount];

        NoteLibrary.Place[] worlds =
        {
            NoteLibrary.Place.Fire, NoteLibrary.Place.Earth, NoteLibrary.Place.Air, NoteLibrary.Place.Water
        };
        int next = 0;

        for (int i = 0; i < NoteLibrary.NoteCount; i++)
        {
            int number = i + 1;
            bool inHub = number == 5 || number == 12 || number == 19 || number == 26;

            library.Notes[i] = new NoteLibrary.Note
            {
                Title = "PLACEHOLDER " + number.ToString("00"),
                HiddenIn = inHub ? NoteLibrary.Place.Hub : worlds[next++ % worlds.Length],
                Body = "Placeholder text for note " + number + ".\n\nWrite the real story here."
            };
        }

        AssetDatabase.CreateAsset(library, LibraryPath);
        AssetDatabase.SaveAssets();
        return library;
    }

    // ---------------- helpers ----------------
    internal static GameObject Full(string name, Transform parent, float margin)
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

    // a box placed from the centre of its parent
    internal static GameObject Box(string name, Transform parent, float x, float y, float width, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return go;
    }

    internal static TextMeshProUGUI NewText(string name, Transform parent, string content, float size,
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

    internal static Button NewButton(string name, Transform parent, string label, float x, float y, float width)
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