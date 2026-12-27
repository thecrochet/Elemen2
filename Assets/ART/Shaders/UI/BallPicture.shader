// BallPicture: shows the picture of a ball (FileBalls) in the menu.
// The ball shaders ADD light and hide what is behind (Blend One OneMinusSrcAlpha), so their picture must be put on the
// screen the same way: a normal UI image would make the glass and the lightning too dark.
// Very bright colors are brought back to the screen here, because an overlay canvas has no Bloom.
Shader "Elemento/UI/BallPicture"
{
    Properties
    {
        [PerRendererData] _MainTex ("Picture", 2D) = "black" {}
        _Exposure ("Brightness", Range(0, 2)) = 1
        _HotWhite ("White in the brightest parts", Range(0, 1)) = 0.35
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
                float3 light = max(ball.rgb, 0.0) * _Exposure;
                // brighter than the screen: keep the color, with a little white in the hottest parts
                float top = max(light.r, max(light.g, light.b));
                light /= max(top, 1.0);
                light = lerp(light, 1.0, saturate((top - 1.0) / 3.0) * _HotWhite * saturate(ball.a));
                return half4(light, saturate(ball.a)) * IN.color.a;   // the fade of the row
            }
            ENDHLSL
        }
    }
}
