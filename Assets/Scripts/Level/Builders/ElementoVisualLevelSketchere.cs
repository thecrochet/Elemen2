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

// EDITOR ONLY (v25-BETA). Menu: Elemento > Visual Level Sketcher
// 1:1 Unity Editor counterpart to ElementoLevelSketcher-v25-BETA.html:
// - StompBlock exclusively in Hazard (Earth)
// - DebugRespawn prefab (Flow, max 3/level, Slot 1-3 auto-syncs HotKey Digit8/Digit9/Digit0)
// - Diamonds have no Id field (always 3 per level)
// - Dec 15 physics (70/98/175 grav, 80 air accel, BouncePad 26/36.5, Orb_Earth 40, DashBoost/DashHold ExitSpeed 18)
// - Edge-aware BouncePad/Orb_Earth ruler (Stick Held + Released on diagonal pads)
// - DashBoost (trigger edge) & DashHold (center barrel) straight target lines + ballistic exit arcs
// - Context-aware Free Aim (G) detecting pads, dash zones, gravity pads, conveyors, gusts, pools & walls + Flip (F)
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

    private struct ArcResult
    {
        public List<Vector2> Pts;
        public Vector2 Peak;
    }

    private SketchDocument _doc = new SketchDocument();
    private List<PrefabSpec> _catalog;
    private readonly List<string> _selectedIds = new List<string>();
    private string _selectedNoteId = null;
    private string _activeStampLabel = "Ground_20x1";
    private ToolMode _tool = ToolMode.Select;
    private bool _showRuler = true;
    private bool _rulerFree = false;
    private int _rulerDir = 1; // +1 = Right, -1 = Left (toggle with F)
    private bool _showRanges = true;
    private bool _lockOverlays = false;
    private float _snapStep = 1.0f;

    private Vector2 _panOffset = new Vector2(110f, 460f);
    private float _ppu = 28f;
    private Vector2 _paletteScroll;
    private Vector2 _inspectorScroll;
    private string _searchFilter = "";
    private Vector2 _lastMouseWorld = Vector2.zero;
    private bool _overCanvas = false;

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

    private const float PaletteWidth = 268f;
    private const float InspectorWidth = 296f;
    private const float ToolbarHeight = 32f;
    private const float StatusBarHeight = 22f;

    private static readonly string[] DebugSlots = { "1", "2", "3" };
    private static readonly string[] DebugKeys = { "Digit8", "Digit9", "Digit0" };

    [MenuItem("Elemento/Visual Level Sketcher")]
    public static void Open()
    {
        var win = GetWindow<ElementoVisualLevelSketcher>("Level Sketcher v25");
        win.minSize = new Vector2(1120f, 640f);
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
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "Ground_20x1", Prefab = "Ground_20x1", Parent = "Environment", W = 20f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "grid", Resize = true, Neon = true, Cell = 1f, WorldColor = true, Color = Hex("#a855f7") },
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "Wall_1x12", Prefab = "Wall_1x12", Parent = "Environment", W = 1f, H = 12f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "grid", Resize = true, Neon = true, Cell = 1f, WorldColor = true, Color = Hex("#a855f7") },
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "Ceiling_20x1", Prefab = "Ceiling_20x1", Parent = "Environment", W = 20f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "grid", Resize = true, Neon = true, Cell = 1f, WorldColor = true, Color = Hex("#a855f7") },
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "Block", Prefab = "Block_1x1", Parent = "Environment", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "grid", Resize = true, Neon = true, Cell = 1f, WorldColor = true, Color = Hex("#a855f7") },
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "Ledge", Prefab = "Ledge_8x1", Parent = "Environment", W = 4f, H = 0.5f, MinW = 0.5f, MinH = 0.5f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "ledge", Resize = true, Neon = true, Cell = 0.5f, WorldColor = true, IsLedge = true, Color = Hex("#c084fc") },
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "OneWay", Prefab = "OneWayPlatform", Parent = "Environment", W = 4f, H = 0.5f, MinW = 0.5f, MinH = 0.5f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "oneway", Resize = true