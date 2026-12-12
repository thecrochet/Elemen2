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
        if (!ClampX && !ClampY) return;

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

        float halfH = lens.Orthographic ? lens.OrthographicSize : Mathf.Tan(lens.FieldOfView * 0.5f * Mathf.Deg2Rad);
        float halfW = halfH * lens.Aspect;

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
