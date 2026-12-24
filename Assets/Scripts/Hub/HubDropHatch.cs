using UnityEngine;

// HubDropHatch: a lid that falls away when its lock opens (the Air hatch, once its 3 pins are broken).
// Put it on an object that stays active. The lid itself also goes in "Hide When Open" of the lock:
// from the open to the end of the fall this script holds the lock's Hide Delay, then hides the lid itself.
//   - Wait For Shot off, or a lock with no unlock shot : it falls at the open
//   - Wait For Shot on, and a shot plays               : the shot calls Drop() at its beat (HubUnlockShot > Hatch)
[DisallowMultipleComponent]
public class HubDropHatch : MonoBehaviour
{
    public HubLock Lock;
    public Transform Hatch;
    [Min(0.1f)] public float FallTime = 0.8f;
    [Min(0f)] public float FallDistance = 14f;
    public SfxType Sound = SfxType.CrumbleFall;

    [Tooltip("The unlock shot starts the fall. With no shot, the lid falls at the open anyway.")]
    public bool WaitForShot = false;

    [Header("Landing (optional)")]
    [Tooltip("Played where the lid lands (Looping OFF, Play On Awake OFF, not a child of the lid). Empty = the lid just disappears at the end of its fall.")]
    public ParticleSystem LandBurst;
    public SfxType LandSound = SfxType.BlockBreak;
    [Tooltip("A short light on the ground where it lands (dark hub). 0 = none.")]
    [Range(0f, 2f)] public float LandLight = 0f;
    [Min(1f)] public float LandLightRadius = 16f;
    [Min(0.05f)] public float LandLightSeconds = 0.8f;

    private bool _wasOpen;
    private bool _waiting;   // open, but its shot has not dropped it yet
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
            _waiting = true;
            Lock.HoldHide();
        }

        // no shot: the world is revealed in the frame it opens. A shot that never dropped it: at its reveal.
        if (_waiting && (!WaitForShot || Lock.IsRevealed)) Drop();

        if (_time < 0f || _time >= FallTime) return;

        _time = Mathf.Min(_time + Time.deltaTime, FallTime);
        float k = _time / FallTime;
        Hatch.position = _place + Vector3.down * (FallDistance * k * k);
        if (_time >= FallTime) Land();
    }

    // The fall starts now (once per open). Does nothing while the lock is closed.
    public void Drop()
    {
        if (!_waiting) return;
        _waiting = false;
        if (!Hatch.gameObject.activeInHierarchy) return;   // the shot ended early: the lock has already hidden it

        _time = 0f;

        // no collision during the fall: the ball drops through
        foreach (Collider item in Hatch.GetComponentsInChildren<Collider>())
            item.enabled = false;

        Sfx.PlayAt(Sound, _place);
    }

    private void Land()
    {
        if (!Hatch.gameObject.activeInHierarchy) return;

        Vector3 ground = Hatch.position;
        Lock.HideAtOnce();
        if (LandBurst == null) return;

        LandBurst.transform.position = ground;
        LandBurst.Play(true);
        Sfx.PlayAt(LandSound, ground);

        HubLightDirector lights = HubLightDirector.Instance;
        if (lights == null || LandLight <= 0f) return;
        bool soft = !GameSettings.Flashes;
        lights.Flash(HubLightDirector.FlashUse.Arc, ground, LandLightRadius, LandLight * (soft ? 0.4f : 1f), LandLightSeconds, soft);
    }

    // Test Shot: the lid back in its place, solid, ready to fall at the next open (or staying there if the lock is open)
    public void PutBack()
    {
        if (!_ready || Lock == null || Hatch == null) return;

        _wasOpen = Lock.IsOpen;
        _waiting = false;
        _time = -1f;
        Hatch.position = _place;
        foreach (Collider item in Hatch.GetComponentsInChildren<Collider>(true))
            item.enabled = true;
        if (LandBurst != null) LandBurst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
