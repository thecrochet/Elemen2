// AlertGrid: the background of the boss SYSTEM ALERT card (OVERHEAT.SYS and the next bosses).
// One UI image (the card in the middle of the screen) draws everything behind the texts:
//   - a dark solid background with a red haze
//   - on the LEFT a grid of hollow squares that breaks apart toward the right (the edge crumbles)
//   - broken squares drifting right, burning orange, shrinking and disappearing (same idea as NeonGridHeatMelt)
//   - embers rising
//   - thin corner brackets and faint border lines
//   - the alarm: on each flash the grid flares and the screen gets a faint red tint
//   - the SHATTER when the player skips: the grid breaks from right to left, everything flies right and fades
// Change the look in the MATERIAL, never in the code. Another boss = duplicate the material and change its colors.
//
// HOW IT IS DRIVEN (nothing to code)
//   SystemAlertCard sends 5 values every frame: _RectSize, _CardTime, _FlowTime, _Flare, _Shatter.
//   It uses its own clock because the game is frozen (Time.timeScale = 0) while the card is up,
//   and Unity's shader clock (_Time) stops when the game is frozen.
//   All sizes are in canvas pixels (1 px of a 1080p screen), whatever the card size is.
//
// NO BLOOM HERE: LevelUI is a Screen Space Overlay canvas, drawn after post processing, so every glow is drawn by this shader.
//
// SETUP: Image stretched inside the card Panel, NO sprite, Color white alpha 1, Raycast Target off, this material. The builder does it
// (Elemento > UI > Build System Alert Card).
Shader "Elemento/UI/AlertGrid"
{
    Properties
    {
        // not used by the look: every UI Image sends a texture here (white when it has no sprite),
        // so the slot must exist or Unity warns "doesn't have a texture property '_MainTex'"
        [PerRendererData] _MainTex ("Sprite Texture (unused)", 2D) = "white" {}

        [Header(Background)]
        _BgColor ("Background Color", Color) = (0.02, 0.008, 0.008, 1)
        _BgAlpha ("Card Opacity (1 = solid)", Range(0, 1)) = 1
        _HazeColor ("Red Haze Color", Color) = (0.32, 0.03, 0.01, 1)
        _HazeAmount ("Red Haze Amount", Range(0, 1)) = 0.2

        [Header(Readability)]
        _PatternBrightness ("Pattern Brightness (grid, debris, embers)", Range(0, 1.5)) = 0.55
        _TextShield ("Text Shield (darker behind the texts)", Range(0, 1)) = 0.75
        _ShieldSize ("Text Shield Size (part of the card: width, height)", Vector) = (0.8, 0.85, 0, 0)

        [Header(Grid of hollow squares on the left)]
        _GridColor ("Grid Color", Color) = (1, 0.12, 0.05, 1)
        _GridCell ("Cell Size (px at 1080p)", Range(20, 120)) = 46
        _GridSquare ("Square Size (part of the cell)", Range(0.3, 0.95)) = 0.72
        _GridLine ("Line Width (px at 1080p)", Range(0.5, 6)) = 2
        _GridDim ("Darkest Square Brightness", Range(0, 1)) = 0.18
        _GridGlow ("Soft Glow", Range(0, 1)) = 0.35
        _GridDots ("Squares with a dot inside", Range(0, 0.5)) = 0.07
        _GridEdge ("Where the grid breaks (0 left, 1 right)", Range(0, 1)) = 0.34
        _GridSlant ("Bottom rows reach further right", Range(-0.3, 0.3)) = 0.06
        _GridBand ("Breaking Band Width", Range(0.02, 0.5)) = 0.14
        _GridCrumble ("Edge Crumble (squares blink out)", Range(0, 1)) = 0.5

        [Header(Broken squares drifting right)]
        _DebrisColor ("Debris Color", Color) = (1, 0.16, 0.06, 1)
        _DebrisCell ("Debris Cell Size (px)", Range(10, 80)) = 30
        _DebrisAmount ("How Many", Range(0, 1)) = 0.28
        _DebrisEnd ("Where the debris stops (0 left, 1 right)", Range(0.3, 1.2)) = 0.92
        _DebrisSpeed ("Drift Speed (px per second)", Float) = 18
        _DebrisRise ("Rise Speed (px per second)", Float) = 4
        _DebrisLife ("Burn Speed (how fast a square burns and vanishes)", Range(0, 3)) = 0.5

        [Header(Embers)]
        _EmberColor ("Ember and Burn Color", Color) = (1, 0.5, 0.12, 1)
        _EmberCell ("Ember Cell Size (px)", Range(8, 60)) = 22
        _EmberAmount ("How Many", Range(0, 1)) = 0.12
        _EmberRise ("Rise Speed (px per second)", Float) = 40

        [Header(Frame)]
        _FrameColor ("Frame Color", Color) = (1, 0.25, 0.08, 1)
        _FrameAlpha ("Frame Strength", Range(0, 1)) = 0.8
        _FrameInset ("Distance from the screen border (px)", Range(4, 120)) = 34
        _BracketLength ("Corner Bracket Length (px)", Range(10, 400)) = 120
        _FrameLine ("Line Width (px)", Range(0.5, 4)) = 1.5
        _EdgeLineAlpha ("Faint Border Lines", Range(0, 1)) = 0.25
        _BorderAlpha ("Card Outline (the very edge of the card)", Range(0, 1)) = 0.6

        [Header(Alarm beat)]
        _FlareGrid ("Grid Flare on each beat", Range(0, 3)) = 0.8
        _FlareTint ("Red Tint on each beat (alpha = strength)", Color) = (0.6, 0.02, 0.01, 0.08)

        [Header(Shatter when skipped)]
        _ShatterFly ("How far the squares fly right (px)", Range(0, 600)) = 260

        [Header(Set by SystemAlertCard at runtime. Leave them)]
        _RectSize ("Card Size (px)", Vector) = (1560, 800, 0, 0)
        _CardTime ("Card Time", Float) = 0
        _FlowTime ("Flow Time", Float) = 0
        _Flare ("Flare", Range(0, 1)) = 0
        _Shatter ("Shatter", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

        Cull Off
        ZWrite Off
        ZTest Always
        // premultiplied: the dark background hides the level, the squares are added as light
        Blend One OneMinusSrcAlpha

        Pass
        {
            Name "AlertGrid"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BgColor;
                float _PatternBrightness;
                float _TextShield;
                float4 _ShieldSize;
                float _BgAlpha;
                float4 _HazeColor;
                float _HazeAmount;
                float4 _GridColor;
                float _GridCell;
                float _GridSquare;
                float _GridLine;
                float _GridDim;
                float _GridGlow;
                float _GridDots;
                float _GridEdge;
                float _GridSlant;
                float _GridBand;
                float _GridCrumble;
                float4 _DebrisColor;
                float _DebrisCell;
                float _DebrisAmount;
                float _DebrisEnd;
                float _DebrisSpeed;
                float _DebrisRise;
                float _DebrisLife;
                float4 _EmberColor;
                float _EmberCell;
                float _EmberAmount;
                float _EmberRise;
                float4 _FrameColor;
                float _FrameAlpha;
                float _FrameInset;
                float _BracketLength;
                float _FrameLine;
                float _EdgeLineAlpha;
                float _BorderAlpha;
                float _FlareGrid;
                float4 _FlareTint;
                float _ShatterFly;
                float4 _RectSize;
                float _CardTime;
                float _FlowTime;
                float _Flare;
                float _Shatter;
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

            // 1 inside a thin line of half width w at distance d, with a soft (anti-aliased) border of px
            float LineMask(float d, float w, float px)
            {
                return 1.0 - smoothstep(w - px, w + px, d);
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
                float2 uv = IN.uv;
                float2 S = max(_RectSize.xy, float2(1.0, 1.0));   // the card in canvas pixels (1 = 1 px at 1080p)
                float2 s = uv * S;                                 // this pixel inside the card
                float px = max(fwidth(s.x), 0.0001);                       // 1 real screen pixel, for soft borders

                float shatter = saturate(_Shatter);
                float flare = saturate(_Flare) * (1.0 - shatter);
                float flareBoost = 1.0 + flare * _FlareGrid;

                // when the card is skipped, the breaking edge races to the left in the first 60% of the shatter
                float sweep = smoothstep(0.0, 0.6, shatter);
                float band = max(_GridBand, 0.01);

                // ==================== 1) THE GRID ====================
                float cell = max(_GridCell, 4.0);
                float2 gp = (s - float2(36.0, 18.0)) / cell;
                float2 gid = floor(gp);
                float2 gf = frac(gp) - 0.5;

                float gx = ((gid.x + 0.5) * cell + 36.0) / S.x;   // the middle of this square, 0 left to 1 right
                float gv = ((gid.y + 0.5) * cell + 18.0) / S.y;   // 0 bottom to 1 top

                float h1 = Hash12(gid);
                float h2 = Hash12(gid + 31.7);
                float hRow = Hash12(float2(gid.y, 7.3));

                // where this row breaks (bottom rows go further right), pushed far left by the shatter
                float edge = _GridEdge + _GridSlant * (0.5 - gv) * 2.0;
                edge = lerp(edge, -band - 0.1, sweep);

                // k < 0: square whole.  k > 1: square gone.  In between: a random chance (the crumbling edge)
                float k = (gx - edge) / band;
                float crumble = _GridCrumble * 0.35 * sin(_CardTime * (1.5 + 3.0 * h2) + h1 * 40.0);
                crumble *= saturate((k + 0.25) * 2.0);
                float alive = step(k + crumble, h1) * step(0.0, gid.x);

                // the hollow square
                float halfSize = 0.5 * _GridSquare * cell;
                float2 gq = abs(gf) * cell;
                float gm = max(gq.x, gq.y);
                float gd = abs(gm - halfSize);
                float outline = LineMask(gd, _GridLine * 0.5, px);
                float glow = exp(-gd / 3.0) * _GridGlow * 0.6;
                float gDot = step(1.0 - _GridDots, h2) * LineMask(gm, cell * 0.12, px);

                // brightness: random per square and per row, top rows dimmer, a slow shimmer
                float bright = lerp(_GridDim, 1.0, saturate(h1 * h1 * 0.6 + hRow * 0.6));
                bright *= lerp(1.0, 0.35, gv);
                bright *= 0.85 + 0.15 * sin(_CardTime * 2.3 + h1 * 25.0);

                // squares about to break get hotter (red to orange), like the blocks ahead of the heat wave
                float hot = saturate(k + 0.4);
                float3 gridCol = lerp(_GridColor.rgb, _EmberColor.rgb, hot * 0.6);
                bright *= 1.0 + 0.5 * hot;

                float3 gridLight = gridCol * (outline + glow + gDot) * bright * alive * flareBoost;

                // ==================== 2) BROKEN SQUARES DRIFTING RIGHT ====================
                float x = uv.x;
                float dc = max(_DebrisCell, 4.0);
                float2 dp = s - float2(_FlowTime * _DebrisSpeed + shatter * shatter * _ShatterFly, _FlowTime * _DebrisRise);
                float2 did = floor(dp / dc);
                float2 df = frac(dp / dc) * dc;   // 0 to dc inside the cell

                float r1 = Hash12(did + 3.1);
                float r2 = Hash12(did + 11.7);
                float r3 = Hash12(did + 23.3);
                float r4 = Hash12(did + 41.9);
                float r5 = Hash12(did + 57.1);

                // where debris lives is a place on the SCREEN, so squares fade in and out as they cross it
                float region = smoothstep(edge - 0.05, edge + 0.12, x) * (1.0 - smoothstep(_DebrisEnd - 0.25, _DebrisEnd, x));
                region *= lerp(1.0, 0.4, uv.y);
                float amount = _DebrisAmount + shatter * 0.45;
                float exists = step(r1, region * amount);

                // each square lives: fades in, then burns orange, shrinks to nothing (NeonGridHeatMelt), then again
                float life = frac(r5 * 7.0 + _CardTime * _DebrisLife * (0.4 + r2));
                float burn = smoothstep(0.55, 0.9, life);
                float fadeIn = smoothstep(0.0, 0.08, life);

                float dHalf = lerp(2.0, dc * 0.28, r2 * r2) * (1.0 - 0.75 * burn);
                float maxHalf = dc * 0.28;
                float2 dCenter = float2(maxHalf + 1.0 + r3 * (dc - 2.0 * maxHalf - 2.0), maxHalf + 1.0 + r4 * (dc - 2.0 * maxHalf - 2.0));
                float2 dq = abs(df - dCenter);
                float dm = max(dq.x, dq.y);

                float filled = max(step(0.6, r5), step(0.3, burn));
                float fillMask = LineMask(dm, dHalf, px);
                float hollowMask = LineMask(abs(dm - dHalf), max(_GridLine * 0.4, 0.6), px);
                float dShape = lerp(hollowMask, fillMask, filled) + exp(-max(dm - dHalf, 0.0) / 3.0) * 0.3;

                float3 dCol = lerp(_DebrisColor.rgb, _EmberColor.rgb, max(burn, step(0.85, r3)));
                dCol *= lerp(0.35, 1.0, r4) * (1.0 + burn * 0.8);

                float3 debrisLight = dCol * dShape * exists * fadeIn * saturate(region * 2.0 + shatter) * flareBoost;

                // ==================== 3) EMBERS RISING ====================
                float ec = max(_EmberCell, 4.0);
                float column = floor(s.x / ec);
                float colSpeed = 0.6 + Hash12(float2(column, 9.1));
                float2 ep = float2(s.x + shatter * shatter * _ShatterFly * 1.5, s.y - _FlowTime * _EmberRise * colSpeed);
                float2 eid = floor(ep / ec);
                float2 ef = frac(ep / ec) * ec;

                float e1 = Hash12(eid + 5.3);
                float e2 = Hash12(eid + 13.9);
                float e3 = Hash12(eid + 29.1);
                float e4 = Hash12(eid + 47.7);

                float eRegion = smoothstep(edge - 0.1, edge + 0.2, x) * (1.0 - smoothstep(0.85, 1.05, x)) * lerp(1.0, 0.3, uv.y);
                float eExists = step(e1, eRegion * (_EmberAmount + shatter * 0.3));

                float2 eCenter = float2(4.0 + e2 * (ec - 8.0), 4.0 + e3 * (ec - 8.0));
                eCenter.x += sin(_CardTime * 2.0 + e3 * 30.0) * 2.0;
                float2 eq = abs(ef - eCenter);
                float eSize = lerp(0.8, 2.2, e3);
                float eShape = LineMask(max(eq.x, eq.y), eSize, px) + exp(-length(eq) / 2.5) * 0.5;
                float eFlicker = 0.6 + 0.4 * sin(_CardTime * (8.0 + 10.0 * e4) + e4 * 50.0);

                float3 emberLight = _EmberColor.rgb * eShape * eExists * eFlicker;

                // ==================== 4) FRAME ====================
                float2 c = min(s, S - s);   // distance to the nearest side border and top/bottom border
                float I = _FrameInset;
                float L = _BracketLength;
                float w = _FrameLine * 0.5;

                float armH = LineMask(abs(c.y - I), w, px) * smoothstep(I - w - px, I - w, c.x) * LineMask(c.x - I, L, px);
                float armV = LineMask(abs(c.x - I), w, px) * smoothstep(I - w - px, I - w, c.y) * LineMask(c.y - I, L, px);

                // a second, shorter bracket just outside the first one
                float I2 = max(I - 14.0, 2.0);
                float L2 = L * 0.35;
                float armH2 = LineMask(abs(c.y - I2), w, px) * smoothstep(I2 - w - px, I2 - w, c.x) * LineMask(c.x - I2, L2, px);
                float armV2 = LineMask(abs(c.x - I2), w, px) * smoothstep(I2 - w - px, I2 - w, c.y) * LineMask(c.y - I2, L2, px);

                // a small hollow square inside each corner
                float2 cq = abs(c - (I + 22.0));
                float cornerSq = LineMask(abs(max(cq.x, cq.y) - 6.0), w, px);

                // faint lines along the borders, stronger near the corners
                float edgeH = LineMask(abs(c.y - I), w * 0.7, px) * smoothstep(0.1, 0.45, abs(uv.x - 0.5));
                float edgeV = LineMask(abs(c.x - I), w * 0.7, px) * smoothstep(0.1, 0.45, abs(uv.y - 0.5));

                // the outline of the card itself
                float border = LineMask(min(c.x, c.y), w * 1.5, px) * _BorderAlpha;

                float frame = saturate(max(max(armH, armV), max(armH2, armV2)) + cornerSq + (edgeH + edgeV) * _EdgeLineAlpha + border);
                float3 frameLight = _FrameColor.rgb * frame * _FrameAlpha * (1.0 - smoothstep(0.0, 0.4, shatter));

                // ==================== 5) BACKGROUND, ALARM TINT, MIX ====================
                float2 uc = (uv - 0.5) * float2(S.x / S.y, 1.0);
                float haze = _HazeAmount * (pow(saturate(1.0 - x), 1.5) * 0.7 + exp(-dot(uc, uc) * 3.0) * 0.5);
                float3 bg = _BgColor.rgb + _HazeColor.rgb * haze;

                float bgA = _BgAlpha * (1.0 - smoothstep(0.1, 0.75, shatter));
                float tintA = _FlareTint.a * flare;
                float lightFade = 1.0 - smoothstep(0.55, 1.0, shatter);

                // the text shield: an oval in the middle of the card where the pattern is much darker, so the texts read
                float2 sq2 = (s - S * 0.5) / max(S * _ShieldSize.xy * 0.5, float2(1.0, 1.0));
                float shield = 1.0 - _TextShield * (1.0 - smoothstep(0.55, 1.0, length(sq2))) * (1.0 - shatter);

                float3 light = (gridLight + debrisLight + emberLight) * (lightFade * shield * _PatternBrightness) + frameLight;

                float3 rgb = bg * bgA + _FlareTint.rgb * tintA + light;
                float a = saturate(bgA + tintA);

                // a tiny noise, so the dark haze does not show stripes (banding)
                rgb += (Hash12(IN.positionCS.xy) - 0.5) / 255.0 * bgA;

                // the CanvasGroup alpha (and the Image color) reach the shader through the vertex color
                rgb *= IN.color.rgb * IN.color.a;
                a *= IN.color.a;

                return half4(max(rgb, 0.0), a);
            }
            ENDHLSL
        }
    }
}