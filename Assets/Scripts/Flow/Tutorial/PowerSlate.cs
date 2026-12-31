using TMPro;
using UnityEngine;

// PowerSlate: the big 3D "power captured" title that appears around the ball right after the break
// (look: AI_CONTEXT/Reference/power_slate.webp). It lives in the 3D world, facing the camera, only during the celebration.
//
// HOW IT IS USED: PowerUnlockCeremony creates it when the scene loads (from CeremonyProfile > Slate > Prefab),
// calls Setup(profile) once, then Play(ball, camera rotation) at the break. The ceremony waits "Slate Hold" seconds.
// While it waits, this script plays: title slams in -> rings and labels type in -> bar fills -> 3 s to read -> glitch out.
//
// NOTHING IS CREATED DURING THE CEREMONY: every renderer is already on from the scene start, but the whole slate is
// shrunk to almost nothing (invisible). Play() gives it its size back. (Switching renderers on in the middle of the
// ceremony cost a 36-55 ms frame: the culling had to take in new renderers.)
//
// THE PIECES OF EACH ELEMENT (rocks, drops, wind, vapour, glider wing, orbs, ghost trail) are switched on in the PowerSlateProfile and drawn by
// PowerSlateShapes.cs when the scene loads. With the default values nothing is added: Base looks as before.
//
// The texts, colours and timings come from the PowerSlateProfile. The layout (where each piece sits) is this prefab:
// move the children in the prefab to change it. Menu option Flashes OFF: no blinking glitch, only smooth fades.
public class PowerSlate : MonoBehaviour
{
    [Header("Title")]
    [Tooltip("The group of the title, tilted in 3D on a diagonal. It slams in.")]
    public Transform TitleGroup;
    public TMP_Text TitleText;
    [Tooltip("The blurred copy behind the title.")]
    public TMP_Text TitleHalo;
    [Tooltip("Copies behind the title, darker: they draw the thickness of the letters.")]
    public TMP_Text[] TitleDepth = new TMP_Text[0];

    [Header("Rings around the ball")]
    public Transform RingsGroup;
    [Tooltip("The orbit ellipses (Line Renderers). Their shape is made here, their tilt is their own rotation.")]
    public LineRenderer[] Orbits = new LineRenderer[0];
    [Tooltip("Half width and half height of the orbit ellipses (world units).")]
    public Vector2 OrbitRadii = new Vector2(2.1f, 0.75f);
    [Tooltip("The glowing rings around the core (Line Renderers), one radius each.")]
    public LineRenderer[] CoreRings = new LineRenderer[0];
    public float[] CoreRingRadii = { 0.75f, 0.95f };
    [Tooltip("Small electron spheres: 2 per orbit (first 2 on orbit 1, next 2 on orbit 2).")]
    public Transform[] Electrons = new Transform[0];
    [Tooltip("The short radial dashes (the mesh is made here).")]
    public MeshFilter Dashes;
    [Min(1)] public int DashCount = 10;
    [Tooltip("Inner and outer radius of the dashes.")]
    public Vector2 DashRadii = new Vector2(1.2f, 1.45f);
    [Min(0.005f)] public float DashWidth = 0.04f;
    [Tooltip("The lightning filaments around the ball (the mesh is made and reshaped here, material ElectricArc).")]
    public MeshFilter Filaments;
    [Range(1, 12)] public int FilamentCount = 7;
    [Tooltip("Filaments start on this radius (the ball) and end between X and Y.")]
    public float FilamentStart = 0.5f;
    public Vector2 FilamentEnd = new Vector2(1.1f, 2.1f);
    [Min(0.005f)] public float FilamentWidth = 0.05f;
    [Range(0f, 0.5f)] public float FilamentJag = 0.18f;

    [Header("Labels")]
    public Transform LabelsGroup;
    public TMP_Text Subtitle;
    [Tooltip("The thin lines above and under the subtitle.")]
    public LineRenderer[] Rules = new LineRenderer[0];
    public TMP_Text StatLabel;
    public TMP_Text StatValue;
    public LineRenderer BarBack;
    [Tooltip("The glowing bar that fills (2 points: its second point moves).")]
    public LineRenderer BarFill;
    [Tooltip("The 4 callouts, in the order of the profile texts.")]
    public TMP_Text[] Callouts = new TMP_Text[0];
    public LineRenderer[] CalloutLines = new LineRenderer[0];
    public Renderer[] CalloutDots = new Renderer[0];
    public TMP_Text CornerLeft;
    public TMP_Text CornerRight;

    [Header("Materials (copied at the start, the assets never change)")]
    [Tooltip("M_Slate_Line: orbits, rings, callout lines, rules, the empty bar.")]
    public Material LineMaterial;
    [Tooltip("M_Slate_Dot: electrons and callout dots.")]
    public Material DotMaterial;
    [Tooltip("M_Slate_Dash: radial dashes.")]
    public Material DashMaterial;
    [Tooltip("M_Slate_Bar: the full part of the bar.")]
    public Material BarMaterial;
    [Tooltip("M_Slate_Filament: shader Elemento/Tutorial/ElectricArc.")]
    public Material FilamentMaterial;

