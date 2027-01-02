// SecretHole: the black hole where a secret level starts. Same pixels as the blocks (1/16 of a world unit), violet in every theme.
// A black disc, a ring of 2 pixels (darker on one side), and broken thin circles that turn slowly and fall toward it.
// Use it on a quad without collider, behind the play plane. The middle of the quad = the middle of the hole.
Shader "Elemento/SecretHole"
{
    Properties
    {
        _Size ("Width of the hole (world units)", Range(0.5, 12)) = 4.3
        _Turn ("Speed of the circles", Range(0, 1)) = 0.12
        _Fall ("How fast they fall toward the hole", Range(0, 1)) = 0.08
        _Circles ("Broken circles", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "SecretHole"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Size;
                float _Turn;
                float _Fall;
                float _Circles;
            CBUFFER_END

            #define PIXELS 16.0

            float4 _SecretColors[12];   // 8 = pale violet, 9 = violet, 10 = circles near the hole, 11 = circles far from it

            float Hash(float a, float b) { return frac(sin(a * 12.9898 + b * 78.233) * 43758.5453); }

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 world      : TEXCOORD0;
                nointerpolation float2 middle : TEXCOORD1;   // in pixels
            };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings OUT;
                float3 world = TransformObjectToWorld(positionOS.xyz);
                float4x4 m = GetObjectToWorldMatrix();
                OUT.positionCS = TransformWorldToHClip(world);
                OUT.world = world.xy;
                OUT.middle = floor(float2(m._m03, m._m13) * PIXELS + 0.5);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 d = floor(IN.world * PIXELS + 0.001) + 0.5 - IN.middle;
                float r = length(d);
                float radius = _Size * 0.5 * PIXELS;

                float3 color = 0.0;
                bool seen = r < radius;

                if (abs(r - radius) < 1.2)
                {
                    seen = true;
                    color = (d.x - d.y > radius * 0.5) ? _SecretColors[9].rgb : _SecretColors[8].rgb;
                }
                else if (r > radius)
                {
                    float angle = atan2(d.y, d.x);
                    float fall = _Time.y * _Fall;
                    float part = frac(fall);
                    for (int k = 1; k <= 6; k++)
                    {
                        float step6 = (float)k - part;                     // this circle now, between two places
                        float name = (float)k + floor(fall);               // it keeps its own holes while it falls
                        float place = radius + 3.0 + step6 * step6 * 1.2;
                        // whole dashes around the circle (75 = about 12 per radian), so there is no seam
                        float turn = angle / 6.2831853 + _Time.y * _Turn / (step6 + 1.0);
                        float dash = floor(frac(turn) * 75.0);
                        if (abs(r - place) < 0.55 && Hash(dash, name) > 0.25 + step6 * 0.1 + (1.0 - _Circles))
                        {
                            seen = true;
                            color = step6 < 2.5 ? _SecretColors[10].rgb : _SecretColors[11].rgb;
                        }
                    }
                }
                clip(seen ? 1.0 : -1.0);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
