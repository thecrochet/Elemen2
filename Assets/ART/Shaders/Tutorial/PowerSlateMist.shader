// PowerSlateMist: the soft moving pieces of the power slate. Pure light, added on top of the picture (black = nothing).
//   _Shape 0 = RIBBONS along an orbit (made by PowerSlateShapes.Ribbons): wind streaks (Air), vapour (Water) or hot air (Fire) that flow around.
//   _Shape 1 = the GLIDER WING (made by PowerSlateShapes.Canopy): a thin glass sheet, ribs, a bright border, thin cords.
//   _Shape 2 = an ORB (Aether): a coloured glass ball with a hot core. Also the ghosts of the ball (Core at 0).
//   _Shape 3 = an ARROWHEAD on an orbit (Aether). Orbs, ghosts and arrows are flat squares made by PowerSlateShapes.Card.
//   _Shape 4 = a FLAME (Fire), on a tall card made by PowerSlateShapes.Flame.
// _Color (the power colour) and _Fade (0..1) are set by PowerSlate.cs on its own copy of the material.
// SRP Batcher: every property is inside UnityPerMaterial. No texture.
Shader "Elemento/Tutorial/PowerSlateMist"
{
    Properties
    {
        [HDR] _Color ("Power color (set by the script)", Color) = (0.8, 1.8, 2.4, 1)
        [Enum(Ribbons, 0, Wing, 1, Orb, 2, Arrow, 3, Flame, 4)] _Shape ("Shape", Float) = 0
        _Strength ("Strength", Range(0, 3)) = 0.5
        _Fade ("Fade (set by the script)", Range(0, 1)) = 1
        [Header(Ribbons)]
        _Flow ("Turns per second", Range(-1, 1)) = 0.12
        _Detail ("Detail of the smoke", Range(0.5, 8)) = 2.5
        _Holes ("Holes in the smoke", Range(0, 0.9)) = 0.45
        _Streak ("Vapour (0) to thin wind line (1)", Range(0, 1)) = 0
        _Frost ("Ice crystals in the vapour", Range(0, 3)) = 0
        [Header(Wing)]
        _Ribs ("Number of ribs", Range(0, 40)) = 14
        _Sheet ("Brightness of the sheet", Range(0, 1)) = 0.12
        _Border ("Brightness of the border", Range(0, 3)) = 0.8
        [Header(Orb)]
        _Core ("White hot core", Range(0, 4)) = 0
        _Ring ("Brightness of the ring", Range(0, 3)) = 1
        _Body ("Brightness inside and around", Range(0, 2)) = 0.3
        [Header(Flame)]
        _FlameSpeed ("Speed of the flame", Range(0, 5)) = 1.6
        _FlameHeart ("Yellow heart", Range(0, 3)) = 1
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
                float _Shape;
                float _Strength;
                float _Fade;
                float _Flow;
                float _Detail;
                float _Holes;
                float _Streak;
                float _Ribs;
                float _Sheet;
                float _Border;
                float _Core;
                float _Ring;
                float _Body;
                float _Frost;
                float _FlameSpeed;
                float _FlameHeart;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            float SlateHash(float2 p)
            {
                p = frac(p * float2(0.12334, 0.34545));
                p += dot(p, p + 34.345);
                return frac(p.x * p.y);
            }

            float SlateNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(SlateHash(i), SlateHash(i + float2(1, 0)), f.x),
                            lerp(SlateHash(i + float2(0, 1)), SlateHash(i + float2(1, 1)), f.x), f.y);
            }

            float Ribbon(float2 uv, float seed)
            {
                // the noise is read on a circle, so there is no seam where the orbit closes
                float speed = _Flow * (0.7 + 0.6 * seed);
                float angle = (uv.x - _Time.y * speed) * 6.2831853;
                float2 ring = float2(cos(angle), sin(angle)) * _Detail + seed * 37.0 + 50.0;
                float2 drift = float2(uv.y * 1.6, _Time.y * 0.25);
                float smoke = SlateNoise(ring + drift) * 0.65 + SlateNoise(ring * 2.7 - drift.yx) * 0.35;
                smoke = smoothstep(_Holes, 1.0, smoke + 0.25);

                // the smoke moves a bit inside its band
                float middle = 0.5 + (SlateNoise(ring * 1.3 + 9.0) - 0.5) * 0.5 * (1.0 - _Streak);
                float away = abs(uv.y - middle) * 2.0;
                float soft = saturate(1.0 - away);
                float shape = lerp(soft * soft * (3.0 - 2.0 * soft), soft * soft * soft, _Streak);
                float border = saturate(uv.y * 6.0) * saturate((1.0 - uv.y) * 6.0);   // never a hard cut
                return smoke * shape * border;
            }

            // tiny ice crystals: they drift with the vapour and light up softly, one after the other
            float Frost(float2 uv, float seed)
            {
                const float around = 90.0;   // cells around the orbit (a whole number: no seam)
                float2 p = float2(frac(uv.x - _Time.y * _Flow * (0.7 + 0.6 * seed)) * around, uv.y * 6.0);
                float2 cell = floor(p);
                float pick = SlateHash(cell + seed * 61.0 + 7.0);
                float2 q = abs(frac(p) - 0.5) * 2.0;
                float crystal = saturate(1.0 - (q.x + q.y) * 1.6) + 0.5 * saturate(1.0 - q.x * 8.0) * saturate(1.0 - q.y) + 0.5 * saturate(1.0 - q.y * 8.0) * saturate(1.0 - q.x);
                float glow = 0.5 + 0.5 * sin(_Time.y * 1.6 + pick * 90.0);
                float border = saturate(uv.y * 3.0) * saturate((1.0 - uv.y) * 3.0);
                return crystal * step(0.84, pick) * glow * glow * border * _Frost;
            }

            float Wing(float2 uv, float cord)
            {
                float2 toEdge = min(uv, 1.0 - uv);
                float2 px = max(fwidth(uv), 1e-5);
                float2 edge = saturate(1.5 - toEdge / px) + saturate(1.0 - toEdge * float2(24.0, 9.0)) * 0.35;
                float border = max(edge.x, edge.y) * _Border;

                float rib = uv.x * _Ribs;
                float ribAway = abs(frac(rib - 0.5) - 0.5) / max(fwidth(rib), 1e-5);
                float ribs = saturate(1.2 - ribAway) * 0.35;

                float sheet = _Sheet * (0.4 + 1.2 * uv.x);   // one side catches more light
                return lerp(sheet + ribs + border, 0.3 * (1.0 - uv.y * 0.5), step(0.5, cord));
            }

            // x = light in the power colour, y = white light
            float2 Orb(float2 uv, float strength)
            {
                float away = length(uv - 0.5) * 2.0;      // 0 = middle, 1 = edge of the square
                float ring = (away - 0.6) / 0.07;
                float inside = saturate((0.62 - away) * 12.0);
                float halo = saturate(1.0 - away);
                float light = exp(-ring * ring) * _Ring + (inside * 0.5 + halo * halo) * _Body;
                float core = saturate(1.0 - away / 0.28);
                return float2(light, core * core * _Core) * strength;
            }

            // x = the flame in the power colour, y = its yellow heart
            float2 Flame(float2 uv, float seed)
            {
                float time = _Time.y * _FlameSpeed + seed * 40.0;
                float y = uv.y;
                float x = (uv.x - 0.5) * 2.0;
                x += (SlateNoise(float2(seed * 90.0 + 3.0, y * 2.4 - time)) - 0.5) * 1.1 * y;              // it sways, more at the tip
                float lick = SlateNoise(float2(x * 2.6 + seed * 70.0 + 20.0, y * 3.2 - time * 1.6 + 90.0));  // tongues going up
                float wide = 0.62 * sqrt(saturate(y / 0.22)) * pow(saturate(1.0 - y), 0.75);
                float inside = wide - abs(x) - (lick - 0.35) * 0.55 * y;
                float body = smoothstep(0.0, 0.3, inside) * (1.0 - 0.45 * y);
                float heart = smoothstep(0.16, 0.5, inside) * saturate(1.0 - y * 1.7);
                return float2(body, heart * _FlameHeart);
            }

            float Arrow(float2 uv)
            {
                // the tip on the right, a notch at the back
                float2 p = float2(uv.x, abs(uv.y - 0.5));
                float side = 0.42 * (0.95 - p.x) - p.y;
                float notch = p.x - 0.12 - 0.5 * (0.42 - p.y);
                float edge = min(side, notch);
                return saturate(edge / max(fwidth(edge), 1e-5) + 0.5);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // all are worked out (fwidth must not be inside an if), the shape chooses
                float2 orb = Orb(IN.uv, IN.color.r);
                float light = lerp(Ribbon(IN.uv, IN.color.r), Wing(IN.uv, IN.color.r), step(0.5, _Shape));
                light = lerp(light, orb.x, step(1.5, _Shape));
                light = lerp(light, Arrow(IN.uv), step(2.5, _Shape));
                float white = orb.y * step(1.5, _Shape) * step(_Shape, 2.5);
                white += Frost(IN.uv, IN.color.r) * step(_Shape, 0.5);
                float2 flame = Flame(IN.uv, IN.color.r) * step(3.5, _Shape);
                light = lerp(light, flame.x, step(3.5, _Shape));
                float3 heart = float3(1.0, 0.62, 0.2) * flame.y;
                return half4((_Color.rgb * light + white + heart) * (_Strength * _Fade), 1);
            }
            ENDHLSL
        }
    }
}
