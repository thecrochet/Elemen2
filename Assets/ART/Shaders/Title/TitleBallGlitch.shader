// TitleBallGlitch: the shell that makes the real ball "materialize" on the title floor (a sphere a little bigger than it).
// Dark teal core with a bright cyan / white rim (Fresnel), it builds up from the bottom in scan lines, with horizontal
// glitch slices that jump sideways. TitleScreen.cs sets on its own copy of the material:
//   _Appear (0..1) how much of the shell is built, _Glitch (0..1) the jumping slices (0 when Flashes is OFF), _Fade (0..1).
// SRP Batcher: every property is inside UnityPerMaterial.
Shader "Elemento/Title/TitleBallGlitch"
{
    Properties
    {
        _CoreColor ("Core colour", Color) = (0.024, 0.176, 0.208, 1)
        [HDR] _RimColor ("Rim colour (HDR)", Color) = (0.6, 2.6, 3, 1)
        _RimPower ("Rim sharpness", Range(0.5, 8)) = 2.5
        _Slices ("Glitch slices", Float) = 14
        _Appear ("Built (0..1, set by the script)", Range(0, 1)) = 1
        _Glitch ("Glitch (0..1, set by the script)", Range(0, 1)) = 0
        _Fade ("Fade (0..1, set by the script)", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                float4 _RimColor;
                float _RimPower;
                float _Slices;
                float _Appear;
                float _Glitch;
                float _Fade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                float height : TEXCOORD2;
            };

            float Hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 p = IN.positionOS.xyz;

                // glitch: some horizontal slices jump sideways, a new pattern 24 times a second
                float slice = floor((p.y + 0.5) * _Slices);
                float tick = floor(_Time.y * 24.0);
                float r = Hash(slice * 7.13 + tick);
                p.x += (Hash(slice + tick * 3.1) - 0.5) * 0.6 * _Glitch * step(0.72, r);

                float3 positionWS = TransformObjectToWorld(p);
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewWS = GetWorldSpaceViewDir(positionWS);
                OUT.height = IN.positionOS.y + 0.5;   // 0 at the bottom of the unit sphere, 1 at the top
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewWS);
                float rim = pow(1.0 - saturate(dot(n, v)), _RimPower);

                // built from the bottom up, the top edge of what is built is a bright scan line
                float edge = _Appear * 1.15 - 0.075;
                float built = step(IN.height, edge);
                float scan = exp(-abs(IN.height - edge) * 40.0) * (1.0 - step(1.0, _Appear));
                // fine scan lines across the shell while it builds
                float lines = lerp(1.0, 0.65 + 0.35 * step(0.5, frac(IN.height * 60.0)), 1.0 - _Appear);

                half3 color = _CoreColor.rgb * (1.0 - rim) + _RimColor.rgb * rim;
                float alpha = lerp(0.92, 1.0, rim);
                color = color * lines * built + _RimColor.rgb * scan * 0.8;
                alpha = alpha * built * lines;
                return half4(color * _Fade, saturate(alpha) * _Fade);
            }
            ENDHLSL
        }
    }
}
