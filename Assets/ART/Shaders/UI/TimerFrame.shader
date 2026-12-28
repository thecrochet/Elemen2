// TimerFrame: the neon sci-fi frame around the level time (brackets, thin inner lines, small dashes, dark glass).
// Everything is drawn by math: no texture, sharp at any resolution.
//
// COLOR: it comes from the Image color, set by TimerFrame.cs for each world. This material only holds the LOOK.
// SETUP: done by Elemento > UI > Build Timer Frame. The Image must have NO sprite and Raycast Target off.
// The HUD is drawn after the bloom, so the glow is painted here (it also works with Bloom off).
Shader "Elemento/UI/TimerFrame"
{
    Properties
    {
        // not used by the drawing, but the Image component always asks for it (without it, the Console shows an error)
        [HideInInspector] _MainTex ("Not Used", 2D) = "white" {}

        [Header(Lines)]
        _Brightness ("Line Brightness", Range(0, 2)) = 1
        _Hot ("Hot Core (lines turn white)", Range(0, 1)) = 0.25
        _Width ("Line Width", Range(0.3, 3)) = 1
        _Detail ("Small Dashes Strength", Range(0, 1)) = 0.55

        [Header(Glow)]
        _Glow ("Glow Strength", Range(0, 2)) = 0.6
        _GlowSize ("Glow Size", Range(1, 10)) = 4.5

        [Header(Dark Glass)]
        _Panel ("Glass Darkness", Range(0, 1)) = 0.7
        _Haze ("Color Haze Behind The Digits", Range(0, 0.5)) = 0.02

        [Header(Life)]
        _Sweep ("Light Sweep Strength", Range(0, 2)) = 0.5
        _SweepSpeed ("Light Sweep Speed", Range(0, 1)) = 0.12
        _Flicker ("Dash Flicker", Range(0, 1)) = 0.4
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Cull Off
        ZWrite Off
        ZTest Always
        Blend One OneMinusSrcAlpha

        Pass
        {
            Name "TimerFrame"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Brightness;
                float _Hot;
                float _Width;
                float _Detail;
                float _Glow;
                float _GlowSize;
                float _Panel;
                float _Haze;
                float _Sweep;
                float _SweepSpeed;
                float _Flicker;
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

            float Hash11(float n)
            {
                n = frac(n * 0.1031);
                n *= n + 33.33;
                n *= n + n;
                return frac(n);
            }

            // distance from p to the line a-b
            float Seg(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a;
                float2 ba = b - a;
                return length(pa - ba * saturate(dot(pa, ba) / dot(ba, ba)));
            }

            // 1 on a line of this half width, 0 outside, with a soft one-pixel edge
            float Ink(float d, float halfWidth, float px)
            {
                float w = max(halfWidth * _Width, px * 0.5);
                return 1.0 - smoothstep(w - px * 0.5, w + px * 0.5, d);
            }

            // a row of small broken dashes: along = position on the row, off = distance from the row
            float Dashes(float along, float off, float from, float to, float cell, float seed, float px)
            {
                float id = floor(along / cell);
                float h = Hash11(id + seed);
                float blink = 1.0 - _Flicker * step(0.8, Hash11(id * 3.0 + seed + floor(_Time.y * 5.0)));
                float inside = step(from, along) * step(along, to);
                return Ink(abs(off), 0.55, px) * step(0.35, h) * (0.4 + 0.6 * h) * inside * blink;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // one unit = 1 / 136 of the height. The aspect is read from the screen, so any width works:
                // the corners keep their shape and only the straight lines get longer.
                float2 perPixel = float2(length(float2(ddx(IN.uv.x), ddy(IN.uv.x))),
                                         length(float2(ddx(IN.uv.y), ddy(IN.uv.y))));
                float aspect = perPixel.y / max(perPixel.x, 1e-6);
                float px = perPixel.y * 136.0;
                float2 p = (IN.uv - 0.5) * float2(aspect, 1.0) * 136.0;

                // the two sides are mirrored. e = 0 at the end bracket, negative towards the middle
                float x = abs(p.x);
                float edge = aspect * 68.0 - 30.0;
                float2 e = float2(x - edge, p.y);

                // ---- thick end brackets ----
                float bracket = Seg(e, float2(-33, 49), float2(-19, 47.5));
                bracket = min(bracket, Seg(e, float2(-19, 47.5), float2(-1, 30)));
                bracket = min(bracket, Seg(e, float2(-1, 30), float2(-1, -25)));
                bracket = min(bracket, Seg(e, float2(-3, -28), float2(-26, -49)));

                // ---- thin inner frame ----
                float inner = Seg(e, float2(-90, 39), float2(-40, 39));
                inner = min(inner, Seg(e, float2(-90, 39), float2(-103, 26)));
                inner = min(inner, Seg(e, float2(-103, 26), float2(-126, 26)));
                inner = min(inner, Seg(e, float2(-40, 36), float2(-25, 21)));
                inner = min(inner, Seg(e, float2(-25, 21), float2(-25, -27)));
                inner = min(inner, Seg(e, float2(-25, -27), float2(-45, -47)));
                inner = min(inner, Seg(e, float2(-45, -47), float2(-109, -47)));
                inner = min(inner, Seg(e, float2(-109, -47), float2(-115, -42)));

                // ---- faint line under the digits ----
                float under = Seg(float2(x, p.y), float2(0, -43), float2(edge - 118.0, -43));

                // ---- hot points where the lines meet ----
                float2 n1 = e - float2(-72, 39);
                float2 n2 = e - float2(-109, -47);
                float nodes = exp(-dot(n1, n1) / 10.0) + exp(-dot(n2, n2) / 8.0);

                // ---- small dashes (different on the left and on the right) ----
                float side = p.x < 0.0 ? 7.0 : 31.0;
                float dashes = Dashes(-e.x, p.y - 37.0, 126.0, 160.0, 3.5, side, px);
                dashes += Dashes(-e.x, p.y - 33.0, 130.0, 160.0, 5.0, side + 50.0, px);
                dashes += Dashes(-e.x, p.y - 26.0, 128.0, 166.0, 6.0, side + 90.0, px);
                dashes += Dashes(p.y + 60.0, e.x + 17.0, 44.0, 84.0, 5.0, side + 130.0, px);
                dashes += Dashes(-e.x, p.y + 36.0, 78.0, 140.0, 5.0, side + 170.0, px);

                // ---- a soft light that travels across the frame ----
                float sweepAt = frac(_Time.y * _SweepSpeed) * 2.0 - 0.5;
                float sweep = (IN.uv.x + p.y * 0.0006 - sweepAt) * 7.0;
                float light = 1.0 + _Sweep * exp(-sweep * sweep);

                float ink = Ink(bracket, 1.25, px);
                ink = max(ink, Ink(inner, 0.75, px) * 0.75);
                ink = max(ink, Ink(under, 0.6, px) * 0.35);
                ink = max(ink, saturate(dashes) * _Detail);
                ink = saturate(ink + nodes * 0.8);

                float glow = exp(-bracket / _GlowSize) + exp(-inner / (_GlowSize * 0.75)) * 0.5 + exp(-under / _GlowSize) * 0.12;
                glow *= _Glow;

                // the glow reaches exactly 0 at the border of the image, so there is no visible edge
                float2 border = min(IN.uv, 1.0 - IN.uv) * float2(aspect, 1.0) * 136.0;
                glow *= smoothstep(0.0, 14.0, min(border.x, border.y));

                // ---- dark glass (an octagon), so the digits stay readable on a bright level ----
                float oct = max(max(x - edge + 1.0, abs(p.y) - 48.0), (x + abs(p.y) - edge - 28.0) * 0.7071);
                float glass = 1.0 - smoothstep(-3.0, 1.0, oct);
                float2 h = float2(p.x / max(edge * 0.75, 1.0), (p.y + 8.0) / 40.0);
                float haze = exp(-dot(h, h) * 1.6) * _Haze * glass;

                // ---- light over dark glass (premultiplied) ----
                float3 color = IN.color.rgb;
                float top = max(color.r, max(color.g, color.b));
                float3 hot = lerp(color, top.xxx, _Hot * ink);
                float3 col = (hot * ink + color * glow * 0.55) * light * _Brightness + color * haze;
                float alpha = saturate(max(glass * _Panel, ink));

                // a tiny noise, so the soft glow does not show stripes (only where there is light)
                float noise = frac(52.9829189 * frac(dot(IN.positionCS.xy, float2(0.06711056, 0.00583715)))) - 0.5;
                col = max(col + noise / 255.0 * saturate(glow * 20.0), 0.0);

                return half4(col * IN.color.a, alpha * IN.color.a);
            }
            ENDHLSL
        }
    }
}