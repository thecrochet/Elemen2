// HubCrack: glowing cracks on the big blocks of the Earth landslide. ONE Quad in front of the block (the layout builder adds it).
// Long jagged cracks like split rock. In the dark hub they are only embers; they light up when the ball comes close.
// DestructibleObject sends "_Stage" (0 to 3): more and thicker cracks. The keystone has 3, the other rocks 1.
Shader "Elemento/Hub/HubCrack"
{
    Properties
    {
        [HDR] _Color ("Crack Color (HDR)", Color) = (0.5, 2.4, 0.8, 1)
        _CellSize ("Size Of The Pieces (world units)", Range(0.5, 5)) = 2.6
        _LineWidth ("Crack Width (world units)", Range(0.01, 0.3)) = 0.05
        _GlowWidth ("Glow Width (world units)", Range(0.02, 1)) = 0.22
        _FarLight ("Brightness When The Ball Is Far", Range(0, 1)) = 0.06
        _NearDistance ("The Ball Lights Them From This Distance", Float) = 16
        _Stage ("Stage (set by the script)", Range(0, 3)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _CellSize;
                float _LineWidth;
                float _GlowWidth;
                float _FarLight;
                float _NearDistance;
                float _Stage;
            CBUFFER_END

            // Globals of the dark hub (HubLightDirector). Not set = 0 = full light.
            float _ElementoDark;
            float4 _ElementoDarkHalo;   // xyz = the ball

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 face : TEXCOORD0;     // position on the face, world units
                float3 posWS : TEXCOORD1;
                float2 size : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.posWS);

                float4x4 m = GetObjectToWorldMatrix();
                OUT.size = float2(length(m._m00_m10_m20), length(m._m01_m11_m21));
                OUT.face = IN.uv * OUT.size + floor(frac(m._m03 * 0.137 + m._m23 * 0.291) * 50.0) * _CellSize;   // another pattern per block
                return OUT;
            }

            float2 Hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.xx + q.yz) * q.zy);
            }

            float Wobble(float x) { return abs(frac(x) - 0.5) * 2.0 - 0.5; }

            half4 frag(Varyings IN) : SV_Target
            {
                // jagged: the straight borders are broken twice
                float2 p = IN.face / _CellSize;
                p += 0.10 * float2(Wobble(p.y * 2.3), Wobble(p.x * 2.7 + 0.4)) + 0.04 * float2(Wobble(p.y * 7.1), Wobble(p.x * 6.3));

                // distance to the border between the two nearest pieces
                float2 cell = floor(p);
                float2 f = p - cell;
                float2 nearest = 0;
                float2 nearestCell = 0;
                float best = 8.0;
                for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    float2 g = float2(i, j);
                    float2 r = g + Hash(cell + g) - f;
                    float d = dot(r, r);
                    if (d < best) { best = d; nearest = r; nearestCell = cell + g; }
                }

                float border = 8.0;
                float id = 0.0;
                for (int b = -2; b <= 2; b++)
                for (int a = -2; a <= 2; a++)
                {
                    float2 g = float2(a, b);
                    float2 r = g + Hash(cell + g) - f;
                    float2 apart = r - nearest;
                    if (dot(apart, apart) < 0.0001) continue;

                    float d = dot(0.5 * (nearest + r), normalize(apart));
                    if (d < border)
                    {
                        border = d;
                        id = Hash(nearestCell + cell + g).x;   // the same for both sides of this border
                    }
                }

                float dist = border * _CellSize;
                float shown = step(id, 0.35 + 0.22 * _Stage);
                float width = _LineWidth * (0.6 + 0.4 * _Stage);
                float aa = fwidth(IN.face.x) + fwidth(IN.face.y) + 0.0001;
                float light = (1.0 - smoothstep(width, width + aa, dist)) + exp(-dist / _GlowWidth) * 0.3;
                light *= shown;

                // embers far from the ball, bright near it
                float near = 1.0 - smoothstep(_NearDistance * 0.4, _NearDistance, distance(IN.posWS, _ElementoDarkHalo.xyz));
                light *= _ElementoDark > 0.5 ? lerp(_FarLight, 1.0, near) * (0.4 + 0.2 * _Stage) : 1.0;

                return half4(_Color.rgb * light, 1);
            }
            ENDHLSL
        }
    }
}
