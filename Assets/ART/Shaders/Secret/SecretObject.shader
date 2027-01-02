// SecretObject: everything of the BAD SECTORS (secret levels) that is NOT a plain brick: spikes, saws, crumbling blocks,
// dash walls, the ball and the diamonds. Solid, few flat colors, big pixels (1 pixel = 1/16 of a world unit).
//
// HOW IT WORKS (beginner version)
//   Every color is chosen at the MIDDLE of a big pixel, so a whole pixel always has one color and no edge is half see-through.
//   "Kind" chooses what is drawn:
//     Hazard    : spikes AND saws (NeonShapeMesh). A shape that looks at the camera is a saw, the others are spikes, pointing anywhere.
//     Crumble   : the bricks of SecretBlock, cracked through, with gaps in the top edge and dark red-brown edges (Crumble Edge).
//     Dash Wall : the same bricks, an orange dashed edge that moves slowly around, and diagonal marks.
//     Ball      : black-violet, a bright ring, dots that roll with it.
//     Diamond   : 4 flat facets. The line between them moves when it spins.
//
// THE LIGHT: nothing here reads the light of the ball. Danger and pickups look the same everywhere on the screen.
// The colors of the bricks come from the theme (SecretLook), sent by SecretView.
Shader "Elemento/SecretObject"
{
    Properties
    {
        [Enum(Hazard, 0, Crumble, 1, Dash Wall, 2, Ball, 3, Diamond, 4)] _Kind ("Kind", Float) = 0
        _Brightness ("Brightness (1.28 = the colors below, exactly, on the screen)", Range(0.5, 2)) = 1.28

        [Header(Reds of the hazards)]
        _Red0 ("Darkest", Color) = (0.2275, 0.0078, 0.0314, 1)
        _Red1 ("Dark", Color) = (0.6471, 0.0431, 0.0863, 1)
        _Red2 ("Bright", Color) = (1, 0.1647, 0.1647, 1)
        _Red3 ("Light", Color) = (1, 0.6039, 0.502, 1)

        [Header(Saw)]
        _SawRadius ("Radius of its mesh (NeonShapeMesh Radius)", Range(0.1, 3)) = 1
        _SawTip ("End of the teeth (1 = the edge of the mesh)", Range(0.5, 1)) = 0.98
        _SawValley ("Between the teeth (0.85 = where it kills)", Range(0.5, 1)) = 0.85
        _SawTeeth ("Teeth", Range(4, 24)) = 12

        [Header(Bricks (crumbling block and dash wall))]
        _BrickLight ("Light on the bricks", Range(0, 1.5)) = 0.8
        _Heart ("Pixels before the inside is black", Range(4, 80)) = 26

        [Header(Crumbling block)]
        _CrumbleEdge ("Crumble Edge (a few pixels of the top are a bit lighter)", Color) = (0.478, 0.141, 0.082, 1)

        [Header(Dash wall)]
        _Orange ("Dashes", Color) = (1, 0.4, 0.06, 1)
        _OrangeDark ("Between the dashes", Color) = (0.353, 0.129, 0.02, 1)
        _OrangeMark ("Diagonal marks", Color) = (0.6, 0.2, 0.03, 1)
        _DashSpeed ("Speed of the dashes (pixels per second)", Range(0, 40)) = 8

        [Header(Ball)]
        _BallInside ("Inside", Color) = (0.102, 0.0314, 0.1882, 1)
        _BallRing ("Ring", Color) = (0.78, 0.47, 1, 1)
        _BallDots ("Dots", Color) = (0.6431, 0.3412, 1, 1)
        _RingPixels ("Thickness of the ring (pixels)", Range(1, 4)) = 2
        _RingGlow ("Glow of the ring", Range(1, 4)) = 1.5
        // not drawn: the trail, the burst of a death and the sail read the color of the ball here
        [HDR] _RimColor ("Color of its particles (HDR)", Color) = (0.9, 0.5, 1.5, 1)

        [Header(Diamond)]
        _GemLight ("Light facet", Color) = (0.6588, 0.9569, 1, 1)
        _GemMiddle ("Middle facet", Color) = (0.098, 0.7176, 1, 1)
        _GemDark ("Dark facet", Color) = (0.0431, 0.4353, 0.7529, 1)
        // Diamond.cs lowers this one to make the faint ghost of a diamond you already own. It hides a diamond that does not have it
        [HDR] _EdgeColor ("Tint (the ghost of an owned diamond uses it)", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "SecretObject"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            ZTest LEqual
            Cull Off        // the mesh of a saw is open toward the camera: we look at the inside of it

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Red0;
                float4 _Red1;
                float4 _Red2;
                float4 _Red3;
                float4 _CrumbleEdge;
                float4 _Orange;
                float4 _OrangeDark;
                float4 _OrangeMark;
                float4 _BallInside;
                float4 _BallRing;
                float4 _BallDots;
                float4 _RimColor;
                float4 _GemLight;
                float4 _GemMiddle;
                float4 _GemDark;
                float4 _EdgeColor;
                float _Kind;
                float _Brightness;
                float _SawRadius;
                float _SawTip;
                float _SawValley;
                float _SawTeeth;
                float _BrickLight;
                float _Heart;
                float _DashSpeed;
                float _RingPixels;
                float _RingGlow;
            CBUFFER_END

            #define PIXELS 16.0

            float4 _SecretColors[12];      // the theme, sent by SecretView (already has its own brightness)

            float Hash(float a, float b, float c) { return frac(sin(a * 12.9898 + b * 78.233 + c * 37.719) * 43758.5453); }

            float Pattern(float2 p)
            {
                float2 a = p - floor(p * 0.5) * 2.0;
                float2 h = floor(p * 0.5);
                float2 b = h - floor(h * 0.5) * 2.0;
                float fine = a.x * (3.0 - 4.0 * a.y) + a.y * 2.0;
                float coarse = b.x * (3.0 - 4.0 * b.y) + b.y * 2.0;
                return (fine * 4.0 + coarse + 0.5) / 16.0;
            }

            // a shape whose own "up" looks at the camera (or away from it) is a disc seen from the front: a saw
            bool IsSaw(float4x4 m) { return abs(m._m21) > abs(m._m01) + abs(m._m11); }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 shape      : TEXCOORD3;   // written by NeonShapeMesh (see NeonGrid.shader)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS      : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 shape      : TEXCOORD2;
                nointerpolation float4 box : TEXCOORD3;    // bricks: the corners of the block, in pixels (see SecretBlock)
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float4x4 m = GetObjectToWorldMatrix();
                float3 place = IN.positionOS.xyz;

                // these are drawn pixel by pixel inside their mesh: a bigger mesh never cuts a pixel in two
                if (_Kind > 3.5) place *= 1.7;
                else if (_Kind > 2.5) place *= 1.3;
                else if (_Kind < 0.5 && IsSaw(m)) place *= 1.12;

                float3 world = TransformObjectToWorld(place);
                OUT.box = 0.0;
                if (_Kind > 0.5 && _Kind < 2.5)
                {
                    // a block is drawn on whole pixels, like SecretBlock: its bricks never swim
                    float2 halfSize = 0.5 * float2(abs(m._m00) + abs(m._m01) + abs(m._m02), abs(m._m10) + abs(m._m11) + abs(m._m12));
                    float2 corner = float2(m._m03, m._m13) - halfSize;
                    float2 low = floor(corner * PIXELS + 0.5);
                    world.xy += low / PIXELS - corner;
                    OUT.box = float4(low, low + floor(halfSize * 2.0 * PIXELS + 0.5));
                }

                OUT.posWS = world;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(world);
                OUT.shape = IN.shape;
                return OUT;
            }

            // ------------------------------------------------------------------
            // SPIKES
            // ------------------------------------------------------------------
            // the 3 numbers of the face (x, y = the two corners of the base, z = the point) around the middle of a pixel.
            // true = the whole pixel is inside the face
            bool Inside(float3 number, float3 reach) { float3 left = number - reach; return min(left.x, min(left.y, left.z)) > -0.002; }

            float3 Spike(Varyings IN, float2 cell, float3 gx, float3 gy, float4x4 m)
            {
                clip(-0.05 - normalize(IN.normalWS).z);            // only the face that looks at the camera

                float2 toMiddle = (cell + 0.5) / PIXELS - IN.posWS.xy;
                float3 number = IN.shape.xyz + gx * toMiddle.x + gy * toMiddle.y;
                float3 reach = (abs(gx) + abs(gy)) * (0.4 / PIXELS);
                clip(Inside(number, reach) ? 1.0 : -1.0);

                // the light comes from the upper left, for a spike that points anywhere
                float2 up = normalize(float2(m._m01, m._m11));
                float2 toLight = float2(-up.y, up.x);
                toLight *= dot(toLight, float2(-0.8, 0.6)) < 0.0 ? -1.0 : 1.0;

                float across = (number.x - number.y) * (dot(float2(gx.x - gx.y, gy.x - gy.y), toLight) < 0.0 ? -1.0 : 1.0);
                if (across < -0.001) return _Red1.rgb;

                // one light pixel along the lit side: its neighbour toward the light is outside. Not on the 3 rows at the foot
                float2 next = abs(toLight.x) >= abs(toLight.y) ? float2(sign(toLight.x), 0.0) : float2(0.0, sign(toLight.y));
                next /= PIXELS;
                float high = number.z / max(length(float2(gx.z, gy.z)), 0.0001) * PIXELS;
                bool edge = !Inside(number + gx * next.x + gy * next.y, reach);
                return edge && high > 3.0 ? _Red3.rgb : _Red2.rgb;
            }

            // ------------------------------------------------------------------
            // SAW: the teeth turn with the mesh and never leave it
            // ------------------------------------------------------------------
            float3 Saw(float2 cell, float4x4 m)
            {
                float2 p = cell + 0.5 - floor(float2(m._m03, m._m13) * PIXELS + 0.5);
                float size = _SawRadius * length(float3(m._m00, m._m10, m._m20)) * PIXELS;
                float away = length(p);
                float turned = atan2(p.y, p.x) - atan2(m._m10, m._m00);

                float tooth = frac(turned * _SawTeeth / 6.2831853);
                float edge = size * lerp(_SawValley, _SawTip, tooth);
                clip(edge - away);

                // the middle
                float hole = size * 0.33;
                if (away < 1.5 || abs(away - hole) < 0.8) return _Red3.rgb;
                if (away < hole) return _Red0.rgb;
                if (away > edge - 2.2) return _Red2.rgb;

                // 3 dark holes: the eye sees them turn
                float third = (frac(turned * 3.0 / 6.2831853) - 0.5) * 2.0943951;
                float2 mark = float2(cos(third), sin(third)) * away - float2(size * 0.58, 0.0);
                return dot(mark, mark) < 3.4 ? _Red0.rgb : _Red1.rgb;
            }

            // ------------------------------------------------------------------
            // BRICKS: the recipe of SecretBlock, with its own light
            // ------------------------------------------------------------------
            // where a crack is on this row, counted from the left of the block
            float CrackAt(float crack, float row, float seed) { return floor(crack * 11.0 + 3.0 + Hash(crack, seed, 1.0) * 5.0 + (Hash(crack, floor(row / 3.0), seed) - 0.5) * 6.0); }

            float3 Bricks(Varyings IN, float2 cell)
            {
                float2 own = cell - IN.box.xy;
                float2 size = IN.box.zw - IN.box.xy;
                float fromTop = max(size.y - 1.0 - own.y, 0.0);
                float fromLeft = max(own.x, 0.0), fromRight = max(size.x - 1.0 - own.x, 0.0), fromBottom = max(own.y, 0.0);
                float fromSide = min(fromLeft, fromRight);
                float inside = min(fromTop, min(fromSide, fromBottom));
                float seed = size.x * 0.37 + size.y * 1.71;

                float row = floor(fromTop / 8.0);
                float inRow = fromTop - row * 8.0;
                float along = own.x + (row - floor(row * 0.5) * 2.0) * 8.0;
                float brick = floor(along / 16.0);
                float inBrick = along - brick * 16.0;
                bool mortar = inRow > 6.5 || inBrick > 14.5;
                bool shiny = inRow < 0.5 || inBrick < 0.5;
                float shade = 2.1 + Hash(brick, row, seed) * 1.3 + (shiny ? 0.8 : 0.0) - (mortar ? 2.1 : 0.0);
                shade -= Hash(floor(own.x * 0.5), floor(own.y * 0.5), seed) > 0.86 ? 0.8 : 0.0;
                shade *= clamp(1.15 - inside / _Heart, 0.1, 1.0);

                float3 color = 0.0;
                if (_Kind < 1.5)
                {
                    // the cracks go from the top to the bottom. Each one opens a gap in the top edge
                    bool crack = false;
                    float first = floor(own.x / 11.0);
                    for (int i = -1; i <= 1; i++)
                    {
                        float here = CrackAt(first + i, fromTop, seed), below = CrackAt(first + i, fromTop + 1.0, seed);
                        if (own.x >= min(here, below) && own.x <= max(here, below)) crack = true;
                        if (fromTop < 2.5 && abs(own.x - here) < 1.5 - fromTop * 0.5 + 0.1 && fromSide > 1.5) clip(-1.0);
                    }
                    if (fromBottom < 4.0 && Hash(own.x, floor(own.y * 0.5), seed) > 0.25 + fromBottom * 0.2) shade = 0.3;
                    if (crack) shade = 0.0;
                    color = _SecretColors[(int)clamp(floor(shade * _BrickLight + Pattern(own)), 0.0, 7.0)].rgb;

                    if (fromTop < 0.5) color = _CrumbleEdge.rgb * (Hash(floor(own.x * 0.5), seed, 3.0) > 0.7 ? 1.7 : 1.0) * _Brightness;
                    else if ((fromSide < 0.5 && !crack) || (fromTop < 1.5 && Hash(own.x, seed, 4.0) > 0.35)) color = _CrumbleEdge.rgb * _Brightness;
                }
                else
                {
                color = _SecretColors[(int)clamp(floor(shade * _BrickLight + Pattern(own)), 0.0, 7.0)].rgb;
                if (inside < 1.5)
                {
                    // one line that goes around the block, clockwise. 8 pixels = one dash, it always fits a whole number of times
                    float around = fromTop < 1.5 ? own.x
                                 : fromRight < 1.5 ? size.x + fromTop
                                 : fromBottom < 1.5 ? size.x + size.y + fromRight
                                 : size.x * 2.0 + size.y + fromBottom;
                    float dash = frac((around - floor(_Time.y * _DashSpeed) + 0.5) / 8.0);
                    color = (dash < 0.64 ? _Orange.rgb : _OrangeDark.rgb) * _Brightness;
                }
                float stripe = own.x + fromTop;
                stripe -= floor(stripe / 16.0) * 16.0;
                if (inside > 2.5 && stripe < 2.5) color = _OrangeMark.rgb * _Brightness;
                }
                return color;
            }

            // ------------------------------------------------------------------
            // BALL
            // ------------------------------------------------------------------
            float3 Ball(float2 cell, float4x4 m)
            {
                float size = 0.5 * length(float3(m._m00, m._m10, m._m20)) * PIXELS;
                clip(size - 0.5);
                float2 low = floor(float2(m._m03, m._m13) * PIXELS - size + 0.5);   // its foot is on the same pixel as the floor
                float2 p = cell + 0.5 - low - size;
                float away = length(p);
                clip(size + 0.2 - away);

                // one white spot, always on the upper left
                float2 spot = p - floor(float2(-0.375, 0.375) * size);
                if (max(abs(spot.x), abs(spot.y)) < 1.0) return 1.0;
                if (away > size + 0.2 - _RingPixels) return _BallRing.rgb * _RingGlow;

                // dots stuck on the ball: x = how far from the middle, y = the angle. Not evenly placed, so a turn is easy to see
                static const float2 Dots[5] = { float2(0.6, 0.3), float2(0.45, 1.5), float2(0.15, 3.0), float2(0.6, 3.5), float2(0.62, 4.9) };
                float3x3 turn = float3x3(m._m00_m01_m02, m._m10_m11_m12, m._m20_m21_m22);
                for (int i = 0; i < 5; i++)
                {
                    float2 flat_ = Dots[i].x * float2(cos(Dots[i].y), sin(Dots[i].y));
                    float deep = sqrt(1.0 - Dots[i].x * Dots[i].x);
                    for (int s = -1; s <= 1; s += 2)     // the same dots on both sides of the ball
                    {
                        float3 at = normalize(mul(turn, float3(flat_, deep * s)));
                        if (at.z > -0.1) continue;       // behind
                        float2 q = p - floor(at.xy * size + 0.5);
                        if (max(abs(q.x), abs(q.y)) < 1.0) return _BallDots.rgb;
                    }
                }
                return _BallInside.rgb;
            }

            // ------------------------------------------------------------------
            // DIAMOND
            // ------------------------------------------------------------------
            float3 Diamond(float2 cell, float4x4 m)
            {
                float2 p = cell + 0.5 - floor(float2(m._m03, m._m13) * PIXELS + 0.5);
                float2 size = float2(7.0, 8.5) * length(float3(m._m01, m._m11, m._m21));
                float wide = size.x * (1.0 - abs(p.y) / max(size.y, 0.01));
                clip(wide - abs(p.x));

                // the front edge goes from one side to the other, 4 times in one turn
                float edge = 0.5 - frac(atan2(-m._m20, m._m00) / 1.5707963 + 0.5);     // -0.5 = far left, 0.5 = far right
                bool left = p.x < edge * 2.0 * wide;
                float lit = left ? saturate(1.0 - edge * 2.0) : 0.0;                   // a face that turns away from the light loses it softly
                bool bright = lit > Pattern(cell);
                float3 color = p.y > 0.0 ? (bright ? _GemLight.rgb : _GemMiddle.rgb) : (bright ? _GemMiddle.rgb : _GemDark.rgb);
                return color * _EdgeColor.rgb;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // how the numbers of a shape change along X and Y of the world (read before any "if")
                float2 px = ddx(IN.posWS.xy), py = ddy(IN.posWS.xy);
                float3 sx = ddx(IN.shape.xyz), sy = ddy(IN.shape.xyz);
                float turn = px.x * py.y - px.y * py.x;
                turn = abs(turn) < 1e-12 ? 1e-12 : turn;
                float3 gx = (sx * py.y - sy * px.y) / turn;
                float3 gy = (sy * px.x - sx * py.x) / turn;

                float2 cell = floor(IN.posWS.xy * PIXELS + 0.001);
                float4x4 m = GetObjectToWorldMatrix();

                if (_Kind > 0.5 && _Kind < 2.5) return half4(Bricks(IN, cell), 1.0);

                float3 color;
                if (_Kind > 3.5) color = Diamond(cell, m);
                else if (_Kind > 2.5) color = Ball(cell, m);
                else if (IsSaw(m)) color = Saw(cell, m);
                else color = Spike(IN, cell, gx, gy, m);
                return half4(color * _Brightness, 1.0);
            }
            ENDHLSL
        }
    }
}
