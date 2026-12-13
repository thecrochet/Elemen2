using Unity.Cinemachine;
using UnityEngine;

// Cinemachine extension: stops the camera at the edges of the level, so it never shows what is outside
// the Level Camera Bounds box.
//
// It clamps what the camera SEES (the corners of the screen on the play plane), not only the camera
// position. So it keeps working when a Camera Zone zooms in or out: a wider view stops earlier.
//
// HOW TO USE
//   1) Select the Cinemachine Camera (in the CameraRig prefab) > Add Extension > Camera Bounds Clamp.
//      Or Add Component > Camera Bounds Clamp.
//   2) Put a Level Camera Bounds in each level. Nothing to connect.
//   3) Optional: drag a specific Level Camera Bounds into "Bounds Override" to force that one.
//
// KEEP BALL ON SCREEN (optional, ON in LevelCore)
//   Cinemachine's own Hard Limits protect the OFFSET point (the Target Offset of the camera or of a Camera Zone),
//   not the ball. With an offset of 5, the ball could leave the screen during a fall or down a slope.
//   This is the last word: if the ball would go past the margin, the camera moves with it.
[AddComponentMenu("Cinemachine/Procedural/Extensions/Camera Bounds Clamp")]
[SaveDuringPlay]
public class CameraBoundsClamp : CinemachineExtension
{
    [Tooltip("Leave empty: the camera uses the Level Camera Bounds the player is inside.")]
    public LevelCameraBounds BoundsOverride;

    [Tooltip("Clamp left and right.")]
    public bool ClampX = true;

    [Tooltip("Clamp up and down.")]
    public bool ClampY = true;

    [Header("Keep the ball on screen")]
    [Tooltip("The camera always keeps the ball inside the screen, whatever the Camera Zone, the look-ahead or the bounds ask.")]
    public bool KeepBallOnScreen = false;

    [Tooltip("The closest the ball can get to the edges, as a part of the screen (X = left and right, Y = bottom and top). 0.1 = 10 percent.")]
    public Vector2 ScreenMargin = new Vector2(0.1f, 0.15f);

    [Tooltip("Middle of the ball, measured from the camera's Follow target (which is 1 unit above the feet of the ball).")]
    public Vector3 BallOffset = new Vector3(0f, -0.495f, 0f);

    // the real camera (only used to know the shape of the screen)
    private Camera _outputCamera;

