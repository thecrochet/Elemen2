// Ball_Skin: the cosmetic skins of the shop. ONE shader, five patterns (the "Style" list).
// It uses the same glass toolbox as the other balls, so keep it next to ElementCommon.hlsl.
Shader "Elemento/Ball/Skin"
{
    Properties
    {
        [Enum(Wireframe,0,Synthwave,1,Circuit,2,Glitch,3,Galaxy,4)] _Style ("Style", Float) = 0

        [Header(Glass)]
        [HDR] _TintColor ("Glass Tint", Color) = (0.1, 0.1, 0.12, 1)
        _GlassAlpha ("Glass Body Opacity", Range(0, 1)) = 0.35
        [HDR] _RimColor ("Rim Color", Color) = (1.5, 1.5, 1.5, 1)
        _RimPower ("Rim Sharpness", Range(0.5, 8)) = 3
        _RimStrength ("Rim Strength", Range(0, 4)) = 1.1
        _BackDim ("Back Side Brightness", Range(0, 1)) = 0.4

        [Header(Pattern)]
        [HDR] _ColorA ("Color A", Color) = (3, 3, 3, 1)
        [HDR] _ColorB ("Color B", Color) = (1, 1, 1, 1)
        _Scale ("Pattern Scale", Range(1, 12)) = 4
        _Speed ("Pattern Speed", Range(0, 4)) = 0.6
        _LineWidth ("Line Width", Range(0.005, 0.2)) = 0.04

        // set by the shop preview, because the game time is frozen while the shop is open
        [HideInInspector] _ExtraTime ("Extra Time", Float) = 0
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
            #pragma vertex vert
            #pragma fragment frag
            #include "ElementCommon.hlsl"
            #include "BallDissolve.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Style;
                float4 _TintColor;
                float _GlassAlpha;
                float4 _RimColor;
                float _RimPower;
                float _RimStrength;
                float _BackDim;
                float4 _ColorA;
                float4 _ColorB;
                float _Scale;
                float _Speed;
                float _LineWidth;
                float _ExtraTime;
            CBUFFER_END

            // 1 where d is close to 0 (a thin glowing stroke)
            float Stroke(float d, float width)
            {
                return 1.0 - smoothstep(0.0, max(width, fwidth(d) * 1.5), d);
            }

            // The pattern on ONE side of the ball. u = the point on the ball.
            float4 Layer(float3 u)
            {
                float t = (_Time.y + _ExtraTime) * _Speed;
                float3 rgb = float3(0, 0, 0);
                float a = 0.0;
                int style = (int)round(_Style);

                if (style == 0)
                {
                    // Wireframe: three families of circles, like a 3D model before texturing
                    // (the half step keeps the lines away from the six "poles", so no bright blobs there)
                    float3 g = abs(frac(u * (floor(_Scale * 0.5) + 0.5) + 0.5) - 0.5);
                    float d = min(g.x, min(g.y, g.z));
                    float wire = 1.0 - smoothstep(0.0, _LineWidth, d);
                    float scan = Stroke(abs(u.y - sin(t * 2.0)), _LineWidth * 2.0);
                    rgb = wire * _ColorA.rgb + scan * _ColorB.rgb;
                    a = saturate(wire * 0.8 + scan * 0.5);
                }
                else if (style == 1)
                {
                    // Synthwave: scrolling stripes that fade from one colour to the other
                    float s = frac(u.y * _Scale + t);
                    float band = smoothstep(0.35, 0.45, s) * (1.0 - smoothstep(0.85, 0.95, s));
                    float3 gradient = lerp(_ColorB.rgb, _ColorA.rgb, saturate(u.y * 0.5 + 0.5));
                    rgb = gradient * band;
                    a = band * 0.85;
                }
                else if (style == 2)
                {
                    // Circuit: cell borders as copper tracks, with pulses running along them
                    float f1, f2; float3 id, nearest;
                    Voronoi3(u * _Scale * 0.8, f1, f2, id, nearest);
                    float track = Stroke(f2 - f1, _LineWidth * 2.0);
                    float pulse = pow(saturate(sin((u.x + u.y + u.z) * 4.0 - t * 5.0)), 8.0);
                    float chip = Stroke(f1, 0.16);
                    rgb = track * lerp(_ColorB.rgb, _ColorA.rgb, pulse) + chip * _ColorA.rgb;
                    a = saturate(track * 0.7 + chip);
                }
                else if (style == 3)
                {
                    // Glitch: square blocks that jump around, split into two colours
                    float step1 = floor(t * 10.0);
                    float3 cell = floor(u * _Scale);
                    float row = hash13(float3(floor(u.y * _Scale * 2.0), step1, 3.0));
                    float shift = row > 0.85 ? 0.7 : 0.0;
                    float first = step(0.78, hash13(cell + step1 * 0.37));
                    float second = step(0.82, hash13(floor(u * _Scale + float3(shift, 0, 0)) + step1 * 0.61 + 7.0));
                    rgb = first * _ColorA.rgb + second * _ColorB.rgb;
                    a = saturate(first * 0.8 + second * 0.7);
                }
                else
                {
                    // Galaxy: a slow nebula with twinkling stars
                    float cloud = smoothstep(0.4, 0.75, fbm3(u * _Scale * 0.6 + float3(t * 0.3, 0, t * 0.2)));
                    float f1, f2; float3 id, nearest;
                    Voronoi3(u * _Scale * 1.6, f1, f2, id, nearest);
                    float twinkle = 0.5 + 0.5 * sin(t * 6.0 + hash13(id) * 40.0);
                    float star = Stroke(f1, 0.14) * twinkle;
                    rgb = cloud * _ColorB.rgb * 0.6 + star * _ColorA.rgb;
                    a = saturate(cloud * 0.5 + star);
                }

                return float4(rgb, a);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                SphereView v = GetSphereView(IN);

                float4 front = Layer(v.front);
                float4 back = Layer(v.back);
                float4 mid = float4(0, 0, 0, 0);

                float4 col = ComposeGlass(front, mid, back, v, _TintColor.rgb, _GlassAlpha, _BackDim,
                                          _RimColor.rgb, _RimPower, _RimStrength);
                return BallDissolve(half4(col), TransformObjectToWorld(IN.posOS));
            }
            ENDHLSL
        }
    }
}
