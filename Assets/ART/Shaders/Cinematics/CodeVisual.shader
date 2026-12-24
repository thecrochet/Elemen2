// Elemento/Cinematics/CodeVisual: turns a Code-Visual film into characters (see CodeVisual.hlsl).
// CodeVisualRenderer runs it with Graphics.Blit. You never put it on a material yourself.
Shader "Elemento/Cinematics/CodeVisual"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            Name "Cells"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CvVert
            #pragma fragment CvCellsFrag
            #include "CodeVisual.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Glyphs"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CvVert
            #pragma fragment CvGlyphsFrag
            #include "CodeVisual.hlsl"
            ENDHLSL
        }
    }
}
