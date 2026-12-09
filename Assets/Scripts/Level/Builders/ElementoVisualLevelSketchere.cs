#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// EDITOR ONLY. Menu: Elemento > Visual Level Sketcher
// 1:1 Unity Editor counterpart to ElementoLevelSketcher.html:
// - 3-column visual tile palette with matching custom neon vector icons & OVL badges
// - Smart Parabolic Ball Ruler (Walk/Run/Dash/Air DJ + Ground-Pound Super-Bounce + Water Wall-Jump Previz)
// - Live Enemy Range Gizmos + draggable Cyan Diamond range handle
// - StompBlock SlamDirection sync, 4-way resizable Conveyor, Dash/Pound-only Breakables, CameraZone.cs fields
// - Lock Overlays, Eraser (E), Rotate (Q), and 1-click Send to Builder
public class ElementoVisualLevelSketcher : EditorWindow
{
    private enum ToolMode { Select, Stamp, Rotate, Pen, Arrow, Note, Eraser }
    private enum GridAnchor { TopLeft, BottomLeft }
    private enum UnityPivot { TopLeft, BottomCenter, Center }

    private enum WorldTheme
    {
        Tutorial,
        Fire,
        EarthA,
        EarthB,
        Air,
        Water
    }

    [Serializable]
    private class PrefabSpec
    {
        public string Cat;
        public string Label;
        public string Prefab;
        public string Parent;
        public float W;
        public float H;
        public float MinW;
        public float MinH;
        public GridAnchor Anchor = GridAnchor.BottomLeft;
        public UnityPivot Pivot = UnityPivot.Center;
        public string Shape = "grid";
        public bool Resize;
        public bool UniformResize;
        public bool Neon;
        public float Cell = 1f;
        public bool WorldColor;
        public bool IsLedge;
        public bool IsOneWay;
        public bool IsOverlay;
        public string ZoneTag = "";
        public string DefaultSet = "";
        public Color Color;
    }

    [Serializable]
    private class PlacedItem
    {
        public string Id;
        public string Label;
        public string Prefab;
        public string Parent;
        public float X;
        public float Y;
        public float W;
        public float H;
        public float MinW;
        public float MinH;
        public float Rot;
        public GridAnchor Anchor;
        public UnityPivot Pivot;
        public string Shape;
        public bool Resize;
        public bool UniformResize;
        public bool Neon;
        public float Cell;
        public bool WorldColor;
        public bool IsLedge;
        public bool IsOneWay;
        public bool IsOverlay;
        public string ZoneTag = "";
        public Color Color;
        public string MatOverride = "";
        public string SetProps = "";
        public string Notes = "";
    }

    [Serializable]
    private class StrokeAnnotation
    {
        public bool IsArrow;
        public Color StrokeColor = new Color(1f, 0.88f, 0.28f, 1f);
        public List<Vector2> Points = new List<Vector2>();
    }

    [Serializable]
    private class TextAnnotation
    {
        public string Id;
        public float X;
        public float Y;
        public string Text;
        public Color TextColor = new Color(1f, 0.88f, 0.28f, 1f);
    }

    [Serializable]
    private class SketchDocument
    {
        public WorldTheme Theme = WorldTheme.Tutorial;
        public string SceneTitle = "W1_L01";
        public float ThreeStar = 18f;
        public float TwoStar = 28f;
        public float OneStar = 56f;
        public float KillY = -8f;
        public List<PlacedItem> Items = new List<PlacedItem>();
        public List<StrokeAnnotation> Strokes = new List<StrokeAnnotation>();
        public List<TextAnnotation> Notes = new List<TextAnnotation>();
    }

    private struct RangeHandleInfo
    {
        public bool Valid;
        public Vector2 WorldPos;
        public string Key;
        public Vector2 Axis;
        public float BaseOffset;
        public float Min;
        public bool Radial;
        public bool IsLaser;
        public bool IsFireJet;
        public bool IsTravel;
    }

    private SketchDocument _doc = new SketchDocument();
    private List<PrefabSpec> _catalog;
    private readonly List<string> _selectedIds = new List<string>();
    private string _selectedNoteId = null;
    private string _activeStampLabel = "Ground_20x1";
    private ToolMode _tool = ToolMode.Select;
    private bool _showRuler = true;
    private bool _showRanges = true;
    private bool _lockOverlays = false;
    private float _snapStep = 1.0f;

    private Vector2 _panOffset = new Vector2(110f, 460f);
    private float _ppu = 28f;
    private Vector2 _paletteScroll;
    private Vector2 _inspectorScroll;
    private string _searchFilter = "";

    private bool _isPanning;
    private bool _isDraggingItems;
    private bool _isDraggingNote;
    private bool _isResizingItem;
    private bool _isDraggingRange;
    private bool _isRotatingItem;
    private bool _isMarqueeSelecting;
    private bool _isErasing;

    private Vector2 _dragStartMouse;
    private Vector2 _marqueeEndMouse;
    private Vector2 _rotatePivotScreen;
    private float _rotateStartMouseAngle;
    private float _rotateStartItemAngle;
    private readonly Dictionary<string, Vector2> _dragStartPositions = new Dictionary<string, Vector2>();
    private Vector2 _dragNoteStartPos;
    private Vector2 _resizeStartSize;
    private RangeHandleInfo _activeRangeHandle;
    private StrokeAnnotation _activeStroke;
    private Color _inkColor = new Color(1f, 0.88f, 0.28f, 1f);
    private string _pendingNoteText = "Dash here";

    private readonly List<string> _undoStack = new List<string>();

    private const float PaletteWidth = 266f;
    private const float InspectorWidth = 286f;
    private const float ToolbarHeight = 32f;
    private const float StatusBarHeight = 22f;

    [MenuItem("Elemento/Visual Level Sketcher")]
    public static void Open()
    {
        var win = GetWindow<ElementoVisualLevelSketcher>("Level Sketcher");
        win.minSize = new Vector2(1080f, 640f);
    }

