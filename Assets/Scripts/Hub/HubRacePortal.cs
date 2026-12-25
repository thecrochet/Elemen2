using UnityEngine;

// The vortex of a hub race: roll over it and the race card opens. To open it again, roll out and back in.
// It shows once the HubLock of its world is revealed. The object stays active; only "Visual" is switched on and off.
//
// Like GravityShaft, it checks every frame if the ball is over it instead of using trigger events:
// a teleport, a respawn or a frozen game can never leave it in a wrong state.
public class HubRacePortal : MonoBehaviour
{
    public HubRaceData Data;
    [Tooltip("The look (a child), off until the world is open and during a race.")]
    public GameObject Visual;
    [Tooltip("Where the ball stands after LEAVE (a child, outside the radius).")]
    public Transform LeavePoint;
    [Tooltip("The card opens when the ball is closer than this to the middle.")]
    [Min(0.5f)] public float Radius = 1.5f;
    [Tooltip("Only while the ball is lower than this above the floor.")]
    [Min(0.5f)] public float Height = 2.5f;
    [Tooltip("Found by itself (Data > Lock Id) if empty.")]
    public HubLock Lock;

    [Header("The vortex turns")]
    [Tooltip("Degrees per second when nobody is near.")]
    public float RestSpin = 25f;
    [Tooltip("Degrees per second when the ball is at the vortex.")]
    public float NearSpin = 220f;
    [Tooltip("It starts to turn faster when the ball is closer than this.")]
    [Min(0.5f)] public float NearDistance = 14f;
    [Tooltip("How fast it speeds up and calms down (bigger = faster).")]
    [Min(0.1f)] public float SpinSmoothing = 3f;

    // HubRace hides it during a race
    public bool Hidden { get; set; }

    private bool _inside;
    private float _angle;
    private float _wake;   // 0 = calm, 1 = the ball is there
    private Quaternion _rest;

    private void Start()
    {
        if (Data == null)
        {
            Debug.LogWarning("HubRacePortal: Data is empty.", this);
            enabled = false;
            return;
        }

        if (Lock == null)
        {
            foreach (HubLock hubLock in FindObjectsByType<HubLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (hubLock.Id == Data.LockId) Lock = hubLock;
        }

        if (Visual != null) _rest = Visual.transform.localRotation;
        if (Lock == null) Debug.LogWarning("HubRacePortal: no HubLock with the Id '" + Data.LockId + "', the race stays closed.", this);
        Show();
    }

    private bool Show()
    {
        bool shown = !Hidden && Lock != null && Lock.IsRevealed;
        if (Visual != null && Visual.activeSelf != shown) Visual.SetActive(shown);
        return shown;
    }

    private void Update()
    {
        HubRace race = HubRace.Instance;
        bool shown = Show();
        if (race == null || race.Player == null) return;

        Vector3 from = race.Player.BallCenterPosition - transform.position;
        if (shown) Turn(from.magnitude, Time.deltaTime);
        bool inside = from.y > -0.5f && from.y < Height && from.x * from.x + from.z * from.z < Radius * Radius;

        // came in while it could not open (an unlock shot...): it waits for the next time, it never opens by itself
        bool entered = inside && !_inside;
        _inside = inside;
        if (entered && shown) race.OpenOffer(this);
    }

    private void Turn(float distance, float dt)
    {
        if (Visual == null) return;
        float near = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(distance / NearDistance));
        _wake = Mathf.Lerp(_wake, near, 1f - Mathf.Exp(-SpinSmoothing * dt));
        _angle = Mathf.Repeat(_angle + Mathf.Lerp(RestSpin, NearSpin, _wake) * dt, 360f);
        Visual.transform.localRotation = Quaternion.AngleAxis(_angle, Vector3.up) * _rest;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Data != null ? Data.Color : Color.white;
        Gizmos.DrawWireCube(transform.position + Vector3.up * Height * 0.5f, new Vector3(Radius * 2f, Height, Radius * 2f));
        if (LeavePoint != null) Gizmos.DrawWireSphere(LeavePoint.position + Vector3.up * 0.5f, 0.5f);
    }
}
