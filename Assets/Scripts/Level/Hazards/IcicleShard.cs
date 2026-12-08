using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// A shard of ice that hangs still, SHAKES when the ball comes close (the warning), then shoots along its
// direction until it hits something solid and shatters. It kills the ball while it flies.
//
// It works on a ceiling (falls down), on a floor (shoots up for a flipped ball), and on a wall (flies left or right):
// "Local Direction" is the direction of the flight in the object's own space, so you can also just rotate the root.
//   down  = (0,-1,0)    up = (0,1,0)    right = (1,0,0)    left = (-1,0,0)
//
// STRUCTURE (the menu GameObject > Elemento > Water > Icicle Shard builds it):
//   IcicleShard     this script. Its position = where the shard hangs (the BASE of the shard).
//    +- Shard       Sphere Collider [trigger] + Hazard + kinematic Rigidbody. This is the part that moves.
//        +- Visual  the picture (NeonShapeMesh pyramid, no collider). Only this shakes.
//
// NO TRIGGER COLLIDER for the "come close" zone: the script checks by math if the ball is in the rectangle
// (Trigger Range along the direction, Trigger Half Width on each side). The yellow box in the Scene view shows it.
//
// RETRIES: after a death the shard is back and hanging. Nothing is saved at checkpoints. The shard starts its warning
// only while the level clock runs, so the first input after a respawn starts everything the same way every time.
[DisallowMultipleComponent]
public class IcicleShard : MonoBehaviour, IResettable
{
    [Header("Direction")]
    // The direction of the flight, in the object's own space (down by default)
    public Vector3 LocalDirection = Vector3.down;

    [Header("Size (world units)")]
    // Radius of the base of the shard
    [Min(0.2f)] public float Radius = 0.45f;

    // Length of the shard, from its base to its tip
    [Min(0.5f)] public float Height = 1.4f;

    [Header("Come-close zone")]
    // How far along the flight direction the ball is noticed (world units)
    [Min(1f)] public float TriggerRange = 8f;

    // How far on each side of the flight line the ball is noticed
    [Min(0.2f)] public float TriggerHalfWidth = 1.5f;

    [Header("Warning")]
    // Seconds of shaking before the shard goes
    [Min(0.05f)] public float WarnTime = 0.45f;

    // How far the picture shakes (units)
    public float ShakeAmount = 0.06f;

    [Header("Flight")]
    // How fast it speeds up (units per second, per second)
    public float Acceleration = 45f;

    // Top speed. Keep it under about 25: a faster shard could jump over the ball between two physics steps.
    public float MaxSpeed = 24f;

    // If nothing is hit, the shard shatters after this distance
    public float MaxDistance = 30f;

    // What the shard shatters on (the ball is always ignored here: it is killed by the Hazard)
    public LayerMask HitMask = ~0;

    [Header("Return")]
    // Seconds before the shard hangs again. 0 or less = it stays gone until the player respawns.
    public float ReturnDelay = 3f;

    [Header("Parts (filled by the menu)")]
    public Transform Shard;
    public NeonShapeMesh Visual;

    // Optional: a ParticleSystem (Play On Awake OFF, Looping OFF) played where the shard shatters
    public ParticleSystem ShatterEffect;

    private enum State
    {
        Idle,
        Warn,
        Fall,
        Gone
    }

    private static readonly RaycastHit[] Hits = new RaycastHit[8];

    private State _state = State.Idle;
    private float _timer;
    private float _speed;
    private float _travelled;
    private Vector3 _dir;
    private Vector3 _origin;        // world position of the shard when it hangs
    private Vector3 _pos;           // world position now
    private Rigidbody _body;
    private Collider _kill;
    private Renderer[] _renderers;
    private bool _shaking;

    private void Awake()
    {
        if (Shard == null) return;

        _body = Shard.GetComponent<Rigidbody>();

        if (_body == null)
            _body = Shard.gameObject.AddComponent<Rigidbody>();

        // a kinematic body moves only when WE tell it to (no gravity, no pushing)
        _body.isKinematic = true;
        _body.useGravity = false;

        _kill = Shard.GetComponent<Collider>();
    }

