using Unity.Cinemachine;
using UnityEngine;

// HubTripCamera: the camera of a trip through the travel rings, on a Cinemachine camera of its own. HubMap tells it what to do:
//
//   TakeIn    it leaves the play camera, comes close and goes around the ring that holds the ball
//   WaitFor   it waits low beside the ring the ball will come out of, on the side of the play camera
//   Follow    it gives the picture back to the play camera, softly, while the ball falls
//   Leave     everything is given back, at once if something ended the trip early
//
// The Cinemachine Brain does both blends, so the last frame of the shot is the play camera itself: no jump.
// It never goes through a block: both sides are tried before it moves, then closer places. No shake.
// The camera of the player is never edited: only its mouse is off during a trip, so it does not turn behind the shot.
// Off outside a trip: it costs nothing.
// Made by Elemento > Hub > Build Travel Map.
[DisallowMultipleComponent]
public class HubTripCamera : MonoBehaviour
{
    [Tooltip("A Cinemachine camera of its own: high priority, no Follow / Look At, its object switched OFF.")]
    public CinemachineCamera Shot;

    [Header("The way in")]
    [Tooltip("Seconds to leave the play camera.")]
    [Min(0f)] public float LeaveTime = 0.3f;
    [Tooltip("It goes around the ring by this angle (degrees).")]
    [Range(0f, 120f)] public float InTurn = 40f;
    [Tooltip("From the middle of the ring (units).")]
    [Min(1f)] public float InDistance = 5.2f;
    [Tooltip("Where the last quick push ends (units).")]
    [Min(1f)] public float InPush = 3.2f;
    [Tooltip("Higher than the middle of the ring (units).")]
    public float InHeight = 0.9f;

    [Header("The way out")]
    [Tooltip("From the middle of the ring (units).")]
    [Min(1f)] public float OutDistance = 6f;
    [Tooltip("Higher than the middle of the ring (units). Below 0 = it looks up at it.")]
    public float OutHeight = -1.6f;
    [Tooltip("Beside the line behind the ball (degrees). 0 = exactly behind it.")]
    [Range(0f, 90f)] public float OutSide = 30f;
    [Tooltip("The play camera is back after the flight of the ball, but never faster than this (seconds).")]
    [Min(0.05f)] public float BackTime = 0.4f;

    [Header("Walls")]
    [Tooltip("Room it needs around itself (units).")]
    [Min(0.05f)] public float Radius = 0.5f;
    [Tooltip("What it must not go through. The ball (Player) must not be in it.")]
    public LayerMask Walls = ~((1 << 2) | (1 << 3));   // not Ignore Raycast, not Player

    private const int Samples = 6;

    private CinemachineCamera _play;
    private CinemachineInputAxisController _mouse;
    private bool _mouseWasOn;
    private CinemachineBrain _brain;
    private CinemachineBlendDefinition _blend;
    private CinemachineBlenderSettings _customBlends;
    private bool _blendSaved;
    private int _restoreFrames;

    private bool _onTrip;
    private Vector3 _middle;
    private float _angle;            // where the way in starts (degrees around the ring)
    private float _turn;             // with its side: + or -
    private float _near;             // 1 = the asked distance, less = a wall is close

    private void Awake()
    {
        if (Shot != null) Shot.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (_restoreFrames > 0 && --_restoreFrames == 0) RestoreBlend();
    }

    private void OnDisable()
    {
        Leave();
        RestoreBlend();
    }

    // ------------------------------------------------------------------
    // THE WAY IN
    // ------------------------------------------------------------------
    public void TakeIn(CinemachineCamera play, Vector3 middle)
    {
        if (!Begin(play, middle)) return;

        // it starts on the side where the play camera is
        Vector3 from = play.State.GetFinalPosition() - middle;
        _angle = Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg;

        _turn = 0f;
        _near = 1f;
        for (int i = 0; i < 3 && _turn == 0f; i++)
        {
            _near = 1f - i * 0.2f;
            if (InIsFree(InTurn)) _turn = InTurn;
            else if (InIsFree(-InTurn)) _turn = -InTurn;
        }

        MoveIn(0f, 0f);
        SetBlend(LeaveTime);
        Shot.gameObject.SetActive(true);
    }

    // around and push: from 0 to 1
    public void MoveIn(float around, float push)
    {
        if (!_onTrip) return;
        Look(InPlace(_angle + _turn * Mathf.SmoothStep(0f, 1f, around), Mathf.Lerp(InDistance, InPush, push * push) * _near));
    }

