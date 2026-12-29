// The eyes of OVERHEAT.SYS and the bright line of its front (HeatWaveWatchers script). ONE mesh, one draw call.
// The mesh is a list of squares. This shader puts each one in its place from 3 lists sent by the script.
// Drawn over the wall (ZTest Always): the bright line is exactly in the plane of the ball, so on the screen it IS the kill line.
Shader "Elemento/Boss/HeatBossWatchers"
{
    Properties
    {
        [HDR] _LineColor ("Frame Color (HDR)", Color) = (3.5, 0.35, 0.05, 1)
        [HDR] _FrontColor ("Front Line Color (HDR)", Color) = (2.2, 0.9, 0.2, 1)
        _CalmBright ("Calm Film Brightness", Range(0, 6)) = 4.5
        _FrenzyBright ("Frenzy Film Brightness", Range(0, 6)) = 4.5
        _CalmSpot ("Calm film - pupil place (x y), height (z)", Vector) = (0.625, 0.5, 4.6, 0)
        _FrenzySpot ("Frenzy film - core place (x y), height (z)", Vector) = (0.32, 0.5, 5.2, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _LineColor, _FrontColor, _CalmSpot, _FrenzySpot;
                float _CalmBright, _FrenzyBright;
            CBUFFER_END

            // global, from HeatWaveWatchers. 51 = HeatWaveWatchers.Squares
            float4 _HeatEyePlace[51];   // xyz = middle (in the space of the wall), w = how open (0 to 1)
            float4 _HeatEyeSize[51];    // xy = size, zw = place of the pupil from the middle
            float4 _HeatEyeLook[51];    // x = 0 eye, 1 front line, y = fire (0 to 1), z = frenzy, w = brightness
            float4 _HeatEyeFilms;       // x, y = 1 when the calm / frenzy film exists
            float4 _HeatBossState;      // w = 2 in the finale
            float _ElementoDark;        // from CeremonyDarkness: the eyes go dark with the arena
            float4 _ElementoDarkWorld;
            TEXTURE2D(_HeatEyeCalm);   SAMPLER(sampler_HeatEyeCalm);
            TEXTURE2D(_HeatEyeFrenzy); SAMPLER(sampler_HeatEyeFrenzy);

            struct Attributes { float3 corner : POSITION; float2 index : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 spot : TEXCOORD0;                     // world units from the middle
                nointerpolation float4 size : TEXCOORD1;
                nointerpolation float4 look : TEXCOORD2;
                nointerpolation float open : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                int k = (int)(v.index.x + 0.5);
                float4 place = _HeatEyePlace[k];
                o.size = _HeatEyeSize[k];
                o.look = _HeatEyeLook[k];
                o.open = place.w;
                float2 room = o.look.x > 0.5 ? float2(0.0, 0.0) : float2(0.8, 0.8);   // space for the glow around the eye
                o.spot = v.corner.xy * (o.size.xy + room);
                float shown = o.look.w > 0.001 ? 1.0 : 0.0;
                o.positionCS = TransformObjectToHClip(float3(place.xy + o.spot * shown, place.z));
                return o;
            }

            float Soft(float2 uv)
            {
                float2 m = smoothstep(0.0, 0.06, uv) * smoothstep(0.0, 0.06, 1.0 - uv);
                return m.x * m.y;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float frenzy = i.look.z;
                float2 p = i.spot, halfSize = i.size.xy * 0.5, a = abs(p);
                float halfOpen = halfSize.y * max(i.open, 0.03);

                // the shape: a slot with cut corners. inside > 0 = in the eye
                float toSide = halfSize.x - a.x, toLid = halfOpen - a.y;
                float inside = min(min(toSide, toLid), toSide + toLid - 0.35 * i.open);
                float w = clamp(abs(ddx(p.x)) + abs(ddy(p.y)), 0.0001, 0.5) * 0.7;
                float fill = smoothstep(-w, w, inside);
                float frame = 1.0 - smoothstep(0.05, 0.05 + w * 1.5, abs(inside - 0.05));

                float2 d = p - i.size.zw;
                float2 calmUV = _CalmSpot.xy + d / float2(_CalmSpot.z * 1.77778, _CalmSpot.z);
                float2 fireUV = _FrenzySpot.xy + (d + float2(0.3, 0.0)) / float2(_FrenzySpot.z * 1.77778, _FrenzySpot.z);
                float3 calmFilm = SAMPLE_TEXTURE2D(_HeatEyeCalm, sampler_HeatEyeCalm, calmUV).rgb * Soft(calmUV);
                float3 fireFilm = SAMPLE_TEXTURE2D(_HeatEyeFrenzy, sampler_HeatEyeFrenzy, fireUV).rgb * Soft(fireUV);

                // no film yet: a simple drawn pupil
                float r = length(d) / 0.45;
                float3 drawn = float3(1.0, 0.9, 0.7) * smoothstep(1.0, 0.75, r)
                             + float3(1.0, 0.3, 0.05) * (exp(-r * 1.3) + 0.8 * exp(-abs(d.y) * 14.0) * exp(-abs(d.x) * 0.8));

                float3 calm = lerp(drawn, calmFilm, _HeatEyeFilms.x) * _CalmBright * (1.0 + 0.4 * frenzy);
                float3 fire = lerp(drawn * 1.6, fireFilm, _HeatEyeFilms.y) * _FrenzyBright;

                float3 color = lerp(calm, fire, i.look.y) * fill;
                color += _LineColor.rgb * 0.09 * exp(-max(inside, 0.0) * 5.0) * fill * (1.0 + frenzy);
                color += _LineColor.rgb * frame * (0.8 + frenzy);
                float outside = exp(-max(-inside, 0.0) * 9.0) * smoothstep(-0.4, -0.15, inside);
                color += _LineColor.rgb * outside * (1.0 - fill) * 0.35 * (1.0 + frenzy);
                float4 eye = float4(min(color, 6.0), max(fill, outside * 0.6)) * i.look.w;

                // the front line of a row: only light
                float4 front = float4(_FrontColor.rgb * i.look.w, 0.0);
                float4 result = i.look.x > 0.5 ? front : eye;
                if (_ElementoDark > 0.5 && _HeatBossState.w < 1.5) result.rgb *= lerp(_ElementoDarkWorld.y, 1.0, _ElementoDarkWorld.x);
                return half4(result);
            }
            ENDHLSL
        }
    }
}
