using UnityEngine;

// The front edge of a look of OVERHEAT.SYS that is not a straight line (Look B: HeatWaveShardWall, Look C: HeatEyeWall).
// HeatWave asks the edge in its "Profile" slot where the wall really is at the height of the ball, and kills there.
// So what you see is what kills. HeatWaveLook fills the slot. Empty slot = a straight front.
public abstract class HeatWaveEdge : MonoBehaviour
{
    // How far forward the wall reaches between two world heights.
    // 0 = at the HeatWave position, negative = behind it, never positive. The most forward part wins.
    public abstract float ForwardOffsetAt(float yLow, float yHigh);
}
