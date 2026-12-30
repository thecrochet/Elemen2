// HubRaceHatch: the metal iris that shuts the hole of a hub race once the race is won, with ONE flat lightning bolt drawn on it.
// The mesh is made by Elemento > Hub > Build Races (HubRace_Hatch). Each corner says what it draws (TEXCOORD0.x):
//   3        the IRIS: a flat square, the 8 blades are drawn in it, so any opening is always clean
//   4        the RING of light that runs over the floor when the hatch is sealed
// The bolt belongs to the blades: each one keeps its own piece of it, so it breaks and slides away with them. It never stands up.
// HubRaceHatch.Draw (in HubRacePortal.cs) sends the shape and the movement. The colors and the look are in the material.
Shader "Elemento/Hub/HubRaceHatch"
{
    Properties
    {
        [Header(Iris)]
        _Metal ("Metal", Color) = (0.03, 0.027, 0.027, 1)
        _Sheen ("Light On The Metal", Range(0, 0.5)) = 0.1
        [HDR] _Seam ("Seams: World Color (HDR)", Color) = (1.6, 0.6, 0.2, 1)
        _SeamDim ("Seams When Shut", Range(0, 1)) = 0.22
        _SeamWidth ("Seam Width (world units)", Range(0.002, 0.08)) = 0.016
        _Curve ("Blades: Curve (radians)", Range(0, 2.5)) = 1.0
        _Twist ("Blades: Turn While They Open (radians)", Range(0, 2)) = 0.8

        [Header(Bolt)]
        [HDR] _BoltColor ("Bolt Color (HDR)", Color) = (3.0, 2.2, 0.55, 1)
        [HDR] _BoltGlow ("Circle And Soft Light (HDR)", Color) = (2.2, 1.4, 0.18, 1)
        _BoltSize ("Radius Of Its Circle (part of the hatch)", Range(0.2, 0.9)) = 0.6
        _BoltWide ("Bolt Width (1 = normal)", Range(0.5, 2)) = 1.25
        _BoltDark ("Metal Inside The Circle", Range(0, 1)) = 0.35

        [Header(Blending)]
        [Enum(Off, 0, On, 1)] _ZWrite ("Hides What Is Behind", Float) = 1

        [Header(Set by the script)]
        _Iris ("Radius, opening (0 to 1), light of the seams, flash", Vector) = (2.2, 0, 0, 0)
        _Bolt ("Bolt: lit from the top (0 to 1), light", Vector) = (1, 1, 0, 0)
        _Look ("(empty), (empty), ring radius, ring light", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-9" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha   // premultiplied: the metal hides the hole, the light is added
            ZWrite [_ZWrite]             // the iris comes just after the hole and before the ball, which is see-through (as HubRaceHole)
            Cull Off
            Offset -3, -3

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Metal;
                float4 _Seam;
                float4 _BoltColor;
                float4 _BoltGlow;
                float4 _Iris;
                float4 _Bolt;
                float4 _Look;
                float _Sheen;
                float _SeamDim;
                float _SeamWidth;
                float _Curve;
                float _Twist;
                float _BoltSize;
                float _BoltWide;
                float _BoltDark;
                float _ZWrite;
            CBUFFER_END

            #define BLADES 8

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 part       : TEXCOORD0;   // x = what it draws (see above)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS      : TEXCOORD0;
                float3 place      : TEXCOORD1;   // xz = from the middle (world units)
                float  part       : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                // the ring is not there most of the time: no square at all
                float size = IN.part.x < 3.5 ? _Iris.x + 0.1 : (_Look.w > 0.001 ? _Look.z + 1.5 : 0.0);

                Varyings OUT;
                OUT.part = IN.part.x;
                OUT.place = float3(IN.positionOS.x * size, IN.positionOS.y, IN.positionOS.z * size);
                OUT.posWS = TransformObjectToWorld(OUT.place);
                OUT.positionCS = TransformWorldToHClip(OUT.posWS);
                return OUT;
            }

            // a thin line where "away" is 0, never thinner than a pixel
            float Line(float away, float width, float px)
            {
                return 1.0 - smoothstep(width, width + px * 1.5, abs(away));
            }

            // distance to the bolt (below 0 = inside). It fits in a circle of radius 1, its tip is toward +y.
            float Bolt(float2 p)
            {
                const float2 corners[6] = { float2(0.22, 0.95), float2(-0.46, -0.13), float2(-0.05, -0.13),
                                            float2(-0.22, -0.95), float2(0.46, 0.13), float2(0.05, 0.13) };
                p.x /= _BoltWide;
                float best = 1e3, inside = 1.0;
                for (int i = 0; i < 6; i++)
                {
                    float2 a = corners[i], b = corners[i == 0 ? 5 : i - 1];
                    float2 e = b - a, w = p - a;
                    float2 away = w - e * saturate(dot(w, e) / dot(e, e));
                    best = min(best, dot(away, away));
                    bool3 side = bool3(p.y >= a.y, p.y < b.y, e.x * w.y > e.y * w.x);
                    if (all(side) || !any(side)) inside = -inside;
                }
                return inside * sqrt(best);
            }

            half4 Iris(Varyings IN)
            {
                float2 p = IN.place.xz;
                float r = length(p);
                float radius = _Iris.x;
                float px = max(max(fwidth(p.x), fwidth(p.y)), 1e-4);

                // the picture is turned more and more from the opening to the rim: straight sides, then curved blades
                float open = _Iris.y * (radius + 0.12);
                float s, c;
                sincos(_Twist * _Iris.y - _Curve * max(r - open, 0.0) / radius, s, c);
                float2 q = float2(p.x * c - p.y * s, p.x * s + p.y * c);

                // The opening has 8 sides. Outside of it each place belongs to ONE blade: behind the side of the blade before, in front of its own.
                float before = -1, outside = -1e3, own = 1, other = 1, along = 0, blade = 0;
                float2 facing = float2(1, 0);
                for (int i = -1; i < BLADES; i++)
                {
                    float2 n;
                    sincos(i * TWO_PI / BLADES, n.y, n.x);
                    float d = dot(q, n) - open;
                    if (i >= 0 && d > 0.0 && before <= 0.0)
                    {
                        own = d;                              // to its own edge: it lies on the next blade
                        other = -before;                      // to the edge of the blade that lies on it
                        along = dot(q, float2(-n.y, n.x));
                        blade = i;
                        facing = n;
                    }
                    outside = max(outside, d);
                    before = d;
                }

                float solid = smoothstep(0.0, px, outside) * smoothstep(0.0, px, radius + 0.08 - r);
                clip(solid - 0.01);

                // metal: each blade is tilted a little, so each one takes the light in its own way
                float2 tilt = float2(facing.x * c + facing.y * s, -facing.x * s + facing.y * c);
                float3 normal = normalize(float3(tilt.x * 0.3, 1.0, tilt.y * 0.3));
                float3 eye = normalize(GetCameraPositionWS() - IN.posWS);
                float shine = pow(saturate(dot(normal, normalize(eye + float3(0.35, 0.8, 0.45)))), 14.0);
                float shadow = 1.0 - 0.75 * exp(-other * 5.0);
                float3 metal = _Metal.rgb * (0.7 + 0.6 * frac(blade * 0.618)) + (_Metal.rgb * 1.5 + 0.02) * shine * _Sheen * 10.0;
                metal *= 1.5 * shadow * (0.75 + 0.25 * saturate(own * 1.5));
                metal += _Metal.rgb * 2.0 * Line(own - _SeamWidth * 2.5, _SeamWidth * 0.6, px);   // the bevel along its edge

                // the seams
                float light = lerp(_SeamDim, 1.0, _Iris.z) + _Iris.w;
                float seam = Line(own, _SeamWidth, px);
                float spill = (exp(-own * 9.0) + exp(-other * 7.0)) * 0.12 * (_Iris.z + _Iris.w);
                float3 col = metal + _Seam.rgb * (seam + spill) * light;

                // 2 rivets and a thin cut on each blade, they move with it
                float2 at = float2(along, own) / radius;
                float rivet = min(length(at - float2(0.80, 0.26)), length(at - float2(0.56, 0.20))) * radius;
                float fine = saturate(0.02 / px);   // from far they would only flicker
                col *= 1.0 - 0.5 * fine * (1.0 - smoothstep(0.03, 0.05, rivet));
                col += _Seam.rgb * light * 0.3 * fine * (Line(rivet - 0.045, 0.004, px) + 0.35 * Line(own - 0.17 * radius, 0.003, px));

                // The bolt. Where was this piece of blade when the hatch was shut? There we read the picture: shut, it is whole; open, it goes with the blades.
                float2 shut = q - facing * open;
                float2 last = float2(facing.x + facing.y, facing.y - facing.x) * 0.70711;   // the blade before this one (45 degrees back)
                float seen = 1.0 - smoothstep(-px, px, dot(shut, last));                     // what it covered when shut has no picture
                if (_Iris.y < 0.001) seen = 1.0;
                float s0, c0;
                sincos(-_Curve * length(shut) / radius, s0, c0);
                shut = float2(shut.x * c0 + shut.y * s0, -shut.x * s0 + shut.y * c0);

                float circle = _BoltSize * radius, from = length(shut);
                float2 at0 = shut / circle;
                float bolt = Bolt(at0 * 1.06) * circle;
                float lit = smoothstep(0.0, 0.12, _Bolt.x * 1.15 - (0.5 - at0.y * 0.5));   // from its tip down
                float power = lit * _Bolt.y * seen;

                float room = 1.0 - smoothstep(circle - px, circle, from);
                col *= lerp(1.0, _BoltDark, room * _Bolt.y);
                float fill = 1.0 - smoothstep(-px * 0.5, px, bolt);
                float glow = exp(-max(bolt, 0.0) * 5.5) * 0.3 * room + exp(-abs(from - circle) * 9.0) * 0.12;
                glow *= lerp(1.0, 0.3, saturate(_Iris.y * 2.0));   // open: the pieces of the bolt stay clear
                col += _BoltGlow.rgb * (Line(from - circle, 0.028, px) * 0.8 + glow) * power;
                col = lerp(col, _BoltColor.rgb * (1.0 + 0.35 * _Iris.w), fill * power);
                col += _BoltColor.rgb * fill * seen * 0.03;   // not lit yet: engraved

                return half4(col * solid, solid);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                if (IN.part < 3.5) return Iris(IN);

                // the ring: a sharp front, a soft light behind it
                float ahead = length(IN.place.xz) - _Look.z;
                float front = ahead > 0.0 ? exp(-ahead * 9.0) : exp(ahead * 1.6) * 0.45 + exp(ahead * 9.0) * 0.55;
                front *= _Look.w * smoothstep(1.4, 0.6, ahead) * smoothstep(_Iris.x, _Iris.x + 0.6, length(IN.place.xz));
                clip(front - 0.003);
                return half4(_Seam.rgb * front, 0);
            }
            ENDHLSL
        }
    }
}
