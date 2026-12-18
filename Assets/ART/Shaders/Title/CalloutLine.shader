// CalloutLine: the thin line of the hint callout (CalloutPrompt.cs): a small dot on the edge of the ball, a diagonal,
// then a horizontal part under the label. One quad around the ball, the line is computed per pixel.
// All points are in canvas units (1 unit = 1 pixel at 1080 p) from the middle of the quad (= the middle of the ball).
// Overlay canvas = no bloom there, so the soft glow is drawn here.
Shader "Elemento/Title/CalloutLine"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite (unused, the UI needs it)", 2D) = "white" {}
        _LineWidth ("Line width (canvas units)", Range(0.5, 6)) = 1.6
        _Glow ("Glow reach", Range(1, 30)) = 7
        _GlowStrength ("Glow strength", Range(0, 1)) = 0.11
        _DotRadius ("Dot radius", Range(0, 10)) = 3.2

        [Header(Set by CalloutPrompt.cs)]
        _Color ("Line colour", Color) = (0.55, 0.93, 1, 0.75)
        _Size ("Quad size", Vector) = (600, 600, 0, 0)
        _Start ("xy = dot, zw = elbow", Vector) = (20, 20, 70, 80)
        _End ("xy = end of the line", Vector) = (200, 80, 0, 0)
        _Drawn ("Drawn part (0..1)", Range(0, 1)) = 1
        _Alpha ("Strength (0..1)", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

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
                float _LineWidth;
                float _Glow;
                float _GlowStrength;
                float _DotRadius;
                half4 _Color;
                float4 _Size;
                float4 _Start;
                float4 _End;
                float _Drawn;
                float _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 p : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.p = (IN.uv - 0.5) * _Size.xy;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 a = _Start.xy;
                float2 b = _Start.zw;
                float2 c = _End.xy;

                // how far the pen has gone along dot -> elbow -> end
                float first = max(length(b - a), 1e-3);
                float second = max(length(c - b), 1e-3);
                float pen = _Drawn * (first + second);

                float d = TitleSegment(IN.p, a, a + (b - a) * saturate(pen / first));
                if (pen > first)
                    d = min(d, TitleSegment(IN.p, b, b + (c - b) * saturate((pen - first) / second)));

                d = min(d, max(length(IN.p - a) - _DotRadius, 0.0));   // the dot is part of the same shape: one even glow

                float half_w = _LineWidth * 0.5;
                float solid = 1.0 - smoothstep(half_w - 0.6, half_w + 0.6, d);
                float glow = exp(-d / max(_Glow, 0.01)) * _GlowStrength;
                glow *= 1.0 - smoothstep(_Glow * 3.0, _Glow * 4.0, d);   // ends at zero: the quad never shows

                float strength = _Alpha * _Color.a * step(1e-4, _Drawn);
                return half4(_Color.rgb * (solid + glow) * strength, solid * strength);
            }
            ENDHLSL
        }
    }
}
