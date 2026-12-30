#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// EDITOR ONLY. GameObject > Elemento > UI > Menu Upgrade (Controls, Totals, Sectors)
// Adds to a Cabinet Menu that already exists:
//   - the CONTROLS page (neon gamepad with lines to the buttons) and its line in the main menu
//   - the Chips / Diamonds / Atoms counters, on the PRESS START screen and on the main page
//   - the line about the current level, the SECTORS page in the color of each world, the thin frame
// Run it INSIDE the ElementoMenu prefab (double-click it first), so the hub and every level get it.
// Asks first, and skips what is already there. It only deletes the first version of its own counters.
public static class ElementoMenuUpgradeBuilder
{
    private static readonly Color Neon = new Color(0.35f, 0.95f, 1f, 1f);

    private const string PlayerPrefab = "Assets/Prefabs/Player/Player.prefab";
    private const string InputAsset = "Assets/Settings/InputSystem_Player.inputactions";
    private const string Title = "Menu Upgrade";

    // nine lines have to fit between the title and the footer
    private const float MenuRowHeight = 48f;
    private const float MenuRowSpacing = 6f;

    [MenuItem("GameObject/Elemento/UI/Menu Upgrade (Controls, Totals, Sectors)", false, 64)]
    private static void Build(MenuCommand command)
    {
        if (command.context != null && command.context != Selection.activeObject) return;

        CabinetMenu menu = FindMenu();
        if (menu != null && ElementoCabinetMenuBuilder.Refuse(menu)) return;

        if (menu == null || PrefabUtility.IsPartOfPrefabInstance(menu))
        {
            EditorUtility.DisplayDialog(Title,
                "Open the menu's own prefab first: double-click Assets/Prefabs/UI/ElementoMenu, then run this again.\n\n" +
                "(In a scene or in LevelUI, only that one copy would change.)", "OK");
            return;
        }

        if (menu.MainPage == null || menu.BootPage == null || menu.ResumeButton == null)
        {
            EditorUtility.DisplayDialog(Title, "This Cabinet Menu has empty slots (Main Page, Boot Page or Resume Button).", "OK");
            return;
        }

        bool controls = menu.ControlsPage == null;
        bool slate = menu.SectorsPanel == null;
        bool atoms = !slate && SectorsNeedAtoms(menu);

        if (!controls && !slate && !atoms)
        {
            EditorUtility.DisplayDialog(Title,
                "This menu already has the Controls page, the counters and the Sectors page (with the atom marks).\n\nTo build one again, delete its " +
                "object and empty its slot on the CabinetMenu first (Controls Page / Sectors Panel).", "OK");
            return;
        }

        string message = "This will add to '" + menu.name + "':\n\n";

        if (atoms)
        {
            message +=
                "SECTORS page already built: NOTHING is deleted or duplicated. Only this is added:\n" +
                "- an 'Atom' mark (ProgressIconGraphic) in each of the " + CountMissingAtoms(menu) + " rows that has none, linked to Row > Atom\n" +
                "- on every row, only MOVED / RESIZED: the Name, Chips, Diamonds and Time parts (to make room for the atom)\n" +
                "- on every Name text: font size " + NameSize + " (same for all rows), no auto size, long names end with '...'\n";
            message += "\n";
        }

        if (controls)
            message +=
                "- ControlsPage: a gamepad drawn by code, 10 texts, 8 button letters and BACK\n" +
                "- ControlsButton: a CONTROLS line in the main menu\n" +
                "  (all the main menu lines go to " + MenuRowHeight + " high, spacing " + MenuRowSpacing + ", so 9 lines fit)\n";
        if (slate)
        {
            message +=
                "- TotalsBoot and TotalsMain: Chips / Diamonds / Atoms in a row\n" +
                "- LevelStrip: this level's Chips, Diamonds, best time and times to beat\n" +
                "- SectorsPanel: 20 level lines in the color of each world. CHIPS is renamed SECTORS\n" +
                "- SlateFrame: a thin frame around the screen\n" +
                "- the World assets in the Worlds list of the CabinetMenu\n\n" +
                "Switched off (not deleted): the old Info, Total and column texts.\n";
            if (HasOldTotals(menu)) message += "DELETED: the first version of TotalsBoot and TotalsMain, replaced by the new ones.\n";
        }

        message += "\nIt fills their slots on the CabinetMenu. Undo with Ctrl+Z.";

        if (!EditorUtility.DisplayDialog(Title + "?", message, "Create", "Cancel")) return;

        BuildInto(menu);
        Selection.activeGameObject = menu.gameObject;
    }