    [Header("Motion")]
    [Tooltip("The title starts this much bigger, then lands at its size.")]
    [Range(1f, 3f)] public float SlamScale = 1.45f;
    [Tooltip("Flashes ON: how far the pieces jump sideways during the glitch (world units).")]
    [Range(0f, 1f)] public float GlitchShift = 0.3f;
    [Tooltip("Flashes ON: new glitch positions per second.")]
    [Range(1f, 40f)] public float GlitchRate = 18f;

    public bool IsPlaying => _playing;

    private const int FilamentSegments = 8;
    private const float Hidden = 0.0001f;
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
    private static readonly int FaceColorId = Shader.PropertyToID("_FaceColor");
    private static readonly int SpecularColorId = Shader.PropertyToID("_SpecularColor");
    private static readonly int BallPositionId = Shader.PropertyToID("_BallPosition");

    private PowerSlateProfile _profile;
    private bool _ready;
    private bool _playing;
    private bool _soft;           // Flashes OFF
    private float _time;
    private Vector3 _scale = Vector3.one;
    private Vector3 _titleScale = Vector3.one;
    private Vector3 _titlePos, _ringsPos, _labelsPos;

    // our own material copies, one per group that fades on its own
    private Material _rings, _dots, _dash, _labelLines, _calloutDots, _bar, _filament, _title, _halo;
    private Color _titleGlow, _haloColor;

    // the pieces of the element (empty for Base)
    private Material _orbiter, _ribbon, _canopy;
    private readonly System.Collections.Generic.List<Mesh> _pieceMeshes = new System.Collections.Generic.List<Mesh>();
    private Transform[] _extraRings = new Transform[0];
    private int _firstOrbit;      // 0, or the last orbit when the profile wants only one
    private bool _spin;           // the orbiters are rocks
    private Transform[] _movers = new Transform[0];      // what turns on the orbits (the prefab's Electrons, plus copies for the orbs)
    private Material[] _orbs = new Material[0];          // one per orb, each has its colour
    private Material _arrow, _ghost;
    private Transform[] _arrows = new Transform[0];
    private Transform[] _ghosts = new Transform[0];

    private Vector3 _barStart, _barEnd;
    private int _shownValue = -1;
    private char[] _valueChars = new char[16];   // the counter is written here (no new string each frame)
    private string _suffix = "%";

    private Mesh _filamentMesh, _dashMesh;
    private Vector3[] _filVerts;
    private Vector2[] _filUvs;
    private float _nextShape;
    private float _glitchNext;
    private Vector3 _glitchTitle, _glitchRings, _glitchLabels;
    private float _glitchAlpha = 1f;

