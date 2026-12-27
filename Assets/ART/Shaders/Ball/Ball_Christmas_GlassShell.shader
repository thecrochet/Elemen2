Shader "Elemento/Ball/Christmas_GlassShell"
{
    Properties
    {
        [Header(Orientation and Scale)]
        [Toggle] _UprightMode ("Keep Snow Upright When Rolling", Float) = 1
        _SphereRadius ("Mesh Local Radius (Unity Sphere = 0.5)", Float) = 0.5

        [Header(Crystal Glass)]
        _CenterOpacity ("Center Glass Opacity", Range(0, 0.5)) = 0.05
        _RimOpacity ("Rim Glass Opacity", Range(0, 1)) = 0.78
        _FresnelPower ("Rim Fresnel Power", Range(1.5, 8.0)) = 3.5
        [HDR] _RimColor ("Icy Rim Color (HDR)", Color) = (0.78, 1.08, 1.45, 1)
        _PrismStrength ("Rainbow Edge Dispersion", Range(0, 2)) = 1.15
        _GlassGloss ("Curved Window Reflection", Range(0, 2.5)) = 1.4

        [Header(3D Falling Snow and Glitter)]
        _SnowDensity ("Snow Flake Density", Range(0, 2)) = 1.05
        _SnowSpeed ("Snow Fall Speed", Range(0, 2)) = 0.38
        _SwirlStrength ("Wind Swirl", Range(0, 1.5)) = 0.45
        [HDR] _SnowColor ("Snowflake Color (HDR)", Color) = (1.15, 1.22, 1.32, 1)
        _GlitterStrength ("Iridescent Glitter", Range(0, 2.5)) = 1.4

        [Header(Bottom Snowbank)]
        _SnowbankHeight ("Snowbank Height", Range(-0.95, 0.0)) = -0.58
        _SnowbankColor ("Snowbank Color", Color) = (0.95, 0.98, 1.0, 1)
        _FrostMist ("Outer Edge Frost Mist", Range(0, 0.6)) = 0.14

        // Set by the skin shop: Unity's clock stands still while the game is paused
        [HideInInspector] _ExtraTime ("Extra Time", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "TransparentGlass"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "BallDissolve.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _UprightMode;
                float _SphereRadius;

                float _CenterOpacity;
                float _RimOpacity;
                float _FresnelPower;
                float4 _RimColor;
                float _PrismStrength;
                float _GlassGloss;

                float _SnowDensity;
                float _SnowSpeed;
                float _SwirlStrength;
                float4 _SnowColor;
                float _GlitterStrength;

                float _SnowbankHeight;
                float4 _SnowbankColor;
                float _FrostMist;
                float _ExtraTime;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 normalOS   : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrmInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS   = nrmInputs.normalWS;
                OUT.positionOS = IN.positionOS.xyz;
                OUT.normalOS   = IN.normalOS;
                return OUT;
            }

            float2x2 Rot2D(float a)
            {
                float s = sin(a), c = cos(a);
                return float2x2(c, -s, s, c);
            }

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float ValueNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = Hash33(i + float3(0, 0, 0)).x;
                float n100 = Hash33(i + float3(1, 0, 0)).x;
                float n010 = Hash33(i + float3(0, 1, 0)).x;
                float n110 = Hash33(i + float3(1, 1, 0)).x;
                float n001 = Hash33(i + float3(0, 0, 1)).x;
                float n101 = Hash33(i + float3(1, 0, 1)).x;
                float n011 = Hash33(i + float3(0, 1, 1)).x;
                float n111 = Hash33(i + float3(1, 1, 1)).x;

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
            }

            // Seam-free, pole-pinch-free 3D Snow & Glitter on shell surface + inner parallax layer
            float4 SampleShellSnow(float3 p3d, float t, float3 V)
            {
                float3 p = p3d;
                p.xz = mul(Rot2D(t * 0.45 * _SwirlStrength + p.y * 1.1 * _SwirlStrength), p.xz);
                p.y += t * _SnowSpeed;

                // Layer 1: Soft falling snowflakes (no UV seams!)
                float3 g1 = p * 6.2;
                float3 id1 = floor(g1);
                float3 f1 = frac(g1) - 0.5;
                float3 r1 = Hash33(id1);
                float3 off1 = (r1 - 0.5) * 0.6;
                off1.x += sin(t * 1.8 + r1.y * 6.28) * 0.08;
                float d1 = length(f1 - off1);
                float flakes = smoothstep(0.16, 0.05, d1) * step(1.0 - saturate(_SnowDensity * 0.34), r1.z);

                // Layer 2: Micro iridescent glitter
                float3 g2 = p * 12.5 + float3(7.1, -3.4, 15.2);
                float3 id2 = floor(g2);
                float3 f2 = frac(g2) - 0.5;
                float3 r2 = Hash33(id2);
                float d2 = length(f2 - (r2 - 0.5) * 0.65);
                float speck = smoothstep(0.12, 0.025, d2) * step(1.0 - saturate(_SnowDensity * 0.42), r2.x);
                float twinkle = pow(0.5 + 0.5 * sin(t * 6.0 + r2.y * 38.0 + dot(V, r2) * 14.0), 4.0);
                float3 prism = 0.6 + 0.55 * cos(6.28318 * (r2.z + float3(0.0, 0.33, 0.67)));

                float3 c = _SnowColor.rgb * flakes + lerp(float3(1.0, 1.0, 1.0), prism * 1.75, twinkle) * speck * _GlitterStrength * (0.4 + 1.3 * twinkle);
                float a = saturate(flakes * 0.92 + speck * (0.55 + 0.45 * twinkle));
                return float4(c, a);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y + _ExtraTime;
                float3 V_ws = normalize(_WorldSpaceCameraPos - IN.positionWS);

                float3 p, N, V;
                if (_UprightMode > 0.5)
                {
                    float3 centerWS = float3(UNITY_MATRIX_M[0][3], UNITY_MATRIX_M[1][3], UNITY_MATRIX_M[2][3]);
                    float sx = length(float3(UNITY_MATRIX_M[0][0], UNITY_MATRIX_M[1][0], UNITY_MATRIX_M[2][0]));
                    float sy = length(float3(UNITY_MATRIX_M[0][1], UNITY_MATRIX_M[1][1], UNITY_MATRIX_M[2][1]));
                    float sz = length(float3(UNITY_MATRIX_M[0][2], UNITY_MATRIX_M[1][2], UNITY_MATRIX_M[2][2]));
                    float radiusWS = max(max(sx, sy), sz) * max(_SphereRadius, 0.001);
                    p = (IN.positionWS - centerWS) / radiusWS;
                    N = normalize(p);
                    V = V_ws;
                }
                else
                {
                    float rLocal = max(_SphereRadius, 0.001);
                    p = IN.positionOS / rLocal;
                    N = normalize(IN.normalOS);
                    V = normalize(TransformWorldToObject(_WorldSpaceCameraPos) - IN.positionOS);
                }

                // Organic 3D snowbank at bottom of globe
                float driftNoise = ValueNoise3D(p * 4.5);
                float snowbank = 1.0 - smoothstep(_SnowbankHeight, _SnowbankHeight + 0.12, p.y + (driftNoise - 0.5) * 0.14);

                // Outer + slightly recessed inner snow layer for genuine parallax depth
                float4 snOuter = SampleShellSnow(p, t, V);
                float4 snInner = SampleShellSnow(p * 0.84 - V * 0.16, t * 0.72 + 4.0, V);
                float3 snowCol = snOuter.rgb + snInner.rgb * (1.0 - snOuter.a) * 0.75;
                float snowAlpha = saturate(snOuter.a + snInner.a * 0.7) * (1.0 - snowbank);

                // Crystal glass Fresnel, frost mist & curved window highlight
                float NdotV = saturate(dot(N, V));
                float fresnel = pow(1.0 - NdotV, _FresnelPower);
                float fresnelSoft = pow(1.0 - NdotV, 1.8);
                float frostNoise = smoothstep(0.3, 0.85, ValueNoise3D(p * 3.8));
                float frostMask = fresnelSoft * frostNoise * _FrostMist;

                float3 refl = reflect(-V, N);
                float3 winDir1 = normalize(float3(-0.55, 0.62, -0.56));
                float3 winDir2 = normalize(float3(0.62, 0.25, -0.74));
                float specMain = pow(saturate(dot(refl, winDir1)), 42.0);
                float windowArc = smoothstep(0.76, 0.90, dot(refl, winDir1)) * smoothstep(0.25, 0.75, 1.0 - NdotV);
                float specSub = pow(saturate(dot(refl, winDir2)), 24.0) * 0.35;
                float glassSpec = (specMain * 1.15 + windowArc * 0.68 + specSub) * _GlassGloss;

                // Prismatic rainbow edge dispersion
                float prismPhase = N.y * 3.5 + N.x * 2.0 + 1.0;
                float3 prismEdge = 0.5 + 0.5 * cos(6.28318 * (prismPhase * 0.35 + float3(0.0, 0.33, 0.67)));
                float prismMask = pow(1.0 - NdotV, 4.5) * _PrismStrength;

                // Snowbank lighting + sparkle
                float3 lightDir = normalize(float3(-0.45, 0.78, -0.55));
                float sbDiff = saturate(dot(N, lightDir)) * 0.65 + 0.35;
                float3 sbSparkRnd = Hash33(floor(p * 32.0));
                float sbSpark = step(0.93, sbSparkRnd.x) * (0.5 + 0.5 * sin(t * 5.0 + sbSparkRnd.y * 25.0));
                float3 sbCol = _SnowbankColor.rgb * sbDiff + float3(1.0, 1.0, 1.0) * sbSpark * 0.8;

                // Combine color & alpha
                float3 glassCol = _RimColor.rgb * (fresnel * 0.95 + frostMask * 0.8)
                                + prismEdge * prismMask * 0.85
                                + float3(1.0, 1.0, 1.0) * glassSpec;

                float3 finalCol = glassCol + snowCol;
                finalCol = lerp(finalCol, sbCol, snowbank);

                float finalAlpha = saturate(
                    _CenterOpacity
                    + fresnel * _RimOpacity
                    + frostMask
                    + glassSpec * 0.65
                    + snowAlpha
                    + snowbank
                );

                return BallDissolveAlpha(half4(finalCol, finalAlpha), IN.positionWS);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