    private Vector3 InPlace(float angle, float distance)
    {
        return _middle + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance + Vector3.up * InHeight;
    }

    private bool InIsFree(float turn)
    {
        for (int i = 0; i <= Samples; i++)
            if (!IsFree(InPlace(_angle + turn * i / Samples, InDistance * _near))) return false;
        return true;
    }

    // ------------------------------------------------------------------
    // THE WAY OUT
    // ------------------------------------------------------------------
    // forward = where the ball will look. Called while the light hides the picture: a cut
    public void WaitFor(CinemachineCamera play, Vector3 middle, Vector3 forward)
    {
        if (!Begin(play, middle)) return;

        forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        Vector3 place = OutPlace(forward, OutSide, 1f);
        for (int i = 0; i < 3; i++)
        {
            float near = 1f - i * 0.2f;
            place = OutPlace(forward, OutSide, near);
            if (IsFree(place)) break;
            place = OutPlace(forward, -OutSide, near);
            if (IsFree(place)) break;
        }

        Look(place);
        SetBlend(0f);
        Shot.gameObject.SetActive(true);
    }

    private Vector3 OutPlace(Vector3 forward, float side, float near)
    {
        return _middle - Quaternion.Euler(0f, side, 0f) * forward * (OutDistance * near) + Vector3.up * (OutHeight * near);
    }

    // The ball is thrown: back to the play camera. Returns the seconds it takes
    public float Follow(float flight)
    {
        if (!_onTrip) return 0f;
        float seconds = Mathf.Max(flight, BackTime);
        SetBlend(seconds);
        Shot.gameObject.SetActive(false);
        return seconds;
    }

    // ------------------------------------------------------------------
    // ON AND OFF
    // ------------------------------------------------------------------
    private bool Begin(CinemachineCamera play, Vector3 middle)
    {
        if (!isActiveAndEnabled || Shot == null || play == null) return false;

        if (!_onTrip)
        {
            _onTrip = true;
            _play = play;
            _mouse = play.GetComponent<CinemachineInputAxisController>();
            _mouseWasOn = _mouse != null && _mouse.enabled;
            if (_mouseWasOn) _mouse.enabled = false;
        }

        _middle = middle;
        Shot.OutputChannel = play.OutputChannel;
        Shot.Lens = play.State.Lens;
        return true;
    }

    // The map covers the picture: the shot is off, the mouse stays off
    public void Pause()
    {
        if (!_onTrip || !Shot.gameObject.activeSelf) return;
        SetBlend(0f);
        Shot.gameObject.SetActive(false);
    }

    // The trip is over, or something ended it early
    public void Leave()
    {
        if (!_onTrip) return;
        _onTrip = false;

        bool early = Shot != null && Shot.gameObject.activeSelf;
        if (early)
        {
            SetBlend(0f);
            Shot.gameObject.SetActive(false);
        }
        if (_brain != null && (early || _brain.IsBlending)) _brain.ResetState();
        if (_mouseWasOn && _mouse != null) _mouse.enabled = true;
        _mouseWasOn = false;
    }

    private void Look(Vector3 place)
    {
        Shot.transform.SetPositionAndRotation(place, Quaternion.LookRotation(_middle - place, Vector3.up));
    }

    private bool IsFree(Vector3 place)
    {
        return !Physics.CheckSphere(place, Radius, Walls, QueryTriggerInteraction.Ignore)
            && !Physics.Linecast(_middle, place, Walls, QueryTriggerInteraction.Ignore);
    }

    // For the next change of camera only (the same way as HubUnlockDirector). 0 = a cut
    private void SetBlend(float seconds)
    {
        if (_brain == null) _brain = CinemachineCore.FindPotentialTargetBrain(_play);
        if (_brain == null) return;

        if (!_blendSaved)
        {
            _blendSaved = true;
            _blend = _brain.DefaultBlend;
            _customBlends = _brain.CustomBlends;
        }
        _brain.DefaultBlend = new CinemachineBlendDefinition(
            seconds > 0f ? CinemachineBlendDefinition.Styles.EaseInOut : CinemachineBlendDefinition.Styles.Cut, seconds);
        _brain.CustomBlends = null;
        _restoreFrames = 3;   // the brain has started the blend by then
    }

    private void RestoreBlend()
    {
        _restoreFrames = 0;
        if (!_blendSaved || _brain == null) return;
        _blendSaved = false;
        _brain.DefaultBlend = _blend;
        _brain.CustomBlends = _customBlends;
    }
}
