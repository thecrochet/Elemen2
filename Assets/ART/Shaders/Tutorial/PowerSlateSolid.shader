// PowerSlateSolid: the solid pieces that turn around the ball on the power slate: rocks (Earth), glowing embers (Fire) and water drops (Water).
// A dark (or watery) body, lit by the glowing ball in the middle, with a bright edge in the power colour. No scene light needed.
// _Color (the power colour), _Fade (0..1) and _BallPosition are set by PowerSlate.cs on its own copy of the material.
// SRP Batcher: every property is inside UnityPerMaterial.
Shader "Elemento/Tutorial/PowerSlateSolid"
{
    Properties
    {
        [HDR] _Color ("Power color (set by the script)", Color) = (0.4, 2.4, 0.7, 1)
        _BodyColor ("Body color", Color) = (0.06, 0.07, 0.065, 1)
        _Opacity ("Opacity of the body", Range(0, 1)) = 1
        _BallLight ("Light received from the ball", Range(0, 3)) = 0.7
        _RimPower ("Edge: thinness", Range(0.5, 8)) = 3
        _RimStrength ("Edge: strength", Range(0, 3)) = 0.6
        _Shine ("White shine (drops)", Range(0, 4)) = 0
        _Ember ("Burning cracks (embers)", Range(0, 3)) = 0
        _EmberScale ("Size of the cracks (higher = smaller)", Range(1, 20)) = 6
        _Fade ("Fade (set by the script)", Range(0, 1)) = 1
        _BallPosition ("Ball position (set by the script)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _BodyColor;
                float _Opacity;
                float _BallLight;
                float _RimPower;
                float _RimStrength;
                float _Shine;
                float _Ember;
                float _EmberScale;
                float _Fade;
                float4 _BallPosition;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionOS : TEXCOORD2; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionOS = IN.positionOS.xyz;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 toEye = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float3 toBall = normalize(_BallPosition.xyz - IN.positionWS + 1e-4);

                float fromBall = saturate(dot(n, toBall));
                float fromAbove = saturate(dot(n, normalize(float3(-0.3, 0.8, -0.5)))) * 0.5 + 0.5;
                float rim = pow(1.0 - saturate(dot(n, toEye)), _RimPower) * _RimStrength;

                // a small white window reflection, top left (UNITY_MATRIX_V: right and up of the camera)
                float3 lightDir = normalize(toEye + UNITY_MATRIX_V[1].xyz * 0.7 - UNITY_MATRIX_V[0].xyz * 0.6);
                float shine = pow(saturate(dot(n, normalize(lightDir + toEye))), 60.0) * _Shine;

                // embers: burning veins that cross the coal and breathe slowly (three waves mixed, no texture)
                float3 q = IN.positionOS * _EmberScale;
                float veins = sin(q.x * 1.7 + sin(q.y * 2.3 + q.z)) + sin(q.y * 2.1 + sin(q.z * 1.9 + q.x * 1.3));
                float burn = pow(saturate(1.0 - abs(veins) * 0.9), 2.0) * (0.75 + 0.25 * sin(_Time.y * 4.0 + q.x * 2.0));

                float3 color = _BodyColor.rgb * fromAbove + _Color.rgb * (fromBall * fromBall * _BallLight + rim) + shine
                             + (_Color.rgb + float3(0.0, 0.25, 0.0) * _Color.r) * (burn * _Ember);
                float alpha = saturate(_Opacity + rim + shine) * _Fade;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
