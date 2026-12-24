// Portal_HubSecret: the secret portal of the hub. The Singularity look (a black disc, a cold thin ring, a disk of light
// and thin lines that fall into the hole), but EVERYTHING fades out on a circle before the border of the Quad:
// no square edge and no cut rays, from any angle.
// Use it on a Quad (the Quad covers -1.25 .. +1.25 in shape space). Needs Legacy/PortalLegacyCommon.hlsl.
// _Opacity is sent by HubPortalVisual. Change the look in the MATERIAL.
Shader "Elemento/Portal/HubSecret"
{
    Properties
    {
        [Header(Colors)]
        [HDR] _RingColor ("Ring Color", Color) = (0.55, 0.62, 0.75, 1)
        [HDR] _HotColor ("Hot Spot Color", Color) = (4, 4.3, 5, 1)
        [HDR] _DiskColor ("Disk Color", Color) = (0.25, 0.3, 0.6, 1)

        [Header(Shape)]
        _Radius ("Black Disc Radius", Range(0.1, 0.7)) = 0.42
        _RingWidth ("Ring Thickness", Range(0.005, 0.08)) = 0.025
        _DiskWidth ("Disk Reach", Range(0.05, 0.6)) = 0.28

        [Header(Motion)]
        _SpinSpeed ("Spin Speed", Float) = 0.35
        _InflowSpeed ("Inflow Speed", Float) = 0.5

        [Header(Depth)]
        _DepthBack ("Depth: Inner Layers Behind", Range(0, 0.6)) = 0.15

        [Header(Tunnel)]
        [IntRange] _Slices ("Tunnel: Depth Slices (1 = off)", Range(1, 8)) = 3
        _TunnelDepth ("Tunnel: How Deep", Range(0, 1.5)) = 0.5

        [Header(Fade before the border)]
        _FadeStart ("Fade Starts At (shape radius)", Range(0.4, 1.2)) = 0.7
        _FadeEnd ("Gone At (keep below 1.25)", Range(0.5, 1.25)) = 1.1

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
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Legacy/PortalLegacyCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _RingColor;
                float4 _HotColor;
                float4 _DiskColor;
                float _Radius;
                float _RingWidth;
                float _DiskWidth;
                float _SpinSpeed;
                float _InflowSpeed;
                float _DepthBack;
                float _Slices;
                float _TunnelDepth;
                float _FadeStart;
                float _FadeEnd;
                float _Opacity;
            CBUFFER_END

            // the portal drawn ONCE at the position pPix (the tunnel below calls it several times)
            float4 PortalPixel(Varyings IN, float2 pPix)
            {
                float2 p = pPix;
                float2 pBack = PortalBack(p, IN.viewShift, _DepthBack);
                float rBack = length(pBack);
                float turnsBack = atan2(pBack.y, pBack.x) / PORTAL_TAU + 0.5;
                float t = _Time.y;
                float r = length(p);
                float angle = atan2(p.y, p.x);
                float aaR = max(fwidth(r) * 1.5, 0.0001);
                float d = r - _Radius;                              // negative inside the black disc

                float4 res = float4(0, 0, 0, 0);

                // ---------------- THE DISK OF LIGHT ----------------
                float2 turned = Rot2(pBack, -t * _SpinSpeed / (1.0 + rBack * 4.0));
                float streaks = pow(fbm2(turned * 6.0), 2.0);
                float diskMask = step(0.0, d) * Soft(d, _DiskWidth * 0.4);
                res = AddGlow(res, _DiskColor.rgb * (0.25 + streaks * 2.0) * diskMask);

                // thin lines of light that fall into the hole; each one also fades along its length (no hard end)
                float cell = floor(turnsBack * 60.0);
                float h = hash21(float2(cell, 1.0));
                float across = frac(turnsBack * 60.0) - 0.5;
                float flow = frac(rBack * 2.5 + t * _InflowSpeed * (0.5 + h) + h * 7.0);
                float fall = step(0.7, h) * (1.0 - smoothstep(0.0, 0.1, abs(across))) * smoothstep(0.0, 0.2, flow) * (1.0 - smoothstep(0.5, 1.0, flow));
                res = AddGlow(res, _RingColor.rgb * fall * step(0.0, d) * Soft(d, 0.25) * 0.8);

                // ---------------- THE BLACK DISC ----------------
                res = Over(res, float3(0, 0, 0), saturate(-d / aaR));

                // ---------------- THE RING ----------------
                float bright = 0.55 + 0.45 * cos(angle - t * _SpinSpeed);
                float ring = Stroke(d - _RingWidth * 0.5, _RingWidth * 0.5);
                float ringGlow = Soft(d, 0.04);
                res = AddGlow(res, _RingColor.rgb * (ring + ringGlow * 0.4) * bright);
                res = AddGlow(res, _HotColor.rgb * ring * pow(bright, 4.0));

                return res;
            }

            float4 frag(Varyings IN) : SV_Target
            {
                float4 res = PortalPixel(IN, IN.p);

                int count = (int)_Slices;

                [loop]
                for (int i = 1; i < count; i++)
                {
                    float k = (float)i / (float)(count - 1);
                    float depth = k * _TunnelDepth;
                    float2 q = (IN.p - IN.viewShift * depth) * (1.0 + depth * 0.6);
                    float4 layer = PortalPixel(IN, q) * ((1.0 - k) * (1.0 - k));
                    res = res + layer * (1.0 - res.a);
                }

                // round fade: everything is gone on a circle INSIDE the Quad, so its square border never shows
                float fade = 1.0 - smoothstep(_FadeStart, min(_FadeEnd, 1.24), length(IN.p));
                res *= fade;

                // premultiplied: light scales with the opacity, the hidden part never above 1
                res.rgb *= _Opacity;
                res.a = saturate(res.a * _Opacity);
                return res;
            }
            ENDHLSL
        }
    }
}
