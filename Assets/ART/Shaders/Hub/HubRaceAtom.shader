// HubRaceAtom: the mini atom of a hub race. A small copy of the real atom: a nucleus, 3 thin orbits and an electron on each.
// The mesh is made by Elemento > Hub > Build Races (HubRace_MiniAtom). Everything moves here, there is no script per atom.
// "_Light" is sent by HubRace, per atom: 0 = faint (later on the trail), 1 = the next one to take (brighter and a little bigger).
// Pure light (additive): it never hides a platform. The thin parts never get thinner than about a pixel and a half, so it reads from far.
Shader "Elemento/Hub/HubRaceAtom"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (2.5, 2.55, 2.7, 1)
        _Orbit ("Orbit Brightness (nucleus = 1)", Range(0, 1)) = 0.7
        _Faint ("Brightness When Far On The Trail", Range(0, 1)) = 0.13
        _ScaleFaint ("Size When Far On The Trail", Range(0.3, 2)) = 0.85
        _ScaleNext ("Size When Next", Range(0.3, 2)) = 1.25

        [Header(Motion)]
        _Turn ("Whole Atom Turns (radians per second)", Float) = 1.1
        _Electron ("Electrons Run (radians per second)", Float) = 3.2

        [Header(Far away)]
        _MinWidth ("Smallest Line (part of the distance)", Range(0, 0.004)) = 0.0009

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
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Orbit;
                float _Faint;
                float _ScaleFaint;
                float _ScaleNext;
                float _Turn;
                float _Electron;
                float _MinWidth;
                float _Light;
            CBUFFER_END

            // the 30 atoms have their own light: drawn together (GPU instancing)
            #if defined(UNITY_INSTANCING_ENABLED)
                UNITY_INSTANCING_BUFFER_START(Atom)
                    UNITY_DEFINE_INSTANCED_PROP(float, _LightOne)
                UNITY_INSTANCING_BUFFER_END(Atom)
                #define ATOM_LIGHT UNITY_ACCESS_INSTANCED_PROP(Atom, _LightOne)
            #else
                #define ATOM_LIGHT _Light
            #endif

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;      // out of the thin part
                float2 part       : TEXCOORD0;   // x = 0 nucleus, 1 orbit, 2 electron. y = radius of the thin part
                float3 axis       : TEXCOORD1;   // electron: the axis of its orbit
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float  light      : TEXCOORD0;
            };

            float3 Turned(float3 p, float3 axis, float angle)
            {
                float s, c;
                sincos(angle, s, c);
                return p * c + cross(axis, p) * s + axis * dot(axis, p) * (1.0 - c);
            }

            Varyings vert(Attributes IN)
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float light = saturate(ATOM_LIGHT);
                float3 n = IN.normalOS;
                float3 middle = IN.positionOS.xyz - n * IN.part.y;   // the line in the middle of the thin part

                if (IN.part.x > 1.5)
                {
                    middle = Turned(middle, IN.axis, _Time.y * _Electron);
                    n = Turned(n, IN.axis, _Time.y * _Electron);
                }
                middle = Turned(middle, float3(0, 1, 0), _Time.y * _Turn);
                n = Turned(n, float3(0, 1, 0), _Time.y * _Turn);

                float size = lerp(_ScaleFaint, _ScaleNext, light);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                float width = max(IN.part.y * size, distance(GetCameraPositionWS(), origin) * _MinWidth);
                float3 posWS = TransformObjectToWorld(middle * size) + TransformObjectToWorldDir(n) * width;

                Varyings OUT;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.light = lerp(_Faint, 1.0, light) * (IN.part.x > 0.5 && IN.part.x < 1.5 ? _Orbit : 1.0);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                return half4(_Color.rgb * IN.light, 1);
            }
            ENDHLSL
        }
    }
}
