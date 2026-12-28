// ShopGlitch: the picture that takes the place of the big ball of the skin shop while a skin is being stabilized.
// The ball is photographed alone by a small camera (see ShopSynthesis), so this works for the shader of every skin.
//   grey = the ball loses its colour, slices = a pink and a cyan copy cut in bands, dark = just before the snap,
//   flash = the light of the snap. All of them at 0 = exactly the ball.
// USE IT ON: Unity's Quad, turned to the camera. Nothing moves by itself: the script sends everything.
Shader "Elemento/Hub/ShopGlitch"
{
    Properties
    {
        [NoScaleOffset] _Picture ("Picture (sent by the script)", 2D) = "black" {}
        _GreyColor ("Colour of the grey ball", Color) = (0.85, 0.93, 1, 1)
        [HDR] _SliceA ("First copy (HDR)", Color) = (1.5, 0.3, 1.35, 1)
        [HDR] _SliceB ("Second copy (HDR)", Color) = (0.05, 1.05, 1.2, 1)
        _SliceAlpha ("How much the copies hide", Range(0, 1)) = 0.8
        [HDR] _FlashColor ("Flash (HDR)", Color) = (2.4, 2.1, 1.5, 1)

        [HideInInspector] _Extent ("Quad size / picture size", Float) = 1.6
        [HideInInspector] _BallRadius ("Radius of the ball in the picture", Float) = 0.8
        [HideInInspector] _Show ("Show", Float) = 1
        [HideInInspector] _Grey ("Grey", Float) = 0
        [HideInInspector] _Dark ("Dark", Float) = 0
        [HideInInspector] _Slices ("Slices", Float) = 0
        [HideInInspector] _Seed ("Seed", Float) = 0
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
                float4 _GreyColor;
                float4 _SliceA;
                float4 _SliceB;
                float _SliceAlpha;
                float4 _FlashColor;
                float _Extent;
                float _BallRadius;
                float _Show;
                float _Grey;
                float _Dark;
                float _Slices;
                float _Seed;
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

            float Hash(float n)
            {
                return frac(sin(n * 12.9898) * 43758.5453);
            }

            // premultiplied. Outside the picture there is nothing
            float4 Ball(float2 p)
            {
                float inside = step(abs(p.x), 0.995) * step(abs(p.y), 0.995);
                return SAMPLE_TEXTURE2D_LOD(_Picture, sampler_Picture, p * 0.5 + 0.5, 0) * inside;
            }

            float Light(float3 c)
            {
                return dot(c, float3(0.2126, 0.7152, 0.0722));
            }

            // one copy: moved sideways, one colour, and only one band of it
            float4 Copy(float2 p, float middle, float height, float shift, float3 colour)
            {
                float band = step(abs(p.y - middle), height);
                float4 c = Ball(p - float2(shift, 0.0));
                float light = 0.42 * c.a + 0.75 * min(Light(c.rgb), 1.5);
                return float4(colour * light, c.a) * (band * _SliceAlpha * _Slices);
            }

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
                float r = _BallRadius;

                // a few thin lines of the ball itself also jump
                float row = floor(p.y / r * 9.0);
                float jump = step(0.8, Hash(row + _Seed * 3.1)) * (Hash(row * 1.7 + _Seed) - 0.5) * 0.22 * r * _Slices;
                float4 c = Ball(p - float2(jump, 0.0));

                float grey = Light(c.rgb);
                c.rgb = lerp(c.rgb, grey * _GreyColor.rgb, _Grey);

                if (_Slices > 0.0)
                {
                    float a = Hash(_Seed + 1.0), b = Hash(_Seed + 2.0), d = Hash(_Seed + 3.0), e = Hash(_Seed + 4.0);
                    float4 first = Copy(p, r * lerp(0.05, 0.4, a), r * lerp(0.28, 0.5, b), r * lerp(0.1, 0.24, d), _SliceA.rgb);
                    float4 second = Copy(p, -r * lerp(0.15, 0.55, b), r * lerp(0.2, 0.42, e), -r * lerp(0.1, 0.26, a), _SliceB.rgb);
                    c = first + c * (1.0 - first.a * 0.75);
                    c = second + c * (1.0 - second.a * 0.75);
                    c.a = saturate(c.a);   // more than 1 would take light away from what is behind
                }

                c.rgb *= 1.0 - _Dark;

                // the light of the snap: strong in the middle and on the edge of the ball
                float far = length(p) / r;
                float glow = exp(-far * far * 3.2) + 0.45 * smoothstep(0.72, 1.0, far) * step(far, 1.0);
                float halo = 0.22 * exp(-max(far - 1.0, 0.0) * 7.0) * step(1.0, far) * smoothstep(_Extent / r, 1.0, far);
                c.rgb += _FlashColor.rgb * ((glow * c.a + halo) * _Flash);

                return half4(c * _Show);
            }
            ENDHLSL
        }
    }
}
