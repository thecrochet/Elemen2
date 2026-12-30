#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// EDITOR ONLY. GameObject > Elemento > UI > Powers Panel
// Adds the new POWERS page (live 3D ball on the left, list on the right) to a Cabinet Menu that already exists.
// Best used inside the ElementoMenu prefab (double-click it first), so every level gets it.
// Asks first. It never deletes anything: the old PowersText is only switched off.
public static class ElementoPowersPanelBuilder
{
    private static readonly Color Neon = new Color(0.35f, 0.95f, 1f, 1f);

    private const string PlayerPrefab = "Assets/Prefabs/Player/Player.prefab";
    private const string AmbientFolder = "Assets/Prefabs/VFX/Player/World/";
    private const string MoveFolder = "Assets/Prefabs/VFX/Player/";

    // what each power looks like on the stage: ambient VFX, move burst, color
    private struct Recipe
    {
        public PowerUpType Power;
        public string Ambient;
        public string Move;
        public Color Tint;
    }

    private static readonly Recipe[] Recipes =
    {
        new Recipe { Power = PowerUpType.None,   Ambient = "FX_AmbientSpark",  Move = "FX_WallJump",           Tint = new Color(1f, 0.85f, 0.3f) },
        new Recipe { Power = PowerUpType.Fire,   Ambient = "FX_AmbientFire",   Move = "FX_DashStart",          Tint = new Color(1f, 0.45f, 0.1f) },
        new Recipe { Power = PowerUpType.Earth,  Ambient = "FX_AmbientEarth",  Move = "FX_GroundPoundImpact",  Tint = new Color(0.8f, 0.5f, 0.25f) },
        new Recipe { Power = PowerUpType.Air,    Ambient = "FX_AmbientAir",    Move = "FX_DoubleJump",         Tint = new Color(0.8f, 0.95f, 1f) },
        new Recipe { Power = PowerUpType.Water,  Ambient = "FX_AmbientWater",  Move = "FX_GravityFlip",        Tint = new Color(0.3f, 0.85f, 1f) },
        new Recipe { Power = PowerUpType.Aether, Ambient = "FX_AmbientAether", Move = "",                      Tint = new Color(0.6f, 0.2f, 1f) }
    };

    [MenuItem("GameObject/Elemento/UI/Powers Panel (add to Cabinet Menu)", false, 63)]
    private static void Build(MenuCommand command)
    {
        if (command.context != null && command.context != Selection.activeObject) return;

        CabinetMenu menu = FindMenu();
        if (menu != null && ElementoCabinetMenuBuilder.Refuse(menu)) return;

        if (menu == null)
        {
            EditorUtility.DisplayDialog("Powers Panel",
                "No Cabinet Menu found.\n\nOpen the ElementoMenu prefab (Assets/Prefabs/UI) by double-clicking it, then run this again.", "OK");
            return;
        }

        if (menu.PowersPage == null)
        {
            EditorUtility.DisplayDialog("Powers Panel", "This Cabinet Menu has no Powers Page in its slots.", "OK");
            return;
        }

        if (menu.PowersPanel != null)
        {
            EditorUtility.DisplayDialog("Powers Panel",
                "This menu already has a Powers Panel.\n\nTo build it again, delete the 'PowersPanel' and 'PowersStage' objects " +
                "and empty the 'Powers Panel' slot of the CabinetMenu first.", "OK");
            return;
        }

        BallVisuals ball = LoadBall();
        int vfxFound = 0;
        foreach (Recipe recipe in Recipes)
        {
            if (LoadPrefab(AmbientFolder + recipe.Ambient) != null) vfxFound++;
            if (!string.IsNullOrEmpty(recipe.Move) && LoadPrefab(MoveFolder + recipe.Move) != null) vfxFound++;
        }

        string message =
            "This will add to '" + menu.name + "':\n\n" +
            "- PowersPanel (inside PowersPage): the framed preview on the left, 6 rows on the right " +
            "(Ion Surge, Thermal Burst, Seismic Drop, Vortex Lift, Osmotic Shift, Aether)\n" +
            "- PowersStage (switched OFF, child of the menu): a sphere, a camera, 2 lights and the VFX of each power\n\n" +
            "It will also:\n" +
            "- switch OFF the old PowersText (not deleted)\n" +
            "- fill the 'Powers Panel' slot of the CabinetMenu\n\n" +
            "Found: ball materials " + (ball != null ? "YES (Player prefab)" : "NO (fill them by hand)") +
            ", glider " + (ball != null && ball.ParachuteVisual != null ? "YES" : "NO") +
            ", VFX " + vfxFound + " / 11, worlds " + CountWorlds() + " / 4";

        if (!EditorUtility.DisplayDialog("Add Powers Panel?", message, "Create", "Cancel")) return;

        BuildInto(menu);
        Selection.activeGameObject = menu.PowersPanel.gameObject;
    }

