// The eye and the throat of OVERHEAT.SYS, on a plate behind the hole of the wall (HeatEyeWall script).
// Solid black, so it also hides the level behind the wall. Films: Code-Visual pictures, sent by the script.
Shader "Elemento/Boss/HeatBossEye"
{
    Properties
    {
        [HDR] _Tint ("Tint", Color) = (1, 1, 1, 1)
        _CalmBright ("Calm Brightness", Range(0, 6)) = 1.6
        _RageBright ("Frenzy Brightness", Range(0, 6)) = 1.3

        [Header(Sent by the HeatEyeWall script)]
        [NoScaleOffset] _CalmFilm ("Calm Film", 2D) = "black" {}
        [NoScaleOffset] _RageFilm ("Frenzy Film", 2D) = "black" {}
        _HasCalm ("Has Calm Film", Float) = 0
        _HasRage ("Has Frenzy Film", Float) = 0
        _CalmSpot ("Calm: pupil place, height", Vector) = (0.625, 0.5, 8.4, 0)
        _RageSpot ("Frenzy: core place, height", Vector) = (0.32, 0.5, 13, 0)
        _PlateSize ("Plate Size", Vector) = (40, 80, -1.2, 0)
        _EyeY ("Eye Y", Float) = 0
        _ViewY ("View Y", Float) = 0
        _PupilX ("Pupil X", Float) = -5
        _PupilY ("Pupil Y", Float) = 0
        _CoreX ("Core X", Float) = -8
        _Open ("Mouth Open", Range(0, 1)) = 0
        _Clock ("Clock", Float) = 0
        _SlotHalf ("Slot Half Height", Float) = 1.5
        _BandHalf ("Eye Section Half Height", Float) = 2.12
        _WallEdge ("Front of the fixed wall", Float) = -8
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _CalmSpot, _RageSpot, _PlateSize;
                float _CalmBright, _RageBright, _HasCalm, _HasRage;
                float _EyeY, _ViewY, _PupilX, _PupilY, _CoreX, _Open, _Clock, _SlotHalf, _BandHalf, _WallEdge;
            CBUFFER_END

            TEXTURE2D(_CalmFilm); SAMPLER(sampler_CalmFilm);
            TEXTURE2D(_RageFilm); SAMPLER(sampler_RageFilm);

            #include "HeatBossEye.hlsl"

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 place : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.place = float2(_PlateSize.z - (1.0 - v.uv.x) * _PlateSize.x, _ViewY + (v.uv.y - 0.5) * _PlateSize.y);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // in front of the fixed wall the plate only exists behind the eye: a row that is back shows the level, not black
                clip(i.place.x > _WallEdge && abs(i.place.y - _EyeY) > _BandHalf - 0.1 ? -1.0 : 1.0);

                float2 a = HeatFilmUV(i.place, float2(_PupilX, _PupilY), _CalmSpot.xy, _CalmSpot.z);
                float2 b = HeatFilmUV(i.place, float2(_CoreX, _PupilY), _RageSpot.xy, _RageSpot.z);
                float3 calm = SAMPLE_TEXTURE2D(_CalmFilm, sampler_CalmFilm, a).rgb;
                float3 rage = SAMPLE_TEXTURE2D(_RageFilm, sampler_RageFilm, b).rgb;
                return half4(HeatEyeColor(i.place, calm, HeatFilmMask(a), rage, HeatFilmMask(b)), 1.0);
            }
            ENDHLSL
        }
    }
}
