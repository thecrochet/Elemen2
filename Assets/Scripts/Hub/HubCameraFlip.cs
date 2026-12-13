using Unity.Cinemachine;
using UnityEngine;

// When the ball walks on the ceiling, the hub orbit camera moves below it and looks up.
// Put this on the hub's CinemachineCamera (the one with CinemachineOrbitalFollow, Orbit Style = Three Ring).
// It mirrors the HEIGHT of the three rings; the radius and the mouse/stick control stay the same.
// The ring values set in the Inspector are the "normal" ones.
public class HubCameraFlip : MonoBehaviour
{
    public CC_ELEMENTO Player;

    // how low the camera goes while flipped: 1 = an exact mirror of the normal rings
    [Min(0f)] public float FlippedHeightScale = 1f;
    [Min(0.1f)] public float BlendSpeed = 4f;

    private CinemachineOrbitalFollow _orbit;
    private Cinemachine3OrbitRig.Settings _normal;
    private float _blend;

    private void Awake()
    {
        _orbit = GetComponent<CinemachineOrbitalFollow>();

        if (_orbit == null || _orbit.OrbitStyle != CinemachineOrbitalFollow.OrbitStyles.ThreeRing)
        {
            Debug.LogWarning("HubCameraFlip needs a CinemachineOrbitalFollow with Orbit Style = Three Ring.", this);
            enabled = false;
            return;
        }

        _normal = _orbit.Orbits;
    }

    private void Update()
    {
        if (Player == null) return;

        float target = Player.IsGravityFlipped ? 1f : 0f;
        _blend = Mathf.MoveTowards(_blend, target, BlendSpeed * 0.5f * Time.deltaTime);

        float scale = Mathf.Lerp(1f, -FlippedHeightScale, Mathf.SmoothStep(0f, 1f, _blend));

        Cinemachine3OrbitRig.Settings orbits = _normal;
        orbits.Top.Height *= scale;
        orbits.Center.Height *= scale;
        orbits.Bottom.Height *= scale;
        _orbit.Orbits = orbits;
    }
}
