// SecretPixel: turns the whole picture into big pixels (BAD SECTORS, the secret levels). Full screen, added by SecretView only.
//   Pass 0 : makes the small picture (270 pixels high by default). A thin neon line never disappears, even between two pixels.
//            The dark parts are drawn with few shades and a dither pattern, like an old console. Bright colors are not touched.
//   Pass 1 : shows the small picture on the whole screen, with hard pixels.
// The pixels are stuck to the WORLD, not to the screen: nothing shimmers while the camera moves.
Shader "Hidden/Elemento/Secret Pixel"
{
    Properties
    {
        _KeepLines ("Keep the thin lines", Range(0, 1)) = 0.55
        _Shades ("Shades in the dark", Range(4, 40)) = 15
        _Dither ("Dither in the dark", Range(0, 1)) = 0.85
        [HideInInspector] _Cells ("x, y = pixels on the screen, z, w = size of the small picture", Vector) = (480, 270, 481, 271)
        [HideInInspector] _Shift ("x, y = part of a pixel, z, w = pattern", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Cells;
            float4 _Shift;
            float _KeepLines;
            float _Shades;
            float _Dither;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Small"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            // BEGIN PIXEL
            // a 4 x 4 dither pattern, 0 to 1
            float Pattern(float2 p)
            {
                float2 a = fmod(p, 2.0);
                float2 b = fmod(floor(p * 0.5), 2.0);
                float fine = a.x * (3.0 - 4.0 * a.y) + a.y * 2.0;
                float coarse = b.x * (3.0 - 4.0 * b.y) + b.y * 2.0;
                return (fine * 4.0 + coarse + 0.5) / 16.0;
            }

            float3 Shade(float3 c, float2 p)
            {
                float strong = max(c.r, max(c.g, c.b));
                float eye = sqrt(saturate(strong));   // equal steps for the eye, not for the light
                float stepped = floor(eye * _Shades + Pattern(p)) / _Shades;
                float3 few = c * (stepped * stepped / max(strong, 0.00001));
                float dark = 1.0 - smoothstep(0.45, 0.75, eye);
                return lerp(c, few, dark * _Dither);
            }
            // END PIXEL

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 p = floor(input.texcoord.xy * _Cells.zw);
                float2 middle = (p - 0.5 + _Shift.xy) / _Cells.xy;
                float2 q = 0.25 / _Cells.xy;

                float3 a = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, saturate(middle + float2(-q.x, -q.y)), 0).rgb;
                float3 b = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, saturate(middle + float2(q.x, -q.y)), 0).rgb;
                float3 c = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, saturate(middle + float2(-q.x, q.y)), 0).rgb;
                float3 d = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, saturate(middle + float2(q.x, q.y)), 0).rgb;

                float3 average = (a + b + c + d) * 0.25;
                float3 brightest = max(max(a, b), max(c, d));
                return half4(Shade(lerp(average, brightest, _KeepLines), p + _Shift.zw), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Big Pixels"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 cell = floor(input.texcoord.xy * _Cells.xy - _Shift.xy) + 1.0;
                return half4(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, (cell + 0.5) / _Cells.zw, 0).rgb, 1.0);
            }
            ENDHLSL
        }
    }
}
