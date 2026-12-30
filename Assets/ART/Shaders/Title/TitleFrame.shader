// TitleFrame: the EKA-87 title frame, drawn by ONE full-screen UI Image (Screen Space Overlay canvas, no post effects).
//   - the double neon frame (outer + inner rectangle), its lines overshoot every corner a little (drafting look)
//   - blueprint crosshairs (centre axes) that run past the frame, small glow dots where they cross it
//   - ruler ticks: top and bottom rails (75% of the width), left and right only in the middle third
//   - outside the frame: charcoal with a vignette, a little paper noise and a faint cyan spill
//   - inside the frame: an optional dark veil from the top (the floor at the bottom stays visible)
//   - the look of the menu slates (EKA-87 since M1): inner frame and dots off, bright corners, a faint grid inside
// The GEOMETRY of the frame lives in this material (centre, half size, inset, in SCREEN HEIGHTS): TitleReveal reads the
// same numbers to land its traced lines exactly on these lines. Change them here, both scenes follow.
// The animated values (_Draw, _Detail, _Background, _InsideDim, _Pass, _Alpha, _Black) are set by TitleFrame.cs on its
// own copy of the material. _RectSize is set by the script too (size of the Image, canvas units).
Shader "Elemento/Title/TitleFrame"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite (unused, the UI needs it)", 2D) = "white" {}
        [Header(Frame geometry in screen heights)]
        _Center ("Centre (x, y)", Vector) = (0, 0, 0, 0)
        _HalfSize ("Half size of the outer frame (x, y)", Vector) = (0.64, 0.36, 0, 0)
        _Inset ("Inner frame inset", Float) = 0.022
        _Overshoot ("Corner overshoot", Float) = 0.014
        _AxisExtend ("Crosshair runs past the frame by", Float) = 0.07
        _TickStep ("Ruler tick step", Float) = 0.0085
        _TickLength ("Ruler minor tick length", Float) = 0.008

        [Header(Lines in canvas units  1 unit is 1 px at 1080p)]
        _LineWidth ("Line width", Float) = 2
        _Glow ("Glow reach", Float) = 14
        _GlowStrength ("Glow strength", Range(0, 2)) = 0.2
        _LineColor ("Neon colour", Color) = (0, 0.898, 1, 1)
        _CoreColor ("Hot core colour", Color) = (0.91, 1, 1, 1)
        _AxisAlpha ("Crosshair strength", Range(0, 1)) = 0.22
        _TickAlpha ("Ticks strength", Range(0, 1)) = 0.55
        _InnerAlpha ("Inner frame strength, 0 is one line only", Range(0, 1)) = 1
        _DotAlpha ("Glow dots strength", Range(0, 1)) = 1
        _DetailAlpha ("Inner details strength, crosshairs ticks dots overshoot (TitleFrame.cs)", Range(0, 1)) = 1

        [Header(Bright corners and grid  canvas units)]
        _CornerColor ("Corner colour", Color) = (0.25, 0.8, 1, 1)
        _CornerLength ("Corner length (0 = none)", Float) = 0
        _CornerWidth ("Corner width", Float) = 3
        _GridColor ("Grid colour", Color) = (0.25, 0.8, 1, 1)
        _GridCell ("Grid cell (every 5th line is stronger)", Float) = 20
        _GridAlpha ("Grid strength (0 = none)", Range(0, 0.2)) = 0

        [Header(Background)]
        _BgCenter ("Charcoal, centre", Color) = (0.125, 0.141, 0.145, 1)
        _BgEdge ("Charcoal, edges", Color) = (0.063, 0.075, 0.078, 1)
        _Noise ("Paper noise (soft light)", Range(0, 1)) = 0.18
        _Spill ("Cyan spill around the frame", Range(0, 1)) = 0.025
        _SpillReach ("Spill reach (screen heights)", Float) = 0.12
        _DimFrom ("Inside veil starts (0 = frame bottom, 1 = top)", Range(0, 1)) = 0.18
        _DimTo ("Inside veil is full at", Range(0, 1)) = 0.5

        [Header(Animated by TitleFrame.cs)]
        _Draw ("Frame lines drawn (0..1)", Range(0, 1)) = 1
        _Detail ("Crosshairs, ticks, overshoot (0..1)", Range(0, 1)) = 1
        _Background ("Charcoal outside (0..1)", Range(0, 1)) = 1
        _InsideDim ("Dark veil inside (0..1)", Range(0, 1)) = 0.85
        _Pass ("Pass through: frame scale (1 = normal)", Float) = 1
        _Alpha ("Lines strength (0..1)", Range(0, 1)) = 1
        _Black ("Black cover (0..1)", Range(0, 1)) = 0
        _RectSize ("Image size (canvas units)", Vector) = (1920, 1080, 0, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "TitleCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Center;
                float4 _HalfSize;
                float _Inset;
                float _Overshoot;
                float _AxisExtend;
                float _TickStep;
                float _TickLength;
                float _LineWidth;
                float _Glow;
                float _GlowStrength;
                half4 _LineColor;
                half4 _CoreColor;
                float _AxisAlpha;
                float _TickAlpha;
                float _InnerAlpha;
                float _DotAlpha;
                float _DetailAlpha;
                half4 _CornerColor;
                float _CornerLength;
                float _CornerWidth;
                half4 _GridColor;
                float _GridCell;
                float _GridAlpha;
                half4 _BgCenter;
                half4 _BgEdge;
                float _Noise;
                float _Spill;
                float _SpillReach;
                float _DimFrom;
                float _DimTo;
                float _Draw;
                float _Detail;
                float _Background;
                float _InsideDim;
                float _Pass;
                float _Alpha;
                float _Black;
                float4 _RectSize;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 local : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.local = IN.positionOS.xy;   // canvas units, 0 = middle of the Image (pivot in the middle)
                return OUT;
            }

            // distance to a rectangle drawn as 4 lines that grow from the middle of each side (draw 0..1),
            // each line longer than the side by "over" at both ends
            float RectLines(float2 p, float2 c, float2 hs, float over, float draw)
            {
                float2 lx = float2(hs.x + over, 0) * draw;
                float2 ly = float2(0, hs.y + over) * draw;
                float d = TitleSegment(p, c + float2(0, hs.y) - lx, c + float2(0, hs.y) + lx);
                d = min(d, TitleSegment(p, c - float2(0, hs.y) - lx, c - float2(0, hs.y) + lx));
                d = min(d, TitleSegment(p, c - float2(hs.x, 0) - ly, c - float2(hs.x, 0) + ly));
                d = min(d, TitleSegment(p, c + float2(hs.x, 0) - ly, c + float2(hs.x, 0) + ly));
                return d;
            }

            // distance to the ruler ticks of one rail. u = position along the rail, v = distance into the frame from it.
            float Ticks(float u, float v, float halfLength, float tickStep, float tickLength)
            {
                if (abs(u) > halfLength) return 1e5;
                float k = round(u / tickStep);
                float major = step(abs(k - 5.0 * round(k / 5.0)), 0.5);
                float len = tickLength * (1.0 + major * 0.9);
                float du = abs(u - k * tickStep);
                float dv = max(max(-v, v - len), 0.0);
                return length(float2(du, dv));
            }

            // one family of grid lines, about 1 pixel wide. x = canvas units from the corner of the frame
            float GridLines(float2 x, float cell)
            {
                float2 d = abs(x - cell * round(x / cell));
                return 1.0 - smoothstep(0.3, 1.1, min(d.x, d.y));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float H = _RectSize.y;
                float2 p = IN.local;

                // everything scales from the middle of the screen when the camera passes through the frame
                float s = H * _Pass;
                float2 c = _Center.xy * s;
                float2 hs = _HalfSize.xy * s;
                float inset = _Inset * s;
                float over = _Overshoot * s * _Detail;

                // ---- the double frame ----
                // (drawn without and with the corner overshoots: _DetailAlpha only makes the overshoots lighter)
                half3 plain = NeonTube(RectLines(p, c, hs, 0.0, _Draw), _LineWidth, _Glow, _LineColor.rgb, _CoreColor.rgb, _GlowStrength);
                plain += NeonTube(RectLines(p, c, hs - inset, 0.0, _Draw), _LineWidth * 0.8, _Glow * 0.8, _LineColor.rgb, _CoreColor.rgb, _GlowStrength) * (0.8 * _InnerAlpha);
                half3 light = NeonTube(RectLines(p, c, hs, over, _Draw), _LineWidth, _Glow, _LineColor.rgb, _CoreColor.rgb, _GlowStrength);
                light += NeonTube(RectLines(p, c, hs - inset, over * 0.6, _Draw), _LineWidth * 0.8, _Glow * 0.8, _LineColor.rgb, _CoreColor.rgb, _GlowStrength) * (0.8 * _InnerAlpha);
                light = lerp(plain, light, _DetailAlpha);
                light *= step(0.0005, _Draw);   // not drawn yet: no dots at the middle of the sides

                // ---- crosshairs, the faint extensions of the frame lines, glow dots ----
                float ext = _AxisExtend * s * _Detail;
                float dAxis = TitleSegment(p, c - float2(0, hs.y + ext), c + float2(0, hs.y + ext));
                dAxis = min(dAxis, TitleSegment(p, c - float2(hs.x + ext, 0), c + float2(hs.x + ext, 0)));
                float2 corner = hs + over;
                float2 far = hs + ext * 1.4;
                float dExt = TitleSegment(p, c + float2(corner.x, hs.y), c + float2(far.x, hs.y));
                dExt = min(dExt, TitleSegment(p, c + float2(-corner.x, hs.y), c + float2(-far.x, hs.y)));
                dExt = min(dExt, TitleSegment(p, c + float2(corner.x, -hs.y), c + float2(far.x, -hs.y)));
                dExt = min(dExt, TitleSegment(p, c + float2(-corner.x, -hs.y), c + float2(-far.x, -hs.y)));
                dExt = min(dExt, TitleSegment(p, c + float2(hs.x, corner.y), c + float2(hs.x, far.y)));
                dExt = min(dExt, TitleSegment(p, c + float2(-hs.x, corner.y), c + float2(-hs.x, far.y)));
                dExt = min(dExt, TitleSegment(p, c + float2(hs.x, -corner.y), c + float2(hs.x, -far.y)));
                dExt = min(dExt, TitleSegment(p, c + float2(-hs.x, -corner.y), c + float2(-hs.x, -far.y)));
                float faint = min(dAxis, dExt);
                light += NeonTube(faint, 1.0, _Glow * 0.35, _LineColor.rgb, _LineColor.rgb, 0.3) * (_AxisAlpha * _DetailAlpha * step(0.001, _Detail));

                float2 q = p - c;
                float dDot = min(min(length(q - float2(0, hs.y)), length(q + float2(0, hs.y))),
                                 min(length(q - float2(hs.x, 0)), length(q + float2(hs.x, 0))));
                light += _CoreColor.rgb * exp(-dDot / 4.0) * 0.9 * _Detail * _DetailAlpha * _DotAlpha;

                // ---- bright corners: they grow from each corner along both sides ----
                float cornerLength = _CornerLength * _Pass * _Detail;
                float2 k = hs - abs(q);      // 0, 0 = the corner, positive = towards the middle of the sides
                float dCorner = min(TitleSegment(k, float2(0, 0), float2(cornerLength, 0)), TitleSegment(k, float2(0, 0), float2(0, cornerLength)));
                float cornerLine = 1.0 - smoothstep(_CornerWidth * 0.5 - 0.6, _CornerWidth * 0.5 + 0.6, dCorner);
                light += _CornerColor.rgb * cornerLine * step(0.5, cornerLength);

                // ---- ruler ticks, hanging inside the inner frame ----
                float2 inner = hs - inset;
                float gap = 0.006 * s;
                float tickStep = _TickStep * s;
                float tickLength = _TickLength * s;
                float railX = 0.75 * inner.x * _Detail;
                float railY = (inner.y / 3.0) * _Detail;
                float dTick = Ticks(q.x, (inner.y - gap) - q.y, railX, tickStep, tickLength);           // top rail, ticks down
                dTick = min(dTick, Ticks(q.x, q.y + (inner.y - gap), railX, tickStep, tickLength));      // bottom rail, ticks up
                dTick = min(dTick, Ticks(q.y, q.x + (inner.x - gap), railY, tickStep, tickLength));      // left, middle third
                dTick = min(dTick, Ticks(q.y, (inner.x - gap) - q.x, railY, tickStep, tickLength));      // right, middle third
                light += NeonTube(dTick, 1.1, 3.0, _LineColor.rgb, _LineColor.rgb, 0.25) * (_TickAlpha * _DetailAlpha);

                // ---- the charcoal background ----
                float2 box = abs(q) - hs;
                float sd = length(max(box, 0.0)) + min(max(box.x, box.y), 0.0);
                float outside = smoothstep(-1.0, 1.0, sd);

                // the faint grid, from the top left corner of the frame
                float2 cellPlace = float2(q.x + hs.x, hs.y - q.y) / max(_Pass, 0.01);
                float cell = max(_GridCell, 4.0);
                float grid = GridLines(cellPlace, cell) * 0.5 + GridLines(cellPlace, cell * 5.0) * 0.5;
                light += _GridColor.rgb * (grid * _GridAlpha * _Detail * (1.0 - outside));

                float2 screen = p / max(_RectSize.xy * 0.5, 1.0);
                float vignette = saturate(length(screen * float2(0.85, 1.0)) * 0.75);
                half3 charcoal = lerp(_BgCenter.rgb, _BgEdge.rgb, vignette);
                float grain = TitleValueNoise(p * 0.45) * 0.55 + TitleValueNoise(p * 0.06) * 0.45;
                charcoal *= 1.0 + (grain - 0.5) * 2.0 * _Noise;
                half3 spill = _LineColor.rgb * exp(-max(sd, 0.0) / max(_SpillReach * s, 1.0)) * _Spill * outside;

                float up = saturate((q.y + hs.y) / max(2.0 * hs.y, 1.0));
                float veil = _InsideDim * smoothstep(_DimFrom, _DimTo, up);
                float coverage = _Background * (outside + (1.0 - outside) * veil);

                half3 color = charcoal * coverage + spill * _Background + light * _Alpha;
                float alpha = coverage;

                // black cover (the first frames after the black Boot screen)
                color *= 1.0 - _Black;
                alpha = lerp(alpha, 1.0, _Black);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
