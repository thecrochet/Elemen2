// The shape and the colors of the OVERHEAT eye wall (used by HeatBossWall.shader).
// Every block is one box of ONE mesh. The mesh never changes: this code places each box, on the graphics card.
// The numbers that move (eye height, opening, clock) come from the HeatEyeWall script.
//
// Kinds of boxes: 0 wall block, 1 frame of the slot (becomes the lips), 2 tooth, 3 leaning block, 4 flying cube, 5 end of the slot,
//                 6 block of a sliding row, 7 brick between the lips and the top of the eye section
// WHAT YOU SEE IS WHAT KILLS: each row (6) stands at its own offset, and the eye section (1, 2, 5, 7) at _EyeX. Both are sent by
// HeatEyeWall, which answers the kill with the same numbers. If you change HeatBand or the cut of the rows here, change it there too.
// Kinds 3 and 4 go past the edge, but BEHIND the ball (positive z). Kind 0 is always behind the rows.
#ifndef HEAT_BOSS_WALL_INCLUDED
#define HEAT_BOSS_WALL_INCLUDED

#define HEAT_FRAME 0.62   // thickness of the frame (HeatEyeWallMesh.FrameHeight)

float3x3 HeatRotation(float3 a)
{
    float3 s = sin(a), c = cos(a);
    float3x3 rx = float3x3(1.0, 0.0, 0.0, 0.0, c.x, -s.x, 0.0, s.x, c.x);
    float3x3 ry = float3x3(c.y, 0.0, s.y, 0.0, 1.0, 0.0, -s.y, 0.0, c.y);
    float3x3 rz = float3x3(c.z, -s.z, 0.0, s.z, c.z, 0.0, 0.0, 0.0, 1.0);
    return mul(rz, mul(ry, rx));
}

float HeatHash(float n) { return frac(sin(n * 91.345) * 47453.545); }
float HeatHash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.545); }

// half height of the eye section, frame included: its real opening at the front
float HeatBand() { return lerp(_SlotHalf, _JawOpen, _Open) + HEAT_FRAME; }

// half height of the hole at this x (0 = the front of the eye section)
float HeatHole(float x)
{
    float t = saturate((x + _SlotLength) / _SlotLength);
    return lerp(_SlotHalf, lerp(0.5, _JawOpen, t), _Open);
}

void HeatPlace(float3 corner, float3 normal, float4 center, float4 size, float4 extra,
               out float3 position, out float3 outNormal, out float3 onBox, out float3 halfBox)
{
    float kind = center.w, seed = size.w;
    float3 c = center.xyz, s = size.xyz, turn = float3(0.0, 0.0, 0.0);
    float r1 = HeatHash(seed), r2 = HeatHash(seed + 3.7), r3 = HeatHash(seed + 7.9);
    float rage = 0.35 + 0.65 * _Rage;

    if (kind < 0.5)
    {
        // WALL: fixed, behind the rows. A block that leaves the screen at the bottom comes back at the top.
        c.y -= _ChunkHeight * floor((c.y - _ViewY) / _ChunkHeight + 0.5);
        c.z += sin(_Clock * (0.6 + r1) + r2 * 6.283) * 0.35 * rage;   // breathing, only in depth

        // it makes room for the eye: the blocks around the hole shrink and sink into the wall
        float hole = HeatHole(c.x + s.x * 0.25 - _EyeX) + 0.15;
        float over = hole + s.y * 0.5 - abs(c.y - _EyeY);
        float inside = saturate(c.x + s.x * 0.5 - _EyeX + _SlotLength + 0.7);
        float keep = 1.0 - saturate(over / (s.y * 0.5)) * inside;
        s *= keep;
        c.z += (1.0 - keep) * 2.0;
    }
    else if (kind < 1.5)
    {
        // FRAME: a straight slot when calm, two lips when the mouth opens
        float slope = (HeatHole(c.x + 0.5) - HeatHole(c.x - 0.5));
        c.y = _EyeY + extra.y * (HeatHole(c.x) + s.y * 0.5);
        turn.z = extra.y * atan2(slope, 1.0);
        c.z += sin(_Clock * 3.0 + seed) * 0.12 * _Rage;
        c.x = min(c.x, -0.5 * (abs(cos(turn.z)) * s.x + abs(sin(turn.z)) * s.y)) + _EyeX;   // a turned lip stays behind the edge
    }
    else if (kind < 2.5)
    {
        // TEETH: hidden when calm
        float grow = smoothstep(0.15, 1.0, _Open);
        float bite = 0.12 * sin(_Clock * 5.0 + extra.x * 9.0) * _Rage;
        s *= float3(grow, grow, grow);
        c.y = _EyeY + extra.y * (HeatHole(c.x) - s.y * (0.32 + bite));
        turn.z = -extra.y * 0.2;
        c.x += _EyeX;
    }
    else if (kind < 3.5)
    {
        // LEANING BLOCKS: above and below the eye, over the player but behind him
        float up = c.y + sign(c.y) * _Open * 2.5;
        float lean = pow(saturate((abs(up) - 4.0) / 16.0), 1.15) * _Lean * (c.y > 0.0 ? 1.0 : 0.45);
        c.y = _EyeY + up + sin(_Clock * (0.5 + r1) + seed) * 0.25;
        c.x += lean + sin(_Clock * (0.4 + r2) + seed * 2.0) * 0.3 * rage;
        turn = (float3(r1, r2, r3) - 0.5) * 1.3 + 0.12 * sin(_Clock * (0.7 + r2) + seed) * rage;
    }
    else if (kind < 4.5)
    {
        // FLYING CUBES: they peel off the front, tumble and shrink
        float t = frac(_Clock * (0.07 + 0.12 * r1) + r2);
        c.y -= _ChunkHeight * floor((c.y - _ViewY) / _ChunkHeight + 0.5);
        c.x = lerp(-1.5, _CubeReach * (0.6 + 0.4 * r3), t);
        c.y += (r1 - 0.4) * 5.0 * t;
        s *= smoothstep(0.0, 0.08, t) * pow(1.0 - t, 0.6);
        turn = float3(r1, r2, r3) * 6.283 + _Clock * (float3(r2, r3, r1) - 0.3) * 1.6;
    }
    else if (kind < 5.5)
    {
        // ENDS OF THE SLOT: the right one slides into the lips when the mouth opens. It never leaves the eye section.
        float outer = extra.x > 0.5 ? HeatBand() : (_SlotHalf + HEAT_FRAME) * lerp(1.0, 0.6, _Open);
        float inner = extra.x > 0.5 ? outer * saturate(_Open * 1.6) : 0.0;
        s *= step(0.001, outer - inner);
        s.y = outer - inner;
        c.y = _EyeY + extra.y * (outer + inner) * 0.5;
        c.x += _EyeX;
    }
    else if (kind < 6.5)
    {
        // ROWS: fixed in height, they slide by whole steps. The front face stands exactly at the offset of the row.
        c.y -= _ChunkHeight * floor((c.y - _ViewY) / _ChunkHeight + 0.5);

        // the eye section takes the place of what is at its height (HeatEyeWall.VisiblePart does the same cut)
        float low = c.y - s.y * 0.5, high = c.y + s.y * 0.5;
        if (c.y > _EyeY) low = max(low, _EyeY + HeatBand());
        else high = min(high, _EyeY - HeatBand());
        s *= step(0.001, high - low);
        s.y = max(high - low, 0.0);
        c.y = (low + high) * 0.5;

        // small turns, the same for the whole row. It moves back by what the turn pushes forward (0.06 at most), so it never crosses the edge.
        float a = HeatHash(extra.x + 0.5), b = HeatHash(extra.x + 20.5);
        turn = _Tilt * float3((a - 0.5) * 0.24, 0.025 * sin(_Clock * (1.1 + a) + b * 6.283), 0.018 * sin(_Clock * (1.4 + b) + a * 6.283));
        c.x += LOAD_TEXTURE2D_LOD(_RowOffsets, int2(extra.x + 0.5, 0), 0).r - abs(turn.z) * s.y * 0.5 - abs(turn.y) * 1.8;
        c.z += sin(_Clock * (0.6 + a) + b * 6.283) * 0.12 * rage;
    }
    else
    {
        // BRICKS: they fill the eye section between the lips and its top (or its bottom), in 3 layers
        float outer = HeatBand(), layer = max(_JawOpen, 2.0) / 3.0;
        float lip = HeatHole(c.x) + HEAT_FRAME * 0.5;
        float top = outer - layer * extra.x;
        float bottom = extra.x > 1.5 ? lip : max(top - layer, lip);
        s *= step(0.001, top - bottom);
        s.y = max(top - bottom, 0.0);
        c.y = _EyeY + extra.y * (top + bottom) * 0.5;
        c.x += _EyeX;
    }

    float3x3 rotation = HeatRotation(turn);
    onBox = corner * s;
    halfBox = s * 0.5;
    position = c + mul(rotation, onBox);
    outNormal = mul(rotation, normal);
}

