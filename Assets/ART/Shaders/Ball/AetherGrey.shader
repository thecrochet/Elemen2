// AetherGrey: the grey world of the Aether rewind (full screen, one pass, added by AetherRewindView only while it is needed).
// Keeps the colours of: everything red (the danger must stay readable) and a soft circle around the ball.
Shader "Hidden/Elemento/Aether Grey"
{
    Properties
    {
        _Grey ("Grey", Range(0, 1)) = 0
        _BallCircle ("Ball (x, y, size, screen shape)", Vector) = (0.5, 0.5, 0.07, 1.78)
        _Tint ("Tint of the grey", Color) = (0.93, 0.86, 1.06, 1)
        _Veil ("Purple veil", Color) = (0.012, 0.004, 0.028, 1)
        _Brightness ("Brightness of the grey", Range(0, 1.5)) = 0.8
        _RedFrom ("Red starts to count at", Range(0, 1)) = 0.5
        _RedFull ("Full red at", Range(0, 1)) = 0.72
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        Pass
        {
            Name "AetherGrey"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Grey;
                float4 _BallCircle;
                float4 _Tint;
                float4 _Veil;
                float _Brightness;
                float _RedFrom;
                float _RedFull;
            CBUFFER_END

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord.xy;
                float4 source = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float3 c = source.rgb;

                float grey = dot(c, float3(0.3, 0.5, 0.2));
                float3 dead = grey * _Brightness * _Tint.rgb + _Veil.rgb;

                // how red is it? 1 = pure red, 0 = purple, orange, white...
                float strongest = max(c.r, max(c.g, c.b));
                float red = (c.r - max(c.g, c.b)) / max(strongest, 0.0001);
                float keep = smoothstep(_RedFrom, _RedFull, red);

                float2 fromBall = (uv - _BallCircle.xy) * float2(_BallCircle.w, 1.0);
                float size = max(_BallCircle.z, 0.0001);
                keep = max(keep, 1.0 - smoothstep(size * 0.45, size, length(fromBall)));

                return half4(lerp(c, dead, _Grey * (1.0 - keep)), source.a);
            }
            ENDHLSL
        }
    }
}
