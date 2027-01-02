// SecretSky: the background of the BAD SECTORS (secret levels). One big quad behind everything, no texture, drawn by code:
//   violet fog, 3 rows of broken towers, a black hole, a mist at the bottom.
// The levels are flat (no perspective), so the depth comes from here: each layer moves slower than the camera.
// SecretView sends the place and the size of the view (_View). All the rest is in the material M_SecretSky.
Shader "Elemento/SecretSky"
{
    Properties
    {
        [Header(Fog)]
        _Dark ("Dark color", Color) = (0.022, 0.011, 0.045, 1)
        _Fog ("Fog color", Color) = (0.17, 0.065, 0.33, 1)
        _FogAmount ("Fog amount", Range(0, 2)) = 1
        _FogScale ("Fog size (small = big clouds)", Range(0.01, 0.3)) = 0.075
        _FogSpeed ("Fog speed", Range(0, 1)) = 0.12

        [Header(Broken towers)]
        _Towers ("Towers (0 = none)", Range(0, 1)) = 1
        _TowerColor ("Nearest towers", Color) = (0.016, 0.008, 0.032, 1)
        _TowerHeight ("Height", Range(0, 2)) = 1
        _Windows ("Lit windows", Range(0, 1)) = 0.5

        [Header(Black hole)]
        _Hole ("Black hole (0 = none)", Range(0, 2)) = 1
        _HoleSize ("Size (world units)", Range(0.5, 10)) = 2.5
        _HolePlace ("Place (from the middle of the screen, in parts of its height)", Vector) = (0.28, 0.14, 0, 0)
        [HDR] _HoleColor ("Ring color", Color) = (0.36, 0.22, 0.68, 1)

        [Header(Mist)]
        _Mist ("Mist at the bottom", Range(0, 1)) = 0.35

        [HideInInspector] _View ("x, y = middle of the view, z, w = its size", Vector) = (0, 0, 22, 12.4)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "SecretSky"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Dark;
                float4 _Fog;
                float4 _TowerColor;
                float4 _HolePlace;
                float4 _HoleColor;
                float4 _View;
                float _FogAmount;
                float _FogScale;
                float _FogSpeed;
                float _Towers;
                float _TowerHeight;
                float _Windows;
                float _Hole;
                float _HoleSize;
                float _Mist;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 screen : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.screen = ComputeScreenPos(OUT.positionCS);
                return OUT;
            }

            // BEGIN SKY
            float Hash(float n) { return frac(sin(n * 127.1) * 43758.5453); }
            float Hash2(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(Hash2(i), Hash2(i + float2(1.0, 0.0)), f.x);
                float b = lerp(Hash2(i + float2(0.0, 1.0)), Hash2(i + float2(1.0, 1.0)), f.x);
                return lerp(a, b, f.y);
            }

            float Clouds(float2 p)
            {
                float v = Noise(p) * 0.5;
                v += Noise(p * 2.03 + 17.3) * 0.27;
                v += Noise(p * 4.1 + 5.1) * 0.15;
                v += Noise(p * 8.3 + 9.7) * 0.08;
                return v;
            }

            // one row of towers. p = world units from the bottom of the screen. x = inside a tower, y = a lit window
            float2 Row(float2 p, float width, float low, float high, float seed)
            {
                float2 found = float2(0.0, 0.0);
                float cell = floor(p.x / width);
                for (int k = -1; k <= 1; k++)
                {
                    float id = cell + (float)k;
                    float r = Hash(id + seed);
                    float wide = width * lerp(0.35, 1.05, Hash(id * 1.7 + seed + 3.0));
                    float x = p.x - (id + 0.5 + (Hash(id * 2.3 + seed) - 0.5) * 0.5) * width;
                    float top = lerp(low, high, r * r);

                    // the top is broken: each slice of the tower ends at its own height
                    float slice = floor(x / (wide * 0.2));
                    top -= Hash(slice + id * 7.0 + seed) * (high - low) * 0.16;
                    float inside = step(abs(x), wide * 0.5) * step(p.y, top);

                    // some carry a broken arm, and a hole below it
                    float arm = step(0.62, Hash(id * 5.1 + seed)) * step(abs(p.y - top * 0.8), 0.35) * step(abs(x - wide * 0.4), wide * 0.75);
                    inside = max(inside, arm);

                    float2 pane = float2(x / 0.42, p.y / 0.6);
                    float lit = step(0.90, Hash2(floor(pane) + id * 13.0 + seed)) * step(0.35, frac(pane.x)) * step(0.45, frac(pane.y));
                    found = max(found, float2(inside, inside * lit * step(p.y, top - 0.5)));
                }
                return found;
            }

            // uv = the screen, 0 to 1
            float3 Sky(float2 uv, float time)
            {
                float2 size = max(_View.zw, float2(0.1, 0.1));
                float2 local = (uv - 0.5) * size;

                // fog
                float2 drift = float2(time * _FogSpeed, 0.0);
                float fog = Clouds((local + _View.xy * 0.12 + drift) * _FogScale * float2(1.0, 1.5) * 2.0);
                fog = smoothstep(0.34, 0.86, fog + (0.5 - abs(uv.y - 0.58)) * 0.24);
                float3 col = lerp(_Dark.rgb, _Fog.rgb, saturate(fog * _FogAmount));

                // black hole: a dark disc and a ring that turns, brighter on one side
                float2 away = local - (_HolePlace.xy * size.y - _View.xy * 0.03);
                float far = length(away) / max(_HoleSize, 0.01);
                float angle = atan2(away.y, away.x);
                float shown = saturate(_Hole);
                float turn = angle + far * 1.6 - time * 0.15;
                float streaks = Noise(float2(cos(turn) * 1.6 + far * 13.0, sin(turn) * 1.6));
                float side = 0.55 + 0.45 * sin(angle + 0.9);
                float ring = exp(-abs(far - 1.07) * 15.0) + exp(-max(far - 1.0, 0.0) * 3.2) * streaks * 0.55;
                ring *= side * step(1.0, far);
                col *= lerp(1.0, smoothstep(0.96, 1.04, far), shown);
                col += _HoleColor.rgb * ring * _Hole;

                // towers, from the far row to the near one
                float2 ground = float2(local.x, local.y + size.y * 0.5);
                float2 rowA = Row(ground + float2(_View.x * 0.18, _View.y * 0.05), 2.6, 1.5, 8.5 * _TowerHeight, 11.0);
                float2 rowB = Row(ground + float2(_View.x * 0.30, _View.y * 0.09), 3.6, 0.8, 6.6 * _TowerHeight, 47.0);
                float2 rowC = Row(ground + float2(_View.x * 0.45, _View.y * 0.14), 5.2, 0.3, 4.4 * _TowerHeight, 83.0);
                float3 farColor = lerp(_TowerColor.rgb, _Fog.rgb, 0.22);
                float3 midColor = lerp(_TowerColor.rgb, _Fog.rgb, 0.10);
                float3 light = _Fog.rgb * 1.6 * _Windows;
                col = lerp(col, farColor + light * rowA.y * 0.5, rowA.x * _Towers);
                col = lerp(col, midColor + light * rowB.y * 0.8, rowB.x * _Towers);
                col = lerp(col, _TowerColor.rgb + light * rowC.y, rowC.x * _Towers);

                // mist
                float mist = exp(-ground.y * 0.55) * (0.5 + Noise(float2(ground.x * 0.35 + _View.x * 0.16 + time * 0.1, ground.y * 0.9)));
                col += _Fog.rgb * mist * _Mist;
                return col;
            }
            // END SKY

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.screen.xy / max(IN.screen.w, 0.0001);
                return half4(Sky(uv, _Time.y), 1.0);
            }
            ENDHLSL
        }
    }
}
