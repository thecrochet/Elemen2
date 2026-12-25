using System;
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
// Two moments:
//   1) OPEN    : saved at once (closing the game now loses nothing). ShowWhenOpen on, HideWhenOpen off (the obstacle: bridge piece, pile...).
//   2) REVEALED: the world lights up. ShowOnReveal on (the portal, the lit CPU face), HideOnReveal off a moment later (the sleeping portal...).
//      A HubUnlockShot (camera shot) calls Reveal() at its own beat. With no shot it is the same frame as Open.
//      A lock already open when the scene loads is revealed at once, silently.
// Put this on an object that stays active, NOT inside the things it hides.
public class HubLock : MonoBehaviour
{
    private const string Prefix = "HubOpen_";

    // unique name used for saving: Fire, Earth, Air
    public string Id = "Fire";

    [Header("Opens when all of these are done")]
    public HubContact[] Contacts;
    public DestructibleObject[] Blocks;

    [Header("Result (at the open)")]
    public GameObject[] ShowWhenOpen;
    public GameObject[] HideWhenOpen;

    // lets the break effects play before the objects disappear
    [Min(0f)] public float HideDelay = 1f;

    // Optional: a ParticleSystem (Play On Awake OFF), played when it opens
    public ParticleSystem OpenEffect;

    [Header("Result (when the world lights up)")]
    [Tooltip("Switched on when the world is revealed: the real portal (it ignites by itself), the lit CPU face.")]
    public GameObject[] ShowOnReveal;
    [Tooltip("Switched off a moment after the reveal: the sleeping portal, the dark CPU face.")]
    public GameObject[] HideOnReveal;
    [Tooltip("Seconds both are on together, so nothing blinks.")]
    [Min(0f)] public float RevealOverlap = 0.3f;

    public bool IsOpen { get; private set; }

    // the world is lit (always true once open, except during its unlock shot)
    public bool IsRevealed { get; private set; }

    // the contact the ball touched last (the one with the most charge when the lock opened). Null for a lock with no contact.
    public HubContact LastContact { get; private set; }

    // the block that broke last (the last pin). Null for a lock with no block, or none broken yet. A Test Shot does not change it.
    public DestructibleObject LastBlock { get; private set; }

    // where the light of the reveal goes (set by the shot). Null = around the ball.
    public Transform RevealFocus { get; private set; }

    // true during a Test Shot: nothing is saved
    public bool IsTesting { get; private set; }

    public event Action<HubLock> Opened;
    public event Action<HubLock> Revealed;

    private void Awake()
    {
        IsOpen = PlayerPrefs.GetInt(Prefix + Id, 0) == 1;
        IsRevealed = IsOpen;

        SetActive(ShowWhenOpen, IsOpen);
        SetActive(ShowOnReveal, IsRevealed);

        if (IsOpen)
        {
            SetActive(HideWhenOpen, false);
            SetActive(HideOnReveal, false);
        }
    }

    private void OnEnable()
    {
        if (Blocks != null && Blocks.Length > 0) DestructibleObject.Broken += OnBlockBroken;
    }

    private void OnDisable()
    {
        DestructibleObject.Broken -= OnBlockBroken;
    }

    private void OnBlockBroken(DestructibleObject block, HitSource source, Bounds bounds)
    {
        if (!IsOpen && !IsTesting && Array.IndexOf(Blocks, block) >= 0) LastBlock = block;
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

        LastContact = FindLastContact();
        IsOpen = true;

        if (!IsTesting)
        {
            PlayerPrefs.SetInt(Prefix + Id, 1);
            PlayerPrefs.Save();
            HoldContacts();
        }

        SetActive(ShowWhenOpen, true);

        if (OpenEffect != null)
            OpenEffect.Play(true);

        Invoke(nameof(HideNow), HideDelay);

        Opened?.Invoke(this);

        // a camera shot reveals the world at its own beat; no shot = now, as before
        HubUnlockDirector director = HubUnlockDirector.Instance;
        if (director == null || !director.TryPlay(this))
            Reveal(null);
    }

