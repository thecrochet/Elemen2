using System.Collections;
using KinematicCharacterController;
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
// It refreshes when the scene starts and when its window opens, never every frame. Only the turn of the label toward the camera runs every frame.
//
// Uses Window (the secret portals): rolling up to the portal opens HubSecretCard, open or locked, and the door stays solid.
// The trigger of the portal must then be bigger than the blocker, on every side.
public class StarGate : MonoBehaviour
{
    [Header("Requirement")]
    [Min(0)] public int RequiredStars = 10;

    [Header("Window")]
    [Tooltip("On = the ball never goes through: the window of the secret portals (HubSecretCard) opens just before it, open or locked.")]
    public bool UsesWindow = false;

    [Header("Door look (all optional)")]
    [Tooltip("Non-trigger collider on a child of the portal. It stops the player while locked.")]
    public Collider BlockCollider;

    [Tooltip("The HubPortal of this door. It is switched off while locked.")]
    public HubPortal Portal;

    public GameObject LockedVisual;
    public GameObject OpenVisual;

    [Header("Label (optional)")]
    public TMP_Text Label;

    [Tooltip("{0} = chips you have, {1} = chips needed")]
    public string LockedText = "{0} / {1} CHIPS";

    [Tooltip("Shown once the door is open. Empty = hide the label.")]
    public string OpenText = "OPEN";

    [Tooltip("The label turns around the vertical to face the camera: it reads well from every side and stays upright.")]
    public bool LabelFacesCamera = true;

    [Header("Testing")]
    [Tooltip("Tick to open the door without enough chips (testing only).")]
    public bool ForceOpen = false;

    public bool IsUnlocked { get; private set; }
    public int Stars { get; private set; }   // the chips at the last Refresh

    private bool _shown;           // the window was shown: the ball must land outside the trigger before it opens again
    private Coroutine _landing;
    private bool _labelHidden;     // the window is open
    private Transform _camera;

    private void Start()
    {
        Refresh();

        Camera view = CameraView.GameCamera();   // slow: only once
        if (view != null) _camera = view.transform;
    }

    private void LateUpdate()
    {
        if (!LabelFacesCamera || Label == null || _camera == null || !Label.isActiveAndEnabled) return;

        Transform label = Label.transform;
        Vector3 away = label.position - _camera.position;   // a text is read along its forward
        away.y = 0f;
        if (away.sqrMagnitude > 0.01f) label.rotation = Quaternion.LookRotation(away, Vector3.up);
    }

    private void OnDisable()
    {
        _shown = false;
        _landing = null;
    }

    public void Refresh()
    {
        Stars = LevelManager.GetTotalSavedStars();
        IsUnlocked = ForceOpen || Stars >= RequiredStars;

        if (BlockCollider != null) BlockCollider.enabled = !IsUnlocked || UsesWindow;
        if (Portal != null) Portal.enabled = IsUnlocked;
        if (LockedVisual != null) LockedVisual.SetActive(!IsUnlocked);
        if (OpenVisual != null) OpenVisual.SetActive(IsUnlocked);

        if (Label != null)
        {
            Label.text = IsUnlocked ? OpenText : string.Format(LockedText, Stars, RequiredStars);
            ShowLabel();
        }
    }

    // Called by HubSecretCard: no label behind its window
    public void HideLabel(bool hidden)
    {
        _labelHidden = hidden;
        if (Label != null) ShowLabel();
    }

    private void ShowLabel()
    {
        Label.gameObject.SetActive(!_labelHidden && !string.IsNullOrEmpty(Label.text));
    }

    // ------------------------------------------------------------------
    // THE WINDOW (only with Uses Window)
    // ------------------------------------------------------------------
    private void OnTriggerEnter(Collider other)
    {
        if (!UsesWindow || !other.TryGetComponent(out CC_ELEMENTO player)) return;

        // it jumped out over the portal and fell back in without landing outside
        if (_landing != null) StopCoroutine(_landing);
        _landing = null;
        if (_shown) return;

        HubSecretCard card = HubSecretCard.Instance;
        if (card == null || Portal == null || Portal.World == null)
        {
            Debug.LogWarning("StarGate: no HubSecretCard in the scene, or no world on the portal.", this);
            return;
        }
        if (!card.CanOpen(player)) return;

        Refresh();   // the window and the label show the same count
        card.Open(this, player);
        _shown = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (_shown && _landing == null && other.TryGetComponent(out CC_ELEMENTO _) && other.TryGetComponent(out KinematicCharacterMotor motor))
            _landing = StartCoroutine(WaitForLanding(motor));
    }

    private IEnumerator WaitForLanding(KinematicCharacterMotor motor)
    {
        do yield return null;
        while (motor != null && !motor.GroundingStatus.IsStableOnGround);

        _shown = false;
        _landing = null;
    }
}
