// BallGlow: the light the ball throws on the blocks near it, in the color of its skin.
//
// Used by: Elemento/NeonGrid and Elemento/NeonGridHeatMelt (both include this file, so the light is always the same).
// The numbers come from the BallGlow script on the Player. No BallGlow in the scene = strength 0 = nothing happens.
// Tune it on the Player (BallGlow), or per material with "Ball Glow". Never in this file.
#ifndef ELEMENTO_BALL_GLOW_INCLUDED
#define ELEMENTO_BALL_GLOW_INCLUDED

float4 _ElementoBallGlow; // xyz = the ball, w = how far the light reaches (world units)
float4 _ElementoBallGlowTail; // xyz = the end of the light trail behind the ball, w = Surface Focus (0 = lights everything around, 1 = only what faces the ball)
float4 _ElementoBallGlowFloor; // the floor under the ball, as a plane: xyz = where it looks, w = its place along that direction
float4 _ElementoBallGlowLines; // rgb = light added to the neon lines
float4 _ElementoBallGlowFaces; // rgb = light added to the dark faces, a = 1 while the glow is on

// How much a face is turned toward the light: 1 = looks straight at it, 0 = sideways or turned away.
// toPixel = from the light to this pixel, normal = where the face looks (length 1)
float BallGlowFacing(float3 toPixel, float3 normal)
{
    return saturate(-dot(toPixel, normal) / max(length(toPixel), 0.0001));
}

// posWS = this pixel in the world, normalWS = where its face looks, lines = how much of a neon line this pixel is (0 to 1), amount = the material's "Ball Glow"
float3 BallGlow(float3 posWS, float3 normalWS, float lines, float amount)
{
    if (_ElementoBallGlowFaces.a * amount <= 0.0)
        return float3(0.0, 0.0, 0.0);

    float reach = max(_ElementoBallGlow.w, 0.01);
    float3 toBall = (posWS - _ElementoBallGlow.xyz) / reach;

    float focus = _ElementoBallGlowTail.w;
    float3 normal = normalWS / max(length(normalWS), 0.0001);

    // the ball: a round soft light, strongest against the ball, exactly 0 at the radius
    float ball = saturate(1.0 - dot(toBall, toBall));
    ball *= ball * lerp(1.0, BallGlowFacing(toBall, normal), focus);

    // the trail: the same light along a short line behind the ball, fading to 0 at its end
    float3 trail = (_ElementoBallGlowTail.xyz - _ElementoBallGlow.xyz) / reach;
    float along = saturate(dot(toBall, trail) / max(dot(trail, trail), 0.0001)); // 0 = the ball, 1 = the end of the trail
    float3 toTrail = toBall - trail * along;
    float streak = saturate(1.0 - dot(toTrail, toTrail));
    streak *= streak * (1.0 - along) * lerp(1.0, BallGlowFacing(toTrail, normal), focus);

    // the strongest one wins, so there is never a hard edge between the two
    float light = max(ball, streak) * amount;

    // the floor under the ball stops the light: nothing below it is lit (soft over a few centimeters, so slopes stay smooth)
    float aboveFloor = dot(posWS, _ElementoBallGlowFloor.xyz) - _ElementoBallGlowFloor.w;
    light *= lerp(1.0, smoothstep(-0.3, -0.05, aboveFloor), focus);

    return (_ElementoBallGlowLines.rgb * saturate(lines) + _ElementoBallGlowFaces.rgb) * light;
}

#endif