using System.Collections.Generic;
using UnityEngine;

// A platform that falls apart soon after you touch it, then comes back (Geometry Dash style).
//
// SETUP (all on ONE object):
//   - a NeonBlock with its normal solid Box Collider (resize with NeonBlock Size, any size)
//   - a SECOND Box Collider with "Is Trigger" checked: this script resizes it by itself
//   - this script
//   - a CHILD object with the mesh, assigned to "Visual" (no collider on it)
//
// The trigger always follows the solid collider: same width and depth (a little smaller), a bit taller on TOP only.
// A death always puts every block back (see ResetObject), so each retry starts the same way.
public class CrumblingBlock : MonoBehaviour, IResettable
{
    // Seconds between the first touch and the fall (the block shakes during this time)
    public float CrumbleDelay = 0.4f;

    // Seconds before the block comes back. 0 or less = it stays gone until the player respawns.
    public float ReappearDelay = 2.5f;

    // The mesh that shakes (a child). Optional.
    public Transform Visual;

    // How far the mesh shakes, in units
    public float ShakeAmount = 0.05f;

    // Optional: a ParticleSystem (Play On Awake OFF, Looping OFF) played when the block falls apart.
    public ParticleSystem CrumbleEffect;

    [Header("Auto fit (follows the NeonBlock size)")]
    // On = the trigger collider is rebuilt from the solid collider when the level starts
    public bool AutoFitTrigger = true;

    // How much smaller the trigger is than the block on each side (units)
    public float TriggerSideInset = 0.05f;

    // How far the trigger sticks out ABOVE the top of the block (units): touching it starts the countdown
    public float TriggerHeightAbove = 0.4f;

    // On = the Shape box of the crumble effect is sized and centered on the block
    public bool AutoFitEffect = true;

    private enum BlockState
    {
        Solid,
        Crumbling,
        Gone
    }

    private BlockState _state = BlockState.Solid;
    private float _timer;

    // found ONCE, so nothing is searched or created while playing
    private Collider[] _colliders;
    private Renderer[] _renderers;
    private Vector3 _visualStart;

    private void Start()
    {
        FitToBlock();

        // all the colliders of this object (the solid one AND the trigger)
        _colliders = GetComponents<Collider>();

        // all the meshes, except particle systems (they must stay visible when the block disappears)
        List<Renderer> found = new List<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (!(r is ParticleSystemRenderer))
                found.Add(r);
        }
        _renderers = found.ToArray();

        if (Visual != null)
            _visualStart = Visual.localPosition;

        // Register also saves the starting state right away
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    // Makes the trigger (and the effect) match the solid collider.
    // Right click the component title > "Fit Trigger To Block" to see it in the Scene view without pressing Play.
    [ContextMenu("Fit Trigger To Block")]
    public void FitToBlock()
    {
        BoxCollider solid = null;
        BoxCollider trigger = null;

        foreach (BoxCollider box in GetComponents<BoxCollider>())
        {
            if (box.isTrigger)
            {
                if (trigger == null) trigger = box;
            }
            else if (solid == null)
            {
                solid = box;
            }
        }

        if (solid == null)
        {
            Debug.LogWarning("CrumblingBlock '" + name + "': no solid Box Collider found.", this);
            return;
        }

        if (AutoFitTrigger && trigger != null)
        {
            float inset = TriggerSideInset * 2f;

            trigger.size = new Vector3(
                Mathf.Max(0.1f, solid.size.x - inset),
                solid.size.y + TriggerHeightAbove,
                Mathf.Max(0.1f, solid.size.z - inset));

            // grows upward only: the bottom of the trigger stays on the bottom of the block
            trigger.center = solid.center + new Vector3(0f, TriggerHeightAbove * 0.5f, 0f);
        }

        if (AutoFitEffect && CrumbleEffect != null)
        {
            ParticleSystem.ShapeModule shape = CrumbleEffect.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = solid.size;
            CrumbleEffect.transform.position = transform.TransformPoint(solid.center);
        }
    }

    // The player touched the trigger on top of the block
    private void OnTriggerEnter(Collider other)
    {
        if (_state != BlockState.Solid) return;
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;

        _state = BlockState.Crumbling;
        _timer = CrumbleDelay;

        Sfx.PlayAt(SfxType.CrumbleWarn, transform.position);
    }

    private void Update()
    {
        switch (_state)
        {
            case BlockState.Crumbling:
                {
                    _timer -= Time.deltaTime;

                    // shake the mesh only (random numbers make no garbage)
                    if (Visual != null)
                    {
                        Vector3 shake = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f) * ShakeAmount;
                        Visual.localPosition = _visualStart + shake;
                    }

                    if (_timer <= 0f)
                        Crumble();
                    break;
                }

            case BlockState.Gone:
                {
                    // it comes back by itself, unless ReappearDelay is 0 or less
                    if (ReappearDelay > 0f)
                    {
                        _timer -= Time.deltaTime;

                        if (_timer <= 0f)
                            Restore();
                    }
                    break;
                }
        }
    }

    // The block falls apart: no mesh, no collision
    private void Crumble()
    {
        _state = BlockState.Gone;
        _timer = ReappearDelay;

        SetBlockActive(false);
        Sfx.PlayAt(SfxType.CrumbleFall, transform.position);

        if (Visual != null)
            Visual.localPosition = _visualStart;

        if (CrumbleEffect != null)
            CrumbleEffect.Play();
    }

    // The block is back, solid and ready for the next touch
    private void Restore()
    {
        _state = BlockState.Solid;

        SetBlockActive(true);

        if (Visual != null)
            Visual.localPosition = _visualStart;
    }

    private void SetBlockActive(bool active)
    {
        for (int i = 0; i < _colliders.Length; i++)
            _colliders[i].enabled = active;

        for (int i = 0; i < _renderers.Length; i++)
            _renderers[i].enabled = active;
    }

    // SAVE: nothing to save. A crumbled block is never kept after a death or a checkpoint.
    public void CommitState()
    {
    }

    // LOAD: after a death the block is always back and solid
    public void ResetObject()
    {
        Restore();
    }
}