    // Also called by the Cabinet Menu builder for a brand new menu (no question: that one asked already)
    public static PowersPanel BuildInto(CabinetMenu menu)
    {
        Undo.RecordObject(menu, "Add Powers Panel");

        // ---------------- the 3D studio ----------------
        PowersStage stage = BuildStage(menu.transform);

        // ---------------- the page ----------------
        GameObject root = Full("PowersPanel", menu.PowersPage.transform);
        Undo.RegisterCreatedObjectUndo(root, "Add Powers Panel");
        PowersPanel panel = root.AddComponent<PowersPanel>();
        panel.Stage = stage;

        // the worlds that give the percentages
        foreach (PowersPanel.Power power in panel.Powers)
            power.World = FindWorld(power.Type);

        // LEFT: the framed preview
        GameObject left = Box("Preview", root.transform, -440f, 15f, 720f, 650f);
        Image fill = left.AddComponent<Image>();
        fill.color = new Color(Neon.r, Neon.g, Neon.b, 0.03f);
        fill.raycastTarget = false;
        Border(left.transform, 720f, 650f, 1f, 0.18f);
        panel.PreviewFrame = Corners(left.transform, 720f, 650f, 40f, 3f);

        GameObject picture = Box("Picture", left.transform, 0f, 45f, 520f, 520f);
        panel.Preview = picture.AddComponent<RawImage>();
        panel.Preview.raycastTarget = false;

        panel.PreviewGlyph = NewText("Glyph", left.transform, "?", 300f, 0f, 45f, 520f, 520f, menu);
        panel.PreviewGlyph.enabled = false;

        panel.PreviewName = NewText("Name", left.transform, "ION SURGE", 46f, 0f, -250f, 680f, 64f, menu);
        panel.PreviewName.characterSpacing = 14f;

        panel.PreviewInfo = NewText("Info", left.transform, "", 22f, 0f, -295f, 680f, 40f, menu);
        panel.PreviewInfo.characterSpacing = 6f;

        // RIGHT: one row per power
        GameObject list = Box("List", root.transform, 430f, 15f, 860f, 650f);
        panel.Rows = new PowersPanel.Row[panel.Powers.Length];

        const float rowHeight = 90f;
        float step = (650f - rowHeight) / Mathf.Max(1, panel.Powers.Length - 1);

        for (int i = 0; i < panel.Powers.Length; i++)
        {
            float y = 325f - rowHeight * 0.5f - step * i;
            panel.Rows[i] = BuildRow(list.transform, "Row" + (i + 1), y, rowHeight, panel.Powers[i], menu);
        }

        // ---------------- link it to the menu ----------------
        if (menu.PowersText != null)
        {
            Undo.RecordObject(menu.PowersText.gameObject, "Add Powers Panel");
            menu.PowersText.gameObject.SetActive(false);
        }

        menu.PowersPanel = panel;

        EditorUtility.SetDirty(menu);
        EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
        return panel;
    }

