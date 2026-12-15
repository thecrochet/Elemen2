using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

// Lives on the Cinemachine camera (the zones add it by themselves the first time they are needed).
// It remembers the normal framing, keeps the list of zones the player is in, and eases the camera
// toward the right values. Not used directly: CameraZone talks to it.
//
// RESPAWN / LEVEL START (the "camera does not follow my zones after a restart" fix)
//   Before, the list of zones only changed with the trigger events. But a respawn INSIDE the zone you died in
//   fires no event (you never left it from the physics point of view), so after the reset the camera stayed
//   on the normal framing. Now, at the level start and at every respawn, the blender LOOKS at where the ball is,
//   finds every zone around it, and jumps straight to the right framing (no blend, the retry stays instant).
public class CameraZoneBlender : MonoBehaviour
{
    // the blender of the current level (CameraZone uses it when the player respawns)
    public static CameraZoneBlender Current { get; private set; }

    private CinemachineCamera _vcam;
    private CinemachinePositionComposer _composer;

    // the framing you set on the Position Composer in the Inspector
    private float _defaultDistance;
    private Vector3 _defaultOffset;

    // the zones the player is inside, the last one in the list wins
    private readonly List<CameraZone> _zones = new List<CameraZone>(4);

    // where we are going, and how fast
    private float _targetDistance;
    private Vector3 _targetOffset;
    private float _blendTime = 0.8f;

    // the speeds SmoothDamp needs to remember
    private float _distanceVelocity;
    private Vector3 _offsetVelocity;

    // sorts the zones found at a respawn: lowest Priority first, and for the same Priority the BIGGEST first,
    // so the most important / most precise zone ends up LAST (= it wins). Created once, no garbage.
    private static readonly System.Comparison<CameraZone> SnapOrder = (a, b) =>
    {
        int byPriority = a.Priority.CompareTo(b.Priority);
        if (byPriority != 0) return byPriority;
        return b.Volume.CompareTo(a.Volume);
    };

    // Finds the blender on this camera, or adds it
    public static CameraZoneBlender Get(CinemachineCamera cinemachineCamera)
    {
        if (cinemachineCamera == null) return null;

        if (cinemachineCamera.TryGetComponent(out CameraZoneBlender blender))
            return blender;

        if (!cinemachineCamera.TryGetComponent(out CinemachinePositionComposer composer))
        {
            Debug.LogWarning("CameraZone: the Cinemachine camera has no Position Composer, so the zone can't change the framing.");
            return null;
        }

        blender = cinemachineCamera.gameObject.AddComponent<CameraZoneBlender>();
        blender.Setup(cinemachineCamera, composer);
        return blender;
    }

    private void Setup(CinemachineCamera vcam, CinemachinePositionComposer composer)
    {
        _vcam = vcam;
        _composer = composer;
        _defaultDistance = composer.CameraDistance;
        _defaultOffset = composer.TargetOffset;

        _targetDistance = _defaultDistance;
        _targetOffset = _defaultOffset;

        Current = this;

        // nothing to ease yet: the Update only runs when we are going somewhere
        enabled = false;
    }

    private void OnDestroy()
    {
        if (Current == this)
            Current = null;
    }

    public void Enter(CameraZone zone)
    {
        // the zone entered last goes to the end of the list
        _zones.Remove(zone);
        _zones.Add(zone);
        Retarget();
    }

    // point = where the ball is. An exit that arrives while the ball is still inside the box is ignored
    // (Unity can send one when the ball's collider is switched off and on for the death, or after a teleport).
    public void Exit(CameraZone zone, Vector3 point)
    {
        if (zone.Contains(point)) return;

        _zones.Remove(zone);
        Retarget();
    }

    // AT ONCE: forget the old list, find every zone around this point, and jump to its framing.
    // Used at the level start and after every respawn.
    public void SnapTo(Vector3 point)
    {
        _zones.Clear();

        List<CameraZone> all = CameraZone.All;
        for (int i = 0; i < all.Count; i++)
        {
            CameraZone zone = all[i];
            if (zone != null && zone.isActiveAndEnabled && zone.Contains(point))
                _zones.Add(zone);
        }

        if (_zones.Count > 1)
            _zones.Sort(SnapOrder);

        ChooseTarget();

        // no blend: we are there right now
        _distanceVelocity = 0f;
        _offsetVelocity = Vector3.zero;
        _composer.CameraDistance = _targetDistance;
        _composer.TargetOffset = _targetOffset;
        enabled = false;

        // Cinemachine forgets its damping and lookahead for one frame, so the camera does not glide from the old spot
        if (_vcam != null)
            _vcam.PreviousStateIsValid = false;
    }

    // Decides where the camera must go: the last zone, or the normal framing if there is none
    private void ChooseTarget()
    {
        _targetDistance = _defaultDistance;
        _targetOffset = _defaultOffset;

        if (_zones.Count > 0)
        {
            CameraZone zone = _zones[_zones.Count - 1];

            if (zone.ChangeDistance)
                _targetDistance = zone.CameraDistance;

            if (zone.ChangeOffset)
                _targetOffset = zone.TargetOffset;

            _blendTime = zone.BlendTime;
        }
    }

    private void Retarget()
    {
        ChooseTarget();

        // when we go BACK to normal we use the blend time of the zone we left, which is still in _blendTime
        enabled = true;
    }

    // Update (not LateUpdate): Cinemachine reads the values in LateUpdate, so it always sees the newest ones
    private void Update()
    {
        _composer.CameraDistance = Mathf.SmoothDamp(_composer.CameraDistance, _targetDistance, ref _distanceVelocity, _blendTime);
        _composer.TargetOffset = Vector3.SmoothDamp(_composer.TargetOffset, _targetOffset, ref _offsetVelocity, _blendTime);

        // arrived: stop updating until the next zone
        if (Mathf.Abs(_composer.CameraDistance - _targetDistance) < 0.001f
            && (_composer.TargetOffset - _targetOffset).sqrMagnitude < 0.000001f)
        {
            _composer.CameraDistance = _targetDistance;
            _composer.TargetOffset = _targetOffset;
            enabled = false;
        }
    }
}
