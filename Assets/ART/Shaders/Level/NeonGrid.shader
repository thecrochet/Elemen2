// NeonGrid v5: Tron look. See-through glass inside, a bright white-hot core line, a soft glow around it,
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
// v5 - BALL GLOW
//   The ball lights the blocks near it, in the color of its skin. The BallGlow script (on the Player) sends the numbers,
//   BallGlow.hlsl (same folder) does the math. Set "Ball Glow" to 0 on a material that must ignore the ball (hazards).
//   Only the faces turned toward the ball get light, and nothing under the floor the ball is on.
//
// v4 - SHAPES USE THE SAME MATERIAL AS THE BLOCKS (slopes, hexagon pads, pyramids...)
//   A mesh built by the NeonShapeMesh script carries a hidden "I am a shape" mark (in its 4th UV channel).
//   This shader sees that mark and draws the outline of every face of the shape instead of the cube outline.
//   Nothing to tick: put M_Level_Tutorial (or any world material) on a Slope_45 and it looks like the blocks.
//   Same colors, same line width, same glow, same pulse, same music, same fade. Only the grid is left out
//   on shapes (a grid on a slanted face would look stretched).
//   Walkable faces: every face the player can stand on (up to 60 degrees) gets the Top Face Boost,
//   so a 45 degree slope is as bright as the floor it starts from.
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

        [Header(Ball glow)]
        // The light of the ball on this material (BallGlow script on the Player). 0 on hazards, so danger always looks the same.
        _BallGlow ("Ball Glow (0 = ignores the ball)", Range(0, 2)) = 1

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
        // Meshes made by NeonShapeMesh (slopes, pads...) are found automatically, this toggle does not change them.
        [Toggle(_UV_MODE)] _UVMode ("Use mesh UVs instead of cube bounds", Float) = 0

        [Header(Tutorial darkness)]
        // Only used in a scene with a TutorialLightDirector. Every other level ignores it.
        _LightGroup ("Light Group (0 = terrain, 1 = prop)", Range(0, 1)) = 0
        // Only used in the dark hub: HubSocketGlow gives each world its own light. -1 = follow the light of the scene (default).
        _ZoneLight ("Zone Light (-1 = the light of the scene)", Range(-1, 2)) = -1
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
            #include "BallGlow.hlsl"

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
                float _ZoneLight;
                float _BallGlow;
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

            // Globals, set by HubLightDirector (the hub wakes up: a circle of light leaves the ball). A MASK, it is not the wave above:
            // outside the circle only the faint light of the menu, inside it the real light. _ElementoRevealLook.x never set = 0 = none of this runs.
            float4 _ElementoReveal;               // xyz = the middle of the circle, w = its radius now
            float4 _ElementoRevealLook;           // x = on, y = length of the bright front, z = strength of the front, w = the blocks come this far behind the floor grid
            float4 _ElementoRevealTint;           // rgb = color of the front, a = light of a closed world while the front passes
            float4 _ElementoRevealFaint;          // the faint light outside: x = lobby, y = worlds (a zone light), z = background props, w = soft edge (world units)

            float4 _ElementoRevealGlow;           // x = radius of the small glow around the ball outside the circle, y = its strength, z = radius of the burst flash, w = the bright front on the blocks, compared to the grid
            float4 _ElementoRevealFlash;          // rgb = the burst flash on the floor right now, a = the faint grid of the floors, compared to the faint blocks
            float4 _ElementoRevealRing;           // rgb = the ring that runs on the floors with the edge of the circle (HDR), a = its half width now

            // The ring: a thin line, white in the middle, and a soft glow on both sides
            float3 RevealRing(float3 posWS)
            {
                float away = abs(distance(posWS.xz, _ElementoReveal.xz) - _ElementoReveal.w) / max(_ElementoRevealRing.a, 0.01);
                float core = exp(-away * away * 3.0);
                float glow = exp(-away * 0.9) * 0.3;
                float white = max(_ElementoRevealRing.r, max(_ElementoRevealRing.g, _ElementoRevealRing.b));
                return lerp(_ElementoRevealRing.rgb, white.xxx, core * 0.35) * (core + glow);
            }

            // x = uncovered (0 to 1), y = the bright front. Measured on the ground: a tall block lights up all together.
            float2 RevealCircle(float3 posWS, float late)
            {
                float behind = _ElementoReveal.w - distance(posWS.xz, _ElementoReveal.xz) - late;
                float lit = saturate(behind / max(_ElementoRevealFaint.w, 0.01));
                return float2(lit, lit * exp(-max(behind, 0.0) / max(_ElementoRevealLook.y, 0.01)));
            }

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

            float HaloLight(float3 posWS)
            {
                return (1.0 - smoothstep(_ElementoDarkHaloSize.x, _ElementoDarkHaloSize.y, distance(posWS, _ElementoDarkHalo.xyz))) * _ElementoDarkHalo.w;
            }

            // How much light this point of the world gets in the tutorial
            float TutorialLight(float3 posWS)
            {
                float faint = lerp(_ElementoDarkWorld.y, 0.0, _LightGroup);   // props: their faint glow is ADDED in frag, not multiplied
                float world = lerp(_ElementoDarkWorld.x, _ElementoDarkWorld.w, _LightGroup);
                world = _ZoneLight < 0.0 ? world : _ZoneLight;                // hub: this world has its own light
                float light = lerp(faint, 1.0, world);

                // the halo of the ball
                float halo = HaloLight(posWS);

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

            // SHAPES (meshes made by NeonShapeMesh). The mesh stores, in every corner, a mark in w and 3 numbers:
            //   w = 7: a TRIANGLE face. x, y, z = how far the corner is from each of the 3 edges (1 = the opposite corner, 0 = on the edge).
            //          A number kept at 1 everywhere = an edge that is not drawn.
            //   w = 8: a RECTANGLE face (bottom, wall and slope of a wedge, sides of a prism). x, y = the position across the face, 0 to 1.
            //          The 4 borders are x = 0, x = 1, y = 0 and y = 1 (exactly like the faces of a cube).
            // Those numbers are fractions of the face. To turn them into WORLD UNITS we ask the GPU how fast each number
            // changes per world unit on this face (its "gradient"). Distance = number / gradient. That is the true distance
            // to the edge, so the lines are exactly as thick as on the blocks, at any size, angle or zoom.
            float ShapeEdgeDistance(float4 s, float4 sdx, float4 sdy, float3 pdx, float3 pdy)
            {
                // the face seen through one pixel: pdx and pdy are how much the world position moves per pixel
                float3 n = cross(pdx, pdy);
                float3 r1 = cross(pdy, n);
                float3 r2 = cross(n, pdx);
                float det = max(dot(n, n), 1e-24);

                // how fast each number changes per world unit, along the face
                float g0 = length(sdx.x * r1 + sdy.x * r2) / det;
                float g1 = length(sdx.y * r1 + sdy.y * r2) / det;
                float g2 = length(sdx.z * r1 + sdy.z * r2) / det;

                if (s.w > 7.5)
                {
                    // rectangle: the nearest of its 4 borders
                    float du = min(s.x, 1.0 - s.x) / max(g0, 1e-5);
                    float dv = min(s.y, 1.0 - s.y) / max(g1, 1e-5);
                    return min(du, dv);
                }

                // triangle: the nearest DRAWN edge (an edge kept at 1 never changes, so its distance is huge)
                float3 d = s.xyz / max(float3(g0, g1, g2), 1e-5);
                return min(d.x, min(d.y, d.z));
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 shape      : TEXCOORD3;   // written by NeonShapeMesh only. A plain cube has nothing here (= 0)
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
                float4 shape      : TEXCOORD7;   // NeonShapeMesh data (see ShapeEdgeDistance)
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
                OUT.shape = IN.shape;
                return OUT;
            }

            half4 frag(Varyings IN, FRONT_FACE_TYPE isFacing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                // 0) Is this a shape made by NeonShapeMesh (slope, pad...)? A plain cube has 0 in that channel.
                bool isShape = IN.shape.w > 6.5 && IN.shape.w < 8.5;

                //    (the GPU measures these changes for the whole face at once, so they are read here, before any "if")
                float4 shapeDX = ddx(IN.shape);
                float4 shapeDY = ddy(IN.shape);
                float3 posDX = ddx(IN.posWS);
                float3 posDY = ddy(IN.posWS);
                float shapeDist = ShapeEdgeDistance(IN.shape, shapeDX, shapeDY, posDX, posDY);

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

                // 2) Distance to the nearest border of the face (a shape uses the distance to its own edges)
                float2 toBorder = min(t, size - t);
                float edgeDist = isShape ? shapeDist : min(toBorder.x, toBorder.y);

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
                grid = isShape ? 0.0 : grid;            // shapes: outline only (a grid on a slanted face looks stretched)

                // 6) Walkable faces glow stronger: you read the floor first.
                //    Walkable = the player can stand on it: flat floors AND slopes up to 60 degrees (cos 60 = 0.5).
                //    (a cube face is either flat or a wall, so the blocks look exactly like before)
                float top = step(0.5, normalize(IN.normalWS).y);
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

                // 10c) the light of the ball: soft on the faces, stronger on the lines (0 on props and on materials with Ball Glow = 0)
                float3 ballGlow = BallGlow(IN.posWS, IN.normalWS, core + halo, _BallGlow * (1.0 - _LightGroup)) * depthDim;
                col += ballGlow;

                // the part of this color that is a floor grid line (hub reveal: the grid comes first, the blocks later)
                float3 floorGrid = _GridColor.rgb * (grid * _GridAmount * top * pulse * depthDim * (1.0 + music));
                floorGrid = saturate(floorGrid / max(col, 0.00001));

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
                float alpha = saturate(_FillAlpha + core + halo * 0.5 + max(ballGlow.r, max(ballGlow.g, ballGlow.b))) * fade;

                // tutorial grid reveal: fade the whole grid in and out with one global value
                float reveal = 1.0 - _ElementoGridHide;
                col *= reveal;
                alpha *= reveal;

                // the tutorial's darkness (skipped in every other level)
                if (_ElementoDark > 0.5)
                {
                    float light = max(TutorialLight(IN.posWS), wave.x);

                    if (_ElementoRevealLook.x > 0.5)
                    {
                        float faint = _LightGroup > 0.5 ? _ElementoRevealFaint.z : _ZoneLight < 0.0 ? _ElementoRevealFaint.x : _ElementoRevealFaint.y;

                        // the halo of the game is wide (it would light the floor before the burst): here only a small glow at the foot of the ball
                        float toBall = distance(IN.posWS, _ElementoDarkHalo.xyz);
                        float smallGlow = (1.0 - smoothstep(0.0, max(_ElementoRevealGlow.x, 0.01), toBall)) * _ElementoRevealGlow.y;
                        float3 outside = max(faint * lerp(float3(1, 1, 1), _ElementoRevealFlash.aaa, floorGrid), smallGlow.xxx);

                        float2 lines = RevealCircle(IN.posWS, 0.0);
                        float2 blocks = RevealCircle(IN.posWS, _ElementoRevealLook.w);
                        float3 lit = lerp(blocks.xxx, lines.xxx, floorGrid);
                        float3 front = lerp(blocks.yyy, lines.yyy, floorGrid);
                        float3 shine = front * lerp(_ElementoRevealGlow.www, float3(1, 1, 1), floorGrid);   // the blocks shine less: nothing beats the ring

                        // a closed world is seen for a moment while the front passes, then it is dark again
                        float3 seen = max(lerp(outside, light.xxx, lit), front * _ElementoRevealTint.a);
                        col *= seen;
                        col += (col * _ElementoRevealLook.z + 0.03 * depthDim * fade * min(seen, 1.0) * min(_ElementoRevealLook.z, 1.0)) * _ElementoRevealTint.rgb * shine;

                        // the burst: a warm flash on the floor, and the ring that leaves the ball
                        float flash = saturate(1.0 - toBall / max(_ElementoRevealGlow.z, 0.01));
                        col += (_ElementoRevealFlash.rgb * (flash * flash) + RevealRing(IN.posWS)) * (top * depthDim * fade * reveal);
                        light = 1.0;
                    }
                    col *= light;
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