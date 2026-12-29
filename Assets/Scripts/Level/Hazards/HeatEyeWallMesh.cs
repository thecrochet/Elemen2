using System.Collections.Generic;
using UnityEngine;

// Makes the one mesh of the HeatEyeWall: a list of boxes. Each corner also carries the place, the size and the kind of its box,
// and the shader (HeatBossWall.hlsl) does the rest. Only called when the wall is created or its size changes.
public static class HeatEyeWallMesh
{
    public const float RowHeight = 2f;        // the sliding rows at the front. The piece height must stay a multiple of it
    public const float FrameHeight = 0.62f;   // thickness of the frame around the slot. The shader has the same number (HEAT_FRAME)

    private const int LipsPerSide = 12;
    private const int BricksPerLip = 3;
    private const int TeethPerSide = 7;
    private const int LeaningBlocks = 44;
    private const int Cubes = 40;

    private static readonly Vector3[] Normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

    private static readonly List<Vector3> Corner = new List<Vector3>();
    private static readonly List<Vector3> Normal = new List<Vector3>();
    private static readonly List<Vector4> Center = new List<Vector4>();
    private static readonly List<Vector4> Size = new List<Vector4>();
    private static readonly List<Vector4> Extra = new List<Vector4>();
    private static readonly List<int> Triangles = new List<int>();
    private static uint _random;

    // band = length of the front part that is made of sliding rows. The fixed wall starts behind it.
    public static void Build(Mesh mesh, int width, int height, int band, float slotLength, int arrangement)
    {
        Corner.Clear(); Normal.Clear(); Center.Clear(); Size.Clear(); Extra.Clear(); Triangles.Clear();
        _random = (uint)Mathf.Max(1, arrangement * 7919 + 17);

        Wall(width, height, band);
        Rows(height, band);
        Frame(slotLength);
        Decoration(height);

        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(Corner);
        mesh.SetNormals(Normal);
        mesh.SetUVs(0, Center);
        mesh.SetUVs(1, Size);
        mesh.SetUVs(2, Extra);
        mesh.SetTriangles(Triangles, 0);
    }

