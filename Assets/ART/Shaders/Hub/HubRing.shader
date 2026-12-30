// HubRing: the thick ring of the hub travel. Dark glass, a hot gold core and a thin gold edge.
// The core always faces the camera: it is where the tube looks at us, once the part of the view that runs along the ring is removed.
// So the ring is a tube of light from every side, never a flat picture.
//
// The mesh (Elemento > Hub > Build Travel Rings) gives uv.x = around the ring (0 = the bottom), uv.y = around the tube, and the tangent along the ring.
// It hides what is behind it (Depth Write) and is drawn just before the see-through blocks and the ball, like the hole of a race.
Shader "Elemento/Hub/HubRing"
{
    Properties
    {
        [Header(Lit)]
        [HDR] _Core ("Core (HDR)", Color) = (2.6, 1.7, 0.2, 1)
        [HDR] _Edge ("Edge (HDR)", Color) = (1.0, 0.62, 0.08, 1)
        _Glass ("Glass", Color) = (0.035, 0.024, 0.006, 1)
        [Header(Dead)]
        _DeadCore ("Dead Core", Color) = (0.62, 0.66, 0.74, 1)
        _DeadEdge ("Dead Edge", Color) = (0.42, 0.45, 0.51, 1)
        _DeadGlass ("Dead Glass", Color) = (0.03, 0.033, 0.04, 1)
        [Header(Widths. 1 is half of the tube)]
        _CoreWidth ("Core", Range(0.02, 0.8)) = 0.24
        _EdgeWidth ("Edge", Range(0.01, 0.5)) = 0.09
        _Glow ("Glow Around The Core", Range(0, 1)) = 0.16
        [Header(Set by HubRing)]
        _Power ("Power", Range(0, 1)) = 1
        _Wake ("Wake", Range(0, 1)) = 1
        _Flash ("Flash", Range(0, 3)) = 0
        _Calm ("Flashes Off", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-9" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Core;
                float4 _Edge;
                float4 _Glass;
                float4 _DeadCore;
                float4 _DeadEdge;
                float4 _DeadGlass;
                float _CoreWidth;
                float _EdgeWidth;
                float _Glow;
                float _Power;
                float _Wake;
                float _Flash;
                float _Calm;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 tangentWS  : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float  around     : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.tangentWS = TransformObjectToWorldDir(IN.tangentOS.xyz);
                OUT.around = IN.uv.x;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 along = normalize(IN.tangentWS);
                float3 normal = normalize(IN.normalWS - along * dot(IN.normalWS, along));
                float3 view = GetCameraPositionWS() - IN.positionWS;
                view -= along * dot(view, along);
                view /= max(length(view), 0.0001);

                // 0 = the middle of the tube as we see it, 1 = its border
                float across = sqrt(saturate(1.0 - pow(saturate(dot(normal, view)), 2.0)));

                // lines never thinner than about a pixel and a half: the small ring does not flicker from far
                float pixel = clamp(fwidth(across), 0.0001, 1.0);
                float coreWidth = max(_CoreWidth, pixel * 0.75);
                float edgeWidth = max(_EdgeWidth, pixel * 1.5);
                float core = saturate((coreWidth - across) / pixel + 0.5);
                float edge = saturate((across - (1.0 - edgeWidth)) / pixel + 0.5);
                float glow = exp(-max(across - coreWidth, 0.0) * 4.5) * _Glow;

                // waking up: the light runs up both sides, from the bottom to the top
                float side = 1.0 - abs(IN.around * 2.0 - 1.0);
                float lit = _Power * (_Wake >= 1.0 ? 1.0 : saturate((_Wake - side) / 0.02));
                float front = _Power * (_Wake >= 1.0 ? 0.0 : exp(-abs(_Wake - side) * 22.0)) * (1.0 - 0.7 * _Calm);

                float3 dead = _DeadGlass.rgb + _DeadCore.rgb * (core * 0.85 + glow * 0.35) + _DeadEdge.rgb * edge;
                float3 hot = _Glass.rgb + _Core.rgb * core + _Edge.rgb * (edge + glow);
                float3 color = lerp(dead, hot, lit) + _Core.rgb * (front * (0.4 + core) + _Flash * (0.25 + 0.5 * core));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
