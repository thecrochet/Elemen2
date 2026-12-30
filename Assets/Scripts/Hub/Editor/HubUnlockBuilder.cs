#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Elemento > Hub > Build Unlock Shots (D1): builds the hub's unlock-shot system and the Fire shot, in HUB.unity.
// It lists everything it will create or change and asks first. It never deletes anything, and refuses to run twice.
//   - NEW prefab Assets/Prefabs/Hub/HubUnlockShots.prefab (director, card, shot camera), placed in the scene
//   - NEW scene objects under HubUnlock_Fire: Shot_Fire (camera points, pulse), Bridge_Build (segments, wiring, sparks)
//   - the 5 locks: the portal and the lit CPU face move to Show On Reveal, the sleeping portal and the dark face to Hide On Reveal
//   - FireBridge (HubBridgeSpark): Build linked, arcs a little thinner and shorter
//   - the HUB Sfx (scene values only, never its prefab): 3D distance on, Hear Distance 66, the Checkpoint chime silent
// The camera points are placed from the real geometry (the values tuned in D1): tune them by hand afterwards (select Shot_Fire to see the path).
//
// Elemento > Hub > Build Unlock Shot (D2) > Earth, Air, Water, Core: adds the shot of ONE more world to the same system (after D1).
// Same rules: it lists everything, asks first, deletes nothing, refuses to run twice, and touches nothing of the other worlds.
public static class HubUnlockBuilder
{
    private const string PrefabPath = "Assets/Prefabs/Hub/HubUnlockShots.prefab";
    private const string RootName = "HubUnlockShots";
    private const string FireRootName = "HubUnlock_Fire";
    private const string WorldFirePath = "Assets/Data/Worlds/World_Fire.asset";
    private const string TitleFontPath = "Assets/ART/Fonts/TMP/Montserrat_Bold_SDF.asset";
    private const string TitleGlowPath = "Assets/ART/Fonts/TMP/Montserrat_Bold_SDF - Alert Glow.mat";
    private const string TextFontPath = "Assets/ART/Fonts/TMP/Montserrat_Medium_SDF.asset";
    private const string TextGlowPath = "Assets/ART/Fonts/TMP/Montserrat_Medium_SDF - Alert Glow.mat";
    private const string MonoFontPath = "Assets/ART/Fonts/TMP/ShareTechMono_SDF.asset";
    private const int SegmentCount = 10;

    // the HUB Sfx (scene values): sounds placed in the 3D hub are heard by their real distance and side from the camera.
    // 66 keeps the ball's own sounds as loud as before at the gameplay camera's distance (11.9 / (1 - sqrt(0.67))).
    private const float HubHearDistance = 66f;

    private static readonly string[] LockIds = { "Fire", "Earth", "Air", "Water", "Core" };

    private class Links
    {
        public HubLock[] Locks = new HubLock[5];
        public Transform Gap;
        public HubBridgeSpark Spark;
        public HubConductor PadA, PadB;
        public HubSocketGlow Glow;
        public HubPortal Portal;
        public CC_ELEMENTO Player;
        public CinemachineCamera GameplayCamera;
        public Canvas Counter;
        public Elemento.Audio.ElementoMusicEngine Engine;
        public WorldData World;
        public TMP_FontAsset Title, Text, Mono;
        public Material TitleGlow, TextGlow;
        public Sfx Sfx;
    }

