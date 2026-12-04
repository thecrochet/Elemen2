using KinematicCharacterController;
using UnityEngine;

// One platform shot by a ShipCannon. The cannon decides where it is; the KCC PhysicsMover moves it,
// so the ball rides on it and can jump from it like on a MovingPlatform.
[RequireComponent(typeof(PhysicsMover))]
public class ShipPlatform : MonoBehaviour, IMoverController
{
    private ShipCannon _cannon;
    private int _slot;
    private Collider[] _colliders;
    private Renderer[] _renderers;
    private Quaternion _rotation;
    private bool _solid = true;
    private bool _visible = true;

    public PhysicsMover Mover { get; private set; }

    // called once by the cannon when the level starts
    public void Setup(ShipCannon cannon, int slot)
    {
        _cannon = cannon;
        _slot = slot;
        _rotation = transform.rotation;
        _colliders = GetComponentsInChildren<Collider>(true);
        _renderers = GetComponentsInChildren<Renderer>(true);
        Mover = GetComponent<PhysicsMover>();
        Mover.MoverController = this;
    }

    public void SetSolid(bool solid)
    {
        if (_solid == solid) return;
        _solid = solid;

        for (int i = 0; i < _colliders.Length; i++)
            _colliders[i].enabled = solid;
    }

    public void SetVisible(bool visible)
    {
        if (_visible == visible) return;
        _visible = visible;

        for (int i = 0; i < _renderers.Length; i++)
            _renderers[i].enabled = visible;
    }

    public void UpdateMovement(out Vector3 goalPosition, out Quaternion goalRotation, float deltaTime)
    {
        goalRotation = _rotation;
        goalPosition = _cannon != null ? _cannon.Step(_slot, deltaTime) : transform.position;
    }
}
