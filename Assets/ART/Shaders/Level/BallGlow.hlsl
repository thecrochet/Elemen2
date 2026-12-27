// BallGlow: the light the ball throws on the blocks near it, in the color of its skin.
//
// Used by: Elemento/NeonGrid and Elemento/NeonGridHeatMelt (both include this file, so the light is always the same).
// The numbers come from the BallGlow script on the Player. No BallGlow in the scene = strength 0 = nothing happens.
// Tune it on the Player (BallGlow), or per material with "Ball Glow". Never in this file.
#ifndef ELEMENTO_BALL_GLOW_INCLUDED
#define ELEMENTO_BALL_GLOW_INCLUDED

float4 _ElementoBallGlow;        // xyz = the ball, w = how far the light reaches (world units)
float4 _ElementoBallGlowTail;    // xyz = the end of the light trail behind the ball
float4 _ElementoBallGlowLines;   // rgb = light added to the neon lines
float4 _ElementoBallGlowFaces;   // rgb = light added to the dark faces, a = 1 while the glow is on

// posWS = this pixel in the world, lines = how much of a neon line this pixel is (0 to 1), amount = the material's "Ball Glow"
float3 BallGlow(float3 posWS, float lines, float amount)
{
    if (_ElementoBallGlowFaces.a * amount <= 0.0) return float3(0.0, 0.0, 0.0);

    float reach = max(_ElementoBallGlow.w, 0.01);
    float3 toBall = (posWS - _ElementoBallGlow.xyz) / reach;

    // the ball: a round soft light, strongest against the ball, exactly 0 at the radius
    float ball = saturate(1.0 - dot(toBall, toBall));
    ball *= ball;

    // the trail: the same light along a short line behind the ball, fading to 0 at its end
    float3 trail = (_ElementoBallGlowTail.xyz - _ElementoBallGlow.xyz) / reach;
    float along = saturate(dot(toBall, trail) / max(dot(trail, trail), 0.0001));   // 0 = the ball, 1 = the end of the trail
    float3 toTrail = toBall - trail * along;
    float streak = saturate(1.0 - dot(toTrail, toTrail));
    streak *= streak * (1.0 - along);

    // the strongest one wins, so there is never a hard edge between the two
    float light = max(ball, streak) * amount;

    return (_ElementoBallGlowLines.rgb * saturate(lines) + _ElementoBallGlowFaces.rgb) * light;
}

#endif
