// HubConductorPad: the top of a conductor pad, drawn on ONE Quad lying on the floor. It says "step here".
//   dead     = a slow pulsing ring + 4 rows of chevrons that run toward the middle
//   charged  = everything bright; the outer ring is a CLOCK that empties while the charge runs out
// All in the shader, no particles. HubConductor sends _Charge.
Shader "Elemento/Hub/HubConductorPad"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (2.6, 0.8, 0.2, 1)
        _IdleLight ("Brightness When Dead", Range(0, 1)) = 0.22
        _IdlePulse ("Pulses Per Second When Dead", Range(0, 2)) = 0.4
        _Charge ("Charge (0 to 1, set by HubConductor)", Range(0, 1)) = 0
        _Glitch ("Glitch While Waiting (0 to 1, set by HubConductor)", Range(0, 1)) = 0
        [Toggle] _Arrow ("Draw A Down Arrow Instead (the pins of the Air hatch)", Float) = 0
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
                float _IdleLight;
                float _IdlePulse;
                float _Charge;
                float _Glitch;
                float _Arrow;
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

            // a line of this half width around "dist = 0", sharp at any distance
            float Line(float dist, float halfWidth)
            {
                float aa = max(fwidth(dist), 0.0005);
                return 1.0 - smoothstep(halfWidth - aa, halfWidth + aa, abs(dist));
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.uv * 2.0 - 1.0;   // -1 to 1 on the pad

                // waiting: the drawing breaks. Bands of it slide sideways for an instant, a few cells light up.
                float2 whole = p;
                float beat = floor(_Time.y * 12.0);
                float gate = step(0.45, Hash(float2(floor(_Time.y * 5.0), 3.7))) * _Glitch;   // broken about half of the time
                float band = floor(p.y * 5.0 + Hash(float2(beat, 1.3)) * 2.0);
                float hit = step(0.55, Hash(float2(band, beat))) * gate;
                if (_Arrow < 0.5) p.x += (Hash(float2(band + 9.0, beat)) - 0.5) * 0.7 * hit;

                float r = length(p);
                float charged = step(0.001, _Charge);

                // "slam here": one thick arrow pointing down, its light slides down too
                if (_Arrow > 0.5)
                {
                    float2 a = float2(abs(p.x), p.y);
                    float stem = step(a.x, 0.17) * step(-0.05, a.y) * step(a.y, 0.72);
                    float tip = step(a.y, -0.05) * step(a.x, (a.y + 0.72) * 0.85);
                    float slide = 0.55 + 0.45 * sin((p.y + _Time.y * 0.9) * 6.2831853);
                    return half4(_Color.rgb * saturate(stem + tip) * slide * _IdleLight, 1);
                }

                // the plate: a square frame
                float square = max(abs(p.x), abs(p.y));
                float light = Line(square - 0.95, 0.025) * 0.6;

                // the outer ring = the clock. The dim part stays visible.
                float turn = frac(atan2(p.x, p.y) / 6.2831853 + 1.0);
                float left = charged * step(turn, _Charge);
                light += Line(r - 0.80, 0.045) * lerp(0.6, 1.6, left);

                // the inner ring breathes
                float breathe = 0.55 + 0.45 * sin(_Time.y * 6.2831853 * _IdlePulse);
                light += Line(r - 0.24 - 0.05 * breathe, 0.03) * lerp(0.5 + breathe, 1.6, charged);

                // chevrons pointing to the middle, on the 4 sides
                float2 q = abs(p.x) > abs(p.y) ? float2(abs(p.x), p.y) : float2(abs(p.y), p.x);   // x = away from the middle
                float row = frac((q.x - abs(q.y) * 0.8) * 5.0 + _Time.y * lerp(0.5, 2.0, charged));
                float inside = step(0.36, r) * step(r, 0.70) * step(abs(q.y), 0.20);
                light += Line(row - 0.5, 0.16) * inside * 0.8;

                // charged: the plate itself glows a little
                light += charged * 0.12 * saturate(1.0 - r);

                float3 col = _Color.rgb * light * lerp(_IdleLight * (1.0 + _Glitch * (0.5 + 1.5 * gate)), 1.0, charged);

                // the broken cells and bands are electric blue-white, like the arcs
                float cell = step(0.92, Hash(floor(whole * 8.0) + beat * 0.37)) * step(max(abs(whole.x), abs(whole.y)), 0.95);
                col += float3(0.5, 1.1, 1.5) * (cell * 0.7 + light * hit * 0.6) * gate;

                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
