// Elemento/Props/NodeFlare: camera-facing 4-point star flare with glowing core dot and slow shader blink.
// Hand-written HLSL for URP, SRP Batcher friendly, zero C# per-frame cost.
Shader "Elemento/Props/NodeFlare"
{
    Properties
    {
        [HDR] _Color ("Flare Color (HDR < 1.15)", Color) = (0.85, 0.45, 0.15, 1)
        [HDR] _CoreColor ("Core Dot Color (HDR <= 1.4)", Color) = (1.35, 1.25, 1.15, 1)
        _CoreRadius ("Core Radius", Range(0.02, 0.25)) = 0.07
        _StarSharpness ("Star Sharpness", Range(4, 48)) = 22
        _StarLength ("Star Length", Range(0.2, 1.0)) = 0.85
        _BlinkSpeed ("Blink Speed", Float) = 1.2
        _BlinkMin ("Blink Min Brightness", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "DisableBatching"="True" }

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
                float4 _CoreColor;
                float _CoreRadius;
                float _StarSharpness;
                float _StarLength;
                float _BlinkSpeed;
                float _BlinkMin;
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
                float phase : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;

                // Extract object center and scale from object-to-world matrix for view-aligned billboarding
                float3 worldCenter = float3(UNITY_MATRIX_M[0].w, UNITY_MATRIX_M[1].w, UNITY_MATRIX_M[2].w);
                float scaleX = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                float scaleY = length(float3(UNITY_MATRIX_M[0].y, UNITY_MATRIX_M[1].y, UNITY_MATRIX_M[2].y));

                float3 viewCenter = TransformWorldToView(worldCenter);
                float3 viewPos = viewCenter + float3(v.positionOS.x * scaleX, v.positionOS.y * scaleY, 0.0);
                o.positionCS = TransformWViewToHClip(viewPos);
                o.uv = v.uv;
                o.phase = worldCenter.x * 0.37 + worldCenter.y * 0.23 + worldCenter.z * 0.13;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float dist = sqrt(dot(p, p) + 1e-6);

                // Smooth circular fade to 0 at quad edge
                float edgeFade = saturate(1.0 - smoothstep(0.65, 1.0, dist));

                // 4-point star cross arms along X and Y
                float ax = abs(p.x);
                float ay = abs(p.y);
                float sharp = max(_StarSharpness, 0.001);
                float starLen = max(0.05, _StarLength);
                float armH = exp(-ay * sharp) * saturate(1.0 - ax / starLen);
                float armV = exp(-ax * sharp) * saturate(1.0 - ay / starLen);
                float star = saturate(armH + armV) * edgeFade;

                // Soft halo + crisp core dot
                float halo = exp(-dist * 5.0) * 0.45 * edgeFade;
                float coreRad = max(_CoreRadius, 0.005);
                float core = 1.0 - smoothstep(coreRad * 0.4, coreRad, dist);

                // Slow deterministic blink per world position
                float blink = lerp(saturate(_BlinkMin), 1.0, 0.5 + 0.5 * sin(_Time.y * _BlinkSpeed + i.phase));

                float3 rgb = max(_Color.rgb, 0.0) * (star + halo) + max(_CoreColor.rgb, 0.0) * core;
                rgb = min(rgb * blink, 0.8);

                float alpha = saturate(star + halo + core) * saturate(_Color.a) * blink;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