    // ------------------------------------------------------------------
    // ONE ROW
    // ------------------------------------------------------------------
    private static PowersPanel.Row BuildRow(Transform parent, string name, float y, float height,
                                            PowersPanel.Power power, CabinetMenu menu)
    {
        const float width = 860f;
        PowersPanel.Row row = new PowersPanel.Row();

        GameObject go = Box(name, parent, 0f, y, width, height);
        row.Back = go.AddComponent<Image>();          // also catches the mouse
        row.Back.color = new Color(Neon.r, Neon.g, Neon.b, 0.03f);

        row.Button = go.AddComponent<Button>();
        row.Button.transition = Selectable.Transition.None;   // PowersPanel draws the highlight
        row.Button.targetGraphic = null;

        row.Frame = Border(go.transform, width, height, 2f, 0.22f);

        row.Cursor = NewText("Cursor", go.transform, ">", 34f, -405f, 0f, 30f, height, menu);
        row.Cursor.enabled = false;

        GameObject icon = Box("Icon", go.transform, -345f, 0f, 70f, 70f);
        row.Icon = icon.AddComponent<RawImage>();
        row.Icon.raycastTarget = false;
        row.Icon.enabled = false;

        row.Glyph = NewText("Glyph", go.transform, "?", 46f, -345f, 0f, 70f, 70f, menu);
        row.Glyph.fontStyle = FontStyles.Bold;

        row.Name = NewText("Name", go.transform, power.Name, 30f, -60f, 14f, 470f, 40f, menu);
        row.Name.alignment = TextAlignmentOptions.Left;
        row.Name.characterSpacing = 6f;

        row.Description = NewText("Description", go.transform, power.Description, 18f, -60f, -20f, 470f, 30f, menu);
        row.Description.alignment = TextAlignmentOptions.Left;
        row.Description.characterSpacing = 8f;

        row.Percent = NewText("Percent", go.transform, "100%", 28f, 350f, 12f, 130f, 40f, menu);
        row.Percent.alignment = TextAlignmentOptions.Right;

        GameObject barBack = Box("BarBack", go.transform, 302f, -22f, 226f, 4f);
        row.BarBack = barBack.AddComponent<Image>();
        row.BarBack.raycastTarget = false;
        row.BarBack.color = new Color(Neon.r, Neon.g, Neon.b, 0.12f);

        GameObject bar = new GameObject("Bar", typeof(RectTransform));
        bar.transform.SetParent(barBack.transform, false);
        RectTransform barRect = bar.GetComponent<RectTransform>();
        barRect.anchorMin = Vector2.zero;
        barRect.anchorMax = Vector2.one;
        barRect.offsetMin = Vector2.zero;
        barRect.offsetMax = Vector2.zero;
        row.Bar = bar.AddComponent<Image>();
        row.Bar.raycastTarget = false;
        row.Bar.color = power.Accent;

        return row;
    }

    // ------------------------------------------------------------------
    // THE STUDIO
    // ------------------------------------------------------------------
    private static PowersStage BuildStage(Transform menuRoot)
    {
        GameObject root = new GameObject("PowersStage");
        root.transform.SetParent(menuRoot, false);
        Undo.RegisterCreatedObjectUndo(root, "Add Powers Panel");
        PowersStage stage = root.AddComponent<PowersStage>();

        // camera: films only what is near the studio (Far 30), switched off until the page opens
        GameObject cameraGo = new GameObject("StageCamera");
        cameraGo.transform.SetParent(root.transform, false);
        cameraGo.transform.localPosition = new Vector3(0f, 0.05f, -3.4f);
        Camera camera = cameraGo.AddComponent<Camera>();
        camera.fieldOfView = 28f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 30f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.01f, 0.04f, 0.09f, 1f);
        camera.enabled = false;
        stage.StageCamera = camera;

        NewLight(root.transform, "KeyLight", new Vector3(-1.6f, 1.6f, -2.2f), new Color(1f, 0.97f, 0.92f), 3f);
        NewLight(root.transform, "RimLight", new Vector3(1.8f, 0.8f, 1.6f), Neon, 2.5f);

        GameObject pivot = new GameObject("Pivot");
        pivot.transform.SetParent(root.transform, false);
        stage.Pivot = pivot.transform;

        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "Ball";
        Object.DestroyImmediate(sphere.GetComponent<Collider>());
        sphere.transform.SetParent(pivot.transform, false);
        MeshRenderer renderer = sphere.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        stage.Ball = renderer;

        BallVisuals ball = LoadBall();
        stage.Looks = new PowersStage.Look[Recipes.Length];

        for (int i = 0; i < Recipes.Length; i++)
        {
            Recipe recipe = Recipes[i];
            PowersStage.Look look = new PowersStage.Look
            {
                Power = recipe.Power,
                BallMaterial = BallMaterial(ball, recipe.Power),
                Tint = recipe.Tint,
                Aura = Place(AmbientFolder + recipe.Ambient, pivot.transform)
            };

            GameObject move = string.IsNullOrEmpty(recipe.Move) ? null : Place(MoveFolder + recipe.Move, pivot.transform);
            if (move != null)
            {
                look.Signature = move.GetComponent<ParticleSystem>();
                if (look.Signature == null) look.Signature = move.GetComponentInChildren<ParticleSystem>(true);
            }

            if (recipe.Power == PowerUpType.Air) look.Extra = CopyGlider(ball, pivot.transform);

            if (look.Aura != null) look.Aura.SetActive(false);
            if (look.Extra != null) look.Extra.SetActive(false);

            stage.Looks[i] = look;
        }

        if (stage.Looks[0].BallMaterial != null) renderer.sharedMaterial = stage.Looks[0].BallMaterial;

