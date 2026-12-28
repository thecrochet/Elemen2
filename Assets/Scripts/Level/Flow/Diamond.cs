using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

// The hidden diamonds of a level (like the diamonds of Super Meat Boy).
//
//   - EVERY level has exactly 3 diamonds (Diamond.PerLevel). No more, no less.
//   - It is NOT a coin and has NOTHING to do with the stars (stars only depend on the finish time).
//   - Touching it hides it. If you die, it comes back, unless you reached a checkpoint after taking it.
//   - It only COUNTS when you finish the level while holding it. Then it is saved for good.
//   - A saved diamond stays saved: replaying the level never removes it.
//   - On a replay, a diamond you already own shows as a faint ghost. You can still take it, it just never counts twice.
//
// THE HUB IS DIFFERENT
//   - It has 18 save slots: 0-2 lobby, 3-5 Fire, 6-8 Earth, 9-11 Air, 12-14 Water, 15-17 Aether. NEVER change them: they are the save.
//   - It has no finish: a diamond is saved the moment it is touched, and a fall never gives it back.
//
// THE ID IS AUTOMATIC (you never type it)
//   Each diamond of a level needs its own save slot: Id 0, 1 or 2.
//   - Elemento > Build Level From Table numbers them 0, 1, 2 in table order.
//   - A diamond made with GameObject > Elemento > Flow > Diamond takes the first free Id.
//   - Diamonds copied or placed by hand: click "Renumber the diamonds of this scene" on any Diamond
//     (or Elemento > Level > Renumber Diamonds). They are numbered left to right.
//
// For the hub / shop:
//   Diamond.CountCollected("W1_L01")   -> 0 to 3, how many diamonds of that level are saved
//   Diamond.IsCollected("W1_L01", 2)   -> is diamond Id 2 of that level saved
//
// Put it on an object with a Collider that has "Is Trigger" checked.
[DisallowMultipleComponent]
public class Diamond : MonoBehaviour, IResettable
{
    // every level has exactly this many diamonds (Id 0, 1, 2)
    public const int PerLevel = 3;

    // the hub: its scene, its save slots (Id 0 to 17), and how many of them exist TODAY.
    // Hub Placed is the maximum shown in the totals of the game: raise it when a world gets its diamonds.
    public const string HubScene = "HUB";
    public const int HubSlots = 18;
    public const int HubPlaced = 6;

    // How many diamonds this scene can save: Id 0 to CountIn - 1
    public static int CountIn(string sceneName)
    {
        return sceneName == HubScene ? HubSlots : PerLevel;
    }

    // Set automatically (builder, create menu or Renumber). Shown greyed out in the Inspector.
    [Tooltip("Automatic: 0, 1 or 2. Use the Renumber button if two diamonds of the level share an Id. In the hub: 0 to 17, never change it.")]
    public int Id = 0;

    [Header("Look (all optional)")]
    // A ParticleSystem (Play On Awake OFF, Looping OFF): a small burst when taken
    public ParticleSystem CollectEffect;

    // Slow turn around the vertical axis, in degrees per second (0 = still)
    public float SpinSpeed = 45f;

    [Header("Ghost (a diamond you already own)")]
    [Tooltip("On: a diamond saved in an earlier run shows as a faint ghost. Off: it looks brand new again.")]
    public bool ShowGhost = true;

    [Tooltip("How bright the ghost's lines are, compared to a normal diamond (0 = invisible, 1 = normal).")]
    [Range(0f, 1f)] public float GhostBrightness = 0.15f;

    [Tooltip("How visible the glass inside the ghost is, compared to a normal diamond.")]
    [Range(0f, 1f)] public float GhostGlass = 0.2f;

    // ------------------------------------------------------------------
    // SAVED DATA (same keys as before, so older saves still work)
    // ------------------------------------------------------------------
    private static string Key(string sceneName, int id)
    {
        return "Diamond_" + sceneName + "_" + id;
    }

