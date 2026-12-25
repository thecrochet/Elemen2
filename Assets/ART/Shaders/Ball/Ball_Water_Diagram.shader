// Ball_Water_Diagram: a COPY of Ball_Water for the Power Card diagram. The game's ball never uses it.
// Differences with the original:
//   - the clock is _DiagramTime, sent by PowerDiagramRig (Unity's _Time stops while the card freezes the game)
//   - the view direction is the one of a flat (orthographic) camera
//   - _Phase turns the ice (0) into a soft cloud of vapour (1). DiagramPhaseBlend drives it along the trajectory
Shader "Elemento/Ball/Water Diagram"
{
    Properties
    {
        [Header(Glass)]
        [HDR] _TintColor ("Glass Tint", Color) = (0.35, 0.7, 0.95, 1)
        _GlassAlpha ("Glass Body Opacity", Range(0, 1)) = 0.3
        [HDR] _RimColor ("Rim Color", Color) = (0.8, 1.8, 2.4, 1)
        _RimPower ("Rim Sharpness", Range(0.5, 8)) = 2.5
        _RimStrength ("Rim Strength", Range(0, 4)) = 1.2
        _BackDim ("Back Side Brightness", Range(0, 1)) = 0.6

        [Header(Facets)]
        _FacetScale ("Facet Scale (more = smaller facets)", Range(0.5, 4)) = 1.6
        _FacetLight ("Light Facet Shade", Color) = (0.55, 0.85, 1, 1)
        _FacetDark ("Dark Facet Shade", Color) = (0.1, 0.3, 0.55, 1)
        [HDR] _EdgeColor ("Edge Color", Color) = (1.2, 2.2, 2.8, 1)
        _EdgeWidth ("Edge Width", Range(0.005, 0.15)) = 0.05

        [Header(Frost and sparkle)]
        _FrostAmount ("Frost Amount", Range(0, 1)) = 0.5
        _Sparkle ("Sparkle Strength", Range(0, 2)) = 0.6
        _SparkleSpeed ("Sparkle Speed", Float) = 0.6

        [Header(Ice to vapour)]
        _Phase ("Phase (0 = ice, 1 = vapour)", Range(0, 1)) = 0
        [HDR] _VaporColor ("Vapour Color", Color) = (0.75, 1.15, 1.5, 1)
        _VaporScale ("Vapour Scale (more = smaller curls)", Range(0.5, 6)) = 2.2
        _VaporSpeed ("Vapour Speed", Float) = 0.45
        _VaporDensity ("Vapour Density", Range(0, 2)) = 1

        [Header(Sent by PowerDiagramRig)]
        _DiagramTime ("Diagram Time", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vertDiagram
            #pragma fragment frag
            #include "ElementCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _TintColor;
                float _GlassAlpha;
                float4 _RimColor;
                float _RimPower;
                float _RimStrength;
                float _BackDim;
                float _FacetScale;
                float4 _FacetLight;
                float4 _FacetDark;
                float4 _EdgeColor;
                float _EdgeWidth;
                float _FrostAmount;
                float _Sparkle;
                float _SparkleSpeed;
                float _Phase;
                float4 _VaporColor;
                float _VaporScale;
                float _VaporSpeed;
                float _VaporDensity;
                float _DiagramTime;
            CBUFFER_END

            Varyings vertDiagram(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.posOS = IN.positionOS.xyz;
                // flat camera: every line of sight is the camera forward
                OUT.viewDirOS = mul((float3x3)GetWorldToObjectMatrix(), -UNITY_MATRIX_V[2].xyz);
                return OUT;
            }

            float4 Layer(float3 u)
            {
                float f1, f2;
                float3 id, np;
                Voronoi3(u * _FacetScale, f1, f2, id, np);
                float edge = f2 - f1;

                // each facet gets its own random shade
                float h = hash13(id);
                float3 facet = lerp(_FacetDark.rgb, _FacetLight.rgb, h);

                // bright lines on the borders between facets
                float edgeLine = 1.0 - smoothstep(_EdgeWidth * 0.5, _EdgeWidth + fwidth(edge), edge);

                // frost: white fluff, only near the edges
                float frostMask = smoothstep(0.5, 0.75, fbm3(u * 9.0));
                float frost = (1.0 - smoothstep(0.0, 0.3, edge)) * frostMask * _FrostAmount;

                // sparkle: a facet lights up now and then (each one at its own moment)
                float sparkle = pow(saturate(sin(_DiagramTime * _SparkleSpeed + h * 40.0)), 16.0) * _Sparkle;

                float3 rgb = facet * 0.25
                           + edgeLine * _EdgeColor.rgb
                           + frost * float3(0.8, 0.95, 1.0) * 0.6
                           + sparkle * facet * 2.0;
                float a = saturate(0.25 + frost * 0.4 + edgeLine * 0.5);
                return float4(rgb, a);
            }

            // a puff: thick in the middle, nothing on the silhouette, with curls that rise
            float4 Vapour(SphereView v)
            {
                float t = _DiagramTime * _VaporSpeed;
                float3 p = v.front * _VaporScale;
                float bend = fbm3(p + float3(0, -t, 0));
                float curls = fbm3(p * 1.6 + bend * 2.5 + float3(t * 0.4, -t * 1.5, 0));

                float soft = 1.0 - smoothstep(0.25, 0.98, v.impact + (bend - 0.5) * 0.5);
                float amount = soft * smoothstep(0.2, 0.75, curls) * _VaporDensity;
                return float4(_VaporColor.rgb * amount, saturate(amount * 0.35));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                SphereView v = GetSphereView(IN);

                float4 front = Layer(v.front);
                float4 back = Layer(v.back);

                float4 col = ComposeGlass(front, float4(0, 0, 0, 0), back, v, _TintColor.rgb, _GlassAlpha, _BackDim,
                                          _RimColor.rgb, _RimPower, _RimStrength);
                // the ice melts patch by patch, not everywhere at once
                float spot = fbm3(v.front * 3.0 + 4.0);
                float melt = smoothstep(spot - 0.18, spot + 0.18, _Phase * 1.5 - 0.25);
                float melting = melt * (1.0 - melt) * 4.0;
                col = lerp(col, Vapour(v), melt);
                col.rgb += _VaporColor.rgb * melting * 0.35;
                return half4(col);
            }
            ENDHLSL
        }
    }
}
