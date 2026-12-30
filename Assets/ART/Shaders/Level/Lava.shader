// Lava: a dark, slow, wavy lava for the KillPit.
//   SURFACE  a glowing line that rolls slowly along the top of the pit (the sides move a little too)
//   INSIDE   dark lava with soft glowing veins that drift. The deeper, the darker, so a big pit never floods the screen.
//
// USE IT ON: the Visual of the KillPit prefab (a cube scaled by the NeonBlock script). Material: M_Lava_Pit.
// Change the look in the MATERIAL, never in the code.
//
// GOOD TO KNOW
//   - The waves only go DOWN from the top of the block. The collider does not move, so the lava never kills
//     above what the player sees.
//   - On a thin strip of lava the waves shrink by themselves.
//   - The pattern uses the position in the world: it is never stretched, and two pits side by side match.
//   - No texture and no script. It does not follow the darkness of the tutorial or the hub (no KillPit uses it there).
Shader "Elemento/Lava"
{
    Properties
    {
        [Header(Colors)]
        [HDR] _EdgeColor ("Glow Color (HDR)", Color) = (1.6, 0.04, 0.65, 1)
        [HDR] _FillColor ("Dark Lava Color (HDR, keep it very dark)", Color) = (0.035, 0.002, 0.018, 1)

        [Header(Surface line)]
        _WaveHeight ("Wave Height (world units)", Range(0, 0.5)) = 0.22
        _WaveLength ("Wave Length (world units)", Range(1, 12)) = 4
        _WaveSpeed ("Wave Speed", Range(0, 4)) = 0.9
        _LineWidth ("Line Width (world units)", Range(0.005, 0.15)) = 0.03
        _CoreWhite ("Line White-Hot Amount", Range(0, 1)) = 0.25
        _GlowWidth ("Soft Glow Width (world units)", Range(0.02, 1.5)) = 0.3
        _GlowStrength ("Soft Glow Strength", Range(0, 2)) = 0.13
        _SideLine ("Sides and Bottom Brightness", Range(0, 1)) = 0.22

        [Header(Lava inside)]
        _VeinStrength ("Veins Brightness", Range(0, 1)) = 0.065
        _VeinSharpness ("Veins Sharpness (more = thinner)", Range(1, 20)) = 9
        _VeinSize ("Pattern Size (world units)", Range(0.3, 4)) = 1.1
        _FlowSpeed ("Flow Speed", Range(0, 2)) = 0.25
        _DeepFade ("Gets Dark After (world units)", Range(0.2, 10)) = 2.5
        _DeepLight ("Brightness At The Bottom", Range(0, 1)) = 0.3

        [Header(Breathing)]
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0.2
        _PulseSpeed ("Pulse Speed", Range(0, 8)) = 1.5

        [Header(Fade into the void)]
        _FadeStart ("Fade Start Distance", Float) = 60
        _FadeEnd ("Fade End Distance", Float) = 140
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend Off
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _EdgeColor;
                float4 _FillColor;
                float _WaveHeight;
                float _WaveLength;
                float _WaveSpeed;
                float _LineWidth;
                float _CoreWhite;
                float _GlowWidth;
                float _GlowStrength;
                float _SideLine;
                float _VeinStrength;
                float _VeinSharpness;
                float _VeinSize;
                float _FlowSpeed;
                float _DeepFade;
                float _DeepLight;
                float _PulseAmount;
                float _PulseSpeed;
                float _FadeStart;
                float _FadeEnd;
            CBUFFER_END

            // Globals of the project (same as NeonGrid). Never set = 0 = nothing happens.
            float _ElementoGridHide;      // GridReveal: 1 = hidden
            float4 _ElementoWave;         // PowerOnWave (celebration): xyz = start of the light wave, w = how far it is now
            float4 _ElementoWaveLook;     // x = on, y = length of the front, z = strength of the front, w = 1: lit parts ignore the distance fade
            float4 _ElementoWaveTint;     // rgb = color of the front

            // Globals of HubLightDirector (the hub wakes up, see NeonGrid). _ElementoRevealLook.x never set = 0 = nothing happens.
            float4 _ElementoReveal;       // xyz = the middle of the circle, w = its radius now
            float4 _ElementoRevealLook;   // x = on, w = the blocks (and the lava) come this far behind the floor grid
            float4 _ElementoRevealFaint;  // y = the faint light of the worlds outside the circle, w = soft edge

            // CORE BEGIN
            // A slow roll between 0 and 1: two waves of different lengths, so it never looks like a perfect loop
            float Roll(float along, float time)
            {
                float k = 6.2832 / max(_WaveLength, 0.1);
                float a = sin(along * k + time * _WaveSpeed);
                float b = sin(along * k * 0.57 - time * _WaveSpeed * 0.7 + 1.3);
                return 0.5 + 0.3 * a + 0.2 * b;
            }

            // The lava at one point of one face.
            //   t = position on the face, size = size of the face, world = position in the world (all in world units)
            //   px = size of one pixel in world units, isTop = 1 on the top face
            float3 LavaColor(float2 t, float2 size, float2 world, float px, float isTop, float time)
            {
                // 1) the borders: thin strips get smaller waves
                float amp = min(_WaveHeight, min(size.x, size.y) * 0.3);
                float topDist = size.y - t.y - amp * Roll(world.x, time);
                float side = min(t.x, size.x - t.x) - amp * 0.35 * Roll(world.y + 7.0, time);
                float bottom = t.y - amp * 0.35 * Roll(world.x + 19.0, time);
                float sideDist = min(side, bottom);

                // 2) the veins: bend the position a few times with slow sines, it folds like thick liquid
                float flow = time * _FlowSpeed;
                float x = world.x / max(_VeinSize, 0.05) + flow * 0.4;
                float y = world.y / max(_VeinSize, 0.05);
                x += 0.70 * sin(y * 1.1 + flow);
                y += 0.60 * sin(x * 1.3 - flow * 0.8 + 1.7);
                x += 0.45 * sin(y * 1.9 + flow * 1.2 + 4.1);
                y += 0.35 * sin(x * 2.3 - flow * 0.9 + 2.6);
                float cells = sin(x) * sin(y);                                   // -1 to 1, 0 = the border between two cells
                float vein = pow(saturate(1.0 - abs(cells)), _VeinSharpness);
                float body = 0.9 + 0.5 * cells;

                // 3) deeper = darker (the top face is the surface: always lit)
                float under = max(topDist, 0.0) * (1.0 - isTop);
                float deep = lerp(_DeepLight, 1.0, exp(-under / max(_DeepFade, 0.01)));

                float3 col = _FillColor.rgb * (body * deep);
                col += _EdgeColor.rgb * (vein * _VeinStrength * deep);

                // 4) the glowing lines. Above the rolling line you see the surface, so there is no glow there.
                float aa = max(px, 0.0001);
                float topLine = 1.0 - smoothstep(_LineWidth - aa, _LineWidth + aa, abs(topDist));
                float topGlow = exp(-abs(topDist) / max(_GlowWidth, 0.001)) * _GlowStrength * step(0.0, topDist);
                float sideLine = 1.0 - smoothstep(_LineWidth - aa, _LineWidth + aa, abs(sideDist));
                float sideGlow = exp(-abs(sideDist) / max(_GlowWidth, 0.001)) * _GlowStrength;

                float core = max(topLine, sideLine * _SideLine) * (1.0 - isTop);
                float glow = max(topGlow, sideGlow * _SideLine) * (1.0 - isTop);

                float hottest = max(max(_EdgeColor.r, _EdgeColor.g), _EdgeColor.b);
                float3 white = float3(hottest, hottest, hottest);
                col += _EdgeColor.rgb * glow;
                col += lerp(_EdgeColor.rgb, white, _CoreWhite) * core;

                // 5) breathing: only dims, never over-brightens
                return col * (1.0 - _PulseAmount * (0.5 + 0.5 * sin(time * _PulseSpeed)));
            }
            // CORE END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posOS      : TEXCOORD0;
                float3 normalOS   : TEXCOORD1;
                float3 posWS      : TEXCOORD2;
                float3 scale      : TEXCOORD3;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.posWS);
                OUT.posOS = IN.positionOS.xyz;
                OUT.normalOS = IN.normalOS;

                // the length of each column of the matrix = the scale of the object on that axis
                float4x4 m = GetObjectToWorldMatrix();
                OUT.scale = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                // which face of the cube is this?
                float3 q = (IN.posOS + 0.5) * IN.scale;
                float3 a = abs(IN.normalOS);
                float2 t = q.xy;
                float2 size = IN.scale.xy;
                float2 world = IN.posWS.xy;
                float isTop = 0.0;

                if (a.x > 0.5)            // left / right
                {
                    t = q.zy;
                    size = IN.scale.zy;
                    world = IN.posWS.zy;
                }
                else if (a.y > 0.5)       // top / bottom
                {
                    t = q.xz;
                    size = IN.scale.xz;
                    world = IN.posWS.xz;
                    isTop = 1.0;
                }

                float px = max(length(ddx(IN.posWS)), length(ddy(IN.posWS)));
                float3 col = LavaColor(t, size, world, px, isTop, _Time.y);

                // far objects melt into the black void
                float camDist = distance(GetCameraPositionWS(), IN.posWS);
                float fade = saturate((_FadeEnd - camDist) / max(_FadeEnd - _FadeStart, 0.001));
                fade *= fade;

                // the light wave of a celebration (same rules as the blocks)
                float front = 0.0;
                if (_ElementoWaveLook.x > 0.5)
                {
                    float behind = _ElementoWave.w - distance(IN.posWS, _ElementoWave.xyz);
                    float lit = saturate(behind * 0.5);
                    front = lit * exp(-max(behind, 0.0) / max(_ElementoWaveLook.y, 0.01));
                    fade = max(fade, lit * _ElementoWaveLook.w);
                }

                col *= fade * (1.0 - _ElementoGridHide);
                col += (col * _ElementoWaveLook.z + 0.05 * fade * (1.0 - _ElementoGridHide)) * _ElementoWaveTint.rgb * front;

                // hub: outside the circle of light, only the faint light of the menu
                if (_ElementoRevealLook.x > 0.5)
                {
                    float inside = _ElementoReveal.w - distance(IN.posWS.xz, _ElementoReveal.xz) - _ElementoRevealLook.w;
                    col *= lerp(_ElementoRevealFaint.y, 1.0, saturate(inside / max(_ElementoRevealFaint.w, 0.01)));
                }

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
