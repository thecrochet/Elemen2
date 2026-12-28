// ShopBurst: one ring and a handful of square sparks around the big ball of the skin shop.
// USE IT ON: the mesh made by ShopBurst.cs (the shape of each piece is in the mesh, they move here).
// The sparks are always turned to the camera. The ring too (a skin is worn), or it lies flat on the floor (a skin is bought:
// then it goes behind the ball). Nothing moves by itself: the script sends _Ring and _Sparks, from 0 (start) to 1 (gone).
Shader "Elemento/Hub/ShopBurst"
{
    Properties
    {
        [HDR] _RingColor ("Ring (HDR)", Color) = (1.7, 1.2, 0.45, 1)
        _RingWidth ("Ring Width (ball radius = 1)", Range(0.005, 0.2)) = 0.03
        _RingFrom ("Ring starts at (ball radius = 1)", Range(0.5, 2)) = 1.05
        _RingTo ("Ring ends at", Range(1, 5)) = 2.3
        _FloorTo ("Ring on the floor ends at", Range(1, 9)) = 5.2
        _FloorWidth ("Its width", Range(0.005, 0.4)) = 0.07
        _SparkWidth ("Spark Size", Range(0.005, 0.2)) = 0.06
        _SparkFrom ("Sparks start at", Range(0.5, 2)) = 1.08
        _SparkTravel ("Sparks fly", Range(0.1, 3)) = 1.1

        [HideInInspector] _Radius ("Radius of the ball (world)", Float) = 1
        [HideInInspector] _Ring ("Ring", Float) = 1
        [HideInInspector] _Sparks ("Sparks", Float) = 1
        [HideInInspector] _Floor ("Middle of the floor, 1 = flat ring", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _RingColor;
                float _RingWidth;
                float _RingFrom;
                float _RingTo;
                float _FloorTo;
                float _FloorWidth;
                float _SparkWidth;
                float _SparkFrom;
                float _SparkTravel;
                float _Radius;
                float _Ring;
                float _Sparks;
                float4 _Floor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;    // x = 0 inside, 1 outside. y = -1 or 1, the two sides. z = 0 ring, 1 spark
                float4 piece      : TEXCOORD0;   // angle, speed, turn, size
                float4 colour     : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 colour     : TEXCOORD0;
                float4 place      : TEXCOORD1;   // world, 1 = a point of the ring on the floor
            };

            Varyings vert(Attributes IN)
            {
                float2 way = float2(cos(IN.piece.x), sin(IN.piece.x));

                // the ring
                float t = saturate(_Ring);
                float open = 1.0 - (1.0 - t) * (1.0 - t);
                float onFloor = _Floor.w;
                float2 ring = way * (lerp(_RingFrom, lerp(_RingTo, _FloorTo, onFloor), open)
                            + (IN.positionOS.x - 0.5) * lerp(_RingWidth, _FloorWidth, onFloor) * (1.0 - 0.6 * t));
                float3 ringColour = _RingColor.rgb * (1.0 - t) * (1.0 - t);

                // a spark, a small turning square: fast at first, then it slows down and gets smaller
                float s = saturate(_Sparks);
                float flown = (1.0 - (1.0 - s) * (1.0 - s)) * _SparkTravel * IN.piece.y;
                float size = 0.5 * _SparkWidth * IN.piece.w * saturate(s * 8.0) * (1.0 - s * s);
                float turn = IN.piece.z * (1.0 + s * 2.0);
                float2 corner = float2(IN.positionOS.x * 2.0 - 1.0, IN.positionOS.y);
                corner = float2(corner.x * cos(turn) - corner.y * sin(turn), corner.x * sin(turn) + corner.y * cos(turn));
                float2 spark = way * (_SparkFrom + flown) + corner * size;
                float3 sparkColour = IN.colour.rgb * saturate((1.0 - s) * 2.0);

                float2 place = lerp(ring, spark, IN.positionOS.z) * _Radius;
                float3 middle = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 world = middle + UNITY_MATRIX_V[0].xyz * place.x + UNITY_MATRIX_V[1].xyz * place.y;
                onFloor *= 1.0 - IN.positionOS.z;
                if (onFloor > 0.5) world = _Floor.xyz + float3(place.x, 0.0, place.y);

                Varyings OUT;
                OUT.positionCS = TransformWorldToHClip(world);
                OUT.colour = lerp(ringColour, sparkColour, IN.positionOS.z);
                OUT.place = float4(world, onFloor);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                if (IN.place.w > 0.5)
                {
                    // the skins write no depth: the part of the ring behind the ball is cut here
                    float3 middle = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                    float3 look = normalize(IN.place.xyz - _WorldSpaceCameraPos);
                    float along = dot(middle - _WorldSpaceCameraPos, look);
                    float3 miss = middle - _WorldSpaceCameraPos - look * along;
                    bool behind = distance(IN.place.xyz, _WorldSpaceCameraPos) > along;
                    clip(behind && dot(miss, miss) < _Radius * _Radius ? -1.0 : 1.0);
                }
                return half4(IN.colour, 0.0);
            }
            ENDHLSL
        }
    }
}
