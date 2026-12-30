// HubMap: the map of the hub travel, seen from above by its own flat camera (orthographic). Everything on it is drawn by this one shader.
// The meshes are made by HubMap.Ink. Each corner says what it belongs to (its "kind"), and the shader gives it its real thickness here,
// so a line is never thinner than about a pixel and a half.
//
// NORMAL = the way the corner moves away from its line or its middle (x and z)
// COLOR  = color, alpha = how much it hides what is under it
// UV0    line: side (-1 or 1), half width, place along the line, room for the glow    shape: half size x, half size z, line width, room for the glow
// UV1    kind, world (0 = always lit, 1 to 4) or road, lit (0 or 1), a number of its own
//
// No fog on purpose: the map is far under the hub.
Shader "Elemento/Hub/HubMap"
{
    Properties
    {
        [Header(Chips)]
        _ModelLight ("Light Of The Chips", Range(0, 4)) = 1
        _DarkLight ("Light Of A Closed World", Range(0, 1)) = 0.16
        [Header(Network)]
        [HDR] _Gold ("Trace (HDR)", Color) = (1.7, 0.72, 0.07, 1)
        [HDR] _GoldEdge ("Trace Edge (HDR)", Color) = (0.75, 0.30, 0.015, 1)
        [HDR] _GoldGlow ("Trace Glow (HDR)", Color) = (0.16, 0.08, 0.008, 1)
        _DeadContact ("Dead Contact", Color) = (0.24, 0.26, 0.31, 1)
        [HDR] _Electric ("Electricity (HDR)", Color) = (4.5, 3.9, 2.4, 1)
        [HDR] _FrameColor ("Frame (HDR)", Color) = (1.7, 1.7, 1.7, 1)
        _RouteLight ("Light Of The Chosen Way", Range(1, 4)) = 1.3
        [Header(Electricity)]
        _ArcWidth ("Arc Half Width", Range(0.01, 0.5)) = 0.09
        _ArcHeight ("Arc Zigzag Height", Range(0, 1.5)) = 0.42
        _ArcCells ("Arc Zigzags Per Unit", Range(0.2, 6)) = 1.7
        _ArcRate ("New Shapes Per Second", Range(0, 30)) = 10
        [Header(Set by HubMap)]
        _Worlds ("Worlds Lit", Vector) = (1, 1, 1, 1)
        _Route ("From Road, To Road, Length, On", Vector) = (-1, -1, 1, 0)
        _Flow ("Head, Tail, On, Trace Jag", Vector) = (0, 1, 0, 0)
        _Frame ("Frame x z size on", Vector) = (0, 0, 1, 0)
        _Ball ("Ball x z size on", Vector) = (0, 0, 1, 0)
        _BallColor ("Ball Color", Color) = (0.7, 0.35, 1, 1)
        _Head ("Head x z size on", Vector) = (0, 0, 1, 0)
        _Calm ("Flashes Off", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // the same numbers as HubMap.Ink
            #define K_LINE 0
            #define K_TRACE 1
            #define K_LINK 2
            #define K_FILL 3
            #define K_HALO 4
            #define K_CIRCLE 5
            #define K_FRAME 6
            #define K_BALL 7
            #define K_HEAD 8

            CBUFFER_START(UnityPerMaterial)
                float4 _Gold;
                float4 _GoldEdge;
                float4 _GoldGlow;
                float4 _DeadContact;
                float4 _Electric;
                float4 _FrameColor;
                float4 _Worlds;
                float4 _Route;
                float4 _Flow;
                float4 _Frame;
                float4 _Ball;
                float4 _BallColor;
                float4 _Head;
                float _ModelLight;
                float _DarkLight;
                float _RouteLight;
                float _ArcWidth;
                float _ArcHeight;
                float _ArcCells;
                float _ArcRate;
                float _Calm;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float4 uv0        : TEXCOORD0;
                float4 uv1        : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float4 place      : TEXCOORD0;             // line: across, along. shape: x, z from its middle
                nointerpolation float4 size : TEXCOORD1;   // half width or half sizes, line width, room
                nointerpolation float4 kind : TEXCOORD2;
            };

            // size of a pixel on the map
            float Pixel()
            {
                return unity_OrthoParams.y * 2.0 / max(_ScaledScreenParams.y, 1.0);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 at = IN.positionOS.xyz;
                float pixel = Pixel();
                int kind = (int)round(IN.uv1.x);

                OUT.color = IN.color;
                OUT.size = IN.uv0;
                OUT.kind = IN.uv1;
                OUT.place = 0;

                if (kind <= K_LINK)
                {
                    float width = max(IN.uv0.y, pixel * 0.75);
                    float reach = width + max(IN.uv0.w, pixel);
                    at += IN.normalOS * (IN.uv0.x * reach);
                    OUT.place.xy = float2(IN.uv0.x * reach, IN.uv0.z);
                    OUT.size.x = width;
                }
                else if (kind != K_FILL)
                {
                    float2 halfSize = IN.uv0.xy;
                    if (kind == K_FRAME) { at.xz = _Frame.xy; halfSize = _Frame.zz; }
                    if (kind == K_BALL) { at.xz = _Ball.xy; halfSize = _Ball.zz; }
                    if (kind == K_HEAD) { at.xz = _Head.xy; halfSize = _Head.zz; }
                    float2 corner = IN.normalOS.xz * (halfSize + IN.uv0.w + pixel);
                    at.xz += corner;
                    OUT.place.xy = corner;
                    OUT.size.xy = halfSize;
                }

                OUT.positionCS = TransformObjectToHClip(at);
                return OUT;
            }

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.x, p.y, p.x) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            // a jagged line: x = how far it is from the middle here, y = its slope
            float2 Zigzag(float along, float cells, float shape)
            {
                float cell = along * cells, i = floor(cell);
                float a = Hash(float2(i + 71.0, shape)) * 2.0 - 1.0, b = Hash(float2(i + 72.0, shape)) * 2.0 - 1.0;
                return float2(lerp(a, b, cell - i), (b - a) * cells);
            }

            // the electricity on a line: x = the sharp arc, y = the soft light around it.
            // The soft light follows the straight line, not the zigzags: it would show streaks and square patches
            float2 Bolt(float across, float along, float height, float width, float pixel, float seed)
            {
                float shape = floor(_Time.y * _ArcRate) * (1.0 - _Calm) + seed;
                float2 big = Zigzag(along, _ArcCells, shape), small = Zigzag(along, _ArcCells * 3.1, shape + 37.0);
                float2 jag = (big + small * 0.35) * height * (1.0 - _Calm);

                // divided by the slope: the steep parts are not thicker
                float sharp = abs(across - jag.x) / sqrt(1.0 + jag.y * jag.y);
                width = max(width, pixel * 0.75);
                return float2(saturate((width - sharp) / pixel + 0.5), exp(-across * across * 5.0));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                int kind = (int)round(IN.kind.x);
                float pixel = Pixel();
                float3 color = IN.color.rgb;
                float hide = IN.color.a;

                // ---------- the chips
                if (kind == K_LINE || kind == K_FILL || kind == K_HALO)
                {
                    int world = (int)round(IN.kind.y);
                    float lit = world <= 0 ? 1.0 : _Worlds[min(world, 4) - 1];
                    float grey = dot(color, float3(0.35, 0.4, 0.25));
                    float shown = 1.0;

                    if (kind == K_LINE)
                    {
                        float away = abs(IN.place.x) - IN.size.x;
                        shown = saturate(0.5 - away / pixel);
                        hide *= shown;   // only the line itself hides, never its soft light
                        if (IN.size.w > 0.0) shown += exp(-max(away, 0.0) * 5.0 / IN.size.w) * 0.22 * lit * saturate((IN.size.w - away) / IN.size.w);
                    }
                    else if (kind == K_HALO)
                    {
                        float2 q = abs(IN.place.xy) - IN.size.xy;
                        float away = length(max(q, 0.0));
                        float fade = saturate(1.0 - away / IN.size.w);
                        shown = fade * fade * fade * lit;
                    }

                    float3 closed = lerp(grey.xxx, color, 0.35) * _DarkLight;
                    return half4(lerp(closed, color, lit) * (shown * _ModelLight), hide);
                }

                // ---------- the network
                float isLit = IN.kind.z;
                int road = (int)round(IN.kind.y);
                bool isFrom = road == (int)round(_Route.x), isTo = road == (int)round(_Route.y);
                float onRoute = (isFrom || isTo) && road >= 0 ? _Route.w : 0.0;

                if (kind == K_TRACE || kind == K_LINK)
                {
                    // place on the whole way: 0 = the ring he leaves
                    float along = isTo ? _Route.z - IN.place.y : IN.place.y;
                    float across = isTo ? -IN.place.x : IN.place.x;
                    float behind = _Flow.x - along;
                    float current = _Flow.z * step(0.0, behind) * exp(-max(behind, 0.0) / max(_Flow.y, 0.01)) * step(0.001, onRoute);

                    float3 light = 0;
                    hide = 0;
                    if (kind == K_TRACE)
                    {
                        float away = abs(IN.place.x);
                        float body = saturate((IN.size.x - away) / pixel + 0.5);
                        float core = smoothstep(IN.size.x, IN.size.x * 0.45, away);
                        float glow = exp(-max(away - IN.size.x, 0.0) * 4.0) * saturate((IN.size.x + IN.size.w - away) / IN.size.w);
                        light = (lerp(_GoldEdge.rgb, _Gold.rgb, core) * body + _GoldGlow.rgb * glow) * lerp(1.0, _RouteLight, onRoute);
                        hide = body;

                        float2 bolt = Bolt(across, along, _Flow.w, _ArcWidth * 1.8, pixel, 3.0);
                        light += (_Electric.rgb * bolt.x + _Gold.rgb * bolt.y) * current;
                    }
                    else
                    {
                        // inside the CPU there is nothing at rest. Both ends stay in the middle of their circle
                        float ends = saturate(IN.color.a);
                        float2 bolt = Bolt(across, along, _ArcHeight * ends, _ArcWidth, pixel, 11.0);
                        float2 second = Bolt(across, along, _ArcHeight * 1.5 * ends, _ArcWidth * 0.4, pixel, 29.0) * (1.0 - _Calm);
                        light = (_Electric.rgb * (bolt.x + second.x * 0.6) + (_GoldEdge.rgb * 1.5 + _Gold.rgb * 0.5) * bolt.y * ends) * lerp(1.0, 0.55, _Calm);
                        light *= max(onRoute * (1.0 - _Flow.z), current * 1.3);
                    }
                    return half4(light, hide);
                }

                float far = length(IN.place.xy);
                if (kind == K_CIRCLE)
                {
                    float away = abs(far - IN.size.x);
                    float body = saturate((IN.size.z - away) / pixel + 0.5);
                    float core = smoothstep(IN.size.z, IN.size.z * 0.45, away);
                    float glow = exp(-max(away - IN.size.z, 0.0) * 4.0) * saturate((IN.size.x + IN.size.w - far) / IN.size.w);
                    float3 gold = lerp(_GoldEdge.rgb, _Gold.rgb, core) * body + _GoldGlow.rgb * glow;
                    float3 light = lerp(_DeadContact.rgb * body, gold * lerp(1.0, _RouteLight, onRoute), isLit);
                    return half4(light, body);
                }

                if (kind == K_FRAME)
                {
                    // four corners only
                    float2 q = abs(IN.place.xy);
                    float outside = max(q.x, q.y);
                    float body = saturate((IN.kind.w - abs(outside - IN.size.x)) / pixel + 0.5) * step(IN.size.x * 0.55, min(q.x, q.y));
                    return half4(_FrameColor.rgb * (body * _Frame.w), 0);
                }

                // the ball and the head of the current: a bright middle with short rays
                float isBall = kind == K_BALL ? 1.0 : 0.0;
                float4 what = isBall > 0.5 ? _Ball : _Head;
                float unit = far / max(what.z, 0.001);
                float shape = floor(_Time.y * _ArcRate) * (1.0 - _Calm);
                float turn = (atan2(IN.place.y, IN.place.x) / 6.28319 + 0.5) * 9.0;
                float ray = floor(turn);
                float side = abs(frac(turn) - 0.5 - (Hash(float2(ray, shape)) - 0.5) * 0.5) * unit;
                float longRay = 0.45 + 0.55 * Hash(float2(ray + 40.0, shape));
                float rays = saturate(1.0 - side * 14.0) * saturate((longRay - unit) * 5.0) * (1.0 - _Calm);
                float middle = exp(-unit * unit * 14.0), soft = exp(-unit * 3.5) * saturate(1.0 - unit);

                float3 hot = isBall > 0.5 ? _BallColor.rgb : _Electric.rgb;
                float3 light = hot * (middle * 1.6 + rays + soft * 0.5) + (isBall > 0.5 ? middle * middle * 0.8 : 0.0);
                return half4(light * what.w, 0);
            }
            ENDHLSL
        }
    }
}