    // Was diamond "id" (0, 1 or 2, up to 17 in the hub) of this scene ever found and saved?
    public static bool IsCollected(string sceneName, int id)
    {
        return SaveFile.GetInt(Key(sceneName, id), 0) == 1;
    }

    // How many diamonds of this scene are saved: 0 to 3 (0 to 18 in the hub)
    public static int CountCollected(string sceneName)
    {
        int count = 0;
        int slots = CountIn(sceneName);

        for (int id = 0; id < slots; id++)
        {
            if (IsCollected(sceneName, id)) count++;
        }

        return count;
    }

    // All the diamonds of this scene saved?
    public static bool AllCollected(string sceneName)
    {
        return CountCollected(sceneName) == CountIn(sceneName);
    }

    // ------------------------------------------------------------------
    // PRIVATE VARIABLES
    // ------------------------------------------------------------------
    private bool _held;             // taken during this run
    private bool _committedHeld;    // the "save" of the last checkpoint
    private bool _saved;            // already written in the save file
    private Material _ghostMaterial; // a dimmed copy of the normal material, made only for a ghost

    private static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
    private static readonly int CoreWhiteId = Shader.PropertyToID("_CoreWhite");
    private static readonly int FillAlphaId = Shader.PropertyToID("_FillAlpha");

    // true while the ball carries this diamond in the current run (a death can give it back). Read by DiamondHud.
    public bool IsHeld => _held;

    private void Start()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);

        // owned since an earlier run: faint for the whole level
        // (one taken in THIS run and given back by a death stays bright: it is not saved yet)
        if (ShowGhost && IsCollected(SceneManager.GetActiveScene().name, Id))
            MakeGhost();
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);

        // we made this copy, so we delete it too
        if (_ghostMaterial != null)
            Destroy(_ghostMaterial);
    }

    // Runs once, at the start of the level. The material file of the project is never changed: we dim a copy of it.
    private void MakeGhost()
    {
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            // the collect effect keeps its own look
            if (renderer is ParticleSystemRenderer || renderer.sharedMaterial == null) continue;

            // Only the glass becomes a ghost. The glowing core and the sparkles (Core, Shine) use other shaders:
            // with the glass material they would show as flat shapes (a blue square), so a ghost simply has none.
            // The object is turned off, not the renderer: a respawn turns the renderers back on.
            if (!renderer.sharedMaterial.HasProperty(EdgeColorId))
            {
                renderer.gameObject.SetActive(false);
                continue;
            }

            // both halves of the diamond share the same copy
            if (_ghostMaterial == null)
            {
                _ghostMaterial = new Material(renderer.sharedMaterial);

                if (_ghostMaterial.HasProperty(EdgeColorId))
                    _ghostMaterial.SetColor(EdgeColorId, _ghostMaterial.GetColor(EdgeColorId) * GhostBrightness);

                // no white-hot line: the ghost keeps only the soft blue
                if (_ghostMaterial.HasProperty(CoreWhiteId))
                    _ghostMaterial.SetFloat(CoreWhiteId, 0f);

                if (_ghostMaterial.HasProperty(FillAlphaId))
                    _ghostMaterial.SetFloat(FillAlphaId, _ghostMaterial.GetFloat(FillAlphaId) * GhostGlass);
            }

            renderer.sharedMaterial = _ghostMaterial;
        }
    }

    // no level to finish (the hub): it counts at once, the same rule as Atom
    private bool SavesOnTouch => LevelManager.Instance == null;

    private void SaveNow()
    {
        _saved = true;
        string scene = SceneManager.GetActiveScene().name;

        // an Id outside the slots of the scene would never be counted (the validator reports it)
        if (Id < 0 || Id >= CountIn(scene)) return;

        SaveFile.SetInt(Key(scene, Id), 1);
        SaveFile.Save();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_held) return;
        if (!other.TryGetComponent(out CC_ELEMENTO _)) return;

        _held = true;
        Sfx.Play(SfxType.DiamondCollect);

        if (CollectEffect != null)
        {
            CollectEffect.transform.position = transform.position;
            CollectEffect.Play();
        }

        SetVisible(false);

        if (SavesOnTouch) SaveNow();
    }

    private void Update()
    {
        if (!_held)
        {
            // the diamond turns slowly (the visual only: the collider can stay)
            if (SpinSpeed != 0f)
                transform.Rotate(0f, SpinSpeed * Time.deltaTime, 0f, Space.World);

            return;
        }

        // taken and the level is finished: it counts now
        if (!_saved && LevelManager.Instance != null && LevelManager.Instance.IsFinished)
            SaveNow();
    }

    // The visual and the collider are hidden together by turning off the children and the collider
    // (the object itself stays active so this script keeps running and keeps its save/load).
    private void SetVisible(bool visible)
    {
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            // the collect effect is a child too: its renderer must stay on, it plays after the item is hidden
            if (renderer is ParticleSystemRenderer) continue;

            renderer.enabled = visible;
        }

        foreach (Collider collider in GetComponents<Collider>())
            collider.enabled = visible;
    }

    // SAVE (start of the level and at each checkpoint)
    public void CommitState()
    {
        _committedHeld = _held;
    }

    // LOAD (at each respawn)
    public void ResetObject()
    {
        // hub: already saved, so it never comes back, even with no checkpoint after it
        _held = _committedHeld || (_saved && SavesOnTouch);
        SetVisible(!_held);
    }

