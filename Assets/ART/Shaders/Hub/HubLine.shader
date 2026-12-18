// HubLine: a line of light drawn by a LineRenderer (Texture Mode = Stretch, so uv.x goes from 0 to 1 along the line).
// Two uses, two materials:
//   CABLE (HubCable)  = a dead copper trace that fills with light up to "Fill", with pulses running along it
//   ARC   (HubArc)    = an electric arc: Fill 1, no pulses, the jagged shape comes from the script
// Pure light (additive): black = nothing.
Shader "Elemento/Hub/HubLine"
{
    Properties
    {
        [HDR] _Color ("Lit Color (HDR)", Color) = (2.6, 0.9, 0.25, 1)
        [HDR] _DeadColor ("Dead Color (always visible, keep it dim)", Color) = (0.10, 0.035, 0.012, 1)
        _WhiteHot ("White-Hot Amount of the line", Range(0, 1)) = 0.4
        _Core ("Line Width (part of the ribbon)", Range(0.02, 1)) = 0.3
        _GlowStrength ("Soft Glow Strength", Range(0, 1)) = 0.25

        [Header(Set by the scripts)]
        _Fill ("Lit Part (0 to 1)", Range(0, 1)) = 0
        _Length ("Length (world units)", Float) = 10

        [Header(Pulses)]
        _PulseStrength ("Pulse Strength", Range(0, 3)) = 1.2
        _PulseSpacing ("Distance Between Pulses (world units)", Float) = 9
        _PulseSpeed ("Pulse Speed (units per second)", Float) = 26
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
                float4 _DeadColor;
                float _WhiteHot;
                float _Core;
                float _GlowStrength;
                float _Fill;
                float _Length;
                float _PulseStrength;
                float _PulseSpacing;
                float _PulseSpeed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // across the ribbon: 0 = the middle, 1 = the border
                float away = abs(IN.uv.y * 2.0 - 1.0);
                float aa = max(fwidth(away), 0.001);
                float core = 1.0 - smoothstep(_Core - aa, _Core + aa, away);
                float glow = exp(-away * 4.0) * saturate(1.0 - away) * _GlowStrength;

                // along the line, in world units
                float at = IN.uv.x * _Length;
                float lit = smoothstep(0.0, 0.5, _Fill * _Length - at) * step(0.0001, _Fill);

                // light pulses that run away from the pad
                float run = frac((at - _Time.y * _PulseSpeed) / max(_PulseSpacing, 0.1));
                float pulse = pow(run, 6.0) * _PulseStrength;

                // the end of the lit part is hotter: it reads as a fuse (a timer)
                float head = exp(-abs(_Fill * _Length - at) * 1.2) * step(_Fill, 0.995);

                float3 hot = lerp(_Color.rgb, max(_Color.r, max(_Color.g, _Color.b)).xxx, _WhiteHot);
                float3 col = _DeadColor.rgb * core;
                col += (hot * core + _Color.rgb * glow) * lit * (0.55 + pulse + head);
                return half4(col * IN.color.rgb * IN.color.a, 1);
            }
            ENDHLSL
        }
    }
}