    // ------------------------------------------------------------------
    // ONCE, when the scene loads
    // ------------------------------------------------------------------
    public void Setup(PowerSlateProfile profile)
    {
        _profile = profile;
        if (_profile == null)
        {
            Debug.LogWarning("PowerSlate: no profile, the slate stays hidden.", this);
            return;
        }

        _scale = transform.localScale;
        if (TitleGroup != null) { _titleScale = TitleGroup.localScale * _profile.TitleScale; _titlePos = TitleGroup.localPosition; }
        if (RingsGroup != null) _ringsPos = RingsGroup.localPosition;
        if (LabelsGroup != null) _labelsPos = LabelsGroup.localPosition;

        Color power = _profile.PowerColor;

        // materials
        _rings = Copy(LineMaterial, power);
        _labelLines = Copy(LineMaterial, power * 0.6f);
        _dots = Copy(DotMaterial, power);
        _calloutDots = Copy(DotMaterial, power);
        _dash = Copy(DashMaterial, power);
        _bar = Copy(BarMaterial, power * 1.4f);
        _filament = Copy(FilamentMaterial, power * 1.8f);

        Use(Orbits, _rings);
        Use(CoreRings, _rings);
        for (int i = 0; i < Electrons.Length; i++)
            if (Electrons[i] != null && Electrons[i].TryGetComponent(out Renderer r)) r.sharedMaterial = _dots;
        Use(Rules, _labelLines);
        Use(CalloutLines, _labelLines);
        if (BarBack != null) BarBack.sharedMaterial = _labelLines;
        if (BarFill != null) BarFill.sharedMaterial = _bar;
        for (int i = 0; i < CalloutDots.Length; i++) if (CalloutDots[i] != null) CalloutDots[i].sharedMaterial = _calloutDots;
        if (Dashes != null && Dashes.TryGetComponent(out MeshRenderer dashRenderer)) dashRenderer.sharedMaterial = _dash;
        if (Filaments != null && Filaments.TryGetComponent(out MeshRenderer filRenderer)) filRenderer.sharedMaterial = _filament;

        // texts
        SetText(TitleText, _profile.Title, _profile.TitleFace);
        SetText(TitleHalo, _profile.Title, Color.white);
        for (int i = 0; i < TitleDepth.Length; i++)
        {
            // each copy further back is a bit darker
            float dark = 1f - 0.5f * i / Mathf.Max(1, TitleDepth.Length);
            Color c = _profile.BevelShadow * dark;
            c.a = 1f;
            SetText(TitleDepth[i], _profile.Title, c);
        }

        if (TitleText != null)
        {
            _title = TitleText.fontMaterial;   // our own copy of the title material
            _titleGlow = _profile.TitleGlow;
            if (_title.HasProperty(GlowColorId)) _title.SetColor(GlowColorId, _titleGlow);
            if (_title.HasProperty(SpecularColorId)) _title.SetColor(SpecularColorId, _profile.BevelHighlight);
        }

        if (TitleHalo != null)
        {
            _halo = TitleHalo.fontMaterial;
            _haloColor = _profile.HaloColor;
            if (_halo.HasProperty(FaceColorId)) _halo.SetColor(FaceColorId, _haloColor);
        }

        SetText(Subtitle, _profile.Subtitle, _profile.LabelColor);
        SetText(StatLabel, _profile.StatLabel, _profile.LabelColor);
        _suffix = _profile.StatSuffix ?? "";
        _valueChars = new char[12 + _suffix.Length];
        SetText(StatValue, "", _profile.StatValueColor);
        for (int i = 0; i < Callouts.Length; i++)
            SetText(Callouts[i], _profile.Callouts != null && i < _profile.Callouts.Length ? _profile.Callouts[i] : "", _profile.SmallTextColor);
        SetText(CornerLeft, _profile.CornerLeft, _profile.SmallTextColor);
        SetText(CornerRight, _profile.CornerRight, _profile.SmallTextColor);

        // shapes
        for (int i = 0; i < Orbits.Length; i++) Ellipse(Orbits[i], OrbitRadii.x, OrbitRadii.y);
        for (int i = 0; i < CoreRings.Length; i++)
        {
            float radius = CoreRingRadii != null && i < CoreRingRadii.Length ? CoreRingRadii[i] : 0.8f;
            Ellipse(CoreRings[i], radius, radius);
        }

        if (BarFill != null && BarFill.positionCount >= 2)
        {
            _barStart = BarFill.GetPosition(0);
            _barEnd = BarFill.GetPosition(BarFill.positionCount - 1);
        }

        BuildDashes();
        if (_profile.Lightning) BuildFilaments();
        else if (Filaments != null) Filaments.gameObject.SetActive(false);
        BuildElementPieces(power);

        _ready = true;
        Hide();
    }

    private void OnDestroy()
    {
        Destroy(_rings); Destroy(_labelLines); Destroy(_dots); Destroy(_calloutDots);
        Destroy(_dash); Destroy(_bar); Destroy(_filament); Destroy(_title); Destroy(_halo);
        Destroy(_orbiter); Destroy(_ribbon); Destroy(_canopy); Destroy(_arrow); Destroy(_ghost);
        for (int i = 0; i < _orbs.Length; i++) Destroy(_orbs[i]);
        for (int i = 0; i < _pieceMeshes.Count; i++) Destroy(_pieceMeshes[i]);
        if (_filamentMesh != null) Destroy(_filamentMesh);
        if (_dashMesh != null) Destroy(_dashMesh);
    }

    private static Material Copy(Material source, Color color)
    {
        if (source == null) return null;
        Material copy = new Material(source);
        if (copy.HasProperty(ColorId)) copy.SetColor(ColorId, color);
        return copy;
    }

    private static void Use(LineRenderer[] lines, Material material)
    {
        for (int i = 0; i < lines.Length; i++) if (lines[i] != null) lines[i].sharedMaterial = material;
    }

    private static void SetText(TMP_Text text, string value, Color color)
    {
        if (text == null) return;
        text.text = value;
        text.color = color;
    }

    private static void Ellipse(LineRenderer line, float rx, float ry)
    {
        if (line == null) return;
        const int points = 96;
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = points;
        for (int i = 0; i < points; i++)
        {
            float a = i * Mathf.PI * 2f / points;
            line.SetPosition(i, new Vector3(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry, 0f));
        }
    }

