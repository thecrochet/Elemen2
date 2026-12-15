// TitleCommon: shared by the title frame and the trace lines, so a traced line and a frame line look exactly alike.
// All distances are in canvas units (1 unit = 1 pixel on a 1920 x 1080 screen).
#ifndef ELEMENTO_TITLE_COMMON
#define ELEMENTO_TITLE_COMMON

// One neon tube seen from the front. d = distance to the middle of the tube.
//   width  = the solid line (the reference: 2 px)
//   glow   = how far the soft light reaches
// Returns light to ADD on top of the picture (premultiplied, black = nothing).
half3 NeonTube(float d, float width, float glow, half3 lineColor, half3 coreColor, float glowStrength)
{
    float half_w = width * 0.5;
    float solid = 1.0 - smoothstep(half_w - 0.6, half_w + 0.6, d);   // the line itself, soft by about one pixel
    float hot = 1.0 - smoothstep(0.0, half_w * 0.9 + 0.35, d);        // the white-hot middle
    float halo = exp(-d / max(glow, 0.01)) * glowStrength;           // the light around it
    float near = exp(-d / max(glow * 0.25, 0.01)) * glowStrength;     // a tighter, brighter glow close to the tube
    return lineColor * (solid + halo + near) + coreColor * hot * solid;
}

// Small noise used for the charcoal paper look
float TitleHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float TitleValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = TitleHash(i);
    float b = TitleHash(i + float2(1, 0));
    float c = TitleHash(i + float2(0, 1));
    float d = TitleHash(i + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

// distance from p to the segment a-b
float TitleSegment(float2 p, float2 a, float2 b)
{
    float2 pa = p - a;
    float2 ba = b - a;
    float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6));
    return length(pa - ba * h);
}

#endif
