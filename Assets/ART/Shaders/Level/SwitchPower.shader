// SwitchPower: everything the PowerSwitch and its SwitchBlocks draw. One shader, three pictures (choose with "Picture"):
//
//   Icon    the front of the switch cube. Off = dark cube, open ring. On = the cube fills with gold, closed ring.
//   Face    the front of a block. Ghost = dashed outline and open symbol. Solid = full outline, glow and closed symbol.
//           Waiting = the ghost blinks. Break = the block falls apart in small squares.
//   Line    the circuit line, on a Line Renderer (Texture Mode = Stretch). Dim, and lit between "Tail" and "Head".
//
// White line, gold glow. The brightest wins (BlendOp Max), so two lines on the same path never add up.
// The scripts set everything under "Set by the script". Change the look in the MATERIALS, never here.
Shader "Elemento/Level/SwitchPower"
{
    Properties
    {
        [Enum(Icon, 0, Face, 1, Line, 2)] _Picture ("Picture", Float) = 0

        [Header(Colors)]
        [HDR] _LineColor ("Line Color", Color) = (1.6, 1.55, 1.35, 1)
        [HDR] _GlowColor ("Glow Color", Color) = (1.7, 1.32, 0.42, 1)

        [Header(Look in world units)]
        _LineWidth ("Line Width", Range(0.01, 0.3)) = 0.08
        _GlowWidth ("Glow Width", Range(0.02, 1)) = 0.15
        _GlowLight ("Glow Brightness (on)", Range(0, 2)) = 0.7
        _IdleLight ("Brightness (off or ghost)", Range(0, 1)) = 0.5

        [Header(Icon and symbol)]
        _IconScale ("Symbol Size on the switch (1 = the whole cube)", Range(0.2, 1)) = 0.6
        _IconFill ("Gold inside the switch (on)", Range(0, 1)) = 0.35
        _SymbolRadius ("Ring Radius of the symbol on a block", Range(0.05, 1)) = 0.24
        _BreathSpeed ("Switch Breathing Speed (off)", Range(0, 6)) = 2

        [Header(Ghost)]
        _DashLength ("Dash Length", Range(0.1, 2)) = 0.36
        _BlinkSpeed ("Waiting Blinks Per Second", Range(0, 12)) = 5
        _SquareSize ("Break Square Size", Range(0.1, 1)) = 0.5

        [Header(Set by the script)]
        _On ("On", Range(0, 1)) = 0
        _Flash ("Flash", Range(0, 1)) = 0
        _Waiting ("Waiting", Range(0, 1)) = 0
        _Break ("Break", Range(0, 1)) = 1
        _HalfSize ("Half Size", Vector) = (1.5, 0.5, 0, 0)
        _QuadSize ("Quad Size", Vector) = (2.4, 2.4, 0, 0)
        _Head ("Head", Float) = -10
        _Tail ("Tail", Float) = -10
        _Length ("Length", Float) = 10
        _RibbonWidth ("Ribbon Width", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            BlendOp Max
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _LineColor;
                float4 _GlowColor;
                float4 _HalfSize;
                float4 _QuadSize;
                float _Picture;
                float _LineWidth;
                float _GlowWidth;
                float _GlowLight;
                float _IdleLight;
                float _IconScale;
                float _IconFill;
                float _SymbolRadius;
                float _BreathSpeed;
                float _DashLength;
                float _BlinkSpeed;
                float _SquareSize;
                float _On;
                float _Flash;
                float _Waiting;
                float _Break;
                float _Head;
                float _Tail;
                float _Length;
                float _RibbonWidth;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            //<SHARED>
            float SwitchHash(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            // a line of light at distance d (units), never thinner than a pixel
            float Stroke(float d, float width, float pixel)
            {
                float halfWidth = max(width, pixel) * 0.5;
                return saturate((halfWidth - abs(d)) / pixel + 0.5);
            }

            float Glow(float d, float width)
            {
                return exp(-max(d, 0.0) / max(width, 0.001));
            }

            // distance to the power symbol. radius = the ring, on = how closed the ring is (0 to 1)
            float PowerSymbol(float2 p, float radius, float on)
            {
                float gap = 0.62 * (1.0 - on);                      // half of the opening at the top, in radians
                float angle = abs(atan2(p.x, p.y));                 // 0 = straight up
                float2 tip = float2(sin(gap), cos(gap)) * radius;   // where the ring stops
                float ring = angle > gap ? abs(length(p) - radius) : length(float2(abs(p.x), p.y) - tip);
                float bar = length(float2(p.x, p.y - clamp(p.y, radius * 0.15, radius * 1.25)));
                return min(ring, bar);
            }

            // distance to a rectangle: negative inside, 0 on the border
            float BoxDistance(float2 p, float2 halfSize)
            {
                float2 q = abs(p) - halfSize;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
            }

            // ICON: p = place on the quad, in units. The cube is _HalfSize big.
            float3 DrawIcon(float2 p, float pixel, float time)
            {
                float box = BoxDistance(p, _HalfSize.xy);
                float outline = Stroke(box + _LineWidth * 0.25, _LineWidth * 0.5, pixel);   // thin, like the lines of the blocks
                float radius = min(_HalfSize.x, _HalfSize.y) * _IconScale;
                float symbol = PowerSymbol(p + float2(0.0, radius * 0.1), radius, _On);
                float symbolLine = Stroke(symbol, _LineWidth, pixel);
                float breath = 0.75 + 0.25 * sin(time * _BreathSpeed);
                float inside = step(box, 0.0);
                // no glow under the cube: light over the floor would make it float
                float outside = (1.0 - inside) * step(-_HalfSize.y, p.y);

                float3 off = max(_LineColor.rgb * max(outline * 0.8, symbolLine * breath) * lerp(_IdleLight, 1.0, 0.6),
                                 _GlowColor.rgb * (0.35 * breath * Glow(symbol, _GlowWidth * 0.5)));

                float3 on = max(_LineColor.rgb * max(outline, symbolLine),
                                _GlowColor.rgb * max(inside * _IconFill, max(outside * Glow(box, _GlowWidth), inside * Glow(symbol, _GlowWidth * 0.5)) * _GlowLight));

                float3 col = lerp(off, on, _On);

                // the hit
                col += _LineColor.rgb * _Flash * (outside * Glow(box, _GlowWidth * 1.2) + inside * 0.5);

                // nothing left at the border of the quad, so it never shows a straight cut
                float2 border = _QuadSize.xy * 0.5 - abs(p);
                return col * saturate(min(border.x, border.y) / 0.25);
            }

            // FACE: p = place on the quad, in units. The block is _HalfSize big.
            float3 DrawFace(float2 p, float pixel, float time)
            {
                float box = BoxDistance(p, _HalfSize.xy);
                float outline = Stroke(box + _LineWidth * 0.5, _LineWidth, pixel);
                float symbolSize = min(_SymbolRadius, min(_HalfSize.x, _HalfSize.y) * 0.6);
                float symbol = PowerSymbol(p, symbolSize, _On);
                float symbolLine = Stroke(symbol, _LineWidth * 0.8, pixel);

                // SOLID: full lines, a glow outside
                float outside = box > 0.0 ? Glow(box, _GlowWidth) : 0.35 * Glow(-box, _GlowWidth * 0.5);
                float3 solid = max(_LineColor.rgb * max(outline, symbolLine),
                                   _GlowColor.rgb * max(outside, 0.6 * Glow(symbol, _GlowWidth * 0.4)) * _GlowLight);

                // GHOST: dashes. They run along the nearest side, and start from its middle so both ends look the same
                float2 toSide = _HalfSize.xy - abs(p);
                float along = toSide.x < toSide.y ? p.y : p.x;
                float dash = step(abs(frac(along / _DashLength) - 0.5), 0.28);
                float blink = lerp(1.0, 0.35 + 1.15 * step(0.5, frac(time * _BlinkSpeed)), _Waiting);
                float3 ghostColor = lerp(_GlowColor.rgb, _LineColor.rgb, _Waiting);
                float3 ghost = ghostColor * max(outline * dash, symbolLine * 0.8) * _IdleLight * blink;

                float3 col = lerp(ghost, solid, _On);

                // BREAK: small squares that shrink, not all at the same time
                float2 cell = p / _SquareSize;
                float2 id = floor(cell);
                float2 q = (frac(cell) - 0.5) * _SquareSize;
                float alive = saturate(1.0 - (_Break * 1.6 - SwitchHash(id) * 0.6));
                float square = BoxDistance(q, float2(0.4, 0.4) * _SquareSize * alive);
                float piece = Stroke(square, _LineWidth * 0.6, pixel) + 0.25 * step(square, 0.0);
                float inBlock = step(box, 0.0) * step(0.001, alive) * step(_Break, 0.999);
                col = max(col, _LineColor.rgb * saturate(piece) * inBlock * (0.4 + 0.6 * alive));

                // it just turned solid
                col += _LineColor.rgb * _Flash * (box > 0.0 ? Glow(box, _GlowWidth * 1.5) : 0.45);

                float2 border = _QuadSize.xy * 0.5 - abs(p);
                return col * saturate(min(border.x, border.y) / 0.25);
            }

            // LINE: at = place along the line, y = across it, in units
            float3 DrawLine(float at, float y, float pixel)
            {
                float lit = saturate((_Head - at) * 4.0) * saturate((at - _Tail) * 4.0);
                float spark = exp(-abs(at - _Head) * 1.5) * step(_Head, _Length + 1.0) + exp(-abs(at - _Tail) * 1.5) * 0.5 * step(-1.0, _Tail);

                float core = Stroke(y, _LineWidth, pixel);
                float3 idle = _GlowColor.rgb * core * _IdleLight * 0.55;
                float3 on = max(_LineColor.rgb * core, _GlowColor.rgb * Glow(abs(y), _GlowWidth * 0.6) * _GlowLight * 0.7);

                float3 col = lerp(idle, on, lit);
                col += _LineColor.rgb * spark * Glow(abs(y), _GlowWidth);
                return col * saturate((_RibbonWidth * 0.5 - abs(y)) / (_RibbonWidth * 0.15));
            }
            //</SHARED>

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = (IN.uv - 0.5) * _QuadSize.xy;
                float y = (IN.uv.y - 0.5) * _RibbonWidth;

                // how big one pixel is, in units (read before any "if")
                float quadPixel = max(max(fwidth(p.x), fwidth(p.y)), 0.0005);
                float linePixel = max(fwidth(y), 0.0005);

                float3 col;
                if (_Picture < 0.5) col = DrawIcon(p, quadPixel, _Time.y);
                else if (_Picture < 1.5) col = DrawFace(p, quadPixel, _Time.y);
                else col = DrawLine(IN.uv.x * _Length, y, linePixel);

                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}