    // Rocks, drops, wind, vapour, wing, extra rings: only what the profile asks for
    private void BuildElementPieces(Color power)
    {
        PowerSlateProfile p = _profile;

        // one orbit instead of two: we keep the last one, it crosses the title (the first one goes the same way as the title)
        _firstOrbit = p.SecondOrbit ? 0 : Mathf.Max(0, Orbits.Length - 1);
        for (int i = 0; i < _firstOrbit; i++) if (Orbits[i] != null) Orbits[i].enabled = false;

        // what turns on the orbits
        bool solid = p.Orbiters == PowerSlateProfile.OrbiterKind.Rocks || p.Orbiters == PowerSlateProfile.OrbiterKind.Drops;
        if (solid && p.OrbiterMaterial == null)
        {
            Debug.LogWarning("PowerSlate: " + p.name + " has no Orbiter Material, the dots are used.", p);
            solid = false;
        }

        if (solid) _orbiter = Copy(p.OrbiterMaterial, power);
        _spin = solid && p.Orbiters == PowerSlateProfile.OrbiterKind.Rocks;
        _movers = Electrons;
        if (p.Orbiters == PowerSlateProfile.OrbiterKind.Orbs)
            BuildCards(p.OrbColors != null ? p.OrbColors.Length : 0, false, power);
        else if (p.Orbiters == PowerSlateProfile.OrbiterKind.Flames)
            BuildCards(p.FlameCount, true, power);

        Mesh drop = solid && !_spin ? Keep(PowerSlateShapes.Drop()) : null;

        for (int i = 0; i < Electrons.Length; i++)
        {
            Transform e = Electrons[i];
            if (e == null) continue;

            if (p.Orbiters == PowerSlateProfile.OrbiterKind.None) { e.gameObject.SetActive(false); continue; }
            if (!solid || !e.TryGetComponent(out MeshFilter filter) || !e.TryGetComponent(out MeshRenderer body)) continue;

            filter.sharedMesh = _spin ? Keep(PowerSlateShapes.Rock(i)) : drop;
            body.sharedMaterial = _orbiter;
            // not all the same size
            float size = p.OrbiterSize * (1f - 0.18f * (i % 3));
            e.localScale = new Vector3(size, size, size);
        }

        // more rings around the ball: copies of the last one, further out
        LineRenderer last = CoreRings.Length > 0 ? CoreRings[CoreRings.Length - 1] : null;
        if (last != null && p.ExtraRings > 0)
        {
            float radius = CoreRingRadii != null && CoreRingRadii.Length > 0 ? CoreRingRadii[CoreRingRadii.Length - 1] : 1f;
            _extraRings = new Transform[p.ExtraRings];
            for (int i = 0; i < p.ExtraRings; i++)
            {
                LineRenderer ring = Instantiate(last, last.transform.parent);
                ring.name = "ExtraRing" + (i + 1);
                float r = radius + p.ExtraRingGap * (i + 1);
                Ellipse(ring, r, r);
                _extraRings[i] = ring.transform;
            }
        }

        // the wind or the vapour along each orbit
        if (p.Ribbons > 0 && p.RibbonMaterial != null)
        {
            _ribbon = Copy(p.RibbonMaterial, power);
            for (int i = _firstOrbit; i < Orbits.Length; i++)
            {
                if (Orbits[i] == null) continue;
                Mesh mesh = Keep(PowerSlateShapes.Ribbons(OrbitRadii, p.Ribbons, p.RibbonSpread, p.RibbonWidth, p.RibbonWave));
                AddPiece("Ribbons" + (i + 1), Orbits[i].transform, mesh, _ribbon);
            }
        }

        // the glider wing. The cords end on the ball: its position is given in the wing's own tilted space
        if (p.Canopy && p.CanopyMaterial != null && RingsGroup != null)
        {
            _canopy = Copy(p.CanopyMaterial, power);
            Quaternion tilt = Quaternion.Euler(p.CanopyTilt);
            Vector3 ball = Quaternion.Inverse(tilt) * -p.CanopyOffset;
            Mesh mesh = Keep(PowerSlateShapes.Canopy(p.CanopySize, ball, p.CanopyCords, 0.014f));
            Transform wing = AddPiece("Canopy", RingsGroup, mesh, _canopy);
            wing.localPosition = p.CanopyOffset;
            wing.localRotation = tilt;
        }

        // an arrowhead on each orbit
        if (p.ArrowMaterial != null)
        {
            _arrow = Copy(p.ArrowMaterial, power);
            _arrows = new Transform[Orbits.Length];
            Mesh card = Keep(PowerSlateShapes.Card(1f));
            for (int i = _firstOrbit; i < Orbits.Length; i++)
                if (Orbits[i] != null) _arrows[i] = AddPiece("Arrow" + (i + 1), Orbits[i].transform, card, _arrow);
        }

        // the ghosts of the ball, each one weaker than the one before
        if (p.Ghosts > 0 && p.GhostMaterial != null && RingsGroup != null)
        {
            _ghost = Copy(p.GhostMaterial, power);
            _ghosts = new Transform[p.Ghosts];
            for (int i = 0; i < p.Ghosts; i++)
            {
                float light = 1f - i / (float)p.Ghosts;
                _ghosts[i] = AddPiece("Ghost" + (i + 1), RingsGroup, Keep(PowerSlateShapes.Card(light)), _ghost);
            }
        }
    }

