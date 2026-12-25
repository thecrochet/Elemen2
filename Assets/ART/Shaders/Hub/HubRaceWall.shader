// HubRaceWall: the see-through walls that close a hub race. A grid of light in the color of the world:
// always faint, from everywhere in the quadrant, and clearly brighter around the place where the ball comes close.
// Pure light (additive) and no depth: it never hides an atom or a platform. Use it on a Cube (the grid follows the world, not the size).
Shader "Elemento/Hub/HubRaceWall"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (1.6, 0.72, 0.4, 1)
        _Grid ("Grid Box Size (world units)", Float) = 4
        _Line ("Line Half Width (world units)", Range(0.005, 0.3)) = 0.035
        _Glow ("Soft Glow Around The Lines (world units)", Range(0.01, 2)) = 0.35

        [Header(Light)]
        _Faint ("Always (far from the ball)", Range(0, 1)) = 0.06
        _Near ("Added When The Ball Is Close", Range(0, 3)) = 1
        _NearDistance ("Close = Under This Distance (world units)", Float) = 12
        _Fill ("Added On The Whole Face When Close", Range(0, 0.5)) = 0.05
        _Height ("The Light Falls To A Third At This Height", Float) = 40
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Grid;
                float _Line;
                float _Glow;
                float _Faint;
                float _Near;
                float _NearDistance;
                float _Fill;
                float _Height;
            CBUFFER_END

            float4 _HubRaceBall;   // global, set by HubRace: xyz = the ball
            float _HubRaceBorder;  // global, set by HubRace: the borders show for a moment at the arrival (0 = no)

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS      : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 a = abs(IN.normalWS);
                float2 t = a.x > 0.5 ? IN.posWS.zy : a.y > 0.5 ? IN.posWS.xz : IN.posWS.xy;

                // distance to the nearest line, in world units. Never thinner than a pixel: far away it gets dimmer instead of flickering.
                float cell = max(_Grid, 0.1);
                float2 px = max(fwidth(t), 1e-4);
                float2 d = abs(frac(t / cell + 0.5) - 0.5) * cell;
                float2 w = max(_Line.xx, px * 0.7);
                float2 mask = (1.0 - smoothstep(w, w + px, d)) * lerp(0.5, 1.0, saturate(_Line / w));
                float grid = max(mask.x, mask.y);
                float2 soft = exp(-d / max(_Glow, 0.01));
                float glow = max(soft.x, soft.y) * 0.25;

                float close = saturate(1.0 - distance(IN.posWS, _HubRaceBall.xyz) / max(_NearDistance, 0.1));
                close = close * (2.0 - close);
                float high = lerp(1.0, 0.33, saturate(IN.posWS.y / max(_Height, 1.0)));

                float light = grid * _Faint * high + (grid + glow) * close * _Near + close * _Fill;
                light += (grid + glow * 0.5) * _HubRaceBorder * high;
                return half4(_Color.rgb * light, 1);
            }
            ENDHLSL
        }
    }
}
