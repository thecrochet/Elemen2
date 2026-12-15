// TitleGrid: the cyan perspective grid of the title screen, laid on the REAL floor of the hub (a flat quad just above it).
// Lines every _Spacing world units, a soft oval of light where the ball will appear, everything fades to dark toward the
// back and the sides. Pure light (added). _Fade (0..1) is set by TitleScreen.cs on its own copy of the material.
// SRP Batcher: every property is inside UnityPerMaterial.
Shader "Elemento/Title/TitleGrid"
{
    Properties
    {
        [HDR] _LineColor ("Line colour (HDR)", Color) = (0, 1.6, 1.9, 1)
        _Spacing ("Line spacing (world units)", Float) = 2
        _LineWidth ("Line width (world units)", Float) = 0.05
        [HDR] _SpotColor ("Glow spot colour (HDR)", Color) = (0, 1.2, 1.5, 1)
        _Spot ("Glow spot: centre x, centre z, radius x, radius z", Vector) = (0, -24, 3.5, 2.2)
        _Reach ("Grid reach from the spot: x, back z, front z", Vector) = (14, 18, 8, 0)
        _Fade ("Fade (set by the script)", Range(0, 1)) = 1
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
                float4 _LineColor;
                float _Spacing;
                float _LineWidth;
                float4 _SpotColor;
                float4 _Spot;
                float4 _Reach;
                float _Fade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 xz = IN.positionWS.xz;
                float2 fromSpot = xz - _Spot.xy;

                // the grid lines, one pixel soft whatever the distance
                float2 cell = abs(frac(xz / _Spacing + 0.5) - 0.5) * _Spacing;
                float2 aa = max(fwidth(xz), 1e-4);
                float2 lines = 1.0 - smoothstep(_LineWidth * 0.5 - aa, _LineWidth * 0.5 + aa, cell);
                float grid = max(lines.x, lines.y);
                // far away the lines get thinner than a pixel: fade them instead of letting them flicker
                grid *= saturate(1.5 - max(aa.x, aa.y) / _Spacing * 6.0);

                // fades: toward the back, toward the front, toward the sides
                float back = 1.0 - smoothstep(0.0, _Reach.y, fromSpot.y);
                float front = 1.0 - smoothstep(0.0, _Reach.z, -fromSpot.y);
                float sides = 1.0 - smoothstep(_Reach.x * 0.5, _Reach.x, abs(fromSpot.x));
                float reach = back * front * sides;

                float2 oval = fromSpot / max(_Spot.zw, 0.01);
                float spot = exp(-dot(oval, oval) * 1.5);

                half3 color = _LineColor.rgb * grid * reach * (0.55 + 0.45 * spot) + _SpotColor.rgb * spot * 0.35;
                return half4(color * _Fade, 1);
            }
            ENDHLSL
        }
    }
}
