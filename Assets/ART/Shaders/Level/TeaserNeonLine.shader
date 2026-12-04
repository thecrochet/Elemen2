// EKA87/NeonLine: additive glowing line for LineRenderers. Bloom does the halo.
Shader "EKA87/NeonLine"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (0, 2, 3, 1)
        _Core ("White-hot core", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Core;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float across = saturate(1.0 - abs(i.uv.y * 2.0 - 1.0));   // 0 at the edges, 1 in the middle
                float core = pow(across, 4.0) * _Core;
                float3 rgb = lerp(_Color.rgb, float3(3, 3, 3), core);
                return half4(rgb, _Color.a * smoothstep(0.0, 0.6, across));
            }
            ENDHLSL
        }
    }
}