    // Aether: one orb per colour of the profile. Fire: flames, all in the power colour. The prefab has 4 electrons: the missing ones are copies of the first.
    private void BuildCards(int count, bool flames, Color power)
    {
        PowerSlateProfile p = _profile;
        if (count == 0 || p.OrbiterMaterial == null || Electrons.Length == 0 || Electrons[0] == null)
        {
            Debug.LogWarning("PowerSlate: " + p.name + " needs an Orbiter Material (and Orb Colors for orbs), the dots are used.", p);
            return;
        }

        _movers = new Transform[count];
        _orbs = new Material[flames ? 1 : count];   // the flames share one material
        Mesh card = flames ? null : Keep(PowerSlateShapes.Card(1f));
        if (flames) _orbs[0] = Copy(p.OrbiterMaterial, power);

        for (int i = 0; i < count; i++)
        {
            Transform e = i < Electrons.Length && Electrons[i] != null ? Electrons[i] : Instantiate(Electrons[0], Electrons[0].parent);
            _movers[i] = e;
            if (!flames) _orbs[i] = Copy(p.OrbiterMaterial, p.OrbColors[i]);
            if (e.TryGetComponent(out MeshFilter filter)) filter.sharedMesh = flames ? Keep(PowerSlateShapes.Flame((i + 0.5f) / count)) : card;
            if (e.TryGetComponent(out MeshRenderer body)) body.sharedMaterial = flames ? _orbs[0] : _orbs[i];
            float size = p.OrbiterSize * (1f - 0.12f * (i % 3));
            e.localScale = new Vector3(size, size, size);
        }

        // fewer colours than electrons: the others are not used
        for (int i = count; i < Electrons.Length; i++) if (Electrons[i] != null) Electrons[i].gameObject.SetActive(false);
    }

    private Mesh Keep(Mesh mesh)
    {
        _pieceMeshes.Add(mesh);   // so OnDestroy can delete it
        return mesh;
    }

    private Transform AddPiece(string pieceName, Transform parent, Mesh mesh, Material material)
    {
        var piece = new GameObject(pieceName);
        piece.layer = gameObject.layer;
        piece.transform.SetParent(parent, false);
        piece.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer body = piece.AddComponent<MeshRenderer>();
        body.sharedMaterial = material;
        body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        body.receiveShadows = false;
        return piece.transform;
    }

    // Short dashes pointing away from the ball, all around it, a few left out (like the reference)
    private void BuildDashes()
    {
        if (Dashes == null) return;

        var verts = new Vector3[DashCount * 4];
        var uvs = new Vector2[DashCount * 4];
        var tris = new int[DashCount * 6];

        for (int i = 0; i < DashCount; i++)
        {
            float a = (i + 0.5f) * Mathf.PI * 2f / DashCount + 0.2f;
            Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            Vector3 side = new Vector3(-dir.y, dir.x, 0f) * (DashWidth * 0.5f);
            // every other dash a bit longer, so the circle is not too regular
            float outer = DashRadii.y + ((i & 1) == 0 ? 0f : -0.1f);
            Vector3 a0 = dir * DashRadii.x, a1 = dir * outer;
            int v = i * 4;
            verts[v] = a0 - side; verts[v + 1] = a0 + side; verts[v + 2] = a1 + side; verts[v + 3] = a1 - side;
            uvs[v] = new Vector2(0f, 0f); uvs[v + 1] = new Vector2(0f, 1f); uvs[v + 2] = new Vector2(1f, 1f); uvs[v + 3] = new Vector2(1f, 0f);
            int t = i * 6;
            tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2; tris[t + 3] = v; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
        }

        _dashMesh = new Mesh { name = "PowerSlate_Dashes" };
        _dashMesh.vertices = verts;
        _dashMesh.uv = uvs;
        _dashMesh.triangles = tris;
        _dashMesh.RecalculateBounds();
        Dashes.sharedMesh = _dashMesh;
    }

    // One mesh for all filaments: a ribbon per filament, reshaped a few times per second (same arrays, no garbage)
    private void BuildFilaments()
    {
        if (Filaments == null) return;

        int perFil = (FilamentSegments + 1) * 2;
        _filVerts = new Vector3[FilamentCount * perFil];
        _filUvs = new Vector2[FilamentCount * perFil];
        var tris = new int[FilamentCount * FilamentSegments * 6];

        for (int f = 0; f < FilamentCount; f++)
        {
            int v0 = f * perFil;
            int t0 = f * FilamentSegments * 6;
            for (int s = 0; s < FilamentSegments; s++)
            {
                int v = v0 + s * 2, t = t0 + s * 6;
                tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 3;
                tris[t + 3] = v; tris[t + 4] = v + 3; tris[t + 5] = v + 2;
            }
        }

        _filamentMesh = new Mesh { name = "PowerSlate_Filaments" };
        _filamentMesh.MarkDynamic();
        _filamentMesh.vertices = _filVerts;
        _filamentMesh.uv = _filUvs;
        _filamentMesh.triangles = tris;
        float reach = FilamentEnd.y + 0.5f;
        _filamentMesh.bounds = new Bounds(Vector3.zero, new Vector3(reach * 2f, reach * 2f, reach * 2f));
        Filaments.sharedMesh = _filamentMesh;
    }