        root.SetActive(false);   // the POWERS page switches it on
        return stage;
    }

    private static void NewLight(Transform parent, string name, Vector3 position, Color color, float intensity)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 8f;
        light.color = color;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
    }

    private static GameObject Place(string pathWithoutExtension, Transform parent)
    {
        GameObject prefab = LoadPrefab(pathWithoutExtension);
        if (prefab == null) return null;

        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        return go;
    }

    private static GameObject LoadPrefab(string pathWithoutExtension)
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(pathWithoutExtension + ".prefab");
    }

    private static BallVisuals LoadBall()
    {
        GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        return player != null ? player.GetComponentInChildren<BallVisuals>(true) : null;
    }

    private static Material BallMaterial(BallVisuals ball, PowerUpType power)
    {
        if (ball == null) return null;

        switch (power)
        {
            case PowerUpType.Fire: return ball.FireMaterial;
            case PowerUpType.Air: return ball.AirMaterial;
            case PowerUpType.Earth: return ball.EarthMaterial;
            case PowerUpType.Water: return ball.WaterMaterial;
            case PowerUpType.Aether: return ball.AetherMaterial;
            default: return ball.NoPowerMaterial;
        }
    }

    // a plain copy of the Player's glider, placed where it sits above the ball in the game
    private static GameObject CopyGlider(BallVisuals ball, Transform pivot)
    {
        if (ball == null || ball.ParachuteVisual == null) return null;

        Transform source = ball.ParachuteVisual.transform;
        Transform center = ball.BallMesh != null ? ball.BallMesh : ball.transform;

        GameObject copy = Object.Instantiate(ball.ParachuteVisual, pivot);
        copy.name = "Glider";
        copy.transform.localPosition = source.position - center.position;
        copy.transform.localRotation = source.rotation;
        copy.transform.localScale = source.lossyScale;

        // only the look: no scripts or colliders from the player
        foreach (Collider collider in copy.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
        foreach (MonoBehaviour script in copy.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(script);

        return copy;
    }

    // ------------------------------------------------------------------
    // WORLDS (found by their scene prefix, whatever the asset is called)
    // ------------------------------------------------------------------
    private static WorldData FindWorld(PowerUpType power)
    {
        string prefix;
        switch (power)
        {
            case PowerUpType.Fire: prefix = "W1_L"; break;
            case PowerUpType.Earth: prefix = "W2_L"; break;
            case PowerUpType.Air: prefix = "W3_L"; break;
            case PowerUpType.Water: prefix = "W4_L"; break;
            default: return null;   // the tutorial and Aether have no world percentage
        }

        foreach (string guid in AssetDatabase.FindAssets("t:WorldData"))
        {
            WorldData world = AssetDatabase.LoadAssetAtPath<WorldData>(AssetDatabase.GUIDToAssetPath(guid));
            if (world != null && world.ScenePrefix == prefix) return world;
        }

        return null;
    }

    private static int CountWorlds()
    {
        int found = 0;
        if (FindWorld(PowerUpType.Fire) != null) found++;
        if (FindWorld(PowerUpType.Earth) != null) found++;
        if (FindWorld(PowerUpType.Air) != null) found++;
        if (FindWorld(PowerUpType.Water) != null) found++;
        return found;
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

    // 4 thin lines around a box
    private static Image[] Border(Transform parent, float width, float height, float thickness, float alpha)
    {
        return new[]
        {
            Line(parent, "Top", 0f, height * 0.5f, width, thickness, alpha),
            Line(parent, "Bottom", 0f, -height * 0.5f, width, thickness, alpha),
            Line(parent, "Left", -width * 0.5f, 0f, thickness, height, alpha),
            Line(parent, "Right", width * 0.5f, 0f, thickness, height, alpha)
        };
    }

    // 8 short lines: the brackets in the corners
    private static Image[] Corners(Transform parent, float width, float height, float length, float thickness)
    {
        float x = width * 0.5f;
        float y = height * 0.5f;
        float half = length * 0.5f;

        return new[]
        {
            Line(parent, "CornerTL_H", -x + half, y, length, thickness, 0.8f),
            Line(parent, "CornerTL_V", -x, y - half, thickness, length, 0.8f),
            Line(parent, "CornerTR_H", x - half, y, length, thickness, 0.8f),
            Line(parent, "CornerTR_V", x, y - half, thickness, length, 0.8f),
            Line(parent, "CornerBL_H", -x + half, -y, length, thickness, 0.8f),
            Line(parent, "CornerBL_V", -x, -y + half, thickness, length, 0.8f),
            Line(parent, "CornerBR_H", x - half, -y, length, thickness, 0.8f),
            Line(parent, "CornerBR_V", x, -y + half, thickness, length, 0.8f)
        };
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
