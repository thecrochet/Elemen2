using Unity.Cinemachine;
using UnityEngine;

// One end of an ElectricCable: the door. The ball that touches it goes into the cable.
// The cable places it, sizes it and fills "Cable" and "Is Start" by itself: there is nothing to set here.
//
// The picture is a round version of the electricity gate (same shader, Elemento/Gate/ElementGate, element Base).
[RequireComponent(typeof(SphereCollider))]
[DisallowMultipleComponent]
public class ElectricCableNode : MonoBehaviour
{
    [Tooltip("The Quad with the M_Cable_Node material (a child, no collider).")]
    public Renderer Picture;

    [Header("Flash when the ball goes in or out")]
    [Min(0f)] public float FlashTime = 0.35f;
    [Range(0f, 3f)] public float FlashStrength = 1.2f;

    [Header("Filled by the cable")]
    public ElectricCable Cable;
    public bool IsStart;

    private static readonly int FlashId = Shader.PropertyToID("_Flash");
    private static readonly int ColorAId = Shader.PropertyToID("_ColorA");
    private static readonly int ColorBId = Shader.PropertyToID("_ColorB");
    private static readonly int FillId = Shader.PropertyToID("_FillColor");
    private static readonly int SpeedId = Shader.PropertyToID("_Speed");

    private static Transform s_camera;   // the game camera, shared by every node

    private MaterialPropertyBlock _block;
    private float _flashTimer;

    // Called by the cable every time its shape changes
    public void Place(ElectricCable cable, bool isStart, Vector3 localPosition, float size)
    {
        Cable = cable;
        IsStart = isStart;
        transform.localPosition = localPosition;

        if (TryGetComponent(out SphereCollider zone))
        {
            zone.isTrigger = true;
            zone.center = Vector3.zero;
            zone.radius = size * 0.4f;   // a bit smaller than the picture
        }

        if (Picture != null)
            Picture.transform.localScale = new Vector3(size, size, 1f);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (Cable == null || !Cable.isActiveAndEnabled || !Cable.CanCatch) return;
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;

        player.EnterCable(Cable, IsStart);
    }

    public void Flash()
    {
        if (Picture == null || FlashTime <= 0f || !GameSettings.Flashes) return;
        _flashTimer = FlashTime;
    }

    // No power: a grey ring that does not move. Lit = the colors of its material again. (HubCableLink)
    public void SetDead(bool dead, Color color)
    {
        if (Picture == null) return;

        _block ??= new MaterialPropertyBlock();
        _block.Clear();

        if (dead)
        {
            _block.SetColor(ColorAId, color);
            _block.SetColor(ColorBId, color);
            _block.SetColor(FillId, Color.black);
            _block.SetFloat(SpeedId, 0f);
        }

        Picture.SetPropertyBlock(_block);
    }

    // A Quad seen from the side disappears: it takes the direction of the camera
    public static void TurnToCamera(Transform picture)
    {
        if (s_camera == null)
        {
            // (the camera of the hub has no MainCamera tag: ask Cinemachine)
            CinemachineBrain brain = CinemachineBrain.ActiveBrainCount > 0 ? CinemachineBrain.GetActiveBrain(0) : null;
            Camera main = brain != null ? brain.OutputCamera : Camera.main;
            if (main == null) return;
            s_camera = main.transform;
        }

        picture.rotation = s_camera.rotation;
    }

    private void LateUpdate()
    {
        if (Cable != null && Cable.FaceCamera && Picture != null && Picture.enabled) TurnToCamera(Picture.transform);
    }

    // the flash fades out (nothing happens here the rest of the time)
    private void Update()
    {
        if (_flashTimer <= 0f || Picture == null) return;

        _flashTimer = Mathf.Max(0f, _flashTimer - Time.deltaTime);
        float left = _flashTimer / Mathf.Max(FlashTime, 0.01f);

        _block ??= new MaterialPropertyBlock();
        Picture.GetPropertyBlock(_block);
        _block.SetFloat(FlashId, FlashStrength * left * left);
        Picture.SetPropertyBlock(_block);
    }
}
