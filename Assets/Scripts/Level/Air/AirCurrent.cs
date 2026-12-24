using System.Collections.Generic;
using UnityEngine;

// The shared part of the two wind objects (UpdraftFan and GustLane).
// A current only acts on a ball that is GLIDING inside it (CC_ELEMENTO reads the list "All").
// No trigger collider is needed: the script checks by math if the ball is inside the rectangle.
//
// INTERMITTENT (tick box): On Time, then Off Time, again and again. The arrows blink just before it comes back.
// The rhythm follows the LEVEL CLOCK, so every retry is identical.
public abstract class AirCurrent : MonoBehaviour, IResettable
{
    // every current that is switched on in the scene
    public static readonly List<AirCurrent> All = new List<AirCurrent>(16);

    [Header("Rhythm")]
    public bool Intermittent = false;
    public float OnTime = 2f;
    public float OffTime = 1.5f;
    // the arrows blink during the last part of the Off Time
    public float WarnTime = 0.4f;
    // shifts this current in the cycle (use it to make two fans go in turns)
    public float TimeOffset = 0f;

    [Header("Look (filled by the menu)")]
    public Transform Arrows;

    private Renderer _arrowRenderer;
    private float _time;
    private float _committedTime;
    private bool _warning;

    // True while the wind blows
    public bool IsBlowing { get; private set; } = true;

    // Is this world position inside the current?
    public abstract bool Contains(Vector3 point);

    // Puts the arrows at the right size and place
    public abstract void Apply();

    protected virtual void OnValidate()
    {
        Apply();
    }

    private void OnEnable()
    {
        All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    private void Start()
    {
        Apply();

        if (Arrows != null)
            _arrowRenderer = Arrows.GetComponent<Renderer>();

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);

        UpdateRhythm(true);
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    private void FixedUpdate()
    {
        LevelManager level = LevelManager.Instance;

        if (level == null || level.IsClockRunning || level.IsFinished)
            _time += Time.fixedDeltaTime;

        UpdateRhythm(false);
    }

    // silent = at the start and after a respawn: no sound
    private void UpdateRhythm(bool silent)
    {
        bool blowing = true;
        bool visible = true;
        bool warning = false;

        if (Intermittent)
        {
            float on = Mathf.Max(OnTime, 0.1f);
            float off = Mathf.Max(OffTime, 0.1f);
            float t = Mathf.Repeat(_time + TimeOffset, on + off);

            blowing = t < on;
            visible = blowing;

            // warning: blink before the wind comes back
            if (!blowing && t > on + off - WarnTime)
            {
                warning = true;
                visible = Mathf.Repeat(t, 0.12f) < 0.06f;
            }
        }

        if (warning && !_warning && !silent)
            Sfx.PlayAt(SfxType.AirCurrentWarn, transform.position);

        _warning = warning;

        IsBlowing = blowing;

        if (_arrowRenderer != null)
            _arrowRenderer.enabled = visible;
    }

    public void CommitState()
    {
        _committedTime = _time;
    }

    public void ResetObject()
    {
        _time = _committedTime;
        UpdateRhythm(true);
    }
}
