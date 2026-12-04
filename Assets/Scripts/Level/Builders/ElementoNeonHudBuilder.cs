#if UNITY_EDITOR
using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

// EDITOR ONLY.  Elemento > UI > Build Neon HUD
// Draws the HUD sprites by code (Assets/Art/UI/Neon) and builds the star core, the power cross and the
// neon timer on the LevelHUD of the open scene. It lists everything and asks before doing it.
public static class ElementoNeonHudBuilder
{
    private const string Folder = "Assets/Art/UI/Neon";
    private const int Size = 128;

    [MenuItem("Elemento/UI/Build Neon HUD")]
    public static void Build()
    {
        LevelHUD hud = UnityEngine.Object.FindFirstObjectByType<LevelHUD>();

        if (hud == null)
        {
            EditorUtility.DisplayDialog("Neon HUD", "No LevelHUD in the open scene. Open a level scene.", "OK");
            return;
        }

        Transform parent = hud.TimerText != null ? hud.TimerText.transform.parent : hud.transform.Find("HUD");
        if (parent == null) parent = hud.transform;

        if (parent.Find("StarCore") != null || parent.Find("PowerCross") != null || parent.Find("NeonTimer") != null)
        {
            EditorUtility.DisplayDialog("Neon HUD", "The Neon HUD is already here. Delete StarCore, PowerCross and NeonTimer first to rebuild.", "OK");
            return;
        }

        bool ok = EditorUtility.DisplayDialog("Build Neon HUD",
            "This will:\n\n" +
            "- draw PNG sprites in " + Folder + "\n" +
            "- add StarCore (top left), NeonTimer (under it) and PowerCross (top right)\n" +
            "- add a TIMER button to the pause menu\n" +
            "- HIDE the old timer text and old pace stars\n" +
            "- move the Attempts text to the bottom right\n\n" +
            "The finish panel is not changed. Ctrl+Z undoes the scene changes (not the PNG files).",
            "Build", "Cancel");

        if (!ok) return;

        Directory.CreateDirectory(Folder);
        Undo.RecordObject(hud, "Neon HUD");

        BuildStarCore(parent);
        NeonTimer timer = BuildTimer(parent);
        BuildCross(parent);
        AddPauseButton(hud, timer);
        HideOldParts(hud);

        EditorUtility.SetDirty(hud);
        PrefabUtility.RecordPrefabInstancePropertyModifications(hud);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
        Debug.Log("Neon HUD built. If LevelUI is a prefab: select it, then Overrides > Apply All, and save the scene.");
    }

    // ------------------------------------------------------------------
    // PARTS
    // ------------------------------------------------------------------
    private static void BuildStarCore(Transform parent)
    {
        RectTransform root = Node("StarCore", parent, Vector2.zero, new Vector2(120f, 120f));
        Corner(root, new Vector2(0f, 1f), new Vector2(90f, -90f));
        NeonStarCore core = root.gameObject.AddComponent<NeonStarCore>();
        core.Group = Isolate(root);

        // the arc sprite ends at 12 o'clock (252 to 360 degrees, clockwise)
        Sprite arc = Draw("Arc", p => ArcDistance(p, 48f, 252f, 360f) - 3.5f);
        Sprite track = Draw("Track", p => ArcDistance(p, 48f, 252f, 360f) - 1f);
        core.Arcs = new Image[3];

        for (int i = 0; i < 3; i++)
        {
            Quaternion turn = Quaternion.Euler(0f, 0f, -(i * 120f + 114f));

            Image back = Picture("Track" + i, root, track, Vector2.zero, 120f, new Color(0.2f, 0.25f, 0.35f, 0.8f));
            back.rectTransform.localRotation = turn;

            Image image = Picture("Arc" + i, root, arc, Vector2.zero, 120f, core.GoldColor);
            image.rectTransform.localRotation = turn;
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Radial360;
            image.fillOrigin = (int)Image.Origin360.Top;
            image.fillClockwise = false;
            image.fillAmount = 0.3f;
            core.Arcs[i] = image;
        }

        Sprite ball = Draw("Ball", p => p.magnitude - 40f);
        Sprite ring = Draw("Ring", p => Mathf.Abs(p.magnitude - 38f) - 4f);
        core.Ball = Picture("Ball", root, ball, Vector2.zero, 60f, core.GoldColor);
        core.EmptyRing = Picture("EmptyRing", root, ring, Vector2.zero, 60f, core.EmptyColor);
        core.EmptyRing.enabled = false;

        Undo.RegisterCreatedObjectUndo(root.gameObject, "Neon HUD");
    }

