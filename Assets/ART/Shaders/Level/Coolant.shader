// Coolant: a see-through pool with a bright wavy surface line and slow horizontal bands.
// USE IT ON: the Quad of a WaterZone.
Shader "Elemento/Coolant"
{
    Properties
    {
        _Color ("Body Color (alpha = opacity)", Color) = (0.05, 0.35, 0.8, 0.18)
        [HDR] _LineColor ("Surface Line (HDR)", Color) = (0.6, 1.8, 3, 1)
        _LineWidth ("Surface Line Width (world units)", Range(0.02, 0.3)) = 0.08
        _WaveHeight ("Wave Height (world units)", Range(0, 0.4)) = 0.12
        _WaveSpeed ("Wave Speed", Range(0, 6)) = 2
        _BandStrength ("Bands Strength", Range(0, 1)) = 0.15
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _LineColor;
                float _LineWidth;
                float _WaveHeight;
                float _WaveSpeed;
                float _BandStrength;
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
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // height of the quad in world units
                float height = length(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21));

                float time = _Time.y * _WaveSpeed;
                float wave = sin(input.positionWS.x * 2.2 + time) * _WaveHeight * 0.5;

                // distance under the wavy surface
                float depth = (1.0 - input.uv.y) * height - _WaveHeight + wave;
                clip(depth);

                float surface = 1.0 - saturate(depth / _LineWidth);
                float band = pow(saturate(sin(input.positionWS.y * 4.0 - time * 0.6 + sin(input.positionWS.x))), 8.0);

                float3 color = _Color.rgb + _LineColor.rgb * (surface + band * _BandStrength);
                float alpha = saturate(_Color.a + surface + band * _BandStrength * 0.3);

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