    // Also called by the Cabinet Menu builder for a brand new menu (no question: that one asked already)
    public static void BuildInto(CabinetMenu menu)
    {
        Undo.RegisterFullObjectHierarchyUndo(menu.gameObject, "Menu Upgrade");

        if (menu.ControlsPage == null) BuildControls(menu);

        if (menu.SectorsPanel == null) BuildSlate(menu);
        else if (SectorsNeedAtoms(menu)) AddAtoms(menu.SectorsPanel, menu);

        EditorUtility.SetDirty(menu);
        EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
    }

    // ------------------------------------------------------------------
    // CONTROLS
    // ------------------------------------------------------------------
    private static void BuildControls(CabinetMenu menu)
    {
        // ---- the line in the main menu, under SECTORS ----
        Transform list = menu.ResumeButton.transform.parent;

        if (menu.ControlsButton == null)
        {
            menu.ControlsButton = ElementoCabinetMenuBuilder.NewButton("ControlsButton", list, "CONTROLS", 0f, 0f, 760f);
            Track(menu.ControlsButton.gameObject);
            SetFont(menu.ControlsButton.GetComponentInChildren<TMP_Text>(true), menu);
            if (menu.CoresButton != null)
                menu.ControlsButton.transform.SetSiblingIndex(menu.CoresButton.transform.GetSiblingIndex() + 1);
        }

        VerticalLayoutGroup group = list.GetComponent<VerticalLayoutGroup>();
        if (group != null) group.spacing = MenuRowSpacing;

        foreach (Transform child in list)
        {
            RectTransform row = child as RectTransform;
            if (row != null) row.sizeDelta = new Vector2(row.sizeDelta.x, MenuRowHeight);
        }

        // ---- the page, next to the other pages (so the scanlines stay on top) ----
        GameObject page = ElementoCabinetMenuBuilder.Full("ControlsPage", menu.MainPage.transform.parent, 0f);
        Track(page);
        page.transform.SetSiblingIndex(menu.MainPage.transform.GetSiblingIndex() + 1);
        menu.ControlsPage = page;

        SetFont(ElementoCabinetMenuBuilder.NewText("ControlsTitle", page.transform, "CONTROLS", 52f, 0f, 390f, 1500f, 70f), menu);

        GameObject root = ElementoCabinetMenuBuilder.Box("ControlsPanel", page.transform, 0f, 30f, 1720f, 640f);
        ControlsPanel panel = root.AddComponent<ControlsPanel>();
        menu.ControlsPanel = panel;

        GameObject pad = ElementoCabinetMenuBuilder.Box("Gamepad", root.transform, 0f, 0f, 1720f, 640f);
        panel.Pad = pad.AddComponent<GamepadGraphic>();
        panel.Pad.color = Neon;
        panel.Pad.raycastTarget = false;

        // the letters on the buttons
        string[,] letters =
        {
            { "buttonSouth", "A" }, { "buttonEast", "B" }, { "buttonWest", "X" }, { "buttonNorth", "Y" },
            { "leftTrigger", "LT" }, { "rightTrigger", "RT" }, { "leftShoulder", "LB" }, { "rightShoulder", "RB" }
        };
        panel.Letters = new ControlsPanel.Letter[letters.GetLength(0)];

        for (int i = 0; i < panel.Letters.Length; i++)
        {
            GamepadGraphic.TryGetSpot(letters[i, 0], out GamepadGraphic.Spot spot);
            Vector2 place = spot.Position * panel.Pad.Zoom;
            TMP_Text letter = ElementoCabinetMenuBuilder.NewText("Letter_" + letters[i, 1], root.transform, letters[i, 1],
                                                                 22f, place.x, place.y, 60f, 40f);
            letter.fontStyle = FontStyles.Bold;
            SetFont(letter, menu);
            panel.Letters[i] = new ControlsPanel.Letter { Control = letters[i, 0], Text = letter };
        }

        // the texts: ControlsPanel places them when the page opens
        panel.Texts = new TMP_Text[10];
        for (int i = 0; i < panel.Texts.Length; i++)
        {
            TMP_Text text = ElementoCabinetMenuBuilder.NewText("Text" + (i + 1).ToString("00"), root.transform, "", 30f, 0f, 0f, 340f, 60f);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            SetFont(text, menu);
            text.gameObject.SetActive(false);
            panel.Texts[i] = text;
        }

        panel.Entries = MakeEntries();

        menu.ControlsBackButton = ElementoCabinetMenuBuilder.NewButton("ControlsBackButton", page.transform, "BACK", 0f, -370f, 360f);
        SetFont(menu.ControlsBackButton.GetComponentInChildren<TMP_Text>(true), menu);

        page.SetActive(false);
    }

