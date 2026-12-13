// Ceremony_Arcs: electric arcs jumping between the ball and the portal ring while a power charges.
// On a Quad that faces the camera, with the ball in the middle. Pure light (black = nothing).
// "Charge" is written by CeremonyEffects: 0 = nothing, 1 = full power.
Shader "Elemento/Tutorial/CeremonyArcs"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (3, 2.1, 0.5, 1)
        _Charge ("Charge", Range(0, 1)) = 0.6
        _Inner ("Ball Radius (part of the quad)", Range(0, 0.5)) = 0.12
        _Outer ("Reach (part of the quad)", Range(0.1, 1)) = 0.75
        _BoltWidth ("Arc Width", Range(0.001, 0.05)) = 0.008
        _Jag ("Arc Jaggedness", Range(0, 1)) = 0.35
        _Rate ("New Arcs per Second", Range(1, 40)) = 16
        _PullSpeed ("Energy Rings Speed (toward the ball)", Range(0, 6)) = 1.6
        _PullStrength ("Energy Rings Strength", Range(0, 2)) = 0.25
        _GlowStrength ("Glow around the Ball", Range(0, 2)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" "IgnoreProjector" = "True" }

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
                float _Charge;
                float _Inner;
                float _Outer;
                float _BoltWidth;
                float _Jag;
                float _Rate;
                float _PullSpeed;
                float _PullStrength;
                float _GlowStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.p = IN.uv * 2.0 - 1.0;   // -1 to 1, 0 = the ball
                return OUT;
            }

            float hash(float n) { return frac(sin(n * 127.1 + 3.7) * 43758.5453); }

            // a jagged line: random values joined by straight segments
            float zigzag(float x, float seed)
            {
                float i = floor(x);
                return lerp(hash(i + seed), hash(i + 1.0 + seed), frac(x)) - 0.5;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float r = length(IN.p);
                float angle = atan2(IN.p.y, IN.p.x);
                float light = 0.0;

                // 8 arcs. Each one jumps to a new place many times per second, and more of them are on as the charge rises.
                [unroll]
                for (int i = 0; i < 8; i++)
                {
                    float k = (float)i;
                    float beat = floor(_Time.y * _Rate * (0.7 + 0.6 * hash(k + 50.0)) + k * 0.37);
                    float seed = beat * 13.0 + k * 71.0;
                    float on = step(hash(seed), _Charge * 0.9);

                    float reach = lerp(_Inner, _Outer, (0.35 + 0.65 * hash(seed + 2.0)) * (0.4 + 0.6 * _Charge));
                    float bend = (zigzag(r * 14.0, seed) + 0.5 * zigzag(r * 37.0, seed + 9.0)) * _Jag;
                    float a = angle - hash(seed + 1.0) * 6.2831853 + bend;
                    a = abs(a - 6.2831853 * floor(a / 6.2831853 + 0.5));   // the short way around the circle

                    float away = a * r;                                    // distance to the arc
                    float along = step(_Inner * 0.8, r) * smoothstep(reach, reach * 0.8, r);
                    float arc = exp(-away / _BoltWidth) + 0.15 * exp(-away / (_BoltWidth * 6.0));
                    light += arc * along * on;
                }

                // rings of energy falling into the ball
                float ring = frac(r * 2.5 + _Time.y * _PullSpeed);
                light += pow(ring, 10.0) * smoothstep(1.0, 0.9, ring) * _PullStrength * _Charge * smoothstep(_Outer, _Inner, r);

                // the glow of the ball itself
                light += exp(-max(r - _Inner, 0.0) * 9.0) * _GlowStrength * _Charge * _Charge;

                light *= 1.0 - smoothstep(0.8, 1.0, r);                    // the quad border stays black
                float3 rgb = lerp(_Color.rgb, max(_Color.r, max(_Color.g, _Color.b)).xxx, saturate(light - 0.6) * 0.6);
                return half4(rgb * light, 1);
            }
            ENDHLSL
        }
    }
}
