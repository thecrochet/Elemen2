using UnityEditor;
using UnityEngine;

// Elemento > UI > Build Help Items
// Says what it creates and asks first. Run it again to rebuild: it only touches its own objects.
public static class HelpItemsBuilder
{
    private const string UiPath = "Assets/Prefabs/UI/LevelUI.prefab";
    private const string StartPath = "Assets/Prefabs/Level/Flow/StartPortal.prefab";
    private const string PlantedPath = "Assets/Prefabs/Level/Flow/HelpCheckpoint.prefab";
    private const string ShellPath = "Assets/Prefabs/Level/Flow/HelpShell.prefab";
    private const string RootName = "HelpItems";

    [MenuItem("Elemento/UI/Build Help Items")]
    private static void Build()
    {
        GameObject ui = AssetDatabase.LoadAssetAtPath<GameObject>(UiPath);
        GameObject start = AssetDatabase.LoadAssetAtPath<GameObject>(StartPath);
        Transform frame = start != null ? start.transform.Find("Frame") : null;
        Material line = ElementoMaterials.Find("M_Shape_Diamond", "Elemento/NeonShape");

        if (ui == null || frame == null)
        {
            EditorUtility.DisplayDialog("Help Items", "Nothing was changed.\n\nNot found:\n"
                + (ui == null ? UiPath + "\n" : "") + (frame == null ? StartPath + " (child \"Frame\")" : ""), "OK");
            return;
        }

        bool again = ui.transform.Find(RootName) != null;

        bool ok = EditorUtility.DisplayDialog("Help Items",
            "This will create or replace:\n\n" +
            "- " + PlantedPath + "\n   the planted checkpoint: a copy of the blue ring of the Start Portal, a bit smaller\n\n" +
            "- " + ShellPath + "\n   the half shell around the ball (2 lines)\n\n" +
            "- one object \"" + RootName + "\" inside " + UiPath + "\n   the logic and the cross in the lower left corner\n\n" +
            (again ? "It already exists: the values you changed on it will go back to the defaults.\n\n" : "") +
            "Every level gets it, because they all use that prefab. No scene is changed.",
            again ? "Rebuild" : "Create", "Cancel");

        if (!ok) return;

        GameObject planted = MakePlanted(frame.gameObject);
        GameObject shell = MakeShell(line);

        GameObject root = PrefabUtility.LoadPrefabContents(UiPath);
        try
        {
            AddToUi(root.transform, planted, shell);
            PrefabUtility.SaveAsPrefabAsset(root, UiPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[Help Items] Done. Open LevelUI.prefab > " + RootName + " to change the buttons, the times and the looks.");
    }

    private static GameObject MakePlanted(GameObject frame)
    {
        GameObject go = new GameObject("HelpCheckpoint");
        GameObject ring = Object.Instantiate(frame, go.transform);
        ring.name = "Frame";
        ring.transform.localPosition = frame.transform.localPosition * 0.8f;
        ring.transform.localRotation = frame.transform.localRotation;
        ring.transform.localScale = new Vector3(frame.transform.localScale.x * 0.8f, frame.transform.localScale.y * 0.8f, frame.transform.localScale.z);
        return Save(go, PlantedPath);
    }

    private static GameObject MakeShell(Material material)
    {
        GameObject go = new GameObject("HelpShell");
        MakeArc(go.transform, "Half", 90f, 270f, 0.13f, material);
        MakeArc(go.transform, "Thin", -80f, 80f, 0.03f, material);
        return Save(go, ShellPath);
    }

    private static void MakeArc(Transform parent, string name, float from, float to, float width, Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.widthMultiplier = width;
        line.numCapVertices = 4;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        if (material != null) line.sharedMaterial = material;

        const int points = 24;
        line.positionCount = points;

        for (int i = 0; i < points; i++)
        {
            float a = Mathf.Lerp(from, to, i / (points - 1f)) * Mathf.Deg2Rad;
            line.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.75f);
        }
    }

    private static GameObject Save(GameObject go, string path)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    private static void AddToUi(Transform ui, GameObject planted, GameObject shell)
    {
        Transform old = ui.Find(RootName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        // the mirror of the power cross: same distance to the corner, same scale
        RectTransform root = NewRect(RootName, ui, Vector2.zero, new Vector2(100f, 90f), new Vector2(130f, 130f));
        root.localScale = Vector3.one * 1.2f;

        // right after the HUD, so the fade and the end card stay on top
        Transform hud = ui.Find("HUD");
        if (hud != null) root.SetSiblingIndex(hud.GetSiblingIndex() + 1);

        root.gameObject.AddComponent<Canvas>();   // its own canvas: a change here never redraws the rest of the HUD
        CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;

        HelpItems items = root.gameObject.AddComponent<HelpItems>();
        items.PlantedPrefab = planted;
        items.ShellPrefab = shell;
        HelpItems.AddDefaults(items.CheckpointButton, "<Gamepad>/dpad/down", "<Keyboard>/1");
        HelpItems.AddDefaults(items.ShieldButton, "<Gamepad>/dpad/left", "<Keyboard>/2");
        HelpItems.AddDefaults(items.RebootButton, "<Gamepad>/dpad/right", "<Keyboard>/3");

        HelpItemsHud view = root.gameObject.AddComponent<HelpItemsHud>();
        view.Items = items;
        view.Group = group;
        view.Slots = new[]
        {
            NewSlot("Shield", HelpItem.Shield, root, new Vector2(-33f, 0f)),
            NewSlot("Checkpoint", HelpItem.Checkpoint, root, new Vector2(0f, -33f)),
            NewSlot("Reboot", HelpItem.Reboot, root, new Vector2(33f, 0f))
        };
    }

    private static HelpItemGraphic NewSlot(string name, HelpItem item, Transform parent, Vector2 place)
    {
        RectTransform rect = NewRect(name, parent, new Vector2(0.5f, 0.5f), place, new Vector2(80f, 80f));
        HelpItemGraphic graphic = rect.gameObject.AddComponent<HelpItemGraphic>();
        graphic.Item = item;
        graphic.raycastTarget = false;
        return graphic;
    }

    private static RectTransform NewRect(string name, Transform parent, Vector2 anchor, Vector2 place, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = place;
        rect.sizeDelta = size;
        return rect;
    }
}
