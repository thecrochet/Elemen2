// HubRaceHole: a hole in a flat floor (the entrance of a hub race, and the hole in the sky where the ball comes out).
// Nothing is cut: the eye ray of each pixel is followed into a tunnel UNDER the floor, so the well really goes down when the camera moves.
// The mesh is made by Elemento > Hub > Build Races (HubRace_Hole). Each corner says what it draws (TEXCOORD1.x):
//   0  HOLE    the opening, the walls of the tunnel with their fire spirals, and the glow on the floor around it
//   1  RIM     the small broken blocks around the edge (picture only)
//   2  EMBER   the sparks: they float above the edge, and are pulled in when the ball is near
// The hole looks along the green arrow (local +Y): on a floor it points up, in the sky it points down.
// HubRaceHole.Draw (in HubRacePortal.cs) sends the shape and the movement. The colors and the look are in the material.
Shader "Elemento/Hub/HubRaceHole"
{
    Properties
    {
        [HDR] _Color ("Fire Color (HDR)", Color) = (1.5, 0.55, 0.2, 1)
        [HDR] _Hot ("Hot Color (HDR)", Color) = (3.2, 1.9, 0.9, 1)

        [Header(Tunnel)]
        _Dark ("Gets Dark With The Depth (bigger = sooner)", Range(0.1, 3)) = 0.45
        _Narrow ("Gets Narrow With The Depth", Range(0, 0.6)) = 0.14
        _Arms ("Fire Spirals (whole number)", Range(1, 8)) = 3
        _Twist ("Turn Of The Spirals (radians per unit of depth)", Range(0, 4)) = 1.1

        [Header(Edge)]
        _Lip ("Bright Line Half Width (world units)", Range(0.005, 0.2)) = 0.045
        _Glow ("Glow On The Floor Around It", Range(0, 1)) = 0.16
        _Ragged ("Ragged Edge (world units)", Range(0, 0.4)) = 0.1

        [Header(Rim and embers)]
        _RimFill ("Broken Blocks: Face Color", Color) = (0.03, 0.02, 0.018, 1)
        _RimLine ("Broken Blocks: Edge Light", Range(0, 2)) = 0.7
        _EmberSize ("Ember Size (world units)", Range(0.01, 0.2)) = 0.05

        [Header(Set by the script)]
        _Shape ("Half width, half height, roundness (2 = circle, 1 = eye), flash", Vector) = (1.7, 1.7, 2, 0)
        _Motion ("Spin, flow, ball is near (0 to 1), light", Vector) = (0, 0, 0, 1)
        _Pull ("Edge pulled toward: x, z (direction), how much, rim blocks (0 to 1)", Vector) = (1, 0, 0, 1)
        _Sealed ("The hatch: rim blocks in line (0 to 1), fire hidden (0 to 1)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha   // premultiplied: the tunnel hides the floor, the glow is added to it
            ZWrite On                    // and it is drawn BEFORE the ball (see the Queue), which is see-through: the ball is always over it
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _Hot;
                float4 _RimFill;
                float4 _Shape;
                float4 _Motion;
                float4 _Pull;
                float4 _Sealed;
                float _Dark;
                float _Narrow;
                float _Arms;
                float _Twist;
                float _Lip;
                float _Glow;
                float _Ragged;
                float _RimLine;
                float _EmberSize;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;    // hole: the place. rim: the corner around the middle of its block (x = outward, z = along the edge)
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;   // rim: place on the face (0 to 1). ember: corner (-1 to 1)
                float3 data       : TEXCOORD1;   // x = what it draws, y = angle around the hole, z = a random number
                float4 straight   : TEXCOORD3;   // rim: the same corner when the ring is repaired, w = its place in the ring (0 to 1)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 place      : TEXCOORD0;   // local
                float2 uv         : TEXCOORD1;
                float2 look       : TEXCOORD2;   // x = what it draws, y = light
            };

            // the edge is stretched toward one side: everything there is this much farther out
            float Bulge(float2 dir)
            {
                float k = saturate(dot(dir, _Pull.xy));
                return 1.0 + _Pull.z * k * k * k;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.uv = IN.uv;
                OUT.look = float2(IN.data.x, 1.0);
                float3 p = IN.positionOS.xyz;
                float3 posWS;

                // the hatch is sealed: the broken blocks jump into line, one after the other
                float inLine = 0.0;
                if (IN.data.x > 0.5 && IN.data.x < 1.5) inLine = saturate((_Sealed.x * 1.35 - IN.straight.w) / 0.35);
                float jump = sin(inLine * PI) * 0.4;
                inLine = smoothstep(0.0, 1.0, inLine);

                float2 dir;
                sincos(lerp(IN.data.y, IN.straight.w * TWO_PI, inLine), dir.y, dir.x);
                float edge = _Shape.x * Bulge(dir);

                if (IN.data.x < 0.5)
                {
                    posWS = TransformObjectToWorld(p);
                }
                else if (IN.data.x < 1.5)
                {
                    float size = _Pull.w;
                    float lift = sin(_Time.y * (0.6 + IN.data.z) + IN.data.z * 40.0) * 0.03 + _Motion.z * 0.08 * IN.data.z;
                    lift = lift * (1.0 - inLine) + jump;
                    p = lerp(p, IN.straight.xyz, inLine);
                    float2 flat = dir * (edge + lerp(0.12 + 0.15 * IN.data.z, 0.24, inLine) + p.x * size) + float2(-dir.y, dir.x) * p.z * size;
                    p = float3(flat.x, (p.y + 0.04 + lift) * size, flat.y);
                    posWS = TransformObjectToWorld(p);
                    OUT.look.y = (saturate(-IN.normalOS.x) + 0.35 * saturate(IN.normalOS.y)) * (1.0 - _Sealed.y);   // the faces that see the fire
                }
                else
                {
                    float t = frac(_Motion.y * (0.12 + 0.1 * IN.data.z) + IN.data.z * 7.77);
                    float near = _Motion.z;
                    float a = IN.data.y + _Motion.x * 0.25 + near * t * t * 2.6;
                    float idleRadius = edge * (0.92 + 0.3 * frac(IN.data.z * 13.7));
                    float pullRadius = edge * lerp(1.9, 0.35, t * t);
                    float radius = lerp(idleRadius, pullRadius, near);
                    float height = lerp(0.1 + t * 1.3, 0.95 * (1.0 - t * t) + 0.08, near);
                    p = float3(cos(a) * radius, height, sin(a) * radius);
                    posWS = TransformObjectToWorld(p);

                    float size = _EmberSize * (0.6 + 0.8 * frac(IN.data.z * 5.3)) * _Pull.w;
                    posWS += (UNITY_MATRIX_V[0].xyz * IN.uv.x + UNITY_MATRIX_V[1].xyz * IN.uv.y) * size;
                    OUT.look.y = sin(t * PI) * (1.0 - _Sealed.y);   // comes up, goes out
                }

                OUT.place = p;
                OUT.positionCS = TransformWorldToHClip(posWS);
                return OUT;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            // smooth random values in space, 0 to 1
            float Noise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            // the walls of the tunnel, seen through the opening at p
            float3 Tunnel(float2 p, float3 ray, float radius)
            {
                // a cone that gets narrow with the depth: where does the ray touch it?
                float down = max(-ray.y, 0.02);
                float r0 = max(radius, 0.05);
                float a = dot(ray.xz, ray.xz) - _Narrow * _Narrow * down * down;
                float b = dot(p, ray.xz) + r0 * _Narrow * down;
                float c = min(dot(p, p) - r0 * r0, -0.02);
                float t = -c / max(b + sqrt(max(b * b - a * c, 0.0)), 1e-4);

                float2 wall = p + ray.xz * t;
                float depth = down * t;
                float2 around = wall / max(length(wall), 1e-4);

                // the pattern is turned with the depth: a spiral. (cos, sin) has no seam, an angle has one.
                float turn = depth * _Twist + _Motion.x;
                float s, co;
                sincos(turn, s, co);
                float2 turned = float2(around.x * co - around.y * s, around.x * s + around.y * co);
                float n = Noise(float3(turned * 2.2, depth * 1.1 - _Motion.y)) * 0.65 + Noise(float3(turned * 5.0, depth * 2.4 - _Motion.y * 1.7)) * 0.35;

                float arm = 0.5 + 0.5 * cos((atan2(turned.y, turned.x) + n * 0.9) * round(_Arms));
                arm = arm * arm * arm;
                float fire = arm * (0.25 + n) + n * n * 0.12;
                float fade = exp(-depth * _Dark);

                float3 col = lerp(_Color.rgb, _Hot.rgb, saturate(fire * 1.6 - 0.9)) * fire * fade;
                col += _Color.rgb * exp(-depth * 5.0) * 0.5;                                              // the lip catches the light
                float ring = abs(frac(depth * 1.1 - _Motion.y * 0.35) - 0.5) * 2.0;                      // rings that flow into the dark
                col += _Color.rgb * smoothstep(0.93, 1.0, ring) * fade * 0.45;
                return col;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float light = _Motion.w;

                if (IN.look.x > 1.5)
                {
                    float away = dot(IN.uv, IN.uv);
                    clip(min(1.0 - away, IN.look.y - 0.001));
                    return half4(_Hot.rgb * exp(-away * 3.0) * (1.0 - away) * IN.look.y * light, 0);
                }

                if (IN.look.x > 0.5)
                {
                    clip(_Pull.w - 0.02);
                    float2 border = min(IN.uv, 1.0 - IN.uv);
                    float2 px = max(fwidth(IN.uv), 1e-4);
                    float2 lines = 1.0 - smoothstep(px * 0.8, px * 2.2, border);
                    float edgeLine = max(lines.x, lines.y);
                    float3 col = _RimFill.rgb + _Color.rgb * (edgeLine * _RimLine * (0.35 + IN.look.y) + IN.look.y * 0.22);
                    return half4(col * light, 1);
                }

                float3 eye = TransformWorldToObject(GetCameraPositionWS());
                float3 ray = normalize(IN.place - eye);
                clip(-ray.y);   // seen from behind: nothing

                // the opening is a circle, then an eye that closes: the long side follows the picture
                float2 p = IN.place.xz;
                float2 dir = p / max(length(p), 1e-4);
                float2 q = p / Bulge(dir);
                float2 wide = TransformWorldToObjectDir(UNITY_MATRIX_V[0].xyz).xz;
                wide /= max(length(wide), 1e-4);
                float2 e = abs(float2(dot(q, wide), dot(q, float2(-wide.y, wide.x))));

                float w = max(_Shape.x, 0.001), h = max(_Shape.y, 0.001), n = _Shape.z;
                float inY = pow(max(e.y / h, 1e-5), n - 1.0);
                float value = (e.x / w) * (e.x / w) + inY * e.y / h - 1.0;
                float2 slope = float2(2.0 * e.x / (w * w), n * inY / h);
                float d = value / max(length(slope), 0.001);   // about the distance to the edge, in world units (negative = inside)

                float ragged = Noise(float3(dir * 3.0, _Motion.y * 0.8)) - 0.5;
                d += ragged * 2.0 * min(_Ragged, h * 0.5) * (1.0 - _Sealed.x);

                float aa = max(fwidth(d), 0.002);
                aa = min(aa, 0.25);
                float inside = 1.0 - smoothstep(-aa, aa, d);
                float lineLight = 1.0 - smoothstep(_Lip, _Lip + aa * 1.5, abs(d));
                float glow = exp(-max(d, 0.0) * 1.7) * _Glow * (1.0 + _Motion.z * 0.6) * saturate(h * 3.0);
                glow *= saturate((5.6 - length(p)) * 0.6);   // never cut by the end of the quad
                float shown = 1.0 - _Sealed.y;
                glow *= shown;
                lineLight *= shown;

                float3 inner = Tunnel(q, ray, max(w, h));
                float flash = _Shape.w;
                inner += _Hot.rgb * flash;

                float open = saturate(w * 8.0);
                float3 col = inner * inside + _Hot.rgb * lineLight * (0.8 + flash) + _Color.rgb * glow * (1.0 - inside);
                float soft = smoothstep(0.0, 1.0, saturate(1.0 - length(p) / 5.6));
                col += _Hot.rgb * flash * exp(-abs(d) * 1.8) * soft * soft;

                float alpha = inside * open;
                col *= light * open;
                clip(max(alpha, max(col.r, max(col.g, col.b))) - 0.004);
                return half4(col, alpha * saturate(light * 4.0));
            }
            ENDHLSL
        }
    }
}
