// PowerSlateMist: the soft moving pieces of the power slate. Pure light, added on top of the picture (black = nothing).
//   _Shape 0 = RIBBONS along an orbit (made by PowerSlateShapes.Ribbons): wind streaks (Air), vapour (Water) or hot air (Fire) that flow around.
//   _Shape 1 = the GLIDER WING (made by PowerSlateShapes.Canopy): a thin glass sheet, ribs, a bright border, thin cords.
// _Color (the power colour) and _Fade (0..1) are set by PowerSlate.cs on its own copy of the material.
// SRP Batcher: every property is inside UnityPerMaterial. No texture.
Shader "Elemento/Tutorial/PowerSlateMist"
{
    Properties
    {
        [HDR] _Color ("Power color (set by the script)", Color) = (0.8, 1.8, 2.4, 1)
        [Enum(Ribbons, 0, Wing, 1)] _Shape ("Shape", Float) = 0
        _Strength ("Strength", Range(0, 3)) = 0.5
        _Fade ("Fade (set by the script)", Range(0, 1)) = 1
        [Header(Ribbons)]
        _Flow ("Turns per second", Range(-1, 1)) = 0.12
        _Detail ("Detail of the smoke", Range(0.5, 8)) = 2.5
        _Holes ("Holes in the smoke", Range(0, 0.9)) = 0.45
        _Streak ("Vapour (0) to thin wind line (1)", Range(0, 1)) = 0
        [Header(Wing)]
        _Ribs ("Number of ribs", Range(0, 40)) = 14
        _Sheet ("Brightness of the sheet", Range(0, 1)) = 0.12
        _Border ("Brightness of the border", Range(0, 3)) = 0.8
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

            half4 frag(Varyings IN) : SV_Target
            {
                // both are worked out (fwidth must not be inside an if), the shape chooses
                float light = lerp(Ribbon(IN.uv, IN.color.r), Wing(IN.uv, IN.color.r), step(0.5, _Shape));
                return half4(_Color.rgb * (light * _Strength * _Fade), 1);
            }
            ENDHLSL
        }
    }
}
