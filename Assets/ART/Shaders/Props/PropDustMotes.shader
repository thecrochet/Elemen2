// Elemento/Props/DustMotes: pure-shader floating atmospheric dust specks on a quad.
// Zero particles, zero C# per-frame work, SRP Batcher friendly. Tiny, dim, never obscures the route.
Shader "Elemento/Props/DustMotes"
{
    Properties
    {
        [HDR] _Color ("Mote Color (HDR <= 0.7)", Color) = (0.72, 0.36, 0.08, 1)
        [HDR] _AccentColor ("Warm Accent Spec (HDR <= 0.85)", Color) = (0.95, 0.65, 0.25, 1)
        _Opacity ("Overall Opacity", Range(0.0, 1.0)) = 0.55
        _GridScale ("Cell Size (world units)", Range(1.5, 18.0)) = 5.5
        _Density ("Mote Spawn Fraction", Range(0.05, 0.85)) = 0.32
        _MoteSize ("Mote Radius (cell fraction)", Range(0.01, 0.14)) = 0.045
        _DriftSpeed ("Drift Speed", Range(0.0, 2.0)) = 0.28
        _DriftDir ("Drift Direction (XY)", Vector) = (0.18, 0.32, 0, 0)
        _TwinkleSpeed ("Twinkle Speed", Range(0.0, 4.0)) = 1.15
        _LayerSeed ("Depth Layer Seed Offset", Float) = 0.0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+5" "RenderPipeline"="UniversalPipeline" }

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
                float4 _AccentColor;
                float _Opacity;
                float _GridScale;
                float _Density;
                float _MoteSize;
                float _DriftSpeed;
                float4 _DriftDir;
                float _TwinkleSpeed;
                float _LayerSeed;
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
                float3 posWS : TEXCOORD1;
            };

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float EvalMoteLayer(float2 worldXY, float scale, float seedOffset, float speedMult, out float accentMix)
            {
                float t = _Time.y * _DriftSpeed * speedMult;
                float2 p = (worldXY - _DriftDir.xy * t * scale) / max(0.5, scale);
                float2 cell = floor(p);
                float2 local = frac(p);

                float2 h = Hash22(cell + seedOffset);
                float h3 = frac(h.x * 31.7 + h.y * 17.3);

                accentMix = step(0.72, h3);
                if (h3 > _Density)
                    return 0.0;

                // Gentle sinusoidal wander inside cell (kept away from cell edges so no clipping)
                float2 center = 0.22 + 0.56 * h;
                center.x += sin(_Time.y * (0.45 + h.y * 0.5) + h.x * 62.83) * 0.12;
                center.y += cos(_Time.y * (0.35 + h.x * 0.5) + h.y * 62.83) * 0.12;

                float dist = length(local - center);
                float sizeVar = _MoteSize * lerp(0.55, 1.35, h.x);
                float core = 1.0 - smoothstep(sizeVar * 0.2, sizeVar, dist);
                float halo = exp(-dist / max(0.008, sizeVar * 1.4)) * 0.35;

                float twinkle = 0.35 + 0.65 * (0.5 + 0.5 * sin(_Time.y * _TwinkleSpeed * (0.6 + h.y) + h3 * 62.83));
                return saturate(core + halo) * twinkle;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);
                o.uv = v.uv;
                o.posWS = posWS;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Soft border fade so quad boundaries are completely invisible
                float edgeX = smoothstep(0.0, 0.12, i.uv.x) * smoothstep(1.0, 0.88, i.uv.x);
                float edgeY = smoothstep(0.0, 0.12, i.uv.y) * smoothstep(1.0, 0.88, i.uv.y);
                float borderFade = edgeX * edgeY;

                float acc1, acc2;
                float m1 = EvalMoteLayer(i.posWS.xy, _GridScale, _LayerSeed + 11.3, 1.0, acc1);
                float m2 = EvalMoteLayer(i.posWS.xy, _GridScale * 1.71, _LayerSeed + 57.9, 0.65, acc2) * 0.7;

                float3 c1 = lerp(_Color.rgb, _AccentColor.rgb, acc1) * m1;
                float3 c2 = lerp(_Color.rgb, _AccentColor.rgb, acc2) * m2;

                float3 rgb = (c1 + c2) * _Opacity * borderFade;
                rgb = min(max(rgb, 0.0), 0.72);
                float alpha = saturate((m1 + m2) * _Opacity * borderFade);

                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
