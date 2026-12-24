// CodeVisual.hlsl: draws one frame of a Code-Visual film (the same picture as the HTML Code-Visual Studio).
// Used by CodeVisual.shader and by the small shaders the Unity window writes for your JS shots.
//
// Two steps, both are full-screen Blits into a RenderTexture (never drawn directly in the scene):
//   CELLS   one pixel = one character cell. rgb = colour of the video (or tint in r), a = brightness
//   GLYPHS  picks a character for every cell, colours it, then scanlines, text box, cut to black
//
// The maths work in the same numbers as the browser (sRGB), and are converted at the very end.
// UnityCG is used on purpose: it is what Graphics.Blit expects, in URP too.
#ifndef CODEVISUAL_INCLUDED
#define CODEVISUAL_INCLUDED

#include "UnityCG.cginc"

#define CV_ASPECT (16.0 / 9.0)
#define CV_CELLS_W 320.0
#define CV_CELLS_H 180.0
#define CV_ATLAS_X 16.0
#define CV_ATLAS_Y 13.0
#define CV_TEXT_X 80.0
#define CV_TEXT_Y 8.0

sampler2D _CvFrame;      // the baked frame, row 0 = top
float4 _CvFrameSize;     // x columns, y rows, z 1 = there is a picture, w extra light on the pulse (voice only)
sampler2D _CvCells;
sampler2D _CvAtlas;      // the characters, white on black
sampler2D _CvText;       // the overlay text, one pixel = one letter

float _CvSource;         // 0 code scene, 1 video, 2 image, 3 JS
float _CvScene;
float4 _CvGrid;          // x columns, y rows, z cell width, w cell height (in a 1280 x 720 screen)
float4 _CvTime;          // x time * speed, y clock, z beat, w fade
float4 _CvLook;          // x brightness, y contrast, z gamma, w saturation
float4 _CvLook2;         // x bloom, y scanlines, z edge boost, w invert
float4 _CvFx;            // x glitch tear, y wave, z max-pool, w direction glyphs
float4 _CvFx2;           // x source colours, y number of characters, z glitch binary, w black at the end
float4 _CvOut;           // x picture width in pixels, y 1 = convert to linear
float4 _CvStops[4];
float4 _CvBack;
float _CvRamp[80];       // character numbers in the atlas
float4 _CvExtraChars;    // | - / \ as atlas numbers
float4 _CvBinary;        // 0 1 as atlas numbers
float4 _CvTextBox;       // x left, y top, z width, w height (1280 x 720 screen). z = 0: no text
float4 _CvTextCell;      // x letter width, y line height, z letters per line, w alpha
float4 _CvTextInfo;      // x cursor column, y cursor line, z cursor on, w letter height

// ---------------------------------------------------------------- the same helpers as the HTML ("M")
float cv_fract(float x) { return x - floor(x); }
float cv_clamp(float x, float a, float b) { return max(a, min(b, x)); }
float cv_mix(float a, float b, float t) { return a + (b - a) * t; }
float cv_length(float x, float y) { return sqrt(x * x + y * y); }
// works with reversed edges too, like the HTML one
float cv_smoothstep(float e0, float e1, float x)
{
    float d = e1 - e0;
    float t = saturate((x - e0) / (d == 0.0 ? 1e-6 : d));
    return t * t * (3.0 - 2.0 * t);
}
float cv_pow(float x, float y)
{
    float p = pow(max(abs(x), 1e-12), y);
    return (x < 0.0 && fmod(abs(y), 2.0) == 1.0) ? -p : p;
}
float cv_mod(float a, float b) { return a - b * trunc(a / b); }
float cv_atan2(float y, float x) { return (x == 0.0 && y == 0.0) ? 0.0 : atan2(y, x); }
float cv_hash(float x, float y) { return cv_fract(sin(x * 127.1 + y * 311.7) * 43758.5453123); }
float cv_hash(float x) { return cv_hash(x, 0.0); }
float cv_min(float a, float b) { return min(a, b); }
float cv_min(float a, float b, float c) { return min(a, min(b, c)); }
float cv_max(float a, float b) { return max(a, b); }
float cv_max(float a, float b, float c) { return max(a, max(b, c)); }