    private void OnEnable()
    {
        wantsMouseMove = true;
        BuildCatalog();
        if (_doc.Items.Count == 0)
            LoadStarterTemplate();
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color c);
        return c;
    }

    private void PushUndo()
    {
        _undoStack.Add(JsonUtility.ToJson(_doc));
        if (_undoStack.Count > 40) _undoStack.RemoveAt(0);
    }

    private void PerformUndo()
    {
        if (_undoStack.Count == 0) return;
        string json = _undoStack[_undoStack.Count - 1];
        _undoStack.RemoveAt(_undoStack.Count - 1);
        _doc = JsonUtility.FromJson<SketchDocument>(json);
        _selectedIds.Clear();
        _selectedNoteId = null;
        Repaint();
    }

    private void BuildCatalog()
    {
        _catalog = new List<PrefabSpec>
        {
            // TERRAIN (World Color)
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "Ground_20x1", Prefab = "Ground_20x1", Parent = "Environment", W = 12f, H = 2f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "grid", Resize = true, Neon = true, Cell = 1f, WorldColor = true, Color = Hex("#a855f7") },
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "Wall_1x12", Prefab = "Wall_1x12", Parent = "Environment", W = 2f, H = 10f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "grid", Resize = true, Neon = true, Cell = 1f, WorldColor = true, Color = Hex("#a855f7") },
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "Ceiling_20x1", Prefab = "Ceiling_20x1", Parent = "Environment", W = 12f, H = 2f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "grid", Resize = true, Neon = true, Cell = 1f, WorldColor = true, Color = Hex("#a855f7") },
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "Block", Prefab = "Block_1x1", Parent = "Environment", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "grid", Resize = true, Neon = true, Cell = 1f, WorldColor = true, Color = Hex("#a855f7") },
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "Ledge", Prefab = "Ledge_8x1", Parent = "Environment", W = 1f, H = 0.5f, MinW = 0.5f, MinH = 0.5f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "ledge", Resize = true, Neon = true, Cell = 0.5f, WorldColor = true, IsLedge = true, Color = Hex("#c084fc") },
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "OneWay", Prefab = "OneWayPlatform", Parent = "Environment", W = 1f, H = 0.5f, MinW = 0.5f, MinH = 0.5f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "oneway", Resize = true, Cell = 0.5f, WorldColor = true, IsOneWay = true, Color = Hex("#c084fc") },
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "Slope_45", Prefab = "Slope_45", Parent = "Environment", W = 2f, H = 2f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.TopLeft, Shape = "slope", Resize = true, UniformResize = true, WorldColor = true, Color = Hex("#a855f7") },

            // PARKOUR (Yellow)
            new PrefabSpec { Cat = "Parkour (Yellow)", Label = "MovingPlat", Prefab = "MovingPlatform 1", Parent = "Environment", W = 1f, H = 1f, MinW = 1f, MinH = 0.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "moving", Resize = true, DefaultSet = "Travel=(0,6,0); Speed=4; PauseAtEnds=0.4", Color = Hex("#ffd60a") },
            new PrefabSpec { Cat = "Parkour (Yellow)", Label = "Crumbling", Prefab = "CrumblingBlock", Parent = "Environment", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "cracked", Resize = true, Neon = true, Cell = 1f, DefaultSet = "CrumbleDelay=0.5; ReappearDelay=2.5", Color = Hex("#ffd60a") },
            new PrefabSpec { Cat = "Parkour (Yellow)", Label = "BouncePad", Prefab = "BouncePad", Parent = "Interactables", W = 3f, H = 0.5f, MinW = 3f, MinH = 0.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "pad", Resize = true, DefaultSet = "BounceHeight=6; GroundPoundHeight=10.5", Color = Hex("#ffd60a") },

            // HAZARDS (Danger)
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "Spike", Prefab = "Spike", Parent = "Hazards", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "spike", Color = Hex("#ff2a85") },
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "Saw", Prefab = "Saw", Parent = "Hazards", W = 2f, H = 2f, MinW = 2f, MinH = 2f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "saw", DefaultSet = "Travel=(4,0,0); Speed=3", Color = Hex("#ff2a6d") },
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "SpinArm", Prefab = "SpinArm", Parent = "Hazards", W = 1.5f, H = 1f, MinW = 1.5f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "spinArm", DefaultSet = "ArmLength=2.5; SpinSpeed=120", Color = Hex("#d946ef") },
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "RotBeam_1B", Prefab = "RotatingBeam", Parent = "Hazards", W = 3f, H = 3f, MinW = 3f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "beam1", DefaultSet = "BeamCount=1; Length=2.5; SpinSpeed=120", Color = Hex("#ff33cc") },
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "RotBeam_2B", Prefab = "RotatingBeam", Parent = "Hazards", W = 3f, H = 3f, MinW = 3f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "beam2", DefaultSet = "BeamCount=2; Length=2.5; SpinSpeed=110", Color = Hex("#ff33cc") },
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "RotBeam_3B", Prefab = "RotatingBeam", Parent = "Hazards", W = 3f, H = 3f, MinW = 3f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "beam3", DefaultSet = "BeamCount=3; Length=2.5; SpinSpeed=95", Color = Hex("#ff33cc") },
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "StompBlock", Prefab = "StompBlock", Parent = "Hazards", W = 3f, H = 3f, MinW = 3f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "stomp", DefaultSet = "SlamDirection=(0,-1,0); Drop=6; SlamSpeed=22; Delay=1.2; WarnTime=0.4", Color = Hex("#c724ff") },
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "FireJet", Prefab = "FireJet", Parent = "Hazards", W = 1f, H = 3f, MinW = 1f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "firejet", Resize = true, DefaultSet = "Height=3; OnTime=1.5; OffTime=1.5; WarnTime=0.4", Color = Hex("#ff3b1f") },
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "LavaLeaper", Prefab = "LavaLeaper", Parent = "Hazards", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "leaper", DefaultSet = "Height=6; Period=2.5", Color = Hex("#ff4d2e") },
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "Cannon", Prefab = "Cannon", Parent = "Hazards", W = 2f, H = 1.5f, MinW = 2f, MinH = 1.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "cannon", DefaultSet = "Speed=10; Interval=2.0; Delay=0.5; Range=16", Color = Hex("#ff334b") },
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "ShipCannon", Prefab = "ShipCannon", Parent = "Platforms", W = 4f, H = 1.5f, MinW = 4f, MinH = 1.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "shipCannon", DefaultSet = "Speed=8; Interval=2.5; Range=14", Color = Hex("#22d3ee") },
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "LaserBeam", Prefab = "LaserBeam", Parent = "Hazards", W = 6f, H = 0.5f, MinW = 2f, MinH = 0.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "laser", Resize = true, DefaultSet = "Length=6; OnTime=1.5; OffTime=1.5; WarnTime=0.4", Color = Hex("#ff2a85") },
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "IcicleShard", Prefab = "IcicleShard", Parent = "Hazards", W = 1f, H = 1.5f, MinW = 1f, MinH = 1.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "icicle", Color = Hex("#80ecff") },
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "MemoryLeak", Prefab = "MemoryLeak", Parent = "Hazards", W = 1f, H = 2f, MinW = 1f, MinH = 2f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "leak", Color = Hex("#4dffdb") },
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "MemLeak_Sml", Prefab = "MemoryLeak_Small", Parent = "Hazards", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "leakSmall", Color = Hex("#4dffdb") },
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "Shards_Drift", Prefab = "DataShards_Drift", Parent = "Hazards", W = 2f, H = 2f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.Center, Shape = "shardZone", Resize = true, IsOverlay = true, ZoneTag = "DRIFT", Color = Hex("#ff2a9d") },
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "Shards_Stream", Prefab = "DataShards_Stream", Parent = "Hazards", W = 2f, H = 2f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.Center, Shape = "shardZone", Resize = true, IsOverlay = true, ZoneTag = "STREAM", Color = Hex("#ff1e2d") },
            new PrefabSpec { Cat = "Hazards (Danger)", Label = "KillPit", Prefab = "KillPit", Parent = "Hazards", W = 4f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "killpit", Resize = true, Color = Hex("#ff1744") },

            // FIRE WORLD
            new PrefabSpec { Cat = "Fire (Orange / Yellow)", Label = "Gate_Fire", Prefab = "ElementGate _Fire", Parent = "Interactables", W = 1f, H = 3f, MinW = 1f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "gateFire", Color = Hex("#ff8c1a") },
            new PrefabSpec { Cat = "Fire (Orange / Yellow)", Label = "Orb_Fire", Prefab = "Orb_Fire", Parent = "Interactables", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "orb", Color = Hex("#ff991a") },
            new PrefabSpec { Cat = "Fire (Orange / Yellow)", Label = "DashBoost", Prefab = "DashBoost", Parent = "Interactables", W = 2f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "chevrons", Resize = true, Color = Hex("#ffa62b") },
            new PrefabSpec { Cat = "Fire (Orange / Yellow)", Label = "DashHold", Prefab = "DashHold", Parent = "Interactables", W = 2f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "chevrons", Resize = true, Color = Hex("#ff3b14") },
            new PrefabSpec { Cat = "Fire (Orange / Yellow)", Label = "Crack_Dash_1x1", Prefab = "DashWall_Cracked", Parent = "Interactables", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "crackDash", Resize = false, DefaultSet = "BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true", Color = Hex("#ff8c1a") },

            // WATER WORLD
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "Gate_Water", Prefab = "ElementGate_Water", Parent = "Interactables", W = 1f, H = 3f, MinW = 1f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "gateWater", Color = Hex("#78f0ff") },
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "Orb_Water", Prefab = "Orb_Water", Parent = "Interactables", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "orb", Color = Hex("#78f0ff") },
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "IceSurface", Prefab = "IceSurface", Parent = "Environment", W = 2f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "iceSurface", Resize = true, Neon = true, Cell = 1f, Color = Hex("#9eeeff") },
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "Pool_Gravity", Prefab = "CoolantPool", Parent = "Interactables", W = 4f, H = 2f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.Center, Shape = "poolZone", Resize = true, IsOverlay = true, ZoneTag = "GRAV", Color = Hex("#2e8bff") },
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "Pool_Float", Prefab = "CoolantPool_Float", Parent = "Interactables", W = 4f, H = 2f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.Center, Shape = "poolZone", Resize = true, IsOverlay = true, ZoneTag = "FLOAT", Color = Hex("#22e57a") },
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "GravPad_Ice", Prefab = "IcePad", Parent = "Interactables", W = 1f, H = 0.25f, MinW = 1f, MinH = 0.25f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "gravIce", Resize = true, Color = Hex("#b8f4ff") },
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "GravPad_Vap", Prefab = "VaporPad", Parent = "Interactables", W = 1f, H = 0.25f, MinW = 1f, MinH = 0.25f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "gravVapor", Resize = true, Color = Hex("#e8d8ff") },
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "Polarity_Elec", Prefab = "PolarityPanel_Electric", Parent = "Interactables", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "polarityElec", Resize = true, Color = Hex("#00e5ff") },
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "Polarity_Flip", Prefab = "PolarityPanel_Flip", Parent = "Interactables", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "polarityFlip", Resize = true, Color = Hex("#00e5ff") },

            // AIR WORLD
            new PrefabSpec { Cat = "Air (White / Grey / Yel)", Label = "Gate_Air", Prefab = "ElementGate_Air", Parent = "Interactables", W = 1f, H = 3f, MinW = 1f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "gateAir", Color = Hex("#f0f0e4") },
            new PrefabSpec { Cat = "Air (White / Grey / Yel)", Label = "Orb_Air", Prefab = "Orb_Air", Parent = "Interactables", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "orb", Color = Hex("#f5f5e8") },
            new PrefabSpec { Cat = "Air (White / Grey / Yel)", Label = "GustLane", Prefab = "GustLane", Parent = "Interactables", W = 3f, H = 2f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "chevrons", Resize = true, Color = Hex("#e6e6c8") },
            new PrefabSpec { Cat = "Air (White / Grey / Yel)", Label = "Conveyor", Prefab = "ConveyorPanel", Parent = "Environment", W = 2f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "conveyor", Resize = true, DefaultSet = "Speed=6", Color = Hex("#e5e5b8") },

            // EARTH WORLD
            new PrefabSpec { Cat = "Earth (Brown / Green)", Label = "Gate_Earth", Prefab = "ElementGate_Earth", Parent = "Interactables", W = 1f, H = 3f, MinW = 1f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "gateEarth", Color = Hex("#c28e4c") },
            new PrefabSpec { Cat = "Earth (Brown / Green)", Label = "Orb_Earth", Prefab = "Orb_Earth", Parent = "Interactables", W = 3f, H = 0.5f, MinW = 3f, MinH = 0.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "orb", DefaultSet = "BounceHeight=6; GroundPoundHeight=10.5", Color = Hex("#c28e4c") },
            new PrefabSpec { Cat = "Earth (Brown / Green)", Label = "Crack_Pound_1x1", Prefab = "CrackBlock", Parent = "Interactables", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "crackPound", Resize = false, DefaultSet = "BreakableByDash=false; BreakableByGroundPound=true; HitsToBreak=1; ChainReaction=true", Color = Hex("#4ade80") },
            new PrefabSpec { Cat = "Earth (Brown / Green)", Label = "Crack_Pound_2v2", Prefab = "CrackedBlocks_4x4", Parent = "Interactables", W = 2f, H = 2f, MinW = 2f, MinH = 2f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "crackPound", Resize = false, DefaultSet = "BreakableByDash=false; BreakableByGroundPound=true; HitsToBreak=1; ChainReaction=true", Color = Hex("#4ade80") },

            // FLOW, CAMERA & COLLECTIBLES
            new PrefabSpec { Cat = "Flow & Camera", Label = "CameraZone", Prefab = "CameraZone", Parent = "Flow", W = 8f, H = 6f, MinW = 2f, MinH = 2f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.Center, Shape = "cameraZone", Resize = true, IsOverlay = true, ZoneTag = "CAM", DefaultSet = "ChangeDistance=true; CameraDistance=40; ChangeOffset=false; TargetOffset=(0,1,0); BlendTime=0.8", Color = Hex("#38bdf8") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "StartPortal", Prefab = "@existing:StartPortal", Parent = "Flow", W = 1f, H = 2f, MinW = 1f, MinH = 2f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "arch", Color = Hex("#a855f7") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "End_Portal", Prefab = "@existing:End_Portal", Parent = "Flow", W = 3f, H = 3f, MinW = 3f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "portal", Color = Hex("#26ff73") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "CheckPoint_2.5v2.5", Prefab = "CheckPoint", Parent = "Checkpoints", W = 2.5f, H = 2.5f, MinW = 2.5f, MinH = 2.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "checkpoint", Color = Hex("#33f28c") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "Diamond", Prefab = "Diamond", Parent = "Collectibles", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "diamond", DefaultSet = "Id=0", Color = Hex("#80f2ff") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "Atom", Prefab = "Atom", Parent = "Collectibles", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "atom", DefaultSet = "NoteNumber=1", Color = Hex("#ffffff") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "Gate_Base", Prefab = "ElementGate_Base", Parent = "Interactables", W = 1f, H = 3f, MinW = 1f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "gateWater", Color = Hex("#e6d88a") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "Gate_Aether", Prefab = "ElementGate_Aether", Parent = "Interactables", W = 1f, H = 3f, MinW = 1f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "gateWater", Color = Hex("#c084fc") }
        };
    }

    private void LoadStarterTemplate()
    {
        _doc.Items.Clear();
        var gnd = _catalog.First(s => s.Label == "Ground_20x1");
        var startDeck = AddItemFromSpec(gnd, 0f, 0f, 14f, 2f);
        AddItemFromSpec(_catalog.First(s => s.Label == "StartPortal"), 2f, 0f);
        AddItemFromSpec(gnd, 19f, 0f, 18f, 2f);
        AddItemFromSpec(_catalog.First(s => s.Label == "Spike"), 27f, 0f);
        AddItemFromSpec(_catalog.First(s => s.Label == "End_Portal"), 32f, 0f);
        _selectedIds.Clear();
        _selectedIds.Add(startDeck.Id);
    }

    private void OnGUI()
    {
        HandleShortcuts();
        DrawTopToolbar();

        Rect bodyRect = new Rect(0f, ToolbarHeight, position.width, position.height - ToolbarHeight - StatusBarHeight);
        Rect paletteRect = new Rect(0f, bodyRect.y, PaletteWidth, bodyRect.height);
        Rect inspectorRect = new Rect(position.width - InspectorWidth, bodyRect.y, InspectorWidth, bodyRect.height);
        Rect canvasRect = new Rect(PaletteWidth, bodyRect.y, Mathf.Max(200f, position.width - PaletteWidth - InspectorWidth), bodyRect.height);

        DrawGridCanvas(canvasRect);
        DrawPalette(paletteRect);
        DrawInspector(inspectorRect);
        DrawStatusBar(new Rect(0f, position.height - StatusBarHeight, position.width, StatusBarHeight), canvasRect);
    }

    private void DrawTopToolbar()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar, GUILayout.Height(ToolbarHeight)))
        {
            GUILayout.Label("World:", EditorStyles.miniLabel, GUILayout.Width(36f));
            _doc.Theme = (WorldTheme)EditorGUILayout.EnumPopup(_doc.Theme, EditorStyles.toolbarDropDown, GUILayout.Width(86f));

            GUILayout.Space(4f);
            DrawToolButton(ToolMode.Select, "Sel (V)", 48f);
            DrawToolButton(ToolMode.Stamp, "Stmp (B)", 56f);
            DrawToolButton(ToolMode.Rotate, "Rot (Q)", 50f);
            DrawToolButton(ToolMode.Pen, "Pen (P)", 48f);
            DrawToolButton(ToolMode.Arrow, "Arr (A)", 48f);
            DrawToolButton(ToolMode.Note, "Note (T)", 54f);
            DrawToolButton(ToolMode.Eraser, "Ers (E)", 48f, true);

            GUILayout.Space(4f);
            if (GUILayout.Button("↺45°", EditorStyles.toolbarButton, GUILayout.Width(36f))) RotateSelected(45f);
            if (GUILayout.Button("↻45°", EditorStyles.toolbarButton, GUILayout.Width(36f))) RotateSelected(-45f);
            if (GUILayout.Button("Dup", EditorStyles.toolbarButton, GUILayout.Width(32f))) DuplicateSelected();
            if (GUILayout.Button("Del", EditorStyles.toolbarButton, GUILayout.Width(30f))) DeleteSelected();
            if (GUILayout.Button("Undo", EditorStyles.toolbarButton, GUILayout.Width(38f))) PerformUndo();

            GUILayout.Space(4f);
            _showRuler = GUILayout.Toggle(_showRuler, "Ball Ruler", EditorStyles.toolbarButton, GUILayout.Width(64f));
            _showRanges = GUILayout.Toggle(_showRanges, "Ranges", EditorStyles.toolbarButton, GUILayout.Width(50f));
            GUI.backgroundColor = _lockOverlays ? new Color(0.95f, 0.45f, 0.7f) : Color.white;
            bool nextLock = GUILayout.Toggle(_lockOverlays, "Lock OVL", EditorStyles.toolbarButton, GUILayout.Width(60f));
            if (nextLock != _lockOverlays)
            {
                _lockOverlays = nextLock;
                if (_lockOverlays)
                    _selectedIds.RemoveAll(id => { var it = _doc.Items.FirstOrDefault(x => x.Id == id); return it != null && it.IsOverlay; });
            }
            GUI.backgroundColor = Color.white;

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Save", EditorStyles.toolbarButton, GUILayout.Width(38f))) SaveJson();
            if (GUILayout.Button("Load", EditorStyles.toolbarButton, GUILayout.Width(38f))) LoadJson();
            if (GUILayout.Button("Copy", EditorStyles.toolbarButton, GUILayout.Width(40f)))
            {
                EditorGUIUtility.systemCopyBuffer = BuildMarkdownTable();
                ShowNotification(new GUIContent("Level Table copied!"));
            }

            GUI.backgroundColor = new Color(0.25f, 0.88f, 0.55f);
            if (GUILayout.Button("Send to Builder", EditorStyles.toolbarButton, GUILayout.Width(94f)))
                SendToTableBuilder();
            GUI.backgroundColor = Color.white;
        }
    }

    private void DrawToolButton(ToolMode mode, string label, float width, bool isDanger = false)
    {
        bool active = _tool == mode;
        GUI.backgroundColor = active ? (isDanger ? new Color(0.95f, 0.35f, 0.45f) : new Color(0.38f, 0.68f, 1f)) : Color.white;
        if (GUILayout.Button(label, EditorStyles.toolbarButton, GUILayout.Width(width)))
            _tool = mode;
        GUI.backgroundColor = Color.white;
    }

    /* ================================================================
       3-COLUMN VISUAL TILE PALETTE (Matches HTML Palette)
       ================================================================ */
    private void DrawPalette(Rect rect)
    {
        EditorGUI.DrawRect(rect, Hex("#0e0f16"));
        GUILayout.BeginArea(rect);
        GUILayout.Space(6f);
        GUILayout.Label("PREFAB PALETTE", EditorStyles.boldLabel);
        GUILayout.Label("Click tile to Stamp · [Q] Rotate · [E] Eraser", EditorStyles.miniLabel);
        _searchFilter = EditorGUILayout.TextField(_searchFilter, EditorStyles.toolbarSearchField);
        GUILayout.Space(4f);

        _paletteScroll = EditorGUILayout.BeginScrollView(_paletteScroll);

        var groups = new Dictionary<string, List<PrefabSpec>>();
        foreach (var spec in _catalog)
        {
            if (!string.IsNullOrEmpty(_searchFilter) &&
                spec.Label.IndexOf(_searchFilter, StringComparison.OrdinalIgnoreCase) < 0 &&
                spec.Cat.IndexOf(_searchFilter, StringComparison.OrdinalIgnoreCase) < 0 &&
                spec.Prefab.IndexOf(_searchFilter, StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            if (!groups.ContainsKey(spec.Cat)) groups[spec.Cat] = new List<PrefabSpec>();
            groups[spec.Cat].Add(spec);
        }

        GUIStyle nameStyle = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 9, clipping = TextClipping.Clip };
        nameStyle.normal.textColor = Hex("#d4d8ec");
        GUIStyle dimStyle = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 8 };
        dimStyle.normal.textColor = Hex("#7b82a4");
        GUIStyle ovlStyle = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 7 };
        ovlStyle.normal.textColor = Hex("#93c5fd");

        foreach (var kv in groups)
        {
            GUILayout.Space(6f);
            GUILayout.Label(kv.Key.ToUpperInvariant(), EditorStyles.miniBoldLabel);

            var list = kv.Value;
            int cols = 3;
            for (int i = 0; i < list.Count; i += cols)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    for (int c = 0; c < cols; c++)
                    {
                        if (i + c < list.Count)
                        {
                            var spec = list[i + c];
                            bool active = _tool == ToolMode.Stamp && _activeStampLabel == spec.Label;
                            Rect tileRect = GUILayoutUtility.GetRect(74f, 76f, GUILayout.Width(76f), GUILayout.Height(76f));

                            EditorGUI.DrawRect(tileRect, active ? Hex("#1a2d4d") : Hex("#141520"));
                            DrawOutline(tileRect, active ? Hex("#60a5fa") : Hex("#232638"), active ? 1.5f : 1f);

                            Rect iconBg = new Rect(tileRect.x + 16f, tileRect.y + 5f, 44f, 44f);
                            EditorGUI.DrawRect(iconBg, Hex("#08090e"));
                            DrawOutline(iconBg, Hex("#1e2132"), 1f);

                            Rect glyphRect = new Rect(iconBg.x + 7f, iconBg.y + 7f, 30f, 30f);
                            DrawNeonGlyph(glyphRect, spec.Shape, ResolveColor(spec.WorldColor, spec.Color), spec.IsLedge, spec.IsOneWay, 1f, 1f, true, spec.ZoneTag, spec.DefaultSet);

                            if (spec.IsOverlay)
                            {
                                Rect badge = new Rect(tileRect.xMax - 22f, tileRect.y + 2f, 20f, 11f);
                                EditorGUI.DrawRect(badge, new Color(0.38f, 0.65f, 0.98f, 0.25f));
                                GUI.Label(badge, "OVL", ovlStyle);
                            }

                            GUI.Label(new Rect(tileRect.x + 2f, tileRect.y + 51f, tileRect.width - 4f, 12f), spec.Label, nameStyle);
                            GUI.Label(new Rect(tileRect.x + 2f, tileRect.y + 62f, tileRect.width - 4f, 11f), $"{spec.W:0.##}v{spec.H:0.##}", dimStyle);

                            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && tileRect.Contains(Event.current.mousePosition))
                            {
                                _activeStampLabel = spec.Label;
                                _tool = ToolMode.Stamp;
                                Event.current.Use();
                                Repaint();
                            }
                        }
                        else
                        {
                            GUILayout.Space(76f);
                        }
                        if (c < cols - 1) GUILayout.Space(4f);
                    }
                }
                GUILayout.Space(4f);
            }
        }

        EditorGUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    /* ================================================================
       MAIN GRID CANVAS
       ================================================================ */
    private void DrawGridCanvas(Rect rect)
    {
        EditorGUI.DrawRect(rect, Hex("#050508"));
        GUI.BeginClip(rect);

        Rect localRect = new Rect(0f, 0f, rect.width, rect.height);
        DrawGridLines(localRect);

        if (_showRanges)
        {
            foreach (var it in _doc.Items) DrawEnemyRangeGizmo(it);
        }

        foreach (var it in _doc.Items.Where(x => !x.IsOverlay)) DrawPlacedItem(it, false);
        DrawBreakBlockChains();
        foreach (var it in _doc.Items.Where(x => x.IsOverlay)) DrawPlacedItem(it, false);
        foreach (var it in _doc.Items.Where(x => _selectedIds.Contains(x.Id))) DrawSelectionFrame(it);

        // Cyan diamond range handle
        if (_selectedIds.Count == 1 && _tool == ToolMode.Select)
        {
            var sel = _doc.Items.FirstOrDefault(i => i.Id == _selectedIds[0]);
            if (sel != null)
            {
                var rh = GetRangeHandleWorld(sel);
                if (rh.Valid)
                {
                    Vector2 sp = WorldToScreenLocal(rh.WorldPos);
                    Handles.BeginGUI();
                    Vector3[] pts = { new Vector3(sp.x, sp.y - 7f), new Vector3(sp.x + 7f, sp.y), new Vector3(sp.x, sp.y + 7f), new Vector3(sp.x - 7f, sp.y) };
                    Handles.color = Hex("#22d3ee");
                    Handles.DrawAAConvexPolygon(pts);
                    Handles.color = Color.white;
                    Handles.DrawPolyLine(pts[0], pts[1], pts[2], pts[3], pts[0]);
                    Handles.EndGUI();
                }
            }
        }

        // Stamp ghost preview
        if (_tool == ToolMode.Stamp && localRect.Contains(Event.current.mousePosition))
        {
            var spec = _catalog.FirstOrDefault(s => s.Label == _activeStampLabel);
            if (spec != null)
            {
                Vector2 mw = ScreenToWorldLocal(Event.current.mousePosition);
                var ghost = new PlacedItem
                {
                    Label = spec.Label,
                    Prefab = spec.Prefab,
                    X = Snap(mw.x),
                    Y = Snap(mw.y),
                    W = spec.W,
                    H = spec.H,
                    Anchor = spec.Anchor,
                    Pivot = spec.Pivot,
                    Shape = spec.Shape,
                    Color = spec.Color,
                    WorldColor = spec.WorldColor,
                    IsLedge = spec.IsLedge,
                    IsOneWay = true,
                    IsOverlay = spec.IsOverlay,
                    ZoneTag = spec.ZoneTag,
                    SetProps = spec.DefaultSet
                };
                DrawPlacedItem(ghost, true);
            }
        }

        if (_showRuler && _selectedIds.Count > 0)
        {
            var primary = _doc.Items.FirstOrDefault(i => i.Id == _selectedIds[0]);
            if (primary != null) DrawSmartBallRuler(primary);
        }

        if (_tool == ToolMode.Rotate && _selectedIds.Count > 0)
        {
            var primary = _doc.Items.FirstOrDefault(i => i.Id == _selectedIds[0]);
            if (primary != null) DrawRotateDial(primary);
        }

        Handles.BeginGUI();
        foreach (var stroke in _doc.Strokes) DrawStroke(stroke);
        if (_activeStroke != null) DrawStroke(_activeStroke);
        Handles.EndGUI();

        foreach (var n in _doc.Notes)
        {
            Vector2 sp = WorldToScreenLocal(new Vector2(n.X, n.Y));
            GUIStyle ns = new GUIStyle(EditorStyles.boldLabel);
            ns.normal.textColor = n.TextColor;
            string lbl = "✎ " + n.Text;
            Vector2 sz = ns.CalcSize(new GUIContent(lbl));
            if (n.Id == _selectedNoteId)
            {
                Rect nr = new Rect(sp.x - 4f, sp.y - 19f, sz.x + 8f, 20f);
                EditorGUI.DrawRect(nr, new Color(1f, 0.88f, 0.28f, 0.14f));
                DrawOutline(nr, Hex("#ffe047"), 1.5f);
            }
            GUI.Label(new Rect(sp.x, sp.y - 18f, sz.x + 12f, 20f), lbl, ns);
        }

        if (_tool == ToolMode.Eraser && localRect.Contains(Event.current.mousePosition))
        {
            Handles.BeginGUI();
            Handles.color = new Color(0.98f, 0.44f, 0.52f, 0.18f);
            Handles.DrawSolidDisc(Event.current.mousePosition, Vector3.forward, 16f);
            Handles.color = Hex("#fb7185");
            Handles.DrawWireDisc(Event.current.mousePosition, Vector3.forward, 16f);
            Handles.EndGUI();
        }

        if (_isMarqueeSelecting)
        {
            Rect m = GetScreenRect(_dragStartMouse, _marqueeEndMouse);
            EditorGUI.DrawRect(m, new Color(0.38f, 0.65f, 0.98f, 0.16f));
            DrawOutline(m, Hex("#60a5fa"), 1.5f);
        }

        HandleCanvasEvents(localRect);
        GUI.EndClip();
    }

    private void DrawGridLines(Rect localRect)
    {
        Vector2 tl = ScreenToWorldLocal(Vector2.zero);
        Vector2 br = ScreenToWorldLocal(new Vector2(localRect.width, localRect.height));
        int minX = Mathf.FloorToInt(tl.x) - 1, maxX = Mathf.CeilToInt(br.x) + 1;
        int minY = Mathf.FloorToInt(br.y) - 1, maxY = Mathf.CeilToInt(tl.y) + 1;

        GUIStyle axisStyle = new GUIStyle(EditorStyles.miniLabel);
        axisStyle.normal.textColor = Hex("#7a80a4");

        for (int x = minX; x <= maxX; x++)
        {
            float sx = WorldToScreenLocal(new Vector2(x, 0f)).x;
            Color c = x == 0 ? new Color(1f, 0.31f, 0.37f, 0.75f) : (x % 5 == 0 ? new Color(1f, 1f, 1f, 0.13f) : new Color(1f, 1f, 1f, 0.045f));
            EditorGUI.DrawRect(new Rect(sx, 0f, x == 0 ? 2f : 1f, localRect.height), c);
            if (x % 5 == 0 && _ppu >= 12f)
                GUI.Label(new Rect(sx + 3f, localRect.height - 17f, 34f, 16f), x.ToString(), axisStyle);
        }
        for (int y = minY; y <= maxY; y++)
        {
            float sy = WorldToScreenLocal(new Vector2(0f, y)).y;
            Color c = y == 0 ? new Color(0.25f, 0.92f, 0.53f, 0.75f) : (y % 5 == 0 ? new Color(1f, 1f, 1f, 0.13f) : new Color(1f, 1f, 1f, 0.045f));
            EditorGUI.DrawRect(new Rect(0f, sy, localRect.width, y == 0 ? 2f : 1f), c);
            if (y % 5 == 0 && _ppu >= 12f)
                GUI.Label(new Rect(4f, sy - 14f, 34f, 16f), y.ToString(), axisStyle);
        }
    }

    /* ================================================================
       CUSTOM NEON GLYPH RENDERER (1:1 Port of HTML drawGlyph)
       ================================================================ */
    private void DrawPlacedItem(PlacedItem it, bool isGhost)
    {
        Rect b = GetBounds(it);
        Vector2 tl = WorldToScreenLocal(new Vector2(b.xMin, b.yMax));
        Vector2 br = WorldToScreenLocal(new Vector2(b.xMax, b.yMin));
        Rect sr = new Rect(tl.x, tl.y, Mathf.Max(8f, br.x - tl.x), Mathf.Max(6f, br.y - tl.y));
        Color col = ResolveColor(it.WorldColor, it.Color);
        if (isGhost) col.a = 0.55f;
        Vector2 piv = WorldToScreenLocal(GetCenterWorld(it));

        Matrix4x4 prev = GUI.matrix;
        if (Mathf.Abs(it.Rot) > 0.01f) GUIUtility.RotateAroundPivot(-it.Rot, piv);

        DrawNeonGlyph(sr, it.Shape, col, it.IsLedge, it.IsOneWay, it.W, it.H, false, it.ZoneTag, it.SetProps);

        if (!it.IsOverlay && _ppu >= 15f && it.W >= 1.8f && it.H >= 0.45f && it.Shape != "crackDash" && it.Shape != "crackPound")
        {
            GUIStyle ls = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter };
            ls.normal.textColor = new Color(1f, 1f, 1f, isGhost ? 0.55f : 0.88f);
            string lbl = it.Shape == "laser" ? $"Laser ({it.W:0.#}u)" : it.Label;
            GUI.Label(sr, lbl, ls);
        }

        GUI.matrix = prev;
    }

    private void DrawSelectionFrame(PlacedItem it)
    {
        Rect b = GetBounds(it);
        Vector2 tl = WorldToScreenLocal(new Vector2(b.xMin, b.yMax));
        Vector2 br = WorldToScreenLocal(new Vector2(b.xMax, b.yMin));
        Rect sr = new Rect(tl.x, tl.y, Mathf.Max(8f, br.x - tl.x), Mathf.Max(6f, br.y - tl.y));
        Vector2 piv = WorldToScreenLocal(GetCenterWorld(it));

        Matrix4x4 prev = GUI.matrix;
        if (Mathf.Abs(it.Rot) > 0.01f) GUIUtility.RotateAroundPivot(-it.Rot, piv);

        DrawOutline(new Rect(sr.x - 2f, sr.y - 2f, sr.width + 4f, sr.height + 4f), Hex("#ffe047"), 2f);
        if (it.Resize && it.Shape != "laser")
            EditorGUI.DrawRect(new Rect(sr.xMax - 5f, sr.yMax - 5f, 10f, 10f), Hex("#ffe047"));

        GUI.matrix = prev;
    }

    private void DrawNeonGlyph(Rect r, string shape, Color color, bool isLedge, bool isOneWay, float worldW, float worldH, bool isIcon, string zoneTag, string setStr)
    {
        float x = r.x, y = r.y, w = r.width, h = r.height;
        if (isIcon)
        {
            if (shape == "gravIce" || shape == "gravVapor" || shape == "pad" || shape == "oneway" || shape == "ledge")
            {
                float nh = Mathf.Max(8f, h * 0.34f); y += (h - nh) * 0.5f; h = nh;
            }
            else if (shape == "shipCannon" || shape == "laser" || shape == "spinArm")
            {
                float nh = h * 0.56f; y += (h - nh) * 0.5f; h = nh;
            }
            else if (shape.StartsWith("gate"))
            {
                float nw = w * 0.48f; x += (w - nw) * 0.5f; w = nw;
            }
            else if (shape == "icicle" || shape == "leak" || shape == "arch" || shape == "shardZone")
            {
                float nw = w * 0.72f; x += (w - nw) * 0.5f; w = nw;
            }
            r = new Rect(x, y, w, h);
        }

        Color fill = new Color(color.r, color.g, color.b, isOneWay ? 0.14f : 0.24f);
        Handles.BeginGUI();

        if (shape == "cameraZone")
        {
            bool chDist = GetSetBool(setStr, "ChangeDistance", true);
            float dist = GetSetNum(setStr, "CameraDistance", 40f);
            bool chOff = GetSetBool(setStr, "ChangeOffset", false);
            float blend = GetSetNum(setStr, "BlendTime", 0.8f);
            Color tint = isIcon ? color : (!chDist ? Hex("#a78bfa") : (dist <= 26f ? Hex("#fbbf24") : (dist >= 38f ? Hex("#38bdf8") : Hex("#818cf8"))));
            EditorGUI.DrawRect(r, new Color(tint.r, tint.g, tint.b, 0.11f));
            DrawOutline(r, new Color(tint.r, tint.g, tint.b, 0.7f), 1.4f);

            // Camera icon in center
            float sz = isIcon ? Mathf.Min(w, h) * 0.72f : Mathf.Min(40f, Mathf.Min(w, h) * 0.4f);
            float cx = x + w * 0.5f, cy = y + h * 0.5f;
            float bw = sz * 0.6f, bh = sz * 0.42f;
            Rect body = new Rect(cx - sz * 0.38f, cy - bh * 0.4f, bw, bh);
            EditorGUI.DrawRect(body, new Color(tint.r, tint.g, tint.b, 0.35f));
            DrawOutline(body, Color.white, 1.2f);
            Handles.color = Color.white;
            Handles.DrawWireDisc(new Vector2(body.x + bw * 0.28f, body.y - sz * 0.12f), Vector3.forward, sz * 0.12f);
            Handles.DrawWireDisc(new Vector2(body.x + bw * 0.72f, body.y - sz * 0.12f), Vector3.forward, sz * 0.12f);

            if (!isIcon)
            {
                GUIStyle cs = new GUIStyle(EditorStyles.miniBoldLabel);
                cs.normal.textColor = tint;
                GUI.Label(new Rect(x + 6f, y + 4f, w - 10f, 16f), $"CAM · {(chDist ? $"DIST {dist:0}u" : "KEEP")}{(chOff ? " · OFF" : "")} · {blend:0.#}s", cs);
            }
        }
        else if (shape == "crackDash" || shape == "crackPound")
        {
            int hits = Mathf.Clamp(Mathf.RoundToInt(GetSetNum(setStr, "HitsToBreak", 1f)), 1, 3);
            EditorGUI.DrawRect(r, new Color(color.r, color.g, color.b, hits == 1 ? 0.18f : (hits == 2 ? 0.28f : 0.40f)));
            DrawOutline(r, color, hits == 3 ? 3f : (hits == 2 ? 2.2f : 1.6f));
            if (hits >= 2 && !isIcon)
            {
                float ins = Mathf.Max(3f, Mathf.Min(w, h) * 0.12f);
                DrawOutline(new Rect(x + ins, y + ins, w - ins * 2f, h - ins * 2f), hits == 3 ? Color.white : color, 1.2f);
            }
            Handles.color = hits == 3 ? Color.white : color;
            Handles.DrawLine(new Vector2(x + w * 0.1f, y + h * 0.15f), new Vector2(x + w * 0.48f, y + h * 0.48f));
            Handles.DrawLine(new Vector2(x + w * 0.48f, y + h * 0.48f), new Vector2(x + w * 0.9f, y + h * 0.85f));
            if (hits >= 2)
            {
                Handles.DrawLine(new Vector2(x + w * 0.88f, y + h * 0.12f), new Vector2(x + w * 0.52f, y + h * 0.52f));
                Handles.DrawLine(new Vector2(x + w * 0.52f, y + h * 0.52f), new Vector2(x + w * 0.15f, y + h * 0.88f));
            }
            Handles.color = Color.white;
            float cx = x + w * 0.5f, cy = y + h * 0.5f, s = Mathf.Min(w, h) * 0.18f;
            if (shape == "crackDash")
            {
                Handles.DrawLine(new Vector2(cx - s * 0.7f, cy - s), new Vector2(cx + s * 0.8f, cy));
                Handles.DrawLine(new Vector2(cx + s * 0.8f, cy), new Vector2(cx - s * 0.7f, cy + s));
            }
            else
            {
                Handles.DrawLine(new Vector2(cx - s, cy - s * 0.6f), new Vector2(cx, cy + s * 0.8f));
                Handles.DrawLine(new Vector2(cx, cy + s * 0.8f), new Vector2(cx + s, cy - s * 0.6f));
            }
            if (!isIcon && w >= 18f)
            {
                Rect bg = new Rect(x + w - 15f, y + 2f, 13f, 13f);
                EditorGUI.DrawRect(bg, new Color(0.04f, 0.04f, 0.07f, 0.85f));
                GUIStyle hs = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 9 };
                hs.normal.textColor = hits == 3 ? Color.white : color;
                GUI.Label(bg, hits.ToString(), hs);
            }
        }
        else if (shape == "slope")
        {
            Vector3 p0 = new Vector3(x, y + h), p1 = new Vector3(x + w, y), p2 = new Vector3(x + w, y + h);
            Handles.color = fill; Handles.DrawAAConvexPolygon(p0, p1, p2);
            Handles.color = color; Handles.DrawPolyLine(p0, p1, p2, p0);
        }
        else if (shape == "spike")
        {
            Vector3 p0 = new Vector3(x, y + h), p1 = new Vector3(x + w * 0.5f, y), p2 = new Vector3(x + w, y + h);
            Handles.color = fill; Handles.DrawAAConvexPolygon(p0, p1, p2);
            Handles.color = color; Handles.DrawPolyLine(p0, p1, p2, p0);
        }
        else if (shape == "icicle")
        {
            Vector3 p0 = new Vector3(x + 1f, y + 1f), p1 = new Vector3(x + w - 1f, y + 1f), p2 = new Vector3(x + w * 0.5f, y + h - 1f);
            Handles.color = new Color(0.45f, 0.9f, 1f, 0.65f); Handles.DrawAAConvexPolygon(p0, p1, p2);
            Handles.color = Color.white; Handles.DrawPolyLine(p0, p1, p2, p0);
            Handles.DrawLine(new Vector2(x + w * 0.5f, y + 1f), new Vector2(x + w * 0.5f, y + h - 1f));
        }
        else if (shape == "iceSurface")
        {
            EditorGUI.DrawRect(r, new Color(0.51f, 0.92f, 1f, 0.72f));
            DrawOutline(r, Color.white, 3f);
        }
        else if (shape == "gravIce" || shape == "gravVapor")
        {
            EditorGUI.DrawRect(r, shape == "gravIce" ? new Color(0.75f, 0.96f, 1f, 0.78f) : new Color(0.92f, 0.84f, 1f, 0.82f));
            DrawOutline(r, Color.white, 2.2f);
        }
        else if (shape == "polarityElec" || shape == "polarityFlip")
        {
            EditorGUI.DrawRect(r, Color.white);
            float pad = Mathf.Min(w, h) * 0.14f;
            EditorGUI.DrawRect(new Rect(x + pad, y + pad, w - pad * 2f, h - pad * 2f), Hex("#00d8f0"));
            float barH = Mathf.Max(2.5f, h * 0.14f);
            EditorGUI.DrawRect(new Rect(x + 2f, y + h * 0.12f, w - 4f, barH), Hex("#ffcc4d"));
            EditorGUI.DrawRect(new Rect(x + 2f, y + h * 0.88f - barH, w - 4f, barH), Hex("#ffcc4d"));
        }
        else if (shape == "shipCannon")
        {
            float leftW = w * 0.44f, rightX = x + w * 0.54f, rightW = w * 0.46f;
            Rect lb = new Rect(x + w * 0.04f, y + 2f, leftW - w * 0.04f, h - 4f);
            Rect rb = new Rect(rightX, y + h * 0.16f, rightW, h * 0.68f);
            EditorGUI.DrawRect(lb, new Color(0f, 0.86f, 0.96f, 0.72f)); DrawOutline(lb, Color.white, 2f);
            EditorGUI.DrawRect(rb, new Color(0f, 0.86f, 0.96f, 0.72f)); DrawOutline(rb, Color.white, 2f);
        }
        else if (shape == "spinArm")
        {
            float wheelR = Mathf.Min(w * 0.34f, h * 0.46f);
            Vector2 wc = new Vector2(x + w - wheelR - 1f, y + h * 0.5f);
            Handles.color = new Color(0.7f, 0.14f, 0.57f, 0.75f); Handles.DrawSolidDisc(wc, Vector3.forward, wheelR);
            Handles.color = Hex("#ff99ee"); Handles.DrawWireDisc(wc, Vector3.forward, wheelR);
            float hubS = Mathf.Min(w * 0.5f, h * 0.82f);
            Rect hub = new Rect(x + 2f, y + (h - hubS) * 0.5f, hubS, hubS);
            EditorGUI.DrawRect(hub, Hex("#00e1f5")); DrawOutline(hub, Color.white, 2f);
            EditorGUI.DrawRect(new Rect(x + hubS * 0.5f, wc.y - 2f, wc.x - (x + hubS * 0.5f), 4f), Color.white);
        }
        else if (shape == "poolZone")
        {
            EditorGUI.DrawRect(r, new Color(color.r, color.g, color.b, isIcon ? 0.55f : 0.25f));
            DrawOutline(r, color, 1.4f);
            Handles.color = Color.white;
            Handles.DrawLine(new Vector2(x, y + 3f), new Vector2(x + w, y + 3f));
            if (!isIcon)
            {
                GUIStyle ps = new GUIStyle(EditorStyles.miniBoldLabel); ps.normal.textColor = color;
                GUI.Label(new Rect(x + 4f, y + 4f, 60f, 14f), string.IsNullOrEmpty(zoneTag) ? "POOL" : zoneTag, ps);
            }
        }
        else if (shape == "shardZone")
        {
            EditorGUI.DrawRect(r, new Color(color.r, color.g, color.b, 0.15f));
            DrawOutline(r, color, 1.4f);
            Vector2 c = r.center;
            float sz = Mathf.Min(w, h) * 0.38f;
            Vector3[] kite = { new Vector3(c.x, c.y - sz), new Vector3(c.x + sz * 0.7f, c.y), new Vector3(c.x, c.y + sz), new Vector3(c.x - sz * 0.7f, c.y) };
            Handles.color = new Color(color.r, color.g, color.b, 0.75f); Handles.DrawAAConvexPolygon(kite);
            Handles.color = Color.white; Handles.DrawPolyLine(kite[0], kite[1], kite[2], kite[3], kite[0]);
            if (!isIcon)
            {
                GUIStyle ss = new GUIStyle(EditorStyles.miniBoldLabel); ss.normal.textColor = color;
                GUI.Label(new Rect(x + 4f, y + 2f, 65f, 14f), string.IsNullOrEmpty(zoneTag) ? "SHARDS" : zoneTag, ss);
            }
        }
        else if (shape == "laser")
        {
            float ew = isIcon ? Mathf.Max(5f, w * 0.22f) : Mathf.Min(12f, Mathf.Max(6f, h * 0.8f));
            EditorGUI.DrawRect(new Rect(x, y + h * 0.1f, ew, h * 0.8f), Hex("#50ebff"));
            EditorGUI.DrawRect(new Rect(x + w - ew, y + h * 0.1f, ew, h * 0.8f), Hex("#50ebff"));
            EditorGUI.DrawRect(new Rect(x + ew, y + h * 0.32f, w - ew * 2f, Mathf.Max(3f, h * 0.36f)), color);
            EditorGUI.DrawRect(new Rect(x + ew, y + h * 0.45f, w - ew * 2f, 1.5f), Color.white);
        }
        else if (shape == "orb")
        {
            Vector2 c = r.center; float rad = Mathf.Min(w, h) * 0.44f;
            Handles.color = Hex("#e0fbff"); Handles.DrawWireDisc(c, Vector3.forward, rad);
            Handles.color = color; Handles.DrawSolidDisc(c, Vector3.forward, rad * 0.46f);
            Handles.color = Color.white; Handles.DrawSolidDisc(c, Vector3.forward, rad * 0.2f);
        }
        else if (shape == "leak" || shape == "leakSmall")
        {
            EditorGUI.DrawRect(new Rect(x + w * 0.15f, y + 1f, w * 0.7f, h * 0.52f), new Color(color.r, color.g, color.b, 0.75f));
            DrawOutline(new Rect(x + w * 0.15f, y + 1f, w * 0.7f, h * 0.52f), Color.white, 1.2f);
            Handles.color = Color.white;
            for (int i = 0; i < 4; i++)
            {
                float lx = x + w * (0.24f + i * 0.17f);
                Handles.DrawLine(new Vector2(lx, y + h * 0.53f), new Vector2(lx, y + h * (i % 2 == 0 ? 0.95f : 0.8f)));
            }
        }
        else if (shape == "beam1" || shape == "beam2" || shape == "beam3")
        {
            Vector2 c = r.center; float rad = Mathf.Min(w, h) * 0.2f;
            Vector3[] hub = { new Vector3(c.x, c.y - rad), new Vector3(c.x + rad, c.y), new Vector3(c.x, c.y + rad), new Vector3(c.x - rad, c.y) };
            Handles.color = Hex("#2dd4bf"); Handles.DrawAAConvexPolygon(hub);
            Handles.color = Color.white; Handles.DrawPolyLine(hub[0], hub[1], hub[2], hub[3], hub[0]);
            int cnt = shape == "beam1" ? 1 : (shape == "beam2" ? 2 : 3);
            float armLen = Mathf.Min(w, h) * 0.46f;
            Handles.color = Hex("#ff33cc");
            for (int i = 0; i < cnt; i++)
            {
                float a = i * Mathf.PI * 2f / cnt;
                Handles.DrawAAPolyLine(3.5f, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * 1.1f), c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * armLen);
            }
        }
        else if (shape.StartsWith("gate"))
        {
            EditorGUI.DrawRect(r, new Color(color.r, color.g, color.b, 0.18f));
            DrawOutline(r, color, 2f);
            Handles.color = color;
            Handles.DrawWireDisc(r.center, Vector3.forward, Mathf.Min(w, h) * 0.25f);
        }
        else if (shape == "saw")
        {
            Vector2 c = r.center; float rad = Mathf.Min(w, h) * 0.45f;
            Handles.color = fill; Handles.DrawSolidDisc(c, Vector3.forward, rad * 0.78f);
            Handles.color = color; Handles.DrawWireDisc(c, Vector3.forward, rad * 0.78f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                Handles.DrawLine(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * 0.62f), c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad);
            }
        }
        else if (shape == "chevrons" || shape == "conveyor")
        {
            EditorGUI.DrawRect(r, fill);
            DrawOutline(r, shape == "conveyor" ? Color.white : color, 1.8f);
            Handles.color = Color.white;
            int n = isIcon ? 1 : Mathf.Max(1, Mathf.FloorToInt(w / 16f));
            for (int i = 0; i < n; i++)
            {
                float cx = x + (i + 0.5f) * (w / n);
                Handles.DrawLine(new Vector2(cx - 4f, y + h * 0.22f), new Vector2(cx + 4f, y + h * 0.5f));
                Handles.DrawLine(new Vector2(cx + 4f, y + h * 0.5f), new Vector2(cx - 4f, y + h * 0.78f));
            }
        }
        else if (shape == "diamond")
        {
            Vector2 c = r.center;
            Vector3[] pts = { new Vector3(c.x, y + 1f), new Vector3(x + w - 1f, c.y), new Vector3(c.x, y + h - 1f), new Vector3(x + 1f, c.y) };
            Handles.color = fill; Handles.DrawAAConvexPolygon(pts);
            Handles.color = color; Handles.DrawPolyLine(pts[0], pts[1], pts[2], pts[3], pts[0]);
        }
        else if (shape == "atom")
        {
            Vector2 c = r.center; float rad = Mathf.Min(w, h) * 0.42f;
            Handles.color = color; Handles.DrawSolidDisc(c, Vector3.forward, rad * 0.2f);
            Handles.DrawWireDisc(c, Vector3.forward, rad);
        }
        else if (shape == "arch")
        {
            EditorGUI.DrawRect(r, fill); DrawOutline(r, color, 1.8f);
            DrawOutline(new Rect(x + w * 0.2f, y + h * 0.2f, w * 0.6f, h * 0.8f), Color.white, 1.4f);
        }
        else if (shape == "portal" || shape == "checkpoint")
        {
            Vector2 c = r.center; float rad = Mathf.Min(w, h) * 0.45f;
            Handles.color = fill; Handles.DrawSolidDisc(c, Vector3.forward, rad * 0.75f);
            Handles.color = color; Handles.DrawWireDisc(c, Vector3.forward, rad * 0.75f);
            if (shape == "portal") Handles.DrawWireDisc(c, Vector3.forward, rad * 0.45f);
            else
            {
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 6f;
                    Handles.DrawLine(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * 0.72f), c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad);
                }
            }
        }
        else if (shape == "stomp")
        {
            EditorGUI.DrawRect(r, fill); DrawOutline(r, color, 1.8f);
            DrawOutline(new Rect(x + w * 0.22f, y + h * 0.22f, w * 0.56f, h * 0.56f), color, 1.4f);
            Handles.color = Color.white;
            float cx = x + w * 0.5f, by = y + h * 0.72f;
            Handles.DrawLine(new Vector2(cx - 5f, by - 5f), new Vector2(cx, by + 3f));
            Handles.DrawLine(new Vector2(cx, by + 3f), new Vector2(cx + 5f, by - 5f));
        }
        else if (shape == "cracked")
        {
            EditorGUI.DrawRect(r, fill); DrawOutline(r, color, 1.8f);
            Handles.color = color;
            Handles.DrawLine(new Vector2(x, y), new Vector2(x + w * 0.55f, y + h * 0.48f));
            Handles.DrawLine(new Vector2(x + w * 0.55f, y + h * 0.48f), new Vector2(x + w, y + h));
        }
        else if (shape == "firejet")
        {
            float baseH = Mathf.Max(4f, h * 0.18f);
            EditorGUI.DrawRect(new Rect(x, y + h - baseH, w, baseH), color);
            Rect plume = new Rect(x + w * 0.2f, y, w * 0.6f, h - baseH);
            EditorGUI.DrawRect(plume, fill); DrawOutline(plume, color, 1.4f);
        }
        else if (shape == "cannon")
        {
            Rect body = new Rect(x, y + h * 0.15f, w * 0.66f, h * 0.7f);
            Rect barrel = new Rect(x + w * 0.66f, y + h * 0.3f, w * 0.34f, h * 0.4f);
            EditorGUI.DrawRect(body, fill); DrawOutline(body, color, 1.6f);
            EditorGUI.DrawRect(barrel, fill); DrawOutline(barrel, color, 1.6f);
        }
        else if (shape == "leaper")
        {
            Vector2 c = r.center; float rad = Mathf.Min(w, h) * 0.42f;
            Handles.color = color; Handles.DrawSolidDisc(c, Vector3.forward, rad);
            Handles.color = Color.white; Handles.DrawSolidDisc(c, Vector3.forward, rad * 0.45f);
        }
        else if (shape == "ledge")
        {
            EditorGUI.DrawRect(r, fill); DrawOutline(r, Color.white, isIcon ? 2.4f : 3.2f);
        }
        else if (shape == "killpit")
        {
            EditorGUI.DrawRect(r, new Color(1f, 0.08f, 0.29f, 0.45f)); DrawOutline(r, color, 1.6f);
        }
        else
        {
            EditorGUI.DrawRect(r, fill);
            if (!isIcon && (worldW > 1.2f || worldH > 1.2f) && (w > 24f || h > 24f))
            {
                Handles.color = new Color(color.r, color.g, color.b, 0.25f);
                int cols = Mathf.RoundToInt(worldW), rows = Mathf.RoundToInt(worldH);
                for (int i = 1; i < cols; i++) Handles.DrawLine(new Vector2(x + i * w / cols, y), new Vector2(x + i * w / cols, y + h));
                for (int j = 1; j < rows; j++) Handles.DrawLine(new Vector2(x, y + j * h / rows), new Vector2(x + w, y + j * h / rows));
            }
            DrawOutline(r, color, 1.6f);
        }

        Handles.EndGUI();
    }

    /* ================================================================
       SMART PARABOLIC BALL RULER (1:1 Port of HTML Ruler)
       ================================================================ */
    private void DrawBallAt(float wx, float wy, float alpha, Color col)
    {
        Vector2 p = WorldToScreenLocal(new Vector2(wx, wy));
        float r = 0.5f * _ppu;
        Handles.BeginGUI();
        Handles.color = new Color(col.r, col.g, col.b, alpha * 0.85f);
        Handles.DrawSolidDisc(p, Vector3.forward, r);
        Handles.color = new Color(1f, 1f, 1f, alpha);
        Handles.DrawWireDisc(p, Vector3.forward, r);
        Handles.EndGUI();
    }

    private void DrawParabola(float ox, float oy, float dist, float apex, Color col, string label)
    {
        Handles.BeginGUI();
        Handles.color = col;
        Vector3 prev = Vector3.zero;
        for (int i = 0; i <= 24; i++)
        {
            float t = i / 24f;
            Vector2 sp = WorldToScreenLocal(new Vector2(ox + t * dist, oy + 0.5f + 4f * apex * t * (1f - t)));
            if (i > 0) Handles.DrawDottedLine(prev, sp, 3f);
            prev = sp;
        }
        Vector2 land = WorldToScreenLocal(new Vector2(ox + dist, oy));
        Handles.DrawSolidDisc(land, Vector3.forward, 3.5f);
        Handles.EndGUI();

        Vector2 peak = WorldToScreenLocal(new Vector2(ox + dist * 0.5f, oy + 0.5f + apex));
        GUIStyle st = new GUIStyle(EditorStyles.miniBoldLabel); st.normal.textColor = col;
        GUI.Label(new Rect(peak.x - 24f, peak.y - 16f, 130f, 16f), label, st);
    }

    private void DrawSmartBallRuler(PlacedItem it)
    {
        if (it.IsOverlay) return;
        if (it.Label == "BouncePad" || it.Label == "Orb_Earth") { DrawGroundPoundRuler(it); return; }
        Rect b = GetBounds(it);
        if (it.Label == "Wall_1x12" || (it.Shape == "grid" && b.height >= 3f && b.height > b.width)) { DrawWaterWallJumpPreviz(it); return; }

        float ox = b.xMax, oy = b.yMax;
        DrawBallAt(ox - 0.5f, oy + 0.5f, 0.95f, Hex("#ffd166"));
        DrawParabola(ox, oy, 6.1f, 3.15f, Hex("#4ade80"), "Walk 6.1u");
        DrawParabola(ox, oy, 8.9f, 3.15f, Hex("#facc15"), "Run 8.9u");

        // Run + Dash 13.0u
        Handles.BeginGUI();
        Handles.color = Hex("#fb923c");
        Vector3 prev = Vector3.zero;
        for (int i = 0; i <= 12; i++)
        {
            float t = i / 12f;
            Vector2 p = WorldToScreenLocal(new Vector2(ox + t * 4.45f, oy + 0.5f + 3.15f * (1f - (1f - t) * (1f - t))));
            if (i > 0) Handles.DrawDottedLine(prev, p, 3f);
            prev = p;
        }
        Vector2 dEnd = WorldToScreenLocal(new Vector2(ox + 8.65f, oy + 0.5f + 3.15f));
        Handles.DrawDottedLine(prev, dEnd, 3f);
        prev = dEnd;
        for (int i = 1; i <= 12; i++)
        {
            float t = i / 12f;
            Vector2 p = WorldToScreenLocal(new Vector2(ox + 8.65f + t * 4.35f, oy + 0.5f + 3.15f * (1f - t * t)));
            Handles.DrawDottedLine(prev, p, 3f);
            prev = p;
        }
        Handles.EndGUI();
        DrawBallAt(ox + 8.65f, oy + 0.5f + 3.15f, 0.45f, Hex("#fb923c"));
        GUIStyle ds = new GUIStyle(EditorStyles.miniBoldLabel); ds.normal.textColor = Hex("#fb923c");
        GUI.Label(new Rect(dEnd.x - 16f, dEnd.y - 24f, 110f, 16f), "Run+Dash 13.0u", ds);

        // Air DJ 15.3u (+6.3u)
        Handles.BeginGUI();
        Handles.color = Hex("#38bdf8");
        for (int i = 0; i <= 20; i++)
        {
            float t = i / 20f;
            float wx = ox + 4.45f + t * (15.3f - 4.45f);
            float wy = oy + 0.5f + (t < 0.4f ? 3.15f + 3.15f * (1f - Mathf.Pow(1f - t / 0.4f, 2f)) : 6.3f * (1f - Mathf.Pow((t - 0.4f) / 0.6f, 2f)));
            Vector2 p = WorldToScreenLocal(new Vector2(wx, wy));
            if (i > 0) Handles.DrawDottedLine(prev, p, 3f);
            prev = p;
        }
        Handles.EndGUI();
        Vector2 djPeak = WorldToScreenLocal(new Vector2(ox + 8.8f, oy + 0.5f + 6.3f));
        DrawBallAt(ox + 8.8f, oy + 0.5f + 6.3f, 0.35f, Hex("#38bdf8"));
        GUIStyle asy = new GUIStyle(EditorStyles.miniBoldLabel); asy.normal.textColor = Hex("#38bdf8");
        GUI.Label(new Rect(djPeak.x - 28f, djPeak.y - 24f, 130f, 16f), "Air DJ 15.3u (+6.3u)", asy);
    }

    private void DrawGroundPoundRuler(PlacedItem it)
    {
        Rect b = GetBounds(it);
        float cx = b.center.x, topY = b.yMax;
        float normalH = GetSetNum(it.SetProps, "BounceHeight", 6.0f);
        float gpH = GetSetNum(it.SetProps, "GroundPoundHeight", 10.5f);

        DrawBallAt(cx - 1.2f, topY + 3.8f, 0.85f, Hex("#d9922e"));
        Handles.BeginGUI();
        Handles.color = Hex("#f59e0b");
        Handles.DrawDottedLine(WorldToScreenLocal(new Vector2(cx - 1.2f, topY + 3.8f)), WorldToScreenLocal(new Vector2(cx - 1.2f, topY + 0.5f)), 3f);
        Handles.EndGUI();

        DrawParabola(cx, topY, 4.5f, normalH, Hex("#facc15"), $"Bounce +{normalH:0.#}u");
        DrawParabola(cx, topY, 7.5f, gpH, Hex("#fb923c"), $"GP Super-Bounce +{gpH:0.#}u");
        DrawBallAt(cx, topY + 0.5f + gpH, 0.9f, Hex("#fb923c"));
    }

    private void DrawWaterWallJumpPreviz(PlacedItem wallItem)
    {
        Rect wb = GetBounds(wallItem);
        Rect bestOpp = default;
        bool hasOpp = false;
        float bestGap = 999f;
        int side = 1;

        foreach (var other in _doc.Items)
        {
            if (other.Id == wallItem.Id || other.IsOverlay) continue;
            Rect ob = GetBounds(other);
            if (ob.height < 2f) continue;
            float overlapY = Mathf.Min(wb.yMax, ob.yMax) - Mathf.Max(wb.yMin, ob.yMin);
            if (overlapY < 2f) continue;
            float gapR = ob.xMin - wb.xMax;
            if (gapR >= 1.5f && gapR <= 7.5f && gapR < bestGap) { bestGap = gapR; bestOpp = ob; hasOpp = true; side = 1; }
            float gapL = wb.xMin - ob.xMax;
            if (gapL >= 1.5f && gapL <= 7.5f && gapL < bestGap) { bestGap = gapL; bestOpp = ob; hasOpp = true; side = -1; }
        }

        float hopH = 2.6f;
        if (hasOpp)
        {
            float leftX = side == 1 ? wb.xMax : bestOpp.xMax;
            float rightX = side == 1 ? bestOpp.xMin : wb.xMin;
            float startY = Mathf.Max(wb.yMin, bestOpp.yMin) + 0.8f;
            float endY = Mathf.Min(wb.yMax, bestOpp.yMax);
            Color col = (bestGap >= 2.8f && bestGap <= 5.2f) ? Hex("#38bdf8") : (bestGap < 2.8f ? Hex("#facc15") : Hex("#fb7185"));

            Vector2 m1 = WorldToScreenLocal(new Vector2(leftX, endY + 0.4f));
            Vector2 m2 = WorldToScreenLocal(new Vector2(rightX, endY + 0.4f));
            Handles.BeginGUI(); Handles.color = col; Handles.DrawLine(m1, m2); Handles.EndGUI();
            GUIStyle ws = new GUIStyle(EditorStyles.miniBoldLabel); ws.normal.textColor = col;
            GUI.Label(new Rect((m1.x + m2.x) * 0.5f - 60f, m1.y - 16f, 180f, 16f), $"Water Wall Shaft: {bestGap:0.0}u", ws);

            float curY = startY; bool onLeft = true; int hops = 0;
            DrawBallAt(leftX + 0.5f, curY, 0.95f, Hex("#38bdf8"));
            while (curY + hopH <= endY + 1.2f && hops < 10)
            {
                float x0 = onLeft ? leftX + 0.5f : rightX - 0.5f;
                float x1 = onLeft ? rightX - 0.5f : leftX + 0.5f;
                float y0 = curY, y1 = curY + hopH;
                Handles.BeginGUI(); Handles.color = col;
                Vector2 prev = Vector2.zero;
                for (int i = 0; i <= 12; i++)
                {
                    float t = i / 12f;
                    Vector2 p = WorldToScreenLocal(new Vector2(Mathf.Lerp(x0, x1, t), y0 + hopH * t + 0.65f * Mathf.Sin(t * Mathf.PI)));
                    if (i > 0) Handles.DrawDottedLine(prev, p, 3f);
                    prev = p;
                }
                Handles.EndGUI();
                DrawBallAt(x1, y1, 0.52f, Hex("#38bdf8"));
                curY = y1; onLeft = !onLeft; hops++;
            }
        }
        else
        {
            float wx = wb.xMax;
            Vector2 s3 = WorldToScreenLocal(new Vector2(wx + 3f, wb.yMax));
            Vector2 s5 = WorldToScreenLocal(new Vector2(wx + 5f, wb.yMin));
            Rect zone = new Rect(s3.x, s3.y, s5.x - s3.x, s5.y - s3.y);
            EditorGUI.DrawRect(zone, new Color(0.22f, 0.74f, 0.97f, 0.08f));
            DrawOutline(zone, new Color(0.22f, 0.74f, 0.97f, 0.7f), 1.4f);
            GUIStyle ws = new GUIStyle(EditorStyles.miniBoldLabel); ws.normal.textColor = Hex("#38bdf8");
            GUI.Label(new Rect(s3.x - 4f, s3.y - 16f, 220f, 16f), "Opposing wall zone (3–5u) · +2.6u/hop", ws);
        }
    }

    /* ================================================================
       ENEMY RANGE GIZMOS & BREAK-BLOCK CHAINS
       ================================================================ */
    private void DrawEnemyRangeGizmo(PlacedItem it)
    {
        Vector2 cw = GetCenterWorld(it);
        Vector2 c = WorldToScreenLocal(cw);

        Handles.BeginGUI();
        if (it.Shape == "spinArm")
        {
            float armLen = GetSetNum(it.SetProps, "ArmLength", 2.5f);
            float spinSpd = GetSetNum(it.SetProps, "SpinSpeed", 120f);
            float tipSpeed = armLen * Mathf.Abs(spinSpd) * 0.01745f;
            bool tooFast = tipSpeed > 25f;
            Color col = tooFast ? Hex("#ff2a4b") : new Color(0.96f, 0.45f, 0.71f, 0.72f);
            Handles.color = col;
            Handles.DrawWireDisc(c, Vector3.forward, armLen * _ppu);
            Vector2 tipS = WorldToScreenLocal(cw + RotVec(armLen, 0f, it.Rot));
            Handles.DrawDottedLine(c, tipS, 3f);
            GUIStyle st = new GUIStyle(EditorStyles.miniBoldLabel); st.normal.textColor = col;
            GUI.Label(new Rect(c.x - 40f, c.y - armLen * _ppu - 16f, 160f, 16f), $"R={armLen:0.#}u · {tipSpeed:0.0} u/s{(tooFast ? " TOO FAST!" : "")}", st);
        }
        else if (it.Shape == "beam1" || it.Shape == "beam2" || it.Shape == "beam3")
        {
            float len = GetSetNum(it.SetProps, "Length", 2.5f);
            Handles.color = new Color(1f, 0.2f, 0.8f, 0.6f);
            Handles.DrawWireDisc(c, Vector3.forward, len * _ppu);
        }
        else if (it.Shape == "stomp")
        {
            float drop = GetSetNum(it.SetProps, "Drop", 6f);
            float hw = it.W * 0.5f, hh = it.H * 0.5f;
            Vector3[] pts = {
                WorldToScreenLocal(cw + RotVec(-hw, -hh, it.Rot)),
                WorldToScreenLocal(cw + RotVec(hw, -hh, it.Rot)),
                WorldToScreenLocal(cw + RotVec(hw, -hh - drop, it.Rot)),
                WorldToScreenLocal(cw + RotVec(-hw, -hh - drop, it.Rot))
            };
            Handles.color = new Color(0.78f, 0.14f, 1f, 0.12f); Handles.DrawAAConvexPolygon(pts);
            Handles.color = Hex("#e879f9"); Handles.DrawPolyLine(pts[0], pts[1], pts[2], pts[3], pts[0]);
            Vector2 a1 = WorldToScreenLocal(cw + RotVec(0f, -hh, it.Rot));
            Vector2 a2 = WorldToScreenLocal(cw + RotVec(0f, -hh - drop, it.Rot));
            Handles.DrawDottedLine(a1, a2, 3f);
            DrawArrowHead(a1, a2, Hex("#e879f9"));
        }
        else if (it.Shape == "leaper")
        {
            float h = GetSetNum(it.SetProps, "Height", 6f);
            Vector2 apex = WorldToScreenLocal(cw + RotVec(0f, h, it.Rot));
            Handles.color = Hex("#fb923c"); Handles.DrawDottedLine(c, apex, 3f);
            DrawArrowHead(c, apex, Hex("#fb923c"));
        }
        else if (it.Shape == "moving" || it.Shape == "saw")
        {
            Vector2 tr = GetSetVec2(it.SetProps, "Travel", Vector2.zero);
            if (tr.sqrMagnitude > 0.001f)
            {
                Vector2 p2 = WorldToScreenLocal(cw + RotVec(tr.x, tr.y, it.Rot));
                Color col = it.Shape == "moving" ? Hex("#ffd60a") : Hex("#ff2a6d");
                Handles.color = col; Handles.DrawDottedLine(c, p2, 3f);
                DrawArrowHead(c, p2, col);
            }
        }
        else if (it.Shape == "cannon" || it.Shape == "shipCannon")
        {
            float rng = GetSetNum(it.SetProps, "Range", 16f);
            Vector2 p2 = WorldToScreenLocal(cw + RotVec(rng, 0f, it.Rot));
            Color col = it.Shape == "shipCannon" ? Hex("#22d3ee") : Hex("#ff465a");
            Handles.color = col; Handles.DrawDottedLine(c, p2, 4f);
            DrawArrowHead(c, p2, col);
        }
        Handles.EndGUI();
    }

    private void DrawBreakBlockChains()
    {
        var list = _doc.Items.Where(it => (it.Shape == "crackDash" || it.Shape == "crackPound") && GetSetBool(it.SetProps, "ChainReaction", true)).ToList();
        if (list.Count < 2) return;
        Handles.BeginGUI();
        for (int i = 0; i < list.Count; i++)
        {
            for (int j = i + 1; j < list.Count; j++)
            {
                var a = list[i]; var b = list[j];
                if (a.Shape != b.Shape) continue;
                Rect ba = GetBounds(a), bb = GetBounds(b);
                bool touchH = (Mathf.Abs(ba.xMax - bb.xMin) <= 0.08f || Mathf.Abs(bb.xMax - ba.xMin) <= 0.08f) && (Mathf.Min(ba.yMax, bb.yMax) - Mathf.Max(ba.yMin, bb.yMin) > 0.2f);
                bool touchV = (Mathf.Abs(ba.yMax - bb.yMin) <= 0.08f || Mathf.Abs(bb.yMax - ba.yMin) <= 0.08f) && (Mathf.Min(ba.xMax, bb.xMax) - Mathf.Max(ba.xMin, bb.xMin) > 0.2f);
                if (touchH || touchV)
                {
                    float wx = touchH ? (Mathf.Abs(ba.xMax - bb.xMin) <= 0.08f ? ba.xMax : ba.xMin) : (Mathf.Max(ba.xMin, bb.xMin) + Mathf.Min(ba.xMax, bb.xMax)) * 0.5f;
                    float wy = touchH ? (Mathf.Max(ba.yMin, bb.yMin) + Mathf.Min(ba.yMax, bb.yMax)) * 0.5f : (Mathf.Abs(ba.yMax - bb.yMin) <= 0.08f ? ba.yMax : ba.yMin);
                    Vector2 sp = WorldToScreenLocal(new Vector2(wx, wy));
                    Handles.color = Color.white; Handles.DrawSolidDisc(sp, Vector3.forward, 3.2f);
                    Handles.color = a.Color; Handles.DrawWireDisc(sp, Vector3.forward, 3.5f);
                }
            }
        }
        Handles.EndGUI();
    }

    private void DrawRotateDial(PlacedItem item)
    {
        Vector2 piv = WorldToScreenLocal(GetCenterWorld(item));
        float r = Mathf.Max(40f, Mathf.Max(item.W, item.H) * _ppu * 0.55f);
        Handles.BeginGUI();
        Handles.color = Hex("#c084fc");
        Handles.DrawWireDisc(piv, Vector3.forward, r);
        for (int deg = 0; deg < 360; deg += 45)
        {
            float a = -deg * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Handles.DrawLine(piv + d * (r - 5f), piv + d * (r + 5f));
        }
        float rad = -item.Rot * Mathf.Deg2Rad;
        Vector2 n = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        Handles.color = Hex("#ffe047");
        Handles.DrawLine(piv, piv + n * (r + 12f));
        Handles.DrawSolidDisc(piv + n * r, Vector3.forward, 5f);
        Handles.EndGUI();

        GUIStyle st = new GUIStyle(EditorStyles.boldLabel); st.normal.textColor = Hex("#ffe047");
        GUI.Label(new Rect(piv.x + r + 12f, piv.y - 8f, 150f, 18f), $"Rot: {item.Rot:0.#}° (Shift=45°)", st);
    }

    private void DrawStroke(StrokeAnnotation st)
    {
        if (st.Points == null || st.Points.Count < 2) return;
        Handles.color = st.StrokeColor;
        for (int i = 0; i < st.Points.Count - 1; i++)
            Handles.DrawLine(WorldToScreenLocal(st.Points[i]), WorldToScreenLocal(st.Points[i + 1]));
        if (st.IsArrow)
            DrawArrowHead(WorldToScreenLocal(st.Points[0]), WorldToScreenLocal(st.Points[st.Points.Count - 1]), st.StrokeColor);
    }

    private static void DrawArrowHead(Vector2 p1, Vector2 p2, Color col)
    {
        Vector2 dir = (p2 - p1).normalized;
        if (dir.sqrMagnitude < 0.001f) return;
        Vector2 perp = new Vector2(-dir.y, dir.x);
        Handles.color = col;
        Handles.DrawLine(p2, p2 - dir * 10f + perp * 4.5f);
        Handles.DrawLine(p2, p2 - dir * 10f - perp * 4.5f);
    }

    /* ================================================================
       CANVAS INPUT EVENTS
       ================================================================ */
    private void HandleCanvasEvents(Rect localRect)
    {
        Event e = Event.current;
        if (e.type == EventType.MouseMove && (_tool == ToolMode.Stamp || _tool == ToolMode.Eraser)) Repaint();
        if (!localRect.Contains(e.mousePosition) && !_isPanning && !_isDraggingItems && !_isDraggingNote && !_isResizingItem && !_isDraggingRange && !_isRotatingItem && !_isMarqueeSelecting && !_isErasing && _activeStroke == null)
            return;

        Vector2 wPos = ScreenToWorldLocal(e.mousePosition);

        if (e.type == EventType.ScrollWheel)
        {
            float oldPpu = _ppu;
            _ppu = Mathf.Clamp(_ppu * (e.delta.y < 0 ? 1.12f : 0.89f), 8f, 72f);
            _panOffset = e.mousePosition - (e.mousePosition - _panOffset) * (_ppu / oldPpu);
            e.Use(); Repaint(); return;
        }

        if (e.type == EventType.MouseDown && (e.button == 2 || (e.button == 0 && e.alt)))
        {
            _isPanning = true; e.Use(); return;
        }
        if (_isPanning && e.type == EventType.MouseDrag) { _panOffset += e.delta; e.Use(); Repaint(); return; }
        if (_isPanning && e.type == EventType.MouseUp) { _isPanning = false; e.Use(); return; }

        if (e.type == EventType.MouseDown && e.button == 0)
        {
            GUI.FocusControl(null);

            if (_tool == ToolMode.Eraser)
            {
                PushUndo(); _isErasing = true; EraseAtScreen(e.mousePosition); e.Use(); Repaint(); return;
            }
            if (_tool == ToolMode.Stamp)
            {
                var spec = _catalog.FirstOrDefault(s => s.Label == _activeStampLabel);
                if (spec != null)
                {
                    PushUndo();
                    var it = AddItemFromSpec(spec, Snap(wPos.x), Snap(wPos.y));
                    _selectedIds.Clear(); _selectedIds.Add(it.Id); _selectedNoteId = null;
                }
                e.Use(); Repaint(); return;
            }
            if (_tool == ToolMode.Rotate)
            {
                var hit = HitTest(wPos);
                if (hit != null) { _selectedIds.Clear(); _selectedIds.Add(hit.Id); _selectedNoteId = null; }
                var target = _selectedIds.Count > 0 ? _doc.Items.FirstOrDefault(i => i.Id == _selectedIds[0]) : null;
                if (target != null)
                {
                    PushUndo();
                    _isRotatingItem = true;
                    _rotatePivotScreen = WorldToScreenLocal(GetCenterWorld(target));
                    Vector2 d = e.mousePosition - _rotatePivotScreen;
                    _rotateStartMouseAngle = Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg;
                    _rotateStartItemAngle = target.Rot;
                }
                e.Use(); Repaint(); return;
            }
            if (_tool == ToolMode.Pen || _tool == ToolMode.Arrow)
            {
                PushUndo();
                _activeStroke = new StrokeAnnotation { IsArrow = _tool == ToolMode.Arrow, StrokeColor = _inkColor };
                _activeStroke.Points.Add(wPos);
                if (_tool == ToolMode.Arrow) _activeStroke.Points.Add(wPos);
                e.Use(); return;
            }
            if (_tool == ToolMode.Note)
            {
                PushUndo();
                var note = new TextAnnotation { Id = Guid.NewGuid().ToString("N").Substring(0, 7), X = Snap(wPos.x), Y = Snap(wPos.y), Text = _pendingNoteText, TextColor = _inkColor };
                _doc.Notes.Add(note);
                _selectedNoteId = note.Id; _selectedIds.Clear();
                _tool = ToolMode.Select;
                e.Use(); Repaint(); return;
            }

            // Select mode handles
            if (_selectedIds.Count == 1)
            {
                var sel = _doc.Items.FirstOrDefault(i => i.Id == _selectedIds[0]);
                if (sel != null)
                {
                    var rh = GetRangeHandleWorld(sel);
                    if (rh.Valid && Vector2.Distance(e.mousePosition, WorldToScreenLocal(rh.WorldPos)) <= 12f)
                    {
                        PushUndo(); _isDraggingRange = true; _activeRangeHandle = rh; e.Use(); return;
                    }
                    if (sel.Resize && sel.Shape != "laser")
                    {
                        Vector2 hs = WorldToScreenLocal(GetResizeHandleWorld(sel));
                        if (Vector2.Distance(e.mousePosition, hs) <= 12f)
                        {
                            PushUndo(); _isResizingItem = true; _dragStartMouse = wPos; _resizeStartSize = new Vector2(sel.W, sel.H); e.Use(); return;
                        }
                    }
                }
            }

            var hitN = HitTestNote(e.mousePosition);
            if (hitN != null)
            {
                PushUndo(); _selectedNoteId = hitN.Id; _selectedIds.Clear();
                _isDraggingNote = true; _dragStartMouse = wPos; _dragNoteStartPos = new Vector2(hitN.X, hitN.Y);
                e.Use(); Repaint(); return;
            }

            var hitObj = HitTest(wPos);
            if (hitObj != null)
            {
                _selectedNoteId = null;
                if (e.shift)
                {
                    if (_selectedIds.Contains(hitObj.Id)) _selectedIds.Remove(hitObj.Id);
                    else _selectedIds.Add(hitObj.Id);
                }
                else if (!_selectedIds.Contains(hitObj.Id))
                {
                    _selectedIds.Clear(); _selectedIds.Add(hitObj.Id);
                }
                PushUndo();
                _isDraggingItems = true; _dragStartMouse = wPos;
                _dragStartPositions.Clear();
                foreach (var id in _selectedIds)
                {
                    var it = _doc.Items.FirstOrDefault(x => x.Id == id);
                    if (it != null) _dragStartPositions[id] = new Vector2(it.X, it.Y);
                }
            }
            else
            {
                _selectedNoteId = null;
                if (!e.shift) _selectedIds.Clear();
                _isMarqueeSelecting = true; _dragStartMouse = e.mousePosition; _marqueeEndMouse = e.mousePosition;
            }
            e.Use(); Repaint();
        }
        else if (e.type == EventType.MouseDrag && e.button == 0)
        {
            if (_isErasing) { EraseAtScreen(e.mousePosition); e.Use(); Repaint(); return; }

            if (_isDraggingRange && _selectedIds.Count == 1)
            {
                var it = _doc.Items.FirstOrDefault(i => i.Id == _selectedIds[0]);
                if (it != null)
                {
                    Vector2 c = GetCenterWorld(it);
                    Vector2 dw = wPos - c;
                    if (_activeRangeHandle.Radial)
                        it.SetProps = SetSetVal(it.SetProps, _activeRangeHandle.Key, Mathf.Max(_activeRangeHandle.Min, SnapCustom(dw.magnitude, 0.5f)).ToString("0.##", CultureInfo.InvariantCulture));
                    else if (_activeRangeHandle.IsLaser)
                    {
                        Vector2 loc = RotVec(dw.x, dw.y, -it.Rot);
                        float len = Mathf.Max(_activeRangeHandle.Min, SnapCustom(loc.x * 2f, 0.5f));
                        it.W = len; it.SetProps = SetSetVal(it.SetProps, "Length", len.ToString("0.##", CultureInfo.InvariantCulture));
                    }
                    else if (_activeRangeHandle.IsFireJet)
                    {
                        Vector2 loc = RotVec(dw.x, dw.y, -it.Rot);
                        float fh = Mathf.Max(_activeRangeHandle.Min, SnapCustom(loc.y * 2f, 0.5f));
                        it.H = fh; it.SetProps = SetSetVal(it.SetProps, "Height", fh.ToString("0.##", CultureInfo.InvariantCulture));
                    }
                    else if (_activeRangeHandle.IsTravel)
                    {
                        Vector2 loc = RotVec(dw.x, dw.y, -it.Rot);
                        if (e.shift) { if (Mathf.Abs(loc.x) >= Mathf.Abs(loc.y)) loc.y = 0f; else loc.x = 0f; }
                        it.SetProps = SetSetVal(it.SetProps, "Travel", string.Format(CultureInfo.InvariantCulture, "({0:0.##},{1:0.##},0)", SnapCustom(loc.x, 0.5f), SnapCustom(loc.y, 0.5f)));
                    }
                    else
                    {
                        Vector2 loc = RotVec(dw.x, dw.y, -it.Rot);
                        float proj = Vector2.Dot(loc, _activeRangeHandle.Axis) - _activeRangeHandle.BaseOffset;
                        float val = Mathf.Max(_activeRangeHandle.Min, SnapCustom(proj, 0.5f));
                        it.SetProps = SetSetVal(it.SetProps, _activeRangeHandle.Key, val.ToString("0.##", CultureInfo.InvariantCulture));
                    }
                    e.Use(); Repaint();
                }
            }
            else if (_isRotatingItem && _selectedIds.Count > 0)
            {
                var sel = _doc.Items.FirstOrDefault(i => i.Id == _selectedIds[0]);
                if (sel != null)
                {
                    Vector2 d = e.mousePosition - _rotatePivotScreen;
                    float curAng = Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg;
                    float raw = _rotateStartItemAngle + (curAng - _rotateStartMouseAngle);
                    float step = e.control ? 1f : (e.shift ? 45f : 15f);
                    sel.Rot = NormAngle(Mathf.Round(raw / step) * step);
                    SyncItemRotationSet(sel);
                    e.Use(); Repaint();
                }
            }
            else if (_activeStroke != null)
            {
                if (_activeStroke.IsArrow) _activeStroke.Points[1] = wPos;
                else _activeStroke.Points.Add(wPos);
                e.Use(); Repaint();
            }
            else if (_isResizingItem && _selectedIds.Count == 1)
            {
                var sel = _doc.Items.FirstOrDefault(i => i.Id == _selectedIds[0]);
                if (sel != null)
                {
                    Vector2 worldDelta = wPos - _dragStartMouse;
                    Vector2 localDelta = RotVec(worldDelta.x, worldDelta.y, -sel.Rot);
                    float rawDw = localDelta.x, rawDh = -localDelta.y;
                    float step = (sel.MinH < 0.5f || sel.MinW < 0.5f) ? 0.25f : _snapStep;
                    if (sel.UniformResize)
                    {
                        float d = Mathf.Abs(rawDw) >= Mathf.Abs(rawDh) ? rawDw : rawDh;
                        float side = Mathf.Max(sel.MinW, sel.MinH, SnapCustom(_resizeStartSize.x + d, step));
                        sel.W = side; sel.H = side;
                    }
                    else
                    {
                        sel.W = Mathf.Max(sel.MinW, SnapCustom(_resizeStartSize.x + rawDw, step));
                        sel.H = Mathf.Max(sel.MinH, SnapCustom(_resizeStartSize.y + rawDh, step));
                    }
                    if (sel.Shape == "firejet") sel.SetProps = SetSetVal(sel.SetProps, "Height", sel.H.ToString("0.##", CultureInfo.InvariantCulture));
                    e.Use(); Repaint();
                }
            }
            else if (_isDraggingNote && !string.IsNullOrEmpty(_selectedNoteId))
            {
                var n = _doc.Notes.FirstOrDefault(x => x.Id == _selectedNoteId);
                if (n != null)
                {
                    Vector2 d = wPos - _dragStartMouse;
                    n.X = SnapCustom(_dragNoteStartPos.x + d.x, 0.5f);
                    n.Y = SnapCustom(_dragNoteStartPos.y + d.y, 0.5f);
                    e.Use(); Repaint();
                }
            }
            else if (_isDraggingItems)
            {
                Vector2 d = wPos - _dragStartMouse;
                if (e.shift) { if (Mathf.Abs(d.x) >= Mathf.Abs(d.y)) d.y = 0f; else d.x = 0f; }
                foreach (var kv in _dragStartPositions)
                {
                    var it = _doc.Items.FirstOrDefault(x => x.Id == kv.Key);
                    if (it != null) { it.X = Snap(kv.Value.x + d.x); it.Y = Snap(kv.Value.y + d.y); }
                }
                e.Use(); Repaint();
            }
            else if (_isMarqueeSelecting)
            {
                _marqueeEndMouse = e.mousePosition; e.Use(); Repaint();
            }
        }
        else if (e.type == EventType.MouseUp && e.button == 0)
        {
            if (_activeStroke != null)
            {
                if (_activeStroke.Points.Count >= 2) _doc.Strokes.Add(_activeStroke);
                _activeStroke = null;
            }
            if (_isMarqueeSelecting)
            {
                Rect m = GetScreenRect(_dragStartMouse, _marqueeEndMouse);
                Vector2 w1 = ScreenToWorldLocal(new Vector2(m.xMin, m.yMax));
                Vector2 w2 = ScreenToWorldLocal(new Vector2(m.xMax, m.yMin));
                Rect mw = Rect.MinMaxRect(w1.x, w1.y, w2.x, w2.y);
                foreach (var it in _doc.Items)
                {
                    if (_lockOverlays && it.IsOverlay) continue;
                    if (GetBounds(it).Overlaps(mw) && !_selectedIds.Contains(it.Id)) _selectedIds.Add(it.Id);
                }
                _isMarqueeSelecting = false;
            }
            _isDraggingItems = false; _isDraggingNote = false; _isResizingItem = false;
            _isDraggingRange = false; _isRotatingItem = false; _isErasing = false;
            e.Use(); Repaint();
        }
    }

    private void HandleShortcuts()
    {
        Event e = Event.current;
        if (e.type != EventType.KeyDown || EditorGUIUtility.editingTextField) return;
        if ((e.control || e.command) && e.keyCode == KeyCode.Z) { PerformUndo(); e.Use(); return; }
        if ((e.control || e.command) && e.keyCode == KeyCode.D) { DuplicateSelected(); e.Use(); return; }
        if (e.control || e.command) return;

        switch (e.keyCode)
        {
            case KeyCode.V: _tool = ToolMode.Select; e.Use(); Repaint(); break;
            case KeyCode.B: _tool = ToolMode.Stamp; e.Use(); Repaint(); break;
            case KeyCode.Q: _tool = ToolMode.Rotate; e.Use(); Repaint(); break;
            case KeyCode.P: _tool = ToolMode.Pen; e.Use(); Repaint(); break;
            case KeyCode.A: _tool = ToolMode.Arrow; e.Use(); Repaint(); break;
            case KeyCode.T: _tool = ToolMode.Note; e.Use(); Repaint(); break;
            case KeyCode.E: _tool = ToolMode.Eraser; e.Use(); Repaint(); break;
            case KeyCode.Delete:
            case KeyCode.Backspace:
                DeleteSelected(); e.Use(); break;
        }
    }

    /* ================================================================
       INSPECTOR PANEL (Matches HTML Inspector)
       ================================================================ */
    private void DrawInspector(Rect rect)
    {
        EditorGUI.DrawRect(rect, Hex("#0e0f16"));
        GUILayout.BeginArea(rect);
        _inspectorScroll = EditorGUILayout.BeginScrollView(_inspectorScroll);

        GUILayout.Space(6f);
        GUILayout.Label("LEVEL SETTINGS", EditorStyles.boldLabel);
        _doc.SceneTitle = EditorGUILayout.TextField("Scene Name", _doc.SceneTitle);
        _doc.ThreeStar = EditorGUILayout.FloatField("3-Star (s)", _doc.ThreeStar);
        _doc.TwoStar = EditorGUILayout.FloatField("2-Star (s)", _doc.TwoStar);
        _doc.OneStar = EditorGUILayout.FloatField("1-Star (s)", _doc.OneStar);
        _doc.KillY = EditorGUILayout.FloatField("Kill Y", _doc.KillY);
        _snapStep = EditorGUILayout.FloatField("Grid Snap (u)", _snapStep);

        GUILayout.Space(10f);
        GUILayout.Label($"SELECTED OBJECT ({_selectedIds.Count})", EditorStyles.boldLabel);

        if (!string.IsNullOrEmpty(_selectedNoteId))
        {
            var n = _doc.Notes.FirstOrDefault(x => x.Id == _selectedNoteId);
            if (n != null)
            {
                n.Text = EditorGUILayout.TextField("Note Text", n.Text);
                n.TextColor = EditorGUILayout.ColorField("Color", n.TextColor);
                n.X = EditorGUILayout.FloatField("Pos X", n.X);
                n.Y = EditorGUILayout.FloatField("Pos Y", n.Y);
                if (GUILayout.Button("Delete Note")) DeleteSelected();
            }
        }
        else if (_selectedIds.Count == 1)
        {
            var it = _doc.Items.FirstOrDefault(i => i.Id == _selectedIds[0]);
            if (it != null)
            {
                EditorGUI.BeginChangeCheck();
                it.Prefab = EditorGUILayout.TextField("Prefab", it.Prefab);
                it.Parent = EditorGUILayout.TextField("Parent", it.Parent);
                it.X = EditorGUILayout.FloatField("Grid X", it.X);
                it.Y = EditorGUILayout.FloatField("Grid Y", it.Y);

                if (it.Resize)
                {
                    if (it.UniformResize)
                    {
                        float s = Mathf.Max(it.MinW, EditorGUILayout.FloatField("Scale (1:1)", it.W));
                        it.W = s; it.H = s;
                    }
                    else
                    {
                        it.W = Mathf.Max(it.MinW, EditorGUILayout.FloatField($"Width (min {it.MinW})", it.W));
                        if (it.Shape != "laser")
                            it.H = Mathf.Max(it.MinH, EditorGUILayout.FloatField($"Height (min {it.MinH})", it.H));
                    }
                }

                float newRot = EditorGUILayout.FloatField("Rot Z (°)", it.Rot);
                if (!Mathf.Approximately(newRot, it.Rot)) { it.Rot = NormAngle(newRot); SyncItemRotationSet(it); }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("0°")) { it.Rot = 0f; SyncItemRotationSet(it); }
                    if (GUILayout.Button("45°")) { it.Rot = 45f; SyncItemRotationSet(it); }
                    if (GUILayout.Button("90°")) { it.Rot = 90f; SyncItemRotationSet(it); }
                    if (GUILayout.Button("180°")) { it.Rot = 180f; SyncItemRotationSet(it); }
                    if (GUILayout.Button("-90°")) { it.Rot = -90f; SyncItemRotationSet(it); }
                }

                // Specialized control boxes
                if (it.Shape == "stomp")
                {
                    GUILayout.Space(4f);
                    GUILayout.Label("Stomp Slam Direction", EditorStyles.miniBoldLabel);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("↓ Down")) { it.Rot = 0f; SyncItemRotationSet(it); }
                        if (GUILayout.Button("→ Right")) { it.Rot = 90f; SyncItemRotationSet(it); }
                        if (GUILayout.Button("↑ Up")) { it.Rot = 180f; SyncItemRotationSet(it); }
                        if (GUILayout.Button("← Left")) { it.Rot = -90f; SyncItemRotationSet(it); }
                    }
                }
                else if (it.Shape == "conveyor")
                {
                    GUILayout.Space(4f);
                    GUILayout.Label("Conveyor Direction", EditorStyles.miniBoldLabel);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("→ Right")) it.Rot = 0f;
                        if (GUILayout.Button("← Left")) it.Rot = 180f;
                        if (GUILayout.Button("↑ Up")) it.Rot = 90f;
                        if (GUILayout.Button("↓ Down")) it.Rot = -90f;
                    }
                }
                else if (it.Shape == "crackDash" || it.Shape == "crackPound")
                {
                    GUILayout.Space(4f);
                    GUILayout.Label(it.Shape == "crackDash" ? "Fire Dash ONLY" : "Earth Ground-Pound ONLY", EditorStyles.miniBoldLabel);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("1 Hit")) it.SetProps = SetSetVal(it.SetProps, "HitsToBreak", "1");
                        if (GUILayout.Button("2 Hits")) it.SetProps = SetSetVal(it.SetProps, "HitsToBreak", "2");
                        if (GUILayout.Button("3 Hits")) it.SetProps = SetSetVal(it.SetProps, "HitsToBreak", "3");
                    }
                    bool ch = GetSetBool(it.SetProps, "ChainReaction", true);
                    bool nCh = EditorGUILayout.Toggle("ChainReaction", ch);
                    if (nCh != ch) it.SetProps = SetSetVal(it.SetProps, "ChainReaction", nCh ? "true" : "false");
                }
                else if (it.Shape == "cameraZone")
                {
                    GUILayout.Space(4f);
                    GUILayout.Label("CameraZone (Unity Fields)", EditorStyles.miniBoldLabel);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Close (22)")) { it.SetProps = SetSetVal(it.SetProps, "ChangeDistance", "true"); it.SetProps = SetSetVal(it.SetProps, "CameraDistance", "22"); }
                        if (GUILayout.Button("Norm (32)")) { it.SetProps = SetSetVal(it.SetProps, "ChangeDistance", "true"); it.SetProps = SetSetVal(it.SetProps, "CameraDistance", "32"); }
                        if (GUILayout.Button("Wide (44)")) { it.SetProps = SetSetVal(it.SetProps, "ChangeDistance", "true"); it.SetProps = SetSetVal(it.SetProps, "CameraDistance", "44"); }
                    }
                    bool chD = GetSetBool(it.SetProps, "ChangeDistance", true);
                    bool nChD = EditorGUILayout.Toggle("ChangeDistance", chD);
                    if (nChD != chD) it.SetProps = SetSetVal(it.SetProps, "ChangeDistance", nChD ? "true" : "false");

                    float dist = GetSetNum(it.SetProps, "CameraDistance", 40f);
                    float nDist = EditorGUILayout.FloatField("CameraDistance", dist);
                    if (!Mathf.Approximately(nDist, dist)) it.SetProps = SetSetVal(it.SetProps, "CameraDistance", nDist.ToString("0.##", CultureInfo.InvariantCulture));

                    bool chO = GetSetBool(it.SetProps, "ChangeOffset", false);
                    bool nChO = EditorGUILayout.Toggle("ChangeOffset", chO);
                    if (nChO != chO) it.SetProps = SetSetVal(it.SetProps, "ChangeOffset", nChO ? "true" : "false");

                    Vector2 off = GetSetVec2(it.SetProps, "TargetOffset", new Vector2(0f, 1f));
                    float nOffY = EditorGUILayout.FloatField("TargetOffset Y", off.y);
                    if (!Mathf.Approximately(nOffY, off.y))
                    {
                        it.SetProps = SetSetVal(it.SetProps, "ChangeOffset", "true");
                        it.SetProps = SetSetVal(it.SetProps, "TargetOffset", string.Format(CultureInfo.InvariantCulture, "({0:0.##},{1:0.##},0)", off.x, nOffY));
                    }

                    float bl = GetSetNum(it.SetProps, "BlendTime", 0.8f);
                    float nBl = Mathf.Max(0.05f, EditorGUILayout.FloatField("BlendTime (s)", bl));
                    if (!Mathf.Approximately(nBl, bl)) it.SetProps = SetSetVal(it.SetProps, "BlendTime", nBl.ToString("0.##", CultureInfo.InvariantCulture));
                }

                it.MatOverride = EditorGUILayout.TextField("Material", it.MatOverride);
                GUILayout.Label("Set (Field=Val; ...)", EditorStyles.miniLabel);
                it.SetProps = EditorGUILayout.TextArea(it.SetProps, GUILayout.Height(46f));
                it.Notes = EditorGUILayout.TextField("Notes", it.Notes);

                if (EditorGUI.EndChangeCheck()) Repaint();
            }
        }
        else
        {
            GUILayout.Label("Select an object on the grid to edit it.", EditorStyles.wordWrappedMiniLabel);
        }

        GUILayout.Space(10f);
        GUILayout.Label("PEN, NOTES & ERASER", EditorStyles.boldLabel);
        _inkColor = EditorGUILayout.ColorField("Ink Color", _inkColor);
        _pendingNoteText = EditorGUILayout.TextField("Next Note", _pendingNoteText);
        if (GUILayout.Button("Clear All Strokes & Notes", EditorStyles.miniButton))
        {
            PushUndo(); _doc.Strokes.Clear(); _doc.Notes.Clear(); _selectedNoteId = null; Repaint();
        }

        GUILayout.Space(10f);
        GUILayout.Label("QUICK SECTION STAMPS", EditorStyles.boldLabel);
        if (GUILayout.Button("+ Gap + Spike Island (14u)", EditorStyles.miniButton)) StampChunk("gap");
        if (GUILayout.Button("+ 3-Step OneWay Climb", EditorStyles.miniButton)) StampChunk("oneway");
        if (GUILayout.Button("+ Wall-Jump Shaft (4u)", EditorStyles.miniButton)) StampChunk("shaft");
        if (GUILayout.Button("+ Checkpoint Safe Deck", EditorStyles.miniButton)) StampChunk("cp");

        EditorGUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private void DrawStatusBar(Rect rect, Rect canvasRect)
    {
        EditorGUI.DrawRect(rect, Hex("#101119"));
        Vector2 mw = ScreenToWorldLocal(Event.current.mousePosition - canvasRect.position);
        GUI.Label(new Rect(rect.x + 8f, rect.y + 2f, rect.width - 16f, 18f),
            $"Cursor: ({Snap(mw.x):0.##}, {Snap(mw.y):0.##}) | Items: {_doc.Items.Count} | Tool: {_tool.ToString().ToUpper()} | [Q] Rotate [E] Eraser [Cyan ◆] Drag Hazard Range",
            EditorStyles.miniLabel);
    }

    /* ================================================================
       HELPERS, EXPORT & SAVE/LOAD
       ================================================================ */
    private PlacedItem AddItemFromSpec(PrefabSpec spec, float x, float y, float ow = -1f, float oh = -1f)
    {
        var it = new PlacedItem
        {
            Id = Guid.NewGuid().ToString("N").Substring(0, 8),
            Label = spec.Label,
            Prefab = spec.Prefab,
            Parent = spec.Parent,
            X = x,
            Y = y,
            W = ow > 0f ? ow : spec.W,
            H = oh > 0f ? oh : spec.H,
            MinW = spec.MinW,
            MinH = spec.MinH,
            Rot = 0f,
            Anchor = spec.Anchor,
            Pivot = spec.Pivot,
            Shape = spec.Shape,
            Resize = spec.Resize,
            UniformResize = spec.UniformResize,
            Neon = spec.Neon,
            Cell = spec.Cell,
            WorldColor = spec.WorldColor,
            IsLedge = spec.IsLedge,
            IsOneWay = spec.IsOneWay,
            IsOverlay = spec.IsOverlay,
            ZoneTag = spec.ZoneTag,
            Color = spec.Color,
            SetProps = spec.DefaultSet
        };
        _doc.Items.Add(it);
        return it;
    }

    private void StampChunk(string type)
    {
        PushUndo();
        float maxX = _doc.Items.Count > 0 ? _doc.Items.Max(i => GetBounds(i).xMax) : 0f;
        float bx = Mathf.Ceil(maxX + 5f);
        var gnd = _catalog.First(s => s.Label == "Ground_20x1");
        if (type == "gap")
        {
            AddItemFromSpec(gnd, bx, 0f, 14f, 2f);
            var sp = _catalog.First(s => s.Label == "Spike");
            AddItemFromSpec(sp, bx + 6f, 0f); AddItemFromSpec(sp, bx + 7f, 0f);
        }
        else if (type == "oneway")
        {
            var ow = _catalog.First(s => s.Label == "OneWay");
            AddItemFromSpec(ow, bx, 2f, 4f, 0.5f); AddItemFromSpec(ow, bx + 5f, 4f, 4f, 0.5f); AddItemFromSpec(ow, bx + 10f, 6f, 4f, 0.5f);
        }
        else if (type == "shaft")
        {
            var wl = _catalog.First(s => s.Label == "Wall_1x12");
            var w1 = AddItemFromSpec(wl, bx, 12f, 2f, 12f); AddItemFromSpec(wl, bx + 6f, 12f, 2f, 12f);
            _selectedIds.Clear(); _selectedIds.Add(w1.Id);
        }
        else if (type == "cp")
        {
            AddItemFromSpec(gnd, bx, 0f, 10f, 2f);
            AddItemFromSpec(_catalog.First(s => s.Label == "CheckPoint_2.5v2.5"), bx + 4f, 0f);
        }
        Repaint();
    }

    private void RotateSelected(float deg)
    {
        if (_selectedIds.Count == 0) return;
        PushUndo();
        foreach (var id in _selectedIds)
        {
            var it = _doc.Items.FirstOrDefault(x => x.Id == id);
            if (it != null) { it.Rot = NormAngle(it.Rot + deg); SyncItemRotationSet(it); }
        }
        Repaint();
    }

    private void DuplicateSelected()
    {
        if (_selectedIds.Count == 0) return;
        PushUndo();
        var copies = new List<string>();
        foreach (var id in _selectedIds)
        {
            var src = _doc.Items.FirstOrDefault(x => x.Id == id);
            if (src == null) continue;
            var c = JsonUtility.FromJson<PlacedItem>(JsonUtility.ToJson(src));
            c.Id = Guid.NewGuid().ToString("N").Substring(0, 8);
            c.X += 2f;
            _doc.Items.Add(c);
            copies.Add(c.Id);
        }
        _selectedIds.Clear(); _selectedIds.AddRange(copies);
        Repaint();
    }

    private void DeleteSelected()
    {
        if (!string.IsNullOrEmpty(_selectedNoteId))
        {
            PushUndo(); _doc.Notes.RemoveAll(n => n.Id == _selectedNoteId); _selectedNoteId = null; Repaint(); return;
        }
        if (_selectedIds.Count == 0) return;
        PushUndo(); _doc.Items.RemoveAll(i => _selectedIds.Contains(i.Id)); _selectedIds.Clear(); Repaint();
    }

    private RangeHandleInfo GetRangeHandleWorld(PlacedItem it)
    {
        Vector2 c = GetCenterWorld(it);
        if (it.Shape == "stomp")
        {
            float drop = GetSetNum(it.SetProps, "Drop", 6f);
            return new RangeHandleInfo { Valid = true, WorldPos = c + RotVec(0f, -(it.H * 0.5f + drop), it.Rot), Key = "Drop", Axis = Vector2.down, BaseOffset = it.H * 0.5f, Min = 1f };
        }
        if (it.Shape == "leaper")
        {
            float h = GetSetNum(it.SetProps, "Height", 6f);
            return new RangeHandleInfo { Valid = true, WorldPos = c + RotVec(0f, h, it.Rot), Key = "Height", Axis = Vector2.up, BaseOffset = 0f, Min = 1f };
        }
        if (it.Shape == "cannon" || it.Shape == "shipCannon")
        {
            float rng = GetSetNum(it.SetProps, "Range", 16f);
            return new RangeHandleInfo { Valid = true, WorldPos = c + RotVec(rng, 0f, it.Rot), Key = "Range", Axis = Vector2.right, BaseOffset = 0f, Min = 2f };
        }
        if (it.Shape == "spinArm")
        {
            float len = GetSetNum(it.SetProps, "ArmLength", 2.5f);
            return new RangeHandleInfo { Valid = true, WorldPos = c + RotVec(len, 0f, it.Rot), Key = "ArmLength", Radial = true, Min = 1f };
        }
        if (it.Shape == "beam1" || it.Shape == "beam2" || it.Shape == "beam3")
        {
            float len = GetSetNum(it.SetProps, "Length", 2.5f);
            return new RangeHandleInfo { Valid = true, WorldPos = c + RotVec(len, 0f, it.Rot), Key = "Length", Radial = true, Min = 1.5f };
        }
        if (it.Shape == "laser")
            return new RangeHandleInfo { Valid = true, WorldPos = c + RotVec(it.W * 0.5f, 0f, it.Rot), Key = "Length", IsLaser = true, Min = it.MinW };
        if (it.Shape == "firejet")
            return new RangeHandleInfo { Valid = true, WorldPos = c + RotVec(0f, it.H * 0.5f, it.Rot), Key = "Height", IsFireJet = true, Min = it.MinH };
        if (it.Shape == "moving" || it.Shape == "saw")
        {
            Vector2 tr = GetSetVec2(it.SetProps, "Travel", Vector2.zero);
            return new RangeHandleInfo { Valid = true, WorldPos = c + RotVec(tr.x, tr.y, it.Rot), Key = "Travel", IsTravel = true };
        }
        return default;
    }

    private void EraseAtScreen(Vector2 m)
    {
        _doc.Strokes.RemoveAll(st =>
        {
            for (int i = 0; i < st.Points.Count - 1; i++)
                if (DistToSeg(m, WorldToScreenLocal(st.Points[i]), WorldToScreenLocal(st.Points[i + 1])) <= 16f) return true;
            return false;
        });
        var hitN = HitTestNote(m);
        if (hitN != null) { _doc.Notes.Remove(hitN); if (_selectedNoteId == hitN.Id) _selectedNoteId = null; }
    }

    private TextAnnotation HitTestNote(Vector2 m)
    {
        for (int i = _doc.Notes.Count - 1; i >= 0; i--)
        {
            var n = _doc.Notes[i];
            Vector2 p = WorldToScreenLocal(new Vector2(n.X, n.Y));
            if (m.x >= p.x - 6f && m.x <= p.x + 120f && m.y >= p.y - 22f && m.y <= p.y + 6f) return n;
        }
        return null;
    }

    private PlacedItem HitTest(Vector2 w)
    {
        for (int i = _doc.Items.Count - 1; i >= 0; i--)
            if (!_doc.Items[i].IsOverlay && PointInItem(w, _doc.Items[i])) return _doc.Items[i];
        if (!_lockOverlays)
            for (int i = _doc.Items.Count - 1; i >= 0; i--)
                if (_doc.Items[i].IsOverlay && PointInItem(w, _doc.Items[i])) return _doc.Items[i];
        return null;
    }

    private bool PointInItem(Vector2 w, PlacedItem it)
    {
        Rect b = GetBounds(it);
        if (Mathf.Abs(it.Rot) < 0.01f) return b.Contains(w);
        Vector2 c = GetCenterWorld(it);
        Vector2 loc = c + RotVec(w.x - c.x, w.y - c.y, -it.Rot);
        return b.Contains(loc);
    }

    private static Rect GetBounds(PlacedItem it)
    {
        if (it.Anchor == GridAnchor.TopLeft) return new Rect(it.X, it.Y - it.H, it.W, it.H);
        return new Rect(it.X, it.Y, it.W, it.H);
    }
    private static Vector2 GetCenterWorld(PlacedItem it) => GetBounds(it).center;
    private static Vector2 GetResizeHandleWorld(PlacedItem it) => GetCenterWorld(it) + RotVec(it.W * 0.5f, -it.H * 0.5f, it.Rot);

    private Vector2 WorldToScreenLocal(Vector2 w) => new Vector2(_panOffset.x + w.x * _ppu, _panOffset.y - w.y * _ppu);
    private Vector2 ScreenToWorldLocal(Vector2 s) => new Vector2((s.x - _panOffset.x) / _ppu, (_panOffset.y - s.y) / _ppu);
    private float Snap(float v) => SnapCustom(v, _snapStep);
    private static float SnapCustom(float v, float step) => step <= 0.001f ? v : Mathf.Round(v / step) * step;
    private static Vector2 RotVec(float vx, float vy, float deg) { float r = deg * Mathf.Deg2Rad; float c = Mathf.Cos(r), s = Mathf.Sin(r); return new Vector2(vx * c - vy * s, vx * s + vy * c); }
    private static float NormAngle(float deg) { float a = ((deg % 360f) + 360f) % 360f; return a > 180f ? a - 360f : a; }

    private static void SyncItemRotationSet(PlacedItem it)
    {
        if (it.Shape == "stomp")
        {
            Vector2 v = RotVec(0f, -1f, it.Rot);
            it.SetProps = SetSetVal(it.SetProps, "SlamDirection", string.Format(CultureInfo.InvariantCulture, "({0:0.##},{1:0.##},0)", v.x, v.y));
        }
    }

    private static float GetSetNum(string s, string key, float fb)
    {
        if (string.IsNullOrEmpty(s)) return fb;
        var m = Regex.Match(s, key + @"\s*=\s*(-?[\d.]+)", RegexOptions.IgnoreCase);
        return m.Success && float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fb;
    }
    private static bool GetSetBool(string s, string key, bool fb)
    {
        if (string.IsNullOrEmpty(s)) return fb;
        var m = Regex.Match(s, key + @"\s*=\s*([^;]+)", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value.Trim().Equals("true", StringComparison.OrdinalIgnoreCase) : fb;
    }
    private static Vector2 GetSetVec2(string s, string key, Vector2 fb)
    {
        if (string.IsNullOrEmpty(s)) return fb;
        var m = Regex.Match(s, key + @"\s*=\s*\(\s*(-?[\d.]+)\s*,\s*(-?[\d.]+)", RegexOptions.IgnoreCase);
        if (m.Success && float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float x) && float.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float y))
            return new Vector2(x, y);
        return fb;
    }
    private static string SetSetVal(string s, string key, string val)
    {
        string rx = "(" + key + @"\s*=\s*)([^;]+)";
        if (!string.IsNullOrEmpty(s) && Regex.IsMatch(s, rx, RegexOptions.IgnoreCase))
            return Regex.Replace(s, rx, "$1" + val, RegexOptions.IgnoreCase);
        return string.IsNullOrEmpty(s) ? $"{key}={val}" : $"{s}; {key}={val}";
    }

    private Color ResolveColor(bool worldColor, Color fallback)
    {
        if (!worldColor) return fallback;
        return _doc.Theme switch
        {
            WorldTheme.Tutorial => Hex("#a855f7"),
            WorldTheme.Fire => Hex("#ff8c1a"),
            WorldTheme.EarthA => Hex("#e5902c"),
            WorldTheme.EarthB => Hex("#47d138"),
            WorldTheme.Air => Hex("#ebebdc"),
            WorldTheme.Water => Hex("#52ccff"),
            _ => fallback
        };
    }

    private string ResolveWorldMaterial(PlacedItem it)
    {
        if (!string.IsNullOrEmpty(it.MatOverride)) return it.MatOverride;
        if (!it.WorldColor) return "";
        string w = _doc.Theme switch
        {
            WorldTheme.Tutorial => "Tutorial",
            WorldTheme.Fire => "Fire",
            WorldTheme.EarthA => "Earth_Brown",
            WorldTheme.EarthB => "Earth_Green",
            WorldTheme.Air => "Air",
            WorldTheme.Water => "Water",
            _ => "Tutorial"
        };
        if (it.IsLedge) return $"M_Ledge_{w}";
        if (it.IsOneWay) return $"M_OneWay_{w}";
        return $"M_Level_{w}";
    }

    private string BuildMarkdownTable()
    {
        var sb = new StringBuilder();
        sb.AppendLine("| Step | Prefab | Name | Parent | Pos | Rot | Size | Material | Set | Notes |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "| 1.0 | @existing | LevelCore | LevelCore | (0, 0, 0) |  |  |  | EnableStars=true; StartOnFirstInput=true; ThreeStarTime={0:0.##}; TwoStarTime={1:0.##}; OneStarTime={2:0.##}; KillY={3:0.##} | {4} |",
            _doc.ThreeStar, _doc.TwoStar, _doc.OneStar, _doc.KillY, _doc.SceneTitle));
        sb.AppendLine("| 1.0b | @existing | DebugOverlay | LevelCore | (0, 0, 0) |  |  |  | StartVisible=false | hide debug HUD |");

        for (int i = 0; i < _doc.Items.Count; i++)
        {
            var it = _doc.Items[i];
            bool isEx = it.Prefab.StartsWith("@existing:");
            string pCol = isEx ? "@existing" : it.Prefab;
            string nCol = isEx ? it.Prefab.Substring(10) : $"{pCol}_{i + 1}";

            Rect b = GetBounds(it);
            float ux = it.X, uy = it.Y;
            if (it.Pivot == UnityPivot.TopLeft) { ux = b.xMin; uy = b.yMax; }
            else if (it.Pivot == UnityPivot.BottomCenter) { ux = b.center.x; uy = b.yMin; }
            else { ux = b.center.x; uy = b.center.y; }

            string posCol = string.Format(CultureInfo.InvariantCulture, "({0:0.##}, {1:0.##}, 0)", ux, uy);
            string rotCol = Mathf.Abs(it.Rot) > 0.01f ? string.Format(CultureInfo.InvariantCulture, "(0, 0, {0:0.##})", it.Rot) : "";
            string sizeCol = "";
            if (it.Neon) sizeCol = string.Format(CultureInfo.InvariantCulture, "({0}, {1}, 2)", Mathf.RoundToInt(it.W / Mathf.Max(0.01f, it.Cell)), Mathf.RoundToInt(it.H / Mathf.Max(0.01f, it.Cell)));
            else if (it.Resize && it.Shape != "laser") sizeCol = string.Format(CultureInfo.InvariantCulture, "({0:0.##}, {1:0.##}, 2)", it.W, it.H);

            sb.AppendLine($"| 1.{i + 1} | {pCol} | {nCol} | {it.Parent} | {posCol} | {rotCol} | {sizeCol} | {ResolveWorldMaterial(it)} | {it.SetProps} | {it.Notes} |");
        }
        return sb.ToString();
    }

    private void SendToTableBuilder()
    {
        string table = BuildMarkdownTable();
        EditorGUIUtility.systemCopyBuffer = table;
        EditorApplication.ExecuteMenuItem("Elemento/Build Level From Table");
        var builderWin = Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(w => w.GetType().Name == "ElementoLevelTableBuilder");
        if (builderWin != null)
        {
            FieldInfo tf = builderWin.GetType().GetField("_text", BindingFlags.NonPublic | BindingFlags.Instance);
            if (tf != null) { tf.SetValue(builderWin, table); builderWin.Repaint(); ShowNotification(new GUIContent("Sent to Builder! Click 1. Check table.")); return; }
        }
        ShowNotification(new GUIContent("Table copied! Paste into Elemento > Build Level From Table."));
    }

    private void SaveJson()
    {
        string path = EditorUtility.SaveFilePanel("Save Level Sketch", Application.dataPath, _doc.SceneTitle + "_sketch", "json");
        if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, JsonUtility.ToJson(_doc, true));
    }

    private void LoadJson()
    {
        string path = EditorUtility.OpenFilePanel("Load Level Sketch", Application.dataPath, "json");
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            _doc = JsonUtility.FromJson<SketchDocument>(File.ReadAllText(path));
            _selectedIds.Clear(); _selectedNoteId = null; Repaint();
        }
    }

    private static float DistToSeg(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 0.0001f) return Vector2.Distance(p, a);
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
        return Vector2.Distance(p, a + ab * t);
    }

    private static Rect GetScreenRect(Vector2 a, Vector2 b) => Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));

    private static void DrawOutline(Rect r, Color c, float t)
    {
        EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, t), c);
        EditorGUI.DrawRect(new Rect(r.x, r.yMax - t, r.width, t), c);
        EditorGUI.DrawRect(new Rect(r.x, r.y, t, r.height), c);
        EditorGUI.DrawRect(new Rect(r.xMax - t, r.y, t, r.height), c);
    }
}
#endif
