using UnityEngine;
using UnityEngine.Serialization;

// Rotates the ball mesh to match movement, swaps element materials, and hides visuals on death.
public class BallVisuals : MonoBehaviour
{
    public CC_ELEMENTO Player;
    public Transform BallMesh;
    public Renderer BallRenderer;

    [Header("Rolling")]
    public float BallRadius = 0.5f;
    public float RollSpeedMultiplier = 1f;
    
    [Header("Element Materials")]
    public Material NoPowerMaterial;
    [FormerlySerializedAs("DashMaterial")] public Material FireMaterial;
    [FormerlySerializedAs("DoubleJumpMaterial")] public Material AirMaterial;
    [FormerlySerializedAs("GroundPoundMaterial")] public Material EarthMaterial;
    [FormerlySerializedAs("WallJumpMaterial")] public Material WaterMaterial;

    [Header("Optional Glider")]
    public GameObject ParachuteVisual;

    private Vector3 _lastPosition;
    private Quaternion _rollRotation;
    private PowerUpType _shownPower;
    private bool _wasDead;

    private void Start()
    {
        // Initialize the last position and roll rotation
        _lastPosition = transform.position;
        if (BallMesh != null)
            _rollRotation = BallMesh.rotation;

        _shownPower = Player.CurrentPower;
        ApplyMaterial(_shownPower);
    }

    private void LateUpdate()
    {
        if (Player == null || BallMesh == null || BallRenderer == null) return;

        if (Player.CurrentState == CharacterState.Dead)
        {
            // Hide visuals when dead
            if (BallRenderer.enabled)
                BallRenderer.enabled = false;
            if (ParachuteVisual != null && ParachuteVisual.activeSelf)
                ParachuteVisual.SetActive(false);

            _wasDead = true;
            return;
        }

        if (_wasDead)
        {
            // Reset visuals after respawn
            _wasDead = false;
            BallRenderer.enabled = true;
            _lastPosition = transform.position;
            ApplyMaterial(Player.CurrentPower);
            return;
        }

        UpdateRolling();
        UpdateMaterial();

        if (ParachuteVisual != null && ParachuteVisual.activeSelf != Player.IsGliding)
            ParachuteVisual.SetActive(Player.IsGliding);
    }

    private void UpdateRolling()
    {
        Vector3 moved = transform.position - _lastPosition;
        _lastPosition = transform.position;
        // Skip big position jumps (like respawning) so the ball doesn't spin wildly
        if (moved.magnitude > 5f) return;

        Vector3 up = transform.up;
        Vector3 flatMove = Vector3.ProjectOnPlane(moved, up);
        float distance = flatMove.magnitude;

        if (distance > 0.0001f)
        {
            // Convert distance traveled into roll angle around the axis perpendicular to movement
            float angle = (distance / BallRadius) * Mathf.Rad2Deg * RollSpeedMultiplier;
            Vector3 rollAxis = Vector3.Cross(up, flatMove.normalized);
            _rollRotation = Quaternion.AngleAxis(angle, rollAxis) * _rollRotation;
        }

        BallMesh.rotation = _rollRotation;
    }

    private void UpdateMaterial()
    {
        // Only update the material if the power has changed
        if (Player.CurrentPower == _shownPower) return;
        _shownPower = Player.CurrentPower;
        ApplyMaterial(_shownPower);
    }

    private void ApplyMaterial(PowerUpType power)
    {
        // Set the material based on the current power type
        Material mat = NoPowerMaterial;
        switch (power)
        {
            case PowerUpType.Fire: mat = FireMaterial; break;
            case PowerUpType.Air: mat = AirMaterial; break;
            case PowerUpType.Earth: mat = EarthMaterial; break;
            case PowerUpType.Water: mat = WaterMaterial; break;
        }

        if (mat != null)
            BallRenderer.material = mat;
    }
}