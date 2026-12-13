// Ceremony_Shockwave: the burst of light + the ring that runs out when the ball breaks free.
// On a big Quad that faces the camera. "Progress" is written by CeremonyEffects: 0 = start, 1 = gone.
Shader "Elemento/Tutorial/CeremonyShockwave"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (3, 2.1, 0.5, 1)
        _Progress ("Progress", Range(0, 1)) = 0.3
        _RingWidth ("Ring Width", Range(0.005, 0.3)) = 0.06
        _RingStrength ("Ring Strength", Range(0, 4)) = 1.6
        _BurstStrength ("Burst Strength", Range(0, 6)) = 2.5
        _Rays ("Rays", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }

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
                float _Progress;
                float _RingWidth;
                float _RingStrength;
                float _BurstStrength;
                float _Rays;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.p = IN.uv * 2.0 - 1.0;
                return OUT;
            }

            float hash(float n) { return frac(sin(n * 127.1 + 3.7) * 43758.5453); }

            half4 frag(Varyings IN) : SV_Target
            {
                float r = length(IN.p);
                float angle = atan2(IN.p.y, IN.p.x) / 6.2831853 + 0.5;     // 0 to 1 around the circle
                float left = 1.0 - _Progress;

                // the ring: fast at first, then slower, thinner and weaker. Sharp outside, a soft tail inside.
                float radius = 1.0 - left * left * left;
                float width = _RingWidth * (0.25 + left);
                float d = r - radius;
                float ring = d > 0.0 ? exp(-d / (width * 0.15)) : exp(d / width);
                ring *= _RingStrength * left * left;

                // the burst in the middle, with uneven rays
                float x = angle * 36.0;
                float ray = lerp(hash(floor(x)), hash(fmod(floor(x) + 1.0, 36.0)), smoothstep(0.0, 1.0, frac(x)));
                float size = 0.05 + 0.2 * radius;
                float burst = exp(-r / (size * lerp(1.0, 0.3 + 1.4 * ray, _Rays))) * _BurstStrength * left * left * left * left;

                float light = (ring + burst) * (1.0 - smoothstep(0.85, 1.0, r));
                float3 rgb = lerp(_Color.rgb, max(_Color.r, max(_Color.g, _Color.b)).xxx, saturate(light * 0.5) * 0.7);
                return half4(rgb * light, 1);
            }
            ENDHLSL
        }
    }
}
