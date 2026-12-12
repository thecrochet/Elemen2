// Elemento/Props/TracePulse: scrolling data pulses for background circuit-trace LineRenderers.
// Hand-written HLSL for URP, SRP Batcher friendly.
Shader "Elemento/Props/TracePulse"
{
    Properties
    {
        [HDR] _Color ("Pulse Color (HDR)", Color) = (0.6, 0.7, 0.9, 1)
        _DashLength ("Dash Length (UV)", Float) = 0.18
        _Gap ("Gap Length (UV)", Float) = 0.62
        _Speed ("Scroll Speed", Float) = 0.8
        _Core ("White-Hot Core", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode"="UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _DashLength;
                float _Gap;
                float _Speed;
                float _Core;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float period = max(0.001, _DashLength + _Gap);
                float dash = max(0.001, _DashLength);
                float phase = frac((i.uv.x - _Time.y * _Speed) / period) * period;

                // Crisp leading edge, softer trailing tail within [0, dash]
                float head = 1.0 - smoothstep(dash * 0.85, dash, phase);
                float tail = smoothstep(0.0, dash * 0.35, phase);
                float dashMask = head * tail;

                float across = saturate(1.0 - abs(i.uv.y * 2.0 - 1.0));
                float a2 = across * across;
                float core = (a2 * a2) * saturate(_Core) * dashMask;
                float3 rgb = lerp(max(_Color.rgb, 0.0), float3(0.8, 0.8, 0.8), core);
                rgb = min(rgb, 0.8);

                float alpha = saturate(_Color.a) * smoothstep(0.0, 0.6, across) * dashMask;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
