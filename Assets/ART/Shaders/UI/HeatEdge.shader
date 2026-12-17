// HeatEdge: the orange warning on the LEFT edge of the screen when OVERHEAT.SYS is close.
// It speaks the same language as the boss: a soft glow plus a field of little squares (hollow and filled)
// that light up and flicker, more of them and further into the screen as the wave gets closer.
//
// HOW IT IS DRIVEN (nothing to code)
//   HeatWave already fades the CanvasGroup called "EdgeGlow" from 0 (far) to 1 (right behind you).
//   The group's alpha reaches this shader through the vertex colour alpha, and the shader uses it as the HEAT:
//     heat 0  = nothing        heat 0.5 = a glow and some squares near the edge
//     heat 1  = a wide glow and many squares, far into the screen
//
// SETUP: put this shader on a material, put the material on the Image inside "EdgeGlow".
// The Image must have NO sprite, Color white with alpha 1, Raycast Target off.
Shader "Elemento/UI/HeatEdge"
{
    Properties
    {
        [Header(Colors)]
        [HDR] _GlowColor ("Glow Color", Color) = (1, 0.3, 0.04, 1)
        [HDR] _SquareColor ("Square Color", Color) = (1, 0.55, 0.12, 1)

        [Header(Glow)]
        _Falloff ("Glow Width (bigger = thinner)", Range(1, 14)) = 4
        _GlowAmount ("Glow Strength", Range(0, 2)) = 0.7

        [Header(Squares)]
        _Cells ("Squares (across, down)", Vector) = (10, 28, 0, 0)
        _SquareAmount ("Square Strength", Range(0, 2)) = 1.2
        _SquareLine ("Hollow Square Line Width", Range(0.05, 0.5)) = 0.16
        _Reach ("Square Reach (how far into the screen)", Range(0.1, 1)) = 0.9
        _Flicker ("Flicker", Range(0, 1)) = 0.35
        _Drift ("Drift Speed (squares rise)", Float) = 0.12
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha One

        Pass
        {
            Name "HeatEdge"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _GlowColor;
                float4 _SquareColor;
                float _Falloff;
                float _GlowAmount;
                float4 _Cells;
                float _SquareAmount;
                float _SquareLine;
                float _Reach;
                float _Flicker;
                float _Drift;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            // A random number between 0 and 1 from two numbers (no sin, stable on every GPU)
            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // the heat: 0 far away, 1 right behind you (the CanvasGroup alpha of EdgeGlow)
                float heat = saturate(IN.color.a);

                float u = IN.uv.x;   // 0 at the screen edge, 1 at the far side of the image
                float v = IN.uv.y;

                // ---- the soft glow, wider and stronger when hot ----
                float pulse = 0.88 + 0.12 * sin(_Time.y * (3.0 + 9.0 * heat));
                // the glow fades smoothly to exactly 0 at the far side of the image, so there is no visible edge
                float power = max(_Falloff * 0.5 * lerp(1.4, 0.6, heat), 1.5);
                float glow = pow(saturate(1.0 - u), power) * sqrt(heat) * _GlowAmount * pulse;

                // ---- the squares ----
                float2 g = float2(u * _Cells.x, (v + _Time.y * _Drift) * _Cells.y);
                float2 id = floor(g);
                float2 f = frac(g) - 0.5;

                float h = Hash12(id);
                float h2 = Hash12(id + 17.0);

                // each square lights up when the heat beats its own random number. Near the edge almost all do.
                float chance = heat * saturate(1.0 - u / max(_Reach, 0.01));
                float on = step(h, chance);

                // squares shrink the further they are from the edge
                float size = lerp(0.9, 0.35, saturate(u / max(_Reach, 0.01)));
                float cheb = max(abs(f.x), abs(f.y)) * 2.0;
                float inside = step(cheb, size);
                float hollow = inside - step(cheb, size - _SquareLine);

                // some squares are filled, most are outlines
                float filled = step(0.72, h2);
                float shape = lerp(hollow, inside, filled);

                float flicker = 1.0 - _Flicker * (0.5 + 0.5 * sin(_Time.y * 10.0 + h * 40.0));
                float squares = on * shape * flicker * _SquareAmount;

                // ---- mix as LIGHT ----
                float sq = saturate(squares);
                float a = saturate(glow + squares);
                float3 col = lerp(_GlowColor.rgb, _SquareColor.rgb, sq);

                // a tiny noise, so a faint glow does not show grey stripes (banding)
                // (only where there is light: a dither on the empty part would draw the rectangle)
                a = saturate(a + (Hash12(IN.positionCS.xy + _Time.y) - 0.5) / 96.0 * saturate(a * 40.0));

                return half4(col, a);
            }
            ENDHLSL
        }
    }
}