#if UNITY_EDITOR
    // ------------------------------------------------------------------
    // EDITOR: automatic Ids
    // ------------------------------------------------------------------

    // Diamonds of the open scene(s) only (not prefab assets)
    private static List<Diamond> SceneDiamonds()
    {
        List<Diamond> list = new List<Diamond>();

        foreach (Diamond d in Object.FindObjectsByType<Diamond>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!EditorUtility.IsPersistent(d)) list.Add(d);
        }

        return list;
    }

    // Numbers every diamond of the open scene 0, 1, 2... from left to right (then bottom to top). One Ctrl+Z.
    [MenuItem("Elemento/Level/Renumber Diamonds")]
    public static void RenumberInOpenScene()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (SceneManager.GetSceneAt(i).name != HubScene) continue;

            Debug.LogWarning("[Diamond] Renumber refused: the hub is open. Its Ids are fixed by world (0-2 lobby, 3-5 Fire, 6-8 Earth, " +
                             "9-11 Air, 12-14 Water, 15-17 Aether). Numbering them left to right would mix up the diamonds already saved.");
            return;
        }

        List<Diamond> list = SceneDiamonds();

        list.Sort((a, b) =>
        {
            int byX = a.transform.position.x.CompareTo(b.transform.position.x);
            return byX != 0 ? byX : a.transform.position.y.CompareTo(b.transform.position.y);
        });

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Renumber Diamonds");

        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Id == i) continue;

            Undo.RecordObject(list[i], "Renumber Diamonds");
            list[i].Id = i;
            EditorUtility.SetDirty(list[i]);
        }

        Undo.CollapseUndoOperations(group);

        string message = "[Diamond] " + list.Count + " diamond(s) numbered 0.." + Mathf.Max(0, list.Count - 1) + " (left to right).";

        if (list.Count != PerLevel)
            Debug.LogWarning(message + " Every level should have exactly " + PerLevel + ".");
        else
            Debug.Log(message);
    }

    // The lowest Id (0, 1, 2...) not used yet in the open scene
    private static int FirstFreeId()
    {
        HashSet<int> used = new HashSet<int>();

        foreach (Diamond d in SceneDiamonds())
            used.Add(d.Id);

        int id = 0;
        while (used.Contains(id)) id++;
        return id;
    }

    private static Material FindShapeMaterial()
    {
        return ElementoMaterials.Find("M_Shape_Diamond", "Elemento/NeonShape");
    }

    // An octahedron (two square pyramids base to base) that turns slowly around the vertical axis
    [MenuItem("GameObject/Elemento/Flow/Diamond", false, 18)]
    private static void CreateDiamond(MenuCommand command)
    {
        int freeId = FirstFreeId();     // read before the new one exists

        GameObject go = new GameObject("Diamond");
        GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
        Undo.RegisterCreatedObjectUndo(go, "Create Diamond");

        SphereCollider trigger = go.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.6f;

        Diamond diamond = go.AddComponent<Diamond>();
        diamond.Id = freeId;

        int slots = CountIn(go.scene.name);
        if (freeId >= slots)
            Debug.LogWarning("[Diamond] This scene now has more than " + slots + " diamonds, its maximum.", go);

        Material material = FindShapeMaterial();

        for (int i = 0; i < 2; i++)
        {
            GameObject half = new GameObject(i == 0 ? "Top" : "Bottom");
            half.transform.SetParent(go.transform, false);

            // the bottom half is the top half turned upside down
            half.transform.localRotation = Quaternion.Euler(i == 0 ? 0f : 180f, 0f, 0f);

            MeshRenderer renderer = half.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            if (material != null)
                renderer.sharedMaterial = material;

            NeonShapeMesh shape = half.AddComponent<NeonShapeMesh>();
            shape.Shape = NeonShapeMesh.ShapeType.Pyramid;
            shape.Sides = 4;
            shape.RotationOffset = 45f;
            shape.Radius = 0.495f;      // 0.7 wide
            shape.Height = 0.55f;
            shape.FitBoxCollider = false;
            shape.Build();
        }

        Selection.activeGameObject = go;
    }