    private void Start()
    {
        if (Shard == null)
        {
            Debug.LogWarning("IcicleShard '" + name + "': no Shard assigned.", this);
            enabled = false;
            return;
        }

        Apply();

        _dir = transform.TransformDirection(LocalDirection).normalized;
        _origin = Shard.position;
        _pos = _origin;

        // all the meshes, except particle systems (they must stay visible when the shard disappears)
        System.Collections.Generic.List<Renderer> found = new System.Collections.Generic.List<Renderer>();

        foreach (Renderer r in Shard.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is ParticleSystemRenderer))
                found.Add(r);
        }

        _renderers = found.ToArray();

        // Register also saves the starting state right away
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);

        Restore();
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    private void FixedUpdate()
    {
        // only runs while the level clock runs (or after the finish)
        LevelManager level = LevelManager.Instance;

        if (level != null && !level.IsClockRunning && !level.IsFinished) return;

        float dt = Time.fixedDeltaTime;

        switch (_state)
        {
            case State.Idle:
                if (BallInZone())
                {
                    _state = State.Warn;
                    _timer = WarnTime;
                    Sfx.PlayAt(SfxType.CrumbleWarn, _origin);
                }
                break;

            case State.Warn:
                _timer -= dt;

                if (_timer <= 0f)
                {
                    _state = State.Fall;
                    _speed = 0f;
                    _travelled = 0f;

                    if (_kill != null) _kill.enabled = true;
                }
                break;

            case State.Fall:
                Fly(dt);
                break;

            case State.Gone:
                if (ReturnDelay > 0f)
                {
                    _timer -= dt;

                    if (_timer <= 0f)
                        Restore();
                }
                break;
        }
    }

    // The shake is only a picture, so it runs every frame
    private void Update()
    {
        if (Visual == null) return;

        if (_state == State.Warn)
        {
            _shaking = true;
            Vector3 shake = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f) * ShakeAmount;
            Visual.transform.localPosition = shake;
        }
        else if (_shaking)
        {
            _shaking = false;
            Visual.transform.localPosition = Vector3.zero;
        }
    }

    // Is the ball inside the rectangle in front of the shard?
    private bool BallInZone()
    {
        RespawnManager respawn = RespawnManager.Instance;

        if (respawn == null || respawn.Player == null) return false;

        CC_ELEMENTO player = respawn.Player;

        if (player.CurrentState == CharacterState.Dead || player.CurrentState == CharacterState.Finished) return false;

        Vector3 offset = player.BallCenterPosition - _origin;
        offset.z = 0f;

        Vector3 side = new Vector3(-_dir.y, _dir.x, 0f);
        float along = Vector3.Dot(offset, _dir);
        float across = Mathf.Abs(Vector3.Dot(offset, side));

        return along > -0.5f && along <= TriggerRange && across <= TriggerHalfWidth;
    }

    // One physics step of the flight
    private void Fly(float dt)
    {
        _speed = Mathf.Min(_speed + Acceleration * dt, MaxSpeed);
        float step = _speed * dt;

        float radius = Radius * 0.8f;
        Vector3 center = _pos + _dir * (Height * 0.55f);

        int count = Physics.SphereCastNonAlloc(center, radius, _dir, Hits, step, HitMask, QueryTriggerInteraction.Ignore);

        float nearest = float.MaxValue;
        Vector3 point = Vector3.zero;

        for (int i = 0; i < count; i++)
        {
            // the ball is killed by the Hazard, it does not stop the shard
            if (Hits[i].collider.GetComponentInParent<CC_ELEMENTO>() != null) continue;
            if (Hits[i].collider.transform.IsChildOf(transform)) continue;

            if (Hits[i].distance < nearest)
            {
                nearest = Hits[i].distance;
                point = Hits[i].point;
            }
        }

        if (nearest < float.MaxValue)
        {
            _pos += _dir * nearest;
            _body.MovePosition(_pos);
            Shatter(point);
            return;
        }

        _pos += _dir * step;
        _travelled += step;
        _body.MovePosition(_pos);

        if (_travelled >= MaxDistance)
            Shatter(_pos);
    }

    private void Shatter(Vector3 point)
    {
        _state = State.Gone;
        _timer = ReturnDelay;

        SetShardVisible(false);

        if (_kill != null) _kill.enabled = false;

        Sfx.PlayAt(SfxType.BlockBreak, point);

        if (ShatterEffect != null)
        {
            ShatterEffect.transform.position = point;
            ShatterEffect.Play(true);
        }
    }

    // The shard hangs again, ready
    private void Restore()
    {
        _state = State.Idle;
        _speed = 0f;
        _travelled = 0f;
        _pos = _origin;

        Shard.position = _origin;

        if (_body != null)
            _body.position = _origin;

        if (_kill != null) _kill.enabled = false;

        SetShardVisible(true);

        if (Visual != null)
            Visual.transform.localPosition = Vector3.zero;

        _shaking = false;
    }

    // SAVE: nothing to save. A shard that flew is never kept after a death or a checkpoint.
    public void CommitState()
    {
    }

    // LOAD: after a death the shard hangs again, ready
    public void ResetObject()
    {
        if (_renderers == null) return;   // not started yet

        if (ShatterEffect != null)
            ShatterEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        Restore();
    }

    private void SetShardVisible(bool visible)
    {
        if (_renderers == null) return;

        for (int i = 0; i < _renderers.Length; i++)
            _renderers[i].enabled = visible;
    }

    // Puts the picture and the trigger at the right size and direction
    public void Apply()
    {
        if (Shard == null) return;

        Vector3 dir = LocalDirection.sqrMagnitude > 0.001f ? LocalDirection.normalized : Vector3.down;

        if (Visual != null)
        {
            // a triangle pyramid: its base sits on the pivot and its tip points along the direction
            Visual.Shape = NeonShapeMesh.ShapeType.Pyramid;
            Visual.Sides = 3;
            Visual.RotationOffset = 90f;
            Visual.Radius = Radius;
            Visual.Height = Height;
            Visual.FitBoxCollider = false;
            Visual.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
            Visual.Build();
        }

        if (Shard.TryGetComponent(out SphereCollider sphere))
        {
            sphere.isTrigger = true;
            sphere.radius = Radius * 0.8f;
            sphere.center = dir * (Height * 0.55f);
        }
    }

