Shader "Elemento/Ball/Christmas_SnowmanGlobe"
{
    Properties
    {
        [Header(Orientation and Scale)]
        [Toggle] _UprightMode ("Keep Upright When Rolling (Liquid)", Float) = 1
        _SphereRadius ("Mesh Local Radius (Unity Sphere = 0.5)", Float) = 0.5
        _InteriorYaw ("Snowman Facing Angle (Deg)", Range(0, 360)) = 0
        _BobSpeed ("Cheerful Bob Speed", Range(0, 4)) = 1.6

        [Header(Snowman Colors)]
        _SnowmanColor ("Snowman White", Color) = (0.97, 0.98, 1.0, 1)
        _ScarfColor ("Scarf & Hat Ribbon Red", Color) = (0.88, 0.08, 0.10, 1)
        _CarrotColor ("Carrot Nose Orange", Color) = (1.0, 0.42, 0.05, 1)
        _HatColor ("Top Hat Color", Color) = (0.06, 0.07, 0.09, 1)

        [Header(Red Base and Sky)]
        _RedBaseHeight ("Red Base Rim Height", Range(0.0, 0.45)) = 0.22
        _RedBaseColor ("Pedestal Red", Color) = (0.76, 0.08, 0.09, 1)
        _BgTopColor ("Winter Sky Top", Color) = (0.42, 0.58, 0.74, 1)
        _BgBottomColor ("Winter Sky Bottom", Color) = (0.82, 0.89, 0.95, 1)

        [Header(Snowfall and Glass)]
        _SnowDensity ("Falling Snow Density", Range(0, 2)) = 1.0
        _SnowSpeed ("Falling Snow Speed", Range(0, 2)) = 0.42
        _IOR ("Water Refraction IOR", Range(1.0, 1.35)) = 1.12
        _GlassGloss ("Glass Reflection Strength", Range(0, 2.5)) = 1.35
        [HDR] _RimGlowColor ("Frosted Rim Glow (HDR)", Color) = (0.75, 0.92, 1.15, 1)
        _FresnelPower ("Rim Fresnel Power", Range(1.5, 8.0)) = 3.5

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
                float _BobSpeed;

                float4 _SnowmanColor;
                float4 _ScarfColor;
                float4 _CarrotColor;
                float4 _HatColor;

                float _RedBaseHeight;
                float4 _RedBaseColor;
                float4 _BgTopColor;
                float4 _BgBottomColor;

                float _SnowDensity;
                float _SnowSpeed;
                float _IOR;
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

            float smin(float a, float b, float k)
            {
                float h = clamp(0.5 + 0.5 * (b - a) / k, 0.0, 1.0);
                return lerp(b, a, h) - k * h * (1.0 - h);
            }

            float sdSphere(float3 p, float r)
            {
                return length(p) - r;
            }

            float sdCapsule(float3 p, float3 a, float3 b, float r)
            {
                float3 pa = p - a, ba = b - a;
                float h = clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0);
                return length(pa - ba * h) - r;
            }

            float sdTaperedCapsule(float3 p, float3 a, float3 b, float r1, float r2)
            {
                float3 pa = p - a, ba = b - a;
                float h = clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0);
                return length(pa - ba * h) - lerp(r1, r2, h);
            }

            float sdCylinder(float3 p, float h, float r)
            {
                float2 d = abs(float2(length(p.xz), p.y)) - float2(r, h);
                return min(max(d.x, d.y), 0.0) + length(max(d, 0.0));
            }

            float sdTorus(float3 p, float2 t)
            {
                float2 q = float2(length(p.xz) - t.x, p.y);
                return length(q) - t.y;
            }

            // matID: 1=snow floor, 2=snowman body, 3=coal/hat, 4=red scarf/ribbon, 5=carrot, 6=stick arms/trees
            float2 MapSnowman(float3 p, float yaw, float t)
            {
                float2 res = float2(10.0, 0.0);

                // 1. Fluffy snow mound base
                float mound = -0.50 + 0.04 * cos(p.x * 4.0) * cos(p.z * 4.0);
                float dFloor = p.y - mound;
                if (dFloor < res.x) res = float2(dFloor, 1.0);

                // Rotate snowman to face camera (-Z by default)
                float3 sp = p;
                sp.xz = mul(Rot2D(yaw), sp.xz);

                // Tiny cheerful idle sway
                float sway = sin(t * _BobSpeed) * 0.045;
                sp.xy = mul(Rot2D(sway * saturate(sp.y + 0.5)), sp.xy);

                // 2. Three stacked snowballs
                float dBot  = sdSphere(sp - float3(0.0, -0.34, 0.0), 0.25);
                float dMid  = sdSphere(sp - float3(0.0, -0.02, 0.0), 0.185);
                float dHead = sdSphere(sp - float3(0.0,  0.22, 0.0), 0.135);
                float dBody = smin(smin(dBot, dMid, 0.045), dHead, 0.035);
                if (dBody < res.x) res = float2(dBody, 2.0);

                // 3. Top Hat (slightly jaunty tilt)
                float3 hp = sp - float3(0.0, 0.35, 0.0);
                hp.xy = mul(Rot2D(-0.08), hp.xy);
                float dBrim  = sdCylinder(hp, 0.016, 0.155);
                float dCrown = sdCylinder(hp - float3(0.0, 0.085, 0.0), 0.085, 0.095);
                float dHat = min(dBrim, dCrown);
                if (dHat < res.x)
                {
                    float isRibbon = (hp.y > 0.018 && hp.y < 0.048 && length(hp.xz) > 0.088) ? 4.0 : 3.0;
                    res = float2(dHat, isRibbon);
                }

                // 4. Red Scarf + hanging tail
                float dNeckRing = sdTorus(sp - float3(0.0, 0.105, 0.0), float2(0.132, 0.036));
                float dTail = sdCapsule(sp, float3(0.08, 0.10, -0.13), float3(0.14, -0.10, -0.17), 0.032);
                float dScarf = smin(dNeckRing, dTail, 0.02);
                if (dScarf < res.x) res = float2(dScarf, 4.0);

                // 5. Carrot nose (pointing toward -Z)
                float dNose = sdTaperedCapsule(sp, float3(0.0, 0.215, -0.125), float3(0.0, 0.205, -0.255), 0.028, 0.004);
                if (dNose < res.x) res = float2(dNose, 5.0);

                // 6. Coal Eyes & Belly Buttons
                float3 symX = float3(abs(sp.x), sp.y, sp.z);
                float dEyes = sdSphere(symX - float3(0.048, 0.255, -0.122), 0.017);
                float dBtn1 = sdSphere(sp - float3(0.0,  0.02, -0.182), 0.020);
                float dBtn2 = sdSphere(sp - float3(0.0, -0.06, -0.184), 0.020);
                float dBtn3 = sdSphere(sp - float3(0.0, -0.15, -0.175), 0.020);
                float dCoal = min(min(dEyes, dBtn1), min(dBtn2, dBtn3));
                if (dCoal < res.x) res = float2(dCoal, 3.0);

                // 7. Cheerful Stick Arms + tiny twig forks
                float3 armP = symX;
                float dArm = sdCapsule(armP, float3(0.15, 0.02, -0.02), float3(0.42, 0.20, -0.05), 0.017);
                float dTwig = sdCapsule(armP, float3(0.35, 0.15, -0.04), float3(0.42, 0.27, -0.05), 0.011);
                float dSticks = min(dArm, dTwig);
                if (dSticks < res.x) res = float2(dSticks, 6.0);

                return res;
            }

            float3 CalcNormal(float3 p, float yaw, float t)
            {
                const float e = 0.003;
                float2 k = float2(1.0, -1.0);
                return normalize(
                    k.xyy * MapSnowman(p + k.xyy * e, yaw, t).x +
                    k.yyx * MapSnowman(p + k.yyx * e, yaw, t).x +
                    k.yxy * MapSnowman(p + k.yxy * e, yaw, t).x +
                    k.xxx * MapSnowman(p + k.xxx * e, yaw, t).x
                );
            }

            float SampleSnowLayer(float3 pos, float t)
            {
                float3 p = pos;
                p.y += t * _SnowSpeed;
                p.x += sin(t * 1.1 + pos.y * 3.0) * 0.08;

                float3 g = p * 5.8;
                float3 id = floor(g);
                float3 f = frac(g) - 0.5;
                float3 rnd = Hash33(id);
                float3 off = (rnd - 0.5) * 0.65;
                float dist = length(f - off);
                float present = step(1.0 - saturate(_SnowDensity * 0.36), rnd.z);
                return smoothstep(0.13, 0.04, dist) * present;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                BallDissolveClip(IN.positionWS);
                float t = _Time.y + _ExtraTime;
                float3 V_ws = normalize(_WorldSpaceCameraPos - IN.positionWS);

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

                float3 lightDir = normalize(float3(-0.42, 0.78, -0.58));

                // Optional glossy red snow-globe pedestal band along the bottom of the ball
                float baseCutoff = -1.0 + _RedBaseHeight * 2.0;
                if (ro.y < baseCutoff)
                {
                    float diffB = saturate(dot(N, lightDir)) * 0.7 + 0.3;
                    float specB = pow(saturate(dot(reflect(-lightDir, N), -rd)), 48.0);
                    float goldLip = smoothstep(baseCutoff - 0.035, baseCutoff, ro.y);
                    float3 baseCol = lerp(_RedBaseColor.rgb * diffB, float3(1.1, 0.85, 0.35) * diffB, goldLip);
                    baseCol += float3(1.0, 0.95, 0.95) * specB * 0.75;
                    return half4(baseCol, 1.0);
                }

                // Water refraction into globe
                float3 rdRefract = refract(rd, N, 1.0 / _IOR);
                if (dot(rdRefract, rdRefract) < 0.001) rdRefract = rd;

                float b = dot(ro, rdRefract);
                float maxDist = max(0.05, -2.0 * b);
                float yaw = radians(_InteriorYaw);

                float distTraveled = 0.02;
                float hitMat = 0.0;
                float3 hitPos = ro;

                [loop]
                for (int i = 0; i < 48; i++)
                {
                    float3 p = ro + rdRefract * distTraveled;
                    if (distTraveled > maxDist) break;
                    float2 m = MapSnowman(p, yaw, t);
                    if (m.x < 0.0035)
                    {
                        hitMat = m.y;
                        hitPos = p;
                        break;
                    }
                    distTraveled += max(m.x * 0.9, 0.012);
                }

                // Soft frosted winter backdrop
                float3 backPoint = ro + rdRefract * maxDist;
                float skyT = saturate(backPoint.y * 0.55 + 0.45);
                float3 col = lerp(_BgBottomColor.rgb, _BgTopColor.rgb, skyT);

                if (hitMat > 0.5)
                {
                    float3 nHit = CalcNormal(hitPos, yaw, t);
                    float diff = saturate(dot(nHit, lightDir)) * 0.72 + 0.28;
                    float fill = saturate(dot(nHit, float3(0.5, -0.3, -0.4))) * 0.18;
                    float spec = pow(saturate(dot(reflect(-lightDir, nHit), -rdRefract)), 36.0);

                    if (hitMat < 1.5)
                    {
                        // Snow mound
                        col = _SnowmanColor.rgb * (diff + fill) * float3(0.93, 0.97, 1.0);
                    }
                    else if (hitMat < 2.5)
                    {
                        // Snowman body with soft icy-blue shadow tint
                        float3 shadowCol = float3(0.72, 0.84, 0.95);
                        col = lerp(shadowCol, _SnowmanColor.rgb, diff) + float3(0.12, 0.16, 0.22) * fill;
                    }
                    else if (hitMat < 3.5)
                    {
                        // Glossy black top hat & coal
                        col = _HatColor.rgb * diff + float3(0.85, 0.9, 1.0) * spec * 0.85;
                    }
                    else if (hitMat < 4.5)
                    {
                        // Bright festive red scarf & hat band
                        col = _ScarfColor.rgb * (diff + 0.18) + float3(1.0, 0.8, 0.8) * spec * 0.35;
                    }
                    else if (hitMat < 5.5)
                    {
                        // Orange carrot nose
                        col = _CarrotColor.rgb * (diff + 0.22) + float3(1.0, 0.85, 0.6) * spec * 0.3;
                    }
                    else
                    {
                        // Wood stick arms
                        col = float3(0.32, 0.19, 0.10) * diff;
                    }
                }

                // 3D Falling Snowflakes along ray
                float snowLimit = (hitMat > 0.5) ? distTraveled : maxDist;
                float snowMask = 0.0;
                const int SNOW_STEPS = 6;
                for (int s = 0; s < SNOW_STEPS; s++)
                {
                    float dS = snowLimit * ((float(s) + 0.5) / float(SNOW_STEPS));
                    float3 sp = ro + rdRefract * dS;
                    if (sp.y > -0.48)
                    {
                        float fl = SampleSnowLayer(sp, t);
                        snowMask = saturate(snowMask + fl * (1.0 - snowMask) * 0.8);
                    }
                }
                col = lerp(col, float3(1.05, 1.07, 1.12), snowMask);

                // Crystal Glass Dome Highlight & Frosted Edge
                float NdotV = saturate(dot(N, -rd));
                float fresnel = pow(1.0 - NdotV, _FresnelPower);
                float3 refl = reflect(rd, N);
                float3 winDir = normalize(float3(-0.55, 0.60, -0.58));
                float specMain = pow(saturate(dot(refl, winDir)), 44.0);
                float windowArc = smoothstep(0.77, 0.91, dot(refl, winDir)) * smoothstep(0.22, 0.72, 1.0 - NdotV);

                col += _RimGlowColor.rgb * fresnel * 0.68;
                col += float3(1.0, 1.0, 1.0) * (specMain * 1.1 + windowArc * 0.65) * _GlassGloss;

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
