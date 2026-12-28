// ShopPieces: the cells of the big ball of the skin shop (ISO.EXE). The meshes come from ShopCells.cs. Two uses:
//   HOLES  (_Mode 0, ShopFlaws)      a ball that is not bought yet: dark squares with a faint line, some of them blink slowly.
//   PIECES (_Mode 1, ShopSynthesis)  a purchase: the ball breaks into its 384 cells, they fly, come back one by one, and the
//                                    missing ones arrive in gold. They wear the photo of the ball, so it works for every skin.
// Nothing moves by itself: the scripts send the clock and everything marked [HideInInspector].
Shader "Elemento/Hub/ShopPieces"
{
    Properties
    {
        [Header(Holes)]
        _HoleColor ("Inside", Color) = (0.004, 0.011, 0.018, 1)
        [HDR] _HoleLine ("Line around (HDR)", Color) = (0.032, 0.13, 0.175, 1)
        _LineWidth ("Line width (part of a cell)", Range(0.002, 0.1)) = 0.014

        [Header(Pieces)]
        _GreyColor ("Colour of the grey ball", Color) = (0.85, 0.93, 1, 1)
        _InsideColor ("Inside of a piece", Color) = (0.022, 0.12, 0.17, 1)
        [HDR] _InsideLine ("Line of the inside (HDR)", Color) = (0.03, 0.15, 0.2, 1)
        [HDR] _GoldColor ("Gold squares (HDR)", Color) = (1.9, 1.25, 0.32, 1)
        [HDR] _LandColor ("Light of a piece that lands (HDR)", Color) = (1.5, 1.35, 0.95, 1)
        [HDR] _LinesColor ("Gold lines before the snap (HDR)", Color) = (2.2, 1.75, 0.8, 1)
        _LinesWidth ("Their width (part of a cell)", Range(0.002, 0.1)) = 0.022
        _FlySize ("Size of a flying piece", Range(0.2, 1)) = 0.8
        _Tumble ("Turns while flying", Range(0, 3)) = 0.9
        _Swirl ("Swirl (radians per second)", Range(0, 3)) = 0.75

        [HideInInspector] _Mode ("Mode", Float) = 0
        [HideInInspector] _Clock ("Clock", Float) = 0
        [HideInInspector] _Blink ("Blink", Float) = 1
        [HideInInspector] _BlinkSpeed ("Blink Speed", Float) = 0.8
        [HideInInspector] [NoScaleOffset] _Picture ("Photo of the ball", 2D) = "black" {}
        [HideInInspector] _Times ("Break, first back, gold back, last", Vector) = (0.95, 1.5, 1.95, 2.75)
        [HideInInspector] _Flight ("Seconds to come back, spread, top first, size", Vector) = (0.45, 2, 0, 1)
        [HideInInspector] _Light ("Grey, landing light, lines", Vector) = (0, 1, 0, 0)
        [HideInInspector] _Float ("Loose squares", Vector) = (1, 1, 1, 1)
        [HideInInspector] _EyeRight ("Eye right, distance", Vector) = (1, 0, 0, 10)
        [HideInInspector] _EyeUp ("Eye up, half size of the photo", Vector) = (0, 1, 0, 1)
        [HideInInspector] _EyeBack ("To the eye, radius", Vector) = (0, 0, -1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Picture);
            SAMPLER(sampler_Picture);

            CBUFFER_START(UnityPerMaterial)
                float4 _HoleColor;
                float4 _HoleLine;
                float _LineWidth;
                float4 _GreyColor;
                float4 _InsideColor;
                float4 _InsideLine;
                float4 _GoldColor;
                float4 _LandColor;
                float4 _LinesColor;
                float _LinesWidth;
                float _FlySize;
                float _Tumble;
                float _Swirl;
                float _Mode;
                float _Clock;
                float _Blink;
                float _BlinkSpeed;
                float4 _Times;
                float4 _Flight;
                float4 _Light;
                float4 _Float;
                float4 _EyeRight;
                float4 _EyeUp;
                float4 _EyeBack;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 middle     : NORMAL;      // middle of the cell, on a ball of radius 1
                float4 cell       : TEXCOORD0;   // x, y in the cell, kind (see ShopCells.Kind), chance
                float4 chance     : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 cell       : TEXCOORD0;
                float2 photo      : TEXCOORD1;
                float4 state      : TEXCOORD2;   // holes: how open. pieces: colour is back, light of the landing, gold, inside
            };

            // around an axis
            float3 Spin(float3 p, float3 axis, float angle)
            {
                float s = sin(angle), c = cos(angle);
                return p * c + cross(axis, p) * s + axis * dot(axis, p) * (1.0 - c);
            }

            Varyings Hole(Attributes IN)
            {
                Varyings OUT;
                float kind = round(IN.cell.z);
                float wave = sin(_Clock * _BlinkSpeed * (0.7 + 0.6 * IN.chance.x) * 6.2832 + IN.cell.w * 6.2832);
                float open = abs(kind - 2.0) < 0.5 ? smoothstep(0.0, 0.35, wave) * _Blink : 1.0;

                OUT.positionCS = open > 0.0 ? TransformObjectToHClip(IN.positionOS.xyz) : float4(0, 0, 0, 1);
                OUT.cell = IN.cell.xy;
                OUT.photo = 0.0;
                OUT.state = float4(open, 0, 0, 0);
                return OUT;
            }

            Varyings Piece(Attributes IN)
            {
                Varyings OUT;
                float kind = round(IN.cell.z);
                bool gold = abs(kind - 1.0) < 0.5;
                bool loose = kind > 2.5;
                float3 rest = IN.positionOS.xyz;
                float3 centre = IN.middle * 0.5;

                // when this piece is back in its place
                float order = IN.middle.y * 0.5 + 0.5;
                order = saturate(lerp(order, 1.0 - order, _Flight.z) * 0.88 + IN.cell.w * 0.12);
                float first = (gold ? _Times.z : _Times.y) + _Flight.x * 0.5;
                float land = lerp(first, gold ? _Times.w : lerp(_Times.z, _Times.w, 0.7), order);

                float gone = max(_Clock - _Times.x, 0.0);
                float back = saturate((_Clock - land + _Flight.x) / _Flight.x);
                back *= back;                                                  // slow, then it snaps into its place
                float out01 = 1.0 - exp(-gone * 6.0);

                // out: around twice the size of the ball, turning slowly around the light
                float far = lerp(1.0, _Flight.y * (0.72 + 0.62 * IN.chance.x), out01) + gone * 0.05;
                if (gold) far *= out01;                                        // they come out of the light
                float3 way = Spin(normalize(IN.middle + (IN.chance.yzw - 0.5) * 0.5 * out01), float3(0, 1, 0), gone * _Swirl * (0.6 + 0.8 * IN.chance.y));
                float3 place = lerp(way * 0.5 * far, centre, back);

                float3 axis = normalize(IN.chance.wxy - 0.5 + 0.001);
                float turn = (gone * 6.2832 * _Tumble * (0.4 + IN.chance.z)) * (1.0 - back);
                float size = lerp(1.0, gold ? _FlySize * 0.75 : _FlySize, out01 * (1.0 - back));

                // before: the loose squares float where ShopFlaws left them
                if (loose)
                {
                    int group = (int)kind - 3;
                    float before = 1.0 - out01;
                    place *= lerp(1.0, _Float[group], before);
                    size *= lerp(1.0, 0.86 * _Float[group], before);
                }
                if (gold && _Clock < _Times.x) size = 0.0;                     // still a hole
                float3 p = place + Spin((rest - centre) * size, axis, turn);
                OUT.positionCS = TransformObjectToHClip(p * _Flight.w);

                // the photo: where this point stands on the whole ball. The back of the ball uses the same picture, mirrored
                float3 q = mul((float3x3)GetObjectToWorldMatrix(), rest);
                float distance = _EyeRight.w, radius = _EyeBack.w;
                float depth = dot(q, _EyeBack.xyz);
                float edge = radius * radius / distance;
                depth = edge + abs(depth - edge);
                float2 seen = float2(dot(q, _EyeRight.xyz), dot(q, _EyeUp.xyz)) / (distance - depth);
                OUT.photo = seen * (distance / _EyeUp.w) * 0.992 * 0.5 + 0.5;

                float landed = saturate((_Clock - land) / 0.12);
                OUT.cell = IN.cell.xy;
                OUT.state.x = saturate((_Clock - land + 0.1) / 0.16);
                OUT.state.y = step(land, _Clock) * exp(-(_Clock - land) * 11.0) * _Light.y;
                OUT.state.z = gold ? 1.0 - landed : 0.0;
                OUT.state.w = saturate(gone * 10.0) * (1.0 - saturate((_Clock - land) / 0.35));
                return OUT;
            }

            Varyings vert(Attributes IN)
            {
                if (_Mode < 0.5) return Hole(IN);
                return Piece(IN);
            }

            // 1 on the border of the cell. Never thinner than a pixel
            float Border(float2 cell, float width)
            {
                float2 side = min(cell, 1.0 - cell);
                float2 pixel = max(fwidth(cell), 0.0001);
                float2 near = 1.0 - smoothstep(width, width + pixel * 1.2, side);
                return max(near.x, near.y);
            }

            half4 frag(Varyings IN, bool outside : SV_IsFrontFace) : SV_Target
            {
                if (_Mode < 0.5)
                {
                    clip(outside ? 1.0 : -1.0);
                    float3 hole = _HoleColor.rgb + _HoleLine.rgb * Border(IN.cell, _LineWidth);
                    return half4(hole, 1.0) * IN.state.x;
                }

                if (!outside)
                {
                    clip(IN.state.w - 0.01);
                    float3 inside = _InsideColor.rgb + _InsideLine.rgb * Border(IN.cell, 0.05);
                    inside = lerp(inside, _GoldColor.rgb * 0.8, IN.state.z);
                    return half4(inside, 1.0) * IN.state.w;
                }

                float4 c = SAMPLE_TEXTURE2D_LOD(_Picture, sampler_Picture, IN.photo, 0);
                float grey = dot(c.rgb, float3(0.2126, 0.7152, 0.0722));
                c.rgb = lerp(c.rgb, grey * _GreyColor.rgb, _Light.x * (1.0 - IN.state.x));
                c = lerp(c, float4(_GoldColor.rgb, 1.0), IN.state.z);
                c.rgb += _LandColor.rgb * IN.state.y * max(c.a, 0.35);
                c.rgb += _LinesColor.rgb * (Border(IN.cell, _LinesWidth) * _Light.z);
                return half4(c);
            }
            ENDHLSL
        }
    }
}
