// BallDissolve.hlsl: the player's ball breaks into small square cells (the void of the hub, see HubVoidFade).
// Keep this file in the SAME FOLDER as the Ball_*.shader files (they include it by name).
//
// It is driven by 3 globals that BallVisuals sends. By default they are 0 = nothing changes, the color comes back untouched.
//   _BallDissolve       0 = whole, 1 = gone
//   _BallDissolvePlace  xyz = middle of the player's ball (world). Only this ball dissolves: the balls of the shop kiosk
//                       and of the menus wear the same shaders and must stay whole.
//                       w = +1: the bottom goes first (or +y comes back first), -1: the other way round
//   _BallDissolveEdge   strength of the bright edge of the cells (0 when the player switched Flashes off)
//
// HOW TO CALL IT (one line at the end of the fragment shader):
//   premultiplied color (Blend One OneMinusSrcAlpha)  -> return BallDissolve(col, positionWS);
//   normal alpha (Blend SrcAlpha OneMinusSrcAlpha)    -> return BallDissolveAlpha(col, positionWS);
//   opaque                                            -> BallDissolveClip(positionWS);   (cuts the pixels)

#ifndef BALL_DISSOLVE_INCLUDED
#define BALL_DISSOLVE_INCLUDED

float _BallDissolve;
float4 _BallDissolvePlace;
float _BallDissolveEdge;

#define BALL_DISSOLVE_CELLS 8.0     // squares on each side of a face (6 faces around the ball)
#define BALL_DISSOLVE_NOISE 0.35    // 0 = a clean line going up, 1 = random cells
#define BALL_DISSOLVE_SPAN 0.30     // how long one cell takes to shrink (part of the whole time)
#define BALL_DISSOLVE_SOFT 0.18     // softness of the side of a cell

// How much of the ball is left at this point (1 = all). edge = the thin bright line around a shrinking cell.
float BallDissolveCover(float3 positionWS, out float edge)
{
    edge = 0.0;
    if (_BallDissolve <= 0.0) return 1.0;

    float3 fromBall = positionWS - _BallDissolvePlace.xyz;
    if (dot(fromBall, fromBall) > 1.0) return 1.0;   // another ball

    // a cube around the ball, in the ball's own space (the cells roll with it): which face, and where on it
    float3 d = normalize(TransformWorldToObject(positionWS));
    float3 a = abs(d);
    float2 uv;
    float3 face;   // the axis of the face, with its sign
    if (a.x >= a.y && a.x >= a.z) { uv = d.yz / a.x; face = float3(sign(d.x), 0, 0); }
    else if (a.y >= a.z)          { uv = d.xz / a.y; face = float3(0, sign(d.y), 0); }
    else                          { uv = d.xy / a.z; face = float3(0, 0, sign(d.z)); }

    float2 grid = (uv * 0.5 + 0.5) * BALL_DISSOLVE_CELLS;
    float2 cell = min(floor(grid), BALL_DISSOLVE_CELLS - 1.0);
    float2 inCell = abs(grid - cell - 0.5) * 2.0;    // 0 = middle of the cell, 1 = its border

    // the middle of the cell, in world directions: the whole cell goes at the same moment
    float2 middle = (cell + 0.5) / BALL_DISSOLVE_CELLS * 2.0 - 1.0;
    float3 cellOS = abs(face.x) > 0.5 ? float3(face.x, middle) : abs(face.y) > 0.5 ? float3(middle.x, face.y, middle.y) : float3(middle, face.z);
    float height = normalize(TransformObjectToWorldDir(cellOS)).y * _BallDissolvePlace.w * 0.5 + 0.5;

    float3 seed = frac((float3(cell, dot(face, float3(1.0, 2.0, 3.0))) + 11.0) * float3(0.1031, 0.1030, 0.0973));
    seed += dot(seed, seed.yzx + 33.33);
    float noise = frac((seed.x + seed.y) * seed.z);

    float turn = lerp(height, noise, BALL_DISSOLVE_NOISE);   // 0 = the first cell, 1 = the last one
    float gone = saturate((_BallDissolve * (1.0 + BALL_DISSOLVE_SPAN) - turn) / BALL_DISSOLVE_SPAN);
    if (gone <= 0.0) return 1.0;

    // the cell shrinks to nothing: a smaller and smaller square
    float size = lerp(1.0 + BALL_DISSOLVE_SOFT, -BALL_DISSOLVE_SOFT, gone);
    float side = max(inCell.x, inCell.y);
    edge = saturate(1.0 - abs(size - side) / 0.3) * _BallDissolveEdge;
    return smoothstep(0.0, 1.0, (size - side) / BALL_DISSOLVE_SOFT);
}

half4 BallDissolve(half4 color, float3 positionWS)
{
    float edge;
    float cover = BallDissolveCover(positionWS, edge);
    if (cover >= 1.0 && edge <= 0.0) return color;

    color.rgb *= 1.0 + edge;   // the ball's own color, a little brighter
    return color * cover;
}

half4 BallDissolveAlpha(half4 color, float3 positionWS)
{
    float edge;
    float cover = BallDissolveCover(positionWS, edge);
    if (cover >= 1.0 && edge <= 0.0) return color;

    color.rgb *= 1.0 + edge;
    color.a *= cover;
    return color;
}

void BallDissolveClip(float3 positionWS)
{
    float edge;
    if (_BallDissolve > 0.0)
        clip(BallDissolveCover(positionWS, edge) - 0.5);
}

// The snow globe (SG_SnowGlobe_Crystal, a Shader Graph): a Custom Function node just before its Alpha. It cuts the pixels.
void BallDissolveGraph_float(float Alpha, float3 PositionWS, out float Out)
{
#ifndef SHADERGRAPH_PREVIEW
    BallDissolveClip(PositionWS);
#endif
    Out = Alpha;
}

#endif
