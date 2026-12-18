// HeldOrbDot: the small glowing dot that circles the ball while it holds an orb, and its short trail.
// Pure light (additive), no textures. The colour of each dot is set by the HeldOrbDots script
// (one material for all dots). The trail material ticks "Use Trail Colour": its colour then comes from the
// Trail Renderer's gradient (vertex colour), which the script also sets.
//
// MATERIALS (made by GameObject > Elemento > Player > Held Orb Dots):
//   M_HeldOrbDot   (Use Trail Colour OFF)
//   M_HeldOrbTrail (Use Trail Colour ON)
Shader "Elemento/Player/HeldOrbDot"
{
    Properties
    {
        [HDR] _Color ("Colour (HDR, the script sets it per dot)", Color) = (2, 2, 2, 1)
        [Toggle] _UseVertexColor ("Use Trail Colour (ON for the trail material)", Float) = 0
        _CoreWhite ("White-hot Core (dot only)", Range(0, 1)) = 0.5
        _Brightness ("Brightness", Range(0, 4)) = 1.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Dot"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _UseVertexColor;
                float _CoreWhite;
                float _Brightness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float3 normalWS   : TEXCOORD0;
                float3 viewWS     : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.color = IN.color;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewWS = GetWorldSpaceViewDir(positionWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 colour = _Color.rgb * _Brightness;

                if (_UseVertexColor > 0.5)
                {
                    // the trail: the gradient's colour, fading by its alpha
                    colour *= IN.color.rgb * IN.color.a;
                    return half4(colour, 1);
                }

                // the dot: brighter in the middle, softer on the edge, with a white-hot core
                float facing = saturate(dot(normalize(IN.normalWS), normalize(IN.viewWS)));
                float core = facing * facing;
                colour *= 0.45 + 0.55 * core;
                float peak = max(colour.r, max(colour.g, colour.b));
                colour = lerp(colour, peak.xxx, core * core * _CoreWhite);

                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
