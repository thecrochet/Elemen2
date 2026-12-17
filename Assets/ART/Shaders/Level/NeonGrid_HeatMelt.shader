// NeonGrid HeatMelt: the same Tron look as Elemento/NeonGrid, plus the OVERHEAT.SYS boss melt.
// Change the look in the MATERIAL, never in the code.
//
// THE IDEA (beginner version)
//   HeatWave.cs sends ONE number to every shader of the level: the X of the heat front (_HeatFrontX).
//   Each pixel of each block only asks itself "where am I compared to the front?".
//     - AHEAD of the front   : the block warms up (edges slide from the world color to hot red-orange).
//     - JUST BEHIND the front: the block is cut into small squares (voxels). Each square waits a random
//                              distance, then glows white-hot, shrinks and disappears.
//     - FAR BEHIND the front : nothing is left.
//   No script runs on the blocks. A 20 unit floor melts little by little, the way the wave eats it.
//   When the ball dies the wave goes back, so the blocks come back by themselves (nothing to reset).
//
// USE IT ON: terrain blocks of the boss level. Make a copy of the level material (for example
// M_Level_Fire), change only its Shader to "Elemento/NeonGridHeatMelt", and keep its colors.
// If _HeatActive is 0 (no HeatWave in the scene) the shader looks exactly like NeonGrid.
Shader "Elemento/NeonGridHeatMelt"
{
    Properties
    {
        [Header(Colors)]
        [HDR] _EdgeColor ("Edge Color (HDR)", Color) = (0, 2.2, 2.8, 1)
        [HDR] _FillColor ("Glass Tint (HDR, keep it very dark)", Color) = (0, 0.02, 0.03, 1)
        [HDR] _GridColor ("Grid Color (HDR)", Color) = (0, 0.5, 0.7, 1)

        [Header(Edge glow)]
        _EdgeWidth ("Core Line Width (world units)", Range(0.005, 0.2)) = 0.04
        _CoreWhite ("Core White-Hot Amount", Range(0, 1)) = 0.5
        _GlowWidth ("Soft Glow Width (world units)", Range(0.02, 1.5)) = 0.3
        _GlowStrength ("Soft Glow Strength", Range(0, 3)) = 0.8
        _TopBoost ("Top Face Boost (walkable)", Range(1, 4)) = 1.5

        [Header(Grid)]
        _GridAmount ("Grid Strength", Range(0, 1)) = 0.35
        _GridSize ("Grid Cell Size (world units)", Float) = 1
        _GridWidth ("Grid Line Width (world units)", Range(0.002, 0.1)) = 0.02

        [Header(Depth look)]
        _BackDim ("Back Faces Brightness", Range(0, 1)) = 0.35

        [Header(Pulse for danger)]
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0
        _PulseSpeed ("Pulse Speed", Float) = 6

        [Header(Fade into the void)]
        _FadeStart ("Fade Start Distance", Float) = 60
        _FadeEnd ("Fade End Distance", Float) = 140

        [Header(Heat melt)]
        [HDR] _HeatEdgeColor ("Hot Edge Color (HDR, the reddish tint)", Color) = (3, 0.35, 0.05, 1)
        [HDR] _HeatBurnColor ("Burning Square Color (HDR)", Color) = (4, 1.2, 0.2, 1)
        _HeatWarmDistance ("Warm Up Distance (units ahead of the front)", Range(1, 40)) = 14
        _HeatMeltDepth ("Melt Depth (units behind the front)", Range(1, 30)) = 8
        _HeatBurnBand ("Burn Band (units a square glows and shrinks)", Range(0.2, 8)) = 2
        _HeatVoxelSize ("Square Size (world units)", Range(0.1, 2)) = 0.5

        [Header(Transparency)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination Blend", Float) = 1
        _FillAlpha ("Glass Opacity (Glass blend only)", Range(0, 1)) = 0.08
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull (Off = see the back edges)", Float) = 0

        [Header(Mesh type)]
        [Toggle(_UV_MODE)] _UVMode ("Use mesh UVs instead of cube bounds", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _UV_MODE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _EdgeColor;
                float4 _FillColor;
                float4 _GridColor;
                float _EdgeWidth;
                float _CoreWhite;
                float _GlowWidth;
                float _GlowStrength;
                float _TopBoost;
                float _GridAmount;
                float _GridSize;
                float _GridWidth;
                float _BackDim;
                float _PulseAmount;
                float _PulseSpeed;
                float _FadeStart;
                float _FadeEnd;
                float4 _HeatEdgeColor;
                float4 _HeatBurnColor;
                float _HeatWarmDistance;
                float _HeatMeltDepth;
                float _HeatBurnBand;
                float _HeatVoxelSize;
                float _SrcBlend;
                float _DstBlend;
                float _FillAlpha;
                float _Cull;
                float _UVMode;
            CBUFFER_END

            // Global, set by GridReveal. 1 = grid hidden, 0 = normal.
            float _ElementoGridHide;

            // Globals, set by HeatWave every frame. Never set = 0, so other levels are untouched.
            float _HeatActive;   // 1 while a HeatWave exists in the scene
            float _HeatFrontX;   // world X of the heat front

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posOS      : TEXCOORD0;
                float3 normalOS   : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                float3 scale      : TEXCOORD4;
                float  camDist    : TEXCOORD5;
                float3 posWS      : TEXCOORD6;   // world position (the melt works in world space)
            };

            // A random number between 0 and 1 from two numbers (no sin, so it is stable on every GPU)
            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.posOS = IN.positionOS.xyz;
                OUT.normalOS = IN.normalOS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.posWS = pos.positionWS;

                float4x4 m = GetObjectToWorldMatrix();
                OUT.scale = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));

                OUT.camDist = distance(GetCameraPositionWS(), pos.positionWS);
                return OUT;
            }

            half4 frag(Varyings IN, FRONT_FACE_TYPE isFacing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                // ---------- 1) the normal NeonGrid look ----------
                float2 t;
                float2 size;

                #if defined(_UV_MODE)
                    t = IN.uv;
                    size = float2(1, 1);
                #else
                    float3 q = IN.posOS + 0.5;
                    float3 a = abs(IN.normalOS);

                    if (a.x >= a.y && a.x >= a.z)
                    {
                        t = q.yz * IN.scale.yz;
                        size = IN.scale.yz;
                    }
                    else if (a.y >= a.z)
                    {
                        t = q.xz * IN.scale.xz;
                        size = IN.scale.xz;
                    }
                    else
                    {
                        t = q.xy * IN.scale.xy;
                        size = IN.scale.xy;
                    }
                #endif

                float2 toBorder = min(t, size - t);
                float edgeDist = min(toBorder.x, toBorder.y);

                float edgeAA = fwidth(edgeDist);
                float core = 1.0 - smoothstep(_EdgeWidth - edgeAA, _EdgeWidth + edgeAA, edgeDist);
                float halo = exp(-edgeDist / max(_GlowWidth, 0.001)) * _GlowStrength;

                float cell = max(_GridSize, 0.001);
                float2 gLine = abs(frac(t / cell + 0.5) - 0.5) * cell;
                float2 gAA = fwidth(gLine);
                float2 gMask = 1.0 - smoothstep(_GridWidth - gAA, _GridWidth + gAA, gLine);
                float grid = max(gMask.x, gMask.y);

                float3 nWS = normalize(IN.normalWS);
                float top = step(0.9, nWS.y);
                float boost = lerp(1.0, _TopBoost, top);

                float pulse = 1.0 - _PulseAmount * (0.5 + 0.5 * sin(_Time.y * _PulseSpeed));
                float depthDim = lerp(_BackDim, 1.0, IS_FRONT_VFACE(isFacing, 1.0, 0.0));

                // ---------- 2) the heat ----------
                float active = step(0.5, _HeatActive);

                // WARM UP: 0 far ahead of the front, 1 at the front and everywhere behind it
                float ahead = max(IN.posWS.x - _HeatFrontX, 0.0);
                float warm = 1.0 - saturate(ahead / max(_HeatWarmDistance, 0.5));
                warm = warm * warm * active;

                // MELT: cut the surface into squares ("voxels"). We look from a hair INSIDE the block,
                // so a face that sits exactly on a square border never flickers.
                float vs = max(_HeatVoxelSize, 0.05);
                float3 pw = IN.posWS - nWS * (0.05 * vs);

                float2 plane;                                   // the 2 world axes that run along this face
                if (abs(nWS.y) > 0.5) plane = pw.xz;            // top / bottom faces
                else if (abs(nWS.x) > 0.5) plane = pw.zy;       // left / right faces
                else plane = pw.xy;                             // front / back faces (what the camera sees)

                float2 cellUV = plane / vs;
                float2 cellId = floor(cellUV);
                float2 local = frac(cellUV) - 0.5;
                float cheb = max(abs(local.x), abs(local.y)) * 2.0;     // 0 = middle of the square, 1 = its border

                // every square has its own random number, and it is the same for all the pixels of that square
                float voxelX = floor(pw.x / vs);
                float rnd = Hash12(float2(voxelX, cellId.x * 131.0 + cellId.y));

                // how far behind the front this square is (0 or less = the front has not reached it yet)
                float behind = max(_HeatFrontX - (voxelX + 0.5) * vs, 0.0);

                // each square starts to burn at a random distance behind the front, and is gone one band later
                float band = max(_HeatBurnBand, 0.05);
                float goneAt = band + rnd * _HeatMeltDepth;
                float alive = saturate((goneAt - behind) / band);       // 1 = whole, 0 = gone

                float burn = (1.0 - alive) * active;                    // how much this square is burning
                float rim = saturate(1.0 - (alive - cheb) / 0.3) * burn;   // the border of the shrinking square

                // ---------- 3) mix everything as LIGHT ----------
                float3 edgeCol = lerp(_EdgeColor.rgb, _HeatEdgeColor.rgb, warm);
                float3 gridCol = lerp(_GridColor.rgb, _HeatEdgeColor.rgb * 0.35, warm);
                float3 coreColor = lerp(edgeCol, max(max(edgeCol.r, edgeCol.g), edgeCol.b).xxx, _CoreWhite);

                float3 col = _FillColor.rgb;
                col += gridCol * grid * _GridAmount;
                col += edgeCol * halo * boost;
                col += coreColor * core * boost;
                col *= pulse * depthDim;

                // the burning squares glow on top (white-hot border, orange body)
                col += _HeatBurnColor.rgb * burn * (0.25 + rim * 1.5);

                float fade = saturate((_FadeEnd - IN.camDist) / max(_FadeEnd - _FadeStart, 0.001));
                fade *= fade;
                col *= fade;

                float alpha = saturate(_FillAlpha + core + halo * 0.5 + burn * 0.5) * fade;

                float reveal = 1.0 - _ElementoGridHide;
                col *= reveal;
                alpha *= reveal;

                // the square shrinks toward its middle until nothing is left. Without a HeatWave: never clipped.
                clip(lerp(1.0, alive - cheb + 0.001, active));

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
