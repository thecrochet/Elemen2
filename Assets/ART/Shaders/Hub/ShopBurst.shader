// ShopBurst: one ring and a handful of sparks around the big ball of the skin shop.
// USE IT ON: the mesh made by ShopBurst.cs (the shape of each piece is in the mesh, they move here).
// Always turned to the camera. Nothing moves by itself: the script sends _Ring and _Sparks, from 0 (start) to 1 (gone).
Shader "Elemento/Hub/ShopBurst"
{
    Properties
    {
        [HDR] _RingColor ("Ring (HDR)", Color) = (1.7, 1.2, 0.45, 1)
        _RingWidth ("Ring Width (ball radius = 1)", Range(0.005, 0.2)) = 0.03
        _RingFrom ("Ring starts at (ball radius = 1)", Range(0.5, 2)) = 1.05
        _RingTo ("Ring ends at", Range(1, 5)) = 2.3
        _SparkWidth ("Spark Width", Range(0.005, 0.2)) = 0.026
        _SparkFrom ("Sparks start at", Range(0.5, 2)) = 1.08
        _SparkTravel ("Sparks fly", Range(0.1, 3)) = 0.95

        [HideInInspector] _Radius ("Radius of the ball (world)", Float) = 1
        [HideInInspector] _Ring ("Ring", Float) = 1
        [HideInInspector] _Sparks ("Sparks", Float) = 1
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
                float _SparkWidth;
                float _SparkFrom;
                float _SparkTravel;
                float _Radius;
                float _Ring;
                float _Sparks;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;    // x = 0 inside, 1 outside. y = -1 or 1, the two sides. z = 0 ring, 1 spark
                float4 piece      : TEXCOORD0;   // angle, speed, length, width
                float4 colour     : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 colour     : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                float2 way = float2(cos(IN.piece.x), sin(IN.piece.x));
                float2 side = float2(-way.y, way.x);

                // the ring
                float t = saturate(_Ring);
                float open = 1.0 - (1.0 - t) * (1.0 - t);
                float2 ring = way * (lerp(_RingFrom, _RingTo, open) + (IN.positionOS.x - 0.5) * _RingWidth * (1.0 - 0.6 * t));
                float3 ringColour = _RingColor.rgb * (1.0 - t) * (1.0 - t);

                // a spark: fast at first, then it slows down and gets shorter
                float s = saturate(_Sparks);
                float flown = (1.0 - (1.0 - s) * (1.0 - s)) * _SparkTravel * IN.piece.y;
                float size = IN.piece.z * saturate(s * 8.0) * (1.0 - s);
                float2 spark = way * (_SparkFrom + flown + IN.positionOS.x * size)
                             + side * (IN.positionOS.y * 0.5 * _SparkWidth * IN.piece.w * (1.0 - 0.5 * s));
                float3 sparkColour = IN.colour.rgb * saturate((1.0 - s) * 2.0);

                float2 place = lerp(ring, spark, IN.positionOS.z) * _Radius;
                float3 middle = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 world = middle + UNITY_MATRIX_V[0].xyz * place.x + UNITY_MATRIX_V[1].xyz * place.y;

                Varyings OUT;
                OUT.positionCS = TransformWorldToHClip(world);
                OUT.colour = lerp(ringColour, sparkColour, IN.positionOS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                return half4(IN.colour, 0.0);
            }
            ENDHLSL
        }
    }
}
