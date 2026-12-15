// TitleTrace: the lines that run along the lit route, then straighten into the title frame (TitleTrace.cs builds the mesh ONCE).
// Every short piece of line knows two places: where it lies on the route, and where it lies on the frame.
// The shader moves it from one to the other with _Morph, so nothing is rebuilt on the CPU while it moves.
//   uv3: x = side (-1 / +1), y = end of the piece (-1 start / +1 end), z = place along the line (0..1), w = 0 outer / 1 inner
//   uv1: xy = position on the route, zw = position on the frame (0..1 of the screen)
//   uv2: xy = direction on the route, zw = direction on the frame (in pixels, normalized)
// Pure light, kept with "max" so crossing lines do not get brighter. Same tube look as TitleFrame (TitleCommon.hlsl).
Shader "Elemento/Title/TitleTrace"
{
    Properties
    {
        _LineWidth ("Line width (canvas units)", Float) = 2
        _Glow ("Glow reach", Float) = 14
        _GlowStrength ("Glow strength", Range(0, 2)) = 0.45
        _LineColor ("Neon colour", Color) = (0, 0.898, 1, 1)
        _CoreColor ("Hot core colour", Color) = (0.91, 1, 1, 1)
        _Stagger ("Morph sweep (0 = all at once)", Range(0, 2)) = 0.6
        _InnerDelay ("Inner line starts later by", Range(0, 0.5)) = 0.12

        [Header(Animated by TitleTrace.cs)]
        _Draw ("Drawn along the route (0..1)", Range(0, 1)) = 1
        _Morph ("Route -> frame (0..1)", Range(0, 1)) = 0
        _Alpha ("Strength (0..1)", Range(0, 1)) = 1
        _RectSize ("Graphic size (canvas units)", Vector) = (1920, 1080, 0, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One One
        BlendOp Max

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
                half4 _LineColor;
                half4 _CoreColor;
                float _Stagger;
                float _InnerDelay;
                float _Draw;
                float _Morph;
                float _Alpha;
                float4 _RectSize;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv3 : TEXCOORD3;
                float4 uv1 : TEXCOORD1;
                float4 uv2 : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float across : TEXCOORD0;
                float shown : TEXCOORD1;
                float head : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float side = IN.uv3.x;
                float along = IN.uv3.y;
                float place = IN.uv3.z;
                float loop = IN.uv3.w;

                // the left of the route straightens first, the line sweeps across the screen; the inner line follows
                float m = saturate(_Morph * (1.0 + _Stagger + _InnerDelay) - place * _Stagger - loop * _InnerDelay);
                float k = m * m * m * (m * (m * 6.0 - 15.0) + 10.0);

                float2 onScreen = lerp(IN.uv1.xy, IN.uv1.zw, k);
                float2 local = (onScreen - 0.5) * _RectSize.xy;
                float2 dir = lerp(IN.uv2.xy, IN.uv2.zw, k);
                dir = dir / max(length(dir), 1e-4);
                float2 normal = float2(-dir.y, dir.x);

                float reach = _LineWidth * 0.5 + _Glow * 3.0;
                local += normal * side * reach + dir * along * reach * 0.5;

                OUT.positionCS = TransformObjectToHClip(float3(local, 0.0));
                OUT.across = side * reach;
                OUT.shown = saturate((_Draw - place) * 80.0);
                OUT.head = exp(-max(_Draw - place, 0.0) * 25.0) * (1.0 - k) * step(_Draw, 0.999);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float d = abs(IN.across);
                half3 light = NeonTube(d, _LineWidth * (1.0 + IN.head), _Glow, _LineColor.rgb, _CoreColor.rgb, _GlowStrength * (1.0 + IN.head * 2.0));
                light *= IN.shown * _Alpha;
                return half4(light, 0.0);
            }
            ENDHLSL
        }
    }
}
