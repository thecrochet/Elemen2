// PickupGlow: the "look at me" light of a collectible (Diamond, Atom), drawn on ONE quad. No particles, no textures.
// The quad always turns itself toward the camera, so it can sit on an object that spins (the Diamond).
//
//   HALO     : a soft round glow behind the object, it can breathe (Pulse) and crackle (Flicker = radioactive).
//   WAVE     : a thin ring that grows and fades, over and over (radiation).
//   SPARKLES : small 4-point stars that pop for an instant, each time at a new place on the object.
//
// Put any Strength at 0 to switch that part off. Everything is set in the MATERIAL, never in the code.
// Every object gets its own rhythm automatically (from its position).
//
// USE IT ON: a Quad (no collider), child of the pickup. Its scale = how far the light can reach (world units).
Shader "Elemento/PickupGlow"
{
    Properties
    {
        [Header(Halo)]
        [HDR] _HaloColor ("Halo Color (HDR)", Color) = (0.5, 1.6, 2.2, 1)
        _HaloStrength ("Halo Strength (0 = off)", Range(0, 2)) = 0.35
        _HaloSize ("Halo Radius (world units)", Range(0.1, 2)) = 0.6
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0.25
        _PulseSpeed ("Pulse Speed", Range(0, 12)) = 2
        _Flicker ("Flicker (radioactive crackle)", Range(0, 1)) = 0

        [Header(Wave)]
        [HDR] _WaveColor ("Wave Color (HDR)", Color) = (0.5, 1.6, 2.2, 1)
        _WaveStrength ("Wave Strength (0 = off)", Range(0, 2)) = 0
        _WaveSpeed ("Waves Per Second", Range(0, 3)) = 0.5
        _WaveRadius ("Wave Max Radius (world units)", Range(0.1, 2)) = 0.9
        _WaveWidth ("Wave Thickness (world units)", Range(0.01, 0.2)) = 0.04

        [Header(Sparkles)]
        [HDR] _SparkColor ("Sparkle Color (HDR)", Color) = (4, 5, 6, 1)
        _SparkStrength ("Sparkle Strength (0 = off)", Range(0, 2)) = 1
        _SparkCount ("How Many (1 to 4)", Range(1, 4)) = 3
        _SparkRate ("Pops Per Second (each sparkle)", Range(0.05, 3)) = 0.6
        _SparkSize ("Sparkle Size (world units)", Range(0.05, 1)) = 0.32
        _SparkAreaX ("Area Half Width (world units)", Range(0, 1)) = 0.33
        _SparkAreaY ("Area Half Height (world units)", Range(0, 1)) = 0.5

        [Header(Position and distance)]
        _Forward ("Push Toward The Camera (world units)", Range(0, 2)) = 0.6
        _FadeStart ("Fade Start Distance", Float) = 60
        _FadeEnd ("Fade End Distance", Float) = 140
    }

    SubShader
    {
        // Transparent+1: always drawn just after the glass of the diamond
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+1" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One        // pure light: it only brightens what is behind
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _HaloColor;
                float4 _WaveColor;
                float4 _SparkColor;
                float _HaloStrength;
                float _HaloSize;
                float _PulseAmount;
                float _PulseSpeed;
                float _Flicker;
                float _WaveStrength;
                float _WaveSpeed;
                float _WaveRadius;
                float _WaveWidth;
                float _SparkStrength;
                float _SparkCount;
                float _SparkRate;
                float _SparkSize;
                float _SparkAreaX;
                float _SparkAreaY;
                float _Forward;
                float _FadeStart;
                float _FadeEnd;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 local      : TEXCOORD0;   // position on the quad, in world units, (0,0) = the middle
                float2 halfSize   : TEXCOORD1;
                float2 info       : TEXCOORD2;   // x = the rhythm of this object, y = fade with the distance
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                float4x4 m = GetObjectToWorldMatrix();
                float3 center = float3(m._m03, m._m13, m._m23);
                float2 size = float2(length(float3(m._m00, m._m10, m._m20)), length(float3(m._m01, m._m11, m._m21)));

                // billboard: build the quad along the camera's own right and up, so the spin of the parent does not matter
                float2 local = IN.positionOS.xy * size;
                float3 toCamera = GetCameraPositionWS() - center;
                float camDist = max(length(toCamera), 0.001);
                float3 positionWS = center + toCamera / camDist * _Forward
                                  + UNITY_MATRIX_V[0].xyz * local.x
                                  + UNITY_MATRIX_V[1].xyz * local.y;

                float fade = saturate((_FadeEnd - camDist) / max(_FadeEnd - _FadeStart, 0.001));

                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.local = local;
                OUT.halfSize = size * 0.5;
                OUT.info = float2(frac(sin(dot(center.xy, float2(12.9898, 78.233))) * 43758.5453), fade * fade);
                return OUT;
            }

            //FRAG-BEGIN
            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float3 PickupLight(float2 p, float2 halfSize, float rhythm, float time)
            {
                float r = length(p);
                float t = time + rhythm * 37.0;

                // 1) HALO: breathes slowly, and crackles about 11 times per second when Flicker is up
                float pulse = 1.0 - _PulseAmount * (0.5 + 0.5 * sin(t * _PulseSpeed));
                float crackle = 1.0 - _Flicker * Hash(float2(floor(t * 11.0), rhythm));
                float h = saturate(1.0 - r / max(_HaloSize, 0.001));
                float3 light = _HaloColor.rgb * (h * h * _HaloStrength * pulse * crackle);

                // 2) WAVE: a ring that starts small, grows and dies
                float w = frac(t * _WaveSpeed);
                float ring = (r - w * _WaveRadius) / max(_WaveWidth, 0.001);
                light += _WaveColor.rgb * (exp(-ring * ring) * (1.0 - w) * (1.0 - w) * _WaveStrength);

                // 3) SPARKLES: each one pops, dies, and comes back somewhere else on the outline of a diamond shape
                for (int i = 0; i < 4; i++)
                {
                    float on = i < (int)round(_SparkCount) ? 1.0 : 0.0;
                    float clock = t * _SparkRate + i * 0.37;
                    float2 seed = float2(floor(clock) + i * 17.0, rhythm * 91.0 + i);

                    // where: a random point of the outline |x| + |y| = 1, stretched to the area
                    float along = Hash(seed);
                    float2 side = float2(Hash(seed + 3.1) < 0.5 ? -1.0 : 1.0, Hash(seed + 7.7) < 0.5 ? -1.0 : 1.0);
                    float2 at = float2(along * _SparkAreaX, (1.0 - along) * _SparkAreaY) * side;

                    // when: a short flash in the first 40% of its turn, then nothing
                    float life = saturate(frac(clock) / 0.4);
                    float flash = sin(life * 3.14159);
                    flash *= flash;

                    // the star: a hot dot and 4 thin rays, bigger at the top of the flash
                    float2 d = abs(p - at) / max(_SparkSize * (0.35 + 0.65 * flash), 0.001);
                    float rays = exp(-d.x * 7.0 - d.y * 60.0) + exp(-d.y * 7.0 - d.x * 60.0);
                    float dot4 = exp(-dot(d, d) * 90.0);
                    light += _SparkColor.rgb * ((rays + dot4) * flash * _SparkStrength * on);
                }

                // never a hard cut at the border of the quad
                float border = min(halfSize.x - abs(p.x), halfSize.y - abs(p.y));
                return light * smoothstep(0.0, 0.12, border);
            }
            //FRAG-END

            half4 frag(Varyings IN) : SV_Target
            {
                return half4(PickupLight(IN.local, IN.halfSize, IN.info.x, _Time.y) * IN.info.y, 1);
            }
            ENDHLSL
        }
    }
}