    private static ControlsPanel.Entry[] MakeEntries()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        CC_ELEMENTO player = prefab != null ? prefab.GetComponentInChildren<CC_ELEMENTO>(true) : null;

        if (player == null)
            Debug.LogWarning("Menu Upgrade: " + PlayerPrefab + " not found. Fill the Action slots of ControlsPanel > Entries by hand.");

        InputActionReference jump = player != null ? player.JumpAction : null;
        InputActionReference glide = player != null && player.GlideAction != null ? player.GlideAction : jump;

        Color fire = new Color(1f, 0.45f, 0.1f);
        Color earth = new Color(0.8f, 0.5f, 0.25f);
        Color air = new Color(0.8f, 0.95f, 1f);
        Color water = new Color(0.3f, 0.85f, 1f);

        return new[]
        {
            Basic("MOVE", player != null ? player.MoveAction : null, "WASD / ARROWS"),
            Basic("JUMP", jump, ""),
            Basic("RUN (HOLD)", player != null ? player.RunAction : null, "SHIFT"),
            Basic("RESTART", FindAction("Restart"), ""),
            Basic("PAUSE", FindAction("PauseGame"), ""),
            OfPower("DOUBLE JUMP", jump, PowerUpType.Air, "PRESS AGAIN IN THE AIR", air),
            OfPower("GLIDE (HOLD)", glide, PowerUpType.Air, "", air),
            OfPower("DASH", player != null ? player.DashAction : null, PowerUpType.Fire, "", fire),
            OfPower("GROUND POUND", player != null ? player.GroundPoundAction : null, PowerUpType.Earth, "", earth),
            OfPower("GRAVITY FLIP", player != null ? player.GravityFlipAction : null, PowerUpType.Water, "", water)
        };
    }

    private static ControlsPanel.Entry Basic(string label, InputActionReference action, string small)
    {
        return new ControlsPanel.Entry { Label = label, Action = action, SmallText = small };
    }

    private static ControlsPanel.Entry OfPower(string label, InputActionReference action, PowerUpType power, string small, Color accent)
    {
        return new ControlsPanel.Entry
        {
            Label = label,
            Action = action,
            SmallText = small,
            NeedsPower = true,
            Power = power,
            Accent = accent
        };
    }

    // Restart and Pause are not on the player: they are read from the Gameplay map of the input asset
    private static InputActionReference FindAction(string actionName)
    {
        InputActionReference found = null;

        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(InputAsset))
        {
            InputActionReference reference = asset as InputActionReference;
            if (reference == null || reference.action == null || reference.action.actionMap == null) continue;
            if (reference.action.name != actionName || reference.action.actionMap.name != "Gameplay") continue;

            // Unity keeps an old hidden copy of each reference: prefer the visible one
            if ((reference.hideFlags & HideFlags.HideInHierarchy) == 0) return reference;
            found = reference;
        }

        if (found == null)
            Debug.LogWarning("Menu Upgrade: action Gameplay/" + actionName + " not found in " + InputAsset + ". Fill it by hand in ControlsPanel > Entries.");

        return found;
    }

    // ------------------------------------------------------------------
    // THE SLATE: counters, level line, SECTORS page, frame
    // ------------------------------------------------------------------
    private static bool HasOldTotals(CabinetMenu menu)
    {
        if (menu.Totals == null) return false;
        foreach (MenuTotals old in menu.Totals)
            if (old != null) return true;
        return false;
    }

    private static void BuildSlate(CabinetMenu menu)
    {
        if (menu.Totals != null)
            foreach (MenuTotals old in menu.Totals)
                if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        menu.Totals = new[]
        {
            BuildTotals("TotalsBoot", menu.BootPage.transform, -320f, menu),
            BuildTotals("TotalsMain", menu.MainPage.transform, 316f, menu)
        };

        if (menu.HeaderText != null) menu.HeaderText.rectTransform.anchoredPosition = new Vector2(0f, 405f);
        if (menu.InfoText != null) menu.InfoText.gameObject.SetActive(false);

        BuildLevelStrip(menu);
        if (menu.CoresPage != null) BuildSectors(menu);
        BuildFrame(menu);
        LinkWorlds(menu);

        TMP_Text label = menu.CoresButton != null ? menu.CoresButton.GetComponentInChildren<TMP_Text>(true) : null;
        if (label != null) label.text = "SECTORS";
    }

    private static MenuTotals BuildTotals(string name, Transform page, float y, CabinetMenu menu)
    {
        GameObject root = ElementoCabinetMenuBuilder.Box(name, page, 0f, y, 1100f, 90f);
        Track(root);
        Transform parent = root.transform;
        MenuTotals totals = root.AddComponent<MenuTotals>();
        List<Graphic> tinted = new List<Graphic>();

        // chips | diamonds | atoms
        tinted.Add(Chip(parent, -445f, 0f, 38f));
        totals.ChipsText = Label("ChipsText", parent, "0 / 0", 44f, -270f, 0f, 250f, TextAlignmentOptions.Left, menu);

        tinted.Add(Diamonds(parent, "DiamondIcon", -85f, 0f, 1, 38f, 38f));
        totals.DiamondsText = Label("DiamondsText", parent, "0 / 0", 44f, 80f, 0f, 250f, TextAlignmentOptions.Left, menu);
        totals.ToSpendText = Label("ToSpendText", parent, "0 TO SPEND", 20f, 80f, -36f, 250f, TextAlignmentOptions.Left, menu);

        AtomGraphic atom = ElementoCabinetMenuBuilder.Box("AtomIcon", parent, 285f, 0f, 78f, 78f).AddComponent<AtomGraphic>();
        atom.MissingAlpha = 0.3f;
        atom.color = Neon;
        atom.raycastTarget = false;
        tinted.Add(atom);
        totals.Atom = atom;
        totals.FilesText = Label("AtomsText", parent, "0 / 30", 44f, 465f, 0f, 250f, TextAlignmentOptions.Left, menu);

        tinted.Add(Line(parent, -145f, 0f, 2f, 64f, 0.25f));
        tinted.Add(Line(parent, 215f, 0f, 2f, 64f, 0.25f));

        totals.Tinted = tinted.ToArray();
        return totals;
    }

    private static void BuildLevelStrip(CabinetMenu menu)
    {
        GameObject root = ElementoCabinetMenuBuilder.Box("LevelStrip", menu.MainPage.transform, 0f, 226f, 1100f, 50f);
        Track(root);
        Transform parent = root.transform;
        LevelStrip strip = root.AddComponent<LevelStrip>();
        menu.LevelStrip = strip;

        strip.Chips = Marks(parent, "Chips", SectorMarks.MarkShape.Chip, -495f, 0f, 18f, 26f);
        strip.Diamonds = Marks(parent, "Diamonds", SectorMarks.MarkShape.Diamond, -385f, 0f, 21f, 28f);
        strip.BestText = Label("BestText", parent, "BEST", 28f, -205f, 0f, 240f, TextAlignmentOptions.Left, menu);

        GameObject targets = ElementoCabinetMenuBuilder.Box("Targets", parent, 0f, 0f, 1100f, 50f);
        strip.TargetsRoot = targets;
        strip.TargetTexts = new TMP_Text[3];

        for (int i = 0; i < 3; i++)
        {
            float x = 10f + i * 205f;
            Marks(targets.transform, "Target" + (3 - i), SectorMarks.MarkShape.Chip, x, 0f, 13f, 18f);
            strip.TargetTexts[i] = Label("Target" + (3 - i) + "Text", targets.transform, "0:00.00", 26f, x + 95f, 0f, 130f,
                                         TextAlignmentOptions.Left, menu);
        }
    }

    private static void BuildSectors(CabinetMenu menu)
    {
        Transform page = menu.CoresPage.transform;

        // the old texts stay in the prefab, switched off
        if (menu.TotalText != null) menu.TotalText.gameObject.SetActive(false);
        if (menu.LeftColumnText != null) menu.LeftColumnText.gameObject.SetActive(false);
        if (menu.RightColumnText != null) menu.RightColumnText.gameObject.SetActive(false);

        GameObject root = ElementoCabinetMenuBuilder.Box("SectorsPanel", page, 0f, 0f, 1720f, 900f);
        Track(root);
        Transform parent = root.transform;
        SectorsPanel panel = root.AddComponent<SectorsPanel>();
        menu.SectorsPanel = panel;
        List<Graphic> tinted = new List<Graphic>();

        panel.TitleText = menu.WorldTitleText;
        if (panel.TitleText != null) panel.TitleText.rectTransform.anchoredPosition = new Vector2(0f, 405f);

        // this world's Chips and Diamonds
        tinted.Add(Chip(parent, -240f, 335f, 30f));
        panel.ChipsText = Label("ChipsText", parent, "0 / 0", 38f, -95f, 335f, 220f, TextAlignmentOptions.Left, menu);
        tinted.Add(Line(parent, 0f, 335f, 2f, 48f, 0.25f));
        tinted.Add(Diamonds(parent, "DiamondIcon", 60f, 335f, 1, 32f, 32f));
        panel.DiamondsText = Label("DiamondsText", parent, "0 / 0", 38f, 205f, 335f, 220f, TextAlignmentOptions.Left, menu);
        tinted.Add(Line(parent, 0f, 290f, 1590f, 2f, 0.35f));

        panel.EmptyText = Label("EmptyText", parent, "", 40f, 0f, 0f, 900f, TextAlignmentOptions.Center, menu);

        GameObject left = ElementoCabinetMenuBuilder.Box("LeftColumn", parent, -panel.ColumnX, 0f, 760f, 560f);
        GameObject right = ElementoCabinetMenuBuilder.Box("RightColumn", parent, panel.ColumnX, 0f, 760f, 560f);
        panel.LeftColumn = left.GetComponent<RectTransform>();
        panel.Rows = new SectorsPanel.Row[20];

        for (int i = 0; i < panel.Rows.Length; i++)
        {
            Transform column = i < 10 ? left.transform : right.transform;
            GameObject box = ElementoCabinetMenuBuilder.Box("Row" + (i + 1).ToString("00"), column, 0f, 254f - i % 10 * 56f, 760f, 54f);

            panel.Rows[i] = new SectorsPanel.Row
            {
                Root = box,
                Name = Label("Name", box.transform, "00_LEVEL", NameSize, NameX, 0f, NameWidth, TextAlignmentOptions.Left, menu),
                Chips = Marks(box.transform, "Chips", SectorMarks.MarkShape.Chip, ChipsX, 0f, 20f, 31f),
                Diamonds = Marks(box.transform, "Diamonds", SectorMarks.MarkShape.Diamond, DiamondsX, 0f, 24f, 33f),
                Atom = NewAtom(box.transform),
                Time = Label("Time", box.transform, "0:00.00", 32f, TimeX, 0f, TimeWidth, TextAlignmentOptions.Right, menu),
                Line = Line(box.transform, 0f, -27f, 744f, 1f, 0.15f)
            };

            FixName(panel.Rows[i].Name);
        }

        panel.Tinted = tinted.ToArray();
    }

    // ---- SECTORS row layout (row = 760 wide, centre 0). One text size for every level name. ----
    private const float NameSize = 24f;
    private const float NameX = -215f, NameWidth = 330f;   // -380 .. -50
    private const float ChipsX = 0f, DiamondsX = 105f;
    private const float AtomX = 195f, AtomSize = 28f;
    private const float TimeX = 305f, TimeWidth = 150f;    // 230 .. 380

    private static ProgressIconGraphic NewAtom(Transform row)
    {
        ProgressIconGraphic atom = ElementoCabinetMenuBuilder.Box("Atom", row, AtomX, 0f, AtomSize, AtomSize).AddComponent<ProgressIconGraphic>();
        atom.color = Neon;
        atom.raycastTarget = false;
        return atom;
    }

    // same size for all names: no auto size, a longer name ends with "..."
    private static void FixName(TMP_Text name)
    {
        if (name == null) return;
        name.fontSize = NameSize;
        name.enableAutoSizing = false;
        name.textWrappingMode = TextWrappingModes.NoWrap;
        name.overflowMode = TextOverflowModes.Ellipsis;
    }

    private static void Place(Component part, float x, float width)
    {
        if (part == null) return;
        RectTransform rect = part.transform as RectTransform;
        rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
        if (width > 0f) rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
    }

    private static bool SectorsNeedAtoms(CabinetMenu menu)
    {
        return CountMissingAtoms(menu) > 0;
    }

    private static int CountMissingAtoms(CabinetMenu menu)
    {
        int missing = 0;
        SectorsPanel panel = menu.SectorsPanel;
        if (panel == null || panel.Rows == null) return 0;

        foreach (SectorsPanel.Row row in panel.Rows)
            if (row != null && row.Root != null && row.Atom == null) missing++;
        return missing;
    }

    // The page is already built: add only the atom marks, and move / resize the parts of each row.
    // Nothing is deleted, nothing is created twice (a row that has an Atom is left alone).
    private static void AddAtoms(SectorsPanel panel, CabinetMenu menu)
    {
        foreach (SectorsPanel.Row row in panel.Rows)
        {
            if (row == null || row.Root == null) continue;

            if (row.Atom == null)
            {
                // a leftover "Atom" object that is not linked: link it, do not make a second one
                Transform old = row.Root.transform.Find("Atom");
                ProgressIconGraphic found = old != null ? old.GetComponent<ProgressIconGraphic>() : null;

                if (found != null) row.Atom = found;
                else
                {
                    row.Atom = NewAtom(row.Root.transform);
                    Track(row.Atom.gameObject);
                }
            }

            FixName(row.Name);
            Place(row.Name, NameX, NameWidth);
            Place(row.Chips, ChipsX, 0f);
            Place(row.Diamonds, DiamondsX, 0f);
            Place(row.Atom, AtomX, 0f);
            Place(row.Time, TimeX, TimeWidth);
        }
    }

    // a thin line around the screen, brighter in the corners. It follows the screen's size.
    private static void BuildFrame(CabinetMenu menu)
    {
        Transform screen = menu.MainPage.transform.parent;
        GameObject root = ElementoCabinetMenuBuilder.Full("SlateFrame", screen, 0f);
        Track(root);
        root.transform.SetSiblingIndex(0);   // behind every page

        List<Graphic> lines = new List<Graphic>();
        const float Inset = 10f;

        for (int side = -1; side <= 1; side += 2)
        {
            float edge = side < 0 ? 0f : 1f;

            Image level = Line(root.transform, 0f, 0f, 0f, 0f, 0.35f);
            Stretch(level, new Vector2(0f, edge), new Vector2(1f, edge), new Vector2(0f, -side * Inset), new Vector2(-Inset * 2f, 2f));
            lines.Add(level);

            Image upright = Line(root.transform, 0f, 0f, 0f, 0f, 0.35f);
            Stretch(upright, new Vector2(edge, 0f), new Vector2(edge, 1f), new Vector2(-side * Inset, 0f), new Vector2(2f, -Inset * 2f));
            lines.Add(upright);

            for (int up = -1; up <= 1; up += 2)
            {
                Vector2 corner = new Vector2(edge, up < 0 ? 0f : 1f);

                Image across = Line(root.transform, 0f, 0f, 0f, 0f, 1f);
                Stretch(across, corner, corner, new Vector2(-side * (Inset + 24f), -up * Inset), new Vector2(50f, 4f));
                lines.Add(across);

                Image down = Line(root.transform, 0f, 0f, 0f, 0f, 1f);
                Stretch(down, corner, corner, new Vector2(-side * Inset, -up * (Inset + 24f)), new Vector2(4f, 50f));
                lines.Add(down);
            }
        }

        menu.SlateFrame = lines.ToArray();
    }

    private static void Stretch(Image image, Vector2 min, Vector2 max, Vector2 position, Vector2 size)
    {
        RectTransform rect = image.rectTransform;
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    // each world of the menu gets its asset (found by the scene prefix: W1_L, W2_L...)
    private static void LinkWorlds(CabinetMenu menu)
    {
        if (menu.Worlds == null) return;

        foreach (string guid in AssetDatabase.FindAssets("t:WorldData"))
        {
            WorldData data = AssetDatabase.LoadAssetAtPath<WorldData>(AssetDatabase.GUIDToAssetPath(guid));
            if (data == null) continue;

            foreach (CabinetMenu.World world in menu.Worlds)
                if (world != null && world.Data == null && world.ScenePrefix == data.ScenePrefix) world.Data = data;
        }

        foreach (CabinetMenu.World world in menu.Worlds)
            if (world != null && world.Data == null)
                Debug.LogWarning("Menu Upgrade: no World asset uses the prefix " + world.ScenePrefix + ". Fill Data by hand in CabinetMenu > Worlds.");
    }

    // ---------------- small parts ----------------
    private static CoreChipGraphic Chip(Transform parent, float x, float y, float size)
    {
        CoreChipGraphic chip = ElementoCabinetMenuBuilder.Box("ChipIcon", parent, x, y, size * 1.5f, size * 1.5f).AddComponent<CoreChipGraphic>();
        chip.Shape = CoreChipGraphic.ChipShape.Chip;
        chip.BodySize = size;
        chip.PinLength = size * 0.18f;
        chip.PinWidth = 3f;
        chip.OutlineWidth = 2.5f;
        chip.color = Neon;
        chip.raycastTarget = false;
        return chip;
    }

    private static SectorMarks Diamonds(Transform parent, string name, float x, float y, int count, float size, float spacing)
    {
        SectorMarks marks = Marks(parent, name, SectorMarks.MarkShape.Diamond, x, y, size, spacing);
        marks.Count = count;
        marks.Filled = count;
        return marks;
    }

    private static SectorMarks Marks(Transform parent, string name, SectorMarks.MarkShape shape, float x, float y, float size, float spacing)
    {
        SectorMarks marks = ElementoCabinetMenuBuilder.Box(name, parent, x, y, spacing * 3f, size * 1.2f).AddComponent<SectorMarks>();
        marks.Shape = shape;
        marks.Size = size;
        marks.Spacing = spacing;
        marks.color = Neon;
        marks.raycastTarget = false;
        return marks;
    }

    private static TMP_Text Label(string name, Transform parent, string words, float size, float x, float y, float width,
                                  TextAlignmentOptions alignment, CabinetMenu menu)
    {
        TMP_Text text = ElementoCabinetMenuBuilder.NewText(name, parent, words, size, x, y, width, size * 1.3f);
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        SetFont(text, menu);
        return text;
    }

    // ---------------- helpers ----------------
    private static Image Line(Transform parent, float x, float y, float width, float height, float alpha)
    {
        Image image = ElementoCabinetMenuBuilder.Box("Line", parent, x, y, width, height).AddComponent<Image>();
        image.color = new Color(Neon.r, Neon.g, Neon.b, alpha);
        image.raycastTarget = false;
        return image;
    }

    private static void SetFont(TMP_Text text, CabinetMenu menu)
    {
        if (text != null && menu.Font != null) text.font = menu.Font;
    }

    private static void Track(GameObject go)
    {
        Undo.RegisterCreatedObjectUndo(go, "Menu Upgrade");
    }

    private static CabinetMenu FindMenu()
    {
        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null) return stage.prefabContentsRoot.GetComponentInChildren<CabinetMenu>(true);

        if (Selection.activeGameObject != null)
        {
            CabinetMenu selected = Selection.activeGameObject.GetComponentInParent<CabinetMenu>(true);
            if (selected != null) return selected;
        }

        return Object.FindFirstObjectByType<CabinetMenu>(FindObjectsInactive.Include);
    }
}
#endif