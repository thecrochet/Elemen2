// PowerCardGrid: the 80s terminal look of the "NEW POWER" card. One shader, three jobs (the "Job" property):
//   0 = BACKGROUND  dark navy screen, cyan grid with small light pulses, frame, corners, + marks, boot-up opening
//   1 = DIAGRAM     shows the Render Texture of the diagram rig as LIGHT added on the card (black = nothing, so no box is visible)
//   2 = GLASS       drawn over everything: scanlines, a slow rolling band, darker corners
// Change the look in the MATERIALS (M_UI_PowerCardGrid, _Diagram, _Glass), never in the code. Any effect can be set to 0.
//
// HOW IT IS DRIVEN (nothing to code)
//   PowerCard sends 3 values every frame: _RectSize, _CardTime, _Boot (0 = screen off, 1 = fully on).
//   The game is frozen while the card is up and Unity's shader clock (_Time) stops with it, so the card sends its own clock.
//   Sizes are in canvas pixels (1 px of a 1080p screen).
//
// NO BLOOM HERE: the card is a Screen Space Overlay canvas, so every glow is drawn by this shader.
Shader "Elemento/UI/PowerCardGrid"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture (the diagram, job 1 only)", 2D) = "white" {}
        [Enum(Background, 0, Diagram, 1, Glass, 2)] _Job ("Job", Float) = 0

        [Header(Background screen)]
        _ScreenColor ("Screen Color", Color) = (0.01, 0.035, 0.07, 1)
        _ScreenAlpha ("Screen Opacity (under 1, bright things of the level show through)", Range(0, 1)) = 1
        _DimAlpha ("Darkness around the card (under 1, the level shows)", Range(0, 1)) = 1
        _FrameSize ("Card Size (px): width, height", Vector) = (1480, 914, 0, 0)

        [Header(Grid)]
        _LineColor ("Line Color", Color) = (0.25, 0.8, 1, 1)
        _MinorCell ("Small Cell (px)", Range(8, 80)) = 20
        _MajorCell ("Big Cell (px)", Range(40, 400)) = 100
        _MinorAlpha ("Small Lines", Range(0, 1)) = 0.022
        _MajorAlpha ("Big Lines", Range(0, 1)) = 0.045
        _OutsideAlpha ("Grid around the card", Range(0, 1)) = 0.01
        _PulseAmount ("Light Pulses on the lines", Range(0, 1)) = 0.35
        _PulseSpeed ("Pulse Speed (px per second)", Float) = 260

        [Header(Frame)]
        _FrameAlpha ("Frame Line", Range(0, 1)) = 0.55
        _InnerAlpha ("Inner Frame Line", Range(0, 1)) = 0.14
        _InnerInset ("Inner Frame Distance (px): sides, top, bottom", Vector) = (28, 16, 40, 0)
        _CornerLength ("Corner Length (px)", Range(0, 200)) = 36
        _CornerWidth ("Corner Width (px)", Range(0.5, 8)) = 3
        _FrameGlow ("Frame Glow", Range(0, 1)) = 0.06
        _MarkGap ("Outside + Marks Distance (px)", Range(0, 60)) = 14

        [Header(Old screen)]
        _ScanSpacing ("Scanline Spacing (px)", Range(2, 12)) = 4
        _ScanStrength ("Scanline Strength", Range(0, 1)) = 0.16
        _BandAmount ("Rolling Band", Range(0, 0.3)) = 0.016
        _BandSpeed ("Rolling Band Speed", Float) = 0.12
        _Flicker ("Flicker (keep it small)", Range(0, 0.2)) = 0.03
        _Vignette ("Darker Corners", Range(0, 1)) = 0.3
        _Curvature ("Screen Curve (grid and scanlines only)", Range(0, 0.05)) = 0.008
        _BootGlitch ("Boot Interference", Range(0, 1)) = 0.6

        [Header(Diagram glow)]
        _DiagramBrightness ("Diagram Brightness", Range(0, 3)) = 1
        _HaloSize ("Phosphor Glow Size (blur level)", Range(0, 5)) = 2
        _HaloAmount ("Phosphor Glow", Range(0, 2)) = 0.6
        _EdgeFade ("Soft Edges (px)", Range(1, 120)) = 8

        [Header(Sent by PowerCard)]
        _RectSize ("Rect Size", Vector) = (1920, 1080, 0, 0)
        _CardTime ("Card Time", Float) = 0
        _Boot ("Boot (0 off, 1 on)", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

        Cull Off
        ZWrite Off
        ZTest Always
        // premultiplied: alpha hides what is behind, colour is added. Alpha 0 = pure light (the diagram)
        Blend One OneMinusSrcAlpha

        Pass
        {
            Name "PowerCardGrid"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _MainTex_TexelSize;
                float _Job;
                float4 _ScreenColor;
                float _ScreenAlpha;
                float _DimAlpha;
                float4 _FrameSize;
                float4 _LineColor;
                float _MinorCell;
                float _MajorCell;
                float _MinorAlpha;
                float _MajorAlpha;
                float _OutsideAlpha;
                float _PulseAmount;
                float _PulseSpeed;
                float _FrameAlpha;
                float _InnerAlpha;
                float4 _InnerInset;
                float _CornerLength;
                float _CornerWidth;
                float _FrameGlow;
                float _MarkGap;
                float _ScanSpacing;
                float _ScanStrength;
                float _BandAmount;
                float _BandSpeed;
                float _Flicker;
                float _Vignette;
                float _Curvature;
                float _BootGlitch;
                float _DiagramBrightness;
                float _HaloSize;
                float _HaloAmount;
                float _EdgeFade;
                float4 _RectSize;
                float _CardTime;
                float _Boot;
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

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                return OUT;
            }

            // A random number between 0 and 1 from two numbers (no sin, stable on every GPU)
            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            // 1 inside a thin line of half width w at distance d, with a soft (anti-aliased) border
            float LineMask(float d, float w, float px)
            {
                return 1.0 - smoothstep(w - px * 0.5, w + px * 0.5, d);
            }

            // thin lines every "cell" pixels, both ways
            float Grid(float2 q, float cell, float px)
            {
                float2 d = abs(frac(q / cell + 0.5) - 0.5) * cell;
                return LineMask(min(d.x, d.y), 0.5 * max(px, 1.0), px);
            }

            // how much the picture is torn sideways while the screen starts (canvas px)
            float Tear(float y)
            {
                float strip = step(0.72, Hash12(float2(floor(y / 22.0) + 91.0, floor(_CardTime * 18.0))));
                float push = Hash12(float2(floor(y / 6.0) + 37.0, floor(_CardTime * 24.0))) - 0.5;
                return strip * push * 90.0 * _BootGlitch * (1.0 - smoothstep(0.35, 1.0, _Boot));
            }

            // ---------------------------------------------------------- 0: BACKGROUND
            half4 Background(float2 uv)
            {
                float2 p = (uv - 0.5) * max(_RectSize.xy, 1.0);     // canvas px from the centre, y up
                float px = max(fwidth(p.y), 0.001);                 // one screen pixel, in canvas px
                p.x += Tear(p.y);

                float2 full = _FrameSize.xy * 0.5;
                float open = smoothstep(0.0, 0.3, _Boot);
                open = 1.0 - (1.0 - open) * (1.0 - open);
                float2 h = float2(full.x, max(full.y * open, 1.5)); // starts as a thin bright line, like an old TV

                float2 n = p / full;
                float2 q = p * (1.0 + _Curvature * n.yx * n.yx);

                float2 d2 = abs(p) - h;
                float sd = max(d2.x, d2.y);                          // under 0 = inside the card
                float inside = 1.0 - smoothstep(-px, px, sd);

                // the grid draws itself from the centre to the edges
                float front = saturate((_Boot - 0.2) / 0.6) * 1.5;
                float away = length(n) / 1.42;
                float drawn = saturate((front - away) * 5.0);
                float edge = drawn * (1.0 - drawn) * 4.0;

                float minor = Grid(q, _MinorCell, px) * _MinorAlpha;
                float major = Grid(q, _MajorCell, px) * _MajorAlpha;

                // small lights that run along some of the big lines
                float2 cell = q / _MajorCell + 0.5;
                float2 off = abs(frac(cell) - 0.5) * _MajorCell;
                float2 id = floor(cell);
                float2 rnd = float2(Hash12(float2(id.y + 50.0, 3.0)), Hash12(float2(id.x + 50.0, 11.0)));
                float2 run = frac((q + full) / (full * 4.0) - _CardTime * _PulseSpeed / (full * 4.0) * (0.6 + rnd) - rnd * 7.0);
                float2 tail = pow(1.0 - run, 24.0) * float2(LineMask(off.y, 0.8, px), LineMask(off.x, 0.8, px)) * step(0.45, rnd);
                float pulse = (tail.x + tail.y) * _PulseAmount;

                float light = (minor + major) * (drawn + edge * 2.5) + pulse * drawn;

                // frame, glow, corners
                float frame = LineMask(abs(sd), 0.75, px) * _FrameAlpha;
                frame += exp(-abs(sd) / 9.0) * _FrameGlow;
                float nearCorner = step(-_CornerLength, d2.x) * step(-_CornerLength, d2.y);
                frame = max(frame, LineMask(abs(sd + _CornerWidth * 0.5), _CornerWidth * 0.5, px) * nearCorner);

                // inner frame: its own distance on the sides, top and bottom
                float2 inner = float2(abs(p.x) - (h.x - _InnerInset.x),
                                      p.y > 0.0 ? p.y - (h.y - _InnerInset.y) : -p.y - (h.y - _InnerInset.z));
                float sdInner = max(inner.x, inner.y);
                float innerCorner = step(-16.0, inner.x) * step(-16.0, inner.y);
                float innerLine = LineMask(abs(sdInner), 0.6, px) * (_InnerAlpha + innerCorner * 0.5);
                // small ticks on the inner frame
                float2 tick = abs(frac(p / 200.0) - 0.5) * 200.0;
                innerLine = max(innerLine, LineMask(tick.x, 0.6, px) * step(abs(inner.y + 3.0), 3.0) * step(inner.x, 0.0) * 0.45);
                innerLine = max(innerLine, LineMask(tick.y, 0.6, px) * step(abs(inner.x + 3.0), 3.0) * step(inner.y, 0.0) * 0.45);

                // + marks outside the four corners
                float2 m = abs(abs(p) - (h + _MarkGap));
                float plus = max(LineMask(m.x, 0.6, px) * step(m.y, 10.0), LineMask(m.y, 0.6, px) * step(m.x, 10.0)) * 0.6;

                // old screen: rolling band, flicker, static while it starts
                float band = frac(q.y / (full.y * 2.0) + _CardTime * _BandSpeed) - 0.5;
                band = exp(-band * band * 180.0) * _BandAmount;
                float flicker = 1.0 - _Flicker * Hash12(float2(floor(_CardTime * 14.0), 5.0));
                float noise = Hash12(floor(p / 3.0) + 700.0 + floor(_CardTime * 30.0) * 17.0);
                noise = noise * noise * noise * (1.0 - smoothstep(0.1, 0.8, _Boot)) * _BootGlitch * 0.5;
                float flash = (1.0 - smoothstep(0.0, 0.35, _Boot)) * exp(-abs(p.y) / 10.0);

                float3 screen = _ScreenColor.rgb * (1.0 - _Vignette * saturate(dot(n, n) * 0.5));
                float3 rgb = screen * _ScreenAlpha;
                rgb += _LineColor.rgb * (light + innerLine * drawn + band + noise + flash);
                rgb *= inside * flicker;

                float outside = Grid(q, _MajorCell, px) * _OutsideAlpha * drawn * (1.0 - inside);
                rgb += _LineColor.rgb * (frame + plus * drawn + outside) * flicker;

                return half4(rgb, lerp(_DimAlpha * saturate(_Boot * 4.0), _ScreenAlpha, inside));
            }

            // ---------------------------------------------------------- 1: DIAGRAM
            half4 Diagram(float2 uv)
            {
                float2 size = max(_RectSize.xy, 1.0);
                float2 canvas = uv * size;
                float2 at = uv + float2(Tear(canvas.y) / size.x, 0.0);

                float3 rgb = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, at).rgb;

                // phosphor: the light spreads a little around every line. The Render Texture has smaller, blurred copies
                // of itself (mip maps): reading two of them gives a smooth glow for almost nothing
                float3 halo = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, at, _HaloSize).rgb;
                halo += SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, at, _HaloSize + 1.5).rgb;
                rgb = (rgb + halo * 0.5 * _HaloAmount) * _DiagramBrightness;

                // very bright light turns white instead of clipping to a flat colour
                float top = max(rgb.r, max(rgb.g, rgb.b));
                if (top > 1.0) rgb = lerp(rgb / top, 1.0, saturate((top - 1.0) * 0.1));

                // soft edges, so the picture never ends on a hard line
                float2 border = min(canvas, size - canvas);
                rgb *= smoothstep(0.0, _EdgeFade, min(border.x, border.y));

                // boot: a scanner line reveals the drawing from top to bottom
                float line01 = 1.0 - saturate((_Boot - 0.3) / 0.7) * 1.05;
                rgb *= smoothstep(line01 - 0.01, line01 + 0.02, uv.y);
                float scanner = exp(-abs(uv.y - line01) * size.y / 4.0) * step(0.3, _Boot) * (1.0 - step(1.0, _Boot));
                rgb += _LineColor.rgb * scanner * 0.5 * smoothstep(0.0, 60.0, border.x);

                rgb *= 1.0 - _Flicker * Hash12(float2(floor(_CardTime * 14.0), 5.0));
                return half4(rgb, 0.0);
            }

            // ---------------------------------------------------------- 2: GLASS
            half4 Glass(float2 uv)
            {
                float2 size = max(_RectSize.xy, 1.0);
                float2 p = (uv - 0.5) * size;
                float px = max(fwidth(p.y), 0.001);
                float2 n = p / (size * 0.5);
                float2 q = p * (1.0 + _Curvature * n.yx * n.yx);

                // scanlines fade out when they get too thin for the real screen (they would shimmer)
                float scan = 0.5 + 0.5 * cos(q.y * 6.28318 / _ScanSpacing);
                float dark = scan * _ScanStrength * saturate(_ScanSpacing / px - 1.6);
                dark = saturate(dark + _Vignette * 0.35 * saturate(dot(n, n) - 0.9));

                float band = frac(q.y / size.y + _CardTime * _BandSpeed) - 0.5;
                band = exp(-band * band * 180.0) * _BandAmount * 0.5;

                float on = smoothstep(0.1, 0.3, _Boot);
                return half4(_LineColor.rgb * band * on, dark * on);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 col;
                if (_Job < 0.5) col = Background(IN.uv);
                else if (_Job < 1.5) col = Diagram(IN.uv);
                else col = Glass(IN.uv);

                // the CanvasGroup alpha (and the Image colour) reach the shader through the vertex colour
                col.rgb = max(col.rgb, 0.0) * IN.color.rgb * IN.color.a;
                col.a = saturate(col.a * IN.color.a);
                return col;
            }
            ENDHLSL
        }
    }
}
