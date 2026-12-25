using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

// The hidden ATOM of a level: one PIECE of the big atom. Each piece gives back one story note (1 to 30).
//
//   - It has NOTHING to do with the stars (stars only depend on the finish time).
//   - Touching it hides it. If you die, it comes back, unless you reached a checkpoint after taking it.
//   - In a LEVEL it is saved only when you finish while holding it.
//   - In the HUB (no LevelManager) it is saved the moment you touch it.
//   - A saved note stays saved: replaying never removes it.
//
// SET THE "Note Number" ON EVERY ATOM YOU PLACE, and use each number only once in the whole game.
//
// LOOK: a small nucleus, three tilted orbit rings and an electron running on each ring.
// Put it on an object with a Collider that has "Is Trigger" checked (the menu does everything).
[DisallowMultipleComponent]
public class Atom : MonoBehaviour, IResettable
{
    // which of the 30 story notes this piece gives (0 = not set yet)
    [Range(0, 30)] public int NoteNumber = 0;

    // 0 for the first atom of the level
    public int Id = 0;

    public enum SaveRule { Auto, OnLevelFinish, OnPickup }

    // Auto = on finish when the scene has a LevelManager, on pickup otherwise (the hub)
    public SaveRule Save = SaveRule.Auto;

    // true = an atom whose note is already saved is not shown again
    public bool HideWhenRecovered = false;

    [Header("Hub race only")]
    [Tooltip("The look when its note is already in the archive: only the rings and the electrons, with this material.")]
    public Material GhostMaterial;

    [Header("Look (all optional)")]
    // A ParticleSystem (Play On Awake OFF, Looping OFF): a small burst when taken
    public ParticleSystem CollectEffect;

    // The 3 empty objects the electrons run around (filled by the menu). Each one turns around its own Z.
    public Transform[] ElectronPivots;

    // Degrees per second the electrons run on their rings (the 3 go at slightly different speeds)
    public float ElectronSpeed = 140f;

    // ------------------------------------------------------------------
    // SAVED DATA
    // ------------------------------------------------------------------
    private static string Key(string sceneName, int id)
    {
        return "Atom_" + sceneName + "_" + id;
    }

    // Was the atom of this level (and this Id) ever found and carried to the finish?
    public static bool IsCollected(string sceneName, int id = 0)
    {
        return PlayerPrefs.GetInt(Key(sceneName, id), 0) == 1;
    }

    // ------------------------------------------------------------------
    // PRIVATE VARIABLES
    // ------------------------------------------------------------------
    private bool _held;
    private bool _committedHeld;
    private bool _saved;

    // hub race only (see Arm)
    private bool _armed;
    private bool _ghost;
    private Renderer[] _lookRenderers;
    private Material[] _lookMaterials;

    // the player touched it
    public event System.Action Taken;

    // Called by HubRace each time the real atom appears: it can be taken again. HubRace shows and hides the object itself.
    // ghost = its note is already in the archive: a faint look, no message, no second reward.
    public void Arm(bool ghost)
    {
        _armed = true;
        _ghost = ghost;
        _held = false;
        _saved = ghost;
        SetVisible(true);
        ApplyGhost();
    }

    private void ApplyGhost()
    {
        if (GhostMaterial == null) return;

        if (_lookRenderers == null)
        {
            _lookRenderers = GetComponentsInChildren<Renderer>(true);
            _lookMaterials = new Material[_lookRenderers.Length];
            for (int i = 0; i < _lookRenderers.Length; i++)
                _lookMaterials[i] = _lookRenderers[i].sharedMaterial;
        }

        for (int i = 0; i < _lookRenderers.Length; i++)
        {
            Renderer look = _lookRenderers[i];
            if (look is ParticleSystemRenderer) continue;

            bool line = look is LineRenderer || IsElectron(look.transform);
            look.sharedMaterial = _ghost && line ? GhostMaterial : _lookMaterials[i];
            if (_ghost && !line) look.enabled = false;
        }
    }

    private bool IsElectron(Transform look)
    {
        if (ElectronPivots == null) return false;

        foreach (Transform pivot in ElectronPivots)
            if (pivot != null && look.IsChildOf(pivot)) return true;
        return false;
    }

