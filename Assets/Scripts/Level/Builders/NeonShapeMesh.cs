using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Builds a hexagon pad, a pyramid, a triangle spike... from CODE, with no ProBuilder and no imported model.
// You choose the shape and the number of sides in the Inspector, the mesh builds itself.
//
//   Shape  = Prism   (a flat-topped column: a hexagon pad is a Prism with 6 sides, a tall one is a pillar)
//            Pyramid (a point on top: spikes. 4 sides = a classic pyramid, 3 sides = a triangle spike)
//   Count  = how many shapes in a row (a whole spike pit is ONE object, ONE mesh)
//
// It works with TWO shaders:
//   - "Elemento/NeonGrid" (the blocks' shader): put the SAME world material as the ground (M_Level_Tutorial...)
//     and the shape looks exactly like the blocks, in a triangle shape. Use this for foundation pieces (Slope 45).
//   - "Elemento/NeonShape": the older shader of the spikes, diamonds and rings. It still works the same.
// (The mesh stores, for each corner, how far it is from the edges of its face. The shaders use that to draw the lines.
//  UV channel 1 = for NeonShape, UV channel 3 = for NeonGrid, with a mark that tells NeonGrid "this is a shape".)
//
// COLLIDERS (the script can help)
//   - A Box Collider on the same object is resized to fit the whole row (Fit Box Collider).
//     Collider Height = how much of the height counts. 0.6 on spikes = a bit forgiving, only the lower part kills.
//     Collider Width  = how much of the width counts. 0.7 on spikes = the ball can graze the side of a spike.
//   - A Mesh Collider on the same object (Convex ticked) gets the mesh when Count is 1.
//
// The mesh is rebuilt every time the scene starts, so nothing is saved in the scene file.
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class NeonShapeMesh : MonoBehaviour
{
    public enum ShapeType
    {
        Prism,
        Pyramid,
        Wedge,      // a slope: a triangle seen from the side, pushed along Z (see "Wedge Size")
        Ring        // a flat hollow ring (see "Inner Radius"); Sides = how smooth it is (32 is good). Stand it up with Rotation X = 90
    }

    public ShapeType Shape = ShapeType.Prism;

    // Number of sides of the base: 6 = hexagon, 4 = square, 3 = triangle
    [Range(3, 32)] public int Sides = 6;

    // Distance from the center to a corner of the base (in world units, at scale 1)
    public float Radius = 1.5f;

    // Height of the shape
    public float Height = 0.4f;

    // RING ONLY: the radius of the hole (must be smaller than Radius). The ring is Radius minus Inner Radius wide.
    public float InnerRadius = 0.42f;

    // How many shapes in a row (along X)
    [Range(1, 30)] public int Count = 1;

    // Extra space between two shapes of the row (0 = they touch)
    public float Spacing = 0f;

    // Turns the base in degrees. For a square pyramid, 45 puts its flat sides along the axes.
    public float RotationOffset = 0f;

    // WEDGE ONLY: Width (X) x Height (Y) x Depth (Z). The slope rises toward +X.
    // 2 x 2 x 2 is a 45 degree slope. The pivot is at the bottom, centered in X and Z.
    // Flip the slope by setting the object's Scale X to -1 on the prefab ROOT's child, or rotate it 180 around Y.
    public Vector3 WedgeSize = new Vector3(2f, 2f, 2f);

    [Header("Colliders")]
    // Resize the Box Collider of this object to fit the row
    public bool FitBoxCollider = true;

    // How much of the height the Box Collider covers (1 = all, 0.6 = the lower 60%)
    [Range(0.2f, 1f)] public float ColliderHeight = 1f;

    // How wide the Box Collider is, compared to the picture (1 = all, 0.7 = 70%, trimmed equally left and right).
    // On a row, only the two ENDS of the row are trimmed: there is no hole between two spikes.
    // Use 0.7 on spikes: at 1 the box is a bit wider than a 1 unit block, so it kills a ball sliding up the wall.
    [Range(0.2f, 1f)] public float ColliderWidth = 1f;

    private const string MeshName = "NeonShape (generated)";

    // The mark NeonGrid reads in UV channel 3 (w): 7 = a triangle face, 8 = a rectangle face
    private const float TriangleMark = 7f;
    private const float RectangleMark = 8f;

    // Everything a mesh is made of, filled face by face, then turned into a Mesh by ToMesh()
    private class MeshParts
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Vector3> EdgeData = new List<Vector3>();   // UV1: read by the NeonShape shader
        public readonly List<Vector4> GridData = new List<Vector4>();   // UV3: read by the NeonGrid shader
        public readonly List<int> Triangles = new List<int>();

        public Mesh ToMesh()
        {
            Mesh mesh = new Mesh();
            mesh.name = MeshName;
            mesh.hideFlags = HideFlags.HideAndDontSave;
            mesh.SetVertices(Vertices);
            mesh.SetNormals(Normals);
            mesh.SetUVs(1, EdgeData);
            mesh.SetUVs(3, GridData);
            mesh.SetTriangles(Triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    private void Awake()
    {
        Build();
    }

#if UNITY_EDITOR
    // Runs in the Editor every time you change a value in the Inspector
    private void OnValidate()
    {
        // building inside OnValidate is not allowed by Unity, so we wait one editor step
        EditorApplication.delayCall += () =>
        {
            if (this != null)
                Build();
        };
    }
#endif

    [ContextMenu("Rebuild")]
    public void Build()
    {
        MeshFilter meshFilter = GetComponent<MeshFilter>();
        MeshParts parts = new MeshParts();

        if (Shape == ShapeType.Wedge)
        {
            BuildWedge(meshFilter);
            return;
        }

        if (Shape == ShapeType.Ring)
        {
            BuildRing(meshFilter);
            return;
        }

        // the corners of the base polygon (on the floor, around the center)
        Vector3[] baseCorners = new Vector3[Sides];
        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float minZ = float.MaxValue;
        float maxZ = float.MinValue;

        for (int i = 0; i < Sides; i++)
        {
            float angle = (RotationOffset + 360f * i / Sides) * Mathf.Deg2Rad;
            baseCorners[i] = new Vector3(Mathf.Cos(angle) * Radius, 0f, Mathf.Sin(angle) * Radius);

            minX = Mathf.Min(minX, baseCorners[i].x);
            maxX = Mathf.Max(maxX, baseCorners[i].x);
            minZ = Mathf.Min(minZ, baseCorners[i].z);
            maxZ = Mathf.Max(maxZ, baseCorners[i].z);
        }

        float shapeWidth = maxX - minX;
        float step = shapeWidth + Spacing;

        for (int c = 0; c < Count; c++)
        {
            // the row is centered on the pivot of the object
            Vector3 offset = new Vector3((c - (Count - 1) * 0.5f) * step - (minX + maxX) * 0.5f, 0f, -(minZ + maxZ) * 0.5f);

            if (Shape == ShapeType.Prism)
                AddPrism(baseCorners, offset, parts);
            else
                AddPyramid(baseCorners, offset, parts);
        }

        Mesh mesh = parts.ToMesh();
        SwapMesh(meshFilter, mesh);

        FitColliders(mesh, (Count - 1) * step + shapeWidth * ColliderWidth, maxZ - minZ);
    }

    // A slope: bottom, a vertical wall on the +X side, the sloped top, and a triangle on the front and the back.
    private void BuildWedge(MeshFilter meshFilter)
    {
        MeshParts parts = new MeshParts();

        float w = Mathf.Max(WedgeSize.x, 0.01f) * 0.5f;
        float h = Mathf.Max(WedgeSize.y, 0.01f);
        float d = Mathf.Max(WedgeSize.z, 0.01f) * 0.5f;

        Vector3 lowFront = new Vector3(-w, 0f, -d);
        Vector3 lowBack = new Vector3(-w, 0f, d);
        Vector3 rightFront = new Vector3(w, 0f, -d);
        Vector3 rightBack = new Vector3(w, 0f, d);
        Vector3 topFront = new Vector3(w, h, -d);
        Vector3 topBack = new Vector3(w, h, d);

        Vector3 corner0 = new Vector3(1, 0, 0);
        Vector3 corner1 = new Vector3(0, 1, 0);
        Vector3 corner2 = new Vector3(0, 0, 1);

        // the two triangles (front faces the camera, back is behind): all 3 edges drawn
        AddTriangle(lowFront, rightFront, topFront, corner0, corner1, corner2, Vector3.back, parts);
        AddTriangle(lowBack, rightBack, topBack, corner0, corner1, corner2, Vector3.forward, parts);

        // the bottom, the vertical wall and the slope (rectangles: drawn exactly like the faces of a block)
        AddQuad(lowFront, rightFront, rightBack, lowBack, Vector3.down, parts);
        AddQuad(rightFront, rightBack, topBack, topFront, Vector3.right, parts);
        AddQuad(lowFront, lowBack, topBack, topFront, new Vector3(-h, w * 2f, 0f), parts);

        Mesh mesh = parts.ToMesh();
        SwapMesh(meshFilter, mesh);

        FitColliders(mesh, w * 2f, d * 2f);
    }

    // A flat hollow ring: a top and a bottom face, an outer wall and an inner wall.
    // Only the OUTLINES are drawn: the two circles on each face (no line between the small flat pieces of the ring).
    private void BuildRing(MeshFilter meshFilter)
    {
        MeshParts parts = new MeshParts();

        int segments = Mathf.Max(Sides, 6);
        float outer = Mathf.Max(Radius, 0.02f);
        float inner = Mathf.Clamp(InnerRadius, 0.01f, outer - 0.01f);
        float h = Mathf.Max(Height, 0.005f);
        Vector3 up = new Vector3(0f, h, 0f);

        for (int i = 0; i < segments; i++)
        {
            int j = (i + 1) % segments;

            float angleI = (RotationOffset + 360f * i / segments) * Mathf.Deg2Rad;
            float angleJ = (RotationOffset + 360f * j / segments) * Mathf.Deg2Rad;
            Vector3 dirI = new Vector3(Mathf.Cos(angleI), 0f, Mathf.Sin(angleI));
            Vector3 dirJ = new Vector3(Mathf.Cos(angleJ), 0f, Mathf.Sin(angleJ));
            Vector3 middle = (dirI + dirJ).normalized;

            Vector3 outerI = dirI * outer;
            Vector3 outerJ = dirJ * outer;
            Vector3 innerI = dirI * inner;
            Vector3 innerJ = dirJ * inner;

            // top face (outer circle and inner circle drawn), bottom face, outer wall, inner wall
            AddEdgeQuad(outerI + up, outerJ + up, innerJ + up, innerI + up, Vector3.up, parts);
            AddEdgeQuad(outerI, outerJ, innerJ, innerI, Vector3.down, parts);
            AddEdgeQuad(outerI, outerJ, outerJ + up, outerI + up, middle, parts);
            AddEdgeQuad(innerI, innerJ, innerJ + up, innerI + up, -middle, parts);
        }

        Mesh mesh = parts.ToMesh();
        SwapMesh(meshFilter, mesh);

        // a ring is decoration: no collider is fitted
    }

    // A face made of 2 triangles where ONLY the first edge (a-b) and the opposite edge (d-c) are drawn.
    // The two short sides and the diagonal are not drawn (so a smooth circle shows no lines between its pieces).
    private static void AddEdgeQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, MeshParts parts)
    {
        AddTriangle(a, b, c,
                    new Vector3(1, 1, 0), new Vector3(1, 1, 0), new Vector3(1, 1, 1),
                    outward, parts);

        AddTriangle(a, c, d,
                    new Vector3(1, 1, 1), new Vector3(0, 1, 1), new Vector3(0, 1, 1),
                    outward, parts);
    }

    // A square face made of 2 triangles, the diagonal cut is not drawn.
    // Corners in order: b0 and b1 on one edge, t1 next to b1, t0 next to b0.
    // For NeonGrid it is ONE rectangle (position across the face 0 to 1), so its 4 borders glow exactly
    // like the face of a block, with no seam along the diagonal.
    private static void AddQuad(Vector3 b0, Vector3 b1, Vector3 t1, Vector3 t0, Vector3 outward, MeshParts parts)
    {
        Vector4 at_b0 = new Vector4(0, 0, 0, RectangleMark);
        Vector4 at_b1 = new Vector4(1, 0, 0, RectangleMark);
        Vector4 at_t1 = new Vector4(1, 1, 0, RectangleMark);
        Vector4 at_t0 = new Vector4(0, 1, 0, RectangleMark);

        AddTriangle(b0, b1, t1,
                    new Vector3(1, 1, 0), new Vector3(0, 1, 0), new Vector3(0, 1, 1),
                    at_b0, at_b1, at_t1,
                    outward, parts);

        AddTriangle(b0, t1, t0,
                    new Vector3(1, 0, 1), new Vector3(0, 1, 1), new Vector3(0, 0, 1),
                    at_b0, at_t1, at_t0,
                    outward, parts);
    }

    // ------------------------------------------------------------------
    // THE SHAPES
    // ------------------------------------------------------------------
    // The "edge data" of a corner is 3 numbers. Each number says how far the corner is from one EDGE of its triangle
    // (1 on the corner opposite the edge, 0 on the edge itself). The shader looks at the smallest of the three to draw the line.
    // A number kept at 1 everywhere means "this edge is not drawn" (used for the diagonal cut of a square face).
    private void AddPrism(Vector3[] baseCorners, Vector3 offset, MeshParts parts)
    {
        Vector3 up = new Vector3(0f, Height, 0f);
        Vector3 center = offset + up;

        for (int i = 0; i < Sides; i++)
        {
            int j = (i + 1) % Sides;

            Vector3 bottomI = baseCorners[i] + offset;
            Vector3 bottomJ = baseCorners[j] + offset;
            Vector3 topI = bottomI + up;
            Vector3 topJ = bottomJ + up;

            // the top: a fan of triangles from the center. Only the outer edge is drawn.
            AddTriangle(center, topI, topJ,
                        new Vector3(1, 1, 1), new Vector3(0, 1, 1), new Vector3(0, 1, 1),
                        Vector3.up, parts);

            // the side: a square made of 2 triangles. The diagonal cut is not drawn.
            Vector3 outward = (bottomI + bottomJ - offset * 2f).normalized;
            AddQuad(bottomI, bottomJ, topJ, topI, outward, parts);
        }
    }

    private void AddPyramid(Vector3[] baseCorners, Vector3 offset, MeshParts parts)
    {
        Vector3 apex = offset + new Vector3(0f, Height, 0f);

        for (int i = 0; i < Sides; i++)
        {
            int j = (i + 1) % Sides;

            Vector3 bottomI = baseCorners[i] + offset;
            Vector3 bottomJ = baseCorners[j] + offset;

            // pointing away from the middle of the pyramid, and a bit up
            Vector3 outward = (bottomI + bottomJ - offset * 2f).normalized + Vector3.up;

            // a triangle with all 3 edges drawn
            AddTriangle(bottomI, bottomJ, apex,
                        new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, 1),
                        outward, parts);
        }
    }

    // Adds one TRIANGLE face: NeonGrid gets the same edge numbers as NeonShape, with the triangle mark.
    private static void AddTriangle(Vector3 p0, Vector3 p1, Vector3 p2,
                                    Vector3 e0, Vector3 e1, Vector3 e2,
                                    Vector3 outward, MeshParts parts)
    {
        AddTriangle(p0, p1, p2, e0, e1, e2,
                    new Vector4(e0.x, e0.y, e0.z, TriangleMark),
                    new Vector4(e1.x, e1.y, e1.z, TriangleMark),
                    new Vector4(e2.x, e2.y, e2.z, TriangleMark),
                    outward, parts);
    }

    // Adds one triangle. "outward" is the direction the face must look to: if the corners are in the wrong
    // order for that, two of them are swapped (a face is only visible/solid from the side its corners go clockwise).
    // e = the edge numbers for NeonShape (UV1), g = the data for NeonGrid (UV3).
    private static void AddTriangle(Vector3 p0, Vector3 p1, Vector3 p2,
                                    Vector3 e0, Vector3 e1, Vector3 e2,
                                    Vector4 g0, Vector4 g1, Vector4 g2,
                                    Vector3 outward, MeshParts parts)
    {
        Vector3 faceNormal = Vector3.Cross(p1 - p0, p2 - p0);

        if (Vector3.Dot(faceNormal, outward) < 0f)
        {
            Vector3 tempPoint = p1;
            p1 = p2;
            p2 = tempPoint;

            Vector3 tempEdge = e1;
            e1 = e2;
            e2 = tempEdge;

            Vector4 tempGrid = g1;
            g1 = g2;
            g2 = tempGrid;

            faceNormal = -faceNormal;
        }

        faceNormal.Normalize();

        int start = parts.Vertices.Count;

        parts.Vertices.Add(p0);
        parts.Vertices.Add(p1);
        parts.Vertices.Add(p2);

        parts.Normals.Add(faceNormal);
        parts.Normals.Add(faceNormal);
        parts.Normals.Add(faceNormal);

        parts.EdgeData.Add(e0);
        parts.EdgeData.Add(e1);
        parts.EdgeData.Add(e2);

        parts.GridData.Add(g0);
        parts.GridData.Add(g1);
        parts.GridData.Add(g2);

        parts.Triangles.Add(start);
        parts.Triangles.Add(start + 1);
        parts.Triangles.Add(start + 2);
    }

    // Puts the new mesh on the object and removes the one we made last time (so nothing piles up in memory)
    private static void SwapMesh(MeshFilter meshFilter, Mesh mesh)
    {
        Mesh old = meshFilter.sharedMesh;
        meshFilter.sharedMesh = mesh;

        if (old != null && old.name == MeshName)
            DestroyMesh(old);
    }

    // ------------------------------------------------------------------
    // COLLIDERS
    // ------------------------------------------------------------------
    private void FitColliders(Mesh mesh, float colliderWidth, float depth)
    {
        if (Shape != ShapeType.Wedge && FitBoxCollider && TryGetComponent(out BoxCollider box))
        {
            float colliderHeight = Height * ColliderHeight;
            box.size = new Vector3(colliderWidth, colliderHeight, depth);
            box.center = new Vector3(0f, colliderHeight * 0.5f, 0f);
        }

        // a Mesh Collider can only follow a single shape (a convex collider would fill the gaps of a row)
        if ((Count == 1 || Shape == ShapeType.Wedge) && TryGetComponent(out MeshCollider meshCollider))
        {
            meshCollider.sharedMesh = null;
            meshCollider.sharedMesh = mesh;
        }
    }

    private void OnDestroy()
    {
        MeshFilter meshFilter = GetComponent<MeshFilter>();

        if (meshFilter != null && meshFilter.sharedMesh != null && meshFilter.sharedMesh.name == MeshName)
            DestroyMesh(meshFilter.sharedMesh);
    }

    private static void DestroyMesh(Mesh mesh)
    {
        if (Application.isPlaying)
            Destroy(mesh);
        else
            DestroyImmediate(mesh);
    }

#if UNITY_EDITOR
    // ------------------------------------------------------------------
    // MENU: right click in the Hierarchy > Elemento
    // ------------------------------------------------------------------
    // The materials: the first material that uses the "Elemento/NeonShape" shader is picked automatically.
    private static Material FindNeonMaterial()
    {
        Material preferred = ElementoMaterials.Find("M_Level_Shape", "Elemento/NeonShape");

        if (preferred != null)
            return preferred;

        foreach (string guid in AssetDatabase.FindAssets("t:Material"))
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));

            if (material != null && material.shader != null && material.shader.name == "Elemento/NeonShape")
                return material;
        }

        return null;
    }

    private static GameObject CreateShapeObject(string objectName, MenuCommand command)
    {
        GameObject go = new GameObject(objectName);
        GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
        Undo.RegisterCreatedObjectUndo(go, "Create " + objectName);

        MeshRenderer meshRenderer = go.AddComponent<MeshRenderer>();
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;

        Material material = FindNeonMaterial();

        if (material != null)
            meshRenderer.sharedMaterial = material;

        return go;
    }

    // A hexagon bounce pad: a solid hexagon column + a trigger on top with the BouncePad script
    [MenuItem("GameObject/Elemento/Level/Bounce Pad", false, 11)]
    private static void CreateHexPad(MenuCommand command)
    {
        GameObject go = CreateShapeObject("NeonHexPad", command);

        NeonShapeMesh shape = go.AddComponent<NeonShapeMesh>();
        shape.Shape = ShapeType.Prism;
        shape.Sides = 6;
        shape.Radius = 1.5f;
        shape.Height = 0.4f;

        // the solid pad (the player stands on it): a Mesh Collider with Convex ticked follows the hexagon exactly
        MeshCollider solid = go.AddComponent<MeshCollider>();
        solid.convex = true;

        // the trigger on the top: the BouncePad script wants about 0.5 units tall
        GameObject trigger = new GameObject("LaunchTrigger");
        trigger.transform.SetParent(go.transform, false);
        trigger.transform.localPosition = new Vector3(0f, 0.55f, 0f);

        BoxCollider triggerCollider = trigger.AddComponent<BoxCollider>();
        triggerCollider.isTrigger = true;
        triggerCollider.size = new Vector3(2f, 0.5f, 1.6f);   // stays inside the hexagon

        trigger.AddComponent<BouncePad>();

        shape.Build();
        Selection.activeGameObject = go;
    }

    // A 45 degree slope for the foundation: a solid wedge, 2 x 2 x 2, on a convex Mesh Collider.
    // The player walks up it (the controller allows slopes up to 60 degrees).
    // It gets the GROUND material (M_Level_Tutorial, NeonGrid shader), so it looks exactly like the blocks.
    // Change it per world in the Inspector, or with the Material column of the Level Table.
    [MenuItem("GameObject/Elemento/Level/Slope 45", false, 13)]
    private static void CreateSlope45(MenuCommand command)
    {
        GameObject go = CreateShapeObject("Slope_45", command);

        Material ground = ElementoMaterials.Find("M_Level_Tutorial", "Elemento/NeonGrid");

        if (ground != null)
            go.GetComponent<MeshRenderer>().sharedMaterial = ground;

        NeonShapeMesh shape = go.AddComponent<NeonShapeMesh>();
        shape.Shape = ShapeType.Wedge;
        shape.WedgeSize = new Vector3(2f, 2f, 2f);

        MeshCollider solid = go.AddComponent<MeshCollider>();
        solid.convex = true;

        shape.Build();
        Selection.activeGameObject = go;
    }

    // A row of spikes (a trigger with the Hazard script).
    // It starts as TRIANGLES (3 sides = danger in your shape language).
    // For a pyramid: set Sides to 4 and Rotation Offset to 45 (or use the Inspector menu > "Make Pyramid").
    [MenuItem("GameObject/Elemento/Hazards/Spike Row", false, 12)]
    private static void CreateSpikeRow(MenuCommand command)
    {
        GameObject go = CreateShapeObject("SpikeRow", command);

        NeonShapeMesh shape = go.AddComponent<NeonShapeMesh>();
        shape.Shape = ShapeType.Pyramid;
        shape.Sides = 3;
        shape.RotationOffset = 90f;     // one corner points toward +Z, a flat side faces the camera
        shape.Radius = 0.6f;
        shape.Height = 1f;
        shape.Count = 6;
        shape.ColliderHeight = 0.6f;
        shape.ColliderWidth = 0.7f;

        BoxCollider box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;

        go.AddComponent<Hazard>();

        shape.Build();
        Selection.activeGameObject = go;
    }

    // Right click the component title > Make Pyramid: 4 sides, flat faces along the axes, exactly 1 unit wide
    [ContextMenu("Make Pyramid (4 sides)")]
    private void MakePyramid()
    {
        Shape = ShapeType.Pyramid;
        Sides = 4;
        RotationOffset = 45f;
        Radius = 0.7071f;
        Build();
    }

    // Right click the component title > Make Triangle Spikes (3 sides)
    [ContextMenu("Make Triangle Spikes (3 sides)")]
    private void MakeTriangle()
    {
        Shape = ShapeType.Pyramid;
        Sides = 3;
        RotationOffset = 90f;
        Radius = 0.6f;
        Build();
    }
#endif
}