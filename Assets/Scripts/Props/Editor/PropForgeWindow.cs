using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Elemento/Prop Forge:
// 1. Forge tab: pick PropRecipe assets, preview CREATE vs SKIP, confirm dialog, generate prefabs (never overwrites).
// 2. Scatter Brush tab: click-only Scene View painting into PROPS_SCATTER with random Z in band, scale & rotation ranges.
public class PropForgeWindow : EditorWindow
{
    private const string DefaultPalettePath = "Assets/Data/Props/PropWorldPalette.asset";
    private const string SharedPrefabsRoot = "Assets/Prefabs/Props";
    private const string ScatterRootName = "PROPS_SCATTER";

    private int _tabIndex;
    private readonly string[] _tabs = { "Forge Prefabs", "Scatter Brush" };

    // Forge tab state
    private PropWorldPalette _palette;
    private readonly List<PropRecipe> _recipes = new List<PropRecipe>();
    private readonly List<bool> _selected = new List<bool>();
    private Vector2 _forgeScroll;

    // Scatter tab state
    private bool _brushActive;
    private PropBand _scatterBand = PropBand.Mid;
    private PropWorld _scatterWorld = PropWorld.Fire;
    private bool _applyWorldOnPlace = true;
    private float _minZ = 6f;
    private float _maxZ = 20f;
    private float _minScale = 0.85f;
    private float _maxScale = 1.2f;
    private float _minRotY = -10f;
    private float _maxRotY = 10f;
    private float _minRotZ = 0f;
    private float _maxRotZ = 0f;
    private int _maxPerBand = 40;
    private readonly List<GameObject> _brushPrefabs = new List<GameObject>();
    private Vector2 _scatterScroll;

    [MenuItem("Elemento/Prop Forge")]
    public static void Open()
    {
        PropForgeWindow win = GetWindow<PropForgeWindow>("Prop Forge");
        win.minSize = new Vector2(440f, 480f);
    }

    private void OnEnable()
    {
        if (_palette == null)
            _palette = AssetDatabase.LoadAssetAtPath<PropWorldPalette>(DefaultPalettePath);

        RefreshRecipes();
        ApplyBandZDefaults(_scatterBand);
        SceneView.duringSceneGui += OnSceneGUI;
    }

    private void OnDisable()
    {
        _brushActive = false;
        SceneView.duringSceneGui -= OnSceneGUI;
    }

    private void OnGUI()
    {
        _palette = (PropWorldPalette)EditorGUILayout.ObjectField("World Palette", _palette, typeof(PropWorldPalette), false);
        EditorGUILayout.Space(4f);

        _tabIndex = GUILayout.Toolbar(_tabIndex, _tabs);
        EditorGUILayout.Space(6f);

        if (_tabIndex == 0)
            DrawForgeTab();
        else
            DrawScatterTab();
    }

