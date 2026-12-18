using System.Collections.Generic;
using UnityEngine;

// IntroCube: the logo cube of the intro, as a real object. The ball breaks it into solid pieces that fall on the floor and STAY there.
// The whole cube and its pieces are in one mesh: the cube is cut once, in Awake. Then the script only writes one number,
// the "Age" (seconds since the break), and the shader (IntroCube.shader) moves every piece. One draw call, no physics, no garbage.
//
// The middle of the cube = this object. The floor = the bottom of the cube, or "Floor Below" lower (a floating cube).
// IntroSequence calls Break() at the impact, or Settle() when the intro is skipped or was already seen.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class IntroCube : MonoBehaviour
{
    [Tooltip("Length of one side (world units).")]
    [Min(0.1f)] public float Size = 2f;

    [Tooltip("Empty space between the bottom of the cube and the floor (world units). 0 = the cube stands on the floor. " +
             "The pieces fall down to the floor.")]
    [Min(0f)] public float FloorBelow = 0f;

    [Header("Logo colour")]
    [Tooltip("On = the sides of the cube use Logo Color below instead of the colour of the material (the material asset is not changed).")]
    public bool UseLogoColor = false;
    [Tooltip("The grey of the logo of the splash screen. Tune it so the screen shows the same grey (the game's tone mapping changes it a little).")]
    [ColorUsage(false, true)] public Color LogoColor = new Color(0.8f, 0.8f, 0.8f, 1f);

    [Header("Pieces")]
    [Range(4, 60)] public int Pieces = 26;
    [Tooltip("Another number = other pieces.")]
    public int Seed = 87;

    [Header("Small chunks (a second set, lighter: they fly further)")]
    [Tooltip("How many small chunks fly out with the big pieces. 0 = none.")]
    [Range(0, 200)] public int SmallChunkCount = 60;
    [Tooltip("Smallest and biggest size of a small chunk (world units).")]
    public Vector2 SmallSizeRange = new Vector2(0.06f, 0.25f);
    [Tooltip("They jump this many times faster than the big pieces and spread this many times wider.")]
    [Min(0.1f)] public float SmallLaunchBoost = 1.4f;
    [Tooltip("Small bounces before a chunk rests (the second one is much lower).")]
    [Range(1, 2)] public int SmallBounce = 2;
    [Tooltip("The ball kicks them this many times harder than the big pieces.")]
    [Min(0f)] public float SmallPushBoost = 2f;
    [Tooltip("No small chunk lands or gets pushed further than this to the left or right (from the middle of the cube). " +
             "Keep it inside the floor, so none of them hangs in the air.")]
    [Min(0.1f)] public float SmallMaxX = 13f;

    [Header("Where they land (from the middle of the cube)")]
    [Tooltip("The pieces spread this far to the left and to the right.")]
    [Min(0f)] public float Spread = 7f;
    [Tooltip("How irregular the places are (world units). 0 = a regular row.")]
    [Min(0f)] public float Disorder = 0.9f;
    [Tooltip("Half the depth of the floor: no piece lands past its edge.")]
    [Min(0.1f)] public float FloorHalfDepth = 1f;

    [Header("Movement")]
    [Tooltip("Slowest and fastest jump of a piece (units per second, upward).")]
    public Vector2 JumpSpeed = new Vector2(2f, 9f);
    [Min(1f)] public float Gravity = 30f;
    [Tooltip("Most full turns a piece makes before it lands.")]
    [Range(0, 4)] public int MaxTurns = 2;

    [Header("Push (the rolling ball nudges the pieces on the floor)")]
    [Tooltip("How close the ball must come to touch a piece (world units, added to the half size of the piece).")]
    [Min(0f)] public float PushRadius = 0.5f;
    [Tooltip("The speed a touched piece gets, as a part of the ball's speed. 0 = the pieces never move.")]
    [Min(0f)] public float PushStrength = 0.3f;
    [Tooltip("How fast a pushed piece slows down (units per second, each second). Higher = it stops sooner.")]
    [Min(0.1f)] public float Friction = 8f;
    [Tooltip("How much a pushed piece turns while it slides (radians per unit slid).")]
    [Min(0f)] public float SpinStrength = 0.6f;

    private const float Bounce = 0.28f;      // the same number is in IntroCube.shader
    private const float AfterGlow = 4f;      // seconds for the pieces to go dim, once they lie on the floor

    private static readonly int AgeId = Shader.PropertyToID("_Age");
    private static readonly int ShadeId = Shader.PropertyToID("_Shade");
    private static readonly int GravityId = Shader.PropertyToID("_Gravity");
    private static readonly int FloorId = Shader.PropertyToID("_Floor");
    private static readonly int PushTexId = Shader.PropertyToID("_PushTex");
    private static readonly int PushCountId = Shader.PropertyToID("_PushCount");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    // the floor, from the middle of the cube
    private float FloorY => -Size * 0.5f - FloorBelow;

    private Material _material;    // our own copy, so the asset never changes
    private Mesh _mesh;
    private float _age;
    private float _end;            // when the last piece has stopped and is dim

    // The push: one pixel per piece in a tiny texture (r, g = slide along X and Z, b = turn). The shader reads it.
    // Everything is made once in Awake: pushing creates no garbage.
    private Texture2D _pushTex;
    private Color[] _pushPixels;
    private Vector3[] _restPos;    // middle of each piece once it lies on the floor (from the middle of the cube)
    private float[] _halfSize;     // half its size, seen from above
    private float[] _stop;         // when it has landed for good (the shader's "stop")
    private Vector2[] _zRange;     // where its middle may go along Z, so it stays on the floor
    private Vector2[] _offset;     // how far it was pushed
    private Vector2[] _slideDir;
    private float[] _yaw, _speed, _side;
    private bool[] _small;         // a small chunk: kicked harder
    private bool[] _touching;      // the ball touches it now: one push per touch
    private CC_ELEMENTO _ball;
    private Vector3 _lastBall;
    private Vector2 _ballVelocity;
    private bool _hasLastBall;

    // one flat side of a piece
    private class Side
    {
        public readonly List<Vector3> Points = new List<Vector3>(8);
        public Vector3 Normal;
        public bool Outer;         // true = a part of the cube we saw, false = a cut
    }

    public bool IsBroken { get; private set; }

    private void Awake()
    {
        var body = GetComponent<MeshRenderer>();
        if (body.sharedMaterial == null)
        {
            Debug.LogWarning("IntroCube: no material, the cube will not be seen.", this);
            enabled = false;
            return;
        }

        _material = body.material;
        _material.SetFloat(AgeId, 0f);
        _material.SetFloat(GravityId, Gravity);
        _material.SetFloat(FloorId, FloorY);
        if (UseLogoColor) _material.SetColor(ColorId, LogoColor);

        _mesh = BuildMesh();
        GetComponent<MeshFilter>().sharedMesh = _mesh;

        int count = Mathf.Max(1, _restPos.Length);
        _pushTex = new Texture2D(count, 1, TextureFormat.RGBAFloat, false, true)
        {
            name = "IntroCube Push", hideFlags = HideFlags.DontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
        };
        _pushPixels = new Color[count];
        _pushTex.SetPixels(_pushPixels);
        _pushTex.Apply(false);
        _material.SetTexture(PushTexId, _pushTex);
        _material.SetFloat(PushCountId, count);

        enabled = false;   // nothing to do until the break
    }

    private void Start()
    {
        _ball = FindFirstObjectByType<CC_ELEMENTO>();
    }

    private void OnDestroy()
    {
        if (_material != null) Destroy(_material);
        if (_mesh != null) Destroy(_mesh);
        if (_pushTex != null) Destroy(_pushTex);
    }

    // 0 = flat white like the logo, 1 = a solid object with lighter and darker sides
    public void SetShade(float shade)
    {
        if (_material != null) _material.SetFloat(ShadeId, shade);
    }

    // 0 = not seen (black), 1 = fully seen. Used to fade the cube in on the black screen.
    public void SetFade(float fade)
    {
        if (_material != null) _material.SetFloat(FadeId, Mathf.Clamp01(fade));
    }

    public void Break()
    {
        if (_material == null || IsBroken) return;

        IsBroken = true;
        SetShade(1f);
        SetFade(1f);
        _age = 0f;
        enabled = true;
    }

    // Straight to the end: the pieces already lie on the floor
    public void Settle()
    {
        if (_material == null) return;

        IsBroken = true;
        SetShade(1f);
        SetFade(1f);
        _age = _end;
        _material.SetFloat(AgeId, _age);
        enabled = true;    // the pieces lie there: the ball can push them
    }

    private void Update()
    {
        if (_age < _end)
        {
            _age = Mathf.Min(_age + Time.deltaTime, _end);
            _material.SetFloat(AgeId, _age);
        }

        UpdatePush(Time.deltaTime);
    }

    // The ball touches a piece that lies on the floor: the piece gets one push (in the direction the ball rolls),
    // slides and turns a little, then friction stops it. Only the drawing moves: it has no collider, so it never
    // blocks or lifts the ball.
    private void UpdatePush(float dt)
    {
        if (_ball == null || dt <= 0f || PushStrength <= 0f) return;

        Vector3 ball = transform.InverseTransformPoint(_ball.BallCenterPosition);
        Vector3 velocity = _hasLastBall ? (ball - _lastBall) / dt : Vector3.zero;
        _lastBall = ball;
        _hasLastBall = true;

        // the speed of the ball, a little smoothed (only for the pieces): one uneven frame must not throw a piece far
        _ballVelocity = Vector2.Lerp(_ballVelocity, new Vector2(velocity.x, velocity.z), 1f - Mathf.Exp(-dt * 15f));
        Vector2 rolling = _ballVelocity;
        float speed = rolling.magnitude;
        float aboveFloor = ball.y - FloorY;
        bool onFloor = aboveFloor > -0.5f && aboveFloor < 1.5f;
        float bigMaxX = Spread + Disorder;
        bool changed = false;

        for (int i = 0; i < _restPos.Length; i++)
        {
            if (_age < _stop[i]) continue;   // still flying: the shader moves it

            Vector2 middle = new Vector2(_restPos[i].x + _offset[i].x, _restPos[i].z + _offset[i].y);
            Vector2 away = middle - new Vector2(ball.x, ball.z);
            float reach = PushRadius + _halfSize[i];
            float distance2 = away.sqrMagnitude;

            if (onFloor && distance2 < reach * reach)
            {
                if (!_touching[i] && speed > 0.5f)
                {
                    _touching[i] = true;
                    Vector2 roll = rolling / speed;
                    Vector2 radial = distance2 > 1e-6f ? away / Mathf.Sqrt(distance2) : roll;
                    float kick = PushStrength * speed * (_small[i] ? SmallPushBoost : 1f);

                    // only when the ball rolls toward the piece, and never slower than it already slides
                    if (Vector2.Dot(roll, radial) > 0f && kick > _speed[i])
                    {
                        _speed[i] = kick;
                        _slideDir[i] = (roll * 0.7f + radial * 0.3f).normalized;
                        _side[i] = Mathf.Clamp(roll.x * radial.y - roll.y * radial.x, -1f, 1f);   // touched on its left or right
                    }
                }
            }
            else if (distance2 > reach * reach * 1.3f)
            {
                _touching[i] = false;
            }

            if (_speed[i] <= 0f) continue;

            _offset[i] += _slideDir[i] * (_speed[i] * dt);
            _yaw[i] += SpinStrength * _speed[i] * _side[i] * dt;
            _speed[i] = Mathf.Max(0f, _speed[i] - Friction * dt);

            // it stays on the floor
            float maxX = _small[i] ? SmallMaxX : bigMaxX;
            _offset[i].x = Mathf.Clamp(_restPos[i].x + _offset[i].x, -maxX, maxX) - _restPos[i].x;
            _offset[i].y = Mathf.Clamp(_restPos[i].z + _offset[i].y, _zRange[i].x, _zRange[i].y) - _restPos[i].z;

            _pushPixels[i] = new Color(_offset[i].x, _offset[i].y, _yaw[i], 0f);
            changed = true;
        }

        if (!changed) return;

        _pushTex.SetPixels(_pushPixels);
        _pushTex.Apply(false);
    }

    // ------------------------------------------------------------------
    // THE MESH (built once, in Awake)
    // ------------------------------------------------------------------
    private Mesh BuildMesh()
    {
        var random = new System.Random(Seed);
        float half = Size * 0.5f;

        Vector3[] middles = PickMiddles(random, half);
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var face = new List<Vector4>();      // x, y = place on the side of the cube (0 to 1), z = 1 on the outside, w = random
        var center = new List<Vector4>();    // xyz = middle of the piece, w = jump speed
        var turn = new List<Vector4>();      // xyz = axis, w = angle until it lies flat
        var rest = new List<Vector4>();      // x, y = move along X and Z, z = height of the middle on the floor, w = time of the landing
        var slot = new List<Vector2>();      // x = number of the piece (its pixel in the push texture), -1 = the whole cube, y = 1: bounces twice
        var triangles = new List<int>();
        var restPos = new List<Vector3>();
        var halfSize = new List<float>();
        var stop = new List<float>();
        var zRange = new List<Vector2>();
        var small = new List<bool>();
        _end = 0f;

        // left pieces land on the left, right pieces on the right, at regular steps so they do not pile up
        var order = new int[middles.Length];
        var keys = new float[middles.Length];
        for (int i = 0; i < order.Length; i++)
        {
            order[i] = i;
            keys[i] = middles[i].x;
        }
        System.Array.Sort(keys, order);

        // the small chunks come after the big pieces and have their own random numbers: the big pieces stay the same as without them
        var bigRandom = random;
        var smallRandom = new System.Random(Seed + 1);

        for (int rank = 0; rank < order.Length + SmallChunkCount; rank++)
        {
            bool isSmall = rank >= order.Length;
            random = isSmall ? smallRandom : bigRandom;
            List<Side> piece = isSmall ? SmallChunk(random, half) : CutPiece(middles, order[rank], half);
            if (piece.Count < 4) continue;

            // the middle of the piece, and its biggest side: it will lie on that one
            Vector3 middle = Vector3.zero;
            int count = 0;
            Side bottom = null;
            float biggest = 0f;

            foreach (Side side in piece)
            {
                foreach (Vector3 p in side.Points)
                {
                    middle += p;
                    count++;
                }

                float area = Area(side);
                if (area <= biggest) continue;
                biggest = area;
                bottom = side;
            }
            middle /= count;
            if (bottom == null) continue;

            Quaternion flat = Quaternion.AngleAxis(Next(random, 0f, 360f), Vector3.up) * Quaternion.FromToRotation(bottom.Normal, Vector3.down);
            float height = Vector3.Dot(bottom.Points[0] - middle, bottom.Normal);

            // how much room it takes along the depth of the floor, once it lies there
            float near = 0f, far = 0f, wide = 0f;
            foreach (Side side in piece)
            {
                foreach (Vector3 p in side.Points)
                {
                    Vector3 lying = flat * (p - middle);
                    near = Mathf.Min(near, lying.z);
                    far = Mathf.Max(far, lying.z);
                    wide = Mathf.Max(wide, new Vector2(lying.x, lying.z).magnitude);
                }
            }

            float zMin = -FloorHalfDepth - near, zMax = FloorHalfDepth - far;
            float targetX, targetZ, jump;
            if (isSmall)
            {
                // anywhere on the floor, further than the big ones
                float place = Next(random, -1f, 1f);
                targetX = Mathf.Sign(place) * Mathf.Pow(Mathf.Abs(place), 0.8f) * Spread * SmallLaunchBoost + Next(random, -Disorder, Disorder);
                targetX = Mathf.Clamp(targetX, -SmallMaxX, SmallMaxX);
                targetZ = Next(random, -FloorHalfDepth, FloorHalfDepth);
                jump = Next(random, JumpSpeed.x, JumpSpeed.y) * SmallLaunchBoost;
            }
            else
            {
                // most pieces land behind the line of the ball, so they do not hide it
                float place = (rank + 0.5f) / order.Length * 2f - 1f;
                targetX = Mathf.Sign(place) * Mathf.Pow(Mathf.Abs(place), 1.3f) * Spread + Next(random, -Disorder, Disorder);
                targetZ = random.NextDouble() < 0.72 ? FloorHalfDepth : -FloorHalfDepth;
                jump = Next(random, JumpSpeed.x, JumpSpeed.y);
            }
            targetZ = zMin < zMax ? Mathf.Clamp(targetZ, zMin, zMax) : 0f;

            float restY = FloorY + height;
            float land = (jump + Mathf.Sqrt(Mathf.Max(0f, jump * jump + 2f * Gravity * (middle.y - restY)))) / Gravity;
            float bounceTime = 2f * Bounce * (Gravity * land - jump) / Gravity;
            bool twice = isSmall && SmallBounce > 1;
            if (twice) bounceTime *= 1f + Bounce;   // the second bounce starts with the speed left by the first one
            _end = Mathf.Max(_end, land + bounceTime + AfterGlow);

            flat.ToAngleAxis(out float degrees, out Vector3 axis);
            if (degrees > 180f)
            {
                degrees = 360f - degrees;
                axis = -axis;
            }
            float angle = degrees * Mathf.Deg2Rad + random.Next(0, MaxTurns + 1) * Mathf.PI * 2f;

            var centerData = new Vector4(middle.x, middle.y, middle.z, jump);
            var turnData = new Vector4(axis.x, axis.y, axis.z, angle);
            var restData = new Vector4(targetX - middle.x, targetZ - middle.z, restY, land);
            float tone = (float)random.NextDouble();

            // for the push (same numbers as the shader's "stop")
            var slotData = new Vector2(restPos.Count, twice ? 1f : 0f);
            restPos.Add(new Vector3(targetX, restY, targetZ));
            halfSize.Add(wide * 0.7f);
            stop.Add(land + bounceTime);
            small.Add(isSmall);
            zRange.Add(zMin < zMax ? new Vector2(zMin, zMax) : Vector2.zero);

            foreach (Side side in piece)
            {
                int first = positions.Count;
                foreach (Vector3 p in side.Points)
                {
                    Vector2 onFace = side.Outer ? OnFace(p, side.Normal, half) : Vector2.zero;
                    positions.Add(p);
                    normals.Add(side.Normal);
                    face.Add(new Vector4(onFace.x, onFace.y, side.Outer ? 1f : 0f, tone));
                    center.Add(centerData);
                    turn.Add(turnData);
                    rest.Add(restData);
                    slot.Add(slotData);
                }

                for (int i = 2; i < side.Points.Count; i++)
                {
                    triangles.Add(first);
                    triangles.Add(first + i - 1);
                    triangles.Add(first + i);
                }
            }
        }

        // the whole cube, without any cut: the shader shows it until the break (between the pieces, thin cracks would sparkle)
        foreach (Side side in WholeCube(half))
        {
            int first = positions.Count;
            foreach (Vector3 p in side.Points)
            {
                Vector2 onFace = OnFace(p, side.Normal, half);
                positions.Add(p);
                normals.Add(side.Normal);
                face.Add(new Vector4(onFace.x, onFace.y, 1f, 0f));
                center.Add(Vector4.zero);
                turn.Add(new Vector4(0f, 1f, 0f, 0f));
                rest.Add(Vector4.zero);   // landing time 0 = "I am the whole cube"
                slot.Add(new Vector2(-1f, 0f));
            }
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        var mesh = new Mesh { name = "IntroCube (built)", hideFlags = HideFlags.DontSave };
        mesh.SetVertices(positions);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, face);
        mesh.SetUVs(1, center);
        mesh.SetUVs(2, turn);
        mesh.SetUVs(3, rest);
        mesh.SetUVs(4, slot);
        mesh.SetTriangles(triangles, 0);

        int pieces = restPos.Count;
        _restPos = restPos.ToArray();
        _halfSize = halfSize.ToArray();
        _stop = stop.ToArray();
        _zRange = zRange.ToArray();
        _small = small.ToArray();
        _offset = new Vector2[pieces];
        _slideDir = new Vector2[pieces];
        _yaw = new float[pieces];
        _speed = new float[pieces];
        _side = new float[pieces];
        _touching = new bool[pieces];

        // the shader moves the pieces: a box that always holds them, so Unity never hides them too early
        // (taller by twice the gap: the box is centred on the cube, and the floor is lower)
        float reachX = SmallChunkCount > 0 ? Mathf.Max(Spread + Disorder, SmallMaxX) : Spread + Disorder;
        float topJump = JumpSpeed.y * (SmallChunkCount > 0 ? Mathf.Max(1f, SmallLaunchBoost) : 1f);
        float reachY = Mathf.Max(Size * 3f + FloorBelow, Size + topJump * topJump / (2f * Gravity));
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(reachX * 2f + Size * 2f, reachY * 2f, Size * 2f));
        mesh.UploadMeshData(true);
        return mesh;
    }

    // One point per piece. Each new point is the best of 12 tries (the farthest from the others), so the pieces have similar sizes.
    private Vector3[] PickMiddles(System.Random random, float half)
    {
        var middles = new Vector3[Pieces];
        for (int i = 0; i < Pieces; i++)
        {
            float best = -1f;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector3 p = new Vector3(Next(random, -half, half), Next(random, -half, half), Next(random, -half, half));
                float closest = float.MaxValue;
                for (int j = 0; j < i; j++) closest = Mathf.Min(closest, (p - middles[j]).sqrMagnitude);

                if (closest <= best) continue;
                best = closest;
                middles[i] = p;
            }
        }
        return middles;
    }

    // A small chunk somewhere inside the cube: a crooked box whose top is smaller than its bottom and shifted (so its sides stay flat)
    private List<Side> SmallChunk(System.Random random, float half)
    {
        float size = Next(random, SmallSizeRange.x, SmallSizeRange.y);
        Vector3 scale = new Vector3(Next(random, 0.6f, 1f), Next(random, 0.45f, 0.9f), Next(random, 0.5f, 1f)) * (size * 0.5f);
        float top = Next(random, 0.35f, 0.85f);
        Vector3 shift = new Vector3(Next(random, -0.4f, 0.4f), 0f, Next(random, -0.4f, 0.4f));
        Quaternion turned = Quaternion.Euler(Next(random, 0f, 360f), Next(random, 0f, 360f), Next(random, 0f, 360f));
        float room = Mathf.Max(0f, half - size);
        Vector3 place = new Vector3(Next(random, -room, room), Next(random, -room, room), Next(random, -room, room));

        List<Side> sides = WholeCube(1f);
        foreach (Side side in sides)
        {
            for (int i = 0; i < side.Points.Count; i++)
            {
                Vector3 p = side.Points[i];
                if (p.y > 0f) p = new Vector3(p.x * top, p.y, p.z * top) + shift;
                side.Points[i] = place + turned * Vector3.Scale(p, scale);
            }

            // the new direction of the side (its corners are in order, so this always points out)
            side.Normal = Vector3.Cross(side.Points[1] - side.Points[0], side.Points[2] - side.Points[0]).normalized;
            side.Outer = false;
        }
        return sides;
    }

    private static List<Side> WholeCube(float half)
    {
        var sides = new List<Side>(12);
        Vector3[] directions = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        foreach (Vector3 n in directions)
        {
            Vector3 u = new Vector3(Mathf.Abs(n.y), Mathf.Abs(n.z), Mathf.Abs(n.x));
            Vector3 v = Vector3.Cross(n, u);
            var side = new Side { Normal = n, Outer = true };
            AddSorted(side, new List<Vector3> { (n + u + v) * half, (n + u - v) * half, (n - u - v) * half, (n - u + v) * half });
            sides.Add(side);
        }
        return sides;
    }

    // The part of the cube that is closer to this point than to any other one. Always a solid shape without holes.
    private static List<Side> CutPiece(Vector3[] middles, int index, float half)
    {
        List<Side> sides = WholeCube(half);
        var corners = new List<Vector3>();

        for (int other = 0; other < middles.Length; other++)
        {
            if (other == index) continue;

            Vector3 away = (middles[other] - middles[index]).normalized;
            Vector3 onPlane = (middles[other] + middles[index]) * 0.5f;
            corners.Clear();

            for (int s = sides.Count - 1; s >= 0; s--)
            {
                List<Vector3> points = sides[s].Points;
                var kept = new Side { Normal = sides[s].Normal, Outer = sides[s].Outer };

                for (int i = 0; i < points.Count; i++)
                {
                    Vector3 p = points[i];
                    Vector3 q = points[(i + 1) % points.Count];
                    float dp = Vector3.Dot(p - onPlane, away);
                    float dq = Vector3.Dot(q - onPlane, away);

                    if (dp <= 0f) kept.Points.Add(p);
                    if ((dp < 0f && dq > 0f) || (dp > 0f && dq < 0f))
                    {
                        Vector3 cut = Vector3.Lerp(p, q, dp / (dp - dq));
                        kept.Points.Add(cut);
                        AddOnce(corners, cut);
                    }
                }

                if (kept.Points.Count >= 3) sides[s] = kept;
                else sides.RemoveAt(s);
            }

            if (corners.Count < 3) continue;

            // close the cut with a new side
            var cap = new Side { Normal = away, Outer = false };
            AddSorted(cap, corners);
            sides.Add(cap);
        }

        return sides;
    }

    private static void AddOnce(List<Vector3> points, Vector3 p)
    {
        for (int i = 0; i < points.Count; i++)
        {
            if ((points[i] - p).sqrMagnitude < 1e-8f) return;
        }
        points.Add(p);
    }

    // Puts the corners of a side in order around its middle (clockwise seen from outside, like Unity wants)
    private static void AddSorted(Side side, List<Vector3> corners)
    {
        Vector3 middle = Vector3.zero;
        foreach (Vector3 p in corners) middle += p;
        middle /= corners.Count;

        Vector3 u = (corners[0] - middle).normalized;
        Vector3 v = Vector3.Cross(side.Normal, u);

        side.Points.AddRange(corners);
        side.Points.Sort((p, q) =>
            Mathf.Atan2(Vector3.Dot(p - middle, v), Vector3.Dot(p - middle, u))
                .CompareTo(Mathf.Atan2(Vector3.Dot(q - middle, v), Vector3.Dot(q - middle, u))));
    }

    private static float Area(Side side)
    {
        Vector3 sum = Vector3.zero;
        for (int i = 2; i < side.Points.Count; i++)
            sum += Vector3.Cross(side.Points[i - 1] - side.Points[0], side.Points[i] - side.Points[0]);
        return sum.magnitude * 0.5f;
    }

    // The logo has the same drawing on its 3 visible sides, measured from the corner where they meet (left, top, front).
    // The 3 hidden sides use the opposite corner.
    private static Vector2 OnFace(Vector3 p, Vector3 normal, float half)
    {
        bool visible = normal.y > 0.5f || normal.x < -0.5f || normal.z < -0.5f;
        Vector3 corner = new Vector3(-half, half, -half) * (visible ? 1f : -1f);
        Vector3 d = new Vector3(Mathf.Abs(p.x - corner.x), Mathf.Abs(p.y - corner.y), Mathf.Abs(p.z - corner.z)) / (2f * half);

        if (Mathf.Abs(normal.x) > 0.5f) return new Vector2(d.y, d.z);
        if (Mathf.Abs(normal.y) > 0.5f) return new Vector2(d.x, d.z);
        return new Vector2(d.x, d.y);
    }

    private static float Next(System.Random random, float min, float max)
    {
        return min + (max - min) * (float)random.NextDouble();
    }

    // the mesh only exists in Play mode: show where the cube and its pieces will be
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.white;
        Gizmos.DrawWireCube(transform.position, Vector3.one * Size);
        Gizmos.color = new Color(1f, 1f, 1f, 0.4f);
        Gizmos.DrawWireCube(transform.position + Vector3.up * FloorY, new Vector3(Spread * 2f, 0.02f, FloorHalfDepth * 2f));
    }
}
