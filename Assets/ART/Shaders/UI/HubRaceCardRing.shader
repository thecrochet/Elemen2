// HubRaceCardRing: the electric ring on the card of a hub race, once its travel ring is online.
// Three gold lines, a closed lightning with 4 white orbs, small arcs and sparks. All drawn here: no picture, no Bloom needed.
// HubRaceCard sends the clock (it still moves while the game is frozen), the start (0 to 1) and Flashes off.
// Only adds light. The Image must be square: "1" below is the radius of the outer line of the ring.
Shader "Elemento/UI/HubRaceCardRing"
{
    Properties
    {
        // not used by the drawing, but the Image component always asks for it
        [HideInInspector] _MainTex ("Not Used", 2D) = "white" {}

        _Color ("Gold", Color) = (1, 0.774, 0.205, 1)
        _Hot ("Hot (lightning, orbs)", Color) = (1, 0.968, 0.843, 1)

        [Header(Lightning)]
        _Bolt ("Thickness", Range(0.003, 0.05)) = 0.017
        _Shake ("Zigzag", Range(0, 0.2)) = 0.07
        _Rate ("New Shapes Per Second", Range(1, 30)) = 12
        _PointReach ("Points Of The Star", Range(0.3, 0.8)) = 0.71
        _OrbReach ("Orbs", Range(0.3, 0.8)) = 0.545

        [Header(Around)]
        _Sparks ("Small Arcs Out Of The Ring", Range(0, 1)) = 0.6
        _Glow ("Soft Light", Range(0, 1)) = 0.32

        [Header(Set by HubRaceCard)]
        _Clock ("Clock", Float) = 3.3
        _Power ("Start (0 to 1)", Range(0, 1)) = 1
        _Calm ("Flashes Off", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Cull Off
        ZWrite Off
        ZTest Always
        Blend One One, Zero One

        Pass
        {
            Name "HubRaceCardRing"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _Hot;
                float _Bolt;
                float _Shake;
                float _Rate;
                float _PointReach;
                float _OrbReach;
                float _Sparks;
                float _Glow;
                float _Clock;
                float _Power;
                float _Calm;
            CBUFFER_END

            #define CORNERS 32.0    // corners of the lightning (a multiple of 8)
            #define EDGE 1.72       // the picture goes this far, in radii: the soft light needs room

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                return OUT;
            }

            float CardHash(float2 p)
            {
                float3 q = frac(float3(p.x, p.y, p.x) * 0.1031);
                q += dot(q, float3(q.y, q.z, q.x) + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Stroke(float away, float width, float pixel)
            {
                return saturate((max(width, pixel * 0.6) - away) / pixel + 0.5);
            }

            float SegmentAway(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a, ba = b - a;
                return length(pa - ba * saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6)));
            }

            // corner number k of the lightning: a star with its 4 points up, right, down and left, its 4 orbs in between, and a shaken zigzag
            float2 Corner(float k, float shape, float shake)
            {
                float id = k - CORNERS * floor(k / CORNERS);
                float eighth = CORNERS / 8.0;
                float way = abs(frac(id / (eighth * 2.0) + 0.5) - 0.5) * 2.0;             // 0 on a point, 1 on an orb
                float radius = lerp(_PointReach, _OrbReach, pow(saturate(way), 0.55));
                float still = step(0.001, way) * step(way, 0.999);                         // points and orbs shake less
                float zig = (id - 2.0 * floor(id * 0.5)) * 2.0 - 1.0;
                float a = CardHash(float2(id, shape)) - 0.5, b = CardHash(float2(id + 71.0, shape)) - 0.5;
                radius += (zig * 0.5 + a) * shake * lerp(0.25, 1.0, still);
                float angle = (id + b * 0.7 * still) * 6.2831853 / CORNERS;
                return float2(sin(angle), cos(angle)) * radius;
            }

            // distance to the closed lightning: only the pieces around this pixel are looked at
            float Lightning(float2 p, float place, float shape, float shake)
            {
                float k = floor(place), away = 9.0;
                float2 from = Corner(k - 2.0, shape, shake);
                for (int i = -1; i <= 3; i++)
                {
                    float2 to = Corner(k + float(i), shape, shake);
                    away = min(away, SegmentAway(p, from, to));
                    from = to;
                }
                return away;
            }

            // p: from the middle, 1 = the outer line of the ring
            float3 RingLight(float2 p, float pixel)
            {
                float r = length(p);
                float turn = atan2(p.x, p.y) / 6.2831853;          // 0 = up
                turn -= floor(turn);
                float place = turn * CORNERS;

                // the start: the orbs light up, the lightning runs from orb to orb, the ring flashes
                float orbsOn = smoothstep(0.0, 0.25, _Power), run = smoothstep(0.12, 0.65, _Power), ringOn = smoothstep(0.35, 0.8, _Power);
                float flash = ringOn * (1.0 - smoothstep(0.7, 1.0, _Power)) * (1.0 - _Calm);
                float toOrb = abs(frac(turn * 4.0) - 0.5) * 2.0;   // 0 on an orb, 1 on a point
                float drawn = saturate((run * 1.15 - toOrb) * 7.0);

                float beat = _Calm > 0.5 ? 0.0 : floor(_Clock * _Rate);
                float alive = _Calm > 0.5 ? 0.85 + 0.1 * sin(_Clock * 1.4) : 0.8 + 0.35 * CardHash(float2(beat, 5.0));

                // the ring: two thin lines and a thick one, with a hot light that runs around it
                float inner = Stroke(abs(r - 0.70), 0.008, pixel), outer = Stroke(abs(r - 0.99), 0.008, pixel);
                float band = Stroke(abs(r - 0.85), 0.055, pixel);
                float heart = exp(-abs(r - 0.85) * 34.0);
                float lap = turn * 3.0 - _Clock * 0.35; lap -= floor(lap);
                float hotLap = pow(saturate(1.0 - abs(lap - 0.5) * 2.0), 3.0);
                float3 light = _Color.rgb * ((inner + outer) * 0.75 + band * 0.9) * ringOn;
                light += _Hot.rgb * band * heart * (0.16 + 0.6 * hotLap + flash * 1.2) * ringOn;

                // two lightnings: a thick one, and a thin nervous one around it
                float shape = beat + 3.0, shape2 = (_Calm > 0.5 ? 0.0 : floor(_Clock * _Rate * 1.7 + 0.5)) + 400.0, shape3 = shape2 + 250.0;
                float away = Lightning(p, place, shape, _Shake), away2 = min(Lightning(p, place, shape2, _Shake * 2.0), Lightning(p, place, shape3, _Shake * 2.9));
                float bolt = Stroke(away, _Bolt, pixel), thin = Stroke(away2, _Bolt * 0.22, pixel);
                light += (_Hot.rgb * bolt * 1.15 + _Color.rgb * (exp(-away * 34.0) * 0.7 + exp(-away * 11.0) * 0.13)) * alive * drawn;
                light += lerp(_Color.rgb, _Hot.rgb, 0.5) * (thin * 0.6 + exp(-away2 * 45.0) * 0.12) * drawn;

                // the 4 orbs
                float2 q = abs(p) - _OrbReach * 0.7071;
                float o = length(q), pulse = 1.0 + 0.12 * sin(_Clock * 9.0 * (1.0 - _Calm * 0.85));
                light += (_Hot.rgb * (saturate((0.034 * pulse - o) / pixel + 0.5) * 1.3 + exp(-o * 26.0) * 0.8) + _Color.rgb * exp(-o * 11.0) * 0.3) * orbsOn;

                // small arcs that jump out of the ring, each in its own slice, most of them off
                for (int j = 0; j < 2; j++)
                {
                    float slices = j == 0 ? 26.0 : 58.0, size = j == 0 ? 1.0 : 0.6;
                    float slice = turn * slices, s = floor(slice), own = s + float(j) * 211.0;
                    float tick = floor(_Clock * _Rate * 0.9 + CardHash(float2(own, 1.0)) * 7.0);
                    float dice = CardHash(float2(own + 9.0, tick)), side = step(0.35, CardHash(float2(own + 31.0, tick)));
                    float start = lerp(0.79, 0.91, side), reach = lerp(-0.17, 0.27, side) * size * (0.35 + 0.65 * CardHash(float2(own + 57.0, tick)));
                    float along = (r - start) / reach;
                    float piece = floor(along * 5.0), part = along * 5.0 - piece;
                    float bend = lerp(CardHash(float2(piece + own * 7.0, tick + 11.0)), CardHash(float2(piece + 1.0 + own * 7.0, tick + 11.0)), part) - 0.5;
                    float off = abs(slice - s - 0.5 - bend * 0.8) * r * 6.2831853 / slices;
                    float jump = step(0.0, along) * step(along, 1.0) * step(1.0 - _Sparks, dice) * (1.0 - _Calm) * (1.0 - along * 0.7);
                    light += (lerp(_Color.rgb, _Hot.rgb, 0.45) * Stroke(off, 0.0045 * size, pixel) + _Color.rgb * exp(-off * 70.0) * 0.25) * jump * ringOn;
                }

                // tiny sparks that fly away
                float lane = floor(turn * 90.0), born = CardHash(float2(lane, 17.0));
                float age = _Clock * (0.35 + 0.5 * born) * (1.0 - _Calm * 0.7) + born * 13.0, life = age - floor(age);
                float lucky = step(0.55, CardHash(float2(lane, floor(age) + 3.0)));
                float2 dot1 = float2((frac(turn * 90.0) - 0.5) * r * 6.2831853 / 90.0, r - (0.92 + life * 0.34));
                light += _Hot.rgb * saturate((0.007 - length(dot1)) / pixel + 0.5) * (1.0 - life) * lucky * ringOn;

                // the soft light: smooth, no bands, gone before the border of the picture
                float border = saturate((EDGE - r) / 0.7);
                float soft = exp(-abs(r - 0.85) * 6.5) * 0.62 + exp(-abs(r - 0.85) * 2.2) * 0.13;
                light += _Color.rgb * soft * _Glow * border * border * ringOn * (0.9 + 0.1 * alive + flash);
                return light;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = (IN.uv - 0.5) * 2.0 * EDGE;
                float pixel = max(fwidth(p.x), 1e-4);
                return half4(RingLight(p, pixel) * IN.color.rgb * IN.color.a, 0);
            }
            ENDHLSL
        }
    }
}
