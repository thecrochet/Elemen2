using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// EDITOR ONLY.  Elemento > UI > Build Core Chip
// Builds the Core Chip triangle (3 PC chips, circuit traces, ring) in the LevelUI prefab, where the old
// golden StarCore is, and links it to the LevelHUD and the Time Orb HUD FX. Every level gets it through LevelCore.
// It lists everything first and only works after you press Build.
// Safe to run again: it only deletes and rebuilds its own "CoreChip" object.
public static class CoreChipBuilder
{
    private const string PrefabPath = "Assets/Prefabs/UI/LevelUI.prefab";
    private const string RootName = "CoreChip";
    private const float IconSize = 132f;

    private static readonly string[] ChipNames = { "Chip0_BottomLeft", "Chip1_BottomRight", "Chip2_Top" };
    private static readonly string[] TraceNames = { "Bottom", "Right", "Left" };

    [MenuItem("Elemento/UI/Build Core Chip")]
    public static void Build()
    {
        Run(true);
    }

    // For the agent tools only, AFTER the user has read the same list in the chat and said OK
    // (a dialog would block the command line). The menu above always asks.
    public static void BuildAfterUserOk()
    {
        Run(false);
    }

    private static void Run(bool ask)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);

        if (contents == null)
        {
            EditorUtility.DisplayDialog("Build Core Chip", "Can't open " + PrefabPath + ".", "OK");
            return;
        }

        try
        {
            BuildInside(contents, ask);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static void BuildInside(GameObject contents, bool ask)
    {
        LevelHUD hud = contents.GetComponentInChildren<LevelHUD>(true);
        NeonStarCore oldCore = contents.GetComponentInChildren<NeonStarCore>(true);
        TimeBonusHud bonus = contents.GetComponentInChildren<TimeBonusHud>(true);

        if (hud == null || oldCore == null)
        {
            const string missing = "LevelUI needs a LevelHUD and the old StarCore (NeonStarCore) to know where the chip goes. One is missing.";
            if (ask) EditorUtility.DisplayDialog("Build Core Chip", missing, "OK");
            else Debug.LogWarning("Build Core Chip: " + missing);
            return;
        }

        RectTransform oldRect = (RectTransform)oldCore.transform;
        Transform parent = oldRect.parent;
        Transform existing = parent.Find(RootName);
        int paceIcons = hud.PaceStarIcons != null ? hud.PaceStarIcons.Length : 0;

        // ---- the list of changes, shown before anything happens ----
        StringBuilder list = new StringBuilder();
        list.Append("In ").Append(PrefabPath).Append(" (every level gets it through LevelCore):\n\n");
        if (existing != null) list.Append("- DELETE the old ").Append(RootName).Append(" object (built by this tool) and build it again\n");
        list.Append("- CREATE ").Append(RootName).Append(" under ").Append(parent.name)
            .Append(", same corner and place as StarCore (").Append(IconSize).Append(" px), with its own Canvas:\n")
            .Append("    Body > Ticks, ArcTrack0-2, Arc0-2, TraceBase/TraceLit (Bottom, Right, Left),\n")
            .Append("    Chip0_BottomLeft, Chip1_BottomRight, Chip2_Top (Glow, Dead, Lit), Spark0-2\n")
            .Append("- SET LevelHUD.ChipCore = ").Append(RootName).Append('\n');
        if (bonus != null) list.Append("- SET TimeBonusHud.ChipCore = ").Append(RootName).Append(" (on ").Append(bonus.name).Append(")\n");
        if (paceIcons > 0) list.Append("- HIDE the ").Append(paceIcons).Append(" old pace star icons and empty LevelHUD.PaceStarIcons\n");
        list.Append("- DEACTIVATE StarCore (kept, not deleted; NeonStarCore.cs is no longer used by the HUD)\n\n")
            .Append("The prefab is saved at once (Ctrl+Z can't undo a prefab file: use git to go back).");

        if (ask && !EditorUtility.DisplayDialog("Build Core Chip", list.ToString(), "Build", "Cancel"))
            return;

        if (!ask) Debug.Log("Build Core Chip (confirmed by the user in the chat):\n" + list);

        if (existing != null)
            Object.DestroyImmediate(existing.gameObject);

        CoreChipTriangle chip = BuildChip(parent, oldRect);

        hud.ChipCore = chip;
        if (bonus != null) bonus.ChipCore = chip;

        if (paceIcons > 0)
        {
            foreach (Image icon in hud.PaceStarIcons)
                if (icon != null) icon.gameObject.SetActive(false);

            hud.PaceStarIcons = new Image[0];
        }

        oldCore.gameObject.SetActive(false);

        PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath, out bool saved);

        if (saved) Debug.Log("Build Core Chip: done, " + PrefabPath + " saved. StarCore is off; NeonStarCore.cs can be deleted later.");
        else Debug.LogWarning("Build Core Chip: the prefab could not be saved.");
    }

    // ------------------------------------------------------------------
    // THE ICON
    // ------------------------------------------------------------------
    private static CoreChipTriangle BuildChip(Transform parent, RectTransform oldRect)
    {
        RectTransform root = Node(RootName, parent, IconSize);
        root.anchorMin = oldRect.anchorMin;
        root.anchorMax = oldRect.anchorMax;
        root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = oldRect.anchoredPosition;
        root.SetSiblingIndex(oldRect.GetSiblingIndex() + 1);

        // its own Canvas: the draining ring does not redraw the rest of the HUD
        root.gameObject.AddComponent<Canvas>();
        CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        CoreChipTriangle chip = root.gameObject.AddComponent<CoreChipTriangle>();
        chip.Group = group;

        RectTransform body = Node("Body", root, IconSize);
        chip.Body = body;

        // ring first (drawn at the back)
        chip.Ticks = Part("Ticks", body, IconSize, CoreChipGraphic.ChipShape.Ticks);
        chip.Ticks.TickCount = 48;
        chip.Ticks.TickLength = 3f;
        chip.Ticks.TickWidth = 1.2f;

        for (int i = 0; i < 3; i++)
            chip.ArcTracks[i] = Part("ArcTrack" + i, body, IconSize, CoreChipGraphic.ChipShape.Arc);

        for (int i = 0; i < 3; i++)
            chip.Arcs[i] = Part("Arc" + i, body, IconSize, CoreChipGraphic.ChipShape.Arc);

        // traces under the chips
        for (int i = 0; i < 3; i++)
        {
            CoreChipGraphic under = Part("TraceBase_" + TraceNames[i], body, IconSize, CoreChipGraphic.ChipShape.Trace);
            under.LineWidth = 1.2f;
            under.PadSize = 2.5f;
            chip.TraceBase[i] = under;
        }

        for (int i = 0; i < 3; i++)
        {
            CoreChipGraphic lit = Part("TraceLit_" + TraceNames[i], body, IconSize, CoreChipGraphic.ChipShape.Trace);
            lit.LineWidth = 1.6f;
            lit.PadSize = 3f;
            chip.TraceLit[i] = lit;
        }

        // the 3 chips: glow, dead look, lit look (the lit one fades in over the dead one)
        for (int i = 0; i < 3; i++)
        {
            RectTransform node = Node(ChipNames[i], body, 40f);
            chip.Chips[i] = node;

            CoreChipGraphic glow = Part("Glow", node, 48f, CoreChipGraphic.ChipShape.Glow);
            glow.GlowCore = 0.15f;
            chip.ChipGlows[i] = glow;

            CoreChipGraphic dead = Part("Dead", node, 32f, CoreChipGraphic.ChipShape.Chip);
            dead.FillShade = 0.25f;
            dead.DieSize = 0f;
            dead.OutlineWidth = 1f;
            dead.PinWidth = 1.6f;
            chip.ChipDead[i] = dead;

            CoreChipGraphic lit = Part("Lit", node, 32f, CoreChipGraphic.ChipShape.Chip);
            lit.FillShade = 0.4f;
            lit.DieSize = 0.45f;
            lit.OutlineWidth = 1.5f;
            lit.PinWidth = 2f;
            chip.ChipLit[i] = lit;
        }

        // sparks on top of everything
        for (int i = 0; i < 3; i++)
        {
            CoreChipGraphic spark = Part("Spark" + i, body, 16f, CoreChipGraphic.ChipShape.Glow);
            spark.GlowCore = 0.3f;
            chip.Sparks[i] = spark;
        }

        // place every part and show the 3-Core look (the colors are set again when the game runs)
        chip.ApplyLayout();
        chip.SetCores(3, false);
        chip.RefreshColors();
        return chip;
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------
    private static RectTransform Node(string name, Transform parent, float size)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(size, size);
        return rect;
    }

    private static CoreChipGraphic Part(string name, Transform parent, float size, CoreChipGraphic.ChipShape shape)
    {
        RectTransform rect = Node(name, parent, size);
        if (rect.GetComponent<CanvasRenderer>() == null) rect.gameObject.AddComponent<CanvasRenderer>();
        CoreChipGraphic graphic = rect.gameObject.AddComponent<CoreChipGraphic>();
        graphic.Shape = shape;
        graphic.raycastTarget = false;
        return graphic;
    }
}
