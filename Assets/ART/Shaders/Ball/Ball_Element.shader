// Ball_Element: the skins that look like a real chemical element. ONE shader, six looks (the "Element" list).
// Solid balls (metals, crystals), while Ball_Skin makes the glass ones. Keep it next to ElementCommon.hlsl.
// The metals reflect a small neon room that is written in this shader: no reflection probe, no texture.
Shader "Elemento/Ball/Element"
{
    Properties
    {
        [Enum(Carbon diamond,0,Copper,1,Gold,2,Mercury,3,Bismuth,4,Uranium,5)] _Element ("Element", Float) = 0

        // Named _MainColor / _SecondColor on purpose: Vfx and BallGlow then take the color of the light and of the
        // particles from _RimColor alone (with _ColorA / _ColorB they would read the rust of the copper, a green)
        [Header(Colours)]
        [HDR] _MainColor ("Main Color", Color) = (1, 1, 1, 1)
        [HDR] _SecondColor ("Second Color (rust, cracks, facets)", Color) = (1, 1, 1, 1)
        [HDR] _RimColor ("Rim Color (also the light around the ball)", Color) = (1, 1, 1, 1)
        _RimPower ("Rim Sharpness", Range(0.5, 8)) = 3
        _RimStrength ("Rim Strength", Range(0, 4)) = 1

        [Header(Pattern)]
        _Scale ("Pattern Scale", Range(1, 12)) = 3
        _Speed ("Movement Speed", Range(0, 4)) = 0.3
        _Reflection ("Reflection Strength", Range(0, 3)) = 1
        _Brightness ("Brightness", Range(0, 3)) = 1

        // set by the shop preview, because the game time is frozen while the shop is open
        [HideInInspector] _ExtraTime ("Extra Time", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "ElementCommon.hlsl"
            #include "BallDissolve.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Element;
                float4 _MainColor;
                float4 _SecondColor;
                float4 _RimColor;
                float _RimPower;
                float _RimStrength;
                float _Scale;
                float _Speed;
                float _Reflection;
                float _Brightness;
                float _ExtraTime;
            CBUFFER_END

            // 1 where d is close to 0 (a thin line)
            float Stroke(float d, float width)
            {
                return 1.0 - smoothstep(0.0, max(width, fwidth(d) * 1.5), d);
            }

            // a random tilt for each cell of a crystal
            float3 Facet(float3 normal, float3 id, float amount)
            {
                return normalize(normal + (hash33(id) * 2.0 - 1.0) * amount);
            }

            // The neon room seen in the metals: dark, a wide lamp above, two thin lamps on the sides, a grid floor
            float3 Room(float3 r)
            {
                float3 c = lerp(float3(0.015, 0.02, 0.03), float3(0.05, 0.07, 0.1), smoothstep(-1.0, 1.0, r.y));
                c += 1.5 * (1.0 - smoothstep(0.12, 0.17, abs(r.y - 0.62))) * (1.0 - smoothstep(0.6, 0.75, abs(r.x - 0.1)));
                c += float3(0.8, 0.9, 1.0) * (1.0 - smoothstep(0.05, 0.08, abs(r.x + 0.72))) * (1.0 - smoothstep(0.4, 0.7, abs(r.y)));
                c += float3(0.5, 0.55, 0.6) * (1.0 - smoothstep(0.03, 0.06, abs(r.x - 0.8))) * (1.0 - smoothstep(0.4, 0.6, abs(r.y)));

                float down = max(-r.y, 0.02);
                float2 g = abs(frac(r.xz / down * 0.9) - 0.5);
                c += float3(0.12, 0.35, 0.45) * step(r.y, -0.05) * smoothstep(0.45, 0.5, max(g.x, g.y)) * smoothstep(0.0, 0.5, -r.y);
                return c * _Reflection;
            }

            float3 Rainbow(float t)
            {
                return 0.5 + 0.5 * cos(6.2832 * (t + float3(0.0, 0.33, 0.67)));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 u = normalize(IN.posOS);                              // rolls with the ball
                float3 n = normalize(TransformObjectToWorldDir(u));          // stays in the world: the reflections
                float3 look = normalize(TransformObjectToWorldDir(IN.viewDirOS));
                float facing = saturate(dot(n, -look));
                float t = (_Time.y + _ExtraTime) * _Speed;

                float3 c = float3(0, 0, 0);
                float f1, f2;
                float3 id, nearest;
                int element = (int)round(_Element);

                if (element == 0)
                {
                    // Carbon: a cut diamond. Flat facets, bright edges, small rainbow sparks
                    Voronoi3(u * _Scale, f1, f2, id, nearest);
                    float3 m = Facet(n, id, 0.55);
                    float3 r = reflect(look, m);
                    float spark = pow(saturate(dot(r, normalize(float3(0.4, 0.8, 0.5)))), 6.0);
                    c = Room(r) * _MainColor.rgb;
                    c += Rainbow(dot(m, float3(1.3, 0.7, 0.4)) + t * 0.1) * spark * 0.55;
                    c += Stroke(f2 - f1, 0.05) * _SecondColor.rgb;
                }
                else if (element == 1)
                {
                    // Copper: brushed metal, with green rust eating it
                    float brush = noise3(float3(u.x * 3.0, u.y * 26.0, u.z * 3.0));
                    float rust = fbm3(u * _Scale + 3.0);
                    float3 r = reflect(look, normalize(n + 0.12 * (brush - 0.5)));
                    float3 metal = _MainColor.rgb * (Room(r) * 1.25 + 0.32 * facing) + _MainColor.rgb * 0.22 * brush;
                    float3 green = _SecondColor.rgb * (0.45 + 0.8 * fbm3(u * 9.0)) * (0.35 + 0.65 * facing);
                    float border = smoothstep(0.5, 0.54, rust) - smoothstep(0.56, 0.62, rust);
                    c = lerp(metal, green, smoothstep(0.52, 0.6, rust)) + _SecondColor.rgb * border * 0.8;
                }
                else if (element == 2)
                {
                    // Gold: hammered metal, each dent catches the light differently
                    Voronoi3(u * _Scale, f1, f2, id, nearest);
                    float3 r = reflect(look, Facet(n, id, 0.28));
                    c = _MainColor.rgb * (Room(r) * 1.5 + 0.05 + 0.28 * hash13(id) * facing);
                    c += _SecondColor.rgb * Stroke(f2 - f1, 0.05) * 0.35;
                }
                else if (element == 3)
                {
                    // Mercury: liquid mirror, slow waves
                    float3 q = u * _Scale;
                    float3 wave = float3(noise3(q + t), noise3(q + 7.0 - t), noise3(q + 13.0 + t * 0.7)) - 0.5;
                    float3 r = reflect(look, normalize(n + wave * 0.75));
                    c = Room(r) * _MainColor.rgb + _SecondColor.rgb * (0.3 + facing);
                }
                else if (element == 4)
                {
                    // Bismuth: square stairs that sink into the ball, in rainbow rust
                    float3 a = abs(u);
                    float2 q = a.x > a.y && a.x > a.z ? u.yz / a.x : a.y > a.z ? u.xz / a.y : u.xy / a.z;
                    float2 z = q * _Scale * 0.5 + 0.5;
                    float2 cell = floor(z);
                    float2 p = frac(z) - 0.5 + (hash33(float3(cell, 2.0)).xy - 0.5) * 0.35;
                    float steps = max(abs(p.x), abs(p.y)) * 11.0;
                    float inStep = frac(steps);
                    float flat01 = smoothstep(0.0, 0.12, inStep) * smoothstep(1.0, 0.88, inStep);
                    float3 colour = Rainbow(floor(steps) * 0.11 + hash13(float3(cell, 5.0)) * 0.6 + facing * 0.35 + t * 0.1);
                    colour = lerp(float3(0.5, 0.5, 0.5), colour, 0.85) * _MainColor.rgb;
                    float side = abs(p.x) > abs(p.y) ? 0.55 : 1.0;      // two sides of the stairs in the shade
                    c = colour * (0.28 + 0.5 * facing) * side * flat01 + colour * 1.2 * (1.0 - flat01) * _SecondColor.rgb;
                }
                else
                {
                    // Uranium: a glowing stone, the heat moves under the cracks
                    float cloud = fbm3(u * 2.6 + t);
                    float hot = smoothstep(0.4, 0.75, cloud);
                    float core = exp(-pow((1.0 - facing) * 1.7, 2.0) * 2.0);
                    Voronoi3(u * _Scale, f1, f2, id, nearest);
                    c = _MainColor.rgb * (0.16 + core * 0.22 + hot * 0.5);
                    c += _SecondColor.rgb * Stroke(f2 - f1, 0.045) * (0.15 + 0.95 * hot);
                }

                c += _RimColor.rgb * pow(1.0 - facing, _RimPower) * _RimStrength;
                return BallDissolve(half4(c * _Brightness, 1.0), TransformObjectToWorld(IN.posOS));
            }
            ENDHLSL
        }
    }
}
