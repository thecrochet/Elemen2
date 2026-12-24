// Portal_HubAether: the Aether (Core) portal of the hub. A floating sphere you look INTO: deep space, small soft round
// stars at 3 depths (they slide against each other when the camera moves), a slow dark violet nebula and a thin rim.
// Cheap on purpose: no Voronoi, no neighbour search. Each star layer reads ONE cell (stars are kept inside their cell).
// Use it on a Sphere mesh. _Opacity is sent by HubPortalVisual. Change the look in the MATERIAL.
Shader "Elemento/Portal/HubAether"
{
    Properties
    {
        [Header(Deep space)]
        _SpaceColor ("Space Color (inside)", Color) = (0.012, 0.004, 0.03, 1)
        _SpaceAlpha ("Space Opacity (hides what is behind)", Range(0, 1)) = 0.9

        [Header(Stars)]
        [HDR] _StarColor ("Star Color (near)", Color) = (2.2, 1.9, 3, 1)
        [HDR] _StarColorFar ("Star Color (far, tinted)", Color) = (0.9, 0.6, 1.6, 1)
        _StarDensity ("Star Density", Range(2, 16)) = 7
        _StarSize ("Star Size", Range(0.02, 0.3)) = 0.12
        _StarAmount ("Part of Cells With a Star", Range(0, 1)) = 0.35
        _TwinkleSpeed ("Twinkle Speed", Float) = 0.8

        [Header(Nebula)]
        [HDR] _NebulaColor ("Nebula Color (dark violet)", Color) = (0.22, 0.05, 0.42, 1)
        _NebulaScale ("Nebula Size (smaller = bigger clouds)", Range(0.5, 6)) = 1.8
        _NebulaSpeed ("Nebula Drift", Float) = 0.015

        [Header(Rim)]
        [HDR] _RimColor ("Rim Color", Color) = (0.9, 0.4, 1.6, 1)
        _RimPower ("Rim Sharpness (bigger = thinner)", Range(1, 16)) = 7
        _RimStrength ("Rim Strength", Range(0, 3)) = 0.8

        [Header(Output)]
        _Opacity ("Opacity (fade in / out)", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _SpaceColor;
                float _SpaceAlpha;
                float4 _StarColor;
                float4 _StarColorFar;
                float _StarDensity;
                float _StarSize;
                float _StarAmount;
                float _TwinkleSpeed;
                float4 _NebulaColor;
                float _NebulaScale;
                float _NebulaSpeed;
                float4 _RimColor;
                float _RimPower;
                float _RimStrength;
                float _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posOS      : TEXCOORD0;   // point on the sphere (object space)
                float3 viewOS     : TEXCOORD1;   // camera -> point (object space), not normalized
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.posOS = IN.positionOS.xyz;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 viewWS = (unity_OrthoParams.w > 0.5) ? GetViewForwardDir() : posWS - GetCameraPositionWS();
                OUT.viewOS = TransformWorldToObjectDir(viewWS, false);
                return OUT;
            }

            float Hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            // smooth 3D value noise (0 to 1)
            float Noise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash13(i);
                float n100 = Hash13(i + float3(1, 0, 0));
                float n010 = Hash13(i + float3(0, 1, 0));
                float n110 = Hash13(i + float3(1, 1, 0));
                float n001 = Hash13(i + float3(0, 0, 1));
                float n101 = Hash13(i + float3(1, 0, 1));
                float n011 = Hash13(i + float3(0, 1, 1));
                float n111 = Hash13(i + float3(1, 1, 1));
                return lerp(lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                            lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
            }

            // one soft round star per cell, at most. The star stays inside its cell, so one cell read is enough.
            float StarLayer(float3 p, float size, float seed, float t)
            {
                float3 cell = floor(p);
                float3 local = frac(p);
                float h = Hash13(cell + seed);
                float3 centre = 0.3 + 0.4 * Hash33(cell + seed * 1.7);
                float dist = length(local - centre);
                float s = size * (0.5 + h);
                float dotLight = exp(-(dist * dist) / max(s * s * 0.15, 1e-5));   // soft and round
                float twinkle = 0.7 + 0.3 * sin(t * _TwinkleSpeed + h * 40.0);
                return dotLight * step(1.0 - _StarAmount, h) * twinkle;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y;
                float3 front = normalize(IN.posOS);          // the point on the sphere, radius 1
                float3 dir = normalize(IN.viewOS);           // looking direction
                float facing = saturate(dot(front, -dir));   // 1 = centre, 0 = silhouette
                float chord = 2.0 * facing;                  // length of the line of sight inside the sphere

                // three points along the line of sight, deeper and deeper: the star layers live there
                float3 p1 = front + dir * chord * 0.2;
                float3 p2 = front + dir * chord * 0.5;
                float3 p3 = front + dir * chord * 0.8;

                float d = _StarDensity;
                float s1 = StarLayer(p1 * d,        _StarSize,        1.0, t);
                float s2 = StarLayer(p2 * d * 1.6,  _StarSize * 0.8,  7.0, t);
                float s3 = StarLayer(p3 * d * 2.5,  _StarSize * 0.65, 13.0, t);

                // nebula: a slow dark violet cloud in the middle of the sphere
                float3 np = p2 * _NebulaScale + float3(t * _NebulaSpeed, -t * _NebulaSpeed * 0.7, t * _NebulaSpeed * 0.4);
                float neb = Noise3(np) * 0.65 + Noise3(np * 2.1 + 5.3) * 0.35;
                neb = smoothstep(0.35, 0.85, neb);

                float3 light = _StarColor.rgb * s1
                             + lerp(_StarColor.rgb, _StarColorFar.rgb, 0.5) * s2 * 0.7
                             + _StarColorFar.rgb * s3 * 0.5
                             + _NebulaColor.rgb * neb * (0.35 + 0.65 * facing);

                // thin rim on the edge of the glass
                float rim = pow(1.0 - facing, _RimPower) * _RimStrength;

                float3 rgb = _SpaceColor.rgb * _SpaceAlpha + light + _RimColor.rgb * rim;
                float a = saturate(_SpaceAlpha * (0.6 + 0.4 * facing) + rim * 0.2);

                rgb *= _Opacity;
                a = saturate(a * _Opacity);
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }
}
