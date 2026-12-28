using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

// THE CELLS of a ball that is not bought yet: 6 faces x 8 x 8 squares, cut like BallDissolve.hlsl.
// It says which cells are missing, blink or have come loose, and makes the meshes. Same skin = same holes, always.
// One ShopCells = the holes of one skin. Used by ShopFlaws (the ball at rest) and ShopSynthesis (the pieces of the purchase).
//
// The holes come from the Id of the skin and a pattern number. 0 = the normal one, another number = other holes:
// see the list "Hole Patterns" of ShopStage, for the skins whose picture must stay visible.
public class ShopCells
{
    // stored in the meshes and read by ShopPieces.shader: never change the order
    public enum Kind { Whole, Missing, Blinking, LooseNearA, LooseNearB, LooseFarA, LooseFarB }

    [Serializable]
    public struct Choice
    {
        [Tooltip("Id of the skin in the Skin Catalog.")]
        public string Id;
        [Tooltip("Another number = other holes. 0 = the normal ones.")]
        [Min(0)] public int Pattern;
    }

    public const int Side = 8;                 // squares on each side of a face
    public const int Count = 6 * Side * Side;
    public const int LooseGroups = 4;

    private const float Radius = 0.5f;         // like Unity's sphere
    private const float HoleRadius = 1.004f;   // a hair above the ball
    private const float LooseSize = 0.86f;     // a loose square is a little smaller than its hole
    private const int Steps = 3;               // each cell is cut in 3 x 3, so it stays round

    private const int MissingPerFace = 13;     // of 64: about 20 %. The loose ones are among them
    private const int BlinkingPerFace = 3;     // about 5 %
    private const int NearPerFace = 3;

    public readonly Kind[] Kinds = new Kind[Count];
    public readonly Mesh Holes;
    public readonly Mesh[] Loose = new Mesh[LooseGroups];

    public ShopCells(string id, int pattern)
    {
        Pick(id, pattern, Kinds);
        Holes = MakeHoles(Kinds);
        for (int i = 0; i < LooseGroups; i++) Loose[i] = MakeLoose(Kinds, Kind.LooseNearA + i);
    }

    public void Destroy()
    {
        Object.Destroy(Holes);
        foreach (Mesh mesh in Loose) Object.Destroy(mesh);
    }

    public static int PatternOf(string id, Choice[] choices)
    {
        if (choices != null)
            foreach (Choice choice in choices)
                if (choice.Id == id) return choice.Pattern;
        return 0;
    }

    // ------------------------------------------------------------------
    // WHICH CELLS
    // ------------------------------------------------------------------
    // the same number of holes on each face, in small groups
    public static void Pick(string id, int pattern, Kind[] kinds)
    {
        Array.Clear(kinds, 0, kinds.Length);
        System.Random random = new System.Random(Seed(id, pattern));

        for (int face = 0; face < 6; face++)
        {
            int missing = 0;
            while (missing < MissingPerFace)
            {
                int x = random.Next(Side), y = random.Next(Side);
                for (int length = 1 + random.Next(4); length > 0 && missing < MissingPerFace; length--)
                {
                    int cell = Cell(face, x, y);
                    if (kinds[cell] == Kind.Whole)
                    {
                        kinds[cell] = Kind.Missing;
                        missing++;
                    }
                    if (random.Next(2) == 0) x = Mathf.Clamp(x + (random.Next(2) == 0 ? 1 : -1), 0, Side - 1);
                    else y = Mathf.Clamp(y + (random.Next(2) == 0 ? 1 : -1), 0, Side - 1);
                }
            }

            for (int i = 0; i < BlinkingPerFace; i++) Change(kinds, face, random, Kind.Whole, Kind.Blinking);
            for (int i = 0; i < NearPerFace; i++) Change(kinds, face, random, Kind.Missing, i % 2 == 0 ? Kind.LooseNearA : Kind.LooseNearB);
            Change(kinds, face, random, Kind.Missing, face % 2 == 0 ? Kind.LooseFarA : Kind.LooseFarB);
        }
    }

    private static void Change(Kind[] kinds, int face, System.Random random, Kind from, Kind to)
    {
        int cell;
        do cell = Cell(face, random.Next(Side), random.Next(Side));
        while (kinds[cell] != from);
        kinds[cell] = to;
    }

    private static int Cell(int face, int x, int y) => (face * Side + y) * Side + x;

    // always the same number for the same words, on every machine
    private static int Seed(string id, int pattern)
    {
        unchecked
        {
            int seed = (int)2166136261;
            foreach (char c in id ?? "") seed = (seed ^ c) * 16777619;
            return seed + pattern * 7919;
        }
    }

    // ------------------------------------------------------------------
    // THE SHAPE
    // ------------------------------------------------------------------
    // a point of a cell, on a ball of radius 1. x and y: 0 to 1 inside the cell
    public static Vector3 Point(int cell, float x, float y)
    {
        int face = cell / (Side * Side);
        float u = (cell % Side + x) / Side * 2f - 1f;
        float v = (cell / Side % Side + y) / Side * 2f - 1f;
        float sign = face % 2 == 0 ? 1f : -1f;
        Vector3 point = face < 2 ? new Vector3(sign, u, v) : face < 4 ? new Vector3(u, sign, v) : new Vector3(u, v, sign);
        return point.normalized;
    }

    private static bool Turned(int cell)
    {
        Vector3 a = Point(cell, 0f, 0f), b = Point(cell, 1f, 0f), c = Point(cell, 0f, 1f);
        return Vector3.Dot(Vector3.Cross(c - a, b - a), a) < 0f;
    }

