// ShellShatter: the broken shell of the ball flying off in pieces.
// The mesh is built by ShellShatter.cs (a sphere cut into pieces). ALL the movement is done here, in the vertex shader,
// from one number: "Age" (seconds since the break). So 24 pieces cost one draw call and no physics.
Shader "Elemento/Tutorial/ShellShatter"
{
    Properties
    {
        [HDR] _Color ("Edge Color (HDR)", Color) = (3, 2.1, 0.5, 1)
        [HDR] _GlassColor ("Glass Color (dark)", Color) = (0.02, 0.012, 0.035, 1)
        _GlassAlpha ("Glass Opacity", Range(0, 1)) = 0.85
        _EdgeSharp ("Edge Sharpness", Range(1, 12)) = 3
        _Glint ("Glint when a Piece Turns", Range(0, 6)) = 2.5

        [Header(Movement)]
        _Speed ("Start Speed (units per second)", Float) = 16
        _Drag ("Air Drag (more = they stop sooner)", Range(0.1, 8)) = 2.6
        _Gravity ("Gravity", Float) = 2.5
        _Spin ("Spin (turns per second)", Float) = 1.6
        _Life ("Life (seconds)", Float) = 2.6
        _Age ("Age (seconds, written by the script)", Float) = 0.15
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+15" "IgnoreProjector" = "True" }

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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _GlassColor;
                float _GlassAlpha;
                float _EdgeSharp;
                float _Glint;
                float _Speed;
                float _Drag;
                float _Gravity;
                float _Spin;
                float _Life;
                float _Age;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 edge       : TEXCOORD0;   // x = 1 on the border of the piece, y = a random number of the piece
                float3 middle     : TEXCOORD1;   // the middle of the piece
                float3 axis       : TEXCOORD2;   // the axis it spins around
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 edge       : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 viewWS     : TEXCOORD2;
            };

            float3 Turn(float3 v, float3 axis, float angle)
            {
                float s, c;
                sincos(angle, s, c);
                return v * c + cross(axis, v) * s + axis * dot(axis, v) * (1.0 - c);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float random = IN.edge.y;

                // air drag: they fly off very fast, then almost hang in the air
                float glide = (1.0 - exp(-_Drag * _Age)) / _Drag;
                float angle = _Spin * 6.2831853 * (0.3 + random) * glide * 2.0;

                float3 outward = normalize(IN.middle);
                float3 local = Turn(IN.positionOS.xyz - IN.middle, IN.axis, angle);
                float3 posOS = IN.middle + local + outward * (_Speed * (0.35 + 0.9 * random) * glide);

                float3 posWS = TransformObjectToWorld(posOS);
                posWS.y -= 0.5 * _Gravity * _Age * _Age;

                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.edge = IN.edge;
                OUT.normalWS = TransformObjectToWorldDir(Turn(outward, IN.axis, angle));
                OUT.viewWS = GetCameraPositionWS() - posWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float left = saturate(1.0 - _Age / max(_Life, 0.01));
                float fade = smoothstep(0.0, 0.35, left);

                // the borders are still hot, and cool down
                float edge = pow(saturate(IN.edge.x), _EdgeSharp);
                float3 rgb = _Color.rgb * edge * (0.25 + 1.5 * left * left);

                // a flash of light each time a piece faces the camera while it spins
                float facing = abs(dot(normalize(IN.normalWS), normalize(IN.viewWS)));
                rgb += _Color.rgb * pow(facing, 24.0) * _Glint * left * 0.25;

                rgb += _GlassColor.rgb;
                float alpha = saturate(_GlassAlpha + edge * 0.5);
                return half4(rgb * fade, alpha * fade);
            }
            ENDHLSL
        }
    }
}
