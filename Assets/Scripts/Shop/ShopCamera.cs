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

    [Header("While a skin is bought: the camera comes closer")]
    [Tooltip("How much closer to the ball at the end of the push. 0.31 = the ball looks about 1.45 times bigger.")]
    [Range(0f, 0.6f)] public float PushCloser = 0.31f;
    [Tooltip("Degrees the picture leans at the end of the push.")]
    [Range(-10f, 10f)] public float PushRoll = 2f;
    [Tooltip("How far the ball slides in the 1920 x 1080 picture (pixels): a little to the middle of the free space.")]
    public Vector2 PushSlide = new Vector2(-30f, 0f);
    [Tooltip("Seconds to jump back to its place, at the snap or when the show is stopped.")]
    [Min(0.02f)] public float PushBackTime = 0.35f;
    [Tooltip("The tiny shake of the snap (units). Never with the option Flashes off.")]
    [Range(0f, 0.3f)] public float ShakeSize = 0.05f;
    [Min(0.02f)] public float ShakeTime = 0.3f;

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

    private float _push, _pushFrom, _back;   // 0 to 1. _back = seconds since the last push
    private bool _pushed;                    // asked for in this frame
    private float _shake;                    // seconds left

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
        CalmDown();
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
        CalmDown();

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
    // THE PUSH TOWARDS THE BALL (ShopSynthesis). Nobody has to give it back: as soon as it is not asked for, the camera goes home
    // ------------------------------------------------------------------
    // asked for again at every frame, before Move. 0 = its place, 1 = the closest
    public void Push(float amount)
    {
        _pushed = true;
        _push = _pushFrom = Mathf.Clamp01(amount);
        _back = 0f;
    }

    public void Shake()
    {
        _shake = ShakeTime;
    }

    private void CalmDown()
    {
        _push = _pushFrom = _back = _shake = 0f;
        _pushed = false;
    }

    private void MovePush(float dt)
    {
        _shake = Mathf.Max(0f, _shake - dt);
        if (_pushed)
        {
            _pushed = false;
            return;
        }
        if (_push <= 0f) return;
        _back += dt;
        float left = 1f - Mathf.Clamp01(_back / Mathf.Max(PushBackTime, 0.02f));
        _push = _pushFrom * left * left * left;   // a jump: fast, then it settles. Exactly 0 at the end
    }

    // where a point of the world is in the 1920 x 1080 picture, from the top left. Right after Move. front = it is before "depth"
    public Vector2 ToPicture(Vector3 world, float depth, out bool front)
    {
        Transform eye = ShotCamera.transform;
        Vector3 seen = Quaternion.Inverse(eye.rotation) * (world - eye.position);
        front = seen.z < depth;
        float perUnit = 1f / (PerPixel * Mathf.Max(seen.z, 0.1f));
        return new Vector2(PictureWidth * 0.5f + seen.x * perUnit, PictureHeight * 0.5f - seen.y * perUnit);
    }

    // ------------------------------------------------------------------
    // THE FLIGHT
    // ------------------------------------------------------------------
    // ball = the middle of the big ball on its podium (world)
    public void Move(bool toShop, float dt, Vector3 ball)
    {
        _flight = Mathf.Clamp01(_flight + (toShop ? dt : -dt) / Mathf.Max(FlightTime, 0.05f));
        Amount = Mathf.SmoothStep(0f, 1f, _flight);
        MovePush(dt);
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
        turn = Kiosk.rotation * Quaternion.Euler(LookDown, -LookLeft, PushRoll * _push);

        // the push keeps the ball at its place in the picture (plus the slide)
        float distance = Distance * (1f - PushCloser * _push);
        float x = (BallPlace.x + PushSlide.x * _push - PictureWidth * 0.5f) * PerPixel * distance;
        float y = (PictureHeight * 0.5f - BallPlace.y - PushSlide.y * _push) * PerPixel * distance;
        if (_shake > 0f)
        {
            float strength = ShakeSize * _shake / Mathf.Max(ShakeTime, 0.02f);
            x += Mathf.Sin(_shake * 95f) * strength;
            y += Mathf.Sin(_shake * 121f + 1f) * strength;
        }
        place = ball - turn * new Vector3(x, y, distance);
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
