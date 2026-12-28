// ShopGlitch: the light of a purchase in the skin shop (ISO.EXE), and the photo of the big ball just after the snap.
// The ball is photographed alone by a small camera (see ShopSynthesis), so this works for the shader of every skin.
//   light = the warm light in the middle while the ball is in pieces (ShopPieces.shader draws them),
//   show = the photo, band = the line of light that goes up the ball, flash = the light of the snap.
// USE IT ON: Unity's Quad, turned to the camera, in the middle of the ball. Nothing moves by itself: the script sends everything.
Shader "Elemento/Hub/ShopGlitch"
{
    Properties
    {
        [NoScaleOffset] _Picture ("Picture (sent by the script)", 2D) = "black" {}
        [HDR] _FlashColor ("Flash (HDR)", Color) = (2.4, 2.1, 1.5, 1)
        [HDR] _LightColor ("Light in the middle (HDR)", Color) = (2.6, 2.2, 0.9, 1)
        [HDR] _BandColor ("Band going up (HDR)", Color) = (2.2, 2.4, 2.6, 1)
        _BandHeight ("Band height (ball radius = 1)", Range(0.02, 0.6)) = 0.16

        [HideInInspector] _Extent ("Quad size / picture size", Float) = 1.6
        [HideInInspector] _BallRadius ("Radius of the ball in the picture", Float) = 0.8
        [HideInInspector] _Show ("Show", Float) = 1
        [HideInInspector] _Light ("Light", Float) = 0
        [HideInInspector] _Band ("Band, 0 to 1", Float) = 1
        [HideInInspector] _Flash ("Flash", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Picture);
            SAMPLER(sampler_Picture);

            CBUFFER_START(UnityPerMaterial)
                float4 _FlashColor;
                float4 _LightColor;
                float4 _BandColor;
                float _BandHeight;
                float _Extent;
                float _BallRadius;
                float _Show;
                float _Light;
                float _Band;
                float _Flash;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 place      : TEXCOORD0;   // -1 to 1 = the picture, more = around it
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.place = (IN.uv * 2.0 - 1.0) * _Extent;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.place;
                float far = length(p) / _BallRadius;                                  // 1 = the outline of the ball
                float fade = smoothstep(_Extent / _BallRadius, 1.0, far);             // nothing left at the border of the quad

                // premultiplied. Outside the picture there is nothing
                float inside = step(abs(p.x), 0.995) * step(abs(p.y), 0.995);
                float4 c = SAMPLE_TEXTURE2D_LOD(_Picture, sampler_Picture, p * 0.5 + 0.5, 0) * (inside * _Show);

                // the band: bent like the ball, seen a little from above
                float middle = lerp(-1.25, 1.35, saturate(_Band));
                float bend = 0.16 * sqrt(saturate(1.0 - far * far));
                float line01 = (p.y / _BallRadius + bend - middle) / _BandHeight;
                float band = exp(-line01 * line01) + 0.25 * exp(-max(-line01, 0.0) * 0.6) * step(line01, 0.0);
                c.rgb += _BandColor.rgb * (band * max(c.a, 0.45) * step(_Band, 0.999) * step(far, 1.0));

                // the light of the snap: strong in the middle and on the edge of the ball
                float glow = exp(-far * far * 3.2) + 0.45 * smoothstep(0.72, 1.0, far) * step(far, 1.0);
                float halo = 0.22 * exp(-max(far - 1.0, 0.0) * 7.0) * step(1.0, far) * fade;
                c.rgb += _FlashColor.rgb * ((glow * c.a + halo) * _Flash);

                // the light in the middle of the pieces: a white heart, and a wide soft halo
                float heart = exp(-far * far * 22.0) * 1.6 + exp(-far * 3.4) * 0.42;
                c.rgb += (_LightColor.rgb * heart + exp(-far * far * 40.0)) * (_Light * fade);

                return half4(c);
            }
            ENDHLSL
        }
    }
}
