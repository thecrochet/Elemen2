// SecretSky: the background of the BAD SECTORS (secret levels). One big quad behind everything, no texture, drawn by code.
// It gives a SHADE, 0 (black) to 7, then one of the 8 colors of the theme (SecretLook), like the blocks.
//
// TO ADD A SCENE: write one new function like Heatsink(p), add its name to the drop-down "Scene" and one line in Shade().
// p = the pixel: x to the right, y up, 0 = the bottom of the screen in a level near the middle of the world. 16 pixels = 1 unit.
//
//   Pass 0 : the quad. In the game it only shows the small picture, in the Scene view it draws the scene itself.
//   Pass 1 : paints the small picture, ONCE per game pixel (SecretView asks for it before the camera draws).
Shader "Elemento/SecretSky"
{
    Properties
    {
        [Enum(Heatsink, 0, Void, 1)] _Scene ("Scene", Float) = 1
        _Bright ("Brightness", Range(0, 1.5)) = 1
        _Chains ("Heatsink: chains", Range(0, 1)) = 0.6
        _Broken ("Heatsink: broken fins", Range(0, 2)) = 1
        _Hole ("Void: black hole (0 = none)", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _Scene;
            float _Bright;
            float _Chains;
            float _Broken;
            float _Hole;
        CBUFFER_END

        #define PIXELS 16.0

        float4 _SecretColors[12];
        float4 _SecretLight;        // x = radius, y = strength, z = 1: even light (Scene view), w = variation
        float4 _SecretFar;          // w = the background, far from the ball
        float4 _SecretSkyLight;     // x = part of the light of the ball that the background gets
        float4 _SecretSkyPlace;     // xy = first pixel of the small picture, zw = from a pixel of the sky to the world (world units)
        float4 _SecretSkyView;      // xy = pixels on the screen, zw = where the first pixel starts on the screen (part of a pixel)
        float _SecretSkyMode;       // 0 = draw the scene here, 1 = black (SecretPixel adds the sky), 2 = show the small picture
        float4 _ElementoBallGlow;
        Texture2D _SecretSkyTex;

        float Hash(float a, float b, float c) { return frac(sin(a * 12.9898 + b * 78.233 + c * 37.719) * 43758.5453); }

        float Noise(float2 p, float s)
        {
            float2 i = floor(p);
            float2 f = p - i;
            f = f * f * (3.0 - 2.0 * f);
            float low = lerp(Hash(i.x, i.y, s), Hash(i.x + 1.0, i.y, s), f.x);
            float high = lerp(Hash(i.x, i.y + 1.0, s), Hash(i.x + 1.0, i.y + 1.0, s), f.x);
            return lerp(low, high, f.y);
        }

        float Pattern(float2 p)
        {
            float2 a = p - floor(p * 0.5) * 2.0;
            float2 h = floor(p * 0.5);
            float2 b = h - floor(h * 0.5) * 2.0;
            float fine = a.x * (3.0 - 4.0 * a.y) + a.y * 2.0;
            float coarse = b.x * (3.0 - 4.0 * b.y) + b.y * 2.0;
            return (fine * 4.0 + coarse + 0.5) / 16.0;
        }

        float Wrap(float x, float n) { return x - floor(x / n) * n; }

        // ------------------------------------------------------------------
        // DEAD HEATSINK: tall metal fins, rods across them, chains, holes bitten at the bottom
        // ------------------------------------------------------------------
        float Heatsink(float2 p, float variation)
        {
            float v = 0.35 + Noise(p / 40.0, 7.0 + variation) * 0.7;

            float fin = floor(p.x / 24.0);
            float f = p.x - fin * 24.0;
            bool inFin = f < 8.0;
            if (inFin)
            {
                v = 1.25 + (f < 1.0 ? 1.5 : 0.0) + (f >= 7.0 ? 0.4 : 0.0);
                v += Hash(fin, floor(p.y / 3.0), variation) > 0.86 ? 0.6 : 0.0;
            }

            float rod = Wrap(p.y + floor(p.x / 72.0) * 37.0 + variation * 23.0, 108.0);
            if (rod < 5.0) v = rod >= 4.0 ? 3.0 : 1.7;

            // one chain at most in each 104 pixels, always behind a gap between two fins
            float part = floor(p.x / 104.0);
            if (Hash(part, 3.0, variation) < _Chains)
            {
                float middle = part * 104.0 + 20.0 + floor(Hash(part, 5.0, variation) * 64.0);
                float hangs = 70.0 + Hash(part, 8.0, variation) * 90.0;
                float x = abs(p.x - middle);
                float link = Wrap(p.y, 9.0);
                bool ring = (abs(x - 2.0) < 0.6 && link > 1.5 && link < 7.5) || (x < 1.5 && (link < 1.5 || link > 7.5));
                if (ring && p.y > 216.0 - hangs) v = 3.3;
            }

            float cut = (30.0 + Hash(fin, 4.0, variation) * 70.0) * _Broken;
            if (inFin && p.y < cut && Hash(floor(p.x / 3.0), floor(p.y / 4.0), variation) > 0.55 - (cut - p.y) * 0.006) v *= 0.35;
            return v;
        }

        // ------------------------------------------------------------------
        // VOID: fog, broken columns, a black hole
        // ------------------------------------------------------------------
        float Void(float2 p, float variation)
        {
            float v = 0.35 + Noise(p / float2(46.0, 30.0), 1.0 + variation) * 1.5 + Noise(p / float2(17.0, 12.0), 2.0 + variation) * 0.5;
            float across = p.x + p.y * 1.1;
            if (Wrap(across, 67.0) < 1.0 && Hash(floor((p.x - p.y) / 9.0), floor(across / 67.0), variation) > 0.55) v += 0.9;

            float part = floor(p.x / 100.0);
            float middle = part * 100.0 + 25.0 + floor(Hash(part, 1.0, variation) * 50.0);
            float wide = 12.0 + floor(Hash(part, 2.0, variation) * 7.0);
            float top = 90.0 + floor(Hash(part, 3.0, variation) * 90.0);
            float x = p.x - middle;
            bool cap = abs(x) < wide * 0.5 + 4.0 && p.y < top && p.y > top - 5.0;
            if ((abs(x) < wide * 0.5 && p.y < top) || cap)
            {
                v = 1.15 + (Hash(floor(p.x * 0.5), floor(p.y * 0.5), 3.0) > 0.62 ? 0.9 : 0.0) + (x < 2.0 - wide * 0.5 ? 0.7 : 0.0);
                v += cap && p.y > top - 2.0 ? 0.9 : 0.0;
            }

            if (_Hole > 0.5)
            {
                float2 d = p - float2(222.0 + variation * 61.0, 128.0);
                float r = length(d);
                float angle = floor(atan2(d.y, d.x) * 14.0 + 0.5);
                for (int k = 1; k <= 5; k++)
                    if (abs(r - 48.0 - (float)(k * k) * 1.6) < 0.55 && Hash(angle, (float)k, 0.0) > 0.3) v = 2.6 - (float)k * 0.25;
                if (r < 44.0) v = 0.0;
                if (abs(r - 44.0) < 1.6) v = d.x - d.y > 20.0 ? 2.6 : 3.3;
            }
            return v;
        }

        // p = a pixel of the sky (whole number), world = its place in the world, for the light of the ball
        float3 Sky(float2 p, float2 world)
        {
            float v = _Scene < 0.5 ? Heatsink(p, _SecretLight.w) : Void(p, _SecretLight.w);

            // never brighter than the sides of the blocks, in any scene
            v = min(v, 3.3) * _Bright;

            float2 ball = (floor(_ElementoBallGlow.xy * PIXELS) + 0.5) / PIXELS;
            float near = pow(saturate(1.15 - distance(world, ball) / max(_SecretLight.x, 0.1)), 1.2) * _SecretLight.y;
            v *= _SecretLight.z > 0.5 ? 0.72 : _SecretFar.w + near * _SecretSkyLight.x;
            return _SecretColors[(int)clamp(floor(v + Pattern(p)), 0.0, 7.0)].rgb;
        }
        ENDHLSL

        Pass
        {
            Name "SecretSky"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Varyings { float4 positionCS : SV_POSITION; float4 screen : TEXCOORD0; float2 world : TEXCOORD1; };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings OUT;
                float3 world = TransformObjectToWorld(positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(world);
                OUT.screen = ComputeScreenPos(OUT.positionCS);
                OUT.world = world.xy;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                if (_SecretSkyMode > 1.5)
                {
                    float2 uv = IN.screen.xy / max(IN.screen.w, 0.0001);
                    return half4(_SecretSkyTex.Load(int3(floor(uv * _SecretSkyView.xy + _SecretSkyView.zw), 0)).rgb, 1.0);
                }
                if (_SecretSkyMode > 0.5) return half4(0.0, 0.0, 0.0, 1.0);

                float2 p = floor(IN.world * PIXELS);
                return half4(Sky(p + float2(0.0, 108.0), (p + 0.5) / PIXELS), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Paint"
            Tags { "LightMode" = "SecretPaint" }
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            float4 vert(uint id : SV_VertexID) : SV_POSITION
            {
                return float4(id == 1 ? 3.0 : -1.0, id == 2 ? 3.0 : -1.0, 0.5, 1.0);
            }

            half4 frag(float4 position : SV_POSITION) : SV_Target
            {
                // row 0 of the small picture is the bottom of the sky: it is read by row number too, so no graphics API can flip it
                float2 p = floor(position.xy) + _SecretSkyPlace.xy;
                return half4(Sky(p, (p + 0.5) / PIXELS + _SecretSkyPlace.zw), 1.0);
            }
            ENDHLSL
        }
    }
}
