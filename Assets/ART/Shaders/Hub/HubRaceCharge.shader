// HubRaceCharge: the electric charges of a hub race, and the big spark at the end of it (the same drawing, larger, with more arcs).
// A gold ring, a thin dashed ring inside it, a white core, and small jagged arcs from the core to the ring.
// One flat square (HubRace_Charge, made by Elemento > Hub > Build Races) that always faces the camera. Everything moves here, no script per charge.
// "_Light" is sent by HubRace, per charge: 0 = faint (later on the trail), 1 = the next one to take (brighter and a little bigger).
// The clock comes from HubRace too: the arcs still move while the game is frozen for the camera shot.
// Pure light (additive): it never hides a platform. No line gets thinner than about a pixel and a half, so it reads from far.
Shader "Elemento/Hub/HubRaceCharge"
{
    Properties
    {
        [HDR] _Color ("Ring And Arcs (HDR)", Color) = (2.6, 1.75, 0.22, 1)
        [HDR] _Core ("Core (HDR)", Color) = (3.4, 3.2, 2.5, 1)
        _ArcWhite ("Arcs: White Amount", Range(0, 1)) = 0.3
        _Glow ("Soft Light", Range(0, 1)) = 0.14
        _Faint ("Brightness When Far On The Trail", Range(0, 1)) = 0.2
        _ScaleFaint ("Size When Far On The Trail", Range(0.3, 2)) = 0.85
        _ScaleNext ("Size When Next", Range(0.3, 2)) = 1.2

        [Header(Shape. 1 is the radius of the ring)]
        _RingWidth ("Ring Half Width", Range(0.005, 0.2)) = 0.045
        _DashWidth ("Dashed Ring Half Width", Range(0, 0.1)) = 0.014
        _CoreSize ("Core Radius", Range(0.02, 0.6)) = 0.2
        _ArcWidth ("Arc Half Width", Range(0.002, 0.1)) = 0.017
        _Arcs ("Arcs", Range(1, 16)) = 6
        _Jag ("Zigzag (part of the room of an arc)", Range(0, 0.5)) = 0.3
        _Steps ("Zigzags In An Arc", Range(2, 12)) = 5

        [Header(Motion)]
        _Rate ("New Shapes Per Second", Range(0, 30)) = 10
        _Turn ("Turns (radians per second)", Float) = 0.35

        [Header(Far away)]
        _MinWidth ("Smallest Line (pixels)", Range(0.5, 4)) = 1.5

        [Header(Set by HubRace)]
        _Light ("Light", Range(0, 1)) = 1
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
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _Core;
                float _ArcWhite;
                float _Glow;
                float _Faint;
                float _ScaleFaint;
                float _ScaleNext;
                float _RingWidth;
                float _DashWidth;
                float _CoreSize;
                float _ArcWidth;
                float _Arcs;
                float _Jag;
                float _Steps;
                float _Rate;
                float _Turn;
                float _MinWidth;
                float _Light;
            CBUFFER_END

            // the 30 charges have their own light: drawn together (GPU instancing)
            #if defined(UNITY_INSTANCING_ENABLED)
                UNITY_INSTANCING_BUFFER_START(Charge)
                    UNITY_DEFINE_INSTANCED_PROP(float, _LightOne)
                UNITY_INSTANCING_BUFFER_END(Charge)
                #define CHARGE_LIGHT UNITY_ACCESS_INSTANCED_PROP(Charge, _LightOne)
            #else
                #define CHARGE_LIGHT _Light
            #endif

            float4 _HubRaceClock;   // global, from HubRace: x = seconds, y = 1 when Flashes is OFF (slow arcs)

            #define RING 0.5        // radius of the ring in the mesh (units): 1 wide at scale 1
            #define ROOM 2.0        // the square goes this far, in radii: the soft light needs room

            struct Attributes
            {
                float4 positionOS : POSITION;   // xy = corner, -1 to 1
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 place      : TEXCOORD0;              // from the middle, 1 = the ring
                nointerpolation float2 one : TEXCOORD1;     // x = light, y = its own number (its arcs are its own)
            };

            float ChargeHash(float2 p)
            {
                float3 q = frac(float3(p.x, p.y, p.x) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            Varyings vert(Attributes IN)
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float light = saturate(CHARGE_LIGHT);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                float scale = length(TransformObjectToWorldDir(float3(1, 0, 0), false)) * lerp(_ScaleFaint, _ScaleNext, light);

                // it faces the camera. Its depth is taken a little closer: the floor and the ball do not cut it in two.
                float reach = RING * ROOM * scale;
                float3 middle = TransformWorldToView(origin);
                float3 corner = middle + float3(IN.positionOS.xy * reach, 0);
                float3 toward = corner * max(1.0 - RING * scale / max(length(middle), 0.01), 0.05);

                Varyings OUT;
                OUT.positionCS = TransformWViewToHClip(corner);
                float4 closer = TransformWViewToHClip(toward);
                OUT.positionCS.z = closer.z / closer.w * OUT.positionCS.w;
                OUT.place = IN.positionOS.xy * ROOM;
                OUT.one = float2(lerp(_Faint, 1.0, light), floor(ChargeHash(origin.xz + origin.y) * 512.0));
                return OUT;
            }

            // how much of a pixel the line covers
            float Stroke(float away, float width, float pixel)
            {
                return saturate((max(width, pixel * _MinWidth * 0.5) - away) / pixel + 0.5);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.place;
                float r = length(p);
                float pixel = clamp(fwidth(p.x) + fwidth(p.y), 1e-4, 1.0) * 0.5 + 1e-5;
                float seed = IN.one.y, calm = _HubRaceClock.y;

                float ring = Stroke(abs(r - 1.0), _RingWidth, pixel);
                float core = saturate((max(_CoreSize, pixel) - r) / pixel + 0.5);

                // from far the small parts would only flicker: they melt into the soft light
                float fine = saturate((0.14 - pixel) / 0.08);

                float turn = atan2(p.y, p.x) / TWO_PI + 0.5 + _HubRaceClock.x * _Turn / TWO_PI + seed * 0.137;
                float dash = Stroke(abs(r - 0.86), _DashWidth, pixel) * step(frac(turn * 18.0), 0.62);

                // the arcs: each one has its own slice of the circle and stays in it
                float arcs = round(_Arcs);
                float slice = turn * arcs, i = floor(slice);
                float id = i - arcs * floor(i / arcs);
                float shape = seed + (calm > 0.5 ? 0.0 : floor(_HubRaceClock.x * _Rate + id * 0.37)) * 7.0;

                float along = saturate((r - _CoreSize * 0.6) / (1.0 - _CoreSize * 0.6)) * _Steps, k = min(floor(along), _Steps - 1.0);
                float a = ChargeHash(float2(k + id * 13.0, shape)) - 0.5, b = ChargeHash(float2(k + 1.0 + id * 13.0, shape)) - 0.5;
                float sway = calm * 0.25 * sin(_HubRaceClock.x * 1.3 + id * 2.1 + seed);
                float bend = (lerp(a, b, along - k) * 2.0 + sway * r) * _Jag;

                // plain distance for the soft light, divided by the slope for the line: no steep part is thicker, and no square patches
                float room = TWO_PI * r / arcs;
                float away = abs(slice - i - 0.5 - bend) * room;
                float slope = (b - a) * 2.0 * _Jag * room * _Steps;
                float inside = step(r, 1.0) * step(_CoreSize * 0.5, r);
                float life = calm > 0.5 ? 0.6 + 0.4 * sin(_HubRaceClock.x * 1.1 + id * 1.7 + seed) : 0.55 + 0.45 * ChargeHash(float2(id, shape + 3.0));
                float arc = Stroke(away / sqrt(1.0 + slope * slope), _ArcWidth, pixel) * inside * life;
                float arcLight = exp(-away * 16.0) * inside * life * 0.22;

                // the soft light: around the ring and the core, gone before the border of the square
                float border = saturate((ROOM - r) / 0.9);
                float soft = (exp(-abs(r - 1.0) * 5.5) + exp(-r * 4.0) * 0.9) * _Glow * border * border;

                float3 hot = lerp(_Color.rgb, _Core.rgb, _ArcWhite);
                float3 color = _Color.rgb * (ring + dash * 0.5 * fine + soft + arcLight * fine) + hot * arc * fine + _Core.rgb * core;
                color += _Color.rgb * (1.0 - fine) * 0.12 * step(r, 1.0);
                return half4(color * IN.one.x, 1);
            }
            ENDHLSL
        }
    }
}
