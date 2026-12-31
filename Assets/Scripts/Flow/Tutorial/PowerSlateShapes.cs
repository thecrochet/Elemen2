using UnityEngine;

// PowerSlateShapes: draws the small 3D pieces of the power slate in code, so no model file is needed:
//   Rock (Earth), Drop (Water), Ribbons (the wind of Air, the vapour of Water), Canopy (the glider wing of Air),
//   Card (a flat square: the orbs, the arrows and the ghosts of Aether are drawn on it by the shader),
//   Flame (a tall flat card: the flames of Fire).
// PowerSlate.cs calls it ONCE, when the scene loads. Nothing here goes on an object.
// Every rock is the same each time the game runs (no random), so the slate always looks as tested.
public static class PowerSlateShapes
{
    // ------------------------------------------------------------------
    // ROCK: a ball of triangles pushed in and out, flat faces. Size about 1.
    // ------------------------------------------------------------------
    public static Mesh Rock(int seed)
    {
        RockArrays(seed, out Vector3[] verts, out Vector3[] normals, out int[] tris);
        return Make("PowerSlate_Rock", verts, normals, null, null, tris);
    }

    public static void RockArrays(int seed, out Vector3[] verts, out Vector3[] normals, out int[] tris)
    {
        const float g = 1.618034f;
        Vector3[] p =
        {
            new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
            new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
            new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1)
        };
        int[] f =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };

        int faces = f.Length / 3;
        verts = new Vector3[faces * 4 * 3];
        normals = new Vector3[verts.Length];
        tris = new int[verts.Length];
        int n = 0;

        for (int i = 0; i < faces; i++)
        {
            Vector3 a = p[f[i * 3]].normalized, b = p[f[i * 3 + 1]].normalized, c = p[f[i * 3 + 2]].normalized;
            Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
            Face(a, ab, ca, seed, verts, normals, tris, ref n);
            Face(ab, b, bc, seed, verts, normals, tris, ref n);
            Face(ca, bc, c, seed, verts, normals, tris, ref n);
            Face(ab, bc, ca, seed, verts, normals, tris, ref n);
        }
    }

    private static void Face(Vector3 a, Vector3 b, Vector3 c, int seed, Vector3[] verts, Vector3[] normals, int[] tris, ref int n)
    {
        a = Rough(a, seed); b = Rough(b, seed); c = Rough(c, seed);
        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
        verts[n] = a; verts[n + 1] = b; verts[n + 2] = c;
        for (int i = 0; i < 3; i++) { normals[n + i] = normal; tris[n + i] = n + i; }
        n += 3;
    }

    // the same point always moves the same way, so the faces stay closed
    private static Vector3 Rough(Vector3 p, int seed)
    {
        float x = Mathf.Round(p.x * 50f), y = Mathf.Round(p.y * 50f), z = Mathf.Round(p.z * 50f);
        float r = 0.5f * Mathf.Lerp(0.66f, 1.08f, Hash(x * 1.7f + y * 9.2f + z * 3.1f + seed * 17.3f));
        return new Vector3(p.x * r * 1.3f, p.y * r * 0.85f, p.z * r);
    }

    private static float Hash(float n)
    {
        float s = Mathf.Sin(n * 12.9898f) * 43.7585f;
        return s - Mathf.Floor(s);
    }

    // ------------------------------------------------------------------
    // DROP: a tear, the tip up. Height 1.
    // ------------------------------------------------------------------
    public static Mesh Drop()
    {
        DropArrays(out Vector3[] verts, out Vector3[] normals, out int[] tris);
        return Make("PowerSlate_Drop", verts, normals, null, null, tris);
    }

    public static void DropArrays(out Vector3[] verts, out Vector3[] normals, out int[] tris)
    {
        const int rows = 16, around = 18;
        verts = new Vector3[(rows + 1) * (around + 1)];
        normals = new Vector3[verts.Length];
        tris = new int[rows * around * 6];

        for (int r = 0; r <= rows; r++)
        {
            float t = Mathf.PI * r / rows;
            Vector2 here = DropEdge(t);
            Vector2 slope = DropEdge(Mathf.Min(t + 0.02f, Mathf.PI)) - DropEdge(Mathf.Max(t - 0.02f, 0f));
            Vector2 side = new Vector2(-slope.y, slope.x).normalized;   // pointing out of the drop

            for (int a = 0; a <= around; a++)
            {
                float angle = Mathf.PI * 2f * a / around;
                float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                int v = r * (around + 1) + a;
                verts[v] = new Vector3(here.x * cos, here.y, here.x * sin);
                normals[v] = new Vector3(side.x * cos, side.y, side.x * sin);
            }
        }

        int n = 0;
        for (int r = 0; r < rows; r++)
        {
            for (int a = 0; a < around; a++)
            {
                int v = r * (around + 1) + a, w = v + around + 1;
                tris[n++] = v; tris[n++] = v + 1; tris[n++] = w;
                tris[n++] = v + 1; tris[n++] = w + 1; tris[n++] = w;
            }
        }
    }

    // x = how far from the middle, y = height. t: 0 = the tip, PI = the bottom
    private static Vector2 DropEdge(float t)
    {
        return new Vector2(0.4f * Mathf.Sin(t) * Mathf.Pow(Mathf.Sin(t * 0.5f), 1.5f), 0.5f * Mathf.Cos(t));
    }

    // ------------------------------------------------------------------
    // RIBBONS: soft bands that follow one orbit. The movement (flow, holes in the smoke) is in the shader PowerSlateMist.
    // uv.x = position around the orbit (0..1), uv.y = across the band, color.r = a number per band (each one flows differently)
    // ------------------------------------------------------------------
    public static Mesh Ribbons(Vector2 radii, int count, float spread, float width, float wave)
    {
        RibbonArrays(radii, count, spread, width, wave, out Vector3[] verts, out Vector2[] uvs, out Color[] colors, out int[] tris);
        return Make("PowerSlate_Ribbons", verts, null, uvs, colors, tris);
    }

    public static void RibbonArrays(Vector2 radii, int count, float spread, float width, float wave,
        out Vector3[] verts, out Vector2[] uvs, out Color[] colors, out int[] tris)
    {
        const int steps = 96;
        int per = (steps + 1) * 2;
        verts = new Vector3[count * per];
        uvs = new Vector2[verts.Length];
        colors = new Color[verts.Length];
        tris = new int[count * steps * 6];

        for (int b = 0; b < count; b++)
        {
            float k = count > 1 ? b / (float)(count - 1) : 0.5f;
            float seed = Hash(b * 3.7f + 1.3f);
            float size = 1f + spread * (k - 0.5f);
            float fat = width * Mathf.Lerp(0.5f, 1.25f, Hash(b * 7.1f + 0.4f));

            for (int s = 0; s <= steps; s++)
            {
                float a = Mathf.PI * 2f * s / steps;
                float turn = a + seed * 6.28f;
                float push = wave * (0.6f * Mathf.Sin(turn * 3f) + 0.4f * Mathf.Sin(turn * 5f + b));
                float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                Vector3 mid = new Vector3(cos * (radii.x * size + push), sin * (radii.y * size + push), wave * Mathf.Sin(turn * 2f));

                // across the band = away from the ellipse
                Vector3 side = new Vector3(cos / Mathf.Max(radii.x, 0.01f), sin / Mathf.Max(radii.y, 0.01f), 0f).normalized;
                side *= 0.5f * fat * (0.7f + 0.3f * Mathf.Sin(turn * 2f + 1f));

                int v = b * per + s * 2;
                verts[v] = mid - side;
                verts[v + 1] = mid + side;
                uvs[v] = new Vector2(s / (float)steps, 0f);
                uvs[v + 1] = new Vector2(s / (float)steps, 1f);
                colors[v] = colors[v + 1] = new Color(seed, 1f, 1f, 1f);

                if (s == steps) continue;
                int t = (b * steps + s) * 6;
                tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 3;
                tris[t + 3] = v; tris[t + 4] = v + 3; tris[t + 5] = v + 2;
            }
        }
    }

    // ------------------------------------------------------------------
    // CANOPY: a curved glider wing (width x depth x arch) and its cords down to the ball.
    // color.r = 0 on the wing, 1 on the cords (the shader draws them differently)
    // ------------------------------------------------------------------
    public static Mesh Canopy(Vector3 size, Vector3 ball, int cords, float cordWidth)
    {
        CanopyArrays(size, ball, cords, cordWidth, out Vector3[] verts, out Vector2[] uvs, out Color[] colors, out int[] tris);
        return Make("PowerSlate_Canopy", verts, null, uvs, colors, tris);
    }

    public static void CanopyArrays(Vector3 size, Vector3 ball, int cords, float cordWidth,
        out Vector3[] verts, out Vector2[] uvs, out Color[] colors, out int[] tris)
    {
        const int cols = 32, rows = 6;
        int wing = (cols + 1) * (rows + 1);
        verts = new Vector3[wing + cords * 4];
        uvs = new Vector2[verts.Length];
        colors = new Color[verts.Length];
        tris = new int[(cols * rows + cords) * 6];

        for (int r = 0; r <= rows; r++)
        {
            for (int c = 0; c <= cols; c++)
            {
                int v = r * (cols + 1) + c;
                Vector2 uv = new Vector2(c / (float)cols, r / (float)rows);
                verts[v] = Wing(size, uv);
                uvs[v] = uv;
                colors[v] = new Color(0f, 1f, 1f, 1f);
            }
        }

        int n = 0;
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                int v = r * (cols + 1) + c, w = v + cols + 1;
                tris[n++] = v; tris[n++] = w; tris[n++] = v + 1;
                tris[n++] = v + 1; tris[n++] = w; tris[n++] = w + 1;
            }
        }

        for (int i = 0; i < cords; i++)
        {
            // half of the cords on the front edge, half on the back edge
            int half = Mathf.Max(1, (cords + 1) / 2);
            float u = half > 1 ? (i / 2) / (float)(half - 1) : 0.5f;
            Vector3 top = Wing(size, new Vector2(Mathf.Lerp(0.02f, 0.98f, u), i % 2));
            Vector3 side = new Vector3(cordWidth * 0.5f, 0f, 0f);
            int v = wing + i * 4;
            verts[v] = top - side; verts[v + 1] = top + side; verts[v + 2] = ball + side; verts[v + 3] = ball - side;
            uvs[v] = new Vector2(0f, 0f); uvs[v + 1] = new Vector2(1f, 0f); uvs[v + 2] = new Vector2(1f, 1f); uvs[v + 3] = new Vector2(0f, 1f);
            for (int c = 0; c < 4; c++) colors[v + c] = new Color(1f, 1f, 1f, 1f);
            tris[n++] = v; tris[n++] = v + 1; tris[n++] = v + 2;
            tris[n++] = v; tris[n++] = v + 2; tris[n++] = v + 3;
        }
    }

    // a point of the wing: arched from tip to tip, narrower at the tips, a bit lower at the front and back edges
    private static Vector3 Wing(Vector3 size, Vector2 uv)
    {
        float x = uv.x * 2f - 1f, z = uv.y * 2f - 1f;
        float narrow = Mathf.Lerp(1f, 0.45f, x * x);
        return new Vector3(x * size.x * 0.5f, size.y * (1f - x * x) - 0.12f * size.y * z * z, z * size.z * 0.5f * narrow);
    }

    // ------------------------------------------------------------------
    // CARD: a flat square, size 1, facing the camera. light = how bright this one is (color.r)
    // ------------------------------------------------------------------
    public static Mesh Card(float light)
    {
        Vector3[] verts = { new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, -0.5f, 0f) };
        Vector2[] uvs = { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
        Color c = new Color(light, 1f, 1f, 1f);
        Color[] colors = { c, c, c, c };
        int[] tris = { 0, 1, 2, 0, 2, 3 };
        return Make("PowerSlate_Card", verts, null, uvs, colors, tris);
    }

    // ------------------------------------------------------------------
    // FLAME: a tall card. Its foot sits on the orbit. seed = each flame moves in its own way (color.r)
    // ------------------------------------------------------------------
    public static Mesh Flame(float seed)
    {
        Vector3[] verts = { new Vector3(-0.5f, -0.3f, 0f), new Vector3(-0.5f, 1.3f, 0f), new Vector3(0.5f, 1.3f, 0f), new Vector3(0.5f, -0.3f, 0f) };
        Vector2[] uvs = { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
        Color c = new Color(seed, 1f, 1f, 1f);
        Color[] colors = { c, c, c, c };
        int[] tris = { 0, 1, 2, 0, 2, 3 };
        return Make("PowerSlate_Flame", verts, null, uvs, colors, tris);
    }

    private static Mesh Make(string name, Vector3[] verts, Vector3[] normals, Vector2[] uvs, Color[] colors, int[] tris)
    {
        var mesh = new Mesh { name = name };
        mesh.vertices = verts;
        if (normals != null) mesh.normals = normals;
        if (uvs != null) mesh.uv = uvs;
        if (colors != null) mesh.colors = colors;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }
}
