using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

// Smoothly blends Cinemachine camera distance and offset when entering overlapping CameraZones.
public class CameraZoneBlender : MonoBehaviour
{
    public static CameraZoneBlender Current { get; private set; }

    private CinemachinePositionComposer _composer;
    private float _defaultDistance;
    private Vector3 _defaultOffset;
    // Active zones kept in entry order; the most recently entered zone takes priority
    private readonly List<CameraZone> _zones = new List<CameraZone>(4);

    private float _targetDistance;
    private Vector3 _targetOffset;
    private float _blendTime = 0.8f;
    private float _distanceVel;
    private Vector3 _offsetVel;

    // Lazily attaches a blender to the camera the first time a zone is entered
    public static CameraZoneBlender Get(CinemachineCamera cam)
    {
        if (cam.TryGetComponent(out CameraZoneBlender blender))
            return blender;

        if (!cam.TryGetComponent(out CinemachinePositionComposer composer))
            return null;

        blender = cam.gameObject.AddComponent<CameraZoneBlender>();
        blender.Setup(composer);
        return blender;
    }

    private void Setup(CinemachinePositionComposer composer)
    {
        _composer = composer;
        _defaultDistance = composer.CameraDistance;
        _defaultOffset = composer.TargetOffset;
        _targetDistance = _defaultDistance;
        _targetOffset = _defaultOffset;
        Current = this;
        enabled = false;
    }

    private void OnDestroy()
    {
        if (Current == this)
            Current = null;
    }

    public void Enter(CameraZone zone)
    {
        _zones.Remove(zone);
        _zones.Add(zone);
        Retarget();
    }

    public void Exit(CameraZone zone)
    {
        _zones.Remove(zone);
        Retarget();
    }

    // Immediately snaps back to default framing (called on player respawn)
    public void ClearAll()
    {
        _zones.Clear();
        _targetDistance = _defaultDistance;
        _targetOffset = _defaultOffset;
        _distanceVel = 0f;
        _offsetVel = Vector3.zero;
        _composer.CameraDistance = _defaultDistance;
        _composer.TargetOffset = _defaultOffset;
        enabled = false;
    }

    private void Retarget()
    {
        _targetDistance = _defaultDistance;
        _targetOffset = _defaultOffset;

        if (_zones.Count > 0)
        {
            CameraZone zone = _zones[_zones.Count - 1];
            if (zone.ChangeDistance) _targetDistance = zone.CameraDistance;
            if (zone.ChangeOffset) _targetOffset = zone.TargetOffset;
            _blendTime = zone.BlendTime;
        }

        enabled = true;
    }

    private void Update()
    {
        _composer.CameraDistance = Mathf.SmoothDamp(_composer.CameraDistance, _targetDistance, ref _distanceVel, _blendTime);
        _composer.TargetOffset = Vector3.SmoothDamp(_composer.TargetOffset, _targetOffset, ref _offsetVel, _blendTime);

        // Stop running Update once we've basically reached the target
        if (Mathf.Abs(_composer.CameraDistance - _targetDistance) < 0.001f &&
            (_composer.TargetOffset - _targetOffset).sqrMagnitude < 0.000001f)
        {
            _composer.CameraDistance = _targetDistance;
            _composer.TargetOffset = _targetOffset;
            enabled = false;
        }
    }
}