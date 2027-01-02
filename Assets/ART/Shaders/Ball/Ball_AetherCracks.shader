// Ball_AetherCracks: a thin shell over the ball (AetherRewindView drives it).
//   _Crack = the faint purple cracks after an Aether gate
//   _Flare = the rewind: the ball turns dark, the cracks open and the 5 power colours run through them
// _Clock is a clock that goes on while the game is frozen (_Time stops at Time.timeScale 0).
// Keep it in the same folder as ElementCommon.hlsl.
Shader "Elemento/Ball/Aether Cracks"
{
    Properties
    {
        _Crack ("Faint Cracks", Range(0, 1)) = 0.35
        _Flare ("Blaze", Range(0, 1)) = 0
        _Scale ("Crack Density", Range(0.5, 4)) = 1.5
        [HDR] _CalmColor ("Calm Color", Color) = (1.5, 0.65, 2.8, 1)
        _BodyColor ("Dark Body", Color) = (0.05, 0.015, 0.1, 1)
        _Strength ("Blaze Strength", Range(0, 8)) = 3

        [Header(The five powers)]
        _ColorA ("Electricity", Color) = (1, 0.77, 0.24, 1)
        _ColorB ("Fire", Color) = (1, 0.3, 0.1, 1)
        _ColorC ("Earth", Color) = (0.25, 0.85, 0.3, 1)
        _ColorD ("Air", Color) = (0.85, 0.97, 1, 1)
        _ColorE ("Water", Color) = (0.15, 0.55, 1, 1)
        [HideInInspector] _Clock ("Clock", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+50" }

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

            CBUFFER_START(UnityPerMaterial)
                float _Crack;
                float _Flare;
                float _Scale;
                float4 _CalmColor;
                float4 _BodyColor;
                float _Strength;
                float4 _ColorA;
                float4 _ColorB;
                float4 _ColorC;
                float4 _ColorD;
                float4 _ColorE;
                float _Clock;
            CBUFFER_END

            // k goes around the five colours (0 to 5, then again)
            float3 Five(float k)
            {
                k = fmod(k, 5.0);
                float3 c = lerp(_ColorA.rgb, _ColorB.rgb, smoothstep(0.6, 1.0, k));
                c = lerp(c, _ColorC.rgb, smoothstep(1.6, 2.0, k));
                c = lerp(c, _ColorD.rgb, smoothstep(2.6, 3.0, k));
                c = lerp(c, _ColorE.rgb, smoothstep(3.6, 4.0, k));
                return lerp(c, _ColorA.rgb, smoothstep(4.6, 5.0, k));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                SphereView v = GetSphereView(IN);

                // the border between two cells is a crack; a little noise makes it less straight
                float3 p = v.front * _Scale;
                p += (noise3(v.front * 7.0) - 0.5) * 0.18;

                float f1, f2;
                float3 id, star;
                Voronoi3(p + 4.7, f1, f2, id, star);
                float edge = f2 - f1;

                float width = lerp(0.035, 0.085, _Flare);
                float core = 1.0 - smoothstep(width * 0.35, width, edge);
                float glow = exp(-edge * lerp(16.0, 6.0, _Flare));

                // calm: purple, breathing a little
                float breath = 0.85 + 0.15 * sin(_Clock * 2.0);
                float3 calm = _CalmColor.rgb * (core + glow * 0.25) * _Crack * breath;

                // blaze: the colours turn around the ball
                float around = noise3(v.front * 1.4 + 9.0) * 7.0 + _Clock * 1.6;
                float3 five = Five(around);
                float3 blaze = five * (core * 1.2 + glow * 0.55) * _Strength + core * core * 1.5;
                blaze += five * pow(1.0 - v.facing, 2.5) * _Strength * 0.5;      // the edge of the ball

                float3 color = calm * (1.0 - _Flare) + blaze * _Flare + _BodyColor.rgb * _Flare;
                float alpha = saturate(core * _Crack * 0.6 * (1.0 - _Flare) + 0.92 * _Flare);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
