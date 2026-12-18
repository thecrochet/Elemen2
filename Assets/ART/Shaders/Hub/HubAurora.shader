// HubAurora: slow curtains of light in the sky around the hub (purple, teal, blue). The mesh is built by HubAurora.cs.
//   uv.x = distance along the curtain (world units), uv.y = 0 at the bottom, 1 at the top, color.r = a number of its own per curtain
// It breathes with the music through the globals of ElementoMusicEngine (no music = it still moves, it just does not breathe).
// Never brighter than the gameplay: keep "Brightness" under 1 (Bloom starts at 1.15).
Shader "Elemento/Hub/HubAurora"
{
    Properties
    {
        _ColorLow ("Color At The Bottom", Color) = (0.05, 0.85, 0.65, 1)
        _ColorMid ("Color In The Middle", Color) = (0.10, 0.30, 1.0, 1)
        _ColorTop ("Color At The Top", Color) = (0.55, 0.12, 0.95, 1)
        _Brightness ("Brightness", Range(0, 1)) = 0.55
        _RaySize ("Width Of The Rays (world units)", Float) = 14
        _Speed ("Speed", Range(0, 2)) = 0.35
        _Breath ("Breath With The Music", Range(0, 2)) = 0.6
        _Light ("Light (set by HubAurora)", Range(0, 1)) = 0.12
    }

    SubShader
    {
        // before the other see-through things: it is always the farthest
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ColorLow;
                float4 _ColorMid;
                float4 _ColorTop;
                float _Brightness;
                float _RaySize;
                float _Speed;
                float _Breath;
                float _Light;
            CBUFFER_END

            // Globals of ElementoMusicEngine
            float _AudioSub;
            float _AudioMid;
            float _AudioHigh;
            float _AudioVisualScale;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float seed : TEXCOORD1; float ends : TEXCOORD2; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 p = TransformObjectToWorld(IN.positionOS.xyz);

                // the curtain waves slowly, more at the top
                float t = _Time.y * _Speed;
                float along = IN.uv.x * 0.02 + IN.color.r * 40.0;
                p.xz += float2(sin(along + t), cos(along * 1.3 - t * 0.8)) * (4.0 + 10.0 * IN.uv.y);

                OUT.positionCS = TransformWorldToHClip(p);
                OUT.uv = IN.uv;
                OUT.seed = IN.color.r;
                OUT.ends = IN.color.g;   // 0 at both ends of the curtain, 1 in the middle
                return OUT;
            }

            float Hash(float n) { return frac(sin(n * 91.345) * 47453.5453); }

            // smooth random values along a line
            float Noise(float x)
            {
                float i = floor(x);
                float f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(Hash(i), Hash(i + 1.0), f);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _Speed;
                float x = IN.uv.x / max(_RaySize, 0.1) + IN.seed * 100.0;
                float y = IN.uv.y;

                // big folds + thin rays
                float folds = Noise(x * 0.22 + t * 0.5);
                float rays = Noise(x + t * 0.9) * 0.6 + Noise(x * 3.1 - t * 1.4) * 0.4;
                float light = folds * folds * (0.35 + rays);

                // a sharp lower edge, then a long fade to the top
                float bottom = 0.05 + 0.15 * Noise(x * 0.4 - t * 0.3);
                light *= smoothstep(bottom, bottom + 0.10, y) * pow(saturate(1.0 - y), 1.6);
                light *= smoothstep(0.0, 1.0, IN.ends);

                // the music: bass lifts everything, chords the middle, hats make the thin rays shimmer
                float music = _AudioSub * 0.5 + _AudioMid * 0.6 * saturate(1.0 - abs(y - 0.4) * 2.0) + _AudioHigh * 0.5 * rays;
                light *= 1.0 + music * _Breath * _AudioVisualScale;

                float3 col = lerp(_ColorLow.rgb, _ColorMid.rgb, smoothstep(0.1, 0.45, y));
                col = lerp(col, _ColorTop.rgb, smoothstep(0.35, 0.8, y + (folds - 0.5) * 0.3));
                return half4(min(col * light * _Brightness * _Light * 2.0, 1.0), 1);
            }
            ENDHLSL
        }
    }
}
