using System.Collections.Generic;
using UnityEngine;

// Platform that shakes when stepped on, disappears, and respawns after RespawnTime.
public class CrumblingBlock : MonoBehaviour, IResettable
{
    public float ShakeTime = 0.6f;
    public float RespawnTime = 2.5f;
    public float ShakeAmount = 0.06f;
    public Transform Visual;
    public ParticleSystem BreakEffect;

    private Collider[] _colliders;
    private Renderer[] _renderers;
    private Vector3 _visualStart;
    private int _state; // 0 = solid, 1 = shaking, 2 = gone
    private float _timer;

    private void Awake()
    {
        _colliders = GetComponentsInChildren<Collider>(true);
        List<Renderer> list = new List<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is ParticleSystemRenderer)) list.Add(r);
        }
        _renderers = list.ToArray();
        if (Visual != null) _visualStart = Visual.localPosition;
    }

    private void Start()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);
        // Stay disabled while solid so idle blocks don't run Update
        enabled = false;
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_state != 0 || !other.TryGetComponent(out CC_ELEMENTO _)) return;
        _state = 1;
        _timer = ShakeTime;
        enabled = true;
        Sfx.PlayAt(SfxType.BlockCrack, transform.position);
    }

    private void Update()
    {
        _timer -= Time.deltaTime;
        if (_state == 1)
        {
            if (Visual != null)
                Visual.localPosition = _visualStart + new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f) * ShakeAmount;

            if (_timer <= 0f)
            {
                _state = 2;
                _timer = RespawnTime;
                if (Visual != null) Visual.localPosition = _visualStart;
                SetSolid(false);
                Sfx.PlayAt(SfxType.BlockBreak, transform.position);
                if (BreakEffect != null) BreakEffect.Play(true);
            }
        }
        else if (_state == 2 && _timer <= 0f)
        {
            ResetObject();
        }
    }

    private void SetSolid(bool active)
    {
        for (int i = 0; i < _colliders.Length; i++) _colliders[i].enabled = active;
        for (int i = 0; i < _renderers.Length; i++) _renderers[i].enabled = active;
    }

    public void CommitState() { }

    public void ResetObject()
    {
        _state = 0;
        _timer = 0f;
        enabled = false;
        if (Visual != null) Visual.localPosition = _visualStart;
        SetSolid(true);
    }
}