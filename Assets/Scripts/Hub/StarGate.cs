using TMPro;
using UnityEngine;

// A hub door that stays blocked until the player has enough cores (stars) in total.
// It reads the same total as HubStarCounter (LevelManager.GetTotalSavedStars).
//
// Put it on the portal. Everything else is optional:
//   - BlockCollider : a NON-trigger collider on a CHILD of the portal. Switched off when open.
//   - Portal        : the HubPortal of this door. Switched off while locked, so it cannot open the level select.
//   - LockedVisual  : child object shown while locked (a bar, a field, a padlock)
//   - OpenVisual    : child object shown once open
//   - Label         : a TextMeshPro text that shows what is needed
//
// It refreshes when the scene starts, never every frame.
public class StarGate : MonoBehaviour
{
    [Header("Requirement")]
    [Min(0)] public int RequiredStars = 10;

    [Header("Door look (all optional)")]
    [Tooltip("Non-trigger collider on a child of the portal. It stops the player while locked.")]
    public Collider BlockCollider;

    [Tooltip("The HubPortal of this door. It is switched off while locked.")]
    public HubPortal Portal;

    public GameObject LockedVisual;
    public GameObject OpenVisual;

    [Header("Label (optional)")]
    public TMP_Text Label;

    [Tooltip("{0} = cores you have, {1} = cores needed")]
    public string LockedText = "{0} / {1} CORES";

    [Tooltip("Shown once the door is open. Empty = hide the label.")]
    public string OpenText = "OPEN";

    [Header("Testing")]
    [Tooltip("Tick to open the door without enough cores (testing only).")]
    public bool ForceOpen = false;

    public bool IsUnlocked { get; private set; }

    private void Start()
    {
        Refresh();
    }

    public void Refresh()
    {
        int stars = LevelManager.GetTotalSavedStars();
        IsUnlocked = ForceOpen || stars >= RequiredStars;

        if (BlockCollider != null) BlockCollider.enabled = !IsUnlocked;
        if (Portal != null) Portal.enabled = IsUnlocked;
        if (LockedVisual != null) LockedVisual.SetActive(!IsUnlocked);
        if (OpenVisual != null) OpenVisual.SetActive(IsUnlocked);

        if (Label != null)
        {
            string text = IsUnlocked ? OpenText : string.Format(LockedText, stars, RequiredStars);
            Label.text = text;
            Label.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }
    }
}