// SecretPixel: turns the whole picture into big pixels (BAD SECTORS, the secret levels). Full screen, added by SecretView only.
//   Pass 0 : makes the small picture (16 pixels for 1 world unit). A thin neon line never disappears, even between two pixels.
//            The dark parts are drawn with few shades and a dither pattern, like an old console. Bright colors are not touched,
//            and what already has a color of the theme (blocks, black hole) is not touched either: it has its own pattern.
//            The same for a pixel that is one flat color (SecretObject: spikes, saws, ball...): it was drawn for this grid.
//            Its alpha says where nothing is in front of the sky.
//   Pass 1 : shows the small picture on the whole screen, with hard pixels, and adds the sky behind it.
// The pixels are stuck to the WORLD, not to the screen: nothing shimmers while the camera moves. The sky moves slower than the world,
// so it has its own grid: it slides smoothly too.
Shader "Hidden/Elemento/Secret Pixel"
{
    Properties
    {
        _KeepLines ("Keep the thin lines", Range(0, 1)) = 0.55
        _Shades ("Shades in the dark", Range(4, 40)) = 15
        _Dither ("Dither in the dark", Range(0, 1)) = 0.85
        [HideInInspector] _Cells ("x, y = pixels on the screen, z, w = size of the small picture", Vector) = (384, 216, 416, 224)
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

        float4 _SecretSkyView;      // xy = pixels on the screen, zw = where the first pixel of the sky starts
        float _SecretSkyMode;       // 1 = the sky is added here
        ENDHLSL

        Pass
        {
            Name "Small"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 _SecretColors[12];
            TEXTURE2D_X_FLOAT(_SecretDepth);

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

            // 1 = this color is one of the theme (the picture is stored with few bits, so "the same" = almost the same)
            bool OfTheTheme(float3 c)
            {
                bool found = false;
                for (int i = 0; i < 12; i++)
                {
                    float3 away = abs(c - _SecretColors[i].rgb) - _SecretColors[i].rgb * 0.04 - 0.0004;
                    found = found || max(away.r, max(away.g, away.b)) < 0.0;
                }
                return found;
            }

            // 1 = the whole pixel has one color already
            bool IsFlat(float3 a, float3 b, float3 c, float3 d)
            {
                float3 away = max(max(a, b), max(c, d)) - min(min(a, b), min(c, d)) - a * 0.001;
                return max(away.r, max(away.g, away.b)) < 0.00001;
            }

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

                // nothing was drawn here (the sky does not write depth)
                float depth = SAMPLE_TEXTURE2D_X_LOD(_SecretDepth, sampler_PointClamp, saturate(middle), 0).r;
                float open = abs(depth - UNITY_RAW_FAR_CLIP_VALUE) < 0.0000001 && _SecretSkyMode > 0.5 && _SecretSkyMode < 1.5 ? 1.0 : 0.0;

                float3 average = (a + b + c + d) * 0.25;
                if (open < 0.5 && (IsFlat(a, b, c, d) || OfTheTheme(average))) return half4(average, open);

                float3 brightest = max(max(a, b), max(c, d));
                return half4(Shade(lerp(average, brightest, _KeepLines), p + _Shift.zw), open);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Big Pixels"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            Texture2D _SecretSkyTex;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 cell = floor(input.texcoord.xy * _Cells.xy - _Shift.xy) + 1.0;
                half4 small = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, (cell + 0.5) / _Cells.zw, 0);
                half3 sky = _SecretSkyTex.Load(int3(floor(input.texcoord.xy * _SecretSkyView.xy + _SecretSkyView.zw), 0)).rgb;
                return half4(small.rgb + sky * small.a, 1.0);
            }
            ENDHLSL
        }
    }
}
