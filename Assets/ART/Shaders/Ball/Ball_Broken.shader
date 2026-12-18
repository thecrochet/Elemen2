// Ball_Broken: the ball of the tutorial, before it becomes the real Base Spark. One shader, two materials:
//   M_Ball_BrokenAether = dark cracked glass, no power, a rare glitch (Electricity = 0)
//   M_Ball_BrokenSpark  = the SAME broken shell, badly electrified: cracks go gold on and off, weak arcs sputter
//
// HOW THE BROKEN SHELL WORKS (beginner version)
//   The sphere is cut into random pieces (Voronoi cells, see ElementCommon.hlsl).
//   The border between two pieces = a crack. Each piece is tilted a little, so it catches the rim light its own way.
//   A few pieces are missing: you see through the hole, to the cracks on the back of the ball.
//   The pieces stick to the ball, so they roll with it.
Shader "Elemento/Ball/Broken"
{
    Properties
    {
        [Header(Broken shell)]
        [HDR] _TintColor ("Glass Tint (dark)", Color) = (0.012, 0.005, 0.028, 1)
        _GlassAlpha ("Glass Body Opacity", Range(0, 1)) = 0.8
        _PieceScale ("Number of Pieces", Range(0.6, 4)) = 1.5
        _PieceTilt ("Piece Tilt (0 = a smooth ball)", Range(0, 1)) = 0.45
        _MissingPieces ("Missing Pieces (share of holes)", Range(0, 0.6)) = 0.18
        _BackDim ("Back Side Brightness", Range(0, 1)) = 0.35

        [Header(Cracks)]
        [HDR] _CrackColor ("Crack Color (no power)", Color) = (0.1, 0.045, 0.2, 1)
        _CrackWidth ("Crack Width", Range(0.005, 0.3)) = 0.045
        _CrackJag ("Crack Jaggedness", Range(0, 0.5)) = 0.12

        [Header(Rim. Keeps the ball readable in the dark)]
        [HDR] _RimColor ("Rim Color", Color) = (0.9, 0.5, 1.5, 1)
        _RimPower ("Rim Sharpness (more = thinner)", Range(0.5, 12)) = 5
        _RimStrength ("Rim Strength", Range(0, 4)) = 1
        _RimCover ("Rim Opacity (0 = only adds light, 1 = also seen on a white background)", Range(0, 1)) = 0
        _PieceRim ("Rim Light on the Pieces", Range(0, 2)) = 0.12

        [Header(Glitch)]
        _GlitchEvery ("One Glitch Every (seconds)", Range(0.3, 20)) = 5
        _GlitchTime ("Glitch Length (seconds)", Range(0, 1)) = 0.18
        _GlitchShift ("Glitch Slice Shift", Range(0, 1.5)) = 0.5
        _GlitchFlash ("Glitch Brightness", Range(0, 4)) = 0.45

        [Header(Electricity. 0 is the dead ball)]
        _Electric ("Electricity", Range(0, 1)) = 0
        [HDR] _ElectricColor ("Electricity Color", Color) = (3, 2.2, 0.5, 1)
        _SputterSpeed ("Sputter Speed (changes per second)", Range(1, 30)) = 11
        _SputterOn ("Share of the Time with Power", Range(0, 1)) = 0.55
        _ArcScale ("Arc Scale", Range(0.5, 8)) = 2
        _ArcWidth ("Arc Width", Range(0.005, 0.2)) = 0.03
        _ArcSpeed ("Arc Speed", Float) = 1.6
        _CoreSize ("Weak Core Size", Range(0.05, 1)) = 0.3
        _CoreStrength ("Weak Core Strength", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "ElementCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _TintColor;
                float _GlassAlpha;
                float _PieceScale;
                float _PieceTilt;
                float _MissingPieces;
                float _BackDim;
                float4 _CrackColor;
                float _CrackWidth;
                float _CrackJag;
                float4 _RimColor;
                float _RimPower;
                float _RimStrength;
                float _RimCover;
                float _PieceRim;
                float _GlitchEvery;
                float _GlitchTime;
                float _GlitchShift;
                float _GlitchFlash;
                float _Electric;
                float4 _ElectricColor;
                float _SputterSpeed;
                float _SputterOn;
                float _ArcScale;
                float _ArcWidth;
                float _ArcSpeed;
                float _CoreSize;
                float _CoreStrength;
            CBUFFER_END

            // Global, set by IntroSequence. 1 = ball invisible, 0 = normal. Never set = 0, so nothing else changes.
            float _ElementoBallHide;

            // a random number that changes "perSecond" times per second (a different series for each seed)
            float Steps(float perSecond, float seed)
            {
                return hash13(float3(floor(_Time.y * perSecond), seed, seed * 1.7 + 3.0));
            }

            // 1 during the short glitch, 0 the rest of the time. The moment changes each time, so it never feels regular.
            float GlitchNow()
            {
                float cycle = _Time.y / max(_GlitchEvery, 0.01);
                float start = hash13(float3(floor(cycle), 4.2, 8.6)) * 0.7;
                float since = (frac(cycle) - start) * _GlitchEvery;
                return step(0.0, since) * step(since, _GlitchTime);
            }

            // ONE side of the ball. u = the point on the ball. Gives the light (rgb) and how much it hides (a).
            float4 Shell(float3 u, float3 viewDir, float power)
            {
                // 1) the pieces and the cracks between them
                float3 p = u * _PieceScale + 11.3;
                p += (noise3(u * 7.0) - 0.5) * _CrackJag;

                float f1, f2;
                float3 id, middle;
                Voronoi3(p, f1, f2, id, middle);

                float border = f2 - f1;
                float crack = 1.0 - smoothstep(_CrackWidth * 0.35, _CrackWidth + fwidth(border), border);

                // 2) each piece: its own darkness, its own tilt, and a few are missing
                float random = hash13(id + 7.0);
                float hole = step(1.0 - _MissingPieces, random);
                float tone = 0.4 + 0.6 * hash13(id + 21.0);

                float3 tilted = normalize(u + (hash33(id + 2.0) - 0.5) * _PieceTilt);
                float pieceRim = pow(1.0 - saturate(dot(tilted, -viewDir)), 3.0) * _PieceRim * (1.0 - hole);

                float body = _GlassAlpha * (1.0 - hole * 0.85);
                float3 rgb = _TintColor.rgb * tone * body + _RimColor.rgb * pieceRim + _CrackColor.rgb * crack;

                // 3) electricity: only some areas get it, and the areas jump around
                if (_Electric > 0.0)
                {
                    float jump = floor(_Time.y * _SputterSpeed * 0.5) * 3.7;
                    float area = smoothstep(0.42, 0.62, noise3(u * 1.6 + float3(0.0, jump, 0.0)));

                    // the cracks fill with gold. A faint gold stays, so the ball never looks dead again.
                    float glow = crack * (0.05 + area * power);

                    // thin arcs crawling on the glass (the line where the moving noise crosses its middle)
                    float ridge = abs(fbm3(u * _ArcScale + float3(0.0, _Time.y * _ArcSpeed, 0.0)) - 0.5);
                    float arc = 1.0 - smoothstep(0.0, max(_ArcWidth, fwidth(ridge) * 1.5), ridge);
                    arc *= area * power;

                    rgb += _ElectricColor.rgb * (glow + arc) * _Electric;
                }

                return float4(rgb, saturate(body + crack * 0.5));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                SphereView v = GetSphereView(IN);

                // GLITCH: for a split second, horizontal slices of the ball slide sideways
                float flash = 0.0;
                float glitch = GlitchNow();
                if (glitch > 0.0)
                {
                    float height = TransformObjectToWorldDir(v.front).y;
                    float slice = hash13(float3(floor(height * 5.0), floor(_Time.y * 24.0), 1.0));
                    float3 sideways = TransformWorldToObjectDir(float3(1.0, 0.0, 0.0)) * (slice - 0.5) * _GlitchShift;

                    v.front = normalize(v.front + sideways);
                    v.back = normalize(v.back + sideways);
                    flash = step(0.65, slice) * _GlitchFlash;
                }

                // the bad contact: the power comes and goes
                float power = step(1.0 - _SputterOn, Steps(_SputterSpeed, 1.0)) * (0.5 + 0.5 * Steps(_SputterSpeed * 2.0, 5.0));

                float4 front = Shell(v.front, v.dir, power);
                float4 back = Shell(v.back, v.dir, power);
                back.rgb *= _BackDim;

                // the weak core, seen through the holes and the glass
                float x = v.impact / _CoreSize;
                float core = exp(-x * x) * _CoreStrength * (0.35 + 0.65 * power) * _Electric;
                float4 mid = float4(_ElectricColor.rgb * core, saturate(core));

                float4 col = Over(front, Over(mid, back));

                // the thin outline of the ball: always there, also in the pitch black
                float rim = pow(1.0 - v.facing, _RimPower) * _RimStrength;

                // on a bright background, added light cannot be seen: the rim also hides what is behind it
                col *= 1.0 - saturate(rim * 2.0) * _RimCover;
                col.a = lerp(col.a, 1.0, saturate(rim * 2.0) * _RimCover);
                col.rgb += lerp(_RimColor.rgb, _ElectricColor.rgb * 0.4, _Electric * (0.4 + 0.6 * power)) * rim;
                col.rgb += lerp(_RimColor.rgb, _ElectricColor.rgb * 0.3, _Electric) * flash * 0.35;

                // tutorial intro: fade the whole ball (colour and alpha together, it is premultiplied)
                col *= 1.0 - _ElementoBallHide;
                return half4(col);
            }
            ENDHLSL
        }
    }
}
