// HubGravityShaft: the purple column that marks where gravity can be flipped.
// USE IT ON: Unity's default Cylinder (the GravityShaft script scales it).
//   sides = faint vertical light lines + rings that slowly rise
//   top and bottom caps = one bright ring on the floor and one on the ceiling
// All the movement is in the shader: no particles, no script.
Shader "Elemento/HubGravityShaft"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (1.4, 0.35, 2.4, 1)

        [Header(Vertical lines)]
        _LineCount ("Number Of Lines", Float) = 12
        _LineWidth ("Line Width (world units)", Range(0.01, 0.3)) = 0.05
        _LineStrength ("Line Strength", Range(0, 1)) = 0.12

        [Header(Rising rings)]
        _RingSpacing ("Distance Between Rings (world units)", Float) = 4
        _RingSpeed ("Rise Speed (units per second)", Float) = 1.5
        _RingWidth ("Ring Width (world units)", Range(0.01, 0.5)) = 0.08
        _RingStrength ("Ring Strength", Range(0, 1)) = 0.35

        [Header(Floor and ceiling rings)]
        _CapWidth ("End Ring Width (world units)", Range(0.05, 1)) = 0.3
        _CapStrength ("End Ring Strength", Range(0, 2)) = 1

        [Header(Dark hub)]
        _ZoneLight ("Zone Light (-1 = the light of the scene)", Range(-1, 2)) = -1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _LineCount;
                float _LineWidth;
                float _LineStrength;
                float _RingSpacing;
                float _RingSpeed;
                float _RingWidth;
                float _RingStrength;
                float _CapWidth;
                float _CapStrength;
                float _ZoneLight;
            CBUFFER_END

            // Globals of the dark hub (HubLightDirector). _ElementoDark never set = 0 = the shaft looks as always.
            float _ElementoDark;
            float4 _ElementoDarkWorld;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float capness : TEXCOORD1;   // 1 on the top and bottom caps, 0 on the side
                float3 scale : TEXCOORD2;    // size of the object in world units
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.positionOS = v.positionOS.xyz;
                o.capness = abs(v.normalOS.y);
                o.scale = float3(length(unity_ObjectToWorld._m00_m10_m20),
                                 length(unity_ObjectToWorld._m01_m11_m21),
                                 length(unity_ObjectToWorld._m02_m12_m22));
                return o;
            }

            // a soft line: 1 in the middle, 0 further than "width" from it
            float Band(float dist, float width)
            {
                float soft = max(fwidth(dist), 0.001);
                return 1.0 - smoothstep(width * 0.5, width * 0.5 + soft, abs(dist));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float light = 0;

                if (i.capness > 0.5)
                {
                    // the cylinder's radius is 0.5 in object space
                    float inward = (0.5 - length(i.positionOS.xz)) * i.scale.x;
                    light = Band(inward - _CapWidth * 0.5, _CapWidth) * _CapStrength;
                }
                else
                {
                    // vertical lines, evenly spread around the column
                    float turn = atan2(i.positionOS.z, i.positionOS.x) / 6.2831853;
                    float cell = frac(turn * _LineCount) - 0.5;
                    float around = cell * (3.14159265 * i.scale.x) / max(_LineCount, 1.0);
                    // (fwidth jumps at the atan2 seam: a plain falloff avoids a bright stripe there)
                    light += saturate(1.0 - abs(around) / _LineWidth) * _LineStrength;

                    // rings rising (the height in world units, measured from the floor)
                    float height = (i.positionOS.y + 1.0) * i.scale.y;
                    float spacing = max(_RingSpacing, 0.1);
                    float toRing = (frac((height - _Time.y * _RingSpeed) / spacing) - 0.5) * spacing;
                    light += saturate(1.0 - abs(toRing) / _RingWidth) * _RingStrength;
                }

                // dark hub: as dim as the world around it
                if (_ElementoDark > 0.5)
                    light *= _ZoneLight < 0.0 ? _ElementoDarkWorld.x : _ZoneLight;

                return half4(_Color.rgb * light, 1);
            }
            ENDHLSL
        }
    }
}
