// JetVent: the front of a fire jet that is built INTO a block: a funnel where the fire comes out, and 4 small vents under it.
// One flat quad, no texture. The FireJet script swaps 3 materials on it: M_FireJet_HeatOff, _HeatWarn, _HeatOn.
//
// USE IT ON: a Quad of 1 x 0.5 (no collider), its top edge = the side the fire comes out of.
Shader "Elemento/JetVent"
{
    Properties
    {
        [Header(Colors)]
        [HDR] _EdgeColor ("Line Color (HDR)", Color) = (0.9, 0.1, 0.03, 1)
        [HDR] _FillColor ("Inside Color (HDR)", Color) = (0.12, 0.012, 0.004, 1)

        [Header(Lines)]
        _LineWidth ("Line Width (world units)", Range(0.005, 0.05)) = 0.018
        _GlowWidth ("Glow Width (world units)", Range(0.005, 0.2)) = 0.05
        _GlowStrength ("Glow Strength", Range(0, 2)) = 0.4

        [Header(Pulse)]
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0
        _PulseSpeed ("Pulse Speed", Float) = 6

        [Header(Fade into the void)]
        _FadeStart ("Fade Start Distance", Float) = 60
        _FadeEnd ("Fade End Distance", Float) = 140
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            // premultiplied alpha: the shapes hide the housing behind them, the glow is added on top
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _EdgeColor;
                float4 _FillColor;
                float _LineWidth;
                float _GlowWidth;
                float _GlowStrength;
                float _PulseAmount;
                float _PulseSpeed;
                float _FadeStart;
                float _FadeEnd;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fade : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float fade = saturate((_FadeEnd - distance(GetCameraPositionWS(), positionWS)) / max(_FadeEnd - _FadeStart, 0.001));
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.fade = fade * fade;
                return output;
            }

            //FRAG-BEGIN
            float4 VentLook(float2 uv, float time)
            {
                // x = -0.5 to 0.5 across, y = 0 at the mouth, going down to 0.5
                float2 p = float2(uv.x - 0.5, (1.0 - uv.y) * 0.5);

                // the funnel: wide at the mouth, narrow at the bottom (negative = inside)
                float2 sideNormal = normalize(float2(0.18, 0.16));
                float funnel = max(dot(float2(abs(p.x) - 0.36, p.y - 0.02), sideNormal), max(0.02 - p.y, p.y - 0.2));

                // the 4 vents
                float vx = abs(abs(p.x) - 0.2) - 0.1;
                float vents = max(abs(vx) - 0.055, abs(p.y - 0.35) - 0.05);

                float d = min(funnel, vents);
                float aa = max(fwidth(d), 0.0005);
                float inside = 1.0 - smoothstep(-aa, aa, d);
                float edge = 1.0 - smoothstep(_LineWidth * 0.5 - aa, _LineWidth * 0.5 + aa, abs(d + _LineWidth * 0.5));
                float glow = exp(-max(d, 0.0) / max(_GlowWidth, 0.001)) * _GlowStrength * (1.0 - inside);

                // no hard cut at the border of the quad
                glow *= saturate(min(0.5 - abs(p.x), min(p.y, 0.5 - p.y)) / 0.04);

                float pulse = 1.0 - _PulseAmount * (0.5 + 0.5 * sin(time * _PulseSpeed));
                float3 light = (_FillColor.rgb * inside + _EdgeColor.rgb * (edge + glow)) * pulse;
                return float4(light, inside);
            }
            //FRAG-END

            float4 frag(Varyings input) : SV_Target
            {
                float4 look = VentLook(input.uv, _Time.y);
                return float4(look.rgb * input.fade, look.a);
            }
            ENDHLSL
        }
    }
}
