// IsotopeBall: shows the picture of a ball (IsotopesStage) on the page ISOTOPES of the player menu.
// Same rules as BallPicture (the ball shaders ADD light and hide what is behind; an overlay canvas has no Bloom),
// plus: grey and dim, for the skins that are not bought yet.
Shader "Elemento/UI/IsotopeBall"
{
    Properties
    {
        [PerRendererData] _MainTex ("Picture", 2D) = "black" {}
        _Exposure ("Brightness", Range(0, 2)) = 1
        _HotWhite ("White in the brightest parts", Range(0, 1)) = 0.35
        _Grey ("Grey (0 = colour, 1 = grey)", Range(0, 1)) = 0
        _GreyTint ("Colour of the grey", Color) = (0.85, 0.93, 1, 1)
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

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Exposure;
                float _HotWhite;
                float _Grey;
                float4 _GreyTint;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float4 ball = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                float cover = saturate(ball.a);
                float3 light = max(ball.rgb, 0.0);

                // grey first: a very bright colour must not become white
                float grey = dot(light, float3(0.2126, 0.7152, 0.0722));
                grey = grey / (1.0 + grey * 0.6);
                light = lerp(light, grey * _GreyTint.rgb, _Grey) * _Exposure;

                // brighter than the screen: keep the colour, with a little white in the hottest parts
                float top = max(light.r, max(light.g, light.b));
                light /= max(top, 1.0);
                light = lerp(light, 1.0, saturate((top - 1.0) / 3.0) * _HotWhite * cover);
                return half4(light, cover) * IN.color.a;   // the fade of the page
            }
            ENDHLSL
        }
    }
}
