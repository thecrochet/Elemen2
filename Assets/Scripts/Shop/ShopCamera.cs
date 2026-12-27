using Unity.Cinemachine;
using UnityEngine;

// The camera of the skin shop: flies from the gameplay view to the CPU socket, and back.
// Same way as HubUnlockDirector: a Cinemachine camera of its own takes over on the exact gameplay view (a cut, no blend),
// moves, comes back to that same view and hands over with a cut.
// ShopTerminal drives it (Take, Move, GiveBack): it does nothing by itself, and works while the time is frozen.
//
// The view is COMPUTED, not placed by hand: "Ball Place" says where the big ball stands in a 1920 x 1080 picture,
// and the camera finds its own place for any shape of screen.
// It sits on the ShopCanvas, so the builder never erases the values below.
[DisallowMultipleComponent]
public class ShopCamera : MonoBehaviour
{
    [Header("Flight")]
    [Tooltip("Seconds to fly to the shop, and to fly back.")]
    [Min(0.05f)] public float FlightTime = 0.6f;

    [Header("View (you can move these while the shop is open)")]
    [Range(20f, 90f)] public float FieldOfView = 48f;
    [Tooltip("Units between the camera and the big ball. Smaller = a bigger ball.")]
    [Min(2f)] public float Distance = 11.5f;
    [Tooltip("Degrees the camera looks down.")]
    [Range(-30f, 45f)] public float LookDown = 6.3f;
    [Tooltip("Degrees the camera turns to the left (the ball is on the right of the picture).")]
    [Range(-45f, 45f)] public float LookLeft = 12.6f;
    [Tooltip("The middle of the big ball in a 1920 x 1080 picture, from the top left.")]
    public Vector2 BallPlace = new Vector2(1353f, 596f);

    [Header("Links (made by the builder)")]
    [Tooltip("A Cinemachine camera of its own: high priority, no Follow, no Look At, the component switched OFF.")]
    public CinemachineCamera ShotCamera;
    [Tooltip("The shop's building. Its front is -Z.")]
    public Transform Kiosk;

    // 0 = the gameplay view, 1 = the shop. Soft at both ends
    public float Amount { get; private set; }
    public bool IsHome => _flight <= 0f;

    private const float PictureWidth = 1920f;
    private const float PictureHeight = 1080f;

    private CinemachineCamera _gameplay;
    private CinemachineInputAxisController _axis;
    private bool _axisWasOn;
    private CinemachineVirtualCameraBase.StandbyUpdateMode _standby;
    private CinemachineBrain _brain;
    private CinemachineBlendDefinition _blend;
    private CinemachineBlenderSettings _customBlends;
    private bool _blendSaved;
    private int _restoreBlendFrames;

    private bool _on;
    private float _flight;        // 0 to 1, in time
    private Vector3 _fromPlace;   // the gameplay view when the shop opened
    private Vector3 _fromAngles;
    private float _fromFov;

    private void Awake()
    {
        // the component, not its object: an object cannot be switched while its parent is being switched off
        if (ShotCamera != null) ShotCamera.enabled = false;
    }

    // ------------------------------------------------------------------
    // TAKE THE VIEW, GIVE IT BACK
    // ------------------------------------------------------------------
    public void Take(CC_ELEMENTO player)
    {
        _flight = 0f;
        Amount = 0f;
        _gameplay = player != null ? player.PlayerCamera : null;
        if (_gameplay == null || ShotCamera == null || Kiosk == null)
        {
            Debug.LogWarning("ShopCamera: a camera or the Kiosk is missing, the shop opens without moving the view.", this);
            return;
        }

        CameraState state = _gameplay.State;
        _fromPlace = state.GetFinalPosition();
        _fromAngles = state.GetFinalOrientation().eulerAngles;
        _fromFov = state.Lens.FieldOfView;

        _on = true;
        _axis = _gameplay.GetComponent<CinemachineInputAxisController>();
        _axisWasOn = _axis != null && _axis.enabled;
        if (_axisWasOn) _axis.enabled = false;

        // asleep: with a stopped time its orbit would drift a little at every update
        _standby = _gameplay.StandbyUpdate;
        _gameplay.StandbyUpdate = CinemachineVirtualCameraBase.StandbyUpdateMode.Never;

        ShotCamera.OutputChannel = _gameplay.OutputChannel;
        ShotCamera.Lens = state.Lens;
        ShotCamera.transform.SetPositionAndRotation(_fromPlace, state.GetFinalOrientation());
        CutBlends();
        ShotCamera.enabled = true;
    }

    // now = the shop is switched off in the middle: no frame left to wait for the cut
    public void GiveBack(bool now)
    {
        _flight = 0f;
        Amount = 0f;

        if (_on)
        {
            _on = false;
            if (_axis != null && _axisWasOn) _axis.enabled = true;
            if (_gameplay != null) _gameplay.StandbyUpdate = _standby;
            CutBlends();
            if (ShotCamera != null) ShotCamera.enabled = false;
        }

        if (!now) return;
        RestoreBlends();
        if (_brain != null) _brain.ResetState();   // the next picture starts with no blend
    }

