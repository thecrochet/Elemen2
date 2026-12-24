// ElevatorArrow: a small neon sign with chevrons (>>>) showing where an elevator platform will go.
// A wave of light runs through the chevrons, back to front, so the direction reads at a glance.
// The arrows point along the +X (red arrow) of the quad: the MovingPlatform script turns the quad for you.
// The size comes from the object scale, the strokes keep their thickness (all values are in world units).
//
// "Boost" (0..1) is set by the MovingPlatform script: 0 = waiting, it rises while the platform shakes
// before leaving (faster, brighter wave), and calms down during the ride. You never set it yourself.
//
// "Fit Size" (climb slope sign): 0 = every value is in world units (the elevator). 1 = every value is a fraction of
// the quad, so the same material looks right on a small and on a big slope.
//
// USE IT ON: a SQUARE Quad (no collider), child of the platform's "Arrow" pivot.
// Keep it square: the arrow can turn 90 degrees (elevator going up) and must still fit the platform.
Shader "Elemento/ElevatorArrow"
{
    Properties
    {
        [Header(Colors)]
        [HDR] _Color ("Arrow Color (HDR)", Color) = (2.4, 1.5, 0.15, 1)
        [HDR] _HotColor ("Hot Core Color (HDR, center of a lit chevron)", Color) = (6, 5, 2.5, 1)
        _IdleLevel ("Unlit Chevron Brightness", Range(0, 1)) = 0.22

        [Header(Chevrons)]
        _Count ("Number Of Chevrons", Range(1, 4)) = 3
        _Spacing ("Distance Between Chevrons (world units)", Range(0.05, 0.6)) = 0.2
        _ArrowHeight ("Chevron Height (world units)", Range(0.1, 1)) = 0.46
        _Sharpness ("Chevron Depth (bigger = pointier)", Range(0.1, 1.5)) = 0.55
        _Thickness ("Stroke Thickness (world units)", Range(0.01, 0.2)) = 0.065

        [Header(Light wave)]
        _Speed ("Wave Speed (waves per second)", Range(0, 4)) = 0.9
        _Falloff ("Wave Sharpness (bigger = shorter flash)", Range(1, 12)) = 4.5
        _BoostSpeed ("Extra Speed When Boosted (x)", Range(0, 6)) = 2.5
        _BoostGlow ("Extra Brightness When Boosted (x)", Range(0, 3)) = 0.8

        [Header(Glow)]
        _GlowWidth ("Glow Width (world units)", Range(0.005, 0.3)) = 0.06
        _GlowStrength ("Glow Strength", Range(0, 2)) = 0.7

        [Header(Sign panel)]
        _PanelColor ("Panel Color (behind the arrows)", Color) = (0.03, 0.025, 0.05, 1)
        _PanelOpacity ("Panel Opacity (0 = arrows only)", Range(0, 1)) = 0.9
        _CornerRadius ("Panel Corner Radius (world units)", Range(0, 0.4)) = 0.12
        [HDR] _BorderColor ("Panel Border Color (HDR)", Color) = (1.2, 0.7, 0.08, 1)
        _BorderWidth ("Panel Border Width (world units, 0 = none)", Range(0, 0.05)) = 0.018

        [Header(Scaling)]
        _FitSize ("Fit Size (0 = world units, 1 = scales with the quad)", Range(0, 1)) = 0

        // set by the MovingPlatform script, leave it at 0
        [HideInInspector] _Boost ("Boost", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            // premultiplied alpha: the dark panel hides what is behind, the light is added on top
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _HotColor;
                float4 _PanelColor;
                float4 _BorderColor;
                float _IdleLevel;
                float _Count;
                float _Spacing;
                float _ArrowHeight;
                float _Sharpness;
                float _Thickness;
                float _Speed;
                float _Falloff;
                float _BoostSpeed;
                float _BoostGlow;
                float _GlowWidth;
                float _GlowStrength;
                float _PanelOpacity;
                float _CornerRadius;
                float _BorderWidth;
                float _Boost;
                float _FitSize;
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
                float2 size : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;

                float3 axisX = float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20);
                float3 axisY = float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21);
                output.size = float2(length(axisX), length(axisY));
                return output;
            }

            // distance from p to the segment a-b (gives strokes with ROUNDED ends)
            float SdSegment(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a;
                float2 ba = b - a;
                float h = saturate(dot(pa, ba) / dot(ba, ba));
                return length(pa - ba * h);
            }

            // distance to a rounded rectangle (negative inside)
            float SdRoundBox(float2 p, float2 halfSize, float radius)
            {
                float2 q = abs(p) - halfSize + radius;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;
            }

            float4 frag(Varyings input) : SV_Target
            {
                // position in world units, (0,0) = the middle of the quad
                // (with Fit Size, the quad counts as 1 x 1 whatever its real size, so the whole drawing scales with it)
                float2 quadSize = _FitSize > 0.001 ? float2(_FitSize, _FitSize) : input.size;
                float2 p = (input.uv - 0.5) * quadSize;
                float2 halfSize = quadSize * 0.5;

                float boost = saturate(_Boost);
                float speed = _Speed * (1.0 + boost * _BoostSpeed);
                float bright = 1.0 + boost * _BoostGlow;

                // ---------- SIGN PANEL ----------
                float panelD = SdRoundBox(p, halfSize - 0.005, min(_CornerRadius, min(halfSize.x, halfSize.y)));
                float aaP = fwidth(panelD) + 0.0001;
                float panelMask = 1.0 - smoothstep(-aaP, aaP, panelD);
                float border = _BorderWidth > 0.0001
                    ? (1.0 - smoothstep(_BorderWidth * 0.5 - aaP, _BorderWidth * 0.5 + aaP, abs(panelD + _BorderWidth * 0.5)))
                    : 0.0;

                // ---------- CHEVRONS ----------
                int count = (int)round(_Count);
                float halfH = _ArrowHeight * 0.5;
                float depth = halfH * _Sharpness;
                float t = _Time.y * speed;

                float3 light = 0;

                [unroll(4)]
                for (int i = 0; i < 4; i++)
                {
                    // chevrons past the Count are computed but switched off (no branch: keeps the edges smooth)
                    float on = i < count ? 1.0 : 0.0;

                    // chevron 0 is the one at the back, the last one is the front
                    float cx = (i - (count - 1) * 0.5) * _Spacing;
                    float2 tip = float2(cx + depth * 0.5, 0.0);
                    float2 armA = float2(cx - depth * 0.5, halfH);
                    float2 armB = float2(cx - depth * 0.5, -halfH);

                    float d = min(SdSegment(p, tip, armA), SdSegment(p, tip, armB)) - _Thickness * 0.5;
                    float aa = fwidth(d) + 0.0001;

                    float core = 1.0 - smoothstep(-aa, aa, d);
                    float inner = 1.0 - smoothstep(-aa, aa, d + _Thickness * 0.3);
                    float glow = exp(-max(d, 0.0) / max(_GlowWidth, 0.001)) * _GlowStrength;

                    // the wave reaches the back chevron first, then the next ones: it travels forward
                    float phase = frac(t - (float)i / max((float)count, 1.0));
                    float wave = exp(-phase * _Falloff);
                    float level = lerp(_IdleLevel, 1.0, wave);

                    light += _Color.rgb * (core + glow * 0.6) * level * bright * on;
                    light += (_HotColor.rgb - _Color.rgb) * inner * wave * bright * on;
                }

                // keep the glow inside the quad (no hard cut at its edges)
                float edge = saturate(-panelD / 0.04);
                light *= edge;

                // ---------- COMBINE (premultiplied alpha) ----------
                float panelAlpha = panelMask * _PanelOpacity;
                float3 color = _PanelColor.rgb * panelAlpha;
                color += light;
                color += _BorderColor.rgb * border * (0.7 + 0.3 * bright);

                return float4(color, saturate(panelAlpha + border));
            }
            ENDHLSL
        }
    }
}