    private static NeonTimer BuildTimer(Transform parent)
    {
        RectTransform root = Node("NeonTimer", parent, Vector2.zero, new Vector2(150f, 34f));
        Corner(root, new Vector2(0f, 1f), new Vector2(105f, -172f));
        NeonTimer timer = root.gameObject.AddComponent<NeonTimer>();
        timer.Group = Isolate(root);
        timer.Group.alpha = 0f;

        // segment positions inside one digit, in the order top, then clockwise, then middle
        Vector2[] at = { new Vector2(0, 14), new Vector2(8, 7), new Vector2(8, -7), new Vector2(0, -14),
                         new Vector2(-8, -7), new Vector2(-8, 7), new Vector2(0, 0) };
        float[] digitX = { -62f, -30f, -6f, 30f, 54f };

        Sprite tube = Draw("Segment", p => SegmentDistance(p, new Vector2(-42f, 0f), new Vector2(42f, 0f)) - 9f);
        timer.Segments = new Image[35];

        for (int d = 0; d < 5; d++)
        {
            for (int s = 0; s < 7; s++)
            {
                bool flat = s == 0 || s == 3 || s == 6;
                Image image = Picture("D" + d + "S" + s, root, tube, new Vector2(digitX[d], 0f) + at[s], 18f, timer.LitColor);
                if (!flat) image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                timer.Segments[d * 7 + s] = image;
            }
        }

        Sprite dot = Draw("Dot", p => p.magnitude - 22f);
        Picture("Colon1", root, dot, new Vector2(-46f, 6f), 10f, timer.LitColor);
        Picture("Colon2", root, dot, new Vector2(-46f, -6f), 10f, timer.LitColor);
        Picture("Point", root, dot, new Vector2(12f, -14f), 10f, timer.LitColor);

        Undo.RegisterCreatedObjectUndo(root.gameObject, "Neon HUD");
        return timer;
    }

    private static void BuildCross(Transform parent)
    {
        RectTransform root = Node("PowerCross", parent, Vector2.zero, new Vector2(130f, 130f));
        Corner(root, new Vector2(1f, 1f), new Vector2(-130f, -110f));
        NeonPowerCross cross = root.gameObject.AddComponent<NeonPowerCross>();
        cross.Group = Isolate(root);

        Sprite frame = Draw("Diamond", p => Mathf.Abs(Mathf.Abs(p.x) + Mathf.Abs(p.y) - 54f) * 0.707f - 3f);
        Sprite dot = Draw("Dot", p => p.magnitude - 22f);

        // each icon is a list of lines (pairs of points), in a 128 x 128 picture centred on 0
        Sprite water = Lines("IconWater", -22, 6, 0, 28, 0, 28, 22, 6, -22, -6, 0, -28, 0, -28, 22, -6);
        Sprite fire = Lines("IconFire", -24, 22, -2, 0, -2, 0, -24, -22, 2, 22, 24, 0, 24, 0, 2, -22);
        Sprite air = Lines("IconAir", -24, 0, 0, 22, 0, 22, 24, 0, -24, -24, 0, -2, 0, -2, 24, -24);
        Sprite earth = Lines("IconEarth", 0, 30, 0, -8, -16, 8, 0, -8, 0, -8, 16, 8, -26, -26, 26, -26);

        cross.Slots = new[]
        {
            NewSlot(root, PowerUpType.Water, new Vector2(0f, 40f), new Color(0.3f, 0.85f, 1f), frame, water, dot),
            NewSlot(root, PowerUpType.Fire, new Vector2(40f, 0f), new Color(1f, 0.45f, 0.1f), frame, fire, dot),
            NewSlot(root, PowerUpType.Air, new Vector2(0f, -40f), new Color(0.8f, 0.95f, 1f), frame, air, dot),
            NewSlot(root, PowerUpType.Earth, new Vector2(-40f, 0f), new Color(0.8f, 0.5f, 0.25f), frame, earth, dot),
        };

        Undo.RegisterCreatedObjectUndo(root.gameObject, "Neon HUD");
    }

    private static NeonPowerCross.Slot NewSlot(Transform parent, PowerUpType power, Vector2 position, Color color,
                                               Sprite frame, Sprite icon, Sprite dot)
    {
        NeonPowerCross.Slot slot = new NeonPowerCross.Slot { Power = power, Color = color };

        slot.Root = Node(power.ToString(), parent, position, new Vector2(48f, 48f));
        RectTransform diamond = Node("Diamond", slot.Root, Vector2.zero, new Vector2(48f, 48f));
        slot.Diamond = diamond.gameObject;
        slot.Frame = Picture("Frame", diamond, frame, Vector2.zero, 48f, color);
        slot.Icon = Picture("Icon", diamond, icon, Vector2.zero, 30f, color);
        slot.BonusDot = Picture("BonusDot", diamond, dot, new Vector2(18f, 18f), 24f, color);
        slot.BonusDot.enabled = false;
        slot.NotOwnedDot = Picture("NotOwned", slot.Root, dot, Vector2.zero, 16f, new Color(0.35f, 0.4f, 0.52f, 0.7f));
        slot.NotOwnedDot.enabled = false;

        // key names sit just outside the cross
        RectTransform label = Node("KeyLabel", slot.Root, position.normalized * 36f, new Vector2(90f, 20f));
        TextMeshProUGUI text = label.gameObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = 14f;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.color = color;
        text.enabled = false;
        slot.KeyLabel = text;

        return slot;
    }

