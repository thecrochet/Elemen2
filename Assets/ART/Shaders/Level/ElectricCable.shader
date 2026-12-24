// ElectricCable: the cable of the ElectricCable script. Put it on its Line Renderer (Texture Mode = Stretch).
//
//   Idle    a dim glass tube with a thin jagged current inside, and small pulses that hint at the travel
//   Ridden  the current gets wild and bright around the ball (Head = where the ball is, Ride = how strong)
//
// Same colors as the electricity gate (M_Gate_Base). Pure light (additive): black = nothing.
Shader "Elemento/Level/ElectricCable"
{
    Properties
    {
        [Header(Colors)]
        [HDR] _ColorA ("Main Color", Color) = (3, 2.6, 0.6, 1)
        [HDR] _ColorB ("Hot Color", Color) = (4, 3.6, 1.2, 1)

        [Header(Tube)]
        _TubeRadius ("Tube Radius (units)", Range(0.02, 0.5)) = 0.17
        _TubeLine ("Tube Line Thickness (units)", Range(0.005, 0.1)) = 0.03
        _TubeLight ("Tube Brightness", Range(0, 1)) = 0.35

        [Header(Current)]
        _ArcLine ("Current Thickness (units)", Range(0.005, 0.1)) = 0.028
        _ArcLight ("Current Brightness (idle)", Range(0, 1)) = 0.3
        _ArcStep ("Zigzag Length (units)", Range(0.1, 2)) = 0.4
        _ArcRate ("New Shapes Per Second", Range(0, 30)) = 10

        [Header(Pulses)]
        _PulseLight ("Pulse Brightness", Range(0, 1)) = 0.45
        _PulseSpacing ("Distance Between Pulses (units)", Float) = 7
        _PulseSpeed ("Pulse Speed (units per second)", Float) = 9

        [Header(Around the ball)]
        _ChargeSize ("Charge Length (units)", Range(0.5, 10)) = 3
        _ChargeWild ("Charge Zigzag Height (units)", Range(0, 0.6)) = 0.38

        [Header(Set by the script)]
        _Head ("Head", Float) = 0
        _Ride ("Ride", Range(0, 1)) = 0
        _Length ("Length", Float) = 12
        _RibbonWidth ("Ribbon Width", Float) = 1.2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }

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
                float4 _ColorA;
                float4 _ColorB;
                float _TubeRadius;
                float _TubeLine;
                float _TubeLight;
                float _ArcLine;
                float _ArcLight;
                float _ArcStep;
                float _ArcRate;
                float _PulseLight;
                float _PulseSpacing;
                float _PulseSpeed;
                float _ChargeSize;
                float _ChargeWild;
                float _Head;
                float _Ride;
                float _Length;
                float _RibbonWidth;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            float CableHash(float2 p)
            {
                float3 q = frac(float3(p.x, p.y, p.x) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            // a line of light at distance d (units), never thinner than a pixel
            float Stroke(float d, float halfWidth, float pixel)
            {
                return saturate((halfWidth - abs(d)) / pixel + 0.5);
            }

            // one zigzag along the cable: x = distance to it (units), it takes a new random shape "_ArcRate" times per second
            float Zigzag(float at, float y, float height, float seed)
            {
                float cell = at / _ArcStep + seed * 0.37;
                float i = floor(cell);
                float shape = floor(_Time.y * _ArcRate + seed * 0.5) + seed * 57.0;
                float a = CableHash(float2(i, shape)) * 2.0 - 1.0;
                float b = CableHash(float2(i + 1.0, shape)) * 2.0 - 1.0;
                float slope = (b - a) * height / _ArcStep;
                // divided by the slope, so the steep parts are not thicker
                return (y - lerp(a, b, cell - i) * height) / sqrt(1.0 + slope * slope);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float at = IN.uv.x * _Length;                     // along the cable, in units
                float y = (IN.uv.y - 0.5) * _RibbonWidth;         // across it, in units
                float pixel = max(fwidth(y), 0.0005);

                // fades to nothing before the border of the ribbon, so it never shows a straight cut
                float border = saturate((_RibbonWidth * 0.5 - abs(y)) / (_RibbonWidth * 0.15));

                float charge = _Ride * exp(-abs(at - _Head) / _ChargeSize);

                // TUBE: two thin lines
                float tube = Stroke(abs(y) - _TubeRadius, _TubeLine * 0.5, pixel);
                float3 col = _ColorA.rgb * tube * (_TubeLight + charge * 0.6);

                // PULSES: a soft drop of light sliding toward the end node
                float run = frac((at - _Time.y * _PulseSpeed) / max(_PulseSpacing, 0.1));
                float pulse = pow(run, 8.0) * (1.0 - smoothstep(0.9, 1.0, run)) * 2.0 * exp(-abs(y) / _TubeRadius) * _PulseLight;
                col += _ColorA.rgb * pulse * (1.0 - _Ride);

                // CURRENT: one quiet zigzag inside the tube, two wild ones around the ball
                float calm = Zigzag(at, y, _TubeRadius * 0.7, 1.0);
                col += lerp(_ColorA.rgb, _ColorB.rgb, 0.4) * Stroke(calm, _ArcLine * 0.5, pixel) * (_ArcLight + charge);

                float wild = Stroke(Zigzag(at, y, _ChargeWild * charge, 2.0), _ArcLine * 0.7, pixel)
                           + Stroke(Zigzag(at, y, _ChargeWild * charge, 3.0), _ArcLine * 0.7, pixel);
                col += _ColorB.rgb * wild * charge;

                // a soft glow around the ball
                col += _ColorA.rgb * exp(-abs(y) / 0.12) * charge * charge * 0.5;

                return half4(col * border, 1);
            }
            ENDHLSL
        }
    }
}
