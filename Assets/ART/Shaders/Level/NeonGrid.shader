// NeonGrid v3: Tron look. See-through glass inside, a bright white-hot core line, a soft glow around it,
// and a faint grid (one cell = one box). Change the look in the MATERIAL, never in the code.
// MUSIC: raise "Music React" in a material and its lines pulse with the music (see the Music header).
//
// HOW THE OUTLINE WORKS (beginner version)
//   Each face of a cube is a flat rectangle. For every pixel we measure how far it is from the nearest
//   border of its face, in WORLD UNITS (the object's size is taken into account).
//   Very close to the border = the white-hot core line. A bit further = the soft colored glow.
//   So a platform scaled to 12 x 1 x 1 keeps the SAME line thickness as a small block.
//
// USE IT ON: Unity's default Cube, scaled with the Transform (the NeonBlock script does it for you).
// For other meshes, turn on "Use mesh UVs" (see the property at the bottom).
//
// v3 - DEPTH WRITE (fixes blocks drawing on top of each other)
//   Before v3 the shader never wrote depth, so Unity had no idea which block was in front.
//   It just painted whole objects in a guessed order, and a block behind could paint over a block in front.
//   SOLID blocks (black fill, Cull Back): Depth Write = On, and set the material's Render Queue to 2000.
//   GLASS / pure-light blocks (Cull Off, see-through): leave Depth Write = Off.
Shader "Elemento/NeonGrid"
{
    Properties
    {
        [Header(Colors)]
        [HDR] _EdgeColor ("Edge Color (HDR)", Color) = (0, 2.2, 2.8, 1)
        [HDR] _FillColor ("Glass Tint (HDR, keep it very dark)", Color) = (0, 0.02, 0.03, 1)
        [HDR] _GridColor ("Grid Color (HDR)", Color) = (0, 0.5, 0.7, 1)

        [Header(Edge glow)]
        _EdgeWidth ("Core Line Width (world units)", Range(0.005, 0.2)) = 0.04
        _CoreWhite ("Core White-Hot Amount", Range(0, 1)) = 0.5
        _GlowWidth ("Soft Glow Width (world units)", Range(0.02, 1.5)) = 0.3
        _GlowStrength ("Soft Glow Strength", Range(0, 3)) = 0.8
        _TopBoost ("Top Face Boost (walkable)", Range(1, 4)) = 1.5

        [Header(Grid)]
        _GridAmount ("Grid Strength", Range(0, 1)) = 0.35
        _GridSize ("Grid Cell Size (world units)", Float) = 1
        _GridWidth ("Grid Line Width (world units)", Range(0.002, 0.1)) = 0.02

        [Header(Depth look)]
        _BackDim ("Back Faces Brightness", Range(0, 1)) = 0.35

        [Header(Pulse for danger)]
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0
        _PulseSpeed ("Pulse Speed", Float) = 6

        [Header(Music)]
        // The lines get brighter with the music (ElementoMusicEngine). 0 = this material ignores the music (default).
        // Keep it low on what the player walks on (0 to 0.3) and higher on background props (0.6 to 1.5).
        _MusicReact ("Music React (0 = off)", Range(0, 2)) = 0
        [Enum(Beat, 0, Bass, 1, Mid, 2, High, 3)] _MusicBand ("Listens To (Beat = kick, Mid = chords, High = hats)", Float) = 0
        _MusicFaces ("Music Lights The Faces Too", Range(0, 1)) = 0

        [Header(Fade into the void)]
        _FadeStart ("Fade Start Distance", Float) = 60
        _FadeEnd ("Fade End Distance", Float) = 140

        [Header(Transparency)]
        // Additive (One / One) = pure light, the Tron look.
        // Glass (SrcAlpha / OneMinusSrcAlpha) = a see-through box with a body, uses Glass Opacity.
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination Blend", Float) = 1
        _FillAlpha ("Glass Opacity (Glass blend only)", Range(0, 1)) = 0.08
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull (Off = see the back edges)", Float) = 0

        [Header(Depth)]
        // On = this block hides what is behind it (solid blocks). Off = see-through glass / pure light.
        [Enum(Off, 0, On, 1)] _ZWrite ("Depth Write (On for solid blocks)", Float) = 0

        [Header(Mesh type)]
        [Toggle(_UV_MODE)] _UVMode ("Use mesh UVs instead of cube bounds", Float) = 0

        [Header(Tutorial darkness)]
        // Only used in a scene with a TutorialLightDirector. Every other level ignores it.
        _LightGroup ("Light Group (0 = terrain, 1 = prop)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _UV_MODE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _EdgeColor;
                float4 _FillColor;
                float4 _GridColor;
                float _EdgeWidth;
                float _CoreWhite;
                float _GlowWidth;
                float _GlowStrength;
                float _TopBoost;
                float _GridAmount;
                float _GridSize;
                float _GridWidth;
                float _BackDim;
                float _PulseAmount;
                float _PulseSpeed;
                float _FadeStart;
                float _FadeEnd;
                float _SrcBlend;
                float _DstBlend;
                float _FillAlpha;
                float _Cull;
                float _ZWrite;
                float _UVMode;
                float _LightGroup;
                float _MusicReact;
                float _MusicBand;
                float _MusicFaces;
            CBUFFER_END

            // Globals, set by ElementoMusicEngine every frame. Never set (no music in the scene) = 0 = nothing moves.
            float _BeatPulse;          // 1 on each kick, then falls back to 0
            float _AudioSub;           // 0 to 1: the bass
            float _AudioMid;           // 0 to 1: chords, snares
            float _AudioHigh;          // 0 to 1: arps, hats
            float _AudioVisualScale;   // 1 = Flashes option ON, lower when the player turned Flashes OFF

            // How loud the chosen part of the music is right now, 0 to 1 (already lowered when Flashes is OFF)
            float MusicLevel()
            {
                // one-hot weights: (1,0,0,0) for Beat, (0,1,0,0) for Bass...
                float4 pick = saturate(1.0 - abs(float4(0.0, 1.0, 2.0, 3.0) - _MusicBand));
                float level = dot(float4(_BeatPulse, _AudioSub, _AudioMid, _AudioHigh), pick);
                return saturate(level) * _AudioVisualScale;
            }

            // Global, set by GridReveal. 1 = grid hidden, 0 = normal. Never set = 0, so other levels are untouched.
            float _ElementoGridHide;

            // Globals, set by TutorialLightDirector. _ElementoDark never set = 0 = none of this runs (other levels are untouched).
            float _ElementoDark;
            float4 _ElementoDarkWorld;            // x = world light of the terrain (0 to 1), y = faint terrain, z = faint glow of the props (added, see below), w = world light of the props
            float4 _ElementoDarkTint;             // rgb = color of the lit world, a = how much of it
            float4 _ElementoDarkHalo;             // xyz = the ball, w = strength
            float4 _ElementoDarkHaloSize;         // x = inner radius, y = outer radius
            float4 _ElementoDarkFlashPos[8];      // xyz = where, w = radius
            float4 _ElementoDarkFlashPower[8];    // x = strength, yzw = half the size of the prop to light (0 = a round light, not a prop)
            float4 _ElementoDarkFlashTint;        // a prop in a flash: rgb = color of its lines (HDR), a = light on its faces
            float4 _ElementoDarkPropGlow;         // the faint glow of the props: rgb = its own color (HDR)
            float4 _ElementoDarkPropFade;         // x = the faint glow starts to fade at this distance, y = gone (props only)
            float4 _ElementoDarkWisp[8];          // the slow wisps of AmbientMotes: xyz = where, w = their light right now (0 = off)
            float4 _ElementoDarkWispLook;         // rgb = color x strength of that light (HDR), a = its radius
            float4 _ElementoDarkWispShape;        // x = light on the faces of the prop, compared to its lines

            // Globals, set by PowerOnWave (the light wave of a celebration). _ElementoWaveLook.x never set = 0 = none of this runs.
            float4 _ElementoWave;                 // xyz = where the wave starts, w = how far it is now
            float4 _ElementoWaveLook;             // x = on, y = length of the bright front, z = strength of the front, w = 1: lit parts ignore the distance fade
            float4 _ElementoWaveTint;             // rgb = color of the front, a = how late a prop can wake up (world units)

            // x = powered on (0 or 1), y = the bright front of the wave
            float2 PowerOnWave(float3 posWS)
            {
                // terrain: a line of light that runs along the surface
                float behind = _ElementoWave.w - distance(posWS, _ElementoWave.xyz);
                float lit = saturate(behind * 0.5);

                // props: the whole object wakes up at once, a bit late (each its own delay), and flickers like an old neon tube
                if (_LightGroup > 0.5)
                {
                    float4x4 m = GetObjectToWorldMatrix();
                    float3 middle = float3(m._m03, m._m13, m._m23);
                    float random = frac(sin(dot(middle, float3(12.9898, 78.233, 37.719))) * 43758.5453);

                    behind = _ElementoWave.w - distance(middle, _ElementoWave.xyz) - random * _ElementoWaveTint.a;
                    float steady = saturate(behind / 24.0);
                    float flicker = frac(sin(floor(behind * 0.4) * 91.7 + random * 57.3) * 4375.85);
                    lit = step(0.0, behind) * step(flicker, steady * 1.4 + 0.1);
                }

                float front = lit * exp(-max(behind, 0.0) / max(_ElementoWaveLook.y, 0.01));
                return float2(lit, front);
            }

            // How much light this point of the world gets in the tutorial
            float TutorialLight(float3 posWS)
            {
                float faint = lerp(_ElementoDarkWorld.y, 0.0, _LightGroup);   // props: their faint glow is ADDED in frag, not multiplied
                float world = lerp(_ElementoDarkWorld.x, _ElementoDarkWorld.w, _LightGroup);
                float light = lerp(faint, 1.0, world);

                // the halo of the ball
                float toBall = distance(posWS, _ElementoDarkHalo.xyz);
                float halo = (1.0 - smoothstep(_ElementoDarkHaloSize.x, _ElementoDarkHaloSize.y, toBall)) * _ElementoDarkHalo.w;

                // the short flashes
                float flash = 0.0;
                for (int i = 0; i < 8; i++)
                {
                    float k = saturate(1.0 - distance(posWS, _ElementoDarkFlashPos[i].xyz) / max(_ElementoDarkFlashPos[i].w, 0.01));
                    flash += k * k * _ElementoDarkFlashPower[i].x;
                }

                // the strongest light wins (adding them would over-brighten the neon)
                return max(light, max(halo, flash));
            }

            // An electric flicker lights ONE whole prop, with its own light: the prop materials are almost black
            // and they fade out with the distance, so multiplying them (TutorialLight) can never make them shine.
            float PropFlash(float3 posWS)
            {
                float flash = 0.0;
                for (int i = 0; i < 8; i++)
                {
                    float3 halfSize = _ElementoDarkFlashPower[i].yzw;
                    float3 outside = abs(posWS - _ElementoDarkFlashPos[i].xyz) - halfSize;
                    float inside = saturate(1.0 - max(outside.x, max(outside.y, outside.z)) * 4.0);   // full in the box, gone 0.25 u outside
                    flash = max(flash, inside * step(0.001, halfSize.x) * _ElementoDarkFlashPower[i].x);
                }
                return flash;
            }

            // The wisps of AmbientMotes: a soft round light that follows each one. Separate from the 8 flash points
            // (all used by MusicFlash, ElectricArcs and DustPlumes). Added to the prop, like the faint glow.
            float WispLight(float3 posWS)
            {
                float radius = max(_ElementoDarkWispLook.a, 0.01);
                float light = 0.0;
                for (int i = 0; i < 8; i++)
                {
                    float3 away = (posWS - _ElementoDarkWisp[i].xyz) / radius;
                    float k = saturate(1.0 - dot(away, away));   // round and soft: full in the middle, 0 at the radius
                    light += k * k * _ElementoDarkWisp[i].w;
                }
                return light;
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posOS      : TEXCOORD0;   // position inside the cube (-0.5 to 0.5)
                float3 normalOS   : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                float3 scale      : TEXCOORD4;   // size of the object in world units
                float  camDist    : TEXCOORD5;   // distance to the camera
                float3 posWS      : TEXCOORD6;   // position in the world (tutorial light)
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.posOS = IN.positionOS.xyz;
                OUT.normalOS = IN.normalOS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;

                // the length of each column of the matrix = the scale of the object on that axis
                float4x4 m = GetObjectToWorldMatrix();
                OUT.scale = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));

                OUT.camDist = distance(GetCameraPositionWS(), pos.positionWS);
                OUT.posWS = pos.positionWS;
                return OUT;
            }

            half4 frag(Varyings IN, FRONT_FACE_TYPE isFacing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                // 1) Find the 2D position on THIS face (t) and the size of the face (size), in world units
                float2 t;
                float2 size;

                #if defined(_UV_MODE)
                    t = IN.uv;
                    size = float2(1, 1);
                #else
                    float3 q = IN.posOS + 0.5;          // 0 to 1 across the cube
                    float3 a = abs(IN.normalOS);        // which way does this face look?

                    if (a.x >= a.y && a.x >= a.z)       // left / right face
                    {
                        t = q.yz * IN.scale.yz;
                        size = IN.scale.yz;
                    }
                    else if (a.y >= a.z)                // top / bottom face
                    {
                        t = q.xz * IN.scale.xz;
                        size = IN.scale.xz;
                    }
                    else                                // front / back face
                    {
                        t = q.xy * IN.scale.xy;
                        size = IN.scale.xy;
                    }
                #endif

                // 2) Distance to the nearest border of the face
                float2 toBorder = min(t, size - t);
                float edgeDist = min(toBorder.x, toBorder.y);

                // 3) CORE: the thin white-hot line (fwidth keeps it sharp but not jagged)
                float edgeAA = fwidth(edgeDist);
                float core = 1.0 - smoothstep(_EdgeWidth - edgeAA, _EdgeWidth + edgeAA, edgeDist);

                // 4) HALO: a soft glow that fades away from the border (it works even without Bloom)
                float halo = exp(-edgeDist / max(_GlowWidth, 0.001)) * _GlowStrength;

                // 5) GRID: distance to the nearest grid line (a repeating triangle wave). One cell = one box.
                float cell = max(_GridSize, 0.001);
                float2 gLine = abs(frac(t / cell + 0.5) - 0.5) * cell;
                float2 gAA = fwidth(gLine);
                float2 gMask = 1.0 - smoothstep(_GridWidth - gAA, _GridWidth + gAA, gLine);
                float grid = max(gMask.x, gMask.y);

                // 6) Walkable faces (looking up) glow stronger: you read the floor first
                float top = step(0.9, normalize(IN.normalWS).y);
                float boost = lerp(1.0, _TopBoost, top);

                // 7) Pulse: only dims, never over-brightens (0 amount = steady)
                float pulse = 1.0 - _PulseAmount * (0.5 + 0.5 * sin(_Time.y * _PulseSpeed));

                // 8) Back faces (seen through the glass) are dimmer, so the front reads first
                float depthDim = lerp(_BackDim, 1.0, IS_FRONT_VFACE(isFacing, 1.0, 0.0));

                // 9) The core line is the edge color pushed toward white
                float3 coreColor = lerp(_EdgeColor.rgb, max(max(_EdgeColor.r, _EdgeColor.g), _EdgeColor.b).xxx, _CoreWhite);

                // 10) Mix everything as LIGHT (the inside stays transparent)
                float3 col = _FillColor.rgb;
                col += _GridColor.rgb * grid * _GridAmount;
                col += _EdgeColor.rgb * halo * boost;
                col += coreColor * core * boost;
                col *= pulse * depthDim;

                // 10b) Music: the lines get brighter on the music, and the glass faces can flash a little too
                float music = MusicLevel() * _MusicReact;
                col *= 1.0 + music;
                col += _EdgeColor.rgb * (music * _MusicFaces * 0.15 * depthDim);

                // 11) Far objects melt into the black void
                float fade = saturate((_FadeEnd - IN.camDist) / max(_FadeEnd - _FadeStart, 0.001));
                fade *= fade;

                // the light wave: what it has powered on stays visible from very far (the camera pulls back over the whole level)
                float2 wave = float2(0.0, 0.0);
                if (_ElementoWaveLook.x > 0.5)
                {
                    wave = PowerOnWave(IN.posWS);
                    fade = max(fade, wave.x * _ElementoWaveLook.w);
                }
                col *= fade;

                // alpha is only used by the Glass blend (SrcAlpha / OneMinusSrcAlpha)
                float alpha = saturate(_FillAlpha + core + halo * 0.5) * fade;

                // tutorial grid reveal: fade the whole grid in and out with one global value
                float reveal = 1.0 - _ElementoGridHide;
                col *= reveal;
                alpha *= reveal;

                // the tutorial's darkness (skipped in every other level)
                if (_ElementoDark > 0.5)
                {
                    col *= max(TutorialLight(IN.posWS), wave.x);
                    col *= lerp(float3(1, 1, 1), _ElementoDarkTint.rgb, max(_ElementoDarkTint.a, wave.x));

                    if (_LightGroup > 0.5)
                    {
                        float glow = exp(-edgeDist * 5.0) * 0.12;
                        float shape = core + glow + grid * _GridAmount + _ElementoDarkFlashTint.a;
                        col += _ElementoDarkFlashTint.rgb * shape * depthDim * reveal * PropFlash(IN.posWS);

                        // always there: a barely visible edge, with its own color and its own distance fade.
                        // (the prop materials are almost black and already gone at 60 to 85 u, so multiplying them showed nothing)
                        float propFade = saturate((_ElementoDarkPropFade.y - IN.camDist) / max(_ElementoDarkPropFade.y - _ElementoDarkPropFade.x, 0.001));
                        float outline = core + glow + grid * _GridAmount;
                        col += _ElementoDarkPropGlow.rgb * outline * depthDim * reveal * _ElementoDarkWorld.z * propFade * propFade;

                        // a wisp passing by: a soft local light on the lines and a little on the faces
                        col += _ElementoDarkWispLook.rgb * (outline + _ElementoDarkWispShape.x) * depthDim * reveal * WispLight(IN.posWS);
                    }
                }

                // the front of the wave: brighter lines + a soft flash of the whole face
                if (wave.y > 0.0)
                    col += (col * _ElementoWaveLook.z + 0.05 * depthDim * reveal * fade) * _ElementoWaveTint.rgb * wave.y;

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}