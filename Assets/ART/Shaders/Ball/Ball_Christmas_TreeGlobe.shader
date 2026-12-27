Shader "Elemento/Ball/Christmas_TreeGlobe"
{
    Properties
    {
        [Header(Orientation and Scale)]
        [Toggle] _UprightMode ("Keep Upright When Rolling (Liquid)", Float) = 1
        _SphereRadius ("Mesh Local Radius (Unity Sphere = 0.5)", Float) = 0.5
        _InteriorYaw ("Interior Rotation (Deg)", Range(0, 360)) = 0
        _AutoSpin ("Tree Spin Speed", Range(-2, 2)) = 0.25

        [Header(Tree and Lights)]
        _TreeColor ("Pine Green", Color) = (0.06, 0.34, 0.11, 1)
        _TreeTipSnow ("Branch Tip Snow", Range(0, 1)) = 0.35
        [HDR] _StarColor ("Star Topper (HDR)", Color) = (3.2, 2.3, 0.35, 1)
        _OrnamentGlow ("Ornament Brightness", Range(0.5, 4.0)) = 1.9

        [Header(Snow and Glitter)]
        _SnowDensity ("Snow Flake Density", Range(0, 2)) = 1.15
        _SnowSpeed ("Snow Fall Speed", Range(0, 2)) = 0.45
        _SwirlStrength ("Snow Swirl", Range(0, 1.5)) = 0.45
        _GlitterStrength ("Iridescent Glitter", Range(0, 2.5)) = 1.35

        [Header(Glass and Atmosphere)]
        _BgTopColor ("Interior Sky Top", Color) = (0.03, 0.08, 0.18, 1)
        _BgBottomColor ("Interior Sky Bottom", Color) = (0.11, 0.23, 0.38, 1)
        _SnowFloorColor ("Snow Floor Color", Color) = (0.94, 0.96, 1.0, 1)
        _BaseRimColor ("Warm Base Rim", Color) = (0.78, 0.56, 0.28, 1)
        _IOR ("Water Refraction IOR", Range(1.0, 1.35)) = 1.14
        _PrismStrength ("Rainbow Glass Edge", Range(0, 2)) = 1.1
        _GlassGloss ("Glass Reflection Strength", Range(0, 2.5)) = 1.35
        [HDR] _RimGlowColor ("Glass Rim Glow (HDR)", Color) = (0.65, 0.95, 1.35, 1)
        _FresnelPower ("Rim Fresnel Power", Range(1.5, 8.0)) = 3.6

        // Set by the skin shop: Unity's clock stands still while the game is paused
        [HideInInspector] _ExtraTime ("Extra Time", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "BallDissolve.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _UprightMode;
                float _SphereRadius;
                float _InteriorYaw;
                float _AutoSpin;

                float4 _TreeColor;
                float _TreeTipSnow;
                float4 _StarColor;
                float _OrnamentGlow;

                float _SnowDensity;
                float _SnowSpeed;
                float _SwirlStrength;
                float _GlitterStrength;

                float4 _BgTopColor;
                float4 _BgBottomColor;
                float4 _SnowFloorColor;
                float4 _BaseRimColor;
                float _IOR;
                float _PrismStrength;
                float _GlassGloss;
                float4 _RimGlowColor;
                float _FresnelPower;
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

            // ---- Math & Hash Helpers ----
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

            float sdSphere(float3 p, float r)
            {
                return length(p) - r;
            }

            float sdCappedCylinder(float3 p, float h, float r)
            {
                float2 d = abs(float2(length(p.xz), p.y)) - float2(r, h);
                return min(max(d.x, d.y), 0.0) + length(max(d, 0.0));
            }

            // Soft capped cone with scalloped pine boughs
            float sdPineTier(float3 p, float h, float rBottom, float rTop, float seed)
            {
                float t = saturate((p.y + h) / (2.0 * h));
                float r = lerp(rBottom, rTop, t);
                float ang = atan2(p.z, p.x + 1e-6);
                float scallop = (0.032 * sin(ang * 9.0 + seed) + 0.014 * cos(ang * 17.0 - seed * 1.7)) * (1.0 - t * 0.65);
                float dSide = length(p.xz) - (r + scallop);
                float dCap = abs(p.y) - h;
                return max(dSide * 0.78, dCap);
            }

            // 3D Star topper SDF
            float sdStarTopper(float3 p)
            {
                float ang = atan2(p.y, p.x + 1e-6);
                float spike = 0.5 + 0.5 * cos(ang * 5.0 - 1.5707963);
                float r = lerp(0.042, 0.115, pow(spike, 1.5));
                float d2d = length(p.xy) - r;
                float dZ = abs(p.z) - 0.024 * (1.0 - saturate(length(p.xy) * 6.0));
                return max(d2d * 0.8, dZ);
            }

            // Returns float2(distance, materialID)
            // matID: 1 = snow floor, 2 = trunk, 3 = pine tree, 4 = gold star, 5..8 = ornaments
            float2 MapScene(float3 p, float spinAngle)
            {
                float2 res = float2(10.0, 0.0);

                // 1. Snow mound floor (does not spin)
                float mound = -0.58 + 0.045 * sin(p.x * 5.5) * cos(p.z * 5.5) + 0.03 * (1.0 - dot(p.xz, p.xz));
                float dFloor = p.y - mound;
                if (dFloor < res.x) res = float2(dFloor, 1.0);

                // Rotate tree space
                float3 tp = p;
                tp.xz = mul(Rot2D(spinAngle), tp.xz);

                // 2. Tree trunk
                float dTrunk = sdCappedCylinder(tp - float3(0.0, -0.49, 0.0), 0.12, 0.075);
                if (dTrunk < res.x) res = float2(dTrunk, 2.0);

                // 3. Five overlapping pine tiers
                float dTree = 10.0;
                dTree = min(dTree, sdPineTier(tp - float3(0.0, -0.32, 0.0), 0.13, 0.44, 0.19, 0.5));
                dTree = min(dTree, sdPineTier(tp - float3(0.0, -0.14, 0.0), 0.13, 0.37, 0.15, 2.1));
                dTree = min(dTree, sdPineTier(tp - float3(0.0,  0.04, 0.0), 0.12, 0.29, 0.11, 3.8));
                dTree = min(dTree, sdPineTier(tp - float3(0.0,  0.20, 0.0), 0.11, 0.22, 0.07, 5.2));
                dTree = min(dTree, sdPineTier(tp - float3(0.0,  0.34, 0.0), 0.10, 0.14, 0.01, 1.1));
                if (dTree < res.x) res = float2(dTree, 3.0);

                // 4. Gold Star topper
                float dStar = sdStarTopper(tp - float3(0.0, 0.50, 0.0));
                if (dStar < res.x) res = float2(dStar, 4.0);

                // 5. Bauble ornaments distributed radially around tiers
                // Repeat angle into 6 sectors
                float sectorAng = 6.2831853 / 6.0;
                float a = atan2(tp.z, tp.x + 1e-6);
                float sectorId = floor((a + sectorAng * 0.5) / sectorAng);
                float localA = a - sectorId * sectorAng;
                float rad = length(tp.xz);
                float3 op = float3(cos(localA) * rad, tp.y, sin(localA) * rad);

                float dOrb1 = sdSphere(op - float3(0.36, -0.35, 0.0), 0.045);
                float dOrb2 = sdSphere(op - float3(0.28, -0.16, 0.04), 0.042);
                float dOrb3 = sdSphere(op - float3(0.21,  0.03, -0.03), 0.038);
                float dOrb4 = sdSphere(op - float3(0.14,  0.19, 0.02), 0.034);

                float dOrb = min(min(dOrb1, dOrb2), min(dOrb3, dOrb4));
                if (dOrb < res.x)
                {
                    float colorId = fmod(abs(sectorId) + step(-0.08, tp.y) * 2.0 + step(0.12, tp.y), 4.0);
                    res = float2(dOrb, 5.0 + colorId);
                }

                return res;
            }

            float3 CalcNormal(float3 p, float spinAngle)
            {
                const float e = 0.003;
                float2 k = float2(1.0, -1.0);
                return normalize(
                    k.xyy * MapScene(p + k.xyy * e, spinAngle).x +
                    k.yyx * MapScene(p + k.yyx * e, spinAngle).x +
                    k.yxy * MapScene(p + k.yxy * e, spinAngle).x +
                    k.xxx * MapScene(p + k.xxx * e, spinAngle).x
                );
            }

            // 3D Cellular Snow + Iridescent Glitter sampled along the ray
            float4 SampleVolumetricSnow(float3 pos, float t, float3 rd)
            {
                float3 p = pos;
                // Gentle circular swirl around Y axis
                float swirlA = t * 0.55 * _SwirlStrength + p.y * 1.4 * _SwirlStrength;
                p.xz = mul(Rot2D(swirlA), p.xz);
                p.y += t * _SnowSpeed;

                float3 accumColor = 0.0;
                float accumAlpha = 0.0;

                // Layer 1: Medium fluffy snowflakes
                float3 g1 = p * 5.2;
                float3 id1 = floor(g1);
                float3 f1 = frac(g1) - 0.5;
                float3 rnd1 = Hash33(id1);
                float3 offset1 = (rnd1 - 0.5) * 0.65;
                offset1.x += sin(t * 2.0 + rnd1.y * 6.28) * 0.08;
                float dist1 = length(f1 - offset1);
                float present1 = step(1.0 - saturate(_SnowDensity * 0.42), rnd1.z);
                float flake1 = smoothstep(0.14, 0.04, dist1) * present1;
                accumColor += float3(1.0, 1.0, 1.04) * flake1 * 0.95;
                accumAlpha += flake1 * 0.85;

                // Layer 2: Fine sparkling iridescent glitter
                float3 g2 = p * 10.5 + float3(11.3, 4.7, -8.2);
                float3 id2 = floor(g2);
                float3 f2 = frac(g2) - 0.5;
                float3 rnd2 = Hash33(id2);
                float3 offset2 = (rnd2 - 0.5) * 0.72;
                float dist2 = length(f2 - offset2);
                float present2 = step(1.0 - saturate(_SnowDensity * 0.55), rnd2.x);
                float speck = smoothstep(0.11, 0.02, dist2) * present2;
                float twinkle = pow(0.5 + 0.5 * sin(t * 6.5 + rnd2.y * 40.0 + dot(rd, rnd2) * 18.0), 4.0);
                // Rainbow glitter tint
                float3 prism = 0.65 + 0.55 * cos(6.28318 * (rnd2.z + float3(0.0, 0.33, 0.67)));
                float3 glitterCol = lerp(float3(1.0, 1.0, 1.0), prism * 1.8, twinkle) * _GlitterStrength;
                accumColor += glitterCol * speck * (0.45 + 1.35 * twinkle);
                accumAlpha += speck * 0.75;

                return float4(accumColor, saturate(accumAlpha));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                BallDissolveClip(IN.positionWS);
                float t = _Time.y + _ExtraTime;
                float3 V_ws = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float3 N_ws = normalize(IN.normalWS);

                // Choose World-Space Upright (liquid stays level while ball rolls) or Object-Space (rolls with ball)
                float3 ro, rd, N;
                if (_UprightMode > 0.5)
                {
                    float3 centerWS = float3(UNITY_MATRIX_M[0][3], UNITY_MATRIX_M[1][3], UNITY_MATRIX_M[2][3]);
                    float sx = length(float3(UNITY_MATRIX_M[0][0], UNITY_MATRIX_M[1][0], UNITY_MATRIX_M[2][0]));
                    float sy = length(float3(UNITY_MATRIX_M[0][1], UNITY_MATRIX_M[1][1], UNITY_MATRIX_M[2][1]));
                    float sz = length(float3(UNITY_MATRIX_M[0][2], UNITY_MATRIX_M[1][2], UNITY_MATRIX_M[2][2]));
                    float radiusWS = max(max(sx, sy), sz) * max(_SphereRadius, 0.001);
                    ro = (IN.positionWS - centerWS) / radiusWS;
                    N = normalize(ro);
                    rd = -V_ws;
                }
                else
                {
                    float rLocal = max(_SphereRadius, 0.001);
                    ro = IN.positionOS / rLocal;
                    N = normalize(IN.normalOS);
                    float3 camOS = TransformWorldToObject(_WorldSpaceCameraPos);
                    rd = normalize(IN.positionOS - camOS);
                }

                // Slight water-filled snow-globe refraction into interior
                float3 rdRefract = refract(rd, N, 1.0 / _IOR);
                if (dot(rdRefract, rdRefract) < 0.001) rdRefract = rd;

                // Exit distance through unit sphere for bounded march
                float b = dot(ro, rdRefract);
                float maxDist = max(0.05, -2.0 * b);

                float spinAngle = radians(_InteriorYaw) + t * _AutoSpin;

                // Raymarch interior scene
                float distTraveled = 0.02;
                float hitMat = 0.0;
                float3 hitPos = ro;

                [loop]
                for (int i = 0; i < 48; i++)
                {
                    float3 p = ro + rdRefract * distTraveled;
                    if (distTraveled > maxDist) break;
                    float2 m = MapScene(p, spinAngle);
                    if (m.x < 0.004)
                    {
                        hitMat = m.y;
                        hitPos = p;
                        break;
                    }
                    distTraveled += max(m.x * 0.85, 0.012);
                }

                // Interior backdrop gradient
                float3 backPoint = ro + rdRefract * maxDist;
                float skyT = saturate(backPoint.y * 0.5 + 0.5);
                float3 col = lerp(_BgBottomColor.rgb, _BgTopColor.rgb, skyT);
                // Soft warm glow behind the tree center
                float centerGlow = exp(-length(backPoint.xy) * 2.2);
                col += float3(0.08, 0.14, 0.22) * centerGlow;

                float3 lightDir = normalize(float3(-0.45, 0.78, -0.55));

                if (hitMat > 0.5)
                {
                    float3 nHit = CalcNormal(hitPos, spinAngle);
                    float diff = saturate(dot(nHit, lightDir)) * 0.75 + 0.25;
                    float rimLight = pow(1.0 - saturate(dot(nHit, -rdRefract)), 2.5);
                    float spec = pow(saturate(dot(reflect(-lightDir, nHit), -rdRefract)), 28.0);

                    if (hitMat < 1.5)
                    {
                        // Snow mound floor + golden snow-globe rim accent near outer edge
                        float edgeRing = smoothstep(0.62, 0.86, length(hitPos.xz));
                        float3 floorCol = lerp(_SnowFloorColor.rgb, _BaseRimColor.rgb, edgeRing * 0.75);
                        // Tiny snowbed sparkles
                        float3 spRnd = Hash33(floor(hitPos * 38.0));
                        float bedSparkle = step(0.92, spRnd.x) * (0.5 + 0.5 * sin(t * 5.0 + spRnd.y * 30.0));
                        col = floorCol * diff + float3(1.0, 0.98, 0.92) * bedSparkle * 0.85;
                    }
                    else if (hitMat < 2.5)
                    {
                        // Trunk
                        col = float3(0.28, 0.16, 0.08) * diff;
                    }
                    else if (hitMat < 3.5)
                    {
                        // Pine tree with snow-frosted upper needles
                        float snowCap = smoothstep(0.35, 0.85, nHit.y) * _TreeTipSnow;
                        float3 pine = lerp(_TreeColor.rgb, float3(0.92, 0.97, 1.0), snowCap);
                        // Subtle warm fairy-light bounce inside branches
                        float fairy = pow(0.5 + 0.5 * sin(hitPos.y * 35.0 + atan2(hitPos.z, hitPos.x) * 8.0 + t * 3.0), 8.0);
                        col = pine * (diff + 0.12) + float3(0.15, 0.35, 0.18) * rimLight * 0.4 + float3(1.4, 1.05, 0.4) * fairy * 0.35;
                    }
                    else if (hitMat < 4.5)
                    {
                        // Glowing HDR Gold Star
                        col = _StarColor.rgb * (0.65 + 0.35 * diff) + float3(1.0, 0.95, 0.7) * spec;
                    }
                    else
                    {
                        // Multicolor Christmas Ornaments (Red, Gold, Cyan, Magenta)
                        float3 orbCol = float3(1.0, 0.15, 0.12);
                        if (hitMat > 5.5 && hitMat < 6.5) orbCol = float3(1.0, 0.82, 0.15);
                        else if (hitMat >= 6.5 && hitMat < 7.5) orbCol = float3(0.15, 0.78, 1.0);
                        else if (hitMat >= 7.5) orbCol = float3(1.0, 0.25, 0.65);

                        float pulse = 0.82 + 0.18 * sin(t * 4.0 + hitMat * 2.3);
                        col = orbCol * (0.45 + 0.75 * diff) * _OrnamentGlow * pulse + float3(1.0, 1.0, 1.0) * spec * 1.4;
                    }
                }

                // 3D Volumetric Snow & Glitter along ray (passes cleanly in front of tree!)
                float snowLimit = (hitMat > 0.5) ? distTraveled : maxDist;
                float3 snowAccum = 0.0;
                float snowAlphaAccum = 0.0;
                const int SNOW_STEPS = 7;
                for (int s = 0; s < SNOW_STEPS; s++)
                {
                    float fracStep = (float(s) + 0.5) / float(SNOW_STEPS);
                    float dS = snowLimit * fracStep;
                    float3 sp = ro + rdRefract * dS;
                    if (sp.y > -0.56)
                    {
                        float4 sn = SampleVolumetricSnow(sp, t, rdRefract);
                        float w = (1.0 - snowAlphaAccum) * sn.a * 0.65;
                        snowAccum += sn.rgb * w;
                        snowAlphaAccum = saturate(snowAlphaAccum + w);
                    }
                }
                col = col * (1.0 - snowAlphaAccum * 0.65) + snowAccum;

                // Outer Crystal Glass Reflections + Prismatic Rainbow Edge (like reference 2)
                float NdotV = saturate(dot(N, -rd));
                float fresnel = pow(1.0 - NdotV, _FresnelPower);
                float fresnelBroad = pow(1.0 - NdotV, 2.0);

                // Curved studio window highlight (upper left arc)
                float3 refl = reflect(rd, N);
                float3 winDir1 = normalize(float3(-0.55, 0.62, -0.56));
                float3 winDir2 = normalize(float3(0.62, 0.25, -0.74));
                float specMain = pow(saturate(dot(refl, winDir1)), 42.0);
                // Crisp curved window arc stripe
                float windowArc = smoothstep(0.76, 0.90, dot(refl, winDir1)) * smoothstep(0.25, 0.75, 1.0 - NdotV);
                float specSub = pow(saturate(dot(refl, winDir2)), 24.0) * 0.4;

                // Subtle prismatic chromatic edge dispersion
                float prismPhase = N.y * 3.5 + N.x * 2.0 + 1.0;
                float3 prismEdge = (0.5 + 0.5 * cos(6.28318 * (prismPhase * 0.35 + float3(0.0, 0.33, 0.67))));
                float prismMask = pow(1.0 - NdotV, 4.5) * _PrismStrength;

                col += _RimGlowColor.rgb * fresnel * 0.85;
                col += prismEdge * prismMask * 0.75;
                col += float3(0.95, 0.98, 1.0) * (specMain * 1.1 + windowArc * 0.65 + specSub) * _GlassGloss;
                col += float3(0.55, 0.75, 0.95) * fresnelBroad * 0.14;

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
