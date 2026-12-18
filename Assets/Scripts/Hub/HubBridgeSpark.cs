using UnityEngine;

// HubBridgeSpark: the moment the Fire bridge comes back. When its lock opens, arcs jump across the gap
// and the missing piece rises into place. A bridge that was already open (saved) just stands there.
[DisallowMultipleComponent]
public class HubBridgeSpark : MonoBehaviour
{
    public HubLock Lock;
    [Tooltip("The missing piece of the bridge (the same object as in Show When Open of the lock).")]
    public Transform Piece;
    [Tooltip("The two edges of the gap.")]
    public Transform EdgeA;
    public Transform EdgeB;
    public HubArc[] Arcs;

    [Min(0.1f)] public float ArcTime = 1.6f;
    [Min(0.1f)] public float RiseTime = 1.2f;
    [Tooltip("The piece comes from this far below.")]
    [Min(0f)] public float RiseFrom = 10f;
    [Range(0f, 2f)] public float LightStrength = 1f;
    [Min(1f)] public float LightRadius = 16f;
    public SfxType Sound = SfxType.GateCross;

    private bool _wasOpen;
    private float _rise = 1f;    // 0 = below, 1 = in place
    private Vector3 _place;

    private void Start()
    {
        _wasOpen = Lock == null || Lock.IsOpen;
        if (Piece != null) _place = Piece.position;
    }

    private void Update()
    {
        if (!_wasOpen && Lock.IsOpen)
        {
            _wasOpen = true;
            _rise = 0f;
            Strike();
        }

        if (_rise >= 1f || Piece == null) return;

        _rise = Mathf.MoveTowards(_rise, 1f, Time.deltaTime / RiseTime);
        float down = 1f - _rise;
        Piece.position = _place + Vector3.down * (RiseFrom * down * down * down);
    }

    private void Strike()
    {
        if (EdgeA == null || EdgeB == null) return;

        Vector3 side = Vector3.Cross(Vector3.up, EdgeB.position - EdgeA.position).normalized;
        for (int i = 0; i < Arcs.Length; i++)
        {
            Vector3 shift = side * ((i - (Arcs.Length - 1) * 0.5f) * 2f);
            if (Arcs[i] != null) Arcs[i].Strike(EdgeA.position + shift, EdgeB.position + shift, ArcTime);
        }

        Sfx.PlayAt(Sound, (EdgeA.position + EdgeB.position) * 0.5f);

        HubLightDirector lights = HubLightDirector.Instance;
        if (lights == null) return;

        float strength = LightStrength * (GameSettings.Flashes ? 1f : 0.3f);
        lights.Flash(HubLightDirector.FlashUse.Arc, EdgeA.position + Vector3.up, LightRadius, strength, ArcTime);
        lights.Flash(HubLightDirector.FlashUse.Arc, EdgeB.position + Vector3.up, LightRadius, strength, ArcTime);
    }
}