    private static void AddPauseButton(LevelHUD hud, NeonTimer timer)
    {
        PauseMenu pause = hud.GetComponentInChildren<PauseMenu>(true);
        if (pause == null) pause = UnityEngine.Object.FindFirstObjectByType<PauseMenu>();

        if (pause == null || pause.ResumeButton == null)
        {
            Debug.LogWarning("Neon HUD: no PauseMenu with a Resume Button, so no TIMER button was added.");
            return;
        }

        // a copy of the Resume button, so it has the same style
        GameObject copy = UnityEngine.Object.Instantiate(pause.ResumeButton.gameObject, pause.ResumeButton.transform.parent);
        copy.name = "TimerButton";
        copy.transform.SetSiblingIndex(Mathf.Max(copy.transform.parent.childCount - 2, 0));

        Button button = copy.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();   // forget "Resume"
        UnityEventTools.AddPersistentListener(button.onClick, timer.Toggle);

        timer.ButtonLabel = copy.GetComponentInChildren<TMP_Text>(true);
        if (timer.ButtonLabel != null) timer.ButtonLabel.text = "TIMER: OFF";

        Undo.RegisterCreatedObjectUndo(copy, "Neon HUD");
    }

    private static void HideOldParts(LevelHUD hud)
    {
        if (hud.TimerText != null)
        {
            Hide(hud.TimerText.gameObject);
            hud.TimerText = null;
        }

        if (hud.PaceStarIcons != null)
        {
            foreach (Image star in hud.PaceStarIcons)
                if (star != null) Hide(star.gameObject);

            // empty list = LevelHUD stays quiet, NeonStarCore plays the "star lost" sound
            hud.PaceStarIcons = new Image[0];
        }

        if (hud.AttemptsText != null)
        {
            RectTransform rect = hud.AttemptsText.rectTransform;
            Undo.RecordObject(rect, "Neon HUD");
            Corner(rect, new Vector2(1f, 0f), new Vector2(-40f, 30f));
            rect.pivot = new Vector2(1f, 0f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
        }
    }

    private static void Hide(GameObject go)
    {
        Undo.RecordObject(go, "Neon HUD");
        go.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(go);
    }

    // ------------------------------------------------------------------
    // UI HELPERS
    // ------------------------------------------------------------------
    private static RectTransform Node(string name, Transform parent, Vector2 position, Vector2 size)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static void Corner(RectTransform rect, Vector2 anchor, Vector2 position)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.anchoredPosition = position;
    }

    // its own Canvas, so a moving HUD part does not redraw the rest of the UI
    private static CanvasGroup Isolate(RectTransform root)
    {
        root.gameObject.AddComponent<Canvas>();
        CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        return group;
    }

    private static Image Picture(string name, Transform parent, Sprite sprite, Vector2 position, float size, Color color)
    {
        Image image = Node(name, parent, position, new Vector2(size, size)).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    // ------------------------------------------------------------------
    // SPRITES DRAWN BY CODE: "distance" is how far a pixel is outside the shape (0 or less = inside)
    // ------------------------------------------------------------------
    private static Sprite Draw(string name, Func<Vector2, float> distance)
    {
        string path = Folder + "/HUD_" + name + ".png";
        Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);

        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float d = distance(new Vector2(x + 0.5f - Size * 0.5f, y + 0.5f - Size * 0.5f));

                // sharp edge + a soft neon glow around it
                float solid = Mathf.Clamp01(0.5f - d);
                float glow = 0.4f * Mathf.Exp(-Mathf.Max(d, 0f) / 4f);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Max(solid, glow < 0.03f ? 0f : glow)));
            }
        }

        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;

        // Full Rect keeps rotation and radial fill exact
        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // every 4 numbers = one line: x1, y1, x2, y2
    private static Sprite Lines(string name, params float[] v)
    {
        return Draw(name, p =>
        {
            float best = float.MaxValue;
            for (int i = 0; i + 3 < v.Length; i += 4)
                best = Mathf.Min(best, SegmentDistance(p, new Vector2(v[i], v[i + 1]), new Vector2(v[i + 2], v[i + 3])));
            return best - 5f;
        });
    }

    private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
        return Vector2.Distance(p, a + (b - a) * t);
    }

    // distance to an arc, angles in degrees clockwise from 12 o'clock
    private static float ArcDistance(Vector2 p, float radius, float from, float to)
    {
        float angle = Mathf.Repeat(Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg, 360f);

        if (angle >= from && angle <= to)
            return Mathf.Abs(p.magnitude - radius);

        return Mathf.Min(Vector2.Distance(p, OnCircle(radius, from)), Vector2.Distance(p, OnCircle(radius, to)));
    }

    private static Vector2 OnCircle(float radius, float degrees)
    {
        float a = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * radius;
    }
}
#endif
