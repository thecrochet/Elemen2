// HubRaceTrail: every line of light of a hub race. The meshes are made by Elemento > Hub > Build Races.
// Each corner says what it draws (TEXCOORD1.x):
//   0  LINE     the light on the ground from atom to atom, with a slow pulse that runs in the right direction
//   1  ARROW    a flat arrow on the floor, where the trail turns
//   2  COLUMN   the tall soft light above the real atom
//   3  COMET    the 30 lights that fly to the middle and form the real atom
//   4  FLOOR    a sheet of light over the whole floor, for the arrival: rings that close on the start, then the wave that runs to the borders
// A corner is only the MIDDLE of its ribbon: this shader gives it its width (flat on the ground, or facing the camera for a jump).
// Pure light (additive): it never hides anything.
Shader "Elemento/Hub/HubRaceTrail"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (2.2, 1.35, 0.9, 1)
        _WhiteHot ("White-Hot Amount of the line", Range(0, 1)) = 0.2

        [Header(Line)]
        _Width ("Ribbon Half Width (glow included)", Range(0.05, 2)) = 0.42
        _Core ("Line Width (part of the ribbon)", Range(0.02, 1)) = 0.16
        _Glow ("Soft Glow", Range(0, 1)) = 0.3
        _MinWidth ("Smallest Half Width (part of the distance)", Range(0, 0.02)) = 0.0035

        [Header(Pulse)]
        _PulseStrength ("Pulse Strength", Range(0, 3)) = 1.1
        _PulseSpacing ("Distance Between Pulses (world units)", Float) = 11
        _PulseSpeed ("Pulse Speed (units per second)", Float) = 9

        [Header(Arrow)]
        _ArrowSize ("Arrow Half Size", Range(0.1, 2)) = 0.8
        _ArrowLight ("Arrow Brightness", Range(0, 3)) = 1

        [Header(Column and comets)]
        _ColumnWidth ("Column Half Width", Range(0.1, 5)) = 1.6
        _ColumnLight ("Column Brightness", Range(0, 2)) = 0.4
        _CometWidth ("Comet Half Width", Range(0.05, 1)) = 0.3
        _CometMax ("Comet: Largest Half Width (part of the distance)", Range(0.001, 0.1)) = 0.012
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _WhiteHot;
                float _Width;
                float _Core;
                float _Glow;
                float _MinWidth;
                float _PulseStrength;
                float _PulseSpacing;
                float _PulseSpeed;
                float _ArrowSize;
                float _ArrowLight;
                float _ColumnWidth;
                float _ColumnLight;
                float _CometWidth;
                float _CometMax;
            CBUFFER_END

            // Globals, set by HubRace
            float _HubRaceLight[32];   // the light of each part of the trail: 0 = out (its atom is taken), 1 = the next one
            float4 _HubRaceShot;       // x = how far the comets are (0 to 1), y = light of the column
            float4 _HubRaceCentre;     // xyz = where the comets go, and the middle of the wave
            float4 _HubRaceWave;       // the arrival: x = how far the wave is, y = light of its front, z = light of the trail behind it, w = 1: on (the trail waits for the wave)
            float4 _HubRacePull;       // the arrival: x = how far the closing rings are, y = their light, z = how wide

            float4 _HubRaceBall;       // xyz = the middle of the ball
            float4 _HubRaceGuide;      // the line and the arrows: x = drawn this close to the ball, y = extra distance of the pulses, z = light, w = 1: on (a race runs)
            float4 _HubRaceGuideNext;  // xyz = the next charge
            float4 _HubRaceGuideColor; // rgb = yellow to red with the clock

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 along      : NORMAL;      // the direction of the ribbon
                float2 uv         : TEXCOORD0;   // x = distance along (world units) or 0 to 1, y = side (-1 to 1)
                float3 data       : TEXCOORD1;   // x = what it draws, y = part of the trail (comet: 0 to 1), z = 1: faces the camera
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float2 look       : TEXCOORD1;   // x = what it draws, y = light
                float3 positionWS : TEXCOORD2;
            };

            // where a comet is (t = 0 at its mini atom, 1 at the middle)
            float3 Comet(float3 start, float t, float id)
            {
                float k = t * t * (3.0 - 2.0 * t);
                float3 p = lerp(start, _HubRaceCentre.xyz, k);
                float hump = 4.0 * k * (1.0 - k);
                p.y += hump * (4.0 + 5.0 * frac(id * 7.31));
                float a = id * 40.0 + k * 5.0;
                return p + float3(cos(a), 0.0, sin(a)) * hump * 2.5;
            }

            Varyings vert(Attributes IN)
            {
                float kind = IN.data.x;
                float3 p = TransformObjectToWorld(IN.positionOS.xyz);
                float3 along = IN.along;
                float width = _Width;
                float light = 1.0;

                if (kind < 1.5)
                {
                    light = _HubRaceLight[(int)(IN.data.y + 0.5)];
                    if (_HubRaceWave.w > 0.5)
                    {
                        float behind = _HubRaceWave.x - distance(p.xz, _HubRaceCentre.xz);
                        float reached = saturate(behind * 0.35);
                        light = max(light, _HubRaceWave.z) * reached + reached * exp(-max(behind, 0.0) * 0.2) * _HubRaceWave.y;
                    }
                    if (kind > 0.5)
                    {
                        width = _ArrowSize;
                        p += along * IN.uv.x * _ArrowSize;
                    }
                }
                else if (kind < 2.5)
                {
                    width = _ColumnWidth;
                    light = _HubRaceShot.y * _ColumnLight;
                }
                else if (kind < 3.5)
                {
                    // a late start for some of them, and the tail follows the head
                    float t = saturate((_HubRaceShot.x * 1.45 - IN.data.y * 0.25) - (1.0 - IN.uv.x) * 0.2);
                    float3 next = Comet(p, min(t + 0.01, 1.0), IN.data.y);
                    float3 before = Comet(p, max(t - 0.01, 0.0), IN.data.y);
                    p = Comet(p, t, IN.data.y);
                    along = next - before + float3(0.0, 1e-4, 0.0);
                    width = _CometWidth * IN.uv.x;
                    light = step(0.0001, _HubRaceShot.x) * step(t, 0.9999);
                }

                float3 toCamera = GetCameraPositionWS() - p;
                float cameraDist = length(toCamera);
                if (kind < 0.5 || kind > 1.5) width = max(width, cameraDist * _MinWidth);
                if (kind > 2.5 && kind < 3.5) width = min(width, cameraDist * _CometMax);   // never a big beam in front of the camera

                if (kind > 3.5) width = 0.0;   // a sheet: its corners stay where they are

                float3 flatSide = cross(float3(0, 1, 0), along);
                flatSide /= max(length(flatSide), 1e-4);
                float3 faceSide = cross(toCamera, along);
                faceSide /= max(length(faceSide), 1e-4);
                if (dot(faceSide, flatSide) < 0.0) flatSide = -flatSide;   // so the two never cross on the way
                float3 side = lerp(flatSide, faceSide, IN.data.z);
                side /= max(length(side), 1e-4);

                Varyings OUT;
                OUT.positionWS = p + side * IN.uv.y * width;
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.uv = IN.uv;
                if (kind < 1.5) light *= smoothstep(2.5, 8.0, cameraDist);   // the trail never covers the view when it is against the camera
                OUT.look = float2(kind, light);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float kind = IN.look.x;
                float away = abs(IN.uv.y);
                float aa = max(fwidth(IN.uv.y), 0.001);
                float3 tint = _Color.rgb;
                float shown = 1.0;
                float run0 = 0.0;
                if (kind < 1.5 && _HubRaceGuide.w > 0.5)
                {
                    // a race runs: only a piece around the ball, and a shorter one in front of the next charge
                    tint = _HubRaceGuideColor.rgb;
                    run0 = _HubRaceGuide.y;
                    float reach = _HubRaceGuide.x;
                    float atBall = 1.0 - smoothstep(reach * 0.55, reach, distance(IN.positionWS, _HubRaceBall.xyz));
                    float atNext = 1.0 - smoothstep(reach * 0.25, reach * 0.5, distance(IN.positionWS, _HubRaceGuideNext.xyz));
                    shown = max(atBall, atNext) * _HubRaceGuide.z;
                }
                float3 hot = lerp(tint, max(tint.r, max(tint.g, tint.b)).xxx, _WhiteHot);

                float core = 1.0 - smoothstep(_Core - aa, _Core + aa, away);
                float glow = (1.0 - away) * (1.0 - away) * _Glow;
                float3 col;

                if (kind < 0.5)
                {
                    float run = frac((IN.uv.x - _Time.y * _PulseSpeed - run0) / max(_PulseSpacing, 0.1));
                    float pulse = 0.6 + run * run * run * run * _PulseStrength;
                    col = (hot * core + tint * glow) * pulse;
                }
                else if (kind < 1.5)
                {
                    // two "V", one behind the other, that point along the trail
                    float v = IN.uv.x + away * 0.8;
                    float px = max(fwidth(v), 0.001);
                    float one = 1.0 - smoothstep(0.13 - px, 0.13 + px, abs(v - 0.65));
                    float two = 1.0 - smoothstep(0.13 - px, 0.13 + px, abs(v - 0.1));
                    float ends = 1.0 - smoothstep(0.8 - aa, 0.8 + aa, away);
                    col = hot * (one + two * 0.5) * ends * _ArrowLight;
                }
                else if (kind < 2.5)
                {
                    float soft = (1.0 - away) * (1.0 - away);
                    float up = saturate(IN.uv.x * 20.0) * (1.0 - IN.uv.x) * (1.0 - IN.uv.x);
                    col = _Color.rgb * (soft * soft + soft * 0.25) * up;
                }
                else if (kind > 3.5)
                {
                    // uv = place on the ground from the middle, in world units
                    float r = length(IN.uv);
                    float behind = _HubRaceWave.x - r;
                    float front = exp(-abs(behind) * 1.6) + step(0.0, behind) * exp(-behind * 0.22) * 0.16;
                    col = _Color.rgb * front * _HubRaceWave.y * step(0.5, _HubRaceWave.w);

                    float ring = frac(r / 2.6 + _HubRacePull.x);
                    ring = smoothstep(0.72, 0.97, ring) * smoothstep(1.0, 0.97, ring);
                    col += _Color.rgb * ring * saturate(1.0 - r / max(_HubRacePull.z, 0.1)) * _HubRacePull.y;
                }
                else
                {
                    col = (hot * core * 1.5 + _Color.rgb * glow) * IN.uv.x * IN.uv.x * smoothstep(1.0, 0.9, IN.uv.x);
                }

                return half4(col * IN.look.y * shown, 1);
            }
            ENDHLSL
        }
    }
}
