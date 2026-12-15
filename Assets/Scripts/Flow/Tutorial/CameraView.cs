using Unity.Cinemachine;
using UnityEngine;

// CameraView: what the game camera really sees. Shared by the intro (cube on the pixels of the logo) and the title card (edge to edge).
public static class CameraView
{
    // The camera driven by Cinemachine (it has no MainCamera tag, so Camera.main does not find it). Slow: call it once, not every frame.
    public static Camera GameCamera()
    {
        CinemachineBrain brain = Object.FindFirstObjectByType<CinemachineBrain>();
        return brain != null ? brain.GetComponent<Camera>() : Camera.main;
    }

    // Half the WIDTH seen at a distance of 1. The Player Camera is a "physical" camera: its field of view is the height
    // of its sensor, and the sensor is fitted on the width of the screen. So the width never depends on the screen shape.
    public static float HalfWidth(Camera camera, float fieldOfView)
    {
        float half = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
        if (camera == null) return half * 16f / 9f;

        bool fitWidth = camera.usePhysicalProperties && camera.gateFit == Camera.GateFitMode.Horizontal;
        return half * (fitWidth ? camera.sensorSize.x / camera.sensorSize.y : camera.aspect);
    }
}
