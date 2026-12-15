// PowerSlateGlow: the thin lines of the power slate (orbits, core ring, callout lines, rules, the bar, the radial dashes)
// and its small round lights (electrons, callout dots). Pure light: added on top of the picture (black = nothing).
//   _Shape 0 = a LINE: uv.y goes 0 to 1 across it, the middle is bright, the borders soft.
//   _Shape 1 = a DOT: a quad, bright in the middle, soft glow around it, round.
// _Fade (0..1) is set by PowerSlate.cs on its own copy of the material: the whole group fades in and out with it.
// SRP Batcher: every property is inside UnityPerMaterial.
Shader "Elemento/Tutorial/PowerSlateGlow"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (3, 2.4, 0.6, 1)
        _Fade ("Fade (set by the script)", Range(0, 1)) = 1
        [Enum(Line, 0, Dot, 1)] _Shape ("Shape", Float) = 0
        _Core ("Bright core (part of the width)", Range(0.02, 1)) = 0.35
        _GlowStrength ("Soft glow strength", Range(0, 2)) = 0.35
        [Toggle] _UseVertexColor ("Use vertex color (Line Renderer gradients)", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Fade;
                float _Shape;
                float _Core;
                float _GlowStrength;
                float _UseVertexColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = lerp(float4(1, 1, 1, 1), IN.color, _UseVertexColor);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // distance from the middle: across the line (0 = middle, 1 = border), or from the centre of the dot
                float lineAway = abs(IN.uv.y * 2.0 - 1.0);
                float dotAway = length(IN.uv * 2.0 - 1.0);
                float away = lerp(lineAway, dotAway, step(0.5, _Shape));

                float aa = max(fwidth(away), 1e-4);
                float core = 1.0 - smoothstep(_Core - aa, _Core + aa, away);
                float glow = saturate(1.0 - away);
                glow = glow * glow * _GlowStrength;

                float light = (core + glow) * _Fade * IN.color.a;
                return half4(_Color.rgb * IN.color.rgb * light, 1);
            }
            ENDHLSL
        }
    }
}
