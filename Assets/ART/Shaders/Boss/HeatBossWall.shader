// The block wall of OVERHEAT.SYS with the eye (HeatEyeWall script). Solid blocks, one draw call.
// Change the look in the MATERIAL (M_HeatBoss_Blocks). The moving values are sent by the script.
Shader "Elemento/Boss/HeatBossWall"
{
    Properties
    {
        [Header(Colors)]
        [HDR] _EdgeColor ("Edge Color (HDR)", Color) = (3.2, 0.3, 0.05, 1)
        [HDR] _FillColor ("Hot Block Color", Color) = (0.30, 0.010, 0.004, 1)
        [HDR] _GridColor ("Circuit Lines Color", Color) = (0.9, 0.07, 0.015, 1)
        _EdgeWidth ("Edge Width (world units)", Range(0.005, 0.2)) = 0.045
        _EyeLight ("Eye Light Distance", Range(1, 30)) = 8
        _BehindDim ("Brightness of the harmless blocks", Range(0, 1)) = 0.6

        [Header(Sent by the HeatEyeWall script)]
        _EyeY ("Eye Y", Float) = 0
        _ViewY ("View Y", Float) = 0
        _PupilX ("Pupil X", Float) = -5
        _Open ("Mouth Open", Range(0, 1)) = 0
        _Rage ("Rage", Range(0, 1)) = 0
        _Clock ("Clock", Float) = 0
        _ChunkHeight ("Wall Piece Height", Float) = 80
        _SlotLength ("Slot Length", Float) = 14
        _SlotHalf ("Slot Half Height", Float) = 1.5
        _JawOpen ("Jaw Opening", Float) = 6
        _Tilt ("Row Tilt", Float) = 1
        _EyeX ("Eye Section Offset", Float) = 0
        [NoScaleOffset] _RowOffsets ("Row Offsets", 2D) = "black" {}
        _Lean ("Lean", Float) = 7
        _CubeReach ("Cube Reach", Float) = 12
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _EdgeColor, _FillColor, _GridColor;
            float _EdgeWidth, _EyeLight, _BehindDim;
            float _EyeY, _ViewY, _PupilX, _Open, _Rage, _Clock;
            float _ChunkHeight, _SlotLength, _SlotHalf, _JawOpen, _Tilt, _EyeX, _Lean, _CubeReach;
        CBUFFER_END

        TEXTURE2D_FLOAT(_RowOffsets);   // one pixel per row: how far it is from the kill line of the HeatWave (0 or behind)

        #include "HeatBossWall.hlsl"

        struct Attributes
        {
            float3 corner : POSITION;
            float3 normal : NORMAL;
            float4 center : TEXCOORD0;
            float4 size   : TEXCOORD1;
            float4 extra  : TEXCOORD2;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 onBox      : TEXCOORD0;
            float3 halfBox    : TEXCOORD1;
            float3 faceNormal : TEXCOORD2;
            float3 place      : TEXCOORD3;
            float3 heatSeed   : TEXCOORD4;
        };

        Varyings Vert(Attributes v)
        {
            Varyings o;
            float3 place, n, onBox, halfBox;
            HeatPlace(v.corner, v.normal, v.center, v.size, v.extra, place, n, onBox, halfBox);
            o.positionCS = TransformObjectToHClip(place);
            o.onBox = onBox;
            o.halfBox = halfBox;
            o.faceNormal = v.normal;
            o.place = place;
            o.heatSeed = float3(v.extra.z, v.size.w, (v.center.w > 2.5 && v.center.w < 4.5) ? 1.0 : 0.0);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                return half4(HeatColor(i.onBox, i.halfBox, i.faceNormal, i.place, i.heatSeed.x, i.heatSeed.y, i.heatSeed.z), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Back ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragDepth
            half4 FragDepth(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