    private void ShapeFilaments(float brightness)
    {
        if (_filamentMesh == null) return;

        int perFil = (FilamentSegments + 1) * 2;
        for (int f = 0; f < FilamentCount; f++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            Vector3 from = dir * FilamentStart;
            Vector3 to = dir * Random.Range(FilamentEnd.x, FilamentEnd.y);
            to.z = Random.Range(-0.6f, 0.6f);   // some go a bit toward the camera or behind the ball
            Vector3 side = new Vector3(-dir.y, dir.x, 0f);
            float length = Vector3.Distance(from, to);

            for (int s = 0; s <= FilamentSegments; s++)
            {
                float k = s / (float)FilamentSegments;
                float jag = (s == 0 || s == FilamentSegments) ? 0f : Random.Range(-1f, 1f) * FilamentJag * length;
                Vector3 p = Vector3.Lerp(from, to, k) + side * jag;
                Vector3 w = side * (FilamentWidth * 0.5f);
                int v = f * perFil + s * 2;
                _filVerts[v] = p - w;
                _filVerts[v + 1] = p + w;
                float light = brightness * (1f - k * 0.85f);   // bright at the ball, fading at the tip
                _filUvs[v] = new Vector2(-1f, light);
                _filUvs[v + 1] = new Vector2(1f, light);
            }
        }

        _filamentMesh.SetVertices(_filVerts);
        _filamentMesh.SetUVs(0, _filUvs);
    }

    // only the brightness changes (same shape): used for the fades between two shapes
    private void LightFilaments(float brightness)
    {
        if (_filamentMesh == null) return;

        int perFil = (FilamentSegments + 1) * 2;
        for (int f = 0; f < FilamentCount; f++)
        {
            for (int s = 0; s <= FilamentSegments; s++)
            {
                float light = brightness * (1f - s / (float)FilamentSegments * 0.85f);
                int v = f * perFil + s * 2;
                _filUvs[v].y = light;
                _filUvs[v + 1].y = light;
            }
        }

        _filamentMesh.SetUVs(0, _filUvs);
    }

    // ------------------------------------------------------------------
    // THE SHOW
    // ------------------------------------------------------------------

    // Total seconds of the show (0 = no profile)
    public float TotalTime => _profile != null ? _profile.TotalTime : 0f;

    // At the break: the slate appears around this point, facing the camera
    public void Play(Vector3 ball, Quaternion facing)
    {
        if (!_ready) return;

        transform.SetPositionAndRotation(ball, facing);
        transform.localScale = _scale;
        if (_orbiter != null) _orbiter.SetVector(BallPositionId, ball);   // the rocks and drops are lit by the ball
        _soft = !GameSettings.Flashes;
        _time = 0f;
        _shownValue = -1;
        _nextShape = 0f;
        _glitchNext = 0f;
        _glitchTitle = _glitchRings = _glitchLabels = Vector3.zero;
        _glitchAlpha = 1f;
        _playing = true;
        Animate();
    }

    public void Hide()
    {
        _playing = false;
        transform.localScale = _scale * Hidden;   // still on (no renderer is added later), but too small to see
    }

    private void Update()
    {
        if (!_playing) return;

        _time += Time.deltaTime;
        if (_time >= _profile.TotalTime)
        {
            Hide();
            return;
        }

        Animate();
    }