    // fills the wall with rectangles of 1 to 3 cells. The top continues at the bottom, so the piece can repeat.
    private static void Wall(int width, int height, int band)
    {
        int solid = width - band;
        bool[] used = new bool[solid * height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width - band; x++)
            {
                if (used[y * solid + x]) continue;

                int w = 1 + (int)(Next() * 3.2f);
                int h = 1 + (int)(Next() * 3.2f);
                while (!Free(used, width - band, height, x, y, w, h))
                {
                    if (w >= h && w > 1) w--;
                    else if (h > 1) h--;
                    else break;
                }

                for (int j = 0; j < h; j++)
                    for (int i = 0; i < w; i++)
                        used[(y + j) % height * solid + x + i] = true;

                float depth = Range(3f, 4.5f);
                float face = -Range(0.4f, 1.6f) - (Next() < 0.16f ? 0.9f : 0f);   // the camera is on the negative z side
                if (x + w > width - band * 2 - 2) face = -Range(0.2f, 0.8f);        // the rows slide in front of these
                Add(0, new Vector3(-width + x + w * 0.5f, y + h * 0.5f - height * 0.5f, face + depth * 0.5f),
                    new Vector3(w - 0.06f, h - 0.06f, depth), Heat(), 0f, 0f);
            }
        }
    }

    private static bool Free(bool[] used, int solid, int height, int x, int y, int w, int h)
    {
        if (x + w > solid) return false;
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
                if (used[(y + j) % height * solid + x + i]) return false;
        return true;
    }

    // The front: rows that slide forward and back, each made of 1 to 3 blocks side by side. A row is longer than the band,
    // so it still covers the start of the fixed wall when it is fully out. No space between the blocks: no hole.
    private static void Rows(int height, int band)
    {
        int rows = Mathf.RoundToInt(height / RowHeight);
        float length = band + 0.6f;

        for (int row = 0; row < rows; row++)
        {
            int blocks = 1 + (int)(Next() * 3f);
            float front = 0f;

            for (int i = 0; i < blocks; i++)
            {
                float left = length - front;
                float w = i == blocks - 1 ? left : left / (blocks - i) * Range(0.6f, 1.25f);
                float face = -Range(1.1f, 1.9f);
                float back = Range(1f, 1.6f);
                Add(6, new Vector3(-front - w * 0.5f, (row + 0.5f) * RowHeight - height * 0.5f, (face + back) * 0.5f),
                    new Vector3(w, RowHeight, back - face), Heat(), row, 0f);
                front += w;
            }
        }
    }

    private static void Frame(float slotLength)
    {
        float step = (slotLength - 0.05f) / LipsPerSide;   // the lips stop just behind the end of the slot

        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < LipsPerSide; i++)
            {
                float x = -slotLength + step * (i + 0.5f);
                Add(1, new Vector3(x, 0f, -0.9f), new Vector3(step * 1.02f, FrameHeight, 2.6f), Range(0.75f, 1f), i, side);

                // the bricks between the lips and the top (or the bottom) of the eye section. Calm: no height, they are not seen.
                // They move with the eye, so an open mouth never has a hole above or below it.
                for (int k = 0; k < BricksPerLip; k++)
                {
                    float face = -Range(1.3f, 1.9f);
                    Add(7, new Vector3(x, 0f, (face + 1.2f) * 0.5f), new Vector3(step, 1f, 1.2f - face), Heat(), k, side);
                }
            }

            for (int i = 0; i < TeethPerSide; i++)
            {
                float u = (i + 0.7f) / TeethPerSide;
                Add(2, new Vector3(-slotLength + (slotLength - 0.9f) * u, 0f, i % 2 == 0 ? -1.5f : -0.9f),
                    new Vector3(1.05f, 1.6f + u * 1.4f + i % 2 * 0.6f, 1.3f), Range(0.5f, 0.95f), u, side);
            }

            Add(5, new Vector3(-0.35f, 0f, -0.95f), new Vector3(0.7f, 1f, 2.6f), 1f, 1f, side);                 // right end
            Add(5, new Vector3(-slotLength - 0.3f, 0f, -0.95f), new Vector3(0.7f, 1f, 2.6f), 0.8f, 0f, side);   // left end
        }
    }

    private static void Decoration(int height)
    {
        for (int i = 0; i < LeaningBlocks; i++)
        {
            float up = 5f + 21f * i / LeaningBlocks;
            if (i % 4 == 3) up = -up - 1f;
            float s = Range(1.2f, 3f);
            Add(3, new Vector3(Range(-3.2f, 0.2f), up, Range(3.2f, 6f)), new Vector3(s, s * Range(0.6f, 1.2f), s * Range(0.6f, 1.2f)), Heat(), 0f, 0f);
        }

        for (int i = 0; i < Cubes; i++)
        {
            float s = Range(0.3f, 1.3f);
            Add(4, new Vector3(0f, (Next() - 0.5f) * height, Range(2.2f, 5f)), new Vector3(s, s, s), Range(0f, 0.5f), 0f, 0f);
        }
    }

    private static void Add(int kind, Vector3 center, Vector3 size, float heat, float a, float side)
    {
        float seed = Range(0f, 100f);

        for (int f = 0; f < 6; f++)
        {
            Vector3 n = Normals[f];
            Vector3 u = f < 2 ? Vector3.up : f < 4 ? Vector3.forward : Vector3.right;
            Vector3 v = Vector3.Cross(n, u);
            int first = Corner.Count;

            for (int k = 0; k < 4; k++)
            {
                float su = k == 0 || k == 3 ? -0.5f : 0.5f;
                float sv = k < 2 ? -0.5f : 0.5f;
                Corner.Add(n * 0.5f + u * su + v * sv);
                Normal.Add(n);
                Center.Add(new Vector4(center.x, center.y, center.z, kind));
                Size.Add(new Vector4(size.x, size.y, size.z, seed));
                Extra.Add(new Vector4(a, side, heat, 0f));
            }

            Triangles.Add(first); Triangles.Add(first + 1); Triangles.Add(first + 2);
            Triangles.Add(first); Triangles.Add(first + 2); Triangles.Add(first + 3);
        }
    }

    // one block in three is hot
    private static float Heat()
    {
        return Next() < 0.33f ? Range(0.5f, 1f) : Range(0f, 0.15f);
    }

    private static float Range(float a, float b) { return a + (b - a) * Next(); }

    // own random numbers: the same arrangement on every computer
    private static float Next()
    {
        _random ^= _random << 13;
        _random ^= _random >> 17;
        _random ^= _random << 5;
        return (_random & 0xFFFFFF) / 16777216f;
    }
}
