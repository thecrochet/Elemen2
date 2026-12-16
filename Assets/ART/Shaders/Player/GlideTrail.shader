// GlideTrail: the thin glowing ribbons behind the sail tips and the ball, and the sail lines.
// Pure light (additive): a bright core that softens to the sides. No textures.
//
// _TrailColor is set every frame by the GlideSail script (same colour as the sail).
// The fade along the ribbon comes from the Trail Renderer's colour gradient (vertex colour).
Shader "Elemento/Player/GlideTrail"
{
    Properties
    {
        [HDR] _TrailColor ("Trail Color (set by the GlideSail script)", Color) = (1.6, 1.9, 2.0, 1)
        _Brightness ("Brightness", Range(0, 4)) = 1.4
        _CoreSharpness ("Core Sharpness (higher = thinner bright line)", Range(0.5, 8)) = 2.5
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
            Name "Trail"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _TrailColor;
                float _Brightness;
                float _CoreSharpness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                return OUT;
            }

            float4 frag(Varyings IN) : SV_Target
            {
                // across the ribbon: 1 in the middle, 0 at the sides
                float across = 1.0 - abs(IN.uv.y * 2.0 - 1.0);
                float core = pow(saturate(across), _CoreSharpness);

                float3 light = _TrailColor.rgb * IN.color.rgb * IN.color.a * core * _Brightness;
                return float4(light, 0.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