    // the triangles of one cell, seen from outside. Its points are written row by row
    private static void AddTriangles(List<int> triangles, int cell, int first)
    {
        bool turned = Turned(cell);
        for (int y = 0; y < Steps; y++)
        {
            for (int x = 0; x < Steps; x++)
            {
                int a = first + y * (Steps + 1) + x, b = a + 1, c = a + Steps + 1, d = c + 1;
                triangles.Add(a); triangles.Add(turned ? b : c); triangles.Add(turned ? c : b);
                triangles.Add(b); triangles.Add(turned ? d : c); triangles.Add(turned ? c : d);
            }
        }
    }

    // a number from 0 to 1 that belongs to the cell
    private static float Chance(int cell, int which)
    {
        float n = Mathf.Sin(cell * 12.9898f + which * 78.233f) * 43758.547f;
        return n - Mathf.Floor(n);
    }

    // ------------------------------------------------------------------
    // THE MESHES. Holes and pieces carry the same numbers (see ShopPieces.shader):
    //   normal = middle of the cell, uv0 = x, y in the cell, kind, chance, uv1 = 4 more chances
    // ------------------------------------------------------------------
    private static Mesh MakeHoles(Kind[] kinds)
    {
        List<int> cells = new List<int>();
        for (int cell = 0; cell < Count; cell++)
            if (kinds[cell] != Kind.Whole) cells.Add(cell);

        List<Vector4> places = new List<Vector4>();
        Mesh mesh = MakeCells("Shop_Holes", cells, HoleRadius, places);
        for (int i = 0; i < places.Count; i++) places[i] = WithKind(places[i], kinds[cells[i / PointsPerCell]]);
        mesh.SetUVs(0, places);
        mesh.UploadMeshData(true);
        return mesh;
    }

    private const int PointsPerCell = (Steps + 1) * (Steps + 1);

    // the whole ball in 384 pieces, for the purchase. "places" is kept by the caller: see SetKinds
    public static Mesh MakePieces(List<Vector4> places)
    {
        List<int> cells = new List<int>();
        for (int cell = 0; cell < Count; cell++) cells.Add(cell);

        Mesh mesh = MakeCells("Shop_Pieces", cells, 1f, places);
        mesh.SetUVs(0, places);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 5f);   // the shader moves the points: never culled too early
        mesh.MarkDynamic();
        return mesh;
    }

    // the same mesh for another skin. No garbage
    public static void SetKinds(Mesh pieces, List<Vector4> places, Kind[] kinds)
    {
        for (int i = 0; i < places.Count; i++) places[i] = WithKind(places[i], kinds[i / PointsPerCell]);
        pieces.SetUVs(0, places);
    }

    private static Vector4 WithKind(Vector4 place, Kind kind)
    {
        place.z = (int)kind;
        return place;
    }

    private static Mesh MakeCells(string name, List<int> cells, float size, List<Vector4> places)
    {
        List<Vector3> points = new List<Vector3>();
        List<Vector3> middles = new List<Vector3>();
        List<Vector4> chances = new List<Vector4>();
        List<int> triangles = new List<int>();
        places.Clear();

        foreach (int cell in cells)
        {
            AddTriangles(triangles, cell, points.Count);
            Vector3 middle = Point(cell, 0.5f, 0.5f);
            Vector4 chance = new Vector4(Chance(cell, 1), Chance(cell, 2), Chance(cell, 3), Chance(cell, 4));
            for (int i = 0; i < PointsPerCell; i++)
            {
                float x = i % (Steps + 1) / (float)Steps, y = i / (Steps + 1) / (float)Steps;
                points.Add(Point(cell, x, y) * (Radius * size));
                middles.Add(middle);
                places.Add(new Vector4(x, y, 0f, Chance(cell, 0)));
                chances.Add(chance);
            }
        }

        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(points);
        mesh.SetNormals(middles);
        mesh.SetUVs(1, chances);
        mesh.SetTriangles(triangles, 0);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one);
        return mesh;
    }

    // The loose squares wear the material of the skin, so they need everything Unity's sphere has. Its UVs:
    // u = the angle around Y, v = 0.5 + y / pi (measured on the mesh). Glass draws its snow with them
    private static Mesh MakeLoose(Kind[] kinds, Kind kind)
    {
        List<Vector3> points = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector4> tangents = new List<Vector4>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();

        for (int cell = 0; cell < Count; cell++)
        {
            if (kinds[cell] != kind) continue;
            AddTriangles(triangles, cell, points.Count);
            float around = Around(Point(cell, 0.5f, 0.5f));
            for (int i = 0; i < PointsPerCell; i++)
            {
                float x = i % (Steps + 1) / (float)Steps, y = i / (Steps + 1) / (float)Steps;
                Vector3 point = Point(cell, Mathf.Lerp(0.5f, x, LooseSize), Mathf.Lerp(0.5f, y, LooseSize));
                Vector3 tangent = new Vector3(-point.z, 0f, point.x);
                if (tangent.sqrMagnitude < 0.0001f) tangent = Vector3.right;
                tangent.Normalize();

                points.Add(point * Radius);
                normals.Add(point);
                tangents.Add(new Vector4(tangent.x, tangent.y, tangent.z, -1f));
                float u = Around(point);
                uvs.Add(new Vector2(u - Mathf.Round(u - around), 0.5f + point.y / Mathf.PI));   // never across the seam
            }
        }

        Mesh mesh = new Mesh { name = "Shop_" + kind };
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one);
        mesh.UploadMeshData(true);
        return mesh;
    }

    private static float Around(Vector3 point) => Mathf.Atan2(point.z, point.x) / (Mathf.PI * 2f) + 0.5f;
}
