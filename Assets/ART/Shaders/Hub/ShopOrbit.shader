// ShopOrbit: the broken orbits around a skin that is not bought yet (ISO.EXE): thin grey pieces that flicker.
// USE IT ON: a flat ring around Y (NeonShapeMesh, Shape = Ring). The pieces are cut here, from the angle around the ring.
// The game is frozen while the shop is open: ShopStage sends the clock (_ExtraTime) and switches the flicker off
// when the option "flashes" is off (_Flicker = 0).
Shader "Elemento/Hub/ShopOrbit"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (0.6, 0.66, 0.72, 1)
        _Strength ("Strength", Range(0, 1)) = 0.6
        _Pieces ("Pieces around the ring", Range(4, 60)) = 26
        _Missing ("Missing pieces", Range(0, 1)) = 0.5
        _Seed ("Seed (another number = other pieces)", Float) = 1
        _FlickerSpeed ("Flicker Speed", Range(0, 30)) = 9
        _Flicker ("Flicker", Range(0, 1)) = 1
        [HideInInspector] _ExtraTime ("Extra Time", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Strength;
                float _Pieces;
                float _Missing;
                float _Seed;
                float _FlickerSpeed;
                float _Flicker;
                float _ExtraTime;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 around     : TEXCOORD0;
            };

            float Hash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.around = IN.positionOS.xz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float around = (atan2(IN.around.y, IN.around.x) / 6.2831853 + 0.5) * floor(_Pieces);
                float piece = floor(around);
                float along = frac(around);

                // some pieces are missing, the others have their own length
                float there = step(_Missing, Hash(float2(piece, _Seed)));
                float start = 0.35 * Hash(float2(piece, _Seed + 7.0));
                float end = 1.0 - 0.45 * Hash(float2(piece, _Seed + 13.0));
                clip(there * step(start, along) * step(along, end) - 0.5);

                float beat = floor((_Time.y + _ExtraTime) * _FlickerSpeed + piece * 0.37);
                float flicker = lerp(1.0, 0.15 + 0.85 * Hash(float2(piece + 31.0, beat)), _Flicker);
                return half4(_Color.rgb, _Strength * flicker);
            }
            ENDHLSL
        }
    }
}