#endif
}

#if UNITY_EDITOR
// Inspector: the Id is shown greyed out (it is automatic), with the scene's diamond count and a Renumber button.
[CustomEditor(typeof(Diamond))]
[CanEditMultipleObjects]
public class DiamondEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        SerializedProperty id = serializedObject.FindProperty("Id");
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.PropertyField(id, new GUIContent("Id (automatic)"));

        Diamond self = (Diamond)target;
        bool inScene = !EditorUtility.IsPersistent(self);

        if (inScene)
        {
            bool hub = self.gameObject.scene.name == Diamond.HubScene;
            int slots = Diamond.CountIn(self.gameObject.scene.name);
            int expected = hub ? Diamond.HubPlaced : slots;
            Diamond[] all = Object.FindObjectsByType<Diamond>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int count = 0;
            bool clash = false;
            HashSet<int> ids = new HashSet<int>();

            foreach (Diamond d in all)
            {
                if (EditorUtility.IsPersistent(d)) continue;
                count++;
                if (!ids.Add(d.Id) || d.Id < 0 || d.Id >= slots) clash = true;
            }

            string text = "Diamonds in this scene: " + count + " / " + expected;
            MessageType type = MessageType.Info;

            if (hub) text += "\nHub Ids are fixed by world, 0 to " + (slots - 1) + ". Never change them: they are the save.";

            if (clash)
            {
                text += "\nTwo diamonds share an Id, or an Id is not 0 to " + (slots - 1) + "."
                        + (hub ? " Fix the new one by hand (Inspector in Debug mode)." : " Click Renumber.");
                type = MessageType.Warning;
            }
            else if (count != expected)
            {
                text += hub ? "\nThe totals of the game count " + expected + ": update HubPlaced in Diamond.cs."
                            : "\nEvery level should have exactly " + expected + ".";
                type = MessageType.Warning;
            }

            EditorGUILayout.HelpBox(text, type);

            if (!hub && GUILayout.Button("Renumber the diamonds of this scene (left to right)"))
                Diamond.RenumberInOpenScene();
        }

        EditorGUILayout.Space(4f);
        DrawPropertiesExcluding(serializedObject, "m_Script", "Id");
        serializedObject.ApplyModifiedProperties();
    }
}
#endif