    private void DrawForgeTab()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Refresh Recipes"))
                RefreshRecipes();
            if (GUILayout.Button("Select All"))
                SetAllSelected(true);
            if (GUILayout.Button("Select None"))
                SetAllSelected(false);
        }

        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField($"Recipes Found: {_recipes.Count}", EditorStyles.boldLabel);

        _forgeScroll = EditorGUILayout.BeginScrollView(_forgeScroll);
        for (int i = 0; i < _recipes.Count; i++)
        {
            PropRecipe recipe = _recipes[i];
            if (recipe == null) continue;

            string outPath = GetPrefabPath(recipe);
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(outPath) != null;

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                _selected[i] = EditorGUILayout.Toggle(_selected[i], GUILayout.Width(18f));
                EditorGUILayout.LabelField(recipe.PrefabName, EditorStyles.boldLabel, GUILayout.Width(180f));
                EditorGUILayout.LabelField($"{recipe.Band} / {recipe.ShapeType}", GUILayout.Width(140f));

                Color prev = GUI.color;
                GUI.color = exists ? new Color(1f, 0.8f, 0.35f) : new Color(0.45f, 1f, 0.55f);
                EditorGUILayout.LabelField(exists ? "SKIP (exists)" : "CREATE", EditorStyles.miniBoldLabel);
                GUI.color = prev;
            }
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space(6f);
        GUI.enabled = _palette != null && _recipes.Count > 0;
        if (GUILayout.Button("Forge Selected Prefabs", GUILayout.Height(30f)))
            ForgeSelectedWithConfirm();
        GUI.enabled = true;
    }

    private void DrawScatterTab()
    {
        EditorGUILayout.HelpBox(
            "Click-only brush: enable Brush Active, then Left-Click in the Scene View to place a random prefab from the list under PROPS_SCATTER.",
            MessageType.Info);

        Color prevBg = GUI.backgroundColor;
        GUI.backgroundColor = _brushActive ? new Color(0.4f, 0.95f, 0.5f) : prevBg;
        if (GUILayout.Button(_brushActive ? "Brush Active (Click Scene View) — Stop" : "Start Scatter Brush", GUILayout.Height(28f)))
        {
            _brushActive = !_brushActive;
            SceneView.RepaintAll();
        }
        GUI.backgroundColor = prevBg;

        EditorGUILayout.Space(6f);
        PropBand newBand = (PropBand)EditorGUILayout.EnumPopup("Depth Band", _scatterBand);
        if (newBand != _scatterBand)
        {
            _scatterBand = newBand;
            ApplyBandZDefaults(_scatterBand);
        }

        _minZ = EditorGUILayout.FloatField("Min Z", _minZ);
        _maxZ = EditorGUILayout.FloatField("Max Z", _maxZ);
        _minScale = EditorGUILayout.FloatField("Min Scale", _minScale);
        _maxScale = EditorGUILayout.FloatField("Max Scale", _maxScale);
        _minRotY = EditorGUILayout.FloatField("Min Rot Y", _minRotY);
        _maxRotY = EditorGUILayout.FloatField("Max Rot Y", _maxRotY);
        _minRotZ = EditorGUILayout.FloatField("Min Rot Z", _minRotZ);
        _maxRotZ = EditorGUILayout.FloatField("Max Rot Z", _maxRotZ);

        _applyWorldOnPlace = EditorGUILayout.Toggle("Apply World Palette", _applyWorldOnPlace);
        if (_applyWorldOnPlace)
            _scatterWorld = (PropWorld)EditorGUILayout.EnumPopup("World", _scatterWorld);

        _maxPerBand = Mathf.Max(1, EditorGUILayout.IntField("Max per band", _maxPerBand));
        int currentBandCount = CountScatteredInBand(_scatterBand, _minZ, _maxZ);
        Color prevCountColor = GUI.color;
        GUI.color = currentBandCount >= _maxPerBand ? new Color(1f, 0.45f, 0.45f) : new Color(0.6f, 0.95f, 0.7f);
        EditorGUILayout.LabelField($"Current in {_scatterBand} band: {currentBandCount} / {_maxPerBand}", EditorStyles.boldLabel);
        GUI.color = prevCountColor;

        EditorGUILayout.Space(6f);
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("Brush Prefabs", EditorStyles.boldLabel);
            if (GUILayout.Button("+", GUILayout.Width(28f)))
                _brushPrefabs.Add(null);
            if (GUILayout.Button("Load Props Folder", GUILayout.Width(130f)))
                LoadPrefabsFromPropsFolder();
        }

        _scatterScroll = EditorGUILayout.BeginScrollView(_scatterScroll);
        for (int i = _brushPrefabs.Count - 1; i >= 0; i--)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                _brushPrefabs[i] = (GameObject)EditorGUILayout.ObjectField(_brushPrefabs[i], typeof(GameObject), false);
                if (GUILayout.Button("X", GUILayout.Width(24f)))
                    _brushPrefabs.RemoveAt(i);
            }
        }
        EditorGUILayout.EndScrollView();
    }

    private void OnSceneGUI(SceneView sceneView)
    {
        if (!_brushActive)
            return;

        Event e = Event.current;
        if (e == null) return;

        // Only place on deliberate left click (no Alt camera orbit, no drag)
        if (e.type == EventType.MouseDown && e.button == 0 && !e.alt && !e.control && !e.shift)
        {
            GameObject prefab = PickRandomValidPrefab();
            if (prefab != null)
            {
                float targetZ = Random.Range(Mathf.Min(_minZ, _maxZ), Mathf.Max(_minZ, _maxZ));
                Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                Plane zPlane = new Plane(Vector3.forward, new Vector3(0f, 0f, targetZ));

                if (zPlane.Raycast(ray, out float enter))
                {
                    Vector3 hitPos = ray.GetPoint(enter);
                    PlaceScatteredProp(prefab, hitPos);
                    e.Use();
                }
            }
        }
        else if (e.type == EventType.Layout)
        {
            HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
        }
    }

    private void PlaceScatteredProp(GameObject prefab, Vector3 worldPos)
    {
        float rotY = Random.Range(Mathf.Min(_minRotY, _maxRotY), Mathf.Max(_minRotY, _maxRotY));
        float rotZ = Random.Range(Mathf.Min(_minRotZ, _maxRotZ), Mathf.Max(_minRotZ, _maxRotZ));
        float scale = Random.Range(Mathf.Max(0.1f, Mathf.Min(_minScale, _maxScale)), Mathf.Max(0.1f, Mathf.Max(_minScale, _maxScale)));

        PlaceScatteredProp(
            prefab,
            worldPos,
            _scatterBand,
            _scatterWorld,
            _applyWorldOnPlace ? _palette : null,
            _maxPerBand,
            _minZ,
            _maxZ,
            Quaternion.Euler(0f, rotY, rotZ),
            scale);
        Repaint();
    }

    public static GameObject PlaceScatteredProp(
        GameObject prefab,
        Vector3 worldPos,
        PropBand band,
        PropWorld world,
        PropWorldPalette palette,
        int maxPerBand,
        float bandMinZ,
        float bandMaxZ,
        Quaternion rotation,
        float scale)
    {
        if (prefab == null) return null;

        int currentCount = CountScatteredInBand(band, bandMinZ, bandMaxZ);
        if (currentCount >= maxPerBand)
        {
            Debug.LogWarning($"[PropForge] Scatter limit reached for {band} band ({currentCount}/{maxPerBand}). Increase 'Max per band' or remove props.");
            return null;
        }

        GameObject root = GameObject.Find(ScatterRootName);
        if (root == null)
        {
            root = new GameObject(ScatterRootName);
            Undo.RegisterCreatedObjectUndo(root, "Create PROPS_SCATTER root");
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (instance == null) return null;

        Undo.RegisterCreatedObjectUndo(instance, "Scatter Prop");
        instance.transform.SetParent(root.transform, true);
        instance.transform.position = worldPos;
        instance.transform.rotation = rotation;
        instance.transform.localScale = Vector3.one * Mathf.Max(0.1f, scale);

        if (palette != null)
        {
            PropPaletteTarget target = instance.GetComponent<PropPaletteTarget>();
            if (target != null)
                target.ApplyWorld(world, palette);
        }

        return instance;
    }

    public static int CountScatteredInBand(PropBand band, float minZ, float maxZ)
    {
        GameObject root = GameObject.Find(ScatterRootName);
        if (root == null) return 0;

        float lo = Mathf.Min(minZ, maxZ);
        float hi = Mathf.Max(minZ, maxZ);
        int count = 0;
        Transform rootT = root.transform;
        for (int i = 0; i < rootT.childCount; i++)
        {
            Transform child = rootT.GetChild(i);
            PropPaletteTarget target = child.GetComponent<PropPaletteTarget>();
            if (target != null)
            {
                if (target.Band == band)
                    count++;
            }
            else
            {
                float z = child.position.z;
                if (z >= lo && z <= hi)
                    count++;
            }
        }
        return count;
    }

    private void ForgeSelectedWithConfirm()
    {
        List<PropRecipe> toCreate = new List<PropRecipe>();
        List<string> toSkip = new List<string>();

        for (int i = 0; i < _recipes.Count; i++)
        {
            if (!_selected[i] || _recipes[i] == null) continue;
            string path = GetPrefabPath(_recipes[i]);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                toSkip.Add(path);
            else
                toCreate.Add(_recipes[i]);
        }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"Create ({toCreate.Count}):");
        for (int i = 0; i < toCreate.Count; i++)
            sb.AppendLine($"  + {GetPrefabPath(toCreate[i])}");

        if (toSkip.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine($"Skip existing ({toSkip.Count}):");
            for (int i = 0; i < toSkip.Count; i++)
                sb.AppendLine($"  - {toSkip[i]}");
        }

        if (toCreate.Count == 0)
        {
            EditorUtility.DisplayDialog("Prop Forge", sb.ToString() + "\nNothing new to create.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Prop Forge — Confirm", sb.ToString(), "Create", "Cancel"))
            return;

        int created = ForgeRecipes(toCreate, _palette);
        Debug.Log($"[PropForge] Created {created} prefab(s), skipped {toSkip.Count} existing.");
    }

    public static int ForgeRecipes(IList<PropRecipe> recipes, PropWorldPalette palette)
    {
        int created = 0;
        for (int i = 0; i < recipes.Count; i++)
        {
            PropRecipe recipe = recipes[i];
            if (recipe == null) continue;

            string path = GetPrefabPath(recipe);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                continue;

            EnsureAssetFolder(Path.GetDirectoryName(path));

            GameObject temp = PropGenerator.Build(recipe, palette);
            if (temp == null) continue;

            try
            {
                PrefabUtility.SaveAsPrefabAsset(temp, path);
                created++;
            }
            finally
            {
                DestroyImmediate(temp);
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return created;
    }

    public static string GetPrefabPath(PropRecipe recipe)
    {
        string folder = recipe.IsSignature
            ? $"{SharedPrefabsRoot}/{recipe.World}"
            : SharedPrefabsRoot;
        string name = string.IsNullOrWhiteSpace(recipe.PrefabName) ? recipe.name : recipe.PrefabName;
        return $"{folder}/{name}.prefab";
    }

    private static void EnsureAssetFolder(string assetFolder)
    {
        if (string.IsNullOrEmpty(assetFolder)) return;
        string normalized = assetFolder.Replace('\\', '/');
        if (AssetDatabase.IsValidFolder(normalized)) return;

        string[] parts = normalized.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    private void RefreshRecipes()
    {
        _recipes.Clear();
        _selected.Clear();

        string[] guids = AssetDatabase.FindAssets("t:PropRecipe");
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            PropRecipe recipe = AssetDatabase.LoadAssetAtPath<PropRecipe>(path);
            if (recipe != null)
            {
                _recipes.Add(recipe);
                _selected.Add(true);
            }
        }
    }

    private void SetAllSelected(bool value)
    {
        for (int i = 0; i < _selected.Count; i++)
            _selected[i] = value;
    }

    private void ApplyBandZDefaults(PropBand band)
    {
        switch (band)
        {
            case PropBand.FG:
                _minZ = -10f; _maxZ = -4f; break;
            case PropBand.Frame:
                _minZ = 3f; _maxZ = 6f; break;
            case PropBand.Mid:
                _minZ = 6f; _maxZ = 20f; break;
            case PropBand.Far:
                _minZ = 20f; _maxZ = 48f; break;
            case PropBand.Floor:
                _minZ = 10f; _maxZ = 50f; break;
        }
    }

    private void LoadPrefabsFromPropsFolder()
    {
        _brushPrefabs.Clear();
        if (!AssetDatabase.IsValidFolder(SharedPrefabsRoot)) return;

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { SharedPrefabsRoot });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null)
                _brushPrefabs.Add(prefab);
        }
    }

    private GameObject PickRandomValidPrefab()
    {
        List<GameObject> valid = new List<GameObject>();
        for (int i = 0; i < _brushPrefabs.Count; i++)
        {
            if (_brushPrefabs[i] != null)
                valid.Add(_brushPrefabs[i]);
        }

        if (valid.Count == 0) return null;
        return valid[Random.Range(0, valid.Count)];
    }
}
