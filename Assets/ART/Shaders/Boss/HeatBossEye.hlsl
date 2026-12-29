// The picture behind the hole of the eye wall (used by HeatBossEye.shader): black, plus the calm film and the frenzy film.
// While a film is missing, a simple drawn eye takes its place. p = position on the wall (x = 0 is the front).
#ifndef HEAT_BOSS_EYE_INCLUDED
#define HEAT_BOSS_EYE_INCLUDED

float3 HeatDrawnEye(float2 d, float size, float stretch)
{
    float r = length(d) / size;
    float flare = exp(-abs(d.y) / (size * 0.10)) * exp(-abs(d.x) / (size * stretch));
    float beat = 0.9 + 0.1 * sin(_Clock * 6.0) * sin(_Clock * 3.7);
    return (float3(1.0, 0.9, 0.7) * smoothstep(1.0, 0.75, r) + float3(1.0, 0.30, 0.05) * (exp(-r * 1.3) + flare * 0.9)) * beat;
}

// where the film is read. spot = place of the pupil inside the film (0 to 1), height = height of the film in world units
float2 HeatFilmUV(float2 p, float2 pupil, float2 spot, float height)
{
    return spot + (p - pupil) / float2(height * 1.77778, height);
}

// soft borders, so the edge of a film is never seen
float HeatFilmMask(float2 uv)
{
    float2 m = smoothstep(0.0, 0.06, uv) * smoothstep(0.0, 0.06, 1.0 - uv);
    return m.x * m.y;
}

float3 HeatEyeColor(float2 p, float3 calmFilm, float calmMask, float3 rageFilm, float rageMask)
{
    float2 pupil = float2(_PupilX, _PupilY);
    float2 core = float2(_CoreX, _PupilY);

    float band = exp(-max(_SlotHalf - abs(p.y - _EyeY), 0.0) * 2.5);
    float3 calm = _HasCalm > 0.5 ? calmFilm * calmMask : HeatDrawnEye(p - pupil, _SlotHalf * 0.42, 5.0) + float3(0.28, 0.02, 0.005) * band;

    float2 d = (p - core) * float2(0.6, 1.0);
    float3 throat = float3(0.9, 0.12, 0.02) * exp(-length(d) * 0.33) * (0.8 + 0.2 * sin(length(d) * 3.0 - _Clock * 6.0));
    float3 rage = _HasRage > 0.5 ? rageFilm * rageMask : HeatDrawnEye(p - core, 1.1, 5.0) + throat;

    // the fire dies out before the front of the wall, so the plate has no visible edge
    rage *= smoothstep(0.0, 4.5, _PlateSize.z - p.x);

    return _Tint.rgb * lerp(calm * _CalmBright, rage * _RageBright, smoothstep(0.05, 0.6, _Open));
}
#endif