    private void Animate()
    {
        PowerSlateProfile p = _profile;
        float t = _time;

        // the glitch at the end: 1 -> 0
        float outStart = p.InTime + p.ReadTime;
        float outK = Mathf.Clamp01((t - outStart) / p.OutTime);
        float alive = Glitch(outK);

        // TITLE: slams in (bigger -> its size, transparent -> solid), no white
        float titleK = Smooth(t / p.TitleIn);
        float slam = Mathf.Lerp(SlamScale, 1f, 1f - (1f - titleK) * (1f - titleK));
        float titleAlpha = titleK * alive;
        if (TitleGroup != null)
        {
            TitleGroup.localScale = _titleScale * slam;
            TitleGroup.localPosition = _titlePos + _glitchTitle;
        }

        SetAlpha(TitleText, titleAlpha);
        for (int i = 0; i < TitleDepth.Length; i++) SetAlpha(TitleDepth[i], titleAlpha);
        SetAlpha(TitleHalo, titleAlpha);
        if (_title != null) _title.SetColor(GlowColorId, _titleGlow * new Color(1f, 1f, 1f, titleAlpha));
        if (_halo != null) _halo.SetColor(FaceColorId, _haloColor * new Color(1f, 1f, 1f, titleAlpha));

        // RINGS: fade in, electrons turn
        float rings = Smooth((t - p.RingsDelay) / 0.4f) * alive;
        if (RingsGroup != null) RingsGroup.localPosition = _ringsPos + _glitchRings;
        Fade(_rings, rings);
        Fade(_dots, rings);
        Fade(_dash, rings * 0.8f);
        Fade(_orbiter, rings);
        Fade(_ribbon, rings);
        Fade(_canopy, rings);
        Fade(_arrow, rings);
        Fade(_ghost, rings);
        for (int i = 0; i < _orbs.Length; i++) Fade(_orbs[i], rings);
        MoveExtraRings(t);
        float orbitTime = OrbitTime(t, out float way);
        MoveElectrons(orbitTime);
        MoveArrows(orbitTime, way);
        MoveGhosts(t);

        // filaments: a new jagged shape now and then (Flashes OFF: at most 2 per second, and no blink between shapes)
        float rate = _soft ? Mathf.Min(p.FilamentRate, 2f) : p.FilamentRate;
        if (t >= _nextShape)
        {
            _nextShape = t + 1f / rate;
            ShapeFilaments(rings);
        }
        else
        {
            LightFilaments(rings);
        }

        // LABELS: type in, one after the other
        float labels = Smooth((t - p.LabelsDelay) / 0.3f) * alive;
        if (LabelsGroup != null) LabelsGroup.localPosition = _labelsPos + _glitchLabels;
        Fade(_labelLines, labels);
        Fade(_calloutDots, labels);

        float typed = (t - p.LabelsDelay) * p.TypeSpeed;
        Type(Subtitle, typed, labels);
        for (int i = 0; i < Callouts.Length; i++) Type(Callouts[i], typed - 6f * (i + 1), labels);
        Type(StatLabel, typed - 8f, labels);
        Type(CornerLeft, typed - 20f, labels);
        Type(CornerRight, typed - 26f, labels);

        // BAR: fills in Bar Fill Time, the counter follows it
        float fill = Smooth((t - p.BarDelay) / p.BarFillTime);
        if (BarFill != null)
        {
            BarFill.SetPosition(BarFill.positionCount - 1, Vector3.Lerp(_barStart, _barEnd, Mathf.Max(fill, 0.001f)));
        }
        Fade(_bar, labels * (t >= p.BarDelay ? 1f : 0f));

        int value = Mathf.RoundToInt(fill * p.StatValue);
        if (StatValue != null)
        {
            if (value != _shownValue && t >= p.BarDelay)
            {
                _shownValue = value;
                WriteValue(value);
            }
            SetAlpha(StatValue, t >= p.BarDelay ? labels : 0f);
        }
    }


    // writes "value + suffix" into the char buffer and gives it to TMP: no garbage in a build
    // (in the Editor only, TMP copies the text to a string for its Inspector: about 60 B per new number)
    private void WriteValue(int value)
    {
        int n = 0;
        if (value < 0) { _valueChars[n++] = '-'; value = -value; }
        int start = n;
        do { _valueChars[n++] = (char)('0' + value % 10); value /= 10; } while (value > 0 && n < 11);
        for (int a = start, b = n - 1; a < b; a++, b--) { char c = _valueChars[a]; _valueChars[a] = _valueChars[b]; _valueChars[b] = c; }
        for (int i = 0; i < _suffix.Length && n < _valueChars.Length; i++) _valueChars[n++] = _suffix[i];
        StatValue.SetCharArray(_valueChars, 0, n);
    }

    // The glitch out. Returns how visible the slate is (1 -> 0).
    // Flashes ON: the three groups jump sideways a few times and the light stutters down.
    // Flashes OFF: one smooth fade, nothing jumps.
    private float Glitch(float k)
    {
        if (k <= 0f) return 1f;

        float fade = 1f - Smooth(k);
        if (_soft) return fade;

        if (_time >= _glitchNext)
        {
            _glitchNext = _time + 1f / GlitchRate;
            float shift = GlitchShift * (0.3f + k);
            _glitchTitle = new Vector3(Random.Range(-1f, 1f) * shift, Random.Range(-0.15f, 0.15f) * shift, 0f);
            _glitchRings = new Vector3(Random.Range(-0.5f, 0.5f) * shift, 0f, 0f);
            _glitchLabels = new Vector3(Random.Range(-1f, 1f) * shift, 0f, 0f);
            _glitchAlpha = Random.Range(0.35f, 1f);
        }

        return fade * _glitchAlpha;
    }

