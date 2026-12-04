using UnityEngine;

// A cannon that shoots RIDEABLE platforms on a fixed rhythm. A platform flies straight, is harmless,
// and bursts when it reaches a solid block or the end of its Range. If you stand on it, you fall.
//
// STRUCTURE (the menu GameObject > Elemento > Air > Ship Cannon builds it):
//   ShipCannon       this script (its own scale stays 1)
//    +- Body         the solid cannon block
//    +- Platform     the TEMPLATE: NeonBlock + PhysicsMover + ShipPlatform (copied at start, then reused)
//    +- BurstEffect  Particle System, optional
//
// AIM with Direction (1,0 = right, -1,0 = left, 0,1 = up). Do not rotate the object.
// The first block in the way is measured ONCE when the level starts.
// FAIRNESS: everything follows the LEVEL CLOCK, so every retry is identical.
public class ShipCannon : MonoBehaviour, IResettable
{
    [Header("Platform size")]
    [Range(2f, 6f)] public float PlatformWidth = 4f;

    [Header("Shots")]
    public Vector2 Direction = Vector2.right;
    public float Speed = 5f;
    // seconds between two platforms
    public float Interval = 3f;
    // seconds before the first one
    public float Delay = 0f;
    // maximum flight distance
    public float Range = 20f;
    // distance between the cannon's pivot and the back of a new platform
    public float MuzzleDistance = 1.1f;

    [Header("Warning")]
    // the platform blinks shortly before it bursts
    public bool Flicker = true;
    public float FlickerTime = 0.6f;

    [Header("Look")]
    // the barrel turns to follow Direction and kicks back at each shot (filled by the menu)
    public Transform Barrel;
    public float Recoil = 0.25f;
    public float RecoilTime = 0.25f;

    [Header("Filled by the menu")]
    public ShipPlatform Platform;
    public ParticleSystem BurstEffect;

    private const float PlatformHeight = 1f;
    private const float PlatformDepth = 2f;

    private ShipPlatform[] _slots;
    private bool[] _live;
    private Vector3 _direction;
    private Vector3 _origin;        // center of a platform that was just shot
    private float _distance;        // real flight distance (Range, or up to the first block)
    private float _lifetime;
    private float _time;
    private float _committedTime;
    private float _lastStep = -1f;
    private int _lastShot = -1;

    private void OnValidate()
    {
        PlatformWidth = Mathf.Round(PlatformWidth * 2f) / 2f;
        AimBarrel();

        // not while playing: the platforms are then moved by the cannon
        if (!Application.isPlaying && Platform != null && Platform.TryGetComponent(out NeonBlock block))
        {
            ApplySize(block);

            // show the template where the platforms come out
            Platform.transform.localPosition = (Vector3)StartOffset();
        }
    }

    private void ApplySize(NeonBlock block)
    {
        block.Anchor = NeonBlock.AnchorType.Center;
        block.CellSize = 0.5f;
        block.Size = new Vector3Int(Mathf.RoundToInt(PlatformWidth * 2f),
                                    Mathf.RoundToInt(PlatformHeight * 2f),
                                    Mathf.RoundToInt(PlatformDepth * 2f));
        block.Apply();
    }

    private void AimBarrel()
    {
        if (Barrel == null) return;

        Vector2 d = Direction.sqrMagnitude > 0.001f ? Direction.normalized : Vector2.right;
        Barrel.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
    }

    // the barrel slides back a little right after a shot (calculated from the clock, so retries look the same)
    private void KickBarrel()
    {
        if (Barrel == null) return;

        Vector2 d = Direction.sqrMagnitude > 0.001f ? Direction.normalized : Vector2.right;
        float kick = 0f;
        int shot = ShotNumber();

        if (shot >= 0)
        {
            float since = _time - Delay - shot * Mathf.Max(Interval, 0.2f);
            kick = Recoil * Mathf.Clamp01(1f - since / Mathf.Max(RecoilTime, 0.05f));
        }

        Barrel.localPosition = -(Vector3)d * kick;
    }

    private Vector2 StartOffset()
    {
        Vector2 d = Direction.sqrMagnitude > 0.001f ? Direction.normalized : Vector2.right;
        float half = Mathf.Abs(d.x) * PlatformWidth * 0.5f + Mathf.Abs(d.y) * PlatformHeight * 0.5f;
        return d * (MuzzleDistance + half);
    }

    private void Start()
    {
        if (Platform == null)
        {
            Debug.LogWarning("ShipCannon: no Platform assigned.", this);
            enabled = false;
            return;
        }

        if (Platform.TryGetComponent(out NeonBlock block))
            ApplySize(block);

        AimBarrel();
        _direction = Direction.sqrMagnitude > 0.001f ? (Vector3)Direction.normalized : Vector3.right;
        _origin = transform.position + (Vector3)StartOffset();

        _distance = MeasureFlight();
        _lifetime = _distance / Mathf.Max(Speed, 0.01f);

        int count = Mathf.CeilToInt(_lifetime / Mathf.Max(Interval, 0.2f)) + 1;
        _slots = new ShipPlatform[count];
        _live = new bool[count];

        // make all the copies first, then set them up
        _slots[0] = Platform;
        for (int i = 1; i < count; i++)
            _slots[i] = Instantiate(Platform, Platform.transform.parent);

        for (int i = 0; i < count; i++)
        {
            _slots[i].name = "Platform_" + i;
            _slots[i].Setup(this, i);
            _slots[i].SetSolid(false);
            _slots[i].SetVisible(false);
        }

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);

