// Portal_CoolingFan: the Air portal of the hub. A ghostly cooling fan (a nod to the boss FAN.DRV) that invites the ball in.
// A thin round housing with 4 screw marks, a small centre cap, 7 curved ghost blades (bright leading edge, soft trailing fade,
// see-through between them) and thin wind streaks flowing INTO the fan, with a little depth (parallax).
// It must never read as a saw: rounded blade tips, no teeth, no red. Everything is LIGHT (additive), alpha 0.
//
// Use it on a Quad (the Quad covers -1.25 .. +1.25 in shape space, the housing sits at Radius).
// The blades turn by _Phase (radians), sent by HubPortalVisual, so the speed can change with no jump.
// _AutoSpin turns it without a script (radians per second), for a Quad with no HubPortalVisual.
// Needs Legacy/PortalLegacyCommon.hlsl (the toolbox of the portal shaders). Change the look in the MATERIAL.
Shader "Elemento/Portal/CoolingFan"
{
    Properties
    {
        [Header(Colors)]
        [HDR] _EdgeColor ("Edges (blade leading edge, housing)", Color) = (1.7, 1.85, 2.1, 1)
        _BladeColor ("Blade Ghost (soft fill)", Color) = (0.81, 0.88, 1, 1)
        _WindColor ("Wind Streaks", Color) = (0.81, 0.88, 1, 1)

        [Header(Housing)]
        _Radius ("Housing Radius", Range(0.4, 0.95)) = 0.8
        _RingWidth ("Housing Thickness", Range(0.004, 0.05)) = 0.014
        _ScrewSize ("Screw Mark Size", Range(0.01, 0.06)) = 0.024
        _HubRadius ("Centre Cap Radius", Range(0.04, 0.3)) = 0.13

        [Header(Blades)]
        [IntRange] _Blades ("Blades", Range(3, 11)) = 7
        _BladeWidth ("Blade Width (part of one turn)", Range(0.2, 0.9)) = 0.55
        _Curve ("Blade Sweep", Range(-4, 4)) = 1.8
        _TipRound ("Tip Roundness", Range(0, 0.3)) = 0.12
        _BladeFill ("Ghost Fill Strength", Range(0, 1)) = 0.22
        _EdgeWidth ("Leading Edge Width", Range(0.002, 0.03)) = 0.007

        [Header(Wind)]
        [IntRange] _StreakCount ("Streaks Around", Range(12, 96)) = 32
        _StreakAmount ("Part of Cells With a Streak", Range(0, 1)) = 0.25
        _StreakWidth ("Streak Width", Range(0.001, 0.02)) = 0.004
        _WindAmount ("Wind Strength", Range(0, 2)) = 0.4
        _WindSpeed ("Wind Speed (alone)", Float) = 0.25
        _WindFromSpin ("Wind Speed (from the blades)", Float) = 0.12
        _WindSwirl ("Wind Swirl", Range(-2, 2)) = 0.35
        _DepthBack ("Depth: Wind Behind", Range(0, 0.6)) = 0.25

        [Header(Motion)]
        _Phase ("Turned Angle (set by HubPortalVisual)", Float) = 0
        _AutoSpin ("Auto Spin With No Script", Float) = 0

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
                float4 _EdgeColor;
                float4 _BladeColor;
                float4 _WindColor;
                float _Radius;
                float _RingWidth;
                float _ScrewSize;
                float _HubRadius;
                float _Blades;
                float _BladeWidth;
                float _Curve;
                float _TipRound;
                float _BladeFill;
                float _EdgeWidth;
                float _StreakCount;
                float _StreakAmount;
                float _StreakWidth;
                float _WindAmount;
                float _WindSpeed;
                float _WindFromSpin;
                float _WindSwirl;
                float _DepthBack;
                float _Phase;
                float _AutoSpin;
                float _Intensity;
                float _Opacity;
            CBUFFER_END

            // soft dashes that run toward the centre (the fan pulls the air in). q = position, seed = which layer, t = clock
            float Wind(float2 q, float seed, float t)
            {
                float r = length(q);
                float turns = atan2(q.y, q.x) / PORTAL_TAU + 0.5 + _WindSwirl * r * 0.15;
                float count = max(1.0, floor(_StreakCount));
                float cellPos = turns * count;
                float cell = PosMod(floor(cellPos), count);              // wraps, so there is no seam on the left
                float h = hash21(float2(cell, seed));
                float across = (frac(cellPos) - 0.5) * (PORTAL_TAU / count) * r;   // real distance from the streak's middle line

                // a phase that grows with time at a fixed place = the dash moves to a smaller radius (inward)
                float flow = frac(r * 1.4 + t * (0.6 + h) + h * 7.0);
                float dash = smoothstep(0.0, 0.25, flow) * (1.0 - smoothstep(0.25, 0.8, flow));

                // soft round profile. The pixel size comes from q (smooth), never from "across" (it jumps at every cell border,
                // which drew dotted lines). Never thinner than a pixel; a widened streak gets dimmer, so it never sparkles.
                float px = max(length(fwidth(q)), 1e-4);
                float w = max(_StreakWidth, px * 0.8);
                float streak = exp(-(across * across) / (w * w)) * (_StreakWidth / w);

                float keep = step(1.0 - _StreakAmount, h);               // only some cells have a streak
                float where = smoothstep(_HubRadius * 1.2, _Radius * 0.7, r) * (1.0 - smoothstep(_Radius * 0.95, _Radius * 1.25, r));
                return streak * dash * keep * where;
            }

            float4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.p;
                float r = length(p);
                float angle = atan2(p.y, p.x);
                float spin = _Phase + _Time.y * _AutoSpin;
                float d = r - _Radius;

                float3 light = 0.0;

                // ---------------- 1) WIND STREAKS (behind the blades, two layers at two depths) ----------------
                float windClock = _Time.y * _WindSpeed + spin * _WindFromSpin;
                float2 q1 = PortalBack(p, IN.viewShift, _DepthBack);
                float2 q2 = PortalBack(p, IN.viewShift, _DepthBack * 2.0) * 1.08;
                float wind = Wind(q1, 1.0, windClock) + Wind(q2, 2.0, windClock * 0.8) * 0.35;
                light += _WindColor.rgb * wind * _WindAmount;

                // ---------------- 2) THE BLADES (ghosts) ----------------
                float count = max(1.0, floor(_Blades));
                float sector = PORTAL_TAU / count;
                float swept = angle - spin - _Curve * (r - _HubRadius);   // the farther out, the more the blade bends back
                float u = PosMod(swept, sector) / sector;                 // 0 = trailing side, BladeWidth = leading edge
                float w = _BladeWidth;

                // rounded tip: the blade is shorter at its two sides than in its middle
                float across01 = saturate(u / w) * 2.0 - 1.0;
                float rOut = _Radius - 0.035 - _TipRound * across01 * across01;
                float rIn = _HubRadius + 0.015;
                float radial = smoothstep(rIn, rIn + 0.03, r) * (1.0 - smoothstep(rOut - 0.012, rOut + 0.004, r));

                // distance (in shape units) to the leading edge, measured along the circle
                float toEdge = (w - u) * sector * r;
                float aaEdge = max(fwidth(toEdge), 0.0005);
                float onBlade = smoothstep(-aaEdge, aaEdge, toEdge) * step(u, w + 0.5 * (1.0 - w));

                // soft trailing fade: dim at the back of the blade, bright near its front
                float fade = saturate(u / w);
                fade = fade * fade;
                light += _BladeColor.rgb * onBlade * radial * fade * _BladeFill;

                // the bright leading edge
                float edge = Stroke(toEdge, _EdgeWidth * 0.5) * radial;
                light += _EdgeColor.rgb * edge * (0.55 + 0.45 * saturate(r / _Radius));

                // a faint line along the rounded tip, so the round shape reads
                float tip = Stroke(r - rOut, 0.0035) * onBlade * fade * step(rIn, r);
                light += _BladeColor.rgb * tip * 0.6;

                // ---------------- 3) THE HOUSING ----------------
                float ring = Stroke(d, _RingWidth * 0.5);
                float lip = Stroke(d + _RingWidth * 2.2, _RingWidth * 0.18);   // a thin inner lip
                light += _EdgeColor.rgb * ring + _BladeColor.rgb * (lip * 0.5 + Soft(d, 0.04) * 0.12);

                // 4 screw marks, on the corners of a square around the housing (like a PC fan)
                float screws = 0.0;
                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    float a = PORTAL_PI * 0.25 + k * PORTAL_PI * 0.5;
                    float2 c = float2(cos(a), sin(a)) * (_Radius + _ScrewSize * 2.6);
                    float ds = length(p - c);
                    screws += Stroke(ds - _ScrewSize, _ScrewSize * 0.14) + Stroke(ds, _ScrewSize * 0.22) * 0.6;
                }
                light += _BladeColor.rgb * screws * 0.9;

                // ---------------- 4) THE CENTRE CAP ----------------
                float dc = r - _HubRadius;
                float cap = Stroke(dc, 0.005);
                float capFill = 1.0 - smoothstep(-0.004, 0.004, dc);
                float capInner = Stroke(r - _HubRadius * 0.45, 0.003);
                light += _EdgeColor.rgb * cap * 0.8 + _BladeColor.rgb * (capFill * 0.08 + capInner * 0.5);

                // ---------------- OUTPUT ----------------
                // fade before the border of the Quad, so no square edge ever shows
                float border = 1.0 - smoothstep(1.0, 1.24, max(abs(p.x), abs(p.y)));
                float4 res = float4(light * border * _Intensity, 0.0);   // pure light: nothing behind is hidden
                return res * _Opacity;
            }
            ENDHLSL
        }
    }
}
