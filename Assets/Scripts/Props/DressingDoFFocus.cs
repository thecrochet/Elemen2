using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Keeps Depth of Field focused cleanly on the gameplay Z plane (Z = 0) even when CameraZones
// change camera distance (22 to 120 units). Zero allocations per frame.
[RequireComponent(typeof(Volume))]
public class DressingDoFFocus : MonoBehaviour
{
    [Header("Focus Plane")]
    [Tooltip("World Z coordinate of the gameplay plane to keep razor-sharp (default 0).")]
    [SerializeField] private float FocusPlaneZ = 0f;

    [Tooltip("Minimum change in camera distance before updating the Volume override.")]
    [SerializeField] private float UpdateEpsilon = 0.05f;

    [Tooltip("Optional explicit camera reference. If empty, auto-finds the active Player Camera in Awake.")]
    [SerializeField] private Camera TargetCamera;

    [Tooltip("Scale focal length with camera distance so foreground blur stays consistent across CameraZone zooms.")]
    [SerializeField] private bool ScaleFocalWithDistance = true;

    private Transform _camTransform;
    private DepthOfField _dof;
    private float _baseFocalLength = 52f;
    private float _lastFocusDist = -1f;

    private void Awake()
    {
        Volume vol = GetComponent<Volume>();
        if (vol == null || vol.profile == null)
        {
            enabled = false;
            return;
        }

        // Access vol.profile (not sharedProfile) in Play mode so runtime updates never dirty the asset on disk.
        if (!vol.profile.TryGet(out _dof) || _dof == null)
        {
            enabled = false;
            return;
        }

        _baseFocalLength = _dof.focalLength.value;

        if (TargetCamera == null)
        {
            Camera[] cams = FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < cams.Length; i++)
            {
                if (cams[i] != null && cams[i].name.Contains("Player"))
                {
                    TargetCamera = cams[i];
                    break;
                }
            }
            if (TargetCamera == null)
                TargetCamera = Camera.main;
        }

        if (TargetCamera != null)
            _camTransform = TargetCamera.transform;
    }

    private void LateUpdate()
    {
        if (_camTransform == null || _dof == null)
            return;

        float dist = Mathf.Max(1f, Mathf.Abs(_camTransform.position.z - FocusPlaneZ));
        if (Mathf.Abs(dist - _lastFocusDist) > UpdateEpsilon)
        {
            _lastFocusDist = dist;
            _dof.focusDistance.value = dist;
            if (ScaleFocalWithDistance)
                _dof.focalLength.value = Mathf.Clamp(_baseFocalLength * (dist / 32f), _baseFocalLength * 0.85f, 240f);
        }
    }
}