    // the 4 screen corners, from -1 to 1
    private static readonly Vector2[] Corners =
    {
        new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f)
    };

    protected override void PostPipelineStageCallback(
        CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        // Body = right after the Position Composer placed the camera (same moment as Cinemachine's own confiners)
        if (stage != CinemachineCore.Stage.Body) return;

        if (ClampX || ClampY)
            ClampToBounds(vcam, ref state);

        // after the bounds: seeing the ball matters more than hiding the outside of the level
        if (KeepBallOnScreen && vcam.Follow != null)
            KeepBallInView(vcam, ref state);
    }

    private void ClampToBounds(CinemachineVirtualCameraBase vcam, ref CameraState state)
    {
        // which box?
        LevelCameraBounds boundsObject = BoundsOverride;
        if (boundsObject == null)
        {
            Vector3 lookPoint = vcam.Follow != null ? vcam.Follow.position : state.RawPosition;
            boundsObject = LevelCameraBounds.Find(lookPoint);
        }
        if (boundsObject == null) return;

        Bounds bounds = boundsObject.WorldBounds;
        float planeZ = bounds.center.z;

        Vector3 camPos = state.RawPosition + state.PositionCorrection;
        Quaternion camRot = state.RawOrientation * state.OrientationCorrection;
        LensSettings lens = state.Lens;

        // how far the view reaches on the play plane, measured from the camera (left/right/down/up)
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;

        GetHalfView(vcam, lens, out float halfW, out float halfH);

        for (int i = 0; i < Corners.Length; i++)
        {
            Vector3 origin;
            Vector3 dir;

            if (lens.Orthographic)
            {
                origin = camPos + camRot * new Vector3(Corners[i].x * halfW, Corners[i].y * halfH, 0f);
                dir = camRot * Vector3.forward;
            }
            else
            {
                origin = camPos;
                dir = camRot * new Vector3(Corners[i].x * halfW, Corners[i].y * halfH, 1f);
            }

            // the corner ray never reaches the play plane (the camera looks away): no clamp this frame
            if (Mathf.Abs(dir.z) < 0.0001f) return;
            float t = (planeZ - origin.z) / dir.z;
            if (t <= 0f) return;

            Vector3 hit = origin + dir * t;
            minX = Mathf.Min(minX, hit.x - camPos.x);
            maxX = Mathf.Max(maxX, hit.x - camPos.x);
            minY = Mathf.Min(minY, hit.y - camPos.y);
            maxY = Mathf.Max(maxY, hit.y - camPos.y);
        }

        Vector3 correction = Vector3.zero;

        if (ClampX)
            correction.x = ClampAxis(camPos.x, minX, maxX, bounds.min.x, bounds.max.x) - camPos.x;

        if (ClampY)
            correction.y = ClampAxis(camPos.y, minY, maxY, bounds.min.y, bounds.max.y) - camPos.y;

        state.PositionCorrection += correction;
    }

    // Moves the camera just enough to keep the ball inside the margin. Does nothing while the ball is well framed.
    private void KeepBallInView(CinemachineVirtualCameraBase vcam, ref CameraState state)
    {
        Quaternion camRot = state.RawOrientation * state.OrientationCorrection;
        Vector3 ball = vcam.Follow.position + vcam.Follow.rotation * BallOffset;

        // the ball seen from the camera: x = right, y = up, z = how far
        Vector3 seen = Quaternion.Inverse(camRot) * (ball - (state.RawPosition + state.PositionCorrection));
        if (seen.z <= 0f) return;

        GetHalfView(vcam, state.Lens, out float halfW, out float halfH);
        float depth = state.Lens.Orthographic ? 1f : seen.z;

        // how far from the middle of the screen the ball may go
        float maxX = halfW * depth * (1f - 2f * Mathf.Clamp(ScreenMargin.x, 0f, 0.5f));
        float maxY = halfH * depth * (1f - 2f * Mathf.Clamp(ScreenMargin.y, 0f, 0.5f));

        Vector3 move = new Vector3(
            seen.x - Mathf.Clamp(seen.x, -maxX, maxX),
            seen.y - Mathf.Clamp(seen.y, -maxY, maxY),
            0f);

        state.PositionCorrection += camRot * move;
    }

    // Half of what the camera REALLY shows (at 1 unit of distance, or in units if orthographic).
    // Our camera is "physical" with Gate Fit = Horizontal: the sensor (21.9 x 16) fills the WIDTH of the screen, and the
    // top and bottom of it are cut on a wide screen. The Cinemachine lens ignores that cut: at distance 32 it says the
    // view is 16 u high, but a 16:9 screen shows 12.3 u.
    private void GetHalfView(CinemachineVirtualCameraBase vcam, LensSettings lens, out float halfW, out float halfH)
    {
        halfH = lens.Orthographic ? lens.OrthographicSize : Mathf.Tan(lens.FieldOfView * 0.5f * Mathf.Deg2Rad);
        halfW = halfH * lens.Aspect;

        if (!lens.IsPhysicalCamera) return;

        if (_outputCamera == null)
        {
            CinemachineBrain brain = CinemachineCore.FindPotentialTargetBrain(vcam);
            if (brain != null) _outputCamera = brain.OutputCamera;
            if (_outputCamera == null) return;
        }

        float screen = _outputCamera.aspect;
        switch (lens.PhysicalProperties.GateFit)
        {
            case Camera.GateFitMode.Horizontal:
                halfH = halfW / screen;
                break;

            case Camera.GateFitMode.Vertical:
                halfW = halfH * screen;
                break;

            case Camera.GateFitMode.Fill:       // the screen is inside the sensor
                if (screen > lens.Aspect) halfH = halfW / screen;
                else halfW = halfH * screen;
                break;

            case Camera.GateFitMode.Overscan:   // the sensor is inside the screen
                if (screen > lens.Aspect) halfW = halfH * screen;
                else halfH = halfW / screen;
                break;
        }
    }

    // Keeps [cam + viewMin, cam + viewMax] inside [boxMin, boxMax]. If the view is bigger than the box: centered.
    private static float ClampAxis(float cam, float viewMin, float viewMax, float boxMin, float boxMax)
    {
        float lowest = boxMin - viewMin;   // the camera can't go lower than this
        float highest = boxMax - viewMax;  // or higher than this

        if (lowest > highest)
            return (boxMin + boxMax) * 0.5f - (viewMin + viewMax) * 0.5f;

        return Mathf.Clamp(cam, lowest, highest);
    }
}
