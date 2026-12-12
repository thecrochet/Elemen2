// Elemento/Props/SoftGlow: soft additive gradient band (BG_HorizonGlow) or radial pool (FX_GlowPool).
// Hand-written HLSL for URP, SRP Batcher friendly, zero idle particles.
Shader "Elemento/Props/SoftGlow"
{
    Properties
    {
        [HDR] _Color ("Glow Color (HDR < 1.15)", Color) = (0.7, 0.35, 0.1, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.35
        _Falloff ("Falloff Exponent", Range(0.5, 6.0)) = 2.2
        [Enum(RadialPool, 0, HorizonBand, 1)] _Mode ("Shape Mode", Float) = 0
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
                float _Opacity;
                float _Falloff;
                float _Mode;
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
                float falloff = max(_Falloff, 0.001);
                float mask = 0.0;
                if (_Mode < 0.5)
                {
                    // Mode 0: Radial soft glow pool (FX_GlowPool)
                    float2 p = i.uv * 2.0 - 1.0;
                    float r = saturate(1.0 - sqrt(dot(p, p) + 1e-6));
                    mask = (r > 1e-4) ? pow(r, falloff) : 0.0;
                }
                else
                {
                    // Mode 1: Horizontal gradient band (BG_HorizonGlow)
                    // Brightest near bottom-center (uv.y ~ 0.15), fades smoothly up to dark void and at side edges
                    float vy = saturate(1.0 - i.uv.y);
                    float vFade = ((vy > 1e-4) ? pow(vy, falloff) : 0.0) * smoothstep(0.0, 0.18, i.uv.y);
                    float hFade = smoothstep(0.0, 0.15, i.uv.x) * smoothstep(1.0, 0.85, i.uv.x);
                    mask = vFade * hFade;
                }

                float3 rgb = min(max(_Color.rgb, 0.0) * mask * saturate(_Opacity), 1.4);
                float alpha = saturate(mask * saturate(_Opacity) * saturate(_Color.a));
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
