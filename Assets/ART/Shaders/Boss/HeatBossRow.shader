// The slabs of OVERHEAT.SYS (HeatWaveShardWall): dark blocks, thin edges, and a front that glows because it kills.
// Used by the 40 rows and, with "Is A Row" = 0, by the flying cubes. Solid. Change the look in the materials M_HeatBoss_Row and M_HeatBoss_Cube.
// The blocks inside a row are only DRAWN: the slab stays one cube, so the size and the kill of the wall do not change.
// The moving values are global and come from the HeatWaveWatchers script.
Shader "Elemento/Boss/HeatBossRow"
{
    Properties
    {
        [HDR] _EdgeColor ("Edge Color (HDR)", Color) = (3.2, 0.3, 0.05, 1)
        [HDR] _FillColor ("Hot Block Color", Color) = (0.30, 0.010, 0.004, 1)
        _EdgeWidth ("Edge Width (world units)", Range(0.005, 0.2)) = 0.045
        _EdgeBright ("Edge Brightness", Range(0, 2)) = 0.22
        _HotAmount ("Hot Blocks (0 none, 1 all)", Range(0, 1)) = 0.28
        _BlockLength ("Block Length (world units)", Range(1, 10)) = 3.2
        [ToggleUI] _IsRow ("Is A Row (off = flying cube)", Float) = 1

        [Header(Front that kills)]
        _FrontGlow ("Front Glow", Range(0, 1)) = 0.08
        _FrontGlowNear ("Extra Glow at the height of the ball", Range(0, 1)) = 0.22
        _FrontLength ("Glow Length (world units)", Range(0.2, 5)) = 1.3

        [Header(Reaction)]
        _NearRange ("Height around the ball that lights up", Range(1, 20)) = 4.5
        _FrenzyHeat ("Extra heat in frenzy", Range(0, 2)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _EdgeColor, _FillColor;
            float _EdgeWidth, _EdgeBright, _HotAmount, _BlockLength, _IsRow;
            float _FrontGlow, _FrontGlowNear, _FrontLength, _NearRange, _FrenzyHeat;
        CBUFFER_END

        // global, from HeatWaveWatchers: x = world height of the ball, y = frenzy 0 to 1, z = size of the boss (1, only the finale changes it), w = 1 when the script runs, 2 in the finale
        float4 _HeatBossState;

        // global, from CeremonyDarkness: the boss goes dark with the arena, like the NeonGrid shaders. In the finale he is lit.
        float _ElementoDark;
        float4 _ElementoDarkWorld;

        struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 onBox      : TEXCOORD0;                  // 0 to 1 across the cube
            nointerpolation float3 normalOS : TEXCOORD1;
            nointerpolation float4 size     : TEXCOORD2;    // xyz = size in world units, w = number of this row
            nointerpolation float2 light    : TEXCOORD3;    // x = near the ball, y = frenzy
        };

        Varyings Vert(Attributes v)
        {
            Varyings o;
            float4x4 m = GetObjectToWorldMatrix();
            float unit = _HeatBossState.w > 0.5 ? max(_HeatBossState.z, 0.0001) : 1.0;
            float3 size = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22)) / unit;

            o.positionCS = TransformObjectToHClip(v.positionOS);
            o.onBox = v.positionOS + 0.5;
            o.normalOS = v.normalOS;
            o.size = float4(size, floor(size.z * 1000.0 + 0.437) * 0.001);   // each row has its own thickness: it is its number (0.437 = no row is near a border, so the number is stable when the boss changes size)
            o.light.x = _HeatBossState.w > 0.5 ? exp(-abs(m._m13 - _HeatBossState.x) / (_NearRange * unit)) : 0.0;
            o.light.y = _HeatBossState.w > 0.5 ? _HeatBossState.y : 0.0;
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            float Hash(float n) { return frac(sin(n * 91.345 + 3.1) * 4745.35); }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 a = abs(i.normalOS);
                float2 t, s;
                float behind = 0.0;   // distance behind the front of the row
                if (a.x > 0.5)      { t = i.onBox.yz * i.size.yz; s = i.size.yz; }
                else if (a.y > 0.5) { t = i.onBox.xz * i.size.xz; s = i.size.xz; behind = s.x - t.x; }
                else                { t = i.onBox.xy * i.size.xy; s = i.size.xy; behind = s.x - t.x; }

                float2 q = max(min(t, s - t), 0.0);
                float d = min(q.x, q.y);
                float id = i.size.w * 17.0;
                float heat = Hash(id + 7.0);

                // the blocks drawn on the row: cuts at uneven places, and some blocks cut again in two
                if (_IsRow > 0.5 && a.x < 0.5)
                {
                    float cell = floor(behind / _BlockLength);
                    float x = behind - cell * _BlockLength;
                    float cutA = cell < 0.5 ? 0.0 : (Hash(cell + id * 13.0) - 0.5) * _BlockLength * 0.56;
                    float cutB = (Hash(cell + 1.0 + id * 13.0) - 0.5) * _BlockLength * 0.56;
                    float toA = cell < 0.5 ? 1000.0 : abs(x - cutA);
                    float toB = abs(x - _BlockLength - cutB);
                    float block = cell - (x < cutA ? 1.0 : 0.0) + (x > _BlockLength + cutB ? 1.0 : 0.0);
                    heat = Hash(block * 3.7 + id * 5.0);

                    if (a.z > 0.5 && Hash(block * 9.1 + id) > 0.55)
                    {
                        d = min(d, abs(t.y - s.y * 0.5));
                        heat = Hash(heat * 7.0 + step(s.y * 0.5, t.y));
                    }
                    d = min(d, min(toA, toB));
                }

                float w = clamp(length(float2(ddx(t.x), ddy(t.x))) + length(float2(ddx(t.y), ddy(t.y))), 0.0001, 0.5) * 0.7;
                float edge = 1.0 - smoothstep(_EdgeWidth, _EdgeWidth + w * 1.4, d);
                float hot = heat > 1.0 - _HotAmount ? heat : heat * 0.12;
                float front = _IsRow > 0.5 ? exp(-behind / _FrontLength) : 0.0;
                float near1 = i.light.x, frenzy = i.light.y;

                float3 color = _EdgeColor.rgb * (edge * (_EdgeBright + 0.22 * near1 + 0.12 * frenzy) + exp(-d * 5.0) * 0.02);
                color += _FillColor.rgb * hot * (0.35 + 0.6 * near1 + _FrenzyHeat * frenzy);
                color += _EdgeColor.rgb * front * (_FrontGlow + _FrontGlowNear * near1 + 0.05 * frenzy);
                if (_ElementoDark > 0.5 && _HeatBossState.w < 1.5) color *= lerp(_ElementoDarkWorld.y, 1.0, _ElementoDarkWorld.x);
                return half4(min(color, 6.0), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Back ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment FragDepth
            half4 FragDepth(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
