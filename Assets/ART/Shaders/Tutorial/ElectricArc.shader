// ElectricArc: a thin electric filament. Pure light (black = nothing), a white-hot line with a small soft glow on both sides.
// The shape (jagged ribbon that faces the camera) is built by ElectricArcs.cs. This shader only draws the light across the ribbon.
// Queue "Transparent-1": drawn just before the level blocks, which then cover it (an arc between props stays BEHIND the floor and the ball).
//   uv.x = -1 to 1 across the ribbon (0 = the middle of the filament),  uv.y = brightness of this point
Shader "Elemento/Tutorial/ElectricArc"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (1.5, 2.9, 3.8, 1)
        _WhiteHot ("White-Hot Amount of the line", Range(0, 1)) = 0.6
        _Core ("Line Width (part of the ribbon)", Range(0.02, 1)) = 0.125
        _GlowStrength ("Soft Glow Strength", Range(0, 1)) = 0.12
        _GlowFall ("Soft Glow Falloff (high = tight)", Range(1, 12)) = 4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-1" "IgnoreProjector" = "True" }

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
                float _WhiteHot;
                float _Core;
                float _GlowStrength;
                float _GlowFall;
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

            half4 frag(Varyings IN) : SV_Target
            {
                float away = abs(IN.uv.x);
                float aa = fwidth(IN.uv.x);

                float core = 1.0 - smoothstep(_Core - aa, _Core + aa, away);
                float edge = saturate(1.0 - away);                              // the border of the ribbon stays black
                float glow = exp(-away * _GlowFall) * edge * _GlowStrength;

                float3 white = max(_Color.r, max(_Color.g, _Color.b)).xxx;
                float3 rgb = lerp(_Color.rgb, white, _WhiteHot) * core + _Color.rgb * glow;
                return half4(rgb * IN.uv.y, 1);
            }
            ENDHLSL
        }
    }
}
