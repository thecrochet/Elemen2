// Portal_FireCore: the Fire celebration portal (end of OVERHEAT.SYS). Look: AI_CONTEXT/Reference FIRE_CELEBRATION.
// A white-hot core, a swirling flame disc, thin heat rings, a burning ring with flame tongues licking outward,
// and embers drifting around it. Everything is LIGHT (additive): it never darkens what is behind it.
// No tunnel and no texture, so it stays cheap for the WebGL build.
//
// Use it on a Quad facing the camera (the Quad covers -1.25 .. +1.25 in shape space, the ring sits at Radius).
// Needs Legacy/PortalLegacyCommon.hlsl (the toolbox of the portal shaders). Change the look in the MATERIAL.
Shader "Elemento/Portal/FireCore"
{
    Properties
    {
        [Header(Colors)]
        [HDR] _CoreColor ("Core Color (white-hot)", Color) = (4, 3.2, 2.4, 1)
        [HDR] _FlameColor ("Flame Color (orange)", Color) = (3.2, 1.0, 0.15, 1)
        [HDR] _DiskColor ("Deep Color (red)", Color) = (1.4, 0.18, 0.03, 1)
        [HDR] _GlowColor ("Outer Haze Color", Color) = (1.2, 0.25, 0.04, 1)

        [Header(Shape)]
        _Radius ("Ring Radius", Range(0.2, 0.8)) = 0.5
        _RingWidth ("Ring Thickness", Range(0.005, 0.08)) = 0.03
        _CoreSize ("Core Size", Range(0.02, 0.4)) = 0.1
        _InnerRings ("Thin Heat Rings Strength", Range(0, 2)) = 0.8
        _GlowReach ("Outer Haze Reach", Range(0.02, 0.6)) = 0.18

        [Header(Flames)]
        [IntRange] _FlameCount ("Flame Tongues Around", Range(4, 48)) = 18
        _FlameReach ("Flame Length", Range(0.05, 0.7)) = 0.38
        _FlameScale ("Flame Detail", Range(1, 20)) = 7
        _FlameSpeed ("Flame Speed (outward)", Float) = 1.6

        [Header(Floor)]
        _Floor ("Distance To The Floor (from the center, ring radius is 0.5). 0 = no floor", Range(0, 1.25)) = 0

        [Header(Swirl)]
        [IntRange] _SwirlArms ("Swirl Streaks", Range(2, 24)) = 14
        _Twist ("Swirl Twist", Range(0, 6)) = 2.5
        _SwirlSpeed ("Swirl Speed", Float) = 1.2

        [Header(Life)]
        _SpinSpeed ("Ring Hot Spot Speed", Float) = 1.1
        _PulseSpeed ("Core Pulse Speed", Float) = 3
        _Embers ("Embers Amount", Range(0, 3)) = 1.2

        [Header(Output)]
        _Intensity ("Brightness", Range(0, 3)) = 1
        _Opacity ("Opacity (fade in / out)", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Legacy/PortalLegacyCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _FlameColor;
                float4 _DiskColor;
                float4 _GlowColor;
                float _Radius;
                float _RingWidth;
                float _CoreSize;
                float _InnerRings;
                float _GlowReach;
                float _FlameCount;
                float _FlameReach;
                float _FlameScale;
                float _FlameSpeed;
                float _Floor;
                float _SwirlArms;
                float _Twist;
                float _SwirlSpeed;
                float _SpinSpeed;
                float _PulseSpeed;
                float _Embers;
                float _Intensity;
                float _Opacity;
            CBUFFER_END

            // Noise that repeats every "period" cells along X, so it can go all the way around the circle with no seam
            float LoopNoise(float2 p, float period)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float x0 = PosMod(i.x, period);
                float x1 = PosMod(i.x + 1.0, period);

                float a = hash21(float2(x0, i.y));
                float b = hash21(float2(x1, i.y));
                float c = hash21(float2(x0, i.y + 1.0));
                float d = hash21(float2(x1, i.y + 1.0));

                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // 3 layers of LoopNoise, each finer: flames and streaks (0 to 1)
            float LoopFbm(float2 p, float period)
            {
                period = max(1.0, floor(period));
                float value = 0.0;
                float amplitude = 0.5;

                [unroll]
                for (int i = 0; i < 3; i++)
                {
                    value += amplitude * LoopNoise(p, period);
                    p *= 2.0;
                    period *= 2.0;
                    amplitude *= 0.5;
                }

                return value / 0.875;
            }

            float4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.p;
                float t = _Time.y;
                float r = length(p);
                float angle = atan2(p.y, p.x);
                float turns = angle / PORTAL_TAU + 0.5;   // 0 to 1 around the circle
                float d = r - _Radius;                    // negative inside the ring

                float4 res = float4(0, 0, 0, 0);

                // ---------------- 1) THE OUTER HAZE ----------------
                res = AddGlow(res, _GlowColor.rgb * Soft(d, _GlowReach) * 0.5);

                // ---------------- 2) THE SWIRLING FLAME DISC (inside the ring) ----------------
                float inside = 1.0 - smoothstep(-0.02, 0.01, d);
                float spiral = frac((angle + log(max(r, 0.02)) * _Twist - t * _SwirlSpeed) / PORTAL_TAU);
                float streak = LoopFbm(float2(spiral * _SwirlArms, r * 5.0 - t * 0.8), _SwirlArms);
                streak = saturate((streak - 0.35) / 0.65);
                streak = streak * streak * streak * 2.0;                // thin, sharp streaks
                float towardRing = smoothstep(0.0, _Radius, r);     // the streaks get stronger near the ring
                float3 swirlColor = lerp(_DiskColor.rgb, _FlameColor.rgb, saturate(streak * 0.8));
                res = AddGlow(res, swirlColor * streak * inside * (0.15 + 0.6 * towardRing) + _DiskColor.rgb * inside * 0.12);

                // ---------------- 3) THIN HEAT RINGS (like the circles of the reference) ----------------
                float shimmer = 0.6 + 0.4 * sin(t * 3.0 + r * 18.0);
                float thin = Stroke(r - _Radius * 0.62, 0.005) + Stroke(r - _Radius * 0.8, 0.004) * 0.7;
                res = AddGlow(res, _FlameColor.rgb * thin * shimmer * _InnerRings);

                // ---------------- 4) THE WHITE-HOT CORE ----------------
                float beat = 1.0 + 0.15 * sin(t * _PulseSpeed);
                float core = exp(-r / max(_CoreSize * beat, 0.001));
                res = AddGlow(res, _CoreColor.rgb * core * core * 0.8 + _FlameColor.rgb * core * 0.45);

                // ---------------- 5) THE BURNING RING ----------------
                // a hot spot travels around, and the ring flickers like a fire
                float bright = 0.6 + 0.4 * cos(angle - t * _SpinSpeed * 2.0);
                float flicker = 0.75 + 0.5 * LoopFbm(float2(turns * 24.0, t * 3.0), 24.0);
                float ring = Stroke(d, _RingWidth * 0.5);
                res = AddGlow(res, _FlameColor.rgb * (ring * 1.5 + Soft(d, 0.05) * 0.6) * bright * flicker);
                res = AddGlow(res, _CoreColor.rgb * ring * pow(bright, 4.0));

                // ---------------- 6) FLAME TONGUES (outward from the ring) ----------------
                float outward = max(d + 0.02, 0.0);
                float n = LoopFbm(float2(turns * _FlameCount, outward * _FlameScale - t * _FlameSpeed), _FlameCount);
                // a floor under the portal: the tongues get shorter toward it, so it never cuts them in a straight line
                float reach = _FlameReach;
                float overFloor = 1.0;
                if (_Floor > 0.001)
                {
                    float down = max(-p.y / max(r, 0.001), 0.01);
                    reach = min(reach, max(_Floor / down - _Radius, 0.03));
                    overFloor = smoothstep(0.0, 0.1, p.y + _Floor);
                }
                float height = outward / max(reach, 0.01);
                float flame = saturate((n - height * 1.1 - 0.12) * 3.0) * saturate((d + 0.03) / 0.03);   // only outside the ring
                float3 flameColor = lerp(_DiskColor.rgb, _FlameColor.rgb, saturate(flame * 1.5));
                flameColor = lerp(flameColor, _CoreColor.rgb, saturate(flame * flame * 1.2 - 0.3));
                res = AddGlow(res, flameColor * flame * 1.4);

                // ---------------- 7) EMBERS drifting up around the ring ----------------
                float2 emberSpace = Rot2(p, t * 0.15) + float2(0.0, -t * 0.25);
                float embers = Sparks(emberSpace, 14.0, t);
                embers *= smoothstep(_Radius * 0.9, _Radius * 1.2, r) * (1.0 - smoothstep(0.85, 1.15, r));
                res = AddGlow(res, _FlameColor.rgb * embers * 2.0 * _Embers);

                // ---------------- OUTPUT ----------------
                // fade before the border of the Quad, so no square edge ever shows
                float edge = 1.0 - smoothstep(1.0, 1.24, max(abs(p.x), abs(p.y)));
                res.rgb *= edge * overFloor * _Intensity;
                res.a = 0.0;   // pure light: added on top, nothing behind is hidden

                return res * _Opacity;
            }
            ENDHLSL
        }
    }
}