    private void Start()
    {
        if (NoteNumber == 0)
            Debug.LogWarning("Atom '" + name + "': Note Number is not set.", this);

        // an old recovered piece can be hidden: it counts as already taken and saved
        if (HideWhenRecovered && NoteLibrary.IsRecovered(NoteNumber))
        {
            _held = true;
            _saved = true;
            SetVisible(false);
        }

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);
    }

    private bool SavesOnPickup =>
        Save == SaveRule.OnPickup || (Save == SaveRule.Auto && LevelManager.Instance == null);

    private string FileName => "FILE_" + NoteNumber.ToString("00");

    private void SaveNote()
    {
        _saved = true;
        PlayerPrefs.SetInt(Key(SceneManager.GetActiveScene().name, Id), 1);
        NoteLibrary.Recover(NoteNumber);
        PlayerPrefs.Save();

        if (NoteNumber > 0)
            CabinetMenu.Toast(FileName + " RECOVERED\nREAD IT IN THE ARCHIVE");
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_held) return;
        if (!other.TryGetComponent(out CC_ELEMENTO _)) return;

        _held = true;
        Sfx.Play(SfxType.AtomCollect);

        if (CollectEffect != null)
        {
            CollectEffect.transform.position = transform.position;
            CollectEffect.Play();
        }

        SetVisible(false);
        Taken?.Invoke();

        if (_ghost) return;   // already owned: the race card says it all

        if (NoteLibrary.IsRecovered(NoteNumber))
        {
            _saved = true;   // nothing new to write at the finish
            CabinetMenu.Toast(FileName + " ALREADY IN ARCHIVE");
        }
        else if (SavesOnPickup)
            SaveNote();
        else if (NoteNumber > 0)
            CabinetMenu.Toast(FileName + " FOUND\nREACH THE EXIT TO SAVE IT");
    }

    private void Update()
    {
        if (!_held)
        {
            if (ElectronPivots != null)
            {
                for (int i = 0; i < ElectronPivots.Length; i++)
                {
                    if (ElectronPivots[i] != null)
                        ElectronPivots[i].Rotate(0f, 0f, ElectronSpeed * (1f + 0.25f * i) * Time.deltaTime, Space.Self);
                }
            }

            return;
        }

        // taken and the level is finished: it counts now
        if (!_saved && LevelManager.Instance != null && LevelManager.Instance.IsFinished)
            SaveNote();
    }

    // the visuals and the collider are hidden together (the object stays active so the save/load keeps working)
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
        if (_armed) return;   // a death during a race never hides or shows it

        // a note already written to the archive (hub) never comes back as "not taken"
        _held = _committedHeld || (_saved && (SavesOnPickup || HideWhenRecovered));
        SetVisible(!_held);
    }

#if UNITY_EDITOR
    [MenuItem("GameObject/Elemento/Flow/Atom", false, 19)]
    private static void CreateAtom(MenuCommand command)
    {
        GameObject go = new GameObject("Atom");
        GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
        Undo.RegisterCreatedObjectUndo(go, "Create Atom");

        SphereCollider trigger = go.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.6f;

        Atom atom = go.AddComponent<Atom>();
        Material material = ElementoMaterials.Find("M_Shape_Diamond", "Elemento/NeonShape");

        // the nucleus
        MakeSphere("Nucleus", go.transform, Vector3.zero, 0.26f, material);

        // 3 rings: each one is tilted (to look like an ellipse from the side) and turned 60 degrees from the last
        atom.ElectronPivots = new Transform[3];

        for (int i = 0; i < 3; i++)
        {
            GameObject orbit = new GameObject("Orbit" + i);
            orbit.transform.SetParent(go.transform, false);
            orbit.transform.localRotation = Quaternion.Euler(0f, 0f, 60f * i);

            GameObject tilt = new GameObject("Tilt");
            tilt.transform.SetParent(orbit.transform, false);
            tilt.transform.localRotation = Quaternion.Euler(70f, 0f, 0f);

            MakeRing(tilt.transform, 0.5f, material);

            GameObject pivot = new GameObject("ElectronPivot");
            pivot.transform.SetParent(tilt.transform, false);
            pivot.transform.localRotation = Quaternion.Euler(0f, 0f, 120f * i);
            MakeSphere("Electron", pivot.transform, new Vector3(0.5f, 0f, 0f), 0.11f, material);

            atom.ElectronPivots[i] = pivot.transform;
        }

        Selection.activeGameObject = go;
    }

    private static void MakeSphere(string name, Transform parent, Vector3 localPosition, float diameter, Material material)
    {
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = name;
        DestroyImmediate(sphere.GetComponent<Collider>());
        sphere.transform.SetParent(parent, false);
        sphere.transform.localPosition = localPosition;
        sphere.transform.localScale = Vector3.one * diameter;

        MeshRenderer renderer = sphere.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        if (material != null)
            renderer.sharedMaterial = material;
    }

    private static void MakeRing(Transform parent, float radius, Material material)
    {
        GameObject ring = new GameObject("Ring");
        ring.transform.SetParent(parent, false);

        LineRenderer line = ring.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.widthMultiplier = 0.035f;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;

        const int points = 40;
        line.positionCount = points;

        for (int i = 0; i < points; i++)
        {
            float a = (i / (float)points) * Mathf.PI * 2f;
            line.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
        }

        if (material != null)
            line.sharedMaterial = material;
    }
#endif
}