// a hash that stays good on every graphics card (for the glitch only)
float cv_noise(float2 p)
{
    float3 q = frac(float3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

// ---------------------------------------------------------------- the 9 code scenes (x = brightness, y = tint)
float2 CvScene(int id, float u, float v, float t, float beat)
{
    float r = cv_length(u, v);
    float a = cv_atan2(v, u);

    if (id == 0)   // lab_blast_ascii
    {
        float win = max(abs(u + 0.72) - 0.52, abs(v + 0.05) - 0.42);
        float frame = cv_smoothstep(0.05, 0.0, abs(win));
        float blastR = 0.15 + cv_fract(t * 0.25) * 0.85 + beat * 0.18;
        float blast = cv_smoothstep(0.12, 0.0, abs(cv_length(u + 0.72, v + 0.05) - blastR)) * (win < 0.15 ? 1.0 : 0.25);
        float cab = max(abs(u - 0.55) - 0.34, abs(v - 0.05) - 0.56);
        float cabFrame = cv_smoothstep(0.05, 0.0, abs(cab));
        float crt = (abs(u - 0.55) < 0.22 && abs(v + 0.16) < 0.18) ? 0.45 + 0.35 * sin(v * 60.0 + t * 8.0) : 0.0;
        float ground = (v > 0.58 && (abs(sin(u * 12.0)) > 0.94 || abs(sin(v * 22.0)) > 0.92)) ? 0.28 : 0.0;
        return saturate(float2(frame * 0.8 + blast * 1.1 + cabFrame * 0.9 + crt + ground, blast * 0.95 + crt * 0.5));
    }
    if (id == 1)   // spark_ignition
    {
        float core = exp(-r * (6.0 - beat * 2.2)) * (0.9 + beat * 0.5);
        float ray = cv_pow(0.5 + 0.5 * cos(a * 12.0 + t * 1.6), 4.0) * cv_smoothstep(1.3, 0.05, r);
        float ring = cv_smoothstep(0.04, 0.0, abs(r - (0.25 + cv_fract(t * 0.55) * 0.9)));
        return saturate(float2(core + ray * 0.85 + ring * 0.9, core + ring));
    }
    if (id == 2)   // energy_seed
    {
        float core = exp(-r * (3.6 - beat * 0.9)) * (1.05 + beat * 0.35);
        float r1 = cv_smoothstep(0.065, 0.0, abs(r - (0.42 + 0.04 * sin(t * 2.2) + beat * 0.05)));
        float orbit = exp(-cv_length(u - cos(t * 1.8) * 0.62, v - sin(t * 1.8) * 0.36) * 9.0);
        return saturate(float2(core + r1 * 0.85 + orbit, core + orbit));
    }
    if (id == 3)   // crimson_eye
    {
        float gx = sin(t * 0.85) * 0.28, gy = cos(t * 0.62) * 0.14;
        float lidY = 0.44 * cos(clamp(u * 1.05, -1.55, 1.55));
        float lid = cv_smoothstep(0.05, 0.0, abs(abs(v) - lidY));
        float ir = cv_length(u - gx, v - gy);
        float iris = (abs(v) < lidY && ir < 0.36) ? 0.55 + 0.45 * sin(cv_atan2(v - gy, u - gx) * 18.0 - t * 3.0) : 0.0;
        return saturate(float2(lid + iris, lid * 0.8 + iris * 0.5));
    }
    if (id == 4)   // jellyfish
    {
        float domeR = cv_length((u - sin(t * 0.9) * 0.25) / 0.52, (v + 0.08) / 0.38);
        float dome = v < 0.06 ? cv_smoothstep(0.14, 0.0, abs(domeR - 0.95)) * 0.9 : 0.0;
        float tent = 0.0;
        for (int i = -3; i <= 3; i++)
        {
            float sway = sin(v * 7.0 - t * 3.4 + i) * 0.12;
            tent = max(tent, cv_smoothstep(0.03, 0.0, abs(u - (i * 0.12 + sway))) * (v > -0.02 ? 0.8 : 0.0));
        }
        return float2(saturate(dome + tent), tent);
    }
    if (id == 5)   // spiderlings
    {
        float body = cv_smoothstep(0.22, 0.14, cv_length(u - sin(t * 0.7) * 0.35, v - cos(t * 0.9) * 0.18));
        float ground = cv_smoothstep(0.03, 0.0, abs(v - 0.65)) * 0.4;
        return float2(saturate(body + ground + beat * 0.2), body);
    }
    if (id == 6)   // void_rings
    {
        float z = 1.0 / (r + 0.16);
        float rings = cv_smoothstep(0.18, 0.0, abs(cv_fract(z * 0.55 - t * 0.85) - 0.5));
        return float2(saturate(rings * (0.85 + beat * 0.35)), rings);
    }
    if (id == 7)   // thermal_wave
    {
        float heat = cv_smoothstep(0.95, -0.65, v + 0.25 * sin(u * 3.5 + t * 2.4));
        return float2(saturate(heat * (0.65 + 0.35 * sin(u * 10.0 + t * 3.0))), heat);
    }
    // human_silhouette
    float head = cv_smoothstep(0.24, 0.19, cv_length(u * 1.15, (v + 0.28) * 0.92));
    float scan = cv_smoothstep(0.14, 0.0, abs(v - (cv_fract(t * 0.35) * 2.2 - 1.1)));
    float grain = cv_noise(float2(u * 40.0 + 200.0 + floor(t * 24.0) * 7.0, v * 40.0 + 100.0));
    return float2(saturate(head * (0.5 + scan * 0.5) + grain * 0.16), scan);
}

#ifdef CODEVISUAL_JS
float2 CvCustom(float u, float v, float t, float beat);   // written by the Unity window from your JS
#endif

// ---------------------------------------------------------------- shared
struct CvVaryings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

CvVaryings CvVert(appdata_img v)
{
    CvVaryings o;
    o.pos = UnityObjectToClipPos(v.vertex);
    o.uv = v.texcoord;
    return o;
}

float CvLum(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }

// ---------------------------------------------------------------- STEP 1: CELLS
float4 CvCellsFrag(CvVaryings i) : SV_Target
{
    float c = floor(i.uv.x * CV_CELLS_W);
    float r = floor(i.uv.y * CV_CELLS_H);
    float cols = _CvGrid.x, rows = _CvGrid.y;
    if (c >= cols || r >= rows) return 0;

    float2 at = float2((c + 0.5) / cols, (r + 0.5) / rows);

    // wave: the rows sway. glitch: groups of rows jump sideways for a moment (more on a beat)
    float shift = _CvFx.y * 0.06 * sin(at.y * 18.0 + _CvTime.x * 3.0);
    if (_CvFx.x > 0.001)
    {
        float tick = floor(_CvTime.x * 12.0);
        float band = floor(r / 3.0);
        if (cv_noise(float2(band + 3.0, tick + 11.0)) > 1.0 - _CvFx.x * (0.3 + 0.7 * _CvTime.z))
            shift += (cv_noise(float2(tick + 5.0, band + 17.0)) - 0.5) * 0.25;
    }
    at.x += shift;

    if (_CvSource > 0.5 && _CvSource < 2.5)
    {
        if (_CvFrameSize.z < 0.5 || at.x < 0.0 || at.x >= 1.0) return 0;

        // every baked pixel inside this cell: keep the brightest (thin neon lines survive) or the average
        float2 size = _CvFrameSize.xy;
        float2 step2 = size / float2(cols, rows);
        float2 from = float2(at.x * cols - 0.5, r) * step2;
        int nx = (int)clamp(ceil(step2.x - 0.001), 1.0, 8.0);
        int ny = (int)clamp(ceil(step2.y - 0.001), 1.0, 8.0);
        float4 best = float4(0, 0, 0, -1);
        float3 sum = 0;
        for (int y = 0; y < ny; y++)
            for (int x = 0; x < nx; x++)
            {
                float2 p = floor(from + step2 * float2((x + 0.5) / nx, (y + 0.5) / ny));
                float3 col = tex2Dlod(_CvFrame, float4((p + 0.5) / size, 0, 0)).rgb;
                float l = CvLum(col);
                sum += col;
                if (l > best.a) best = float4(col, l);
            }
        if (_CvFx.z < 0.5) { best.rgb = sum / (nx * ny); best.a = CvLum(best.rgb); }
        return best;
    }

    float u = (at.x * 2.0 - 1.0) * CV_ASPECT;
    float v = at.y * 2.0 - 1.0;
#ifdef CODEVISUAL_JS
    float2 res = CvCustom(u, v, _CvTime.x, _CvTime.z);
#else
    float2 res = CvScene((int)(_CvScene + 0.5), u, v, _CvTime.x, _CvTime.z);
#endif
    return float4(res.y, 0, 0, res.x);
}

// ---------------------------------------------------------------- STEP 2: GLYPHS
float4 CvCell(float c, float r)
{
    return tex2Dlod(_CvCells, float4((c + 0.5) / CV_CELLS_W, (r + 0.5) / CV_CELLS_H, 0, 0));
}

// how much of the character covers this point. local = 0..1 in the letter box, y down
float CvGlyph(float index, float2 local, float widthOnScreen)
{
    float lod = max(0.0, log2(40.0 / max(widthOnScreen, 1.0)) - 0.35);
    float margin = 0.5 * exp2(ceil(lod)) / 40.0;
    local = clamp(local, float2(margin, margin * 0.6), 1.0 - float2(margin, margin * 0.6));
    float ax = fmod(index, CV_ATLAS_X);
    float ay = floor(index / CV_ATLAS_X);
    float2 uv = float2((ax + local.x) / CV_ATLAS_X, 1.0 - (ay + local.y) / CV_ATLAS_Y);
    return tex2Dlod(_CvAtlas, float4(uv, 0, lod)).r;
}

float3 CvGradient(float t)
{
    float x = saturate(t) * 3.0;
    if (x < 1.0) return lerp(_CvStops[0].rgb, _CvStops[1].rgb, x);
    if (x < 2.0) return lerp(_CvStops[1].rgb, _CvStops[2].rgb, x - 1.0);
    return lerp(_CvStops[2].rgb, _CvStops[3].rgb, x - 2.0);
}

float4 CvGlyphsFrag(CvVaryings i) : SV_Target
{
    float2 px = float2(i.uv.x, 1.0 - i.uv.y) * float2(1280.0, 720.0);
    float3 color = _CvBack.rgb;

    float cols = _CvGrid.x, rows = _CvGrid.y;
    float2 cell = _CvGrid.zw;
    float2 g = float2(px.x, px.y - (720.0 - rows * cell.y) * 0.5) / cell;
    float c = floor(g.x), r = floor(g.y);
    float beat = _CvTime.z;

    if (c >= 0.0 && c < cols && r >= 0.0 && r < rows)
    {
        float4 s = CvCell(c, r);
        float lum = s.a, tint = s.r, mag = 0.0, gx = 0.0, gy = 0.0;
        bool picture = _CvSource > 0.5 && _CvSource < 2.5;

        if (picture)
        {
            if (_CvLook2.w > 0.5) lum = 1.0 - lum;
            if ((_CvLook2.z > 0.01 || _CvFx.w > 0.5) && c > 0.0 && c < cols - 1.0 && r > 0.0 && r < rows - 1.0)
            {
                gx = CvCell(c + 1.0, r).a - CvCell(c - 1.0, r).a;
                gy = CvCell(c, r + 1.0).a - CvCell(c, r - 1.0).a;
                mag = cv_length(gx, gy);
                if (_CvLook2.z > 0.01) lum = saturate(lum + mag * _CvLook2.z * 0.85);
            }
            tint = lum;
        }

        lum *= 1.0 + _CvFrameSize.w * beat;
        lum = saturate(((lum - 0.5) * _CvLook.y + 0.5 + _CvLook.x) * _CvTime.w);
        if (_CvLook.z != 1.0) lum = pow(max(lum, 1e-5), 1.0 / max(_CvLook.z, 0.05));

        if (lum > 0.03)
        {
            float count = _CvFx2.y;
            float ch = _CvRamp[(int)min(count - 1.0, floor(lum * count))];

            if (_CvFx.w > 0.5 && picture && mag > 0.24)
            {
                float deg = fmod(cv_atan2(gy, gx) * 57.29578 + 360.0, 180.0);
                ch = (deg < 22.0 || deg >= 158.0) ? _CvExtraChars.x
                   : (deg >= 68.0 && deg < 112.0) ? _CvExtraChars.y
                   : (deg < 68.0) ? _CvExtraChars.z : _CvExtraChars.w;
            }
            else if (_CvFx2.z > 0.5 && beat > 0.28 && cv_noise(float2(c + floor(_CvTime.y * 30.0), r)) > 0.85)
                ch = cv_noise(float2(c, r + floor(_CvTime.y * 30.0))) > 0.5 ? _CvBinary.y : _CvBinary.x;

            float3 ink;
            if (_CvFx2.x > 0.5 && picture)
            {
                float l = CvLum(s.rgb);
                ink = saturate(saturate(l + (s.rgb - l) * _CvLook.w) * (1.0 + _CvLook2.x * 0.4 + beat * 0.2));
            }
            else ink = CvGradient(tint * 0.55 + lum * 0.45);

            float cover = CvGlyph(ch, float2(g.x - c, g.y - r), cell.x * _CvOut.x / 1280.0);
            color = lerp(color, ink, cover * saturate(0.32 + lum * 0.8));
        }
    }

    // scanlines: 2 dark lines out of 4
    if (_CvLook2.y > 0.01 && fmod(px.y, 4.0) < 2.0) color *= 1.0 - _CvLook2.y * 0.45;

    color *= 1.0 - _CvFx2.w;   // cut to black

    // text box
    if (_CvTextBox.z > 0.0)
    {
        float2 b = px - _CvTextBox.xy;
        if (b.x >= 0.0 && b.y >= 0.0 && b.x < _CvTextBox.z && b.y < _CvTextBox.w)
        {
            float alpha = _CvTextCell.w;
            color = lerp(color, float3(0.016, 0.024, 0.047), 0.85 * alpha);
            float edge = min(min(b.x, b.y), min(_CvTextBox.z - b.x, _CvTextBox.w - b.y));
            if (edge < 1.5) color = lerp(color, float3(0.13, 0.55, 0.28), 0.8 * alpha);

            float2 t = float2((b.x - (_CvTextBox.z - _CvTextCell.x * _CvTextCell.z) * 0.5) / _CvTextCell.x, (b.y - 11.0) / _CvTextCell.y);
            float2 k = floor(t);
            if (k.x >= 0.0 && k.x < CV_TEXT_X && k.y >= 0.0 && k.y < CV_TEXT_Y)
            {
                float2 local = float2(t.x - k.x, (t.y - k.y - 0.5) * _CvTextCell.y / _CvTextInfo.w + 0.5);
                float code = floor(tex2Dlod(_CvText, float4((k + 0.5) / float2(CV_TEXT_X, CV_TEXT_Y), 0, 0)).r * 255.0 + 0.5);
                float cover = 0.0;
                if (local.y >= 0.0 && local.y < 1.0)
                {
                    if (code > 0.5) cover = CvGlyph(code - 1.0, local, _CvTextCell.x * _CvOut.x / 1280.0);
                    if (_CvTextInfo.z > 0.5 && k.x == _CvTextInfo.x && k.y == _CvTextInfo.y && local.y > 0.08 && local.y < 0.9) cover = 1.0;
                }
                color = lerp(color, float3(1, 1, 1), cover * alpha);
            }
        }
    }

    color = saturate(color);
    if (_CvOut.y > 0.5)
        color = color <= 0.04045 ? color / 12.92 : pow((color + 0.055) / 1.055, 2.4);
    return float4(color, 1.0);
}
#endif
