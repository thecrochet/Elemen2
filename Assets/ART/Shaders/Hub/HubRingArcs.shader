// HubRingArcs: the small electric arcs that crawl on a travel ring. Drawn on a low mesh a little larger than the tube of the ring.
// Each arc is a jagged line with its own place and its own short life. No texture, no script: only HubRing sends the power.
// Flashes OFF (Calm = 1): slow arcs that swell and fade, and keep their shape.
// Pure light (additive): it never hides a platform.
// HubMap also draws it on a sphere around the ball of a trip: there, Body is the white light of the ball (0 on a ring).
Shader "Elemento/Hub/HubRingArcs"
{
    Properties
    {
        [HDR] _Hot ("Arc (HDR)", Color) = (4.2, 3.7, 1.9, 1)
        [HDR] _Halo ("Halo (HDR)", Color) = (1.0, 0.65, 0.12, 1)
        _Line ("Arc Thickness (part of the way around the tube)", Range(0.001, 0.05)) = 0.007
        _Height ("Zigzag Height (part of the way around the tube)", Range(0, 0.5)) = 0.13
        _Teeth ("Zigzags Around The Ring", Float) = 84
        _Span ("Length Of An Arc (part of the ring)", Range(0.02, 0.5)) = 0.17
        _Rate ("New Shapes Per Second", Range(0, 30)) = 11
        _Life ("New Places Per Second", Range(0.1, 10)) = 2.4
        [Header(Set by HubRing)]
        _Power ("Power", Range(0, 1)) = 1
        _Wake ("Wake", Range(0, 1)) = 1
        _Flash ("Flash", Range(0, 3)) = 0
        _Calm ("Flashes Off", Range(0, 1)) = 0
        _Body ("Light Of The Whole Surface (the ball of a trip)", Range(0, 3)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+30" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Hot;
                float4 _Halo;
                float _Line;
                float _Height;
                float _Teeth;
                float _Span;
                float _Rate;
                float _Life;
                float _Power;
                float _Wake;
                float _Flash;
                float _Calm;
                float _Body;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            float ArcHash(float2 p)
            {
                float3 q = frac(float3(p.x, p.y, p.x) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            // one arc: x = the line, y = the soft light around it
            float2 Arc(float2 uv, float pixel, float seed)
            {
                float life = _Time.y * lerp(_Life, 0.35, _Calm) + seed * 0.371;
                float turn = floor(life), age = frac(life);
                float place = ArcHash(float2(turn, seed * 17.0 + 3.0));
                float around = ArcHash(float2(turn, seed * 29.0 + 7.0));

                // where we are on it: 0 = its start, 1 = its end (the ring has no border: frac)
                float at = frac(uv.x - place) / _Span;
                float ends = saturate(at * 8.0) * saturate((1.0 - at) * 8.0);

                float cell = uv.x * _Teeth, i = floor(cell);
                float shape = floor(_Time.y * _Rate * (1.0 - _Calm) + seed * 0.5) + seed * 57.0 + turn * 13.0;
                float a = ArcHash(float2(fmod(i, _Teeth), shape)) - 0.5;
                float b = ArcHash(float2(fmod(i + 1.0, _Teeth), shape)) - 0.5;
                float zigzag = lerp(a, b, cell - i) * _Height * 2.0 + (at - 0.5) * 0.25;

                // divided by the slope, so the steep parts are not thicker (the ring is about 3.5 times longer than the way around the tube)
                float slope = ((b - a) * _Height * 2.0 * _Teeth + 0.25 / _Span) / 3.5;
                float away = abs(frac(uv.y - around - zigzag + 0.5) - 0.5);
                float d = away / sqrt(1.0 + slope * slope);

                float fade = lerp(saturate((1.0 - age) * 4.0), sin(age * 3.14159), _Calm);
                float stroke = saturate((max(_Line, pixel * 0.75) - d) / pixel + 0.5);
                // the soft light uses the plain distance: the slope jumps from one zigzag to the next, and that showed as square patches
                return float2(stroke, exp(-away * 26.0)) * ends * fade;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float pixel = clamp(fwidth(IN.uv.y), 0.0001, 0.2);
                float2 arcs = Arc(IN.uv, pixel, 1.0) + Arc(IN.uv, pixel, 2.0) + Arc(IN.uv, pixel, 3.0) + Arc(IN.uv, pixel, 4.0);

                // waking up: only where the light has passed
                float side = 1.0 - abs(IN.uv.x * 2.0 - 1.0);
                float lit = _Power * (_Wake >= 1.0 ? 1.0 : step(side, _Wake));

                float3 color = (_Hot.rgb * arcs.x + _Halo.rgb * arcs.y * 0.35) * (1.0 + _Flash) * lit * (1.0 - 0.35 * _Calm) + _Hot.rgb * _Body;
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
