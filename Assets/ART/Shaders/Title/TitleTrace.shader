// TitleTrace: the lines of the world reveal, drawn ON like a pen (TitleTrace.cs builds the mesh ONCE).
// Every piece is a straight line from A to B that starts growing at its own time and grows at a constant speed; its tip
// carries a bright head while it grows. Only _TraceTime changes while it plays.
//   uv0: xy = this pixel along the piece (from A) and across it (canvas units)
//   uv1: x = length, y = start time, z = time to grow, w = style (0 outer, 1 inner, 2 faint, 3 tick, 4 dot)
//   uv2: x = 1 for a lead-in line from the level, y = how far the light reaches (the edge of the quad)
// The 5 styles are the same light as the TitleFrame shader (TitleCommon.hlsl), with its width, glow and colours
// (TitleTrace.cs copies them from M_Title_Frame), so the HUB frame can take over without a jump.
// Pure light, kept with "max" so the pieces meeting at a corner do not get brighter.
Shader "Elemento/Title/TitleTrace"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite (unused, the UI needs it)", 2D) = "white" {}
        [Header(Copied from M_Title_Frame at run time)]
        _LineWidth ("Line width (canvas units)", Float) = 2
        _Glow ("Glow reach", Float) = 14
        _GlowStrength ("Glow strength", Range(0, 2)) = 0.2
        _LineColor ("Neon colour", Color) = (0, 0.898, 1, 1)
        _CoreColor ("Hot core colour", Color) = (0.91, 1, 1, 1)
        _AxisAlpha ("Crosshair strength", Range(0, 1)) = 0.22
        _TickAlpha ("Ticks strength", Range(0, 1)) = 0.55

        [Header(Set by TitleTrace.cs)]
        _HeadGlow ("Head glow", Range(0, 4)) = 1.5
        _HeadSize ("Head size (canvas units)", Float) = 10
        _TraceTime ("Trace clock (seconds)", Float) = 1000
        _Alpha ("Strength (0..1)", Range(0, 1)) = 1
        _LeadAlpha ("Lead-in lines strength (0..1)", Range(0, 1)) = 1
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
                float _AxisAlpha;
                float _TickAlpha;
                float _HeadGlow;
                float _HeadSize;
                float _TraceTime;
                float _Alpha;
                float _LeadAlpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 uv2 : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 local : TEXCOORD0;        // along, across
                float drawn : TEXCOORD1;         // how much of the piece is drawn (canvas units)
                float growing : TEXCOORD2;       // 1 while the tip moves
                nointerpolation float style : TEXCOORD3;
                float strength : TEXCOORD4;      // fades: lead-in, dot light-up, alpha
                float reach : TEXCOORD5;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.local = IN.uv0.xy;

                float pieceLength = IN.uv1.x;
                float start = IN.uv1.y;
                float duration = max(IN.uv1.z, 1e-4);
                float k = saturate((_TraceTime - start) / duration);
                float begun = step(start, _TraceTime);

                OUT.drawn = pieceLength * k;
                OUT.growing = begun * step(k, 0.999);
                OUT.style = IN.uv1.w;
                OUT.reach = IN.uv2.y;

                float strength = begun * _Alpha * lerp(1.0, _LeadAlpha, IN.uv2.x);
                if (IN.uv1.w > 3.5) strength *= k;                  // a dot lights up
                OUT.strength = strength;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                if (IN.strength <= 0.0) return half4(0, 0, 0, 0);

                // distance to the drawn part of the piece (A .. tip)
                float u = IN.local.x;
                float v = IN.local.y;
                float d = length(float2(max(max(-u, u - IN.drawn), 0.0), v));

                int style = (int)round(IN.style);
                half3 light;
                float headScale = 1.0;
                if (style == 0)
                    light = NeonTube(d, _LineWidth, _Glow, _LineColor.rgb, _CoreColor.rgb, _GlowStrength);
                else if (style == 1)
                    light = NeonTube(d, _LineWidth * 0.8, _Glow * 0.8, _LineColor.rgb, _CoreColor.rgb, _GlowStrength) * 0.8;
                else if (style == 2)
                {
                    light = NeonTube(d, 1.0, _Glow * 0.35, _LineColor.rgb, _LineColor.rgb, 0.3) * _AxisAlpha;
                    headScale = 0.5;
                }
                else if (style == 3)
                {
                    light = NeonTube(d, 1.1, 3.0, _LineColor.rgb, _LineColor.rgb, 0.25) * _TickAlpha;
                    headScale = 0.3;
                }
                else
                {
                    light = _CoreColor.rgb * exp(-d / 4.0) * 0.9;
                    headScale = 0.0;
                }

                // the bright head at the tip while it grows
                float tip = length(float2(u - IN.drawn, v));
                float head = IN.growing * _HeadGlow * headScale * exp(-tip / max(_HeadSize, 0.5));
                light += (_CoreColor.rgb * 0.7 + _LineColor.rgb * 0.3) * head;

                // the light ends at zero before the edge of the quad: no box shows
                light *= (1.0 - smoothstep(IN.reach * 0.7, IN.reach, d)) * IN.strength;
                return half4(light, 0.0);
            }
            ENDHLSL
        }
    }
}
