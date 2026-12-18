using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// HesitationHint: shows a hint (the CalloutPrompt, or a TutorialSign) ONLY when the player looks stuck. A player who understands never sees it.
//
//   - The hint appears when the ball spent "Wait Seconds" inside the Zone (the time adds up if it leaves and comes back),
//     OR when it fell "Fail Count" times into one of the Fail Zones (the catch floor under a gap).
//   - It fades away for good as soon as the ball reaches the Pass Zone. A respawn does not bring it back (on purpose).
//
// SETUP: this object + one child with a Box Collider (Is Trigger) per zone. Do not rotate the zones.
// The sign can stay switched OFF in the scene: this script switches it on when it is needed.
// Callout filled = the small callout from the ball is used and the sign stays off.
// This script fades the sign's text itself, so the sign's own Box Collider is not used anymore.
[DisallowMultipleComponent]
public class HesitationHint : MonoBehaviour
{
    [Tooltip("The sign to show (leave it switched off in the scene). Not used when Callout is filled.")]
    public TutorialSign Sign;

    [Header("Callout (replaces the sign)")]
    [Tooltip("The CalloutPrompt of the scene (one for all the hints). Empty = the old sign is shown.")]
    public CalloutPrompt Callout;
    [Tooltip("The text of the callout. {button} = the button of the action below, on the device in use.")]
    public string CalloutText = "[{button}] JUMP";
    [Tooltip("The action whose button is shown. Empty = the Button of the Sign.")]
    public InputActionReference CalloutButton;

    [Header("Player")]
    [Tooltip("The ball. Taken from the RespawnManager if empty.")]
    public CC_ELEMENTO Player;

    [Header("Zones (Box Colliders)")]
    [Tooltip("Where the player can be stuck.")]
    public BoxCollider Zone;
    [Tooltip("Reaching this box = the player understood. The hint is over for good.")]
    public BoxCollider PassZone;
    [Tooltip("Optional. Each time the ball enters one of these boxes = one fail (the catch floor of the gap).")]
    public BoxCollider[] FailZones;

    [Header("When to help")]
    [Min(0f)] public float WaitSeconds = 8f;
    [Tooltip("0 = fails are not counted.")]
    [Min(0)] public int FailCount = 2;
    [Tooltip("On = nothing is counted while the ball cannot wall jump (do not show a move the player does not have yet).")]
    public bool NeedsWallJump = false;

    public bool IsShown { get; private set; }

    // The boxes are read once: comparing a position with a box costs almost nothing and creates no garbage
    private Bounds _zone;
    private Bounds _pass;
    private Bounds[] _fails;

    private TMP_Text _label;
    private Transform _ball;
    private float _waited;
    private int _failed;
    private bool _inFail;
    private bool _passed;
    private float _alpha;

    private void Start()
    {
        if (Player == null && RespawnManager.Instance != null)
            Player = RespawnManager.Instance.Player;

        if (Sign != null)
            _label = Sign.Label != null ? Sign.Label : Sign.GetComponentInChildren<TMP_Text>(true);

        if (Callout != null && CalloutButton == null && Sign != null) CalloutButton = Sign.Button;

        if (Player == null || (_label == null && Callout == null) || Zone == null || PassZone == null)
        {
            Debug.LogWarning("HesitationHint: the Player, Callout / Sign, Zone or Pass Zone slot is empty.", this);
            enabled = false;
            return;
        }

        _ball = Player.transform;
        _zone = ReadBox(Zone);
        _pass = ReadBox(PassZone);

        _fails = new Bounds[FailZones != null ? FailZones.Length : 0];
        for (int i = 0; i < _fails.Length; i++)
            _fails[i] = ReadBox(FailZones[i]);

        // the sign waits in the dark, and it must not react to the ball by itself
        if (Sign != null)
        {
            if (Sign.TryGetComponent(out BoxCollider signBox))
                signBox.enabled = false;

            Sign.gameObject.SetActive(false);
        }
    }

    // the box in world space. The collider is then switched off: physics has nothing to do with it.
    private static Bounds ReadBox(BoxCollider box)
    {
        if (box == null) return new Bounds(new Vector3(0f, -100000f, 0f), Vector3.zero);

        Bounds bounds = box.bounds;
        box.enabled = false;
        return bounds;
    }

    private void Update()
    {
        if (!_passed) Watch();

        if (Callout != null)
        {
            UpdateCallout();
            return;
        }

        Fade();

        // passed and invisible: this hint has nothing left to do
        if (_passed && _alpha <= 0f)
        {
            Sign.gameObject.SetActive(false);
            enabled = false;
        }
    }

    // The callout does its own drawing and fading: we only say when. It is shared, so wait until it is free.
    private void UpdateCallout()
    {
        if (IsShown && Callout.Owner == null)
            Callout.Show(this, Player, CalloutButton != null ? CalloutButton.action : null, CalloutText);

        if (_passed) enabled = false;   // OnDisable hides it, for good
    }

    private void OnDisable()
    {
        if (Callout != null) Callout.Hide(this);
    }

    private void Watch()
    {
        Vector3 ball = _ball.position + _ball.up * 0.5f;

        if (_pass.Contains(ball))
        {
            _passed = true;
            IsShown = false;
            return;
        }

        if (IsShown || (NeedsWallJump && !Player.HasWallJumpPower)) return;

        if (_zone.Contains(ball))
            _waited += Time.deltaTime;

        // one fail = one ENTRY in a fail box (standing on the catch floor does not count again)
        bool inFail = false;
        for (int i = 0; i < _fails.Length; i++)
        {
            if (_fails[i].Contains(ball)) inFail = true;
        }

        if (inFail && !_inFail) _failed++;
        _inFail = inFail;

        if (_waited >= WaitSeconds || (FailCount > 0 && _failed >= FailCount))
        {
            IsShown = true;
            if (Callout != null) return;

            Sign.gameObject.SetActive(true);   // its Awake writes the message and makes the text invisible
            _label.alpha = 0f;
        }
    }

    private void Fade()
    {
        float target = IsShown ? 1f : 0f;
        if (Mathf.Approximately(_alpha, target)) return;

        float time = IsShown ? Sign.FadeInTime : Sign.FadeOutTime;
        _alpha = Mathf.MoveTowards(_alpha, target, time > 0.0001f ? Time.deltaTime / time : 1f);
        _label.alpha = _alpha;
    }

    private void OnDrawGizmos()
    {
        DrawBox(Zone, new Color(1f, 0.8f, 0.2f, 0.8f));      // yellow = where we wait
        DrawBox(PassZone, new Color(0.3f, 1f, 0.4f, 0.8f));  // green = understood

        if (FailZones == null) return;

        for (int i = 0; i < FailZones.Length; i++)
            DrawBox(FailZones[i], new Color(1f, 0.3f, 0.3f, 0.8f));   // red = a fail
    }

    private static void DrawBox(BoxCollider box, Color color)
    {
        if (box == null) return;

        Gizmos.color = color;
        Gizmos.DrawWireCube(box.transform.TransformPoint(box.center), Vector3.Scale(box.size, box.transform.lossyScale));
    }
}
