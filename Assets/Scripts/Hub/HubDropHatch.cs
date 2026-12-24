using UnityEngine;

// HubDropHatch: a lid that falls away when its lock opens (the Air hatch, once its 3 pins are broken).
// Put it on an object that stays active. The lid itself also goes in "Hide When Open" of the lock:
// the lock hides it after its Hide Delay (1 s), the fall must be over before that.
[DisallowMultipleComponent]
public class HubDropHatch : MonoBehaviour
{
    public HubLock Lock;
    public Transform Hatch;
    [Min(0.1f)] public float FallTime = 0.8f;
    [Min(0f)] public float FallDistance = 14f;
    public SfxType Sound = SfxType.CrumbleFall;

    private bool _wasOpen;
    private float _time = -1f;
    private Vector3 _place;
    private bool _ready;

    private void Start()
    {
        _ready = true;
        _wasOpen = Lock == null || Hatch == null || Lock.IsOpen;
        if (Hatch != null) _place = Hatch.position;
    }

    private void Update()
    {
        if (!_wasOpen && Lock.IsOpen)
        {
            _wasOpen = true;
            _time = 0f;

            // no collision during the fall: the ball drops through
            foreach (Collider item in Hatch.GetComponentsInChildren<Collider>())
                item.enabled = false;

            Sfx.PlayAt(Sound, _place);
        }

        if (_time < 0f || _time >= FallTime) return;

        _time = Mathf.Min(_time + Time.deltaTime, FallTime);
        float k = _time / FallTime;
        Hatch.position = _place + Vector3.down * (FallDistance * k * k);
    }

    // Test Shot: the lid back in its place, solid, ready to fall at the next open (or staying there if the lock is open)
    public void PutBack()
    {
        if (!_ready || Lock == null || Hatch == null) return;

        _wasOpen = Lock.IsOpen;
        _time = -1f;
        Hatch.position = _place;
        foreach (Collider item in Hatch.GetComponentsInChildren<Collider>(true))
            item.enabled = true;
    }
}
