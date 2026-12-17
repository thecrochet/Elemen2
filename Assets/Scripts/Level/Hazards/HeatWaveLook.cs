using UnityEngine;

// Picks the look of OVERHEAT.SYS: A = profile maw with fangs and eyes, B = jagged shard wall.
// Change "Active" in the Inspector (it works in the editor too). The movement, the kill and the block melt are the same for both.
//
// Melt Offset: the block melt starts this far from the HeatWave position. Look B has a ragged edge that sits
// behind the HeatWave position, so it uses a small negative number to start the melt a bit later.
public class HeatWaveLook : MonoBehaviour
{
    public enum Look
    {
        A_ProfileMaw,
        B_ShardWall
    }

    public Look Active = Look.A_ProfileMaw;

    [Header("Objects shown for each look (wired by the builders)")]
    public GameObject[] LookA = new GameObject[0];
    public GameObject[] LookB = new GameObject[0];

    [Header("Block melt start (world units, from the HeatWave position)")]
    public float MeltOffsetA = 0f;
    public float MeltOffsetB = -1.5f;

    public HeatWave Wave;

    private void Awake()
    {
        Apply();
    }

    [ContextMenu("Apply look")]
    public void Apply()
    {
        bool a = Active == Look.A_ProfileMaw;

        SetAll(LookA, a);
        SetAll(LookB, !a);

        if (Wave != null)
            Wave.MeltFrontOffset = a ? MeltOffsetA : MeltOffsetB;
    }

    private static void SetAll(GameObject[] objects, bool on)
    {
        for (int i = 0; i < objects.Length; i++)
        {
            if (objects[i] == null || objects[i].activeSelf == on) continue;

            objects[i].SetActive(on);

#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(objects[i]);
#endif
        }
    }

#if UNITY_EDITOR
    // changing "Active" in the Inspector shows the new look at once
    private void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null && !Application.isPlaying)
                Apply();
        };
    }
#endif
}
