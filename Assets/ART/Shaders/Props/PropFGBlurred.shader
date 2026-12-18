// Elemento/Props/FGBlurred: dark out-of-focus foreground silhouette hardware shader.
// Combines true URP DepthOnly (for Bokeh DoF) with soft defocused optical bevels so foreground
// corner chips/RAM sticks look lushly out-of-focus even when CameraZones zoom far out.
// Hand-written URP HLSL, SRP Batcher friendly, compatible with ForegroundFade property names.
Shader "Elemento/Props/FGBlurred"
{
    Properties
    {
        [HDR] _EdgeColor ("Rim Edge Color (HDR <= 0.45)", Color) = (0.28, 0.10, 0.018, 1)
        _FillColor ("Dark Silhouette Body", Color) = (0.016, 0.008, 0.006, 1)
        _EdgeWidth ("Soft Edge Core Width", Range(0.01, 0.35)) = 0.09
        _GlowWidth ("Soft Defocus Halo Width", Range(0.05, 0.65)) = 0.36
        _GlowStrength ("Rim Glow Strength", Range(0.0, 2.0)) = 0.42
        _FillAlpha ("Fill Opacity Multiplier", Range(0.0, 1.0)) = 0.92
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode"="UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _EdgeColor;
                float4 _FillColor;
                float _EdgeWidth;
                float _GlowWidth;
                float _GlowStrength;
                float _FillAlpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 posWS : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);
                o.uv = v.uv;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.posWS = posWS;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Soft defocused border & alpha feathering so silhouettes feel optically blurred
                float2 d = min(i.uv, 1.0 - i.uv);
                float minD = min(d.x, d.y);

                // Soft feathered outer edge (simulates lens circle-of-confusion at silhouette rim)
                float edgeFeather = smoothstep(0.0, 0.09, minD);

                // Broad soft warm defocused highlight near edges (no sharp razor lines)
                float softRim = exp(-minD / max(0.04, _EdgeWidth)) * 0.55;
                float wideGlow = exp(-minD / max(0.08, _GlowWidth)) * 0.35;

                float3 viewDir = normalize(GetCameraPositionWS() - i.posWS);
                float fresnel = pow(1.0 - saturate(abs(dot(normalize(i.normalWS), viewDir))), 2.0) * 0.40;

                float3 rgb = _FillColor.rgb + _EdgeColor.rgb * (softRim + wideGlow + fresnel) * _GlowStrength;
                rgb = min(max(rgb, 0.0), 0.58);

                float alpha = saturate(_FillAlpha) * lerp(0.55, 0.96, edgeFeather);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }

            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vertDepth(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half4 fragDepth(Varyings i) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
