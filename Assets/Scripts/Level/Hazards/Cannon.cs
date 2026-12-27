using UnityEngine;

// A cannon that shoots a projectile on a timer. The projectile kills on touch (it carries the Hazard script).
//
// STRUCTURE (the menu GameObject > Elemento > Hazards > Cannon builds it):
//   Cannon           this script + a solid Box Collider
//    +- Body, Barrel pictures, no collider
//    +- Muzzle       empty object at the tip of the barrel: the shots start here
//    +- Projectile   the TEMPLATE: a Sphere Collider [trigger] + Hazard + a picture child.
//                    The script makes copies of it when the game starts (a few, reused forever: nothing is created while playing)
//    +- ShootEffect  Particle System (Play On Awake OFF, Looping OFF), plays at each shot (optional)
//
// AIM: turn the whole Cannon object. "Local Direction" (1,0,0) means "along the red arrow of the Cannon".
//
// FAIRNESS: every shot is calculated from the LEVEL CLOCK, not from its own timer:
//   - it only flies while the level clock runs
//   - after a death every shot is exactly where it was at your last checkpoint
// So every retry shows exactly the same pattern.
//
// WALLS: a shot disappears on the first SOLID collider in its way (triggers, the ball and this cannon are ignored).
// When a breakable block is gone, the next shots fly through the hole. Range is only the MAXIMUM distance.
// Do not put the cannon on a moving platform.
[DisallowMultipleComponent]
public class Cannon : MonoBehaviour, IResettable
{
    [Header("Shots")]
    // The template projectile (a child of the cannon). It must have a trigger collider and the Hazard script.
    public GameObject Projectile;

    // Where the shots start (an empty child at the tip of the barrel). Empty = the cannon's own position.
    public Transform Muzzle;

    // The direction of the shots, in the cannon's own space (1,0,0 = along its red arrow)
    public Vector3 LocalDirection = Vector3.right;

    // Units per second
    public float Speed = 8f;

    // Seconds between two shots
    public float Interval = 2f;

    // Seconds before the first shot (put two cannons out of step with this)
    public float Delay = 0f;

    // How far a shot flies before it disappears (world units)
    public float Range = 14f;

    [Header("Walls")]
    // ON = solid blocks stop the shots. OFF = the shots fly through everything until the end of Range.
    public bool StopAtWalls = true;

    // Which layers stop the shots: Default, Destructible, Hazard, Interactable (not Props: decor never changes gameplay)
    public LayerMask WallLayers = (1 << 0) | (1 << 6) | (1 << 7) | (1 << 8);

    // Thickness of the wall check. Smaller than the shot, so a shot can fly just above a floor without touching it.
    [Range(0.05f, 0.28f)] public float WallCheckRadius = 0.2f;

    [Header("Look (optional)")]
    public ParticleSystem ShootEffect;

    private Transform[] _slots;
    private Rigidbody[] _bodies;
    private bool[] _live;

    // the wall check, for each projectile
    private int[] _shotOf;          // the number of the shot it is flying now (-1 = none)
    private int[] _stoppedShot;     // the number of the last shot that hit a wall (-1 = none)
    private float[] _travelled;     // how far that shot is already checked
    private bool _syncWalls;        // after a respawn: blocks may have moved back, tell the physics first

    // shared by all the cannons, so nothing is created while playing
    private static readonly RaycastHit[] WallHits = new RaycastHit[32];

    // optional: a DestructibleObject on the same object makes the cannon breakable (see the context menu at the bottom).
    // A broken cannon is hidden and stops shooting. It comes back when the player respawns, unless a checkpoint was reached after.
    private DestructibleObject _destructible;
    private bool _wasBroken;

    private float _time;            // the cannon's own clock
    private float _committedTime;   // the "save"
    private int _lastShot = -1;     // number of the last shot that was fired (for the shoot effect)

