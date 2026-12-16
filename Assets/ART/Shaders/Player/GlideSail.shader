// GlideSail: the airy tech sail above the gliding ball (no textures, everything drawn by math).
//
//   - almost clear glass in the middle, brighter at grazing angles (fresnel rim)
//   - a fine wireframe grid + a glowing border (the "techy" part)
//   - a scan line sweeping tip to tip
//   - a light reflection: the scene's reflection probe / sky, plus a fake studio streak that always
//     shows (even in a pitch-black level), plus a glint from the main light
//   - unfolds from the middle outwards with _Open
//
// _SailColor and _Open are set every frame by the GlideSail script (from the ball's skin).
// Everything else is yours to tune on the material M_GlideSail.
Shader "Elemento/Player/GlideSail"
{
    Properties
    {
        [Header(Set by the GlideSail script)]
        [HDR] _SailColor ("Sail Color (set from the ball skin)", Color) = (1.6, 1.9, 2.0, 1)
        _Open ("Open (animated by the script)", Range(0, 1)) = 1

        [Header(Glass)]
        _FillOpacity ("Fill Opacity (middle of the cloth)", Range(0, 1)) = 0.07
        _FillTint ("Fill Tint (multiplies the sail color)", Color) = (0.55, 0.75, 1, 1)
        _RimOpacity ("Rim Opacity (grazing angles)", Range(0, 1)) = 0.45
        _FresnelPower ("Rim Power", Range(0.5, 8)) = 2.5

        [Header(Tech Grid)]
        _GridAcross ("Grid Lines Tip to Tip", Float) = 12
        _GridAlong ("Grid Lines Front to Back", Float) = 6
        _GridWidth ("Grid Line Width", Range(0.005, 0.3)) = 0.06
        _GridStrength ("Grid Brightness", Range(0, 3)) = 0.7
        _EdgeWidth ("Border Width", Range(0.005, 0.3)) = 0.05
        _EdgeStrength ("Border Brightness", Range(0, 6)) = 2.4
        _ScanSpeed ("Scan Line Speed (sweeps per second)", Float) = 1.2
        _ScanStrength ("Scan Line Brightness", Range(0, 3)) = 0.9

        [Header(Reflection)]
        _ReflectionStrength ("Scene Reflection (probe / sky)", Range(0, 2)) = 0.35
        _Smoothness ("Smoothness", Range(0, 1)) = 0.85
        _StreakStrength ("Studio Streak (always visible)", Range(0, 2)) = 0.6
        _StreakSharpness ("Studio Streak Sharpness", Range(1, 32)) = 10
        _GlintStrength ("Main Light Glint", Range(0, 4)) = 1.2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Sail"
            Tags { "LightMode" = "UniversalForward" }

            // premultiplied: the glowing parts add light even where the glass is almost clear
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _SailColor;
                float _Open;

                float _FillOpacity;
                float4 _FillTint;
                float _RimOpacity;
                float _FresnelPower;

                float _GridAcross;
                float _GridAlong;
                float _GridWidth;
                float _GridStrength;
                float _EdgeWidth;
                float _EdgeStrength;
                float _ScanSpeed;
                float _ScanStrength;

                float _ReflectionStrength;
                float _Smoothness;
                float _StreakStrength;
                float _StreakSharpness;
                float _GlintStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                return OUT;
            }

            // 1 on a grid line, 0 between lines (anti-aliased, stays thin at any distance)
            float GridLines(float2 uv)
            {
                float2 g = uv * float2(_GridAcross, _GridAlong);
                float2 distanceToLine = 0.5 - abs(frac(g) - 0.5);
                float2 pixel = fwidth(g);
                float2 halfWidth = _GridWidth * 0.5 + pixel * 0.75;
                float2 lines = 1.0 - smoothstep(halfWidth - pixel, halfWidth + pixel, distanceToLine);
                return max(lines.x, lines.y);
            }

            float4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                // two-sided cloth: the normal always faces the camera
                if (dot(N, V) < 0.0) N = -N;

                float nDotV = saturate(dot(N, V));
                float fresnel = pow(1.0 - nDotV, _FresnelPower);

                float2 uv = IN.uv;
                float3 sail = _SailColor.rgb;

                // unfold: the cloth appears from the middle out to the tips
                float fromMiddle = abs(uv.x * 2.0 - 1.0);
                float reveal = saturate((_Open * 1.15 - fromMiddle) / 0.15);
                float fade = smoothstep(0.0, 0.25, _Open) * reveal;

                // tech grid + border
                float grid = GridLines(uv);
                float edgeDistance = min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y));
                float edge = 1.0 - smoothstep(_EdgeWidth * 0.35, _EdgeWidth, edgeDistance);

                // scan line sweeping tip to tip
                float scanPosition = frac(_Time.y * _ScanSpeed);
                float scan = exp(-pow((uv.x - scanPosition) * 14.0, 2.0));

                // reflection
                float3 R = reflect(-V, N);
                float3 sceneReflection = GlossyEnvironmentReflection(R, 1.0 - _Smoothness, 1.0) * _ReflectionStrength;

                // fake studio light: a bright horizontal band in the reflected direction.
                // It slides over the cloth as it flutters, so the sail always looks glossy.
                float streak = pow(saturate(1.0 - abs(R.y - 0.35) * 2.0), _StreakSharpness) * _StreakStrength;

                Light mainLight = GetMainLight();
                float3 H = normalize(mainLight.direction + V);
                float glint = pow(saturate(dot(N, H)), exp2(10.0 * _Smoothness + 1.0)) * _GlintStrength;
                float3 glintColor = mainLight.color * glint;

                // colour (already "premultiplied": this is the light the sail adds)
                float3 color = sail * _FillTint.rgb * (_FillOpacity + fresnel * _RimOpacity)
                             + sail * (grid * _GridStrength + edge * _EdgeStrength)
                             + sail * scan * _ScanStrength * (0.35 + grid)
                             + (sceneReflection + glintColor) * (0.4 + fresnel)
                             + lerp(float3(1, 1, 1), sail, 0.5) * streak * (0.3 + fresnel);

                // how much the sail hides what is behind it
                float alpha = _FillOpacity + fresnel * _RimOpacity + grid * _GridStrength * 0.25 + edge * 0.6 + streak * 0.2;
                alpha = saturate(alpha);

                return float4(color * fade, alpha * fade);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
