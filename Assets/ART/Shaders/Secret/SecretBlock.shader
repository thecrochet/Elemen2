// SecretBlock: the blocks of the BAD SECTORS (secret levels). Bricks in big pixels, black inside, a bright line on top.
// Use it on NeonBlock cubes and on the shapes of NeonShapeMesh (slopes). One pixel = 1/16 of a world unit.
//
// HOW IT WORKS (beginner version)
//   Every pixel counts how many pixels it is from the top, the sides and the bottom of its block.
//   From that it gets a SHADE, 0 (black) to 7 (brightest), then one of the 8 colors of the theme (SecretLook).
//   Between two shades it mixes them with a small pattern (dither).
//   A block that moves is drawn on whole pixels, and counts from its own corner: its bricks never swim.
//
// THE LIGHT: the place of the ball comes from BallGlow (on the Player). When the ball dies BallGlow keeps its last place,
// so the light stays there until the respawn. The numbers of the light are in the SecretLook, sent by SecretView.
Shader "Elemento/SecretBlock"
{
    Properties
    {
        [Enum(Solid, 0, One Way, 1)] _OneWay ("Kind (One Way = only the top, you see through the rest)", Float) = 0
        _OneWayBricks ("One Way: pixels of bricks under the top line", Range(0, 15)) = 4
        _Damage ("Damaged bricks", Range(0, 1)) = 1
        _Eaten ("Eaten pixels at the bottom", Range(0, 8)) = 4
        _Heart ("Pixels before the inside is black", Range(4, 80)) = 26
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "SecretBlock"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _OneWay;
                float _OneWayBricks;
                float _Damage;
                float _Eaten;
                float _Heart;
            CBUFFER_END

            #define PIXELS 16.0
            #define FAR_AWAY 10000.0

            // Globals. SecretView sends them (SendLook), the ball comes from BallGlow.
            float4 _SecretColors[12];      // 0 to 7 = the theme, 8 to 11 = the violet of the black hole
            float4 _SecretLight;           // x = radius, y = strength, z = 1: even light (Scene view, no ball), w = variation
            float4 _SecretFar;             // far from the ball: x = top, y = sides, z = bricks, w = background
            float4 _ElementoBallGlow;      // xyz = the ball, or the place where it died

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

            float BallLight(float2 world)
            {
                float2 ball = (floor(_ElementoBallGlow.xy * PIXELS) + 0.5) / PIXELS;
                float near = saturate(1.15 - distance(world, ball) / max(_SecretLight.x, 0.1));
                return pow(near, 1.2) * _SecretLight.y;
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 shape      : TEXCOORD3;   // written by NeonShapeMesh only (see NeonGrid.shader). A cube has 0 here
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS      : TEXCOORD0;
                float3 posOS      : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 shape      : TEXCOORD3;
                nointerpolation float4 box : TEXCOORD4;    // in pixels: xy = lower left corner, zw = upper right corner
                nointerpolation float straight : TEXCOORD5; // 1 = a cube that is not turned (or by 90 degrees)
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float4x4 m = GetObjectToWorldMatrix();
                float3 world = TransformObjectToWorld(IN.positionOS.xyz);
                float2 middle = float2(m._m03, m._m13);

                // the size of the cube seen from the front, turned or not
                float2 halfSize = 0.5 * float2(abs(m._m00) + abs(m._m01) + abs(m._m02), abs(m._m10) + abs(m._m11) + abs(m._m12));
                bool isShape = IN.shape.w > 6.5 && IN.shape.w < 8.5;
                float small = min(abs(m._m00) + abs(m._m11), abs(m._m01) + abs(m._m10));
                OUT.straight = (!isShape && small < 0.001 * (halfSize.x + halfSize.y)) ? 1.0 : 0.0;

                // the block is drawn on whole pixels (never more than half a pixel away from its real place)
                float2 corner = isShape ? middle : middle - halfSize;
                float2 low = floor(corner * PIXELS + 0.5);
                float2 move = low / PIXELS - corner;
                world.xy += (isShape || OUT.straight > 0.5) ? move : float2(0.0, 0.0);

                OUT.box = float4(low, low + floor(halfSize * 2.0 * PIXELS + 0.5));
                OUT.posWS = world;
                OUT.posOS = IN.positionOS.xyz;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(world);
                OUT.shape = IN.shape;
                return OUT;
            }

            // one border of the block: how far it is (world units) and how much it looks up (1 = a floor, -1 = a ceiling)
            // side = x: pixels from the top, y: from the sides, z: from the bottom
            void Border(float away, float up, inout float3 side)
            {
                float count = max(floor(away * PIXELS + 0.001), 0.0);
                if (up > 0.5) side.x = min(side.x, count);
                else if (up < -0.5) side.z = min(side.z, count);
                else side.y = min(side.y, count);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // how the numbers of a shape change along its face (read before any "if")
                float3 px = ddx(IN.posWS), py = ddy(IN.posWS);
                float3 sx = ddx(IN.shape.xyz), sy = ddy(IN.shape.xyz);

                float2 cell = floor(IN.posWS.xy * PIXELS + 0.001);   // this pixel, in the world
                float2 world = (cell + 0.5) / PIXELS;
                float3 normal = normalize(IN.normalWS);
                bool isShape = IN.shape.w > 6.5 && IN.shape.w < 8.5;

                float2 own = cell - IN.box.xy;                       // this pixel, from the corner of the block
                float3 side = FAR_AWAY.xxx;
                float fromTop = IN.box.w - 1.0 - cell.y;             // the rows of bricks are counted from the top
                float seed = 1.0;

                if (isShape)
                {
                    fromTop = 1023.0 - own.y;

                    // the same math as ShapeEdgeDistance of NeonGrid, but it also keeps the DIRECTION of each edge
                    float3 n = cross(px, py);
                    float3 r1 = cross(py, n);
                    float3 r2 = cross(n, px);
                    float det = max(dot(n, n), 1e-24);
                    float3 toMiddle = float3(world - IN.posWS.xy, 0.0);
                    bool rectangle = IN.shape.w > 7.5;
                    int edges = rectangle ? 2 : 3;
                    for (int i = 0; i < edges; i++)
                    {
                        float3 slope = (sx[i] * r1 + sy[i] * r2) / det;
                        float size = length(slope);
                        if (size < 0.0001) continue;                 // an edge that is not drawn
                        float3 inward = slope / size;
                        float away = IN.shape[i] / size + dot(inward, toMiddle);
                        Border(away, -inward.y, side);
                        if (rectangle) Border(1.0 / size - away, inward.y, side);
                    }
                }
                else if (IN.straight > 0.5)
                {
                    float2 size = IN.box.zw - IN.box.xy;
                    seed = size.x * 0.37 + size.y * 1.71;
                    side.x = max(fromTop, 0.0);
                    side.y = max(min(own.x, size.x - 1.0 - own.x), 0.0);
                    side.z = max(own.y, 0.0);
                }
                else
                {
                    // a cube turned by any angle: count from its real borders
                    float4x4 m = GetObjectToWorldMatrix();
                    float3 ax = float3(m._m00, m._m10, m._m20), ay = float3(m._m01, m._m11, m._m21);
                    float2 size = float2(length(ax), length(ay));
                    float2 up = float2(ax.y, ay.y) / max(size, 0.0001);
                    Border((0.5 + IN.posOS.x) * size.x, -up.x, side);
                    Border((0.5 - IN.posOS.x) * size.x, up.x, side);
                    Border((0.5 + IN.posOS.y) * size.y, -up.y, side);
                    Border((0.5 - IN.posOS.y) * size.y, up.y, side);
                    own = floor((IN.posOS.xy + 0.5) * size * PIXELS + 0.001);
                    fromTop = floor(size.y * PIXELS) - 1.0 - own.y;
                }

                bool oneWay = _OneWay > 0.5;
                if (oneWay) clip(_OneWayBricks + 0.5 - side.x);

                // BRICKS: 16 x 8 pixels, every second row starts half a brick later
                float row = floor(fromTop / 8.0);
                float inRow = fromTop - row * 8.0;
                float along = own.x + (row - floor(row * 0.5) * 2.0) * 8.0;
                float brick = floor(along / 16.0);
                float inBrick = along - brick * 16.0;
                bool mortar = inRow > 6.5 || inBrick > 14.5;
                bool shiny = inRow < 0.5 || inBrick < 0.5;

                float shade = 2.1 + Hash(brick, row, seed) * 1.3;
                shade += (shiny ? 0.8 : 0.0) - (mortar ? 2.1 : 0.0);
                shade -= Hash(floor(own.x * 0.5), floor(own.y * 0.5), seed) > 0.86 ? 0.8 * _Damage : 0.0;

                // the black heart
                float inside = min(side.x, min(side.y, side.z));
                shade *= clamp(1.15 - inside / _Heart, 0.1, 1.0);

                // the bottom is eaten
                if (!oneWay && side.z < _Eaten && Hash(own.x, floor(own.y * 0.5), seed) > 0.25 + side.z * 0.2) shade = 0.3;

                // THE EDGES
                float far = _SecretFar.z;
                if (!oneWay && side.y < 0.5) { shade = max(shade, 4.0); far = _SecretFar.y; }
                if (side.x < 2.5 && side.x > 1.5 && Hash(floor(own.x / 3.0), seed, 0.0) > 0.5) shade = 4.6;
                if (side.x < 1.5) shade = 5.0;
                if (side.x < 0.5) { shade = 6.6; far = _SecretFar.x; }

                // only seen when Flat is off: the other faces of the block
                if (abs(normal.z) < 0.5 && !isShape) { shade = normal.y > 0.5 ? 5.0 : 1.6; far = _SecretFar.y; }

                shade *= _SecretLight.z > 0.5 ? 0.9 : far + BallLight(world);

                int index = (int)clamp(floor(shade + Pattern(own)), 0.0, 7.0);
                return half4(_SecretColors[index].rgb, 1.0);
            }
            ENDHLSL
        }
    }
}
