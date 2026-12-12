using UnityEngine;

// Triggers rare, short particle bursts on FX_SparkArc so sparks never loop as continuous idle particles.
// Zero allocations per frame.
[RequireComponent(typeof(ParticleSystem))]
public class PropSparkBurst : MonoBehaviour
{
    [Header("Burst Timing")]
    [Tooltip("Minimum seconds between spark bursts.")]
    [SerializeField] private float MinInterval = 3.5f;

    [Tooltip("Maximum seconds between spark bursts.")]
    [SerializeField] private float MaxInterval = 9f;

    [Tooltip("Minimum particles emitted per burst.")]
    [SerializeField] private int MinBurstCount = 3;

    [Tooltip("Maximum particles emitted per burst.")]
    [SerializeField] private int MaxBurstCount = 7;

    private ParticleSystem _ps;
    private float _nextBurstTime;

    private void Awake()
    {
        _ps = GetComponent<ParticleSystem>();
        if (_ps == null)
        {
            Debug.LogWarning($"[PropSparkBurst] Missing ParticleSystem on '{name}'.", this);
            return;
        }

        // Ensure never looping idle.
        ParticleSystem.MainModule main = _ps.main;
        main.loop = false;
        main.playOnAwake = false;

        ParticleSystem.EmissionModule emission = _ps.emission;
        emission.rateOverTime = 0f;

        ScheduleNext();
    }

    private void Update()
    {
        if (_ps == null)
            return;

        if (Time.time >= _nextBurstTime)
        {
            int count = Random.Range(Mathf.Max(1, MinBurstCount), Mathf.Max(MinBurstCount, MaxBurstCount) + 1);
            _ps.Emit(count);
            ScheduleNext();
        }
    }

    private void ScheduleNext()
    {
        float minWait = Mathf.Max(0.5f, MinInterval);
        float maxWait = Mathf.Max(minWait, MaxInterval);
        _nextBurstTime = Time.time + Random.Range(minWait, maxWait);
    }
}