    private void CutBlends()
    {
        if (_brain == null) _brain = CinemachineCore.FindPotentialTargetBrain(_gameplay);
        if (_brain == null) return;

        if (!_blendSaved)
        {
            _blendSaved = true;
            _blend = _brain.DefaultBlend;
            _customBlends = _brain.CustomBlends;
        }
        _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
        _brain.CustomBlends = null;
        _restoreBlendFrames = 3;   // the brain has made the cut by then
    }

    private void RestoreBlends()
    {
        _restoreBlendFrames = 0;
        if (!_blendSaved) return;
        _blendSaved = false;
        if (_brain == null) return;
        _brain.DefaultBlend = _blend;
        _brain.CustomBlends = _customBlends;
    }

    private void Update()
    {
        if (_restoreBlendFrames > 0 && --_restoreBlendFrames == 0) RestoreBlends();
    }

    private void OnDisable()
    {
        if (TryGetComponent(out ShopTerminal terminal)) terminal.GiveBack(true);
        RestoreBlends();
    }

    // ------------------------------------------------------------------
    // THE FLIGHT
    // ------------------------------------------------------------------
    // ball = the middle of the big ball on its podium (world)
    public void Move(bool toShop, float dt, Vector3 ball)
    {
        _flight = Mathf.Clamp01(_flight + (toShop ? dt : -dt) / Mathf.Max(FlightTime, 0.05f));
        Amount = Mathf.SmoothStep(0f, 1f, _flight);
        if (!_on || ShotCamera == null) return;

        ShopView(ball, out Vector3 place, out Quaternion turn, out float fov);

        // around the building, never through it: angle, distance and height from its middle move apart
        Vector3 from = _fromPlace - Kiosk.position;
        Vector3 to = place - Kiosk.position;
        float angle = Mathf.LerpAngle(Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, Amount) * Mathf.Deg2Rad;
        float far = Mathf.Lerp(new Vector2(from.x, from.z).magnitude, new Vector2(to.x, to.z).magnitude, Amount);
        place = Kiosk.position + new Vector3(Mathf.Sin(angle) * far, Mathf.Lerp(from.y, to.y, Amount), Mathf.Cos(angle) * far);

        Vector3 angles = turn.eulerAngles;
        turn = Quaternion.Euler(
            Mathf.LerpAngle(_fromAngles.x, angles.x, Amount),
            Mathf.LerpAngle(_fromAngles.y, angles.y, Amount),
            Mathf.LerpAngle(_fromAngles.z, angles.z, Amount));

        ShotCamera.transform.SetPositionAndRotation(place, turn);
        ShotCamera.Lens.FieldOfView = Mathf.Lerp(_fromFov, fov, Amount);
    }

    // The 1920 x 1080 picture always fits whole in the screen. A wider or a higher screen only shows more around it.
    private void ShopView(Vector3 ball, out Vector3 place, out Quaternion turn, out float fov)
    {
        ReadScreen(out float halfWidth, out float halfHeight);
        fov = 2f * Mathf.Atan(PerPixel * halfHeight) * Mathf.Rad2Deg;
        turn = Kiosk.rotation * Quaternion.Euler(LookDown, -LookLeft, 0f);

        float x = (BallPlace.x - PictureWidth * 0.5f) * PerPixel * Distance;
        float y = (PictureHeight * 0.5f - BallPlace.y) * PerPixel * Distance;
        place = ball - turn * new Vector3(x, y, Distance);
    }

    // units per pixel of the picture, one unit in front of the camera
    private float PerPixel => Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad) / (PictureHeight * 0.5f);

    // half the screen, in pixels of the 1920 x 1080 picture
    private void ReadScreen(out float halfWidth, out float halfHeight)
    {
        Camera output = _brain != null ? _brain.OutputCamera : null;
        float width = Mathf.Max(output != null ? output.pixelWidth : Screen.width, 1);
        float height = Mathf.Max(output != null ? output.pixelHeight : Screen.height, 1);
        float scale = Mathf.Min(width / PictureWidth, height / PictureHeight);
        halfWidth = width * 0.5f / scale;
        halfHeight = height * 0.5f / scale;
    }

    // How far along the rail a ball must be, on the right, to be out of the picture
    public float DistanceOutOfPicture(float radius)
    {
        ReadScreen(out float halfWidth, out float _);
        float edge = halfWidth * PerPixel;
        float ballX = (BallPlace.x - PictureWidth * 0.5f) * PerPixel * Distance;
        float cos = Mathf.Cos(LookLeft * Mathf.Deg2Rad);
        float sin = Mathf.Sin(LookLeft * Mathf.Deg2Rad);

        // the left side of the ball must pass the right edge. The rail also comes a little closer to the camera on that side
        float side = radius * Mathf.Sqrt(1f + edge * edge);
        return (edge * Distance + side - ballX) / Mathf.Max(cos + edge * sin, 0.1f);
    }
}
