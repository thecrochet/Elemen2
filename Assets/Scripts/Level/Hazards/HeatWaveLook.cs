using UnityEngine;

// Picks the look of OVERHEAT.SYS: A = profile maw with fangs and eyes, B = jagged shard wall, C = wall with the eye that opens into a mouth.
// Change "Active" in the Inspector (it works in the editor too). The movement and the speeds are the same for all.
// The kill: with B and C it follows the edge you see (Edge B, Edge C go into HeatWave > Profile). With A it is the straight front.
//
// Melt Offset: the block melt starts this far from the HeatWave position. Look B has a ragged edge that sits
// behind the HeatWave position, so it uses a small negative number to start the melt a bit later.
public class HeatWaveLook : MonoBehaviour
{
    public enum Look
    {
        A_ProfileMaw,
        B_ShardWall,
        C_EyeWall
    }

    public Look Active = Look.A_ProfileMaw;

    [Header("Objects shown for each look (wired by the builders)")]
    public GameObject[] LookA = new GameObject[0];
    public GameObject[] LookB = new GameObject[0];
    public GameObject[] LookC = new GameObject[0];

    [Header("Kill edge of each look (wired by the builders). Look A has none: its front is straight")]
    [Tooltip("The ShardWall. Empty = found in Look B.")]
    public HeatWaveEdge EdgeB;
    [Tooltip("The EyeWall. Empty = found in Look C.")]
    public HeatWaveEdge EdgeC;

    [Header("Block melt start (world units, from the HeatWave position)")]
    public float MeltOffsetA = 0f;
    public float MeltOffsetB = -1.5f;
    public float MeltOffsetC = 12f;

    public HeatWave Wave;

    private void Awake()
    {
        Apply();
    }

    [ContextMenu("Apply look")]
    public void Apply()
    {
        SetAll(LookA, Active == Look.A_ProfileMaw);
        SetAll(LookB, Active == Look.B_ShardWall);
        SetAll(LookC, Active == Look.C_EyeWall);

        if (EdgeB == null) EdgeB = FindEdge(LookB);   // a prefab made before these slots existed
        if (EdgeC == null) EdgeC = FindEdge(LookC);

        if (Wave != null)
        {
            Wave.MeltFrontOffset = Active == Look.A_ProfileMaw ? MeltOffsetA : Active == Look.B_ShardWall ? MeltOffsetB : MeltOffsetC;
            Wave.Profile = Active == Look.A_ProfileMaw ? null : Active == Look.B_ShardWall ? EdgeB : EdgeC;
        }
    }

    private static HeatWaveEdge FindEdge(GameObject[] objects)
    {
        for (int i = 0; i < objects.Length; i++)
        {
            HeatWaveEdge edge = objects[i] != null ? objects[i].GetComponentInChildren<HeatWaveEdge>(true) : null;
            if (edge != null) return edge;
        }

        return null;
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
