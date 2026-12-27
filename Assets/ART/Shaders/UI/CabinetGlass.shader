// CabinetGlass: the glass of the arcade cabinet, one full-screen image drawn over the game and under the HUD.
//   - scanlines: faint dark lines, always a whole number of pixels apart
//   - static:    fine grey TV noise, like a lost signal (a death)
//   - edge:      a soft light around the screen (a power)
// It never reads the picture behind it, so it is cheap, also in a browser.
// Every value is sent by the CabinetGlass script: change them THERE, not on the material.
Shader "Elemento/UI/CabinetGlass"
{
    Properties
    {
        // not used by the look: every UI Image sends a texture here (white when it has no sprite),
        // so the slot must exist or Unity warns "doesn't have a texture property '_MainTex'"
        [PerRendererData] _MainTex ("Sprite Texture (unused)", 2D) = "white" {}

        [Header(Sent by the CabinetGlass script)]
        _Scanlines ("Scanlines", Range(0, 0.4)) = 0.06
        _LineStep ("Pixels Per Line", Float) = 3
        _Aspect ("Screen Aspect", Float) = 1.7778
        _Glitch ("Static", Range(0, 1)) = 0
        _Seed ("Static Seed", Float) = 0
        _Edge ("Edge Light", Range(0, 1)) = 0
        _EdgeColor ("Edge Color", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

        Cull Off
        ZWrite Off
        ZTest Always
        // premultiplied: alpha hides what is behind, colour is added
        Blend One OneMinusSrcAlpha

        Pass
        {
            Name "CabinetGlass"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Scanlines;
                float _LineStep;
                float _Aspect;
                float _Glitch;
                float _Seed;
                float _Edge;
                float4 _EdgeColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            // A random number between 0 and 1 from two numbers (no sin, stable on every GPU)
            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            // the static of a lost signal: x = light, y = how much the picture behind is hidden
            float2 Static(float2 uv, float2 pixel)
            {
                // small grains, a little wider than tall, new ones at every step
                float2 grain = floor(pixel / (max(_LineStep, 2.0) * float2(1.34, 0.67)));
                float noise = Hash12(grain + float2(_Seed * 17.0, _Seed * 31.0));

                // a few soft bands of the screen have more of it than the others
                float y = uv.y * 7.0;
                float from = Hash12(float2(floor(y), _Seed + 5.0));
                float to = Hash12(float2(floor(y) + 1.0, _Seed + 5.0));
                float band = lerp(from, to, smoothstep(0.0, 1.0, frac(y)));
                float amount = _Glitch * (0.25 + 0.75 * band * band);

                float speck = noise * noise * noise;
                return float2(speck * 0.16, 0.30 * (1.0 - noise)) * amount;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // ---- scanlines, counted in real screen pixels ----
                float pixelRow = fmod(floor(IN.positionCS.y), max(_LineStep, 1.0));
                float scan = 0.5 + 0.5 * cos(6.2831853 * pixelRow / max(_LineStep, 1.0));
                float dark = scan * _Scanlines;
                float3 light = 0.0;

                // ---- the static ----
                if (_Glitch > 0.001)
                {
                    float2 lost = Static(IN.uv, IN.positionCS.xy);
                    light += lost.x * float3(0.92, 0.97, 1.0);
                    dark = max(dark, lost.y);
                }

                // ---- the light around the screen ----
                if (_Edge > 0.001)
                {
                    // round corners: the light follows the glass, not a box
                    float2 toEdge = min(IN.uv, 1.0 - IN.uv) * float2(_Aspect, 1.0);
                    float2 inside = saturate(1.0 - toEdge / 0.30);
                    float glow = min(length(inside), 1.2);
                    glow = glow * glow * glow * _Edge;

                    // a tiny noise, so the soft light does not show stripes (banding)
                    glow = saturate(glow + (Hash12(IN.positionCS.xy) - 0.5) / 128.0 * saturate(glow * 40.0));
                    light += _EdgeColor.rgb * glow;
                }

                return half4(light, saturate(dark));
            }
            ENDHLSL
        }
    }
}