float HeatLine(float d, float width)
{
    float a = fwidth(d) + 0.0001;
    return 1.0 - smoothstep(width, width + a * 1.5, d);
}

// faceNormal = the side of the BOX (before it turns)
float3 HeatColor(float3 onBox, float3 halfBox, float3 faceNormal, float3 position, float heat, float seed, float behind)
{
    float3 n = abs(faceNormal);
    float2 p = n.x > 0.5 ? onBox.zy : (n.y > 0.5 ? onBox.xz : onBox.xy);
    float2 h = n.x > 0.5 ? halfBox.zy : (n.y > 0.5 ? halfBox.xz : halfBox.xy);
    float2 e = h - abs(p);
    float d = max(min(e.x, e.y), 0.0);
    float side = n.z > 0.5 ? 1.0 : 0.65;

    // light of the eye on the blocks
    float eyeLight = exp(-length(position.xy - float2(_PupilX, _EyeY)) / _EyeLight) * (0.6 + 0.8 * _Rage + 0.6 * _Open);

    // thin circuit lines on the faces
    float circuit = 0.0;
    for (int i = 0; i < 2; i++)
    {
        float k = i == 0 ? 1.1 : 2.7;
        float2 q = (p + HeatHash(seed) * 37.0) * k, b = floor(q), f = frac(q);
        float o = float(i) * 9.0;
        circuit += step(0.55, HeatHash2(b + o)) * HeatLine(f.x / k, 0.012) * 0.5;
        circuit += step(0.55, HeatHash2(b.yx + o + 3.0)) * HeatLine(f.y / k, 0.012) * 0.5;
    }

    float hot = heat * (0.85 + 0.15 * sin(_Clock * 1.5 + seed)) * (1.0 + 0.5 * _Rage);
    float3 color = _EdgeColor.rgb * (HeatLine(d, _EdgeWidth) * (0.16 + 0.62 * eyeLight) + exp(-d * 5.0) * 0.022 * (0.4 + 2.0 * eyeLight));
    color += _FillColor.rgb * hot * (0.22 + 1.5 * eyeLight) * side;
    color += _GridColor.rgb * circuit * (0.05 + 0.26 * eyeLight + 0.12 * hot);
    color += _EdgeColor.rgb * eyeLight * eyeLight * 0.03 * side;
    return min(color * lerp(1.0, _BehindDim, behind), 4.0);
}
#endif
