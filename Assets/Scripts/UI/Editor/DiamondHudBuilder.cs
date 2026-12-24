using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// EDITOR ONLY.  Elemento > UI > Build Diamond Counter
// Builds the diamond counter (3 small diamonds) under the Core Chip, in the LevelUI prefab.
// Every level gets it through LevelCore. It lists everything first and only works after you press Build.
// Safe to run again: it only deletes and rebuilds its own "DiamondCounter" object.
public static class DiamondHudBuilder
{
    private const string PrefabPath = "Assets/Prefabs/UI/LevelUI.prefab";
    private const string OutlinePath = "Assets/ART/UI/Neon/HUD_Diamond.png";
    private const string RootName = "DiamondCounter";
    private const string Title = "Build Diamond Counter";

    private const float SlotSize = 36f;         // the contour
    private const float FillSize = 13f;         // the full centre (a square turned by 45 degrees)
    private const float BelowChip = 90f;        // from the middle of the chip to the middle of the counter
    private const float BelowTimer = 124f;      // the same, when the speedrun timer is shown

    [MenuItem("Elemento/UI/Build Diamond Counter")]
    public static void Build()
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);

        if (contents == null)
        {
            EditorUtility.DisplayDialog(Title, "Can't open " + PrefabPath + ".", "OK");
            return;
        }

        try
        {
            BuildInside(contents);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static void BuildInside(GameObject contents)
    {
        CoreChipTriangle chip = FindHudChip(contents);
        Sprite outline = AssetDatabase.LoadAssetAtPath<Sprite>(OutlinePath);

        if (chip == null || outline == null)
        {
            EditorUtility.DisplayDialog(Title, chip == null
                ? "LevelHUD > Chip Core is empty in LevelUI. Run Elemento > UI > Build Core Chip first."
                : "Can't find the sprite " + OutlinePath + ".", "OK");
            return;
        }

        RectTransform chipRect = (RectTransform)chip.transform;
        Transform parent = chipRect.parent;
        Transform existing = parent.Find(RootName);
        NeonTimer timer = contents.GetComponentInChildren<NeonTimer>(true);

        string list = "In " + PrefabPath + " (every level gets it through LevelCore):\n\n"
            + (existing != null ? "- DELETE the old " + RootName + " (values you changed on it are lost) and build it again\n" : "")
            + "- CREATE " + RootName + " under " + parent.name + ", just below the Core Chip, with its own Canvas and the DiamondHud script\n"
            + "- CREATE Slot0, Slot1, Slot2 inside it (each one: Outline + Fill)\n"
            + (timer != null ? "- LINK the speedrun timer (" + timer.name + "), so the counter moves below it when it is shown\n" : "")
            + "\nNothing else is moved or changed.\n"
            + "The prefab is saved at once (Ctrl+Z can't undo a prefab file: use git to go back).";

        if (!EditorUtility.DisplayDialog(Title, list, "Build", "Cancel"))
            return;

        if (existing != null)
            Object.DestroyImmediate(existing.gameObject);

        BuildCounter(parent, chipRect, timer, outline);

        PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath, out bool saved);

        if (saved) Debug.Log(Title + ": done, " + PrefabPath + " saved.");
        else Debug.LogWarning(Title + ": the prefab could not be saved.");
    }

    // the small chip of the HUD (the End Card has a big one too, so we ask the LevelHUD)
    private static CoreChipTriangle FindHudChip(GameObject contents)
    {
        LevelHUD hud = contents.GetComponentInChildren<LevelHUD>(true);
        return hud != null ? hud.ChipCore : null;
    }

    private static void BuildCounter(Transform parent, RectTransform chipRect, NeonTimer timer, Sprite outline)
    {
        RectTransform root = Node(RootName, parent, new Vector2(120f, SlotSize));
        root.anchorMin = chipRect.anchorMin;
        root.anchorMax = chipRect.anchorMax;
        root.SetSiblingIndex(chipRect.GetSiblingIndex() + 1);

        // its own Canvas: a pop does not redraw the rest of the HUD
        root.gameObject.AddComponent<Canvas>();
        CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        DiamondHud counter = root.gameObject.AddComponent<DiamondHud>();
        counter.Group = group;
        counter.SpeedrunTimer = timer;
        counter.Position = chipRect.anchoredPosition + new Vector2(0f, -BelowChip);
        counter.PositionWithTimer = chipRect.anchoredPosition + new Vector2(0f, -BelowTimer);
        root.anchoredPosition = counter.Position;

        for (int i = 0; i < 3; i++)
        {
            RectTransform slot = Node("Slot" + i, root, new Vector2(SlotSize, SlotSize));
            slot.anchoredPosition = new Vector2((i - 1) * counter.Spacing, 0f);

            Image fill = Picture("Fill", slot, FillSize, counter.LitColor);
            fill.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            Image contour = Picture("Outline", slot, SlotSize, counter.LitColor);
            contour.sprite = outline;

            counter.Slots[i] = slot;
            counter.Fills[i] = fill;
            counter.Outlines[i] = contour;
        }
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------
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

    private static Image Picture(string name, Transform parent, float size, Color color)
    {
        Image image = Node(name, parent, new Vector2(size, size)).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }
}
