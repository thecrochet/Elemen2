// ShopVeil: the dark room of the skin shop (ISO.EXE) while a skin is being stabilized.
// It covers the whole picture and darkens everything already drawn, whatever its shader. What must stay bright
// (the ball, the gold orbits, the sparks) is drawn after it: ShopSynthesis gives them a bigger Sorting Order.
// USE IT ON: Unity's Quad, placed on the ball. Its size does not matter: it always fills the screen.
Shader "Elemento/Hub/ShopVeil"
{
    Properties
    {
        _Amount ("Amount (0 = nothing, 1 = black)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend Zero SrcColor
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Amount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = float4(IN.positionOS.xy * 2.0, UNITY_NEAR_CLIP_VALUE, 1.0);   // Unity's quad goes from -0.5 to 0.5
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // the picture is in linear light: without this, 60 % would hardly look darker
                return half4(pow(saturate(1.0 - _Amount), 2.2).xxx, 1.0);
            }
            ENDHLSL
        }
    }
}