    private void Start()
    {
        if (Projectile == null)
        {
            Debug.LogWarning("Cannon: no Projectile assigned.", this);
            enabled = false;
            return;
        }

        float interval = Mathf.Max(Interval, 0.1f);
        float lifetime = Range / Mathf.Max(Speed, 0.01f);

        // enough projectiles so that every shot that is still flying has its own
        int count = Mathf.CeilToInt(lifetime / interval) + 1;

        _slots = new Transform[count];
        _bodies = new Rigidbody[count];
        _live = new bool[count];
        _shotOf = new int[count];
        _stoppedShot = new int[count];
        _travelled = new float[count];

        for (int i = 0; i < count; i++)
        {
            GameObject copy = i == 0 ? Projectile : Instantiate(Projectile, Projectile.transform.parent);
            copy.name = Projectile.name + "_" + i;

            // a kinematic body moves only when WE tell it to (no gravity, no pushing)
            if (!copy.TryGetComponent(out Rigidbody body))
                body = copy.AddComponent<Rigidbody>();

            body.isKinematic = true;
            body.useGravity = false;

            _slots[i] = copy.transform;
            _bodies[i] = body;

            copy.SetActive(false);
        }

        // Copying a NeonShapeMesh makes the copy delete the picture it shares with the original,
        // so the original (shot 0) draws its picture again. Without this, shot 0 is invisible but still deadly.
        foreach (NeonShapeMesh picture in Projectile.GetComponentsInChildren<NeonShapeMesh>(true))
            picture.Build();

        TryGetComponent(out _destructible);

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);

        RestartShots();
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    private void FixedUpdate()
    {
        // destroyed: no clock, no shots (the projectiles in flight disappear too)
        if (_destructible != null && _destructible.IsBroken)
        {
            if (!_wasBroken)
            {
                _wasBroken = true;
                HideAll();
            }

            return;
        }

        if (_wasBroken)
        {
            _wasBroken = false;
            RestartShots();
        }

        // only runs while the level clock runs (or after the finish)
        LevelManager level = LevelManager.Instance;

        if (level == null || level.IsClockRunning || level.IsFinished)
            _time += Time.fixedDeltaTime;

        int shot = ShotNumber();

        if (shot > _lastShot)
        {
            _lastShot = shot;

            Sfx.PlayAt(SfxType.CannonShoot, transform.position);

            if (ShootEffect != null)
                ShootEffect.Play(true);
        }

        UpdateProjectiles();
    }

    // Start, respawn, cannon repaired: forget the shots in flight. The next physics step (0.02 s later) puts each one
    // back where the clock says, and checks its whole path again (the broken blocks are back by then).
    private void RestartShots()
    {
        _lastShot = ShotNumber();
        _syncWalls = true;

        HideAll();

        for (int i = 0; i < _slots.Length; i++)
        {
            _shotOf[i] = -1;
            _stoppedShot[i] = -1;
            _travelled[i] = 0f;
        }
    }

    private void HideAll()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            _slots[i].gameObject.SetActive(false);
            _live[i] = false;
        }
    }

    // The number of the latest shot that was fired (-1 = none yet). Shot 0 is fired at "Delay".
    private int ShotNumber()
    {
        if (_time < Delay) return -1;

        return Mathf.FloorToInt((_time - Delay) / Mathf.Max(Interval, 0.1f));
    }

    // Puts every projectile where it must be at this moment. The position only depends on the clock.
    private void UpdateProjectiles()
    {
        if (_syncWalls)
        {
            _syncWalls = false;
            Physics.SyncTransforms();
        }

        float interval = Mathf.Max(Interval, 0.1f);
        float speed = Mathf.Max(Speed, 0.01f);
        float lifetime = Range / speed;

        int k = ShotNumber();
        int count = _slots.Length;

        Vector3 direction = transform.TransformDirection(LocalDirection).normalized;
        Vector3 origin = (Muzzle != null ? Muzzle : transform).position;

        for (int j = 0; j < count; j++)
        {
            bool live = false;
            float travel = 0f;

            if (k >= 0)
            {
                // each projectile handles every "count"-th shot: this is the latest shot that belongs to projectile j
                int mine = k - (((k - j) % count) + count) % count;

                if (mine >= 0)
                {
                    float age = _time - (Delay + mine * interval);
                    travel = speed * age;
                    live = age >= 0f && age <= lifetime && !HitsWall(j, mine, origin, direction, travel);
                }
            }

            GameObject go = _slots[j].gameObject;

            if (live)
            {
                Vector3 position = origin + direction * travel;

                if (!_live[j])
                {
                    // a new shot starts: put it at its place first, then show it
                    _slots[j].position = position;
                    go.SetActive(true);
                    _live[j] = true;
                }

                _bodies[j].MovePosition(position);
            }
            else if (_live[j])
            {
                go.SetActive(false);
                _live[j] = false;
            }
        }
    }

    // Did this shot meet a wall? Only the part it flew since the last check is tested, so it cannot jump over a thin block.
    // A stopped shot stays stopped, even if the block breaks just after.
    private bool HitsWall(int slot, int shot, Vector3 origin, Vector3 direction, float travel)
    {
        if (!StopAtWalls) return false;
        if (_stoppedShot[slot] == shot) return true;

        // a new shot is checked from the muzzle
        float from = _shotOf[slot] == shot ? _travelled[slot] : 0f;

        _shotOf[slot] = shot;
        _travelled[slot] = travel;

        if (FirstWall(origin + direction * from, direction, travel - from) < 0f) return false;

        _stoppedShot[slot] = shot;
        return true;
    }

    // The distance to the first wall on this path (-1 = the path is free)
    private float FirstWall(Vector3 start, Vector3 direction, float length)
    {
        int hits = Physics.SphereCastNonAlloc(start, WallCheckRadius, direction, WallHits, Mathf.Max(length, 0.001f),
                                              WallLayers, QueryTriggerInteraction.Ignore);
        float nearest = -1f;

        for (int i = 0; i < hits; i++)
        {
            Collider wall = WallHits[i].collider;

            if (wall.transform.IsChildOf(transform)) continue;                  // the cannon itself
            if (wall.TryGetComponent(out CC_ELEMENTO _)) continue;              // the ball: the Hazard script kills it

            if (nearest < 0f || WallHits[i].distance < nearest)
                nearest = WallHits[i].distance;
        }

        return nearest;
    }

    // SAVE (start of the level and at each checkpoint)
    public void CommitState()
    {
        _committedTime = _time;
    }

    // LOAD (at each respawn)
    public void ResetObject()
    {
        _time = _committedTime;

        if (_slots != null)
            RestartShots();
    }

#if UNITY_EDITOR
    // Right click the Cannon component title > Make Destroyable by Ground Pound.
    // Open the Cannon PREFAB first (double click it) so every variant gets it.
    [ContextMenu("Make Destroyable by Ground Pound")]
    private void MakeDestroyable()
    {
        if (!UnityEditor.EditorUtility.DisplayDialog("Make this cannon destroyable?",
            "This will:\n\n- add a DestructibleObject (broken only by a ground pound, 1 hit, no chain reaction)\n- put the cannon on the Destructible layer\n- add a copy of FX_BreakBurst as its break effect, if found",
            "Do it", "Cancel")) return;

        DestructibleObject destructible = GetComponent<DestructibleObject>();

        if (destructible == null)
            destructible = UnityEditor.Undo.AddComponent<DestructibleObject>(gameObject);

        destructible.BreakableByDash = false;
        destructible.BreakableByGroundPound = true;
        destructible.HitsToBreak = 1;
        destructible.ChainReaction = false;

        int layer = LayerMask.NameToLayer("Destructible");
        gameObject.layer = layer >= 0 ? layer : 6;

        if (destructible.BreakEffect == null)
        {
            GameObject fx = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/VFX/Level/Interactables/FX_BreakBurst.prefab");

            if (fx != null)
            {
                GameObject copy = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(fx, transform);
                copy.name = "BreakEffect";
                copy.transform.localPosition = Vector3.zero;
                destructible.BreakEffect = copy.GetComponentInChildren<ParticleSystem>();

                if (destructible.BreakEffect != null)
                {
                    ParticleSystem.MainModule main = destructible.BreakEffect.main;
                    main.playOnAwake = false;
                }

                UnityEditor.Undo.RegisterCreatedObjectUndo(copy, "Add break effect");
            }
            else
            {
                Debug.LogWarning("Cannon: FX_BreakBurst not found, drag a burst effect into Break Effect yourself.");
            }
        }

        UnityEditor.EditorUtility.SetDirty(gameObject);
    }

    // draws the path of the shots in the Scene view (the line ends at the first wall)
    private void OnDrawGizmosSelected()
    {
        Vector3 origin = (Muzzle != null ? Muzzle : transform).position;
        Vector3 direction = transform.TransformDirection(LocalDirection).normalized;

        Gizmos.color = new Color(1f, 0.3f, 0.5f, 0.8f);

        float wall = StopAtWalls ? FirstWall(origin, direction, Range) : -1f;
        float distance = wall >= 0f ? wall : Range;

        Gizmos.DrawLine(origin, origin + direction * distance);
        Gizmos.DrawWireSphere(origin + direction * distance, 0.2f);
    }
#endif
}