        Teleport();
    }

    // How far a platform can fly before a solid collider is in the way
    private float MeasureFlight()
    {
        Collider[] templateColliders = Platform.GetComponentsInChildren<Collider>();
        foreach (Collider c in templateColliders) c.enabled = false;

        Physics.SyncTransforms();

        Vector3 half = new Vector3(PlatformWidth * 0.5f - 0.05f, PlatformHeight * 0.5f - 0.05f, PlatformDepth * 0.5f - 0.05f);
        RaycastHit[] hits = Physics.BoxCastAll(_origin, half, _direction, Quaternion.identity, Range,
            Physics.AllLayers, QueryTriggerInteraction.Ignore);

        float distance = Range;

        foreach (RaycastHit hit in hits)
        {
            if (hit.distance <= 0f) continue;                                   // already touching at the start
            if (hit.collider.transform.IsChildOf(transform)) continue;          // the cannon itself
            if (hit.collider.GetComponentInParent<CC_ELEMENTO>() != null) continue;
            if (hit.collider.GetComponentInParent<ShipPlatform>() != null) continue;

            distance = Mathf.Min(distance, hit.distance);
        }

        foreach (Collider c in templateColliders) c.enabled = true;

        return distance;
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    // Called by each platform on every KCC step. The clock advances only once per step.
    public Vector3 Step(int slot, float deltaTime)
    {
        if (_lastStep != Time.fixedTime)
        {
            _lastStep = Time.fixedTime;

            LevelManager level = LevelManager.Instance;
            if (level == null || level.IsClockRunning || level.IsFinished)
                _time += deltaTime;

            int shot = ShotNumber();
            if (shot > _lastShot)
            {
                _lastShot = shot;
                Sfx.PlayAt(SfxType.CannonShoot, transform.position);
            }

            KickBarrel();
        }

        bool live = Evaluate(slot, out float age);
        ShipPlatform platform = _slots[slot];

        if (!live)
        {
            if (_live[slot])
            {
                Burst(_origin + _direction * _distance);
                _live[slot] = false;
                platform.SetSolid(false);
                platform.SetVisible(false);
                platform.Mover.SetPosition(_origin);
            }

            return _origin;
        }

        Vector3 position = _origin + _direction * Speed * age;

        if (!_live[slot])
        {
            // a new shot: jump to its place first, then switch it on
            _live[slot] = true;
            platform.Mover.SetPosition(position);
            platform.SetSolid(true);
        }

        platform.SetVisible(IsShown(age));
        return position;
    }

    private bool IsShown(float age)
    {
        if (!Flicker || _lifetime - age > FlickerTime) return true;
        return Mathf.Repeat(age, 0.12f) < 0.07f;
    }

    private void Burst(Vector3 position)
    {
        Sfx.PlayAt(SfxType.CrumbleFall, position);

        if (BurstEffect != null)
        {
            BurstEffect.transform.position = position;
            BurstEffect.Play(true);
        }
    }

    private int ShotNumber()
    {
        if (_time < Delay) return -1;
        return Mathf.FloorToInt((_time - Delay) / Mathf.Max(Interval, 0.2f));
    }

    // Is the platform of this slot flying now, and since how long?
    private bool Evaluate(int slot, out float age)
    {
        age = 0f;
        int k = ShotNumber();
        if (k < 0) return false;

        int count = _slots.Length;
        int mine = k - (((k - slot) % count) + count) % count;
        if (mine < 0) return false;

        age = _time - (Delay + mine * Mathf.Max(Interval, 0.2f));
        return age >= 0f && age <= _lifetime;
    }

    // Puts every platform where it must be right now, with no burst (start and respawn)
    private void Teleport()
    {
        _lastShot = ShotNumber();
        KickBarrel();

        for (int i = 0; i < _slots.Length; i++)
        {
            _live[i] = Evaluate(i, out float age);
            Vector3 position = _live[i] ? _origin + _direction * Speed * age : _origin;

            _slots[i].Mover.SetPosition(position);
            _slots[i].SetSolid(_live[i]);
            _slots[i].SetVisible(_live[i] && IsShown(age));
        }
    }

    public void CommitState()
    {
        _committedTime = _time;
    }

    public void ResetObject()
    {
        _time = _committedTime;

        if (BurstEffect != null)
            BurstEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        if (_slots != null)
            Teleport();
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Vector3 start = transform.position + (Vector3)StartOffset();
        Vector3 end = start + (Vector3)Direction.normalized * Range;
        Vector3 size = new Vector3(PlatformWidth, PlatformHeight, PlatformDepth);

        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.8f);
        Gizmos.DrawWireCube(start, size);
        Gizmos.DrawWireCube(end, size);
        Gizmos.DrawLine(start, end);
    }
#endif
}