    private void MoveElectrons(float t)
    {
        int half = (_movers.Length + 1) / 2;   // how many are on the first orbit (5 orbs: 3 and 2)
        for (int i = 0; i < _movers.Length; i++)
        {
            Transform e = _movers[i];
            if (e == null) continue;

            // only one orbit: they all share it
            bool single = _firstOrbit > 0;
            int orbit = single ? _firstOrbit : (i < half ? 0 : 1);
            if (orbit >= Orbits.Length || Orbits[orbit] == null) continue;

            // shared out evenly on their orbit; the second orbit turns the other way
            float dir = (orbit & 1) == 0 ? 1f : -1f;
            float place = single ? i / (float)_movers.Length
                : orbit == 0 ? i / (float)half
                : (i - half) / (float)(_movers.Length - half) + 0.13f;
            float a = (t * _profile.ElectronSpeed * dir + place) * Mathf.PI * 2f;
            Vector3 local = new Vector3(Mathf.Cos(a) * OrbitRadii.x, Mathf.Sin(a) * OrbitRadii.y, 0f);
            e.position = Orbits[orbit].transform.TransformPoint(local);

            // rocks tumble slowly, each one its own way
            if (_spin) e.localRotation = Quaternion.Euler(i * 70f, i * 130f, (t * _profile.OrbiterSpin + i * 0.21f) * 360f);
        }
    }

    // The clock of the orbits. Normal: the same as t. With Rewind At: forward, a short braking, then backwards.
    // way = the speed now: 1 = forward, 0 = stopped, below 0 = backwards.
    private float OrbitTime(float t, out float way)
    {
        const float brake = 0.6f;   // seconds from "forward" to "backwards"
        way = 1f;
        float after = t - _profile.RewindAt;
        if (_profile.RewindAt <= 0f || after <= 0f) return t;

        float back = _profile.RewindSpeed;
        float u = Mathf.Min(after, brake);
        way = Mathf.Lerp(1f, -back, u / brake);
        float clock = _profile.RewindAt + u - (1f + back) * u * u / (2f * brake);
        return clock - back * (after - u);
    }

    private void MoveArrows(float t, float way)
    {
        for (int i = 0; i < _arrows.Length; i++)
        {
            if (_arrows[i] == null) continue;

            // same speed and direction as the orbs of this orbit, between two of them
            float dir = (i & 1) == 0 ? 1f : -1f;
            float a = (t * _profile.ElectronSpeed * dir + 0.17f + i * 0.21f) * Mathf.PI * 2f;
            float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            _arrows[i].localPosition = new Vector3(cos * OrbitRadii.x, sin * OrbitRadii.y, 0f);
            float angle = Mathf.Atan2(cos * OrbitRadii.y, -sin * OrbitRadii.x) * Mathf.Rad2Deg;
            _arrows[i].localRotation = Quaternion.Euler(0f, 0f, angle);

            // it shrinks while time stops, then points the other way
            float size = _profile.ArrowSize;
            _arrows[i].localScale = new Vector3(size * Mathf.Clamp(way, -1f, 1f) * dir, size, size);
        }
    }

    // The trail comes out of the ball while time goes forward. After Rewind At it goes back in, and out, again and again.
    private void MoveGhosts(float t)
    {
        if (_ghosts.Length == 0) return;

        float start = _profile.RewindAt > 0f ? _profile.RewindAt : _profile.InTime;
        float open = t < start ? Smooth(t / start) : 0.5f + 0.5f * Mathf.Cos((t - start) / _profile.GhostLoop * Mathf.PI * 2f);

        for (int i = 0; i < _ghosts.Length; i++)
        {
            float k = (i + 1f) / _ghosts.Length * open;
            Vector3 reach = _profile.GhostReach;
            // a slightly curved path: it leaves the ball sideways, then drops
            _ghosts[i].localPosition = new Vector3(reach.x * k, reach.y * k * k, reach.z * Mathf.Min(1f, k * 2f));
            float size = _profile.GhostSize * (1f - 0.45f * k);
            _ghosts[i].localScale = new Vector3(size, size, size);
        }
    }

    // the shockwave: the extra rings swell one after the other
    private void MoveExtraRings(float t)
    {
        for (int i = 0; i < _extraRings.Length; i++)
        {
            float s = 1f + _profile.ExtraRingPulse * Mathf.Sin(t * 5f - i * 0.9f);
            _extraRings[i].localScale = new Vector3(s, s, 1f);
        }
    }

    private static void Fade(Material material, float fade)
    {
        if (material != null) material.SetFloat(FadeId, fade);
    }

    private static void SetAlpha(TMP_Text text, float alpha)
    {
        if (text == null) return;
        alpha = Mathf.Clamp01(alpha);
        if (Mathf.Abs(text.alpha - alpha) > 0.002f) text.alpha = alpha;
    }

    // letters appear one by one: "typed" = how many letters of this text should show
    private static void Type(TMP_Text text, float typed, float alpha)
    {
        if (text == null) return;
        int count = Mathf.Clamp(Mathf.FloorToInt(typed), 0, 99999);
        if (text.maxVisibleCharacters != count) text.maxVisibleCharacters = count;
        SetAlpha(text, alpha);
    }

    private static float Smooth(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }
}
