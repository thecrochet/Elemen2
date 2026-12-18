// Elemento/Props/CityCarpet: very far procedural machine-city field with wireframe edges,
// twinkling lit windows, circuit-trace ground streets, and smooth horizon atmospheric fade.
// Renders an entire 1,500+ building city in a single draw call. Hand-written URP HLSL, SRP Batcher friendly.
Shader "Elemento/Props/CityCarpet"
{
    Properties
    {
        [Header(Colors)]
        [HDR] _EdgeColor ("Building Wireframe Edge (HDR <= 0.6)", Color) = (0.42, 0.16, 0.03, 1)
        [HDR] _WindowColor ("Lit Window Color (HDR <= 0.85)", Color) = (0.78, 0.36, 0.06, 1)
        [HDR] _WindowHotColor ("Warm Window Accent (HDR <= 0.95)", Color) = (0.95, 0.62, 0.18, 1)
        [HDR] _GroundTraceColor ("Ground Circuit Trace Color", Color) = (0.38, 0.14, 0.025, 1)
        _FillColor ("Building Dark Body", Color) = (0.016, 0.008, 0.006, 1)
        _GroundFillColor ("Ground Dark Base", Color) = (0.014, 0.010, 0.012, 1)
        _FogColor ("Horizon Haze Tint", Color) = (0.08, 0.03, 0.008, 1)
        _VoidColor ("Far Void Color (matches camera bg)", Color) = (0.020, 0.027, 0.059, 1)

        [Header(Wireframe and Windows)]
        _EdgeWidth ("Edge Thickness (world units)", Range(0.02, 0.8)) = 0.18
        _WindowCellW ("Window Cell Width (world units)", Range(0.4, 4.0)) = 1.25
        _WindowCellH ("Window Cell Height (world units)", Range(0.4, 4.0)) = 1.1
        _WindowDensity ("Lit Window Fraction", Range(0.02, 0.6)) = 0.24
        _TwinkleSpeed ("Window Twinkle Speed", Range(0.0, 3.0)) = 0.75

        [Header(Ground Circuit Grid)]
        _StreetScale ("Ground Circuit Tile Size", Float) = 14.0
        _StreetBrightness ("Ground Trace Brightness", Range(0.0, 1.5)) = 0.65

        [Header(Atmospheric Distance Fade)]
        _FogStartDist ("Haze Start Z (object local)", Float) = 40.0
        _FogEndDist ("Haze Peak Z (object local)", Float) = 240.0
        _FogStrength ("Haze Blend Strength", Range(0.0, 1.0)) = 0.55
        _VoidFadeStart ("Void Fade Start (edge mask)", Range(0.0, 0.9)) = 0.0
        _VoidFadeEnd ("Void Fade End (edge mask)", Range(0.1, 1.0)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode"="UniversalForward" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _EdgeColor;
                float4 _WindowColor;
                float4 _WindowHotColor;
                float4 _GroundTraceColor;
                float4 _FillColor;
                float4 _GroundFillColor;
                float4 _FogColor;
                float4 _VoidColor;
                float _EdgeWidth;
                float _WindowCellW;
                float _WindowCellH;
                float _WindowDensity;
                float _TwinkleSpeed;
                float _StreetScale;
                float _StreetBrightness;
                float _FogStartDist;
                float _FogEndDist;
                float _FogStrength;
                float _VoidFadeStart;
                float _VoidFadeEnd;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv0 : TEXCOORD0;   // Face local 0..1
                float2 uv1 : TEXCOORD1;   // World-unit face dimensions (width, height)
                float4 color : COLOR;     // r=buildingHash, g=surfaceType(0=wall,0.5=roof,1=ground), b=edgeFade(0..1), a=normHeight
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float4 color : COLOR;
                float3 posOS : TEXCOORD2;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv0 = v.uv0;
                o.uv1 = v.uv1;
                o.color = v.color;
                o.posOS = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float bHash = i.color.r;
                float surfType = i.color.g;
                float edgeMask = i.color.b;
                float normH = i.color.a;

                // Smooth atmospheric haze as the city recedes along local +Z
                float depthT = saturate((i.posOS.z - _FogStartDist) / max(1.0, _FogEndDist - _FogStartDist));
                // Smooth fade to camera void near outer bounds (front/back/sides) so no hard rectangle border appears
                float outerMask = smoothstep(_VoidFadeStart, max(_VoidFadeStart + 0.01, _VoidFadeEnd), edgeMask);

                float3 col = _FillColor.rgb;

                if (surfType > 0.75)
                {
                    // City ground circuit-board plane
                    float2 gp = i.uv0 * max(1.0, i.uv1);
                    float scale = max(1.0, _StreetScale);
                    float2 cell = floor(gp / scale);
                    float2 local = frac(gp / scale);

                    // Primary street grid lines (anti-aliased via fwidth)
                    float2 fw = max(fwidth(gp / scale), 0.002);
                    float2 distEdge = min(local, 1.0 - local);
                    float lineX = 1.0 - smoothstep(0.015, 0.015 + fw.x * 1.6, distEdge.x);
                    float lineY = 1.0 - smoothstep(0.015, 0.015 + fw.y * 1.6, distEdge.y);
                    float majorGrid = max(lineX, lineY);

                    // Secondary finer circuit bus lines inside each block
                    float2 subLocal = frac(gp / (scale * 0.25));
                    float2 subFw = max(fwidth(gp / (scale * 0.25)), 0.004);
                    float2 subDist = min(subLocal, 1.0 - subLocal);
                    float subLine = max(
                        1.0 - smoothstep(0.025, 0.025 + subFw.x * 1.5, subDist.x),
                        1.0 - smoothstep(0.025, 0.025 + subFw.y * 1.5, subDist.y)
                    );
                    float subCellH = Hash21(floor(gp / (scale * 0.25)) + 17.3);
                    subLine *= step(0.42, subCellH) * 0.55;

                    // Street/junction twinkling pinpoint lights
                    float2 dotCell = floor(gp / 2.2);
                    float2 dotUv = frac(gp / 2.2) - 0.5;
                    float dh = Hash21(dotCell + 91.7);
                    float dotOn = step(1.0 - _WindowDensity * 0.55, dh);
                    float dotShape = 1.0 - smoothstep(0.08, 0.24, length(dotUv));
                    float twinkle = 0.55 + 0.45 * sin(_Time.y * _TwinkleSpeed * (0.4 + dh) + dh * 62.83);
                    float3 dotCol = lerp(_WindowColor.rgb, _WindowHotColor.rgb, frac(dh * 13.7)) * dotOn * dotShape * twinkle * 0.85;

                    float3 traceCol = _GroundTraceColor.rgb * (majorGrid * 0.75 + subLine) * _StreetBrightness;
                    col = _GroundFillColor.rgb + traceCol + dotCol;
                }
                else if (surfType > 0.25)
                {
                    // Building roof cap: dark body + crisp wireframe rim + occasional tiny beacon
                    float2 faceSize = max(i.uv1, 0.2);
                    float2 dWorld = min(i.uv0, 1.0 - i.uv0) * faceSize;
                    float2 fw = max(fwidth(i.uv0 * faceSize), 0.02);
                    float rimX = 1.0 - smoothstep(_EdgeWidth, _EdgeWidth + fw.x * 1.5, dWorld.x);
                    float rimY = 1.0 - smoothstep(_EdgeWidth, _EdgeWidth + fw.y * 1.5, dWorld.y);
                    float rim = max(rimX, rimY);

                    float2 c = i.uv0 - 0.5;
                    float beaconOn = step(0.84, frac(bHash * 19.3));
                    float beacon = (1.0 - smoothstep(0.04, 0.14, length(c))) * beaconOn;
                    float pulse = 0.45 + 0.55 * sin(_Time.y * _TwinkleSpeed * 1.2 + bHash * 40.0);

                    col = _FillColor.rgb + _EdgeColor.rgb * rim * 0.75 + _WindowHotColor.rgb * beacon * pulse * 0.7;
                }
                else
                {
                    // Building facade wall: wireframe edges + twinkling procedural window lights
                    float2 faceSize = max(i.uv1, 0.2);
                    float2 worldUv = i.uv0 * faceSize;
                    float2 dWorld = min(i.uv0, 1.0 - i.uv0) * faceSize;
                    float2 fw = max(fwidth(worldUv), 0.02);

                    float edgeX = 1.0 - smoothstep(_EdgeWidth, _EdgeWidth + fw.x * 1.5, dWorld.x);
                    float edgeY = 1.0 - smoothstep(_EdgeWidth, _EdgeWidth + fw.y * 1.5, dWorld.y);
                    float wire = max(edgeX, edgeY);

                    // Subtle horizontal floor band lines on taller buildings
                    float floorCoord = worldUv.y / max(0.5, _WindowCellH * 2.0);
                    float floorFrac = frac(floorCoord);
                    float floorFw = max(fwidth(floorCoord), 0.01);
                    float floorLine = (1.0 - smoothstep(0.03, 0.03 + floorFw * 1.5, min(floorFrac, 1.0 - floorFrac))) * 0.18;

                    // Window grid
                    float2 wScale = float2(max(0.3, _WindowCellW), max(0.3, _WindowCellH));
                    float2 wGrid = worldUv / wScale;
                    float2 wCell = floor(wGrid);
                    float2 wLocal = frac(wGrid);

                    // Keep windows inset from building outer edges
                    float insetMask = step(_EdgeWidth * 1.4, dWorld.x) * step(_EdgeWidth * 1.4, dWorld.y);

                    // Rectangular window pane inside cell (clamp fwidth so distant micro-windows never vanish)
                    float2 wFw = clamp(fwidth(wGrid), 0.02, 0.28);
                    float wx = smoothstep(0.14, 0.14 + wFw.x, wLocal.x) * (1.0 - smoothstep(0.86 - wFw.x, 0.86, wLocal.x));
                    float wy = smoothstep(0.24, 0.24 + wFw.y, wLocal.y) * (1.0 - smoothstep(0.76 - wFw.y, 0.76, wLocal.y));
                    float pane = wx * wy * insetMask;

                    // Per-window deterministic hash + clustered office floors
                    float floorHash = Hash21(float2(wCell.y, bHash * 137.0));
                    float winHash = Hash21(wCell + float2(bHash * 251.0, bHash * 83.0));
                    float localDensity = _WindowDensity * lerp(0.55, 1.45, floorHash);
                    float isLit = step(1.0 - localDensity, winHash);

                    // Slow gentle twinkle on ~30% of lit windows
                    float doesTwinkle = step(0.7, frac(winHash * 29.1));
                    float twinkle = lerp(1.0, 0.45 + 0.55 * sin(_Time.y * _TwinkleSpeed * (0.5 + winHash) + winHash * 62.83), doesTwinkle);
                    float brightVar = lerp(0.45, 1.0, frac(winHash * 7.3));

                    float3 wCol = lerp(_WindowColor.rgb, _WindowHotColor.rgb, step(0.86, frac(winHash * 17.9)));
                    float3 winLight = wCol * pane * isLit * twinkle * brightVar;

                    // Subtle base warmth near street level
                    float baseGlow = exp(-i.uv0.y * 3.5) * 0.12 * (0.5 + 0.5 * normH);

                    col = _FillColor.rgb
                        + _EdgeColor.rgb * (wire * 0.85 + floorLine + baseGlow)
                        + winLight;
                }

                // Blend toward warm horizon haze with depth, then seamlessly into dark camera void at outer footprint edges
                col = lerp(col, _FogColor.rgb, depthT * _FogStrength);
                col = lerp(_VoidColor.rgb, col, outerMask);

                // Strictly clamp below bloom blowout so route remains king
                col = min(max(col, 0.0), 0.92);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }

            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vertDepth(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half4 fragDepth(Varyings i) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
