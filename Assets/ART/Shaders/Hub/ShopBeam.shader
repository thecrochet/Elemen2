// ShopBeam: the soft column of light above the skin shop's chip.
// USE IT ON: Unity's default Cylinder. Nothing moves by script: the small lines that rise are in the shader.
// Always lit: it does not follow the darkness of the hub.
Shader "Elemento/Hub/ShopBeam"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (0.12, 0.85, 1.1, 1)
        _Strength ("Strength", Range(0, 2)) = 0.35
        _Taper ("Wider At The Top (0 = straight)", Range(0, 2)) = 0.4
        _FadeUp ("Fades Toward The Top", Range(0.2, 5)) = 1.6
        _Softness ("Soft Sides", Range(0.5, 6)) = 1.6

        [Header(Rising lines)]
        _LineAmount ("Line Strength", Range(0, 1)) = 0.25
        _LineCount ("Lines Along The Height", Float) = 7
        _LineSpeed ("Rise Speed", Float) = 0.25

        [HideInInspector] _ExtraTime ("Extra Time", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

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
                float _Strength;
                float _Taper;
                float _FadeUp;
                float _Softness;
                float _LineAmount;
                float _LineCount;
                float _LineSpeed;
                float _ExtraTime;   // sent by ShopStage: the clock of Unity stops while the shop is open
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 height     : TEXCOORD2;   // x = 0 at the bottom, 1 at the top. y = 1 on a cap
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float h = saturate(IN.positionOS.y * 0.5 + 0.5);   // Unity's cylinder goes from -1 to 1
                float3 p = IN.positionOS.xyz;
                p.xz *= 1.0 + h * _Taper;

                OUT.positionWS = TransformObjectToWorld(p);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.height = float2(h, step(0.5, abs(IN.normalOS.y)));
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                clip(0.5 - IN.height.y);   // no lids

                float3 toCamera = normalize(GetCameraPositionWS() - IN.positionWS);
                float side = pow(abs(dot(normalize(IN.normalWS), toCamera)) + 1e-4, _Softness);
                float up = pow(max(1.0 - IN.height.x, 0.0) + 1e-4, _FadeUp);

                float wave = abs(frac(IN.height.x * _LineCount - (_Time.y + _ExtraTime) * _LineSpeed * _LineCount) - 0.5) * 2.0;
                float lines = smoothstep(0.9, 1.0, wave) * _LineAmount;

                return half4(_Color.rgb * _Strength * side * up * (1.0 + lines * 3.0), 0.0);
            }
            ENDHLSL
        }
    }
}