    [MenuItem("Elemento/Hub/Build Unlock Shots (D1)")]
    private static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Build Unlock Shots", "Stop Play mode first.", "OK");
            return;
        }

        string problem = Find(out Links links);
        if (problem != null)
        {
            EditorUtility.DisplayDialog("Build Unlock Shots", problem, "OK");
            return;
        }

        string moves = DescribeMoves(links, out _);
        string list =
            "In " + EditorSceneManager.GetActiveScene().path + ":\n\n" +
            "CREATE prefab " + PrefabPath + " (HubUnlockDirector, the card canvas with Montserrat / ShareTechMono, a Shot Camera) and place it in the scene, linked to the ball, the gameplay camera, the chip counter, the hub track and the 5 locks.\n\n" +
            "CREATE scene objects under " + FireRootName + ":\n" +
            "  Shot_Fire: HubUnlockShot, Focus, 6 camera points, 2 zap points, Pulse_Arc (copy of FireBridge/Arc_1)\n" +
            "  Bridge_Build: HubBridgeBuild on the pose of Bridge_Fire_Gap, " + SegmentCount + " segments (cube, same material, no collider),\n" +
            "    Wire_A / Wire_B (copies of Cable_A, along the slab to the portal), Sparks (copy of Conductor_A/Sparks)\n\n" +
            "CHANGE the locks (lists only):\n" + moves + "\n" +
            "CHANGE FireBridge (HubBridgeSpark): Build = Bridge_Build; Arc Time 1.2; Arc_1 / Arc_2 Width 1.4 -> 0.9\n\n" +
            "CHANGE Sfx (scene values, not its prefab): Use 3D Distance on; Hear Distance " + HubHearDistance + "; Sounds > Checkpoint > Volume 0\n\n" +
            "Nothing is deleted. The scene is saved at the end.";

        if (!EditorUtility.DisplayDialog("Build Unlock Shots (D1)", list, "Build", "Cancel"))
            return;

        Undo.SetCurrentGroupName("Build Unlock Shots");
        int group = Undo.GetCurrentGroup();

        GameObject director = MakeDirectorPrefab(links);
        HubUnlockShot shot = MakeFire(links, director.GetComponentInChildren<HubUnlockText>(true));
        MoveLists(links);
        SetSound(links.Sfx);
        LinkDirector(director.GetComponent<HubUnlockDirector>(), links, shot);

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Selection.activeObject = shot.gameObject;
        Debug.Log("Build Unlock Shots (D1): done.\n" + list);
    }

    // ------------------------------------------------------------------
    // FIND
    // ------------------------------------------------------------------
    private static string Find(out Links links)
    {
        links = new Links();
        if (!EditorSceneManager.GetActiveScene().path.EndsWith("HUB.unity")) return "Open HUB.unity first.";
        if (GameObject.Find(RootName) != null || GameObject.Find(FireRootName) != null)
            return "Already built (" + RootName + " or " + FireRootName + " is in the scene). Nothing was changed.";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) return PrefabPath + " already exists. Nothing was changed.";

        foreach (HubLock hubLock in Object.FindObjectsByType<HubLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            int i = System.Array.IndexOf(LockIds, hubLock.Id);
            if (i >= 0) links.Locks[i] = hubLock;
        }
        for (int i = 0; i < LockIds.Length; i++)
            if (links.Locks[i] == null) return "HubLock " + LockIds[i] + " not found.";

        links.Gap = FindByName("Bridge_Fire_Gap");
        links.Spark = Object.FindFirstObjectByType<HubBridgeSpark>(FindObjectsInactive.Include);
        foreach (HubConductor pad in Object.FindObjectsByType<HubConductor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (pad.name == "Conductor_A") links.PadA = pad;
            if (pad.name == "Conductor_B") links.PadB = pad;
        }
        foreach (HubSocketGlow glow in Object.FindObjectsByType<HubSocketGlow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (glow.Lock == links.Locks[0]) links.Glow = glow;
        foreach (HubPortal portal in Object.FindObjectsByType<HubPortal>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (portal.name == "FirePortal") links.Portal = portal;
        links.Player = Object.FindFirstObjectByType<CC_ELEMENTO>(FindObjectsInactive.Include);
        TitleScreen title = Object.FindFirstObjectByType<TitleScreen>(FindObjectsInactive.Include);
        links.GameplayCamera = title != null ? title.GameplayCamera : null;
        HubStarCounter counter = Object.FindFirstObjectByType<HubStarCounter>(FindObjectsInactive.Include);
        links.Counter = counter != null ? counter.GetComponentInParent<Canvas>(true) : null;
        links.Engine = Object.FindFirstObjectByType<Elemento.Audio.ElementoMusicEngine>(FindObjectsInactive.Include);
        links.World = AssetDatabase.LoadAssetAtPath<WorldData>(WorldFirePath);
        links.Title = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TitleFontPath);
        links.Text = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TextFontPath);
        links.Mono = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MonoFontPath);
        links.TitleGlow = AssetDatabase.LoadAssetAtPath<Material>(TitleGlowPath);
        links.TextGlow = AssetDatabase.LoadAssetAtPath<Material>(TextGlowPath);
        links.Sfx = Object.FindFirstObjectByType<Sfx>(FindObjectsInactive.Include);

        if (links.Gap == null || links.Gap.GetComponent<BoxCollider>() == null || links.Gap.Find("Visual") == null) return "Bridge_Fire_Gap (with its BoxCollider and Visual) not found.";
        if (links.Spark == null || links.Spark.Arcs == null || links.Spark.Arcs.Length == 0) return "FireBridge (HubBridgeSpark with its arcs) not found.";
        if (links.PadA == null || links.PadB == null || links.PadA.Cable == null || links.PadB.Cable == null) return "Conductor_A / Conductor_B (with their cables) not found.";
        if (links.PadA.Sparks == null) return "Conductor_A has no Sparks.";
        if (links.Glow == null) return "The HubSocketGlow of the Fire lock was not found.";
        if (links.Portal == null) return "FirePortal not found.";
        if (links.Player == null || links.GameplayCamera == null) return "The ball or the gameplay camera (TitleScreen > Gameplay Camera) was not found.";
        if (links.Counter == null) return "The chip counter canvas (HubStarCounter) was not found.";
        if (links.Engine == null || links.Engine.Track == null) return "The music engine (with its track) was not found.";
        if (links.World == null) return WorldFirePath + " not found.";
        if (links.Title == null || links.Text == null || links.Mono == null || links.TitleGlow == null || links.TextGlow == null)
            return "A font or glow material is missing: Montserrat_Bold_SDF, Montserrat_Medium_SDF, ShareTechMono_SDF and their Alert Glow materials.";
        if (links.Sfx == null) return "The Sfx manager was not found in the scene.";
        if (CheckpointVolume(new SerializedObject(links.Sfx)) == null) return "The Sfx manager has no Checkpoint entry in its Sounds.";
        return null;
    }

    private static Transform FindByName(string name)
    {
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == name) return t;
        return null;
    }

    // ------------------------------------------------------------------
    // THE LISTS OF THE LOCKS
    // ------------------------------------------------------------------
    private static bool GoesToShowOnReveal(GameObject item)
    {
        return item != null && (item.GetComponent<HubPortal>() != null || item.name.StartsWith("Face_") && item.name.EndsWith("_Lit"));
    }

    private static bool GoesToHideOnReveal(GameObject item)
    {
        return item != null && (item.name.EndsWith("_Portal_Asleep") || item.name.StartsWith("Face_") && item.name.EndsWith("_Dark"));
    }

    private static string DescribeMoves(Links links, out int count)
    {
        var text = new StringBuilder();
        count = 0;
        foreach (HubLock hubLock in links.Locks)
        {
            var show = new List<string>();
            var hide = new List<string>();
            foreach (GameObject item in hubLock.ShowWhenOpen ?? new GameObject[0]) if (GoesToShowOnReveal(item)) show.Add(item.name);
            foreach (GameObject item in hubLock.HideWhenOpen ?? new GameObject[0]) if (GoesToHideOnReveal(item)) hide.Add(item.name);
            count += show.Count + hide.Count;
            text.Append("  ").Append(hubLock.Id).Append(": Show When Open -> Show On Reveal: ").Append(show.Count > 0 ? string.Join(", ", show) : "-")
                .Append(" | Hide When Open -> Hide On Reveal: ").Append(hide.Count > 0 ? string.Join(", ", hide) : "-").Append('\n');
        }
        return text.ToString();
    }

    private static void MoveLists(Links links)
    {
        foreach (HubLock hubLock in links.Locks)
        {
            var showOpen = new List<GameObject>();
            var showReveal = new List<GameObject>(hubLock.ShowOnReveal ?? new GameObject[0]);
            foreach (GameObject item in hubLock.ShowWhenOpen ?? new GameObject[0])
                (GoesToShowOnReveal(item) ? showReveal : showOpen).Add(item);

            var hideOpen = new List<GameObject>();
            var hideReveal = new List<GameObject>(hubLock.HideOnReveal ?? new GameObject[0]);
            foreach (GameObject item in hubLock.HideWhenOpen ?? new GameObject[0])
                (GoesToHideOnReveal(item) ? hideReveal : hideOpen).Add(item);

            var so = new SerializedObject(hubLock);
            SetArray(so.FindProperty("ShowWhenOpen"), showOpen);
            SetArray(so.FindProperty("HideWhenOpen"), hideOpen);
            SetArray(so.FindProperty("ShowOnReveal"), showReveal);
            SetArray(so.FindProperty("HideOnReveal"), hideReveal);
            so.ApplyModifiedProperties();
        }
    }

    private static void SetArray(SerializedProperty property, List<GameObject> items)
    {
        property.arraySize = items.Count;
        for (int i = 0; i < items.Count; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    // ------------------------------------------------------------------
    // THE DIRECTOR PREFAB (director, card, shot camera)
    // ------------------------------------------------------------------
    private static GameObject MakeDirectorPrefab(Links links)
    {
        var root = new GameObject(RootName);
        root.AddComponent<HubUnlockDirector>();

        var cameraObject = new GameObject("ShotCamera");
        cameraObject.transform.SetParent(root.transform, false);
        CinemachineCamera shotCamera = cameraObject.AddComponent<CinemachineCamera>();
        shotCamera.Priority.Enabled = true;
        shotCamera.Priority.Value = 100;
        shotCamera.Lens = links.GameplayCamera.Lens;
        cameraObject.SetActive(false);

        MakeCard(root.transform, links);

        // root becomes the scene instance of the new prefab
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.AutomatedAction);
        Undo.RegisterCreatedObjectUndo(root, "Build Unlock Shots");
        return root;
    }

    private static void MakeCard(Transform parent, Links links)
    {
        var canvasObject = new GameObject("UnlockCard", typeof(RectTransform));
        canvasObject.transform.SetParent(parent, false);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        CanvasGroup group = canvasObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        HubUnlockText card = canvasObject.AddComponent<HubUnlockText>();

        // the card: left third of the screen, a little above the middle
        RectTransform rect = Node("Card", canvasObject.transform, Vector2.zero, new Vector2(600f, 250f));
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(110f, 60f);

        CoreChipGraphic band = Graphic<CoreChipGraphic>("Band", rect, new Vector2(300f, 0f), new Vector2(1000f, 440f));
        band.Shape = CoreChipGraphic.ChipShape.Glow;
        band.GlowSize = new Vector2(940f, 380f);
        band.GlowCore = 0.55f;
        band.color = new Color(0f, 0f, 0f, 0.55f);   // its alpha is driven by the card (Band Alpha)
        card.BandAlpha = 0.8f;                        // dark enough to read the text over the bright portal

        var tinted = new List<Graphic>();
        tinted.AddRange(Brackets(rect, 36f, 2f));

        TMP_Text titleText = Text("Title", rect, new Vector2(36f, 52f), new Vector2(560f, 122f), links.Title, 96f);
        titleText.enableAutoSizing = true;
        titleText.fontSizeMin = 40f;
        titleText.fontSizeMax = 96f;
        titleText.fontSharedMaterial = links.TitleGlow;
        Image rule = Graphic<Image>("Rule", rect, new Vector2(36f, -6f), new Vector2(420f, 2f));
        rule.rectTransform.pivot = new Vector2(0f, 0.5f);
        tinted.Add(rule);
        TMP_Text line = Text("UnlockLine", rect, new Vector2(36f, -40f), new Vector2(560f, 44f), links.Mono, 34f);
        line.characterSpacing = 6f;
        TMP_Text subtitle = Text("Subtitle", rect, new Vector2(36f, -86f), new Vector2(560f, 40f), links.Text, 28f);
        subtitle.fontSharedMaterial = links.TextGlow;

        card.Canvas = canvas;
        card.Group = group;
        card.Title = titleText;
        card.Line = line;
        card.Subtitle = subtitle;
        card.Band = band;
        card.Tinted = tinted.ToArray();
        canvas.enabled = false;
    }

    private static RectTransform Node(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    // a graphic placed from the card's left edge (pivot left)
    private static T Graphic<T>(string name, Transform parent, Vector2 position, Vector2 size) where T : Graphic
    {
        RectTransform rect = Node(name, parent, position, size);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        T graphic = rect.gameObject.AddComponent<T>();
        graphic.raycastTarget = false;
        return graphic;
    }

    private static TMP_Text Text(string name, Transform parent, Vector2 position, Vector2 size, TMP_FontAsset font, float fontSize)
    {
        RectTransform rect = Node(name, parent, position, size);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = position;
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        text.text = name;
        return text;
    }

    // L-shaped corners inside a rect
    private static List<Graphic> Brackets(RectTransform parent, float length, float thickness)
    {
        var made = new List<Graphic>();
        for (int corner = 0; corner < 4; corner++)
        {
            Vector2 anchor = new Vector2(corner % 2, corner / 2);
            for (int arm = 0; arm < 2; arm++)
            {
                RectTransform rect = Node("Bracket" + corner + (arm == 0 ? "H" : "V"), parent, Vector2.zero,
                                          arm == 0 ? new Vector2(length, thickness) : new Vector2(thickness, length));
                rect.anchorMin = rect.anchorMax = anchor;
                rect.pivot = anchor;
                rect.anchoredPosition = Vector2.zero;
                Image image = rect.gameObject.AddComponent<Image>();
                image.raycastTarget = false;
                made.Add(image);
            }
        }
        return made;
    }

    // ------------------------------------------------------------------
    // FIRE: the shot and the bridge build
    // ------------------------------------------------------------------
    private static HubUnlockShot MakeFire(Links links, HubUnlockText card)
    {
        var root = new GameObject(FireRootName);
        Undo.RegisterCreatedObjectUndo(root, "Build Unlock Shots");

        Transform gap = links.Gap;
        BoxCollider box = gap.GetComponent<BoxCollider>();
        Transform visual = gap.Find("Visual");
        Vector3 center = gap.TransformPoint(box.center);
        Vector3 along = gap.forward;                  // toward the Fire world (the slab is 20 long on its Z)
        Vector3 side = Vector3.Cross(Vector3.up, along).normalized;
        float halfLength = box.size.z * 0.5f;
        float top = center.y + box.size.y * 0.5f;
        Vector3 portal = links.Portal.transform.position;

        // ---- the bridge build, on the pose of the slab ----
        var buildObject = new GameObject("Bridge_Build");
        buildObject.transform.SetParent(root.transform, false);
        buildObject.transform.SetPositionAndRotation(center, gap.rotation);
        HubBridgeBuild build = buildObject.AddComponent<HubBridgeBuild>();

        MeshFilter visualMesh = visual.GetComponent<MeshFilter>();
        MeshRenderer visualRenderer = visual.GetComponent<MeshRenderer>();
        var segments = new Renderer[SegmentCount];
        float length = box.size.z / SegmentCount;
        for (int i = 0; i < SegmentCount; i++)
        {
            var segment = new GameObject("Segment_" + i.ToString("00"));
            segment.transform.SetParent(buildObject.transform, false);
            segment.transform.localPosition = new Vector3(0f, 0f, -halfLength + length * (i + 0.5f));
            segment.transform.localScale = new Vector3(box.size.x, box.size.y, length);
            segment.AddComponent<MeshFilter>().sharedMesh = visualMesh.sharedMesh;
            MeshRenderer renderer = segment.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = visualRenderer.sharedMaterials;
            renderer.shadowCastingMode = visualRenderer.shadowCastingMode;
            renderer.receiveShadows = visualRenderer.receiveShadows;
            renderer.enabled = false;
            segments[i] = renderer;
        }

        // the wiring: from the end of each pad's cable, along the slab, to the portal
        HubCable wireA = Wire("Wire_A", links.PadA.Cable, root.transform, along, halfLength * 2f, portal, side, out float onBridge);
        HubCable wireB = Wire("Wire_B", links.PadB.Cable, root.transform, along, halfLength * 2f, portal, side, out _);

        GameObject sparks = Object.Instantiate(links.PadA.Sparks.gameObject, buildObject.transform);
        sparks.name = "Sparks";
        sparks.transform.localPosition = Vector3.zero;

        build.Lock = links.Locks[0];
        build.Slab = gap;
        build.SlabRenderer = visualRenderer;
        build.SlabCollider = box;
        build.Segments = segments;
        build.Wires = new[] { wireA, wireB };
        build.WireOnBridge = onBridge;
        build.Sparks = sparks.GetComponent<ParticleSystem>();
        build.Spark = links.Spark;
        build.Glow = links.Glow;

        var spark = new SerializedObject(links.Spark);
        spark.FindProperty("Build").objectReferenceValue = build;
        spark.FindProperty("ArcTime").floatValue = 1.2f;
        spark.ApplyModifiedProperties();
        foreach (HubArc arc in links.Spark.Arcs)
        {
            if (arc == null) continue;
            var arcSo = new SerializedObject(arc);
            arcSo.FindProperty("Width").floatValue = 0.9f;
            arcSo.ApplyModifiedProperties();
        }

        // ---- the shot ----
        var shotObject = new GameObject("Shot_Fire");
        shotObject.transform.SetParent(root.transform, false);
        HubUnlockShot shot = shotObject.AddComponent<HubUnlockShot>();
        shot.Lock = links.Locks[0];
        shot.World = links.World;
        shot.Build = build;
        shot.Focus = Point("Focus", shotObject.transform, portal + along * 25f + Vector3.up * 4f, portal);

        GameObject pulse = Object.Instantiate(links.Spark.Arcs[0].gameObject, shotObject.transform);
        pulse.name = "Pulse_Arc";
        HubArc pulseArc = pulse.GetComponent<HubArc>();
        pulseArc.Width = 0.7f;
        pulseArc.Rise = 0.02f;
        pulseArc.Jag = 0.06f;
        shot.Pulse = pulseArc;

        Vector3 up = Vector3.up;
        shot.Keys = new[]
        {
            // far enough to the side to frame the whole gap while it builds
            Key("Bridge_Low_1", shotObject.transform, center - along * 2f + side * 14f + up * 3f, center + along * 1f + up * 0.3f, 50f, 2, 0.3f),
            Key("Bridge_Low_2", shotObject.transform, center + along * 3f + side * 12.5f + up * 2.4f, center + along * 4f + up * 0.8f, 50f, 2, 1f),
            Key("World_1", shotObject.transform, center - along * 2f + side * 16f + up * 9f, portal + up * 2f, 55f, 3, 0.4f),
            Key("World_2", shotObject.transform, center - along * 14f + side * 24f + up * 30f, portal + along * 30f, 55f, 3, 1f),
        };

        shot.Routes = new[]
        {
            Route(links.PadA, Point("Zap_A", shotObject.transform, ZapEye(links.PadA), links.PadA.transform.position + up * 0.5f)),
            Route(links.PadB, Point("Zap_B", shotObject.transform, ZapEye(links.PadB), links.PadB.transform.position + up * 0.5f)),
        };

        EditorUtility.SetDirty(shot);
        EditorUtility.SetDirty(build);
        return shot;
    }

    // a point behind the pad, opposite to where its cable leaves, a little high
    private static Vector3 ZapEye(HubConductor pad)
    {
        Vector3 start = pad.Cable.transform.TransformPoint(pad.Cable.Points[0]);
        Vector3 next = pad.Cable.transform.TransformPoint(pad.Cable.Points[1]);
        Vector3 away = start - next;
        away.y = 0f;
        away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.back;
        Vector3 side = Vector3.Cross(Vector3.up, away);
        return pad.transform.position + away * 7f + side * 3f + Vector3.up * 3.2f;
    }

    // ------------------------------------------------------------------
    // THE HUB SFX (scene instance: its prefab keeps the levels' values)
    // ------------------------------------------------------------------
    private static void SetSound(Sfx sfx)
    {
        var so = new SerializedObject(sfx);
        so.FindProperty("Use3DDistance").boolValue = true;
        so.FindProperty("HearDistance").floatValue = HubHearDistance;
        CheckpointVolume(so).floatValue = 0f;   // the chime of the hub checkpoints, heard on the Fire bridge
        so.ApplyModifiedProperties();
    }

    private static SerializedProperty CheckpointVolume(SerializedObject sfx)
    {
        SerializedProperty sounds = sfx.FindProperty("Sounds");
        if (sounds == null) return null;
        for (int i = 0; i < sounds.arraySize; i++)
        {
            SerializedProperty entry = sounds.GetArrayElementAtIndex(i);
            SerializedProperty type = entry.FindPropertyRelative("Type");
            if (type != null && type.intValue == (int)SfxType.Checkpoint) return entry.FindPropertyRelative("Volume");
        }
        return null;
    }

    private static HubUnlockShot.CableRoute Route(HubConductor pad, Transform zap)
    {
        return new HubUnlockShot.CableRoute { Contact = pad.GetComponent<HubContact>(), Conductor = pad, ZapPoint = zap, ZapFieldOfView = 45f };
    }

    private static HubUnlockShot.CameraKey Key(string name, Transform parent, Vector3 eye, Vector3 look, float fov, int beat, float along)
    {
        return new HubUnlockShot.CameraKey { Point = Point(name, parent, eye, look), FieldOfView = fov, Beat = beat, Along = along };
    }

    private static Transform Point(string name, Transform parent, Vector3 eye, Vector3 look)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
        return go.transform;
    }

    private static HubCable Wire(string name, HubCable source, Transform parent, Vector3 along, float bridgeLength, Vector3 portal,
                                 Vector3 side, out float onBridge)
    {
        GameObject copy = Object.Instantiate(source.gameObject, parent);
        copy.name = name;
        copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        copy.transform.localScale = Vector3.one;
        HubCable wire = copy.GetComponent<HubCable>();

        Vector3 start = source.transform.TransformPoint(source.Points[source.Points.Length - 1]);
        Vector3 bridgeEnd = start + along * bridgeLength;
        float offset = Vector3.Dot(start - portal, side) > 0f ? 0.55f : -0.55f;
        Vector3 end = new Vector3(portal.x, start.y, portal.z) + side * offset;
        wire.Points = new[] { start, bridgeEnd, end };
        wire.Lock = null;
        wire.LitByBlock = null;
        wire.FillTime = 0.05f;

        copy.SetActive(false);   // OnEnable draws the new points
        copy.SetActive(true);

        float total = bridgeLength + Vector3.Distance(bridgeEnd, end);
        onBridge = total > 0f ? bridgeLength / total : 1f;
        return wire;
    }

    // ------------------------------------------------------------------
    // THE DIRECTOR'S LINKS (scene instance)
    // ------------------------------------------------------------------
    private static void LinkDirector(HubUnlockDirector director, Links links, HubUnlockShot shot)
    {
        var so = new SerializedObject(director);
        so.FindProperty("Player").objectReferenceValue = links.Player;
        so.FindProperty("GameplayCamera").objectReferenceValue = links.GameplayCamera;
        so.FindProperty("ShotCamera").objectReferenceValue = director.GetComponentInChildren<CinemachineCamera>(true);
        so.FindProperty("Text").objectReferenceValue = director.GetComponentInChildren<HubUnlockText>(true);
        so.FindProperty("TestShot").objectReferenceValue = shot;
        so.FindProperty("HubTrack").objectReferenceValue = links.Engine.Track;

        SerializedProperty shots = so.FindProperty("Shots");
        shots.arraySize = 1;
        shots.GetArrayElementAtIndex(0).objectReferenceValue = shot;

        SerializedProperty hud = so.FindProperty("HideDuringShot");
        hud.arraySize = 1;
        hud.GetArrayElementAtIndex(0).objectReferenceValue = links.Counter;

        SerializedProperty quadrants = so.FindProperty("Quadrants");
        quadrants.arraySize = LockIds.Length;
        for (int i = 0; i < LockIds.Length; i++)
        {
            SerializedProperty entry = quadrants.GetArrayElementAtIndex(i);
            entry.FindPropertyRelative("Lock").objectReferenceValue = links.Locks[i];
            entry.FindPropertyRelative("Quadrant").intValue = i;   // 0 Fire, 1 Earth, 2 Air, 3 Water, 4 Core
        }
        so.ApplyModifiedProperties();
    }

    // ==================================================================
    // D2: ONE MORE WORLD
    // ==================================================================
    private const string EarthRootName = "HubUnlock_Earth";
    private const string WorldEarthPath = "Assets/Data/Worlds/World_Earrth.asset";   // the asset's real name

    private const float EarthCollapseSpeed = 7.8f;   // the farthest block is 12.4 u from the keystone: 1.6 s
    private const float EarthHideDelay = 1.8f;       // the pile's objects go once the camera has passed them
    private const float EarthSpreadSeconds = 1.5f;
    private const float EarthRiseTime = 1.5f;
    private const float EarthWaveSeconds = 1.8f;     // every rock bursts at least 8 u ahead of the camera
    private const float EarthBurstScale = 2.2f;      // the rocks burst farther from the camera than the pile

    // the extra rocks behind the pile: distance along the bridge, side, height of the middle, size, tilt (pitch, yaw, roll)
    private static readonly (float d, float side, float y, Vector3 size, Vector3 tilt)[] EarthRocks =
    {
        (64f,   -3.5f, 1.8f, new Vector3(4f, 4f, 3f), new Vector3(-9f, 20f, 12f)),
        (66.5f,  4.0f, 2.2f, new Vector3(4f, 5f, 4f), new Vector3(12f, -15f, -8f)),
        (69f,    0.5f, 1.8f, new Vector3(5f, 4f, 3f), new Vector3(-14f, 8f, 10f)),
        (71.5f, -5.0f, 2.6f, new Vector3(5f, 6f, 4f), new Vector3(10f, 25f, -11f)),
        (74f,    3.0f, 1.4f, new Vector3(3f, 3f, 3f), new Vector3(20f, -30f, 15f)),
        (76.5f, -1.5f, 2.2f, new Vector3(5f, 5f, 3f), new Vector3(-10f, 12f, -9f)),
        (79f,    5.2f, 2.6f, new Vector3(5f, 6f, 4f), new Vector3(9f, -22f, 12f)),
        (81.5f, -4.0f, 1.8f, new Vector3(3f, 4f, 3f), new Vector3(-16f, 35f, 8f)),
        (84f,    1.5f, 2.2f, new Vector3(6f, 5f, 4f), new Vector3(11f, -8f, -10f)),
        (86.5f, -5.5f, 2.2f, new Vector3(4f, 5f, 4f), new Vector3(-12f, 18f, 14f)),
        (89f,    4.5f, 1.8f, new Vector3(4f, 4f, 3f), new Vector3(15f, -25f, -12f)),
        (91.5f, -1.0f, 2.6f, new Vector3(5f, 6f, 3f), new Vector3(-8f, 10f, 9f)),
        (94.5f,  3.5f, 1.4f, new Vector3(3f, 3f, 4f), new Vector3(18f, -18f, 16f)),
        (98f,   -3.0f, 2.6f, new Vector3(6f, 6f, 4f), new Vector3(-11f, 28f, -13f)),
    };

    private class EarthLinks
    {
        public HubUnlockDirector Director;
        public HubLock Lock;
        public HubLandslide Landslide;
        public Transform Platter;
        public HubSocketGlow Glow;
        public WorldData World;
        public Transform RockVisual;            // the Visual of an ordinary block of the pile (mesh, material, break burst)
        public ParticleSystem RockBurst;
    }

    [MenuItem("Elemento/Hub/Build Unlock Shot (D2)/Earth")]
    private static void BuildEarth()
    {
        const string title = "Build Unlock Shot (D2): Earth";
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(title, "Stop Play mode first.", "OK");
            return;
        }

        string problem = FindEarth(out EarthLinks links);
        if (problem != null)
        {
            EditorUtility.DisplayDialog(title, problem, "OK");
            return;
        }

        string list =
            "In " + EditorSceneManager.GetActiveScene().path + ":\n\n" +
            "CREATE scene objects under " + EarthRootName + ":\n" +
            "  Shot_Earth: HubUnlockShot (9 s, 5 beats), Focus, 6 camera points\n" +
            "  Rock_Wave: HubRockWave and " + EarthRocks.Length + " decoration rocks behind the pile (no collider), copies of the look of " + links.RockVisual.parent.name + "\n" +
            "  Light_From (the entrance of the chip), Break_Burst (one copy of the pile's burst, for the platter and the rocks)\n\n" +
            "CHANGE " + links.Landslide.name + " (HubLandslide): Collapse Speed " + links.Landslide.CollapseSpeed + " -> " + EarthCollapseSpeed +
            "; Riders = " + links.Platter.name + " (it falls with the pile); Rider Burst\n" +
            "CHANGE " + links.Lock.name + " (HubLock): Hide Delay " + links.Lock.HideDelay + " -> " + EarthHideDelay + "\n" +
            "CHANGE " + links.Glow.name + " (HubSocketGlow): Spread From = Light_From; Spread Seconds " + EarthSpreadSeconds + "; Rise Time " + links.Glow.RiseTime + " -> " + EarthRiseTime + "\n" +
            "CHANGE " + links.Director.name + " (HubUnlockDirector): Shot_Earth added to Shots; Test Shot = Shot_Earth\n\n" +
            "Nothing is deleted, the other worlds are not touched. The scene is saved at the end.";

        if (!EditorUtility.DisplayDialog(title, list, "Build", "Cancel"))
            return;

        Undo.SetCurrentGroupName(title);
        int group = Undo.GetCurrentGroup();
        HubUnlockShot shot = MakeEarth(links);
        AddShot(links.Director, shot);
        Undo.CollapseUndoOperations(group);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Selection.activeObject = shot.gameObject;
        Debug.Log(title + ": done.\n" + list);
    }

    private static string FindEarth(out EarthLinks links)
    {
        links = new EarthLinks();
        if (!EditorSceneManager.GetActiveScene().path.EndsWith("HUB.unity")) return "Open HUB.unity first.";
        if (FindByName(EarthRootName) != null) return "Already built (" + EarthRootName + " is in the scene). Nothing was changed.";

        links.Director = Object.FindFirstObjectByType<HubUnlockDirector>(FindObjectsInactive.Include);
        foreach (HubLock hubLock in Object.FindObjectsByType<HubLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (hubLock.Id == "Earth") links.Lock = hubLock;
        links.Landslide = Object.FindFirstObjectByType<HubLandslide>(FindObjectsInactive.Include);
        links.Platter = FindByName("Slide_Platter");
        foreach (HubSocketGlow glow in Object.FindObjectsByType<HubSocketGlow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (links.Lock != null && glow.Lock == links.Lock) links.Glow = glow;
        links.World = AssetDatabase.LoadAssetAtPath<WorldData>(WorldEarthPath);

        if (links.Director == null) return "HubUnlockDirector not found: run Build Unlock Shots (D1) first.";
        if (links.Lock == null) return "HubLock Earth not found.";
        if (links.Landslide == null || links.Landslide.Keystone == null || links.Landslide.Pile == null) return "HubLandslide (with its Keystone and Pile) not found.";
        if (links.Platter == null) return "Slide_Platter not found.";
        if (links.Glow == null) return "The HubSocketGlow of the Earth lock was not found.";
        if (links.World == null) return WorldEarthPath + " not found.";

        foreach (DestructibleObject block in links.Landslide.Pile.GetComponentsInChildren<DestructibleObject>(true))
        {
            if (block == links.Landslide.Keystone || block.BreakEffect == null || links.RockVisual != null) continue;
            Transform visual = block.transform.Find("Visual");
            if (visual == null || visual.GetComponent<MeshRenderer>() == null || !block.BreakEffect.transform.IsChildOf(visual)) continue;
            links.RockVisual = visual;
            links.RockBurst = block.BreakEffect;
        }
        if (links.RockVisual == null) return "No block of the pile has a Visual with its break burst inside.";
        return null;
    }

    private static HubUnlockShot MakeEarth(EarthLinks links)
    {
        var root = new GameObject(EarthRootName);
        Undo.RegisterCreatedObjectUndo(root, "Build Unlock Shot");

        Vector3 up = Vector3.up;
        Vector3 along = new Vector3(1f, 0f, 1f).normalized;   // from the lobby to the Earth world, the line of the bridge
        Vector3 side = Vector3.Cross(up, along);              // to the right, looking at the world
        Vector3 At(float d, float s, float y) => along * d + side * s + up * y;

        // ---- the extra rocks ----
        var waveObject = new GameObject("Rock_Wave");
        waveObject.transform.SetParent(root.transform, false);
        HubRockWave wave = waveObject.AddComponent<HubRockWave>();
        var rocks = new Renderer[EarthRocks.Length];
        for (int i = 0; i < EarthRocks.Length; i++)
        {
            var data = EarthRocks[i];
            GameObject rock = Object.Instantiate(links.RockVisual.gameObject, waveObject.transform);
            rock.name = "Rock_" + i.ToString("00");
            rock.layer = 0;
            rock.transform.SetPositionAndRotation(At(data.d, data.side, data.y), Quaternion.Euler(data.tilt.x, 45f + data.tilt.y, data.tilt.z));
            rock.transform.localScale = data.size;
            rocks[i] = rock.GetComponent<MeshRenderer>();
            // the copy keeps only its mesh: no particle, and never a collider
            for (int c = rock.transform.childCount - 1; c >= 0; c--) Object.DestroyImmediate(rock.transform.GetChild(c).gameObject);
            foreach (Collider item in rock.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(item);
        }
        wave.Lock = links.Lock;
        wave.Rocks = rocks;
        wave.WaveSeconds = EarthWaveSeconds;

        // one burst for the platter and the rocks (the wave makes its copies at the start: a particle system is 5000 lines in the scene file)
        GameObject burst = Object.Instantiate(links.RockBurst.gameObject, root.transform);
        burst.name = "Break_Burst";
        burst.transform.SetPositionAndRotation(new Vector3(links.Platter.position.x, 1f, links.Platter.position.z), Quaternion.identity);
        foreach (ParticleSystem part in burst.GetComponentsInChildren<ParticleSystem>(true))
            part.transform.localScale = Vector3.one * (part.name == "Flash" ? 1f : EarthBurstScale);   // its white square stays small: no hard flash
        wave.Burst = burst.GetComponent<ParticleSystem>();

        Transform lightFrom = Point("Light_From", root.transform, new Vector3(74f, 0f, 74f), new Vector3(120f, 0f, 120f));

        // ---- the shot ----
        var shotObject = new GameObject("Shot_Earth");
        shotObject.transform.SetParent(root.transform, false);
        HubUnlockShot shot = shotObject.AddComponent<HubUnlockShot>();
        shot.Lock = links.Lock;
        shot.World = links.World;
        shot.Focus = Point("Focus", shotObject.transform, new Vector3(112f, 4f, 112f), new Vector3(160f, 4f, 160f));
        shot.Beats = new[]
        {
            new HubUnlockShot.Beat { Name = "Hit", Seconds = 0.4f },
            new HubUnlockShot.Beat { Name = "Fall", Seconds = 1.6f },
            new HubUnlockShot.Beat { Name = "Wave", Seconds = 2.4f },
            new HubUnlockShot.Beat { Name = "World", Seconds = 2.6f },
            new HubUnlockShot.Beat { Name = "Back", Seconds = 2f },
        };
        shot.ZapBeat = shot.CableBeat = shot.BuildBeat = -1;
        shot.Routes = new HubUnlockShot.CableRoute[0];
        shot.EarlyStart = links.Landslide;
        shot.WaveBeat = 2;
        shot.Wave = wave;
        shot.RevealBeat = 3;
        shot.RevealDelay = 0.1f;
        shot.TextDelay = 0.2f;
        shot.TextOutBeat = 4;
        shot.MaxTurnSpeed = 80f;   // the ball can hit the keystone with the player's camera looking anywhere

        Transform parent = shotObject.transform;
        Vector3 world = new Vector3(125f, 0f, 125f);         // the last point is high: the portal is seen over the ramparts
        shot.Keys = new[]
        {
            Key("Pile_1", parent, At(38f, 3f, 2.2f), At(55f, 0f, 4.5f), 55f, 1, 0.6f),
            Key("Pile_2", parent, At(41f, 2.6f, 2.5f), At(57f, 0f, 4f), 55f, 1, 1f),
            Key("Wave_1", parent, At(62f, 1.2f, 5f), At(92f, 0f, 2.5f), 58f, 2, 0.45f),
            Key("Wave_2", parent, At(88f, 0f, 9f), At(130f, 0f, 1f), 58f, 2, 1f),
            Key("World_1", parent, At(101f, 0f, 24f), world, 58f, 3, 0.5f),
            Key("World_2", parent, At(107f, 0f, 41f), world, 58f, 3, 1f),
        };

        // ---- the existing objects ----
        var slide = new SerializedObject(links.Landslide);
        slide.FindProperty("CollapseSpeed").floatValue = EarthCollapseSpeed;
        SerializedProperty riders = slide.FindProperty("Riders");
        riders.arraySize = 1;
        riders.GetArrayElementAtIndex(0).objectReferenceValue = links.Platter;
        slide.FindProperty("RiderBurst").objectReferenceValue = wave.Burst;
        slide.ApplyModifiedProperties();

        var hubLock = new SerializedObject(links.Lock);
        hubLock.FindProperty("HideDelay").floatValue = EarthHideDelay;
        hubLock.ApplyModifiedProperties();

        var glowSo = new SerializedObject(links.Glow);
        glowSo.FindProperty("SpreadFrom").objectReferenceValue = lightFrom;
        glowSo.FindProperty("SpreadSeconds").floatValue = EarthSpreadSeconds;
        glowSo.FindProperty("RiseTime").floatValue = EarthRiseTime;
        glowSo.ApplyModifiedProperties();

        EditorUtility.SetDirty(shot);
        EditorUtility.SetDirty(wave);
        return shot;
    }

    // ------------------------------------------------------------------
    // AIR: the dive
    // ------------------------------------------------------------------
    private const string AirRootName = "HubUnlock_Air";
    private const string WorldAirPath = "Assets/Data/Worlds/World_Air.asset";

    private const float AirGround = -25f;            // the top of the world's floor under the hole
    private const float AirFallTime = 1.2f;
    private const float AirSpreadSeconds = 1.6f;
    private const float AirRiseTime = 1.4f;

    private class AirLinks
    {
        public HubUnlockDirector Director;
        public HubLock Lock;
        public HubDropHatch Hatch;
        public HubSocketGlow Glow;
        public WorldData World;
        public HubArc Pulse;                         // the pulse of a shot already built (Fire): its look is copied
        public ParticleSystem Burst;                 // the break burst of a pin
        public HubCable[] Traces;                    // one per pin, same order as the lock's Blocks
        public float Distance;                       // from the lid to the floor
    }

    [MenuItem("Elemento/Hub/Build Unlock Shot (D2)/Air")]
    private static void BuildAir()
    {
        const string title = "Build Unlock Shot (D2): Air";
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(title, "Stop Play mode first.", "OK");
            return;
        }

        string problem = FindAir(out AirLinks links);
        if (problem != null)
        {
            EditorUtility.DisplayDialog(title, problem, "OK");
            return;
        }

        string list =
            "In " + EditorSceneManager.GetActiveScene().path + ":\n\n" +
            "CREATE scene objects under " + AirRootName + ":\n" +
            "  Shot_Air: HubUnlockShot (9 s, 5 beats, one route per pin), Focus, 3 pin points, 6 camera points, Pulse_Arc (copy of " + links.Pulse.name + ")\n" +
            "  Land_Burst (copy of a pin's break burst, bigger: the dust where the lid lands)\n" +
            "  Light_From (the floor under the hole)\n\n" +
            "CHANGE " + links.Hatch.name + " (HubDropHatch): Fall Time " + links.Hatch.FallTime + " -> " + AirFallTime + "; Fall Distance " + links.Hatch.FallDistance +
            " -> " + links.Distance + " (down to the floor); Wait For Shot on; Land Burst, Land Light\n" +
            "CHANGE " + links.Glow.name + " (HubSocketGlow): Spread From = Light_From; Spread Seconds " + AirSpreadSeconds + "; Rise Time " + links.Glow.RiseTime + " -> " + AirRiseTime + "\n" +
            "CHANGE " + links.Director.name + " (HubUnlockDirector): Shot_Air added to Shots; Test Shot = Shot_Air\n\n" +
            "Nothing is deleted, the other worlds are not touched. The scene is saved at the end.";

        if (!EditorUtility.DisplayDialog(title, list, "Build", "Cancel"))
            return;

        Undo.SetCurrentGroupName(title);
        int group = Undo.GetCurrentGroup();
        HubUnlockShot shot = MakeAir(links);
        AddShot(links.Director, shot);
        Undo.CollapseUndoOperations(group);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Selection.activeObject = shot.gameObject;
        Debug.Log(title + ": done.\n" + list);
    }

    private static string FindAir(out AirLinks links)
    {
        links = new AirLinks();
        if (!EditorSceneManager.GetActiveScene().path.EndsWith("HUB.unity")) return "Open HUB.unity first.";
        if (FindByName(AirRootName) != null) return "Already built (" + AirRootName + " is in the scene). Nothing was changed.";

        links.Director = Object.FindFirstObjectByType<HubUnlockDirector>(FindObjectsInactive.Include);
        foreach (HubLock hubLock in Object.FindObjectsByType<HubLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (hubLock.Id == "Air") links.Lock = hubLock;
        foreach (HubDropHatch hatch in Object.FindObjectsByType<HubDropHatch>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (links.Lock != null && hatch.Lock == links.Lock) links.Hatch = hatch;
        foreach (HubSocketGlow glow in Object.FindObjectsByType<HubSocketGlow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (links.Lock != null && glow.Lock == links.Lock) links.Glow = glow;
        links.World = AssetDatabase.LoadAssetAtPath<WorldData>(WorldAirPath);

        if (links.Director == null) return "HubUnlockDirector not found: run Build Unlock Shots (D1) first.";
        if (links.Lock == null || links.Lock.Blocks == null || links.Lock.Blocks.Length == 0) return "HubLock Air (with its pins in Blocks) not found.";
        if (links.Hatch == null || links.Hatch.Hatch == null) return "The HubDropHatch of the Air lock (with its Hatch) was not found.";
        if (links.Glow == null) return "The HubSocketGlow of the Air lock was not found.";
        if (links.World == null) return WorldAirPath + " not found.";

        foreach (HubUnlockShot shot in links.Director.Shots)
            if (shot != null && shot.Pulse != null && links.Pulse == null) links.Pulse = shot.Pulse;
        if (links.Pulse == null) return "No shot with a Pulse (Shot_Fire) was found.";

        HubCable[] cables = Object.FindObjectsByType<HubCable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        links.Traces = new HubCable[links.Lock.Blocks.Length];
        for (int i = 0; i < links.Traces.Length; i++)
        {
            DestructibleObject pin = links.Lock.Blocks[i];
            if (pin == null) return "An entry of the Blocks of the Air lock is empty.";
            foreach (HubCable cable in cables)
                if (cable.LitByBlock == pin && cable.Points != null && cable.Points.Length > 1) links.Traces[i] = cable;
            if (links.Traces[i] == null) return "No trace (HubCable with Lit By Block) for " + pin.name + ".";
            if (links.Burst == null) links.Burst = pin.BreakEffect;
        }
        if (links.Burst == null) return "No pin has a Break Effect.";

        Renderer lid = links.Hatch.Hatch.GetComponentInChildren<Renderer>(true);
        if (lid == null) return "The Air hatch has no Renderer.";
        links.Distance = Mathf.Round((lid.bounds.min.y - AirGround) * 100f) / 100f;
        return null;
    }

    private static HubUnlockShot MakeAir(AirLinks links)
    {
        var root = new GameObject(AirRootName);
        Undo.RegisterCreatedObjectUndo(root, "Build Unlock Shot");

        Vector3 up = Vector3.up;
        Vector3 hole = links.Hatch.Hatch.position;
        hole.y = 0f;                                          // the middle of the hole, on the lid
        Vector3 world = new Vector3(-125f, AirGround, -120f); // what the camera looks at under the lid

        // ---- the dust: a pin's burst, wide as the lid, more and bigger pieces ----
        GameObject burst = Object.Instantiate(links.Burst.gameObject, root.transform);
        burst.name = "Land_Burst";
        burst.transform.SetPositionAndRotation(hole + up * (AirGround + 0.5f), Quaternion.identity);
        foreach (ParticleSystem part in burst.GetComponentsInChildren<ParticleSystem>(true))
        {
            part.transform.localScale = Vector3.one;
            if (part.name == "Flash")
            {
                ParticleSystem.EmissionModule none = part.emission;   // its white square: no hard flash
                none.enabled = false;
                continue;
            }
            ParticleSystem.MainModule main = part.main;
            main.maxParticles = 90;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 13f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.8f);
            main.gravityModifier = 0.6f;
            ParticleSystem.EmissionModule emission = part.emission;
            emission.SetBurst(0, new ParticleSystem.Burst(0f, 80));
            ParticleSystem.ShapeModule shape = part.shape;
            shape.rotation = new Vector3(-90f, 0f, 0f);       // the pieces fly up
            shape.scale = new Vector3(8f, 8f, 0.5f);
            shape.randomDirectionAmount = 0.3f;
        }

        Transform lightFrom = Point("Light_From", root.transform, hole + up * AirGround, world);

        // ---- the shot ----
        var shotObject = new GameObject("Shot_Air");
        shotObject.transform.SetParent(root.transform, false);
        Transform parent = shotObject.transform;
        HubUnlockShot shot = shotObject.AddComponent<HubUnlockShot>();
        shot.Lock = links.Lock;
        shot.World = links.World;
        shot.Focus = Point("Focus", parent, new Vector3(-112f, -21f, -112f), new Vector3(-160f, -21f, -160f));
        shot.Beats = new[]
        {
            new HubUnlockShot.Beat { Name = "Pin", Seconds = 0.6f },
            new HubUnlockShot.Beat { Name = "Trace", Seconds = 1.4f },
            new HubUnlockShot.Beat { Name = "Dive", Seconds = 2.3f },
            new HubUnlockShot.Beat { Name = "World", Seconds = 2.7f },
            new HubUnlockShot.Beat { Name = "Back", Seconds = 2f },
        };
        shot.ZapBeat = 0;
        shot.ZapPointLate = 0.5f;
        shot.CableBeat = 1;
        shot.ChaseCable = false;
        shot.BuildBeat = -1;
        shot.HatchBeat = 2;
        shot.Hatch = links.Hatch;
        shot.RevealBeat = 3;
        shot.RevealDelay = 0.1f;
        shot.TextDelay = 0.2f;
        shot.TextOutBeat = 4;
        shot.MaxTurnSpeed = 80f;   // the pin can be slammed with the player's camera looking anywhere

        GameObject pulse = Object.Instantiate(links.Pulse.gameObject, parent);
        pulse.name = "Pulse_Arc";
        shot.Pulse = pulse.GetComponent<HubArc>();

        // The camera is over the hole and looks BACK at the pin: the trace runs toward it, and the look never has to turn around
        // for the dive (the pins are on the side of the world).
        shot.Routes = new HubUnlockShot.CableRoute[links.Traces.Length];
        for (int i = 0; i < links.Traces.Length; i++)
        {
            HubCable trace = links.Traces[i];
            Vector3 from = trace.transform.TransformPoint(trace.Points[0]);
            Vector3 to = trace.transform.TransformPoint(trace.Points[trace.Points.Length - 1]);
            Vector3 look = Vector3.Lerp(from, to, 0.4f);
            Vector3 back = hole - look;
            back.y = 0f;
            shot.Routes[i] = new HubUnlockShot.CableRoute
            {
                Block = links.Lock.Blocks[i],
                Trace = trace,
                ZapPoint = Point("Pin_" + (i + 1), parent, hole + back.normalized * 0.5f + up * 6.5f, look),
                ZapFieldOfView = 55f,
            };
        }

        // down through the hole and back up: always 2 u or more from its edges (8 x 8), 5 u or more behind the lid
        shot.Keys = new[]
        {
            Key("Hole_Top", parent, hole + new Vector3(1.4f, 8f, 1.4f), hole + new Vector3(-1.24f, 0f, -1.24f), 58f, 1, 1f),
            Key("Dive_1", parent, hole + new Vector3(1.3f, 0.8f, 1.3f), hole + new Vector3(-4f, -24f, -4f), 60f, 2, 0.5f),
            Key("Dive_2", parent, hole + new Vector3(0.4f, -7f, 0.4f), hole + new Vector3(-30f, -24f, -28f), 60f, 2, 1f),
            Key("World_1", parent, hole + new Vector3(-0.4f, -8.4f, -0.4f), world + up * 4f, 60f, 3, 0.5f),
            Key("World_2", parent, hole + new Vector3(-0.6f, -8.4f, -0.6f), world + up * 5f, 60f, 3, 1f),
            Key("Back_Up", parent, hole + new Vector3(0f, 3.5f, 0f), hole + new Vector3(-10f, 1f, -10f), 58f, 4, 0.5f),
        };
        shot.Keys[shot.Keys.Length - 1].PlaceOnly = true;   // the view turns to the ball during the whole way back

        // ---- the existing objects ----
        var hatchSo = new SerializedObject(links.Hatch);
        hatchSo.FindProperty("FallTime").floatValue = AirFallTime;
        hatchSo.FindProperty("FallDistance").floatValue = links.Distance;
        hatchSo.FindProperty("WaitForShot").boolValue = true;
        hatchSo.FindProperty("LandBurst").objectReferenceValue = burst.GetComponent<ParticleSystem>();
        hatchSo.FindProperty("LandLight").floatValue = 0.6f;
        hatchSo.ApplyModifiedProperties();

        var glowSo = new SerializedObject(links.Glow);
        glowSo.FindProperty("SpreadFrom").objectReferenceValue = lightFrom;
        glowSo.FindProperty("SpreadSeconds").floatValue = AirSpreadSeconds;
        glowSo.FindProperty("RiseTime").floatValue = AirRiseTime;
        glowSo.ApplyModifiedProperties();

        EditorUtility.SetDirty(shot);
        return shot;
    }

    // ------------------------------------------------------------------
    // WATER: the wave
    // ------------------------------------------------------------------
    private const string WaterRootName = "HubUnlock_Water";
    private const string WorldWaterPath = "Assets/Data/Worlds/World_Water.asset";
    private const string RingMaterialPath = "Assets/ART/Materials/Tutorial/M_Ceremony_Shockwave.mat";   // an existing wave of light, not changed

    private const int WaterSegments = 18;
    private const float WaterSpreadSeconds = 1.7f;
    private const float WaterRiseTime = 1.3f;
    private const float WaterRingSize = 70f;         // its last diameter

    private class WaterLinks
    {
        public HubUnlockDirector Director;
        public HubLock Lock;
        public Transform Pad;
        public Transform Bridge;
        public BoxCollider BridgeBox;
        public MeshRenderer BridgeVisual;
        public HubSocketGlow Glow;
        public WorldData World;
        public Material Ring;
    }

    [MenuItem("Elemento/Hub/Build Unlock Shot (D2)/Water")]
    private static void BuildWater()
    {
        const string title = "Build Unlock Shot (D2): Water";
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(title, "Stop Play mode first.", "OK");
            return;
        }

        string problem = FindWater(out WaterLinks links);
        if (problem != null)
        {
            EditorUtility.DisplayDialog(title, problem, "OK");
            return;
        }

        string list =
            "In " + EditorSceneManager.GetActiveScene().path + ":\n\n" +
            "CREATE scene objects under " + WaterRootName + ":\n" +
            "  Shot_Water: HubUnlockShot (9 s, 4 beats), Focus, 6 camera points\n" +
            "  Bridge_Build: HubBridgeBuild on the pose of " + links.Bridge.name + ", " + WaterSegments + " segments from the top to the lobby (cube, same material, no collider)\n" +
            "  Slam_Ring: HubPulseRing on a flat quad over the pad (material " + links.Ring.name + ", not changed)\n" +
            "  Light_From (the pad)\n\n" +
            "CHANGE " + links.Glow.name + " (HubSocketGlow): Spread From = Light_From; Spread Seconds " + WaterSpreadSeconds + "; Rise Time " + links.Glow.RiseTime + " -> " + WaterRiseTime + "\n" +
            "CHANGE " + links.Director.name + " (HubUnlockDirector): Shot_Water added to Shots; Test Shot = Shot_Water\n\n" +
            "Nothing is deleted, the other worlds are not touched. The scene is saved at the end.";

        if (!EditorUtility.DisplayDialog(title, list, "Build", "Cancel"))
            return;

        Undo.SetCurrentGroupName(title);
        int group = Undo.GetCurrentGroup();
        HubUnlockShot shot = MakeWater(links);
        AddShot(links.Director, shot);
        Undo.CollapseUndoOperations(group);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Selection.activeObject = shot.gameObject;
        Debug.Log(title + ": done.\n" + list);
    }

    private static string FindWater(out WaterLinks links)
    {
        links = new WaterLinks();
        if (!EditorSceneManager.GetActiveScene().path.EndsWith("HUB.unity")) return "Open HUB.unity first.";
        if (FindByName(WaterRootName) != null) return "Already built (" + WaterRootName + " is in the scene). Nothing was changed.";

        links.Director = Object.FindFirstObjectByType<HubUnlockDirector>(FindObjectsInactive.Include);
        foreach (HubLock hubLock in Object.FindObjectsByType<HubLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (hubLock.Id == "Water") links.Lock = hubLock;
        foreach (HubSocketGlow glow in Object.FindObjectsByType<HubSocketGlow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (links.Lock != null && glow.Lock == links.Lock) links.Glow = glow;
        links.World = AssetDatabase.LoadAssetAtPath<WorldData>(WorldWaterPath);

        if (links.Director == null) return "HubUnlockDirector not found: run Build Unlock Shots (D1) first.";
        if (links.Lock == null || links.Lock.Contacts == null || links.Lock.Contacts.Length == 0 || links.Lock.Contacts[0] == null)
            return "HubLock Water (with its pad in Contacts) not found.";
        if (links.Glow == null) return "The HubSocketGlow of the Water lock was not found.";
        if (links.World == null) return WorldWaterPath + " not found.";

        links.Pad = links.Lock.Contacts[0].transform;
        foreach (GameObject item in links.Lock.ShowWhenOpen ?? new GameObject[0])
            if (item != null && item.name == "Bridge_Water") links.Bridge = item.transform;
        Transform visual = links.Bridge != null ? links.Bridge.Find("Visual") : null;
        if (visual != null) links.BridgeVisual = visual.GetComponent<MeshRenderer>();
        if (links.Bridge != null) links.BridgeBox = links.Bridge.GetComponent<BoxCollider>();
        if (links.BridgeBox == null || links.BridgeVisual == null) return "Bridge_Water (with its BoxCollider and Visual) is not in Show When Open of the Water lock.";

        links.Ring = AssetDatabase.LoadAssetAtPath<Material>(RingMaterialPath);
        if (links.Ring == null) return RingMaterialPath + " not found.";
        return null;
    }

    private static HubUnlockShot MakeWater(WaterLinks links)
    {
        var root = new GameObject(WaterRootName);
        Undo.RegisterCreatedObjectUndo(root, "Build Unlock Shot");

        Vector3 up = Vector3.up;
        Vector3 along = new Vector3(1f, 0f, -1f).normalized;   // from the lobby to the Water world
        Vector3 side = new Vector3(1f, 0f, 1f).normalized;     // toward the bridge and the empty side behind it (the climb is on the other one)
        Vector3 At(float d, float s, float y) => along * d + side * s + up * y;

        // ---- the bridge build, on the pose of the slab: the first segment is the one at the top ----
        Transform slab = links.Bridge;
        BoxCollider box = links.BridgeBox;
        var buildObject = new GameObject("Bridge_Build");
        buildObject.transform.SetParent(root.transform, false);
        buildObject.transform.SetPositionAndRotation(slab.TransformPoint(box.center), slab.rotation);
        HubBridgeBuild build = buildObject.AddComponent<HubBridgeBuild>();

        Mesh mesh = links.BridgeVisual.GetComponent<MeshFilter>().sharedMesh;
        var segments = new Renderer[WaterSegments];
        float length = box.size.z / WaterSegments;
        for (int i = 0; i < WaterSegments; i++)
        {
            var segment = new GameObject("Segment_" + i.ToString("00"));
            segment.transform.SetParent(buildObject.transform, false);
            segment.transform.localPosition = new Vector3(0f, 0f, box.size.z * 0.5f - length * (i + 0.5f));
            segment.transform.localScale = new Vector3(box.size.x, box.size.y, length);
            segment.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = segment.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = links.BridgeVisual.sharedMaterials;
            renderer.shadowCastingMode = links.BridgeVisual.shadowCastingMode;
            renderer.receiveShadows = links.BridgeVisual.receiveShadows;
            renderer.enabled = false;
            segments[i] = renderer;
        }

        build.Lock = links.Lock;
        build.Slab = slab;
        build.SlabRenderer = links.BridgeVisual;
        build.SlabCollider = box;
        build.Segments = segments;
        build.Wires = new HubCable[0];
        build.Glow = links.Glow;
        build.FlyFrom = Quaternion.Inverse(slab.rotation) * (Vector3.down * 9f);   // straight from below, the slab is tilted
        build.AlternateSides = false;
        build.FlyTurn = 0f;
        build.FlyTime = 1f;              // about 9 segments move together: a wave, not a row of clicks
        build.Overshoot = 0.05f;
        build.Rhythm = 0.8f;
        build.FlyLight = 0.6f;
        build.HoldLight = 0.35f;
        build.LockFlash = 0.35f;
        build.FlashFade = 0.8f;
        build.LockLightStrength = 0f;    // only 2 lights for so many segments: they would cut each other
        build.SwapDelay = 2.2f;          // after the bridge has its full light: the swap cannot be seen
        build.LockSound = SfxType.RechargeReturn;
        build.SparksPerLock = 0;

        // ---- the ring: flat on the ground, a little above the landing and its lip ----
        GameObject ringObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
        ringObject.name = "Slam_Ring";
        Object.DestroyImmediate(ringObject.GetComponent<Collider>());   // decoration only
        ringObject.transform.SetParent(root.transform, false);
        ringObject.transform.SetPositionAndRotation(new Vector3(links.Pad.position.x, links.Pad.position.y - 0.15f, links.Pad.position.z), Quaternion.Euler(90f, 0f, 0f));
        ringObject.transform.localScale = new Vector3(WaterRingSize, WaterRingSize, 1f);
        MeshRenderer ringRenderer = ringObject.GetComponent<MeshRenderer>();
        ringRenderer.sharedMaterial = links.Ring;
        ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ringRenderer.receiveShadows = false;
        ringRenderer.enabled = false;
        ringObject.AddComponent<HubPulseRing>().Lock = links.Lock;

        Transform lightFrom = Point("Light_From", root.transform, links.Pad.position, At(160f, 0f, 20f));

        // ---- the shot ----
        var shotObject = new GameObject("Shot_Water");
        shotObject.transform.SetParent(root.transform, false);
        Transform parent = shotObject.transform;
        HubUnlockShot shot = shotObject.AddComponent<HubUnlockShot>();
        shot.Lock = links.Lock;
        shot.World = links.World;
        shot.Focus = Point("Focus", parent, new Vector3(120f, 24f, -120f), new Vector3(160f, 24f, -160f));
        shot.Beats = new[]
        {
            new HubUnlockShot.Beat { Name = "Slam", Seconds = 0.8f },
            new HubUnlockShot.Beat { Name = "Bridge", Seconds = 2.8f },
            new HubUnlockShot.Beat { Name = "World", Seconds = 3.4f },
            new HubUnlockShot.Beat { Name = "Back", Seconds = 2f },
        };
        shot.ZapBeat = shot.CableBeat = -1;
        shot.Routes = new HubUnlockShot.CableRoute[0];
        shot.BuildBeat = 1;
        shot.Build = build;
        shot.RevealBeat = 2;
        shot.RevealDelay = 0.5f;   // the camera has turned back to the world
        shot.TextDelay = 0.2f;
        shot.TextOutBeat = 3;
        shot.MaxTurnSpeed = 80f;   // the pad can be slammed with the player's camera looking anywhere

        // d = along the diagonal of the world (the pad: 98), s = to the side (the bridge: 10), y
        Vector3 world = new Vector3(142f, 18f, -140f);
        shot.Keys = new[]
        {
            Key("Slam_1", parent, At(88f, 22f, 31f), At(96f, 4f, 19f), 56f, 1, 0.08f),
            Key("Bridge_1", parent, At(84f, 42f, 27f), At(82f, 10f, 13f), 58f, 1, 0.45f),
            Key("Bridge_2", parent, At(70f, 46f, 21f), At(60f, 10f, 8f), 58f, 1, 0.86f),
            Key("Turn", parent, At(86f, 36f, 29f), At(106f, 12f, 21f), 58f, 2, 0.17f),
            Key("World_1", parent, At(114f, 12f, 36f), world, 58f, 2, 0.55f),
            Key("World_2", parent, At(134f, 2f, 42f), world, 58f, 2, 1f),
        };

        // ---- the existing objects ----
        var glowSo = new SerializedObject(links.Glow);
        glowSo.FindProperty("SpreadFrom").objectReferenceValue = lightFrom;
        glowSo.FindProperty("SpreadSeconds").floatValue = WaterSpreadSeconds;
        glowSo.FindProperty("RiseTime").floatValue = WaterRiseTime;
        glowSo.ApplyModifiedProperties();

        EditorUtility.SetDirty(shot);
        EditorUtility.SetDirty(build);
        return shot;
    }

    // ------------------------------------------------------------------
    // CORE: the machine is whole
    // ------------------------------------------------------------------
    private const string CoreRootName = "HubUnlock_Core";
    private const string WorldCorePath = "Assets/Data/Worlds/World_Core.asset";

    private const float CoreRiseTime = 2.4f;
    private const float CoreRingSize = 90f;          // its last diameter (the ceiling: 50 x 50)
    private const float CoreRingSeconds = 3.2f;
    private static readonly Color CorePurple = new Color(0.7f, 0.25f, 1f, 1f);

    private class CoreLinks
    {
        public HubUnlockDirector Director;
        public HubLock Lock;
        public Transform Contact;
        public Transform Cube;                       // the lit Core face of the CPU cube
        public HubSocketGlow Glow;
        public WorldData World;
        public Material Ring;
        public ParticleSystem Burst;                 // the break burst of an Air pin: copied
    }

    [MenuItem("Elemento/Hub/Build Unlock Shot (D2)/Core")]
    private static void BuildCore()
    {
        const string title = "Build Unlock Shot (D2): Core";
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(title, "Stop Play mode first.", "OK");
            return;
        }

        string problem = FindCore(out CoreLinks links);
        if (problem != null)
        {
            EditorUtility.DisplayDialog(title, problem, "OK");
            return;
        }

        string list =
            "In " + EditorSceneManager.GetActiveScene().path + ":\n\n" +
            "CREATE scene objects under " + CoreRootName + ":\n" +
            "  Shot_Core: HubUnlockShot (9 s, 4 beats), Focus, Cube_Glow, 7 camera points\n" +
            "  Contact_Ring: HubPulseRing on a flat quad under the ceiling (material " + links.Ring.name + ", not changed)\n" +
            "  Contact_Burst (copy of a pin's break burst, purple)\n\n" +
            "CHANGE " + links.Lock.name + " (HubLock): Open Effect = Contact_Burst\n" +
            "CHANGE " + links.Glow.name + " (HubSocketGlow): Rise Time " + links.Glow.RiseTime + " -> " + CoreRiseTime + "; Open Flash " + links.Glow.OpenFlash + " -> 0 (the ceiling is one slab: the ring's light makes the wave)\n" +
            "CHANGE " + links.Director.name + " (HubUnlockDirector): Shot_Core added to Shots; Test Shot = Shot_Core\n\n" +
            "Nothing is deleted, the other worlds, the shaft and the gravity are not touched. The scene is saved at the end.";

        if (!EditorUtility.DisplayDialog(title, list, "Build", "Cancel"))
            return;

        Undo.SetCurrentGroupName(title);
        int group = Undo.GetCurrentGroup();
        HubUnlockShot shot = MakeCore(links);
        AddShot(links.Director, shot);
        Undo.CollapseUndoOperations(group);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Selection.activeObject = shot.gameObject;
        Debug.Log(title + ": done.\n" + list);
    }

    private static string FindCore(out CoreLinks links)
    {
        links = new CoreLinks();
        if (!EditorSceneManager.GetActiveScene().path.EndsWith("HUB.unity")) return "Open HUB.unity first.";
        if (FindByName(CoreRootName) != null) return "Already built (" + CoreRootName + " is in the scene). Nothing was changed.";

        links.Director = Object.FindFirstObjectByType<HubUnlockDirector>(FindObjectsInactive.Include);
        HubLock air = null;
        foreach (HubLock hubLock in Object.FindObjectsByType<HubLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (hubLock.Id == "Core") links.Lock = hubLock;
            if (hubLock.Id == "Air") air = hubLock;
        }
        foreach (HubSocketGlow glow in Object.FindObjectsByType<HubSocketGlow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (links.Lock != null && glow.Lock == links.Lock) links.Glow = glow;
        links.World = AssetDatabase.LoadAssetAtPath<WorldData>(WorldCorePath);

        if (links.Director == null) return "HubUnlockDirector not found: run Build Unlock Shots (D1) first.";
        if (links.Lock == null || links.Lock.Contacts == null || links.Lock.Contacts.Length == 0 || links.Lock.Contacts[0] == null)
            return "HubLock Core (with its contact in Contacts) not found.";
        if (links.Lock.OpenEffect != null) return "The Core lock already has an Open Effect (" + links.Lock.OpenEffect.name + "): it would be replaced. Nothing was changed.";
        if (links.Glow == null) return "The HubSocketGlow of the Core lock was not found.";
        if (links.World == null) return WorldCorePath + " not found.";

        links.Contact = links.Lock.Contacts[0].transform;
        foreach (GameObject item in links.Lock.ShowOnReveal ?? new GameObject[0])
            if (item != null && item.name == "Face_Core_Lit") links.Cube = item.transform;
        if (links.Cube == null) return "Face_Core_Lit is not in Show On Reveal of the Core lock.";

        links.Ring = AssetDatabase.LoadAssetAtPath<Material>(RingMaterialPath);
        if (links.Ring == null) return RingMaterialPath + " not found.";

        if (air != null && air.Blocks != null)
            foreach (DestructibleObject pin in air.Blocks)
                if (pin != null && links.Burst == null) links.Burst = pin.BreakEffect;
        if (links.Burst == null) return "No pin of the Air lock has a Break Effect (it is copied for the burst of the contact).";
        return null;
    }

    private static HubUnlockShot MakeCore(CoreLinks links)
    {
        var root = new GameObject(CoreRootName);
        Undo.RegisterCreatedObjectUndo(root, "Build Unlock Shot");

        Vector3 up = Vector3.up;
        Vector3 contact = links.Contact.position;
        contact.y = links.Contact.GetComponent<Collider>().bounds.max.y;   // the ceiling

        // ---- the burst: a pin's, purple, its pieces fall away from the ceiling ----
        GameObject burst = Object.Instantiate(links.Burst.gameObject, root.transform);
        burst.name = "Contact_Burst";
        burst.transform.SetPositionAndRotation(contact - up * 0.3f, Quaternion.identity);
        foreach (ParticleSystem part in burst.GetComponentsInChildren<ParticleSystem>(true))
        {
            part.transform.localScale = Vector3.one;
            if (part.name == "Flash")
            {
                ParticleSystem.EmissionModule none = part.emission;   // its white square: no hard flash
                none.enabled = false;
                continue;
            }
            ParticleSystem.MainModule main = part.main;
            main.maxParticles = 50;
            main.startColor = CorePurple;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 10f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.gravityModifier = 0.4f;
            ParticleSystem.EmissionModule emission = part.emission;
            emission.SetBurst(0, new ParticleSystem.Burst(0f, 40));
            ParticleSystem.ShapeModule shape = part.shape;
            shape.rotation = new Vector3(90f, 0f, 0f);        // the pieces fly down
            shape.scale = new Vector3(1.5f, 1.5f, 0.3f);
            shape.randomDirectionAmount = 0.35f;
        }

        // ---- the ring: flat under the ceiling, its light grows over the slab ----
        GameObject ringObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
        ringObject.name = "Contact_Ring";
        Object.DestroyImmediate(ringObject.GetComponent<Collider>());   // decoration only
        ringObject.transform.SetParent(root.transform, false);
        ringObject.transform.SetPositionAndRotation(contact - up * 0.15f, Quaternion.Euler(-90f, 0f, 0f));
        ringObject.transform.localScale = new Vector3(CoreRingSize, CoreRingSize, 1f);
        MeshRenderer ringRenderer = ringObject.GetComponent<MeshRenderer>();
        ringRenderer.sharedMaterial = links.Ring;
        ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ringRenderer.receiveShadows = false;
        ringRenderer.enabled = false;
        HubPulseRing ring = ringObject.AddComponent<HubPulseRing>();
        ring.Lock = links.Lock;
        ring.Seconds = CoreRingSeconds;
        ring.Color = new Color(1.4f, 0.35f, 2.4f);
        ring.Strength = 0.3f;
        ring.LightFollowsRing = true;
        ring.LightRadius = 60f;
        ring.LightStrength = 1f;

        // ---- the shot ----
        var shotObject = new GameObject("Shot_Core");
        shotObject.transform.SetParent(root.transform, false);
        Transform parent = shotObject.transform;
        HubUnlockShot shot = shotObject.AddComponent<HubUnlockShot>();
        shot.Lock = links.Lock;
        shot.World = links.World;
        shot.Focus = Point("Focus", parent, new Vector3(-16f, 75f, -16f), new Vector3(-16f, 58f, -16.1f));   // over the ceiling: a soft light, no pop
        shot.Beats = new[]
        {
            new HubUnlockShot.Beat { Name = "Contact", Seconds = 0.8f },
            new HubUnlockShot.Beat { Name = "Core", Seconds = 2.7f },
            new HubUnlockShot.Beat { Name = "Lobby", Seconds = 3.2f },
            new HubUnlockShot.Beat { Name = "Back", Seconds = 2.3f },
        };
        shot.ZapBeat = shot.CableBeat = shot.BuildBeat = -1;
        shot.Routes = new HubUnlockShot.CableRoute[0];
        shot.RevealBeat = 1;
        shot.RevealDelay = 0.2f;
        shot.TextDelay = 3.8f;     // the card shows with the lobby
        shot.TextOutBeat = 3;
        shot.MaxTurnSpeed = 80f;   // the contact can be touched with the player's camera looking anywhere
        shot.GlowBeat = 2;
        shot.GlowDelay = 0.8f;
        shot.GlowPlace = Point("Cube_Glow", parent, links.Cube.position + up * 0.5f, links.Cube.position + up * 0.5f + Vector3.forward);

        // The look goes up, level, down, and back the same way: always from the same side, the horizon never rolls
        Vector3 cube = new Vector3(0f, 5f, 0f);
        shot.Keys = new[]
        {
            Key("Contact_1", parent, new Vector3(17f, 51f, 0f), new Vector3(9f, 60f, 9f), 56f, 1, 0.1f),
            Key("Core_1", parent, new Vector3(21f, 42f, -15f), new Vector3(3f, 60f, 3f), 58f, 1, 0.55f),
            Key("Core_2", parent, new Vector3(23f, 33f, -23f), new Vector3(-1f, 59f, -1f), 60f, 1, 1f),
            Key("Level", parent, new Vector3(25f, 26f, -26f), new Vector3(0f, 26f, 0f), 58f, 2, 0.26f),
            Key("Lobby_1", parent, new Vector3(24f, 22f, -25f), cube, 54f, 2, 0.52f),
            Key("Lobby_2", parent, new Vector3(21f, 20f, -26f), cube, 52f, 2, 0.86f),
            Key("Back_Level", parent, new Vector3(15f, 44f, -9f), new Vector3(0f, 44f, 6f), 56f, 3, 0.42f),
        };
        shot.Keys[3].PlaceOnly = true;
        shot.Keys[shot.Keys.Length - 1].PlaceOnly = true;   // the view turns to the ball during the whole way back

        // ---- the existing objects ----
        var lockSo = new SerializedObject(links.Lock);
        lockSo.FindProperty("OpenEffect").objectReferenceValue = burst.GetComponent<ParticleSystem>();
        lockSo.ApplyModifiedProperties();

        var glowSo = new SerializedObject(links.Glow);
        glowSo.FindProperty("RiseTime").floatValue = CoreRiseTime;
        glowSo.FindProperty("OpenFlash").floatValue = 0f;
        glowSo.ApplyModifiedProperties();

        EditorUtility.SetDirty(shot);
        return shot;
    }

    // one more shot in the director's list (the others stay as they are)
    private static void AddShot(HubUnlockDirector director, HubUnlockShot shot)
    {
        var so = new SerializedObject(director);
        SerializedProperty shots = so.FindProperty("Shots");
        shots.arraySize++;
        shots.GetArrayElementAtIndex(shots.arraySize - 1).objectReferenceValue = shot;
        so.FindProperty("TestShot").objectReferenceValue = shot;
        so.ApplyModifiedProperties();
    }
}
#endif
