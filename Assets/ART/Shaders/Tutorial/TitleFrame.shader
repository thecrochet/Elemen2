// TitleFrame: the neon cell of the title card, like a square of the periodic table:
// a bright line, a thin inner line, corner brackets and ruler ticks. Drawn by math on ONE quad, no texture.
// "Draw" is written by TitleCard: 0 = nothing, 1 = the line has gone all the way around.
Shader "Elemento/Tutorial/TitleFrame"
{
    Properties
    {
        [HDR] _Color ("Line Color (HDR)", Color) = (0.1, 2.4, 3.2, 1)
        _Size ("Quad Size (x, y, world units)", Vector) = (34, 24, 0, 0)
        _Margin ("Space around the Frame (for the glow)", Float) = 2
        _LineWidth ("Line Width", Float) = 0.16
        _InnerGap ("Inner Line Gap", Float) = 0.75
        _GlowWidth ("Glow Width", Float) = 0.5
        _TickStep ("Ruler Tick Step", Float) = 0.8
        _TickLength ("Ruler Tick Length", Float) = 0.35
        _CornerLength ("Corner Bracket Length", Float) = 2.4
        _Fill ("Glass inside (very dark)", Range(0, 0.2)) = 0.02
        _Draw ("Draw", Range(0, 1)) = 1
        _Level ("Brightness", Range(0, 3)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }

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
                float4 _Size;
                float _Margin;
                float _LineWidth;
                float _InnerGap;
                float _GlowWidth;
                float _TickStep;
                float _TickLength;
                float _CornerLength;
                float _Fill;
                float _Draw;
                float _Level;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.p = (IN.uv - 0.5) * _Size.xy;   // world units, 0 = the middle
                return OUT;
            }

            float SdBox(float2 p, float2 b)
            {
                float2 d = abs(p) - b;
                return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
            }

            float Stroke(float d, float width)
            {
                float aa = fwidth(d);
                return 1.0 - smoothstep(width * 0.5 - aa, width * 0.5 + aa, abs(d));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.p;
                float2 b = _Size.xy * 0.5 - _Margin;
                float d = SdBox(p, b);

                // the line starts at the top left corner and goes around both ways
                float2 q = float2(p.x + b.x, b.y - p.y);
                float around = saturate((max(q.x, 0.0) + max(q.y, 0.0)) / (2.0 * (b.x + b.y)));
                float drawn = smoothstep(0.0, 0.03, _Draw * 1.04 - around);

                // 1) the main line and its glow
                float light = Stroke(d, _LineWidth) + exp(-abs(d) / _GlowWidth) * 0.35;

                // 2) a thin line inside, only bright near the corners
                float inner = d + _InnerGap;
                float2 toCorner = b - _InnerGap - abs(p);
                float corner = 1.0 - smoothstep(_CornerLength * 0.9, _CornerLength, max(toCorner.x, toCorner.y));
                light += Stroke(inner, _LineWidth * 0.5) * lerp(0.18, 1.0, corner);

                // 3) the ruler: ticks along the bottom and the right side, every fifth one is longer
                float2 cell = (p + b) / _TickStep;
                float2 index = floor(cell + 0.5);
                float2 toTick = abs(cell - index) * _TickStep;
                float2 tall = _TickLength * lerp(1.0, 1.9, step(abs(fmod(index, 5.0)), 0.5));
                float2 aa = fwidth(p);
                float2 tick = 1.0 - smoothstep(_LineWidth * 0.2 - aa, _LineWidth * 0.2 + aa, toTick);
                float bottom = tick.x * step(-b.y, p.y) * step(p.y, -b.y + tall.x) * step(abs(p.x), b.x - _InnerGap * 1.5);
                float side = tick.y * step(p.x, b.x) * step(b.x - tall.y, p.x) * step(abs(p.y), b.y - _InnerGap * 1.5);
                light += (bottom + side) * 0.6;

                // 4) the glass inside
                light += _Fill * step(d, 0.0) * _Draw;

                // the border of the quad stays black
                float2 toQuad = _Size.xy * 0.5 - abs(p);
                light *= smoothstep(0.0, _Margin * 0.6, min(toQuad.x, toQuad.y));

                light *= drawn * _Level;
                float3 rgb = lerp(_Color.rgb, max(_Color.r, max(_Color.g, _Color.b)).xxx, saturate(light - 0.8) * 0.5);
                return half4(rgb * light, 1);
            }
            ENDHLSL
        }
    }
}