#if UNITY_EDITOR
    // building a mesh inside OnValidate is not allowed, so we wait one editor step
    private void OnValidate()
    {
        if (MaxSpeed > 25f)
            Debug.LogWarning(name + ": Max Speed above about 25 can make the shard jump over the ball.", this);

        EditorApplication.delayCall += () =>
        {
            if (this != null && !Application.isPlaying)
                Apply();
        };
    }

    // The come-close zone (yellow) and the flight path (red)
    private void OnDrawGizmosSelected()
    {
        Vector3 dir = transform.TransformDirection(LocalDirection).normalized;
        Vector3 start = Application.isPlaying ? _origin : (Shard != null ? Shard.position : transform.position);
        Vector3 side = new Vector3(-dir.y, dir.x, 0f);

        Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.9f);
        Vector3 a = start + side * TriggerHalfWidth;
        Vector3 b = start - side * TriggerHalfWidth;
        Vector3 c = b + dir * TriggerRange;
        Vector3 d = a + dir * TriggerRange;
        Gizmos.DrawLine(a, b);
        Gizmos.DrawLine(b, c);
        Gizmos.DrawLine(c, d);
        Gizmos.DrawLine(d, a);

        Gizmos.color = new Color(1f, 0.25f, 0.3f, 0.8f);
        Gizmos.DrawLine(start, start + dir * MaxDistance);
    }

    // ------------------------------------------------------------------
    // MENU
    // ------------------------------------------------------------------
    [MenuItem("GameObject/Elemento/Water/Icicle Shard", false, 51)]
    private static void CreateIcicle(MenuCommand command)
    {
        bool ok = EditorUtility.DisplayDialog("Create Icicle Shard?",
            "This will create, in the scene:\n\n" +
            "- IcicleShard: the script. It hangs and falls DOWN by default (change Local Direction for a wall or a floor).\n" +
            "- Shard: a trigger sphere + Hazard + a kinematic Rigidbody (this part moves)\n" +
            "- Visual: a pale triangle pyramid (no collider)\n\n" +
            "And, only if it does not exist yet, this material in " + ElementoMaterials.Folder + ":\n" +
            "- M_Shape_Ice (NeonShape, pale ice blue)\n\n" +
            "It does not change anything that exists.", "Create", "Cancel");

        if (!ok) return;

        Material ice = ElementoMaterials.Find("M_Shape_Ice", "Elemento/NeonShape");

        if (ice == null || ice.name != "M_Shape_Ice")
            ice = MakeIceMaterial();

        GameObject root = new GameObject("IcicleShard");
        GameObjectUtility.SetParentAndAlign(root, command.context as GameObject);
        Undo.RegisterCreatedObjectUndo(root, "Create Icicle Shard");

        IcicleShard icicle = root.AddComponent<IcicleShard>();

        GameObject shard = new GameObject("Shard");
        shard.transform.SetParent(root.transform, false);

        SphereCollider trigger = shard.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        shard.AddComponent<Hazard>();

        Rigidbody body = shard.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(shard.transform, false);

        MeshRenderer renderer = visual.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        if (ice != null)
            renderer.sharedMaterial = ice;

        NeonShapeMesh shape = visual.AddComponent<NeonShapeMesh>();
        shape.FitBoxCollider = false;

        icicle.Shard = shard.transform;
        icicle.Visual = shape;
        icicle.Apply();

        Selection.activeGameObject = root;
    }

    private static Material MakeIceMaterial()
    {
        Shader shader = Shader.Find("Elemento/NeonShape");

        if (shader == null || !AssetDatabase.IsValidFolder(ElementoMaterials.Folder))
        {
            Debug.LogWarning("Elemento: could not create M_Shape_Ice (check the shader Elemento/NeonShape and the folder " + ElementoMaterials.Folder + ").");
            return null;
        }

        string path = ElementoMaterials.Folder + "/M_Shape_Ice.mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (existing != null) return existing;

        Material material = new Material(shader);
        material.SetColor("_EdgeColor", new Color(1.2f, 2.6f, 3.2f));
        material.SetColor("_FillColor", new Color(0.02f, 0.05f, 0.08f));
        AssetDatabase.CreateAsset(material, path);
        AssetDatabase.SaveAssets();
        return material;
    }
#endif
}
