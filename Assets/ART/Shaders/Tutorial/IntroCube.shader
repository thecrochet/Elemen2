// IntroCube: the white cube of the logo, and its pieces after the break.
// The mesh is built by IntroCube.cs (a cube already cut into solid pieces). ALL the movement is done here, in the vertex shader,
// from one number: "Age" (seconds since the break). Age 0 = the whole cube. When a piece has landed it never moves again.
// The cube makes its own light (the tutorial darkness only acts on NeonGrid). The pieces on the floor go dim,
// and light up again near the ball or in a music flash, with the same numbers as NeonGrid (TutorialLightDirector).
Shader "Elemento/Tutorial/IntroCube"
{
    Properties
    {
        [HDR] _Color ("White Sides", Color) = (0.97, 0.97, 0.97, 1)
        [HDR] _InsideColor ("Inside of a Piece", Color) = (0.62, 0.66, 0.72, 1)
        [HDR] _HotColor ("Light of the Break", Color) = (2.2, 2.6, 3, 1)
        _HoleColor ("Cut Lines of the Logo", Color) = (0, 0, 0, 1)

        [Header(The drawing of the logo (0 to 1 from the front corner))]
        _HoleFrom ("Hole Starts", Range(0, 1)) = 0.172
        _HoleTo ("Hole Ends", Range(0, 1)) = 0.648
        _HoleRound ("Hole Rounding", Range(0, 0.2)) = 0.03
        _Slit ("Half Width of the Slit", Range(0, 0.3)) = 0.0855

        [Header(Light)]
        _Shade ("Solid Look (0 = flat like the logo, written by the script)", Range(0, 1)) = 0
        _RestLight ("Light of the Pieces on the Floor, in the Dark", Range(0, 1)) = 0.1
        _Fade ("Fade In (0 = black, written by the script)", Range(0, 1)) = 1

        [Header(Written by the script)]
        _Age ("Age", Float) = 0
        _Gravity ("Gravity", Float) = 30
        _Floor ("Floor Height (from the middle)", Float) = -1
        [HideInInspector] _PushTex ("Push (one pixel per piece: slide X, slide Z, turn)", 2D) = "black" {}
        [HideInInspector] _PushCount ("Push Pixels", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _InsideColor;
                float4 _HotColor;
                float4 _HoleColor;
                float _HoleFrom;
                float _HoleTo;
                float _HoleRound;
                float _Slit;
                float _Shade;
                float _RestLight;
                float _Fade;
                float _Age;
                float _Gravity;
                float _Floor;
                float _PushCount;
            CBUFFER_END

            // the pushes of the ball (IntroCube.cs): r, g = slide along X and Z, b = turn around the vertical. Black = not pushed.
            TEXTURE2D(_PushTex);
            SAMPLER(sampler_PushTex);

            // Globals of TutorialLightDirector (see NeonGrid.shader)
            float _ElementoDark;
            float4 _ElementoDarkHalo;
            float4 _ElementoDarkHaloSize;
            float4 _ElementoDarkFlashPos[8];
            float4 _ElementoDarkFlashPower[8];

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 face       : TEXCOORD0;   // xy = place on the side (0 to 1), z = 1 on the outside of the cube, w = random
                float4 middle     : TEXCOORD1;   // xyz = middle of the piece, w = jump speed
                float4 turn       : TEXCOORD2;   // xyz = axis, w = angle until it lies flat
                float4 rest       : TEXCOORD3;   // xy = move along X and Z, z = height of the middle on the floor, w = time of the landing
                float2 slot       : TEXCOORD4;   // x = number of the piece in the push texture, -1 = the whole cube, y = 1: bounces twice
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 face       : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 posWS      : TEXCOORD2;
                float  landed     : TEXCOORD3;   // 0 = still moving, 1 = dim on the floor
            };

            float3 Turn(float3 v, float3 axis, float angle)
            {
                float s, c;
                sincos(angle, s, c);
                return v * c + cross(axis, v) * s + axis * dot(axis, v) * (1.0 - c);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float jump = IN.middle.w;
                float land = IN.rest.w;

                // one small bounce after the landing (0.28 = Bounce in IntroCube.cs)
                float up = 0.28 * (_Gravity * land - jump);
                float bounce1 = 2.0 * up / _Gravity;                          // seconds in the air: first bounce, then second one (small chunks)
                float up2 = 0.28 * up * IN.slot.y;
                float stop = max(land + bounce1 + 2.0 * up2 / _Gravity, 1e-4);

                float k = saturate(_Age / stop);
                float glide = 1.0 - (1.0 - k) * (1.0 - k);

                float t = _Age - land;
                float fall = IN.middle.y + jump * _Age - 0.5 * _Gravity * _Age * _Age;
                float t2 = t - bounce1;
                float hop = IN.rest.z + (t2 < 0.0 ? max(0.0, up * t - 0.5 * _Gravity * t * t)
                                                  : max(0.0, up2 * t2 - 0.5 * _Gravity * t2 * t2));

                float3 middle;
                middle.x = IN.middle.x + IN.rest.x * glide;
                middle.z = IN.middle.z + IN.rest.y * glide;
                middle.y = _Age < land ? fall : hop;

                float angle = IN.turn.w * glide;
                float3 offset = Turn(IN.positionOS.xyz - IN.middle.xyz, IN.turn.xyz, angle);
                float3 normalOS = Turn(IN.normalOS, IN.turn.xyz, angle);

                // pushed by the ball once it lies on the floor: it slides and turns around its own middle (0 until then)
                if (IN.slot.x >= 0.0)
                {
                    float3 push = SAMPLE_TEXTURE2D_LOD(_PushTex, sampler_PushTex, float2((IN.slot.x + 0.5) / max(_PushCount, 1.0), 0.5), 0).rgb;
                    middle.xz += push.xy;
                    offset = Turn(offset, float3(0, 1, 0), push.z);
                    normalOS = Turn(normalOS, float3(0, 1, 0), push.z);
                }

                float3 posOS = middle + offset;
                posOS.y = max(posOS.y, _Floor);   // a corner never goes through the floor while the piece turns

                OUT.posWS = TransformObjectToWorld(posOS);
                OUT.positionCS = TransformWorldToHClip(OUT.posWS);
                OUT.normalWS = TransformObjectToWorldDir(normalOS);
                OUT.face = IN.face;
                OUT.landed = smoothstep(stop, stop + 4.0, _Age);

                // before the break only the whole cube is drawn (landing time 0), after it only the pieces.
                // The other one is folded into a single point: nothing to draw.
                bool whole = land <= 0.0;
                if (whole == (_Age > 0.0)) OUT.positionCS = float4(0, 0, -1, 1);
                return OUT;
            }

            // 1 = in the black drawing of the logo
            float Hole(float2 p)
            {
                // the square hole, with slightly round corners
                float middle = (_HoleFrom + _HoleTo) * 0.5;
                float size = (_HoleTo - _HoleFrom) * 0.5 - _HoleRound;
                float2 d = abs(p - middle) - size;
                float hole = length(max(d, 0.0)) + min(max(d.x, d.y), 0.0) - _HoleRound;

                // the slit, from the hole to the far corner
                float slit = max(abs(p.x - p.y) - _Slit, 2.0 * _HoleTo - _Slit - (p.x + p.y));
                slit *= 0.7071;

                float shape = min(hole, slit);
                float aa = max(fwidth(shape), 1e-5);
                return 1.0 - smoothstep(-aa * 0.5, aa * 0.5, shape);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);

                // the light comes from above, a bit from the left and from the camera
                float light = saturate(dot(n, normalize(float3(-0.35, 0.8, -0.5))) * 0.5 + 0.5);
                float shade = lerp(1.0, lerp(0.3, 1.0, light * light), _Shade);

                // the thin line where two sides of the logo meet
                float2 toSeam = IN.face.xy / max(fwidth(IN.face.xy), 1e-5);
                float seam = saturate(1.0 - min(toSeam.x, toSeam.y)) * 0.08;

                float3 outside = lerp(_Color.rgb * (1.0 - seam), _HoleColor.rgb, Hole(IN.face.xy));
                float hot = step(1e-4, _Age) * exp(-_Age * 3.5);
                float3 inside = _InsideColor.rgb * lerp(0.8, 1.0, IN.face.w) + _HotColor.rgb * hot;

                float3 rgb = lerp(inside, outside, step(0.5, IN.face.z)) * shade;

                // on the floor: dim, but the ball and the music flashes light it
                if (_ElementoDark > 0.5 && IN.landed > 0.0)
                {
                    float toBall = distance(IN.posWS, _ElementoDarkHalo.xyz);
                    float lit = (1.0 - smoothstep(_ElementoDarkHaloSize.x, _ElementoDarkHaloSize.y, toBall)) * _ElementoDarkHalo.w;

                    for (int i = 0; i < 8; i++)
                    {
                        float k = saturate(1.0 - distance(IN.posWS, _ElementoDarkFlashPos[i].xyz) / max(_ElementoDarkFlashPos[i].w, 0.01));
                        lit += k * k * _ElementoDarkFlashPower[i].x;
                    }

                    rgb *= lerp(1.0, saturate(_RestLight + lit), IN.landed);
                }

                // the fade in on the black screen of the start (1 = normal)
                return half4(rgb * _Fade, 1);
            }
            ENDHLSL
        }
    }
}