    // The world lights up. focus = where its light goes (null = the ball). Does nothing before Open or twice.
    public void Reveal(Transform focus)
    {
        if (!IsOpen || IsRevealed) return;

        IsRevealed = true;
        RevealFocus = focus;

        SetActive(ShowOnReveal, true);
        Sfx.Play(SfxType.HubLockOpen);

        CancelInvoke(nameof(HideRevealNow));
        if (RevealOverlap > 0f) Invoke(nameof(HideRevealNow), RevealOverlap);
        else HideRevealNow();

        Revealed?.Invoke(this);
    }

    private HubContact FindLastContact()
    {
        if (Contacts == null) return null;

        HubContact best = null;
        float bestCharge = -1f;
        foreach (HubContact contact in Contacts)
        {
            if (contact == null || contact.Charge <= bestCharge) continue;
            best = contact;
            bestCharge = contact.Charge;
        }
        return best;
    }

    private void HideNow()
    {
        SetActive(HideWhenOpen, false);
    }

    // The Hide Delay stops: the caller calls HideAtOnce() when it is done (HubDropHatch: the lid must not vanish before the end of its fall)
    public void HoldHide()
    {
        CancelInvoke(nameof(HideNow));
    }

    // An unlock shot that ends early (the ball died): the obstacle goes now, or a respawn would show it again until the Hide Delay
    public void HideAtOnce()
    {
        if (!IsOpen) return;
        CancelInvoke(nameof(HideNow));
        HideNow();
    }

    private void HideRevealNow()
    {
        SetActive(HideOnReveal, false);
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

    // ------------------------------------------------------------------
    // TEST SHOT (HubUnlockDirector): closes the look, opens again without saving, then puts everything back
    // ------------------------------------------------------------------
    private bool[][] _testActive;
    private bool _testWasOpen;
    private bool _testWasRevealed;

    // Puts the closed look back (nothing saved, nothing erased). Call Open() after it, then EndTest().
    public void BeginTest()
    {
        if (IsTesting) return;

        GameObject[][] lists = { ShowWhenOpen, HideWhenOpen, ShowOnReveal, HideOnReveal };
        _testActive = new bool[lists.Length][];
        for (int l = 0; l < lists.Length; l++)
        {
            GameObject[] list = lists[l] ?? Array.Empty<GameObject>();
            _testActive[l] = new bool[list.Length];
            for (int i = 0; i < list.Length; i++)
                _testActive[l][i] = list[i] != null && list[i].activeSelf;
        }

        _testWasOpen = IsOpen;
        _testWasRevealed = IsRevealed;
        IsTesting = true;

        CancelInvoke();
        IsOpen = false;
        IsRevealed = false;
        SetActive(ShowWhenOpen, false);
        SetActive(HideWhenOpen, true);
        SetActive(ShowOnReveal, false);
        SetActive(HideOnReveal, true);

        int broken = ResetBlocks();
        if (broken > 0)
            Debug.LogWarning("HubLock " + Id + ": " + broken + " block(s) were saved as broken by a checkpoint of this Play session, " +
                             "the test cannot put them back. Stop and start Play to test with the whole obstacle.", this);
    }

    // What the shot broke is whole again. Returns how many blocks stay broken (saved by a checkpoint).
    private int ResetBlocks()
    {
        int broken = 0;
        if (Blocks == null) return broken;

        foreach (DestructibleObject block in Blocks)
        {
            if (block == null) continue;
            block.ResetObject();
            if (block.IsBroken) broken++;
        }
        return broken;
    }

    // Everything as it was before BeginTest
    public void EndTest()
    {
        if (!IsTesting) return;

        CancelInvoke();
        GameObject[][] lists = { ShowWhenOpen, HideWhenOpen, ShowOnReveal, HideOnReveal };
        for (int l = 0; l < lists.Length; l++)
        {
            GameObject[] list = lists[l];
            if (list == null) continue;
            for (int i = 0; i < list.Length && i < _testActive[l].Length; i++)
                if (list[i] != null) list[i].SetActive(_testActive[l][i]);
        }

        IsOpen = _testWasOpen;
        IsRevealed = _testWasRevealed;
        ResetBlocks();
        IsTesting = false;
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
