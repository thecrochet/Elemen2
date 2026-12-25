// HubRaceHatch: the metal iris that shuts the hole of a hub race once its atom is owned, and the atom engraved on its lock.
// The meshes are made by Elemento > Hub > Build Races. Each corner says what it draws (TEXCOORD0.x):
//   0, 1, 2  the SIGN: nucleus, orbits, electrons (HubRace_HatchSign). It lies flat on the lock, or stands above it as a hologram.
//   3        the IRIS (HubRace_Hatch): a flat square, the 8 blades are drawn in it, so any opening is always clean
//   4        the RING of light that runs over the floor when the hatch is sealed
// HubRaceHatch.Draw (in HubRacePortal.cs) sends the shape and the movement. The colors and the look are in the 2 materials.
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
        _Plate ("Lock Plate Radius (world units)", Range(0.1, 2)) = 0.82

        [Header(Atom sign)]
        [HDR] _Color ("Sign Color (HDR)", Color) = (1.5, 1.55, 1.65, 1)
        _SignSize ("Sign Size (1 = 0.9 wide)", Range(0.3, 4)) = 1.4
        _Engraved ("Light When Engraved (hologram = 1)", Range(0, 1)) = 0.6
        _Orbit ("Orbit Light (nucleus = 1)", Range(0, 1)) = 0.7
        _MinWidth ("Smallest Line (part of the distance)", Range(0, 0.004)) = 0.0009

        [Header(Blending)]
        [Enum(Off, 0, On, 1)] _ZWrite ("Hides What Is Behind (iris only)", Float) = 1

        [Header(Set by the script)]
        _Iris ("Radius, opening (0 to 1), light of the seams, flash", Vector) = (2.2, 0, 0, 0)
        _Sign ("Height, standing (0 to 1), turn, lit from the nucleus (0 to 1)", Vector) = (0, 0, 0, 1)
        _Look ("Lock plate (0 to 1), light of the sign, ring radius, ring light", Vector) = (1, 1, 0, 0)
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
                float4 _Color;
                float4 _Iris;
                float4 _Sign;
                float4 _Look;
                float _Sheen;
                float _SeamDim;
                float _SeamWidth;
                float _Curve;
                float _Twist;
                float _Plate;
                float _SignSize;
                float _Engraved;
                float _Orbit;
                float _MinWidth;
                float _ZWrite;
            CBUFFER_END

            #define BLADES 8

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;      // sign: out of the thin part
                float2 part       : TEXCOORD0;   // x = what it draws (see above). sign: y = radius of the thin part
                float3 axis       : TEXCOORD1;   // electron: the axis of its orbit
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS      : TEXCOORD0;
                float3 place      : TEXCOORD1;   // xz = from the middle (world units), y = light of the sign
                float  part       : TEXCOORD2;
            };

            float3 Turned(float3 p, float3 axis, float angle)
            {
                float s, c;
                sincos(angle, s, c);
                return p * c + cross(axis, p) * s + axis * dot(axis, p) * (1.0 - c);
            }

            // flat on the lock (the atom seen from the front, laid down), or standing
            float3 Stand(float3 p)
            {
                p.z *= lerp(0.03, 1.0, _Sign.y);
                p = Turned(p, float3(1, 0, 0), (1.0 - _Sign.y) * HALF_PI);
                return Turned(p, float3(0, 1, 0), _Sign.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.part = IN.part.x;
                OUT.place = 0;

                if (IN.part.x > 2.5)
                {
                    // the ring is not there most of the time: no square at all
                    float size = IN.part.x < 3.5 ? _Iris.x + 0.1 : (_Look.w > 0.001 ? _Look.z + 1.5 : 0.0);
                    float3 p = float3(IN.positionOS.x * size, IN.positionOS.y, IN.positionOS.z * size);
                    OUT.place = p;
                    OUT.posWS = TransformObjectToWorld(p);
                    OUT.positionCS = TransformWorldToHClip(OUT.posWS);
                    return OUT;
                }

                float3 n = IN.normalOS;
                float3 middle = IN.positionOS.xyz - n * IN.part.y;   // the line in the middle of the thin part
                float away = length(middle.xy) / 0.45;               // on the lock: 0 = nucleus, 1 = the end of an orbit
                if (IN.part.x > 1.5)
                {
                    middle = Turned(middle, IN.axis, _Sign.z * 2.5);   // the electrons run only while it turns
                    n = Turned(n, IN.axis, _Sign.z * 2.5);
                }

                float3 origin = TransformObjectToWorld(float3(0, _Sign.x + 0.03, 0));
                float width = IN.part.y * _SignSize * lerp(1.25, 0.8, _Sign.y);
                width = max(width, distance(GetCameraPositionWS(), origin) * _MinWidth);
                OUT.posWS = origin + TransformObjectToWorldDir(Stand(middle), false) * _SignSize + TransformObjectToWorldDir(Stand(n), false) * width;
                OUT.positionCS = TransformWorldToHClip(OUT.posWS);

                float lit = smoothstep(away - 0.1, away + 0.25, _Sign.w * 1.3);
                OUT.place.y = lit * _Look.y * lerp(_Engraved, 1.0, _Sign.y) * (IN.part.x > 0.5 && IN.part.x < 1.5 ? _Orbit : 1.0);
                return OUT;
            }

            // a thin line where "away" is 0, never thinner than a pixel
            float Line(float away, float width, float px)
            {
                return 1.0 - smoothstep(width, width + px * 1.5, abs(away));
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

                // the lock
                float plate = _Plate * _Look.x;
                float sign = _Look.y * _Sign.w * (1.0 - _Sign.y);
                float on = 1.0 - smoothstep(plate - px, plate, r);
                on *= step(0.02, plate);
                col *= 1.0 - 0.6 * exp(-max(r - plate, 0.0) * 9.0) * _Look.x;
                float3 disc = _Metal.rgb * 0.9 + _Color.rgb * (Line(r - plate + 0.035, 0.014, px) * 0.45 * sign * _Engraved * 1.5 + Line(r - plate + 0.10, 0.004, px) * 0.12 * sign);
                disc += _Color.rgb * exp(-r * r * 5.0) * 0.05 * sign;
                col = lerp(col, disc, on);
                col += _Color.rgb * exp(-r * 2.2) * 0.02 * sign * (1.0 - on);

                return half4(col * solid, solid);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                if (IN.part < 2.5) return half4(_Color.rgb * IN.place.y, 0);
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
