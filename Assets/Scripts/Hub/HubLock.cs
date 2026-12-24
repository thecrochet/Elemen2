using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Something closed in the hub that stays open once opened (saved on this computer).
//
// It opens when EVERY item of the lists you filled is done:
//   - Contacts : each HubContact is on at the same moment (the short circuit; a timed contact can go off again)
//   - Blocks   : each DestructibleObject is broken (debris, stacked blocks)
//
// Then ShowWhenOpen is switched on (bridge, portal) and HideWhenOpen off (debris).
// Put this on an object that stays active, NOT inside the things it hides.
public class HubLock : MonoBehaviour
{
    private const string Prefix = "HubOpen_";

    // unique name used for saving: Fire, Earth, Air
    public string Id = "Fire";

    [Header("Opens when all of these are done")]
    public HubContact[] Contacts;
    public DestructibleObject[] Blocks;

    [Header("Result")]
    public GameObject[] ShowWhenOpen;
    public GameObject[] HideWhenOpen;

    // lets the break effects play before the objects disappear
    [Min(0f)] public float HideDelay = 1f;

    // Optional: a ParticleSystem (Play On Awake OFF), played when it opens
    public ParticleSystem OpenEffect;

    public bool IsOpen { get; private set; }

    private void Awake()
    {
        IsOpen = PlayerPrefs.GetInt(Prefix + Id, 0) == 1;

        SetActive(ShowWhenOpen, IsOpen);

        if (IsOpen)
            SetActive(HideWhenOpen, false);
    }

    // after every Awake: a timed contact (Charge Seconds above 0) of an open lock stays lit
    private void Start()
    {
        if (IsOpen)
            HoldContacts();
    }

    private void HoldContacts()
    {
        if (Contacts == null) return;

        foreach (HubContact contact in Contacts)
        {
            if (contact != null)
                contact.Hold();
        }
    }

    private void Update()
    {
        if (!IsOpen && AllDone())
            Open();
    }

    private bool AllDone()
    {
        int items = 0;

        if (Contacts != null)
        {
            foreach (HubContact contact in Contacts)
            {
                if (contact == null) continue;
                if (!contact.IsTouched) return false;
                items++;
            }
        }

        if (Blocks != null)
        {
            foreach (DestructibleObject block in Blocks)
            {
                if (block == null) continue;
                if (!block.IsBroken) return false;
                items++;
            }
        }

        // an empty lock never opens by itself
        return items > 0;
    }

    public void Open()
    {
        if (IsOpen) return;

        IsOpen = true;
        PlayerPrefs.SetInt(Prefix + Id, 1);
        PlayerPrefs.Save();

        HoldContacts();
        SetActive(ShowWhenOpen, true);
        Sfx.Play(SfxType.HubLockOpen);

        if (OpenEffect != null)
            OpenEffect.Play(true);

        Invoke(nameof(HideNow), HideDelay);
    }

    private void HideNow()
    {
        SetActive(HideWhenOpen, false);
    }

    private static void SetActive(GameObject[] objects, bool active)
    {
        if (objects == null) return;

        foreach (GameObject item in objects)
        {
            if (item != null)
                item.SetActive(active);
        }
    }

#if UNITY_EDITOR
    [MenuItem("Elemento/Hub/Reset Hub Locks")]
    private static void ResetLocks()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Reset Hub Locks", "Stop Play mode first.", "OK");
            return;
        }

        HubLock[] locks = FindObjectsByType<HubLock>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        string names = "";
        foreach (HubLock hubLock in locks)
            names += "\n" + hubLock.Id;

        if (!EditorUtility.DisplayDialog("Reset Hub Locks",
                "Close these locks of the open scene again (nothing else is erased):\n" + names, "Reset", "Cancel"))
            return;

        foreach (HubLock hubLock in locks)
            PlayerPrefs.DeleteKey(Prefix + hubLock.Id);

        PlayerPrefs.Save();
    }
#endif
}
