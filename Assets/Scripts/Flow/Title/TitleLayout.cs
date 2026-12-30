using UnityEngine;

// TitleLayout: where the title frame is on the screen. The numbers live in ONE material (M_Title_Frame, shader
// Elemento/Title/TitleFrame), in screen heights from the middle of the screen. The HUB title draws the frame from them,
// and the world reveal of the tutorial draws its lines on them: change the material, both follow.
public static class TitleLayout
{
    private static readonly int CenterId = Shader.PropertyToID("_Center");
    private static readonly int HalfSizeId = Shader.PropertyToID("_HalfSize");
    private static readonly int InsetId = Shader.PropertyToID("_Inset");
    private static readonly int OvershootId = Shader.PropertyToID("_Overshoot");
    private static readonly int AxisExtendId = Shader.PropertyToID("_AxisExtend");
    private static readonly int TickStepId = Shader.PropertyToID("_TickStep");
    private static readonly int TickLengthId = Shader.PropertyToID("_TickLength");
    private static readonly int InnerAlphaId = Shader.PropertyToID("_InnerAlpha");
    private static readonly int DotAlphaId = Shader.PropertyToID("_DotAlpha");

    // The frame measured in canvas units (0 = middle of the screen), the same way the TitleFrame shader measures it
    public struct Frame
    {
        public Vector2 Center;      // middle of the frame
        public Vector2 Half;        // half size of the outer rectangle
        public float Inset;         // the inner rectangle is this much smaller on every side
        public float Overshoot;     // the outer lines run past every corner by this much (inner: 60 %)
        public float AxisExtend;    // the crosshairs run past the frame by this much
        public float TickStep;      // ruler: space between two ticks
        public float TickLength;    // ruler: length of a small tick (a big one, every 5th, is 1.9 times longer)
        public float TickGap;       // ruler: the ticks hang this far inside the inner rectangle
        public bool HasInner;       // false = one line only (the look of the menu slates)
        public bool HasDots;        // glow dots where the crosshairs cross the frame

        public Vector2 InnerHalf => Half - Vector2.one * Inset;
    }

    // height = height of the canvas (canvas units)
    public static Frame Read(Material material, float height)
    {
        Vector2 center = Vector2.zero;
        Vector2 half = new Vector2(0.64f, 0.36f);
        float inset = 0.022f, overshoot = 0.014f, axisExtend = 0.07f, tickStep = 0.0085f, tickLength = 0.008f;
        bool inner = true, dots = true;

        if (material != null)
        {
            center = material.GetVector(CenterId);
            half = material.GetVector(HalfSizeId);
            inset = material.GetFloat(InsetId);
            overshoot = material.GetFloat(OvershootId);
            axisExtend = material.GetFloat(AxisExtendId);
            tickStep = material.GetFloat(TickStepId);
            tickLength = material.GetFloat(TickLengthId);
            inner = !material.HasProperty(InnerAlphaId) || material.GetFloat(InnerAlphaId) > 0f;
            dots = !material.HasProperty(DotAlphaId) || material.GetFloat(DotAlphaId) > 0f;
        }

        return new Frame
        {
            Center = center * height,
            Half = half * height,
            Inset = inset * height,
            Overshoot = overshoot * height,
            AxisExtend = axisExtend * height,
            TickStep = Mathf.Max(tickStep * height, 1f),
            TickLength = tickLength * height,
            TickGap = 0.006f * height,      // the same gap as the TitleFrame shader
            HasInner = inner,
            HasDots = dots,
        };
    }
}
