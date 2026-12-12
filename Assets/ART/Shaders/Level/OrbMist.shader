// OrbMist: a soft "dry ice / radioactive" vapor rising from a pickup, drawn on ONE quad.
// No particles, no textures: the wisps are moving noise made by math inside the shader.
// It costs one small transparent quad per object, and nothing on the CPU (no Particle System update).
//
// USE: a Quad (child of the object), about 0.8 wide x 1.0 tall, its BOTTOM edge at the center of the object.
// The vapor is born at the bottom of the quad, widens as it rises, and fades out before the top.
// Every object gets its own rhythm automatically (from its position), so a line of orbs never pulses in sync.
//
// MATERIALS (shader = Elemento/OrbMist): M_TimeOrb_Mist (cool white). Make one per color you need (red malus...).
Shader "Elemento/OrbMist"
{
    Properties
    {
        [HDR] _Tint ("Mist Color (HDR: raise the intensity for a brighter mist)", Color) = (0.85, 0.95, 1, 1)
        _Strength ("Strength (how visible)", Range(0, 2)) = 0.35
        _RiseSpeed ("Rise Speed", Range(0, 2)) = 0.35
        _NoiseScale ("Wisp Size (higher = smaller wisps)", Range(1, 10)) = 3.5
        _BaseWidth ("Width at the bottom", Range(0.02, 0.5)) = 0.18
        _TopWidth ("Width at the top", Range(0.02, 0.5)) = 0.42
        _Height ("Height used (fades out above)", Range(0.2, 1)) = 0.85
        _Sway ("Sideways sway", Range(0, 0.3)) = 0.08
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One        // pure light: it only brightens what is behind, so it always looks see-through
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Strength;
                float _RiseSpeed;
                float _NoiseScale;
                float _BaseWidth;
                float _TopWidth;
                float _Height;
                float _Sway;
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
                float  phase      : TEXCOORD1;   // a different rhythm for every object
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;

                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                OUT.phase = frac(sin(dot(origin.xy, float2(12.9898, 78.233))) * 43758.5453) * 37.0;
                return OUT;
            }

            // smooth value noise (no texture)
            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = Hash(i);
                float b = Hash(i + float2(1, 0));
                float c = Hash(i + float2(0, 1));
                float d = Hash(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _RiseSpeed + IN.phase;
                float h = IN.uv.y;                              // 0 = bottom (born), 1 = top
                float x = IN.uv.x - 0.5;

                // the column sways a little, more as it rises
                x += sin(h * 5.0 + t * 1.7) * _Sway * h;

                // the vapor widens as it rises
                float width = lerp(_BaseWidth, _TopWidth, h);
                float column = 1.0 - smoothstep(width * 0.35, width, abs(x));

                // two layers of noise moving up at different speeds = wisps that stretch and break
                float2 q = float2(IN.uv.x * _NoiseScale, h * _NoiseScale * 0.8 - t);
                float n = Noise(q) * 0.65 + Noise(q * 2.1 + float2(3.7, -t * 0.6)) * 0.35;
                float wisps = smoothstep(0.35, 0.85, n);

                // fades in just above the bottom, fades out before the top (never a hard edge)
                float vertical = smoothstep(0.0, 0.15, h) * (1.0 - smoothstep(_Height * 0.45, _Height, h));

                float mist = column * wisps * vertical * _Strength * _Tint.a;
                return half4(_Tint.rgb * mist, 1);
            }
            ENDHLSL
        }
    }
}
