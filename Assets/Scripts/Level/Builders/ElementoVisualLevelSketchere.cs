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
// Full 1:1 Unity Editor counterpart to ElementoLevelSketcher-v25-BETA.html:
// - Drag-and-drop straight from Left Palette onto Grid (with floating one-line description pill) + Click-to-Stamp
// - Collapsible colored sidebar categories, search bar with clear button, resizable splitters
// - All 69 gameplay prefabs (StompBlock ONLY in Hazard (Earth), DebugRespawn max 3 w/ Slot 1-3 & HotKey Digit8/9/0,
//   Diamond without Id, Spike_1x1/2x2, Cache_Block, Slope_45_Climb, ElevatorPlatform, LaserBeam_Moving, UpdraftFan,
//   LevelCameraBounds + Auto Cam Bounds, TimeOrb / TimeOrb_Big / TimeOrb_Malus with embedded PNG icons)
// - Drag-to-Tile yellow handle: 1D rows on Spike_1x1 / Spike_2x2, 2D grids on Cache_Block / Crack_Dash / Crack_Pound
// - Exact Dec 15 physics (70/98/175 grav, 80 air accel, BouncePad 26/36.5, Orb_Earth 40, DashBoost/DashHold ExitSpeed 18)
// - Edge-aware BouncePad/Orb_Earth ruler, DashBoost (edge) & DashHold (center barrel) target lines + ballistic exit arcs
// - Context-aware Free Aim (G) detecting pads, dash zones, gravity pads, climb slopes, conveyors, gusts, updrafts, pools & walls
// - Live bottom Validator bar + drawer, Save/Save As/Load JSON, 1-click Save .md to Inbox & Send to Builder
public class ElementoVisualLevelSketcher : EditorWindow
{
    private enum ToolMode { Select, Hand, Stamp, Rotate, Pen, Arrow, Note, Eraser }
    private enum GridAnchor { TopLeft, BottomLeft }
    private enum UnityPivot { TopLeft, BottomCenter, Center, LeftCenter, TopCenter }

    private enum WorldTheme
    {
        Tutorial,
        Fire,
        Earth,
        Air,
        Water
    }

    [Serializable]
    private class PrefabSpec
    {
        public string Cat;
        public string Label;
        public string DisplayName = "";
        public string Desc = "";
        public string ShortName = "";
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
        public bool ResizeWOnly;
        public bool UniformResize;
        public bool ShowDims;
        public bool TileOnResize;
        public string TileMode = "2d"; // "1d" | "2d"
        public bool Neon;
        public float Cell = 1f;
        public bool WorldColor;
        public bool IsLedge;
        public bool IsOneWay;
        public bool IsOverlay;
        public bool ExportNoRot;
        public string ZoneTag = "";
        public string DefaultSet = "";
        public Color Color;
    }

    [Serializable]
    private class PlacedItem
    {
        public string Id;
        public string Label;
        public string DisplayName = "";
        public string ShortName = "";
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
        public bool ResizeWOnly;
        public bool UniformResize;
        public bool ShowDims;
        public bool TileOnResize;
        public string TileMode = "2d";
        public bool Neon;
        public float Cell;
        public bool WorldColor;
        public bool IsLedge;
        public bool IsOneWay;
        public bool IsOverlay;
        public bool ExportNoRot;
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
        public bool AutoCamBounds = true;
        public float CamBufX = 0f;
        public float CamBufY = 2f;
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
        public bool IsDrift;
        public bool IsKillRadius;
        public bool IsLaserTravel;
    }

    private struct ArcResult
    {
        public List<Vector2> Pts;
        public Vector2 Peak;
    }

    private struct ValIssue
    {
        public bool IsError;
        public string Msg;
        public List<string> Ids;
    }

    private SketchDocument _doc = new SketchDocument();
    private List<PrefabSpec> _catalog;
    private readonly List<string> _selectedIds = new List<string>();
    private string _selectedNoteId = null;
    private string _activeStampLabel = "Ground_20x1";
    private ToolMode _tool = ToolMode.Select;
    private bool _showRuler = true;
    private bool _rulerFree = false;
    private string _rulerMode = "right"; // "right" | "left" | "up" | "down"
    private bool _showRanges = true;
    private bool _lockOverlays = false;
    private bool _lockCamBounds = false;
    private bool _valDrawerOpen = false;
    private float _snapStep = 1.0f;

    private float _paletteWidth = 274f;
    private float _inspectorWidth = 304f;
    private int _draggingSplitter = 0; // 0=none, 1=left, 2=right

    private Vector2 _panOffset = new Vector2(110f, 460f);
    private float _ppu = 28f;
    private Vector2 _paletteScroll;
    private Vector2 _inspectorScroll;
    private Vector2 _valScroll;
    private string _searchFilter = "";
    private Vector2 _lastMouseWorld = Vector2.zero;
    private Vector2 _lastMouseWindow = Vector2.zero;
    private bool _overCanvas = false;
    private string _currentJsonPath = "";

    private readonly HashSet<string> _collapsedCats = new HashSet<string>();

    // Drag-from-palette state
    private PrefabSpec _draggingSpec = null;
    private Vector2 _paletteDownPos;
    private bool _paletteDragMoved;

    // Canvas interaction state
    private bool _isPanning;
    private bool _isDraggingItems;
    private bool _isDraggingNote;
    private bool _isResizingItem;
    private bool _isTilingItem;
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
    private readonly List<PlacedItem> _tilePreview = new List<PlacedItem>();
    private int _tileCols = 1, _tileRows = 1;
    private StrokeAnnotation _activeStroke;
    private Color _inkColor = new Color(1f, 0.88f, 0.28f, 1f);
    private string _pendingNoteText = "Dash here";

    private readonly List<string> _undoStack = new List<string>();
    private readonly List<string> _redoStack = new List<string>();
    private readonly List<ValIssue> _valIssues = new List<ValIssue>();
    private int _valErrCount = 0, _valWarnCount = 0;

    private const float SplitterWidth = 6f;
    private const float ToolbarHeight = 32f;
    private const float StatusBarHeight = 24f;
    private const float ValDrawerHeight = 148f;
    private const string BuilderInboxKey = "Elemento.LevelTable.Inbox";
    private const string DefaultBuilderInbox = "Assets/LevelTables";

    private static readonly string[] DebugSlots = { "1", "2", "3" };
    private static readonly string[] DebugKeys = { "Digit8", "Digit9", "Digit0" };

    private static readonly string[] CategoryOrder = {
        "Terrain (World Color)",
        "Parkour (Yellow)",
        "Hazard (General)",
        "Hazard (Fire)",
        "Hazard (Earth)",
        "Hazard (Air)",
        "Hazard (Water)",
        "Fire (Orange / Yellow)",
        "Earth (Green)",
        "Air (White / Grey / Yel)",
        "Water (White / Blue)",
        "Flow & Camera"
    };

    private Texture2D _texTimeOrb, _texTimeOrbBig, _texTimeOrbMalus;
    private const string B64_TIME_ORB = "iVBORw0KGgoAAAANSUhEUgAAAGAAAABgCAYAAADimHc4AABaR0lEQVR42s39Z7jl2VEeir9Va61f2Onk0zlOp+mePJoZaSTNjMIoiyAhEIhogzAIIwuZa4LNNcYYk0w09sXGFkZgkoxAEiAJhVGY0JPzdJjO+cQdf2GtVfX/sM8ZDQJMMPzv3c+zn97nQ+99TlWtqlq1631fwj/cg++8EzwYgLpdsPcgAIgRNO3BQUBxGhQjqOknWBQURUlESVpKIi0SUVJVykVJdPw6y5QAQHT8fn/uAwlalqREpEykAFAaFmZS5oHygJSZ1DApE7RvusoMTboQy9BlBzEGCgDOQZMEmufQhx9GBCD/EEaif4j3fMc7wCdOgP8yw1eT4BhB3k9wZ83oIQpLEyTSpCwKiyrFVDhTkKiSRGVJlVLNSHXdGaAkGTujrsfGNkwCADVXwhUpjY0tJUFNxcJE+oJDhgNlInWWhQk6dF0xBmqWobmFXDZQY6Drjpibg9xzDyIwdtD/Jx3wjnfAfLnhN0VQr4KJ0yDvwc0wwV8yeotiFM5FKWbCNohRBTknLJJyFGXrlFWVxDq2oiyibBWkzpGqvvD7E3mNgYSINDAJBy/MJMGTGCYhqtTXJGxIaiYxFYs1LKVhebEzhpaFeUWTLuTLHTExAdm9G/J7vwf5+3LE35cD6M47YRYWwHUN8n6cWtYjft3wPgiHRpNFlLIo7JNoElGWqGxdYtYNHqM1xqgxdvzaqnJkMcZYJhGjbJlVWc3YARRJiaAiMQqRcCQRE2OMHJlJJIbITBKjj9FwNJ6k5kqMZ3GGYlWxVIbFGBY7Gspf5ojFBPIPkZbo7zvq/3eGj1E4jcIuEROCmHWjGyuG2VoKYo2xJho1RGyZjSFRw8yGWA3AloitsWStdZZofDrGWUlirIOPqkFVggpF4RihHERiZOGoJkYRDhJDFOEQjY82cKzrSqzlGCxHV5tYrjmCmdQZkqHrStKF9FLEF6elQ4cQf+/3EP/fcsBfiPrZGlwEcD0BzusJ82LDJyEam4gJVoyNiWEjltlaYmuZxcKzo4StIXFEbF8wNsipIceGnAGccy4rizIvat9wzhod14hIhLLVaox8lFIl1hD1AvUxqseaU6AUoOq9xgCIF+GgEoNICBI5WMMxhDpGx8GULLUz8UsnoivOQdJVyHqxbjYh/6e14e/qALr5Ztgvj/pRG6bpJ9hH5RCFfdYwaRQ2LtoQxBibWDbWEkWXkHEgdnDiDCVOlRJjKGGDhMikznBuXZJby1kUydX73KZJc3FxMfm6d7z9+le/+o69/V4fICDLcjp77uLyL/7iL30+S5sjJR1BMTLWFaqxCD4UdfAVIpWCUMeotUStAfER439Vo6+VvZMQJPoQAsfoONS1ieupKXUc109DJ0W8+KLa8HdNSfbv0l7efDPMuvHrGjwVwIM2TLOe4CoI11nDJCGalgmGk2h9SKxNjCMSl6RwIjaFpcTAJcyUEiNzzuYuSVrO2rZE7QRfTfpqNFlXsdNutzudqQ2tNLWNLZs2tffuu3pu65ZOstoo4VwGJkHe3Dtz7bU3dOpqNOwPh726qgbLy4tdCdK3SdJtZHmPrenGEPvB+0Hp/YhUCiNaSQx1FFc51DU4rZmsVxN8Go0xVMdYcajSPEo5olwn4rDdpehAsz3ERUC6XfDBg6BnnkEE/nYpif5PjD9bgwcdGO/BWd0xdSYmxgZbG6z1Ytk6SyyOyDhHJmFDKVtKiWxm2WTE3HSJa2dJOhUkTJXFaNqQzE9MdDZu3rJtfs++qyeu2ndNvnPXlmRmegLN9gyajRREAAgafReDlVPozB4CsSMVRVlWqGrB0uUTOHNu2Z98/lh59OjT/bOnTq4sLy9drqpw0aXZQpbny3UVunVVdYOEIQIVQUIp5KsYtQJM7etYq0QfQx0SZ0L0JqynpfXT0OgjLjtIlkH+LnWB/jbF9umnYdbz/UQJs55yKi8mNJps62CNi9aYxIKjIzJOYRJjkDlDGZHNjOWGMbadZsmks27WV+WmEOqtmzZu2HL9DTfMX3vT7ZN79x1027ZtQdZIAPRQrhzDuRMP6uTMBqiMkGSbiZlQDk+gu7yE9tQ2tCb3YNg9otbmcEkD3eUrtGnXHTCNHYhBceniAo4fOyrHnnuif/j+L1w5+fzz56PS+SxvXBTFlbIoVkKMPYkyCj4WIr4U0ip4qYBYQ4yP0YfoOXhngy2GkjoTi6Qb1wv0uhPW6kL4e3PAuvGHw/Elaj3frxfaOmsY54I1XiyxdcTWWRdSo2nKBpl1NmflJlvTzvJ0htnMlUV/W+rs7n379+98+Z2vnX313V/l5mcJ3YXHkTcnMOqd1mK4gOCHBCh63R6gimYrR3PyAJxLUA5OoCxLuGQSzYmr0F18BASCQjHs92GdQXtiVl06iUZrMxqTu6joLyGYHTh834Py2U99ZPWJxx451+31TyYuP0XGXiqqclG9dH2UoWpV+KhljCiZpKrK4CV6nyXG94INrhzFL3fCenH+m56Ev4kD+OBB2LoGlSW4U8GsdzmVj8ZnDdOxwZZ1dGycS1KTiHKaGsqIbe4sN2FtO0/dTJZlm4rRcEerke657eWv2v2KO187fdvtr6A0ZVTdp7S79DQWLhwhZkKzPQEihiqgqgh1hSgCQkB7+iCcSzDqHwPIIEmnYNMtWLn8IJgNAIWIQBVIswxENE7NCvR7fd2446WY3vpyAibwzFNP4rOf+tjogS9+/vSZM6eey5sTp2L0F4qyXpQ69uooQ9I4qsWXMUgJxJrU1ireR29CqIuQOhOHtitZH3G9OP9NnWD+JsYfDsc9/Z8zfhZNhdy2bXQluyRLKGHmjA3nqbVN62zLWDPhUjfXara2G6IDoRzdctvLXnbb977/h/e8+c0vb+zZt52K5cO6fO7PaNA9RhJLMjYZx4UqVBTBe0gMYDZwSQZiQpbPIcaIYnQFSZIiSduwbgLD3jn4ugaBkKQ5mAkiAhEBwBAlQEG+vEzF6rOoR2d12/btuPUVb01uveXqOWsb258/9vRk8DFtNNtGEIlYFcTEpERsiMgiSg2CBSiAKUWVJJRWjLJRIY6AkqEhgFZXQXfdBTzzzF/dopq/rtUcjcAioKkapuyM005RR+uQ29QGxyZxhkJibJY7Z3Jnkqa1ts3WTjXzfFOeZrvLYnDjls3zL/u2d3/vge/8pz/Y2LixoWef/T1cOvVZin55PFwTgsQI1QjrHIxxMMZAJWA46AFEyLJUCYK8OU/Gphh2L6DZnkWSdcAmR6ivaL/XBQDKGymICcQGvq4RYwQTw1gDEIOZEepVGnaPUvfKw2qowqve/L7k4KFDGxYun9l8/uzppssyci5BkKiAVYYQiUDIIkYQEQEUiDzgU4+0ylA2GmiOyj/nhO/+bug99/zlTjB/kz5/veCuR75DbskGx+ycUkyNTXNmNNjYlrWuYxzPtFvNbdC43zDd+uav/Opb/vkP/sTMDTffSv0rn9Hl839GxoBEAVUAUKgIQvCI3sMlCZgB6xrantqOqbmDSNIWbbrqbprYdAulje2w+Q4FN2HzXcgmDiHJN2Jq883UmdhEjdYc5je/BAooQVAWfarKEfJmDuNSEAgxeCgIRAZ1NaJqtEAaLuruq2/Dq+9+Z97uNLecOvbsdH8w0FajpTHWQkoKZYKJcEpKliBCShRBPoFPU6RVjbJRobl2EoiAM2dAFy/+LRxw552wCwswL9xuJ2Aa9YQpfbTVeuSzcwJOrXOZIzSsTdrOccdZM9dpdXbVdXHdti2bX/6e7/3ug+945zcmjpd08cwfUDU8Raq0FpEEYx2MsWBDIGaEAG11NmPzgbdRe/ZWMukeWlhJ6LHHT/l7732i+vw9D/hhf2g3zTrqrSxQNVwlloouXFym//mbHxo9e+RCffFSBdiNZmrDdTS96VaantuF6Au0Jrapr1eJSRBDRIweqgomAjMDMqDh0lNEqPWGW7+aX/aK26cunj2+8eSpU6bV6kiIGiJJJGUlImhUsCWNkUAcYQJpnXo0fK5Vs0KnAEYM9R60a9df7gT633U8myJopQmblROm8mKqNLctExzIJkomMZYyR2iwTVrG2ok04fl2q71zNBxcf+ia/Tf/i3/1s9Obt7Zx5IFfUWMipVkGwECiR4wRCkKWZyAyaHZ26cTGWwg8gWce+zyOn1j1p04eKY8feaZ39uzpxd5guIAoo8GgH++++3Wb73rVXfNFWSkzI3GWTp86NfrAB379uHOJkqG8kadzmzZunrlq74HOzt17G3v2bEtvvu1uEA9QLD+pCxceRX/1IrU6E7A2RfA1iA2MMSAKMG4GLtuknQ130q/8wk+UH/3wHzyZ5ROPFMXoWFHXF4P3qxLjIPo4FNbC17GChlqD9SEtQlqOu6OJIcL6IG/LFsQvb0+/3AF08CDcervZqWDK9pRJymDrrGHaxjsllwhCamyaOUKDTNJOM+o4m2xsNlu7i2H3pjvuvPPm9/3ATzTbjahXTv8R1eUiqrICM8NYCyJG8CVGwz6mN1ytm/Z+LQVPePThw/j0Jz/We+Shh84uXL5wUch0nXNd47IuMw+hWhOzdntd6nZ7ZBmkSqSqmiaJzM3NaQRAhIQVjRDqtvdVRyV22u3Opv0H9m9/9d1vmbr9lXfzxKTg3LMfRpo5+PISVC28r0EAjEsQfYmyKLHtwNu1MfkS+q0P/Gz8rf/x348ouft98EeGRXU+er+iUfoFwsjELzlhEKxP6yLkiQll1o2tHuJiAmk2Ic88g/DikQV9eeo5f36cepoj2LINk9UdUya5dS5YICQJbGpslhFpw5mkbaydyFKzsdFo7amK/kve8c533fzt7/mBNBandOncH5NICYlAjGEcXQwwEfL2PkxuuA1XLp3CF+99Nnzusx9fPvLcsxfKKpxM0/wCuWRFfRwGCaWPWkHUK6lAAOMcjLWMF30rJioSvFdAQEoMqLWWE8smY8cNAibrqtgICdu2bt225WW3v3zuVa+9q7H36rswXLpH+0uPUDHqQiLGhXqt/U2zFO2ZW7U9/2r6zCd+F7/08z91pCzDF4KEI8PR6EL0shJEenUdRhK1YMjYCdH6tCpCnfVD1kdcv6itzY3C+vDOvDj1nDoFU5bg2Xp80Wr4CVOlDet8tCwxyRKXqJrUWtNIrGkbm0ykid3QbLb2hrq49R99+7e+5F3f8m1J0X1OVy99glQCYlTE4BFDgHUOaTaHma2v08b0y+m+e+/Hf/zFX770sY986LHF5e5jNmk8RcadqEK4WNdhqQ6xG4QGErUMoErUeoHxQeB9kPrFzxDVi7IXNT5Ca1XUXrmMEkd1HYchhJ5zbtkl+UK/P7j46KOPLB2+736OYTRx6MY38eSG6zBYPo1ieAmN5sTa3QFgY+HLcxTKRVx949fovr1bZg/f+/lGCBgxm1pjrIkgpFHALAovNUclAsTlklaMulXpi+vBa14DXW9N1x1AeQ4zGo37feNhMjNh6iAmYWvIBkfGOTYmZcO5Y9di4zou4bmJTmdPMezd8jVf+7Uv+ZZ3/3By/uhv6fLFewkwUMg4kqCIvob3wPZrvgkXL0f6lZ/7keKDH/jVI4uLyw/mrclnfNDTVeUv1UFWJdJA2ZSixkfhqMaIwkLBRMaSEjPADHrRk5mIDYQJqgbCVhQQgIMoBYBqH1AEjX1V9JqN5qr3ceWhw1+sH3voc43Z+d357r1Xg02mlj2p+vHdIQYQOUhYQm/xCdq+c7fu3Hfb3Bc++4k0SbJRFCkVqFVVFCocIdawwIuQB2LItEFGq1aFyREwIGB1FbSwME5D5sXR7/243x+1YDmkpkobNrPBESdOwakjzo2xTWNt2zgzM9mZ2FUMBze/6jV33fre/+vfZ6PVhzUUx4nYAKpgY2Cdg3UWs9vu1g077qYP/94H5ed/+sfPPvXU04+4vP1YED0xKqrLUbAalUdRTRWJo6hVYmLAWGHjmI1jY1JhkxlOcmNdTs7mbG3ObDOyJgWMA4yFhVU1zIYokgFAIoAAFEThVajyPhZRtZ/lzeWFK1eWP/+ZPw1LV5Y6d7z+3a41sUvLwUmSWCCECIUCYAz7F+C90KGb3qmtlp29/4v32LzZGnhfFyDUiBQDsaiqqpIwR60MKWqPUnNQVel6a3rttcDp0xCzHv2Dwbjw8tplq0rFOm+saHTGUWKszQ2jYZ1rOWunJlrNbVU1uu66a65+2Q/+619oUzyvqxc+QaoCVQUxI0lSEFvMbH2zZhPX0Af+y3/0H/z133iy9PqgTfMjw1F1LoosB/AIwpUQR8AQyFgyNgG5jFzadC7tuKwxmaT5dOKyORizISrPRaU5duk8kZllm0yzdZ00y5vWpblhk4LZMcgogUGGiFlJOYoighBEtY6hHrJNes6mq88886w/9swj0zfc8pp0btutOuyeomK4AGPc+G8iB0MjQEe47pav43K0OPPoww/GRnui5301EoUnlciCGMFiuFZYkmgzzb1H3ap0poIOCPAeWFiAmvWe/4XbrpkyVEfjuWHS9dTDJnMwuU1Mi9hNNJvpJqju37pl8+3/90/+543THdaFsx8m1YgYA2II8HUJVWDzvm9QL7P00z/2/vIjf/jhx9NG+9E6xBNVVV8O4L4oF6rOi7EEMg7WZmxck5NsIsvzOZtkW2ovO0rvd9cB+9W6g41W++r5DRsPbNq4cb9N0t3tztQ+dm43EW8v63rzsKw2gnk6SbKmS7KM2VmFsiqTQonYiAoLqYZI8DFqJepHjbw1PHPmbPXwA5+ZPHTdSxvbdx3C8sUn0Gg1xjVBFcYmCNUlYjZ62x1fby6eOzFz9Nln+lne6McYClV4VYkwLEQatRY1gTQErw3KddSsUFVfOgV0881wi4swszW424TN6wlTJLk1xjvAJk45SxhNMtxOs2zCOLup1ciudsx3/OC/+hfXX3vNXixd+CxBR+MhvSrGp8Agbx9QcTvoP/zUT68++cSTj2eNiadHo9HZSmhFQAUJfDRWCcYqcwK2uU3SdmKTqVFdbwhRtjSarS379uyZufrgwdburVvTTfNzZn5+Hs2JCSwWNaadgTWMoiiw2O3h0uXLOPn88erpI0eLkydPLS0tLZwH4VwrS64E75fqquppDCNIqAENJEEMiSVIZhntRp5tllDvnWg3b/qe971n28vveIMun/tTKoenx+MSCbA2AREws+0rtKwN/Yv3/dNzJ06e+5RAnyyH9Zky1iu+lh7UDyVoAQ31UFyd1UWos15o9BG7GWKzCTHNJpwIiCqY0sBwSIxnaxKJCSfkEmszQ+PUYw1PTbRbO4picNPb3vG1L/nKd3yXvXzid1GNrhCRATPBJQmcc9i4+23q2tfRj/7w9y0/+dRz9+fNzpODUXE2Kq2I8kjUemHDyiaFMQ1r86m82d4aIvZ7wY1X7z9w0xte97qrv+Obv2nDP/7GdzWvuv4mN7V1O89u3ozCprpUR1wZVRiCMQQjJjl81sTGrdvodbe9xL7+Na/JXvWK26e3775qW1XVW89fvDwXYmzmeYOJGYJxFAqpQkwAIwCIwYcqSd2oqsLw8AMPtA9e+5LJnfvv0rJ3jGIYIoQIIgIbg6ULD1OnM6c79r504jOf+BiSNFupvR+woAQkBqEIeAlexETSuHYKqtaXToFpt+HqGmzaMK04wXXWMMZ4lxpxapLUkObWuKZ1ppPn+UaCHty5Y9vt7//Bfzeh9VGtR8fJ2BSAjqeVUHTm79Csc4h+6sfeVzz44KMPNVoTT/WHw/NR0BWlMqoNYowldhkb18ny1gbj3J5hFW7evXvPLe9597df9Y5veFfr1be/1DRm5/XYSg/nVrq4sNKjS70BukWJQVmhkSSIKhiUNRZ7A1S+xvKwoFPdIVaroEm7jY07d/M7X393vmfXrvlRHbaev3RpUkQpTzN4USFVBUGUIACiEsVQ+9o5V8cYwuOP3Dt72+2vam7YcoOuLjxNvh6BmCEhoq6GMK6FPYe+gi5fen7ymaefHeTNxkrlwzDG4IkRVBABFmtEKpsJB6/BfKkWmMlJ2E4F4xMw1YlJ2BrW6KKzSUIuM0DDmbSdJGa60Wjsjn50y3d97z/fe+DgNVg8/YckUkNiRIwRMZTozL0E7blX0a/+8r8Of/LRP308b3UeHwyLc1FpNYJLUSswxhGbBtt0Km82t5S1P9ScmLjtnV/zNVf/0Pu+t3Fo/z4c6w712csrdKE3oBiFiA2u2bqRrp6bwJ6pNhk2NN9IaNdEm3bOdKiVZbRpskP75yaQOKeLgxEW+kNaHRYoVfXGA3vx5lfdlezZt3/++MnTGy5duZK1Wi2BUFDVqCABODIkgCnG4INzqe/3B/Ho0w/NvfI1X53H8qLW5WXK8hYkBhibgtCjtDmjB665w33xnj9Ni6JeAnQ1CkqN4oMgEoX4F05BVal3ENNuw9mJcedTZw2jLtiEndNoUmM1t5w02dlO3sg3l+Xw4CvvePWt3/ruH8h6lz6OanSeRDCeLEpEXUdMzh7UP/nYH8tv/PqvP5M1248MhuVpUV0JyoWqFWXj4FzD2HSm0WrvGtXhJS+59bZb3/++982/9TWvooWg+uilZRrWnrZNdfS6TTO0Z6KJot+lJx56EI8cPhw+8ZnPFp/+xMd7H//Tj69+4s/+bHT/A4f94w89VB95+imEsrQbW02a7LRpx+w05pq5nu8O6PRqnwYh6symLfjqV9/ZXOn1Nz937Fg7SZNAbHyMIShUVFkYEggkPnqfNfL60vmL8cKZZ+fvuvttabM9pXVxgUAGRApmg3p0iea3vRLGoHXf5+8ZZFlzydf1gJgq9RqUEJlMdDZKaTLl4LVuVTpdQu20B4/ieEczRuFUxQSISXOyrCaxbDPruGMYG9tTUwe+7hveMdFfOqwrlx8fNwZQOJcCTrHj0Dv03IUB/fqv/eoplzYeLYrqdBBaUaJC1UUYdiCXW5vONBqtXf2yuvXu177u4L/6vvfaUyOvnzl9iUBM840MWZoiDRXd/7nP4/MPHC6fevqZhXMXz1+p6tAllT6DBkQcwUoShQFNiLn9oT/6w9npyanprZu3Tr78pbdOfdUb30B3bJvHw5dXdWFY0uXBCNdtnNEf+eff5w7s33f1f/sf/6MhUV2WN6ksCijqQQymUo4VK/WLUXmh1W67z37mnvaNt9x5y1u+6utp1DsJ9V2EoBABgl/BcOkL+uavepf53Kc/vu/xx58+nmbpwqio+mxDiWgqMrX1tYYsShRREgEVAWxmGkhLM2E4iHE07vuto8Ral1nmJjvTaTaam8pyeM0b3vQVt7zpLW9Jzj37W4jRE/HaOJkV7elrNJ+8lX7pZ350cPz50w+RsUcLHxYEGIkknsYz54ZJ8pms0dw1LKuXfv3Xft01/+KffrdZrLyeXO5Rbi1u3DqnWxopPXTvF/HTv/ALy//rjz5y/OjRo0+OiuETmTXPJtY8nxg+w4bPM+SiIVxyhi+nzl52zl5MjTlfleX5i5cuXnnw0cdGn7v/Abe8vJLt3L6Vb9qxCUGAEyt9igq88vprdNe+A5P3HT7c8XVdOGtKCVIpiyBSVGgkkGiMkmUN8/zRJ+ZefsdrOtOzW7S//AyFEABSGOMw6p0n1hqt6Z3NL37ucwOXpQtV7fuqsaKIAKYAZQlOYrSZNrzR0KnUTGxG1ooZV2nDNly0YJcYY1Jibjjrms64qTxPd2aOb/mO97xv+4bZTMvhcTLGAgpYZ2GTKUxvfxs+88k/pN/+4K8/mzXaTxRleT4K96NyrWSMMuec5JNZ3tjtI277xm/65mu+/Zu/kS8OCj26PCADYNv0JBZOnaR//4u/VP3m7/7u8f7q6kOZs08w45iE8lxZlZdDXS57X3dDVfclxoF4P4reD3wIA6nrgfe+G2NccdYu54lb6K12Fx587NHBIw891Nw4N5/fun8PogInVga4MBjR/qt268Gd2yc+d/jwBCuGUIwitGJgvElHUUVFU2epu7rqiuHy5le8+htdd+FplMUVWJsixojRYBlJPql7r30LH773U25pYeUyMy+HGIsIeAUFX4doVKQWFhODBFOpmZxERnUyjn6IE0eJIZclhnNrTSvLsvkY6gPXXX/dS975Te/Oe5c+i7pceiH3F8MeWpN7tPCT9HM/+aOX+kX1kPdywousRnCpbMBsEuWk02q2tw3K6pav+oqvuOF7/vG3mcPnFnWxqGlrp4EbNkzhM5/+NP71T/zkpZMnTjyaJ8mjMfrjVVWe91W1FILvI4SRSCwiQkWqlcLXilirwqsED2itEj2iVhrCyPvYJ9JuI2usDIajwWe+eG9WVXXnxuuvI2MYtQgGo4JeemCvTk3PTHz+vvuz1NlVCTqMEmqFRhVEUiDGKHmjSSefP97YuXN+ftOGBmkcwjq7Nul1MFZpcsNN6K6s5A8/eN9qmjeuhBB6GqRWBK9qggQfjZBoDBJMU832zkTuoxiwNZJGZyVNrNWMrW2yMRPNZmNLqKvr3/Ut375/34GdtHzhcwQdGz/GCCDB5Pz19L9+70PVPZ/9/MNp3nyuKOvLkWioyoHIWRjTzBvtDVWM1x48dO2tP/r9709XfdTz/YK2TTSxd7KFD/zu7+M//9qvnSYJ91tDT42Gg7MSqsUYQh8aC4mxFEhFKrWq1CD1CAik5FUkKEsg0aiEAGgUjQGIXlQqH+oRM/VTZ7uHH31Ujj9/YuprXnOnnW039WxvREWI9PJrrlZ2ydQXDj8YGnm2GkIYKSSQIBCrEAmYCNFHs3j5/MavfOf7G6xd9eUiqRKMcSDUyPK2btx6vfncp/8klmW8oFGXo8QiinqoBMM2jNNQ0IYnNfMTWe7zpsltsKyJI9aM2eTOmEaWJDME3blly6ab/8n3/stZGT2uw+5JilFBxEgSg/mtt2gy+VL6tf/8S5f6g+GjdZAzUdBTMZUYx0qc2ySbJuN2tzpTL/3JH/nh2dbUjD5+eZkSw5hvt/Bbv/3b8l8/8OvPZ9YeruvySFkUF1WkK96PRGKhCJVo9EajR9TICiEJGiGqGlUhaoWEVCMQRUgjEaKqCIGiqPgoUmmUQbvZ7J86c5qee/7U/Ftfdad1zuH5lT5qERw8dIjPnjwxefL06V6WpN3ofQEVP/7yUQER5I3ULS8uzFx3w0s2bN25G4PlZwggqESwYYRqgA077qSTJ465Z59+6mKSJQsx+D4JKiHvvdfgVGItmZjglde7n7C+Jm6sccyWDdI0S1tlMZp72e2v2MD+OM4e+xyqooJIHH+zxQ7NmRvoC5/9Yz3x/LHzNskWY5ShKNVCRgFYwy53aWM+CA594zd949ZsfrM+fHGBMmvx8q1z+ti9X8B//43fPNlupPdXVfGcL8tLiHVXQjUExRGrLynG2kZ4EhGiqOvrl/ZFT6ytZZKImKABEmtRKUOsCqgfIvheCNXiYNA93W7kjx0+/MBTP/3LvxIsE2byBGe7Q2LD+l3f9q2tZrtzPRuz1di0pYadqiES9lF0FIMsjcrq7Cf+5MMFu+2UZPPq6xIiEaoMXy2R+NN45Z13trPUbTTGdEAmA5FjttZYMVGUGzqGY3FYQ6hIVA7RGWaxADsimzJRJ8vc5htuvr3lbAVjArF1YDZgUjQ7uxQ8g3s+9Sc9UT4XQlwd33Q5KCsrcWLSfKKs/Y5rrr12/9e88Q10brWPKIobN03r86fP0C/96n9dbCT2sWpUPu+r6koU3xeRkSIUUWKtQCARWTe6qhKRGEtkjYEzBs4SWSIxzMJj1EwExajsNVKMtaqWMcZCQhhKDMv9weBMp9F45H995CNH/vD3f19v3jitk3mK8ys92nfVbnzFm960eVhWe9I8nyY2mRIZIRIhqmvve2nWPPfgA/eeX7hyCUm+CcWwBwUQo0dZFDj99If1qt1bafPWbRt8XU06Y3MFOyK2xjjjnHCIwtJSYmmCogi7JGVjxDAbA2JriDMJcWJudm7jnn0HOPqRZnkDxjCCrzHod2FsG88+9RAef/Sxc0nevFjVYSACTwQVWEMmSRPnZgS0502vu7vDhjHynpgYl5dX6Wd+6ZdH/e7yE9D4fFWXixrrAcSPRH2FEPyaAVVViVnYGE2spTwx1CDSlmO0HKNFpK2E0bTgPDFIHIlRo0QUlZUjQgikUq07Qb1fGhXDMxON/Mk/+MhHrpw8e5YOzk/qSlnjSlnrN7/j7WbL1m27goQ5Y5ImjLERBiTsg2LEzIsLV5ZOfPKPP1SJBMqbE7DOIcaAqixgDGN+y37s2rV7LoYw45zNrSWHKDZGMSIpaz4GIjLQQpYpRREWUUYUSyTWJS6rfD21Y9ee6ZnZKQx6ZyAKiAhiDKirAKWcHj58X93rDc5BsaKiBcAhwgAEa41rjqp6w9UHDmx541134ER3qEEE12+cxif/7FP60KOPHs2T5LnRaHRZxQ9ijIWoVAjBk7AQRWUWtpasBeeOqZkYbRNh0iWYdoZmnaHZ1OkMW0yxkQ6RttRQI1EkzMLjtEQCHTtBEcooYeR9uSwSz/RWV579bx/8rYrX8GbHFrs0TJu464475ssqbEvSvKPKCbOyEIkqqjpIF8ZceuyRh1cnN92BiZntygQQCFmjCWsjAT3sv/raDmmcYWeaWEP8GOs4inISlUWUeD3/iygb69iwZWvZWmtyiX5i11V7W8Q1fNVdGzcLkiTB3Mad2pm/Dc8//3xfmZZiiAMBvBAJs7Jh41ySdIJgy92vfe3UYiScWenRzukJzTXis5+7ZzW17nhRFhcpxp7GWBBJDeDPGd+AnIE0YLXFBlNJwhs6zWx7lrqrrMF+Y/SAS82edp7taKbJJut4xkDbMNRgNimRGNVA604QkVpjKDXKoCyKhUaWHrvn858/9cnP34trNsxgWHsUPugbXnVX0pmc2gWiGWtMKiATAUTVUIe6cM71zp07u7q4uIK8sQEKWVtrsYixhlSXcNXe/UmaJdNM3DQQR6zGRDHWKa/DbjmXMeTTOmUTxYDFKsgRU24sd/YfujGDrMBXA/J1DWYD6ywa7U1YXVnAyeeP9BKX9SuJpYJDBKDimIxLQ4xT8/PzW2+/9Va+NCyVQNjezuljn/qMHj127HSW2POxrldjjIWI1IjBUz0utMYoGZADKDeWW5mhuWaebifVg6Nh96XNlO7esmn6jdu3zL1xup2/oS6Hr6h9eV0zT3alid1oSSaIYtMxp8z6pZMQ4Imk1iCVxNiLMVysyurEA1/8fLExd2hnqQ7KCrt3bMfeq/ZsKCs/x0mSE1lDZFWVI5QqY1x/aXFh5diR5zSf2E6Q8fLBeA8VGHXP6u49ezE7Oz/hfd0gZxIWY8QqiziWqJyLkhVVUidMQhwTNUTGJMY6CTGbnJzpbJxP+fyRT+mwP6Aka8DaBICgNbmTnnzuLBauXFkxNutrUdUqVsAGIBi2LqtjnNmxY/vM1g1zWLyyCgX0+YUV+sjHP95lkZN1VS6K6kg01KDoVTQSydr2GFkiyYyVpjN2tpGnW4vhcP/eq7YdevVrX73xxptvTmZmZkFEGI1GeObpp+Sez3x2+cEHHz2SJ/nTxiCpK3/ZQ9QYqIhUIhBiiEYKYn3NYoqqLFezNL/02JNPLV24fHnr1skpPHd5iXhuAne87Lb2gw8/NJenrhEqMqJKRklE1AswrCq/cOzIM+Xtr7wlHw0LBYHGi10O5fASJrem2LZ9Z+fMuQu5NVlSccXsLasGkvFCE1nVMQCaLNiIYRIxzHDeV425+Z2dDRs3Y7TwFPJmG6Iy9jIDkXIcP/JwPSrKxbydjYTUC4lAQerIWGuyoq6mrzlwoElEWB6VtGt2SmnlCs6cPbtgE3u5Go16GkIFwKtqYBkDrZmFjXLClnLHPJVl6ba6HN3w1re89pZ/9J3f1WhPbgIkqIRxZzQ5Rdi842p+7evfPPvRP/y9qf/2X//HpKh9UBOo+hi9UCTSCKCmCBXyESEJYnwNpRETLS4uLp6778GHN99w12s5iuDUsNL9h67hyYnJ6Xo0bMI4Cy8kpEKoQgxSEPPSiePHV1cuPpXHGJFmGUQiqjJiZekI0tZz2LZzdx7u+UyeZJljZg4msFVlQxnVZQRn2TgXiSgTq3FsjGWTWGebaZo0Gs1JJGkO68Zr42VZYHlxUbtXTuDM6RMFwfTEa6VCApi1PQuyUM5ckneuu+aQu1IFRBFsaWd09NhxXe12l4moC5ESJF6hgceXqDXQNVliTQloZWky70eDA1/51tff+t5/8a8ajXxKy8EAwUeKUSj4QHXtqez3UZWib3nbt5l/9r7vOeRMvDl1bisTTxrSzIDsl4oyC0MDgKARlUTfJZWLX3zwwWHLElppoqeXupiZncP83MxEkNBkooRYGABUSGIMlUvywfnzp/uwc9i4dR+SNAVAqKsa1lq0Z7cjSRrWWZsxG0eihkVZFaTrNWCNo4GtgoTVwJBjw9nK8nKWpY0mG0VddiGxhsQa0ICpmRnMbLsFS0vLsapLT9YI0RgszWAyMKaq62zD7GynM78Jxxa7mjurThSPP/NMqSEsIYShqNaqGkU0UlxbVDJKBmKJkWSpadd1ufnQNfuvf/d7/mnuy6AhBEqSFMYm4+s/M4gMjHUgYir6K3rH3e/AV3/1Ww+UxfCqvJFMEWkKiGM2PHYwVEWjqkaNMYQYR8ZQb2lpadhhIHUWiWFsmp7A5ORUK4q0mY1d38QTIhnfNKReWrgyimjAuhQSS6jWSFJGq50CWqDV7qTLi0smerFknVVj2Mi4CGeZ0rgaJ0piLZOwUZADUef1r3/9wVtve1mHiZDkG5G1tqHR3o6p+QOYmt2HUEc9sG9v48DVB6aLwZCYmcbRoUwEA6LMJC6fn2ghdxZViHhuYQUnT54eGjarPoRSNUQREV6vXABElAlkWZE449oSw7Y3vumN8zabQvTjqTYRj7cqidY22BTMDDYWhi0h1vrmt36Vm5ud2qUxTjm2OQDLOo5gIIKIVEhEWaPGWFtjRssrK6Ner4dWmqDwASDCxg3zeYiSMbPVtb+RCBp80KmpieRlt79ssir6UJojl+9Gku9B1twLTnZRNQzYsWOre+c3fMO++Y2zc7UvrWNjxjQLY2cyAKQAVEHGGIaIdTaZfNc3vP3mV911fULKmqQT5JIpNNqb0GjNI803UAhRv/Ir7szuuvNVmxaWFmBsyuM3NSBjWURcp91O8yyDjxGptdg1MwFmDlFCTUSeVKOwCBG9MF5gZiZmQ5aTUNetzZvmN910880svtIx/GhtHVQiVOKX9r2JYNjCWAtfl5jbvB3XXntwthoVk9ZSBiIrUc0L/BIUlVSEVaMiBgKXw/5geOriJQzrgBgFAmDT/DzHGA2RYcX4/zInNBgOZPu2XRPf+s3v2Gl1CKEpgGbgsk2w6UbYZCOKYYUdm1vmn3zn1998YO/VO1ZXu+yYX/gdREF2/YVCx6gbM74tjIaDsHhlYNOMcPnsfbBJBucSWGuA1iYo5rG6cBZBIMTEzOM31bV/o6pJnUOSJAghIk8cfFWh1+9HZ02UEESIlAIpoAgvAi2rKhmwraPP5uZnW5NT05AQgbV9TVWFqEAlrsGZ1gFVDCgjRg9HFps2b8pEQoONsUyeYZgsFDECMQAmIRUhhaowI5RlWVxeWND9O/fQQrevJ7oFYBM2TAxSGhe4CAMlVmWAsLKyoK12i9SfR2/hSaR5G9Y5EEW027eg64He8rKqkiFSqwYvML1ED9j1guASEAt4bVuUQARjLIgJjVYbIIsYPEbDEmV5HrY5tQ5v+UsfGlWstTjfHWBU12jlKQajAoPBsGZjJca4htiCjuvhl+3JsxJFZUPE659Ca3umIhH6Qtb6st9B12E3CsMGIOIXs6r8xUcEYMYpCcJTeUbtLEFQwXwrg9aVBPlLwYwvpJHgK7QmplA1x3YKPqCuRiBzGjHMgE0CgZD+JXgMu9Z1qPdQ6yAQUVWVNHU2TRPkra3wrQ2IEfC+BlAib86gMXcNypUTsJZZRJQg+uftIDDWcDtL0EgTrI5KGKNoNTK7cEWYxoZhZmWIBVB/6S8j0qga2XA9Go6q4GskST7+E3T83qAxokZF1gB9skYF8SXHDIaDKIoKQMA452vwBKIvbSUrM7EyhSgmz/Nkw/w8ytqrZUbDEMBM/JeDSZUNodVqUZK2wa5Ckm+GKiOGADIl2lNXA/2AxA7JGqsq8QXEZE2kBuNVfWWCEpEikkIpxFAPz59fXBpWTQUsTLIZJtkEl21Fa2ovmu2tcDbBpYVKLl04P2rkuYQw7oJISIlEk8TJ8vJqaDHQSBygir0b5zAzO9uMIeTMbEmZsXYCv1SExw8N8GmSjs6cu7B44vljMIkb3zJ1HEfGGDCb9awEVYHECJEI6yzqURfPPvNsN0nTno9SQzWQ0Fq9AWCURIlZdNxGKawh5uWiwkJ/CMvjer24tBSJyasgrgdZjKImSbTfXalOn10a1tHA+wwm2QdOrkLS2I9G53qApzEqrV64Uq2urCyspmkjak2RCIpqzPDFTKQ1kRJ5VYnRKIeouvxvfuzf3fO7v/OhPhuiweoz2lt6BKtXDqO//BhWFx9VmxD/z9/5g8HHPvbRs3Pz8wihkvXiFkIUZ61fWV2tl1dX0UwTqCqcYWycm0sE2mBjEiZiYWJhYbue+wiqTFEEtZL2B8Py3Kf+7FMDMJGqKKBrG+n2hYyDcSMElTjGIWQtHL7vizh+/NS5JElXvA8lwFGI5Esn1JCysjIxiJwS5c1ms9lut2ENQwH0qoC6rj1USmiMJGPniURtNpt84uTp1Z/+mZ876hrzSO057S99Cv2FT6HofRFl7/PoTBk8e+y8/573vPfTTz319ImpqclYSB2ZgxCNcyczQamGxkAiMYqQ1tGHotFodldWl/shKIxJURYFxoE6BkITM9qtTmRmkRdBkYlIQQjMXPYGvd7y0jKYmaoQKQCYnZ1NValt2WZgdkxsDBtez6cxkiJoUJKqKn0vb7bPffKTnzn24Bc+iaw9hShRmXhce2VMULIOEYgxIO+0pLd0lj74wQ9eUjLHYozLErWIUC8vtLsGapSYmA2Mdc5l3tdT27dvmzq0YytUBKm1iN7j4uXLI8NmFEUCKK4ZTZlUmaF2ojOVSL2Ey+dPYjgsAGIQWRBbBTksL172eZ7VzKaSqJ4kSPBQJtKyJOWSxwR3zCTCFEUkqkoVJQx97UdVMcDS4hXUVbWGQA8oRgN0Lz2CycmWU0FKDEs6vuFJFNWgkSAjX5Td42fPqYjAGcJzywNs232VazUbc0I6AWMyC2OIyCgzrxdDhQkqqH3EwId4OUR+8ud+9hdPPv7gpylrzRAnTqOv1PsaEgUAqbVWs3ZHVxYv8E/82L9eOXni3MPGuDNVFVZVUSFokDVOOTUgIrJWrAWzM9Y2verU9VcfaCqA5WFBO2cnIb0VnDh9pp9nyUhC8OvpS1SZrXFRfGNqeqbl7HgrME2zF91LDGCa8HXtvY+lQLyIRCZau7SO34upIK25ksAkLDGqSvQSPZMte73VcnV1CdOz29GenIR1CYL36HeXyJgEB665qWEsTxlGTkQGUAJBFSGKalEHv3zi+PHiwEQDibUaaq933HwjtmzbtskHmbfONUU5BYwTJrN+CpQliqAW0VHlw5ISTq72ivt//N/822P/8wM/H5YunyabEWWtBtJWCzbNqay6dM8nP0w/9P3ff/HhR5/5oksbz47K6pIH+lAuA+ApkgIGQmQIZJXVMXPObCdTl85v2rHTHe0VUFXMNhJ67MmndXV1ddUQjURiEBFRVbJgY9lkEsLUzl27pmc2XYOJqSk0Wm2wMajKAt3VVfSuPI+FKxcLY+xQQvQiJBJJApNUVCoRqWUi1YqUEy+SOGGhKFG9zdNi4fLF3mqPcXDvjXT++J9A2ADwaLbbSBKju67ay1OTE/ODQlrEcKwg0QhVjqGuykaWrRx+5OFebzBobOi0cKk7oGY+hdtuumnq2LHjmxuJORmYuxq4soa8CEdSxBijCql3yqVK7I0KT3lmZVjJ8L//t984//E//fiOa645OD23YT5jNtTv9cKzzzzXe/74qTNB+ZhL0jPDorgUoq6QoAhEtUQSIgNl5TEjl3FMNrUu69QhbN69e9eW66+5BhdGpabOUg7g6SNHKon+CmwyUCAQkbIGUhsdc9Jkptk9+65uIF5CVfYIYKgoCILpuT2wjT04c/pk3zpXRIm1YYmeo7An0Xp8CmzBpA0mGZPacWSOMUbriagoRmX3mace8YeuebMDmTGE0xhYl6G/egqbNl2Lrdu2Tz351HMdY5I01NEYMlFUY4xSZplZOXv+/OXHn3p6400vvY1OLq5gJYjefvvL7O/94R9tZYN5Y+2KIlYSOJDVqFGVxIgqohiqEA3UiBZlDNbIKM8aVy5e6T53+k8+PakijTUETOVc2k3SfAnBLw/LctUL9UkwCqBSVcakDwZEIKNqHLNNyJhmkiazI1/v+so3vXF668wUzpxfIGuMnlnu0lPPPbuUGHu59tVINUSKEczKzOSg2mi1W5P7r77OxOKyAkoxRhjrkKYOs5uuplMXFnDxwplekuXFYDCqRSAcSYhqZUMyElJeJzkNnsSYEGEkENTHEAuAV08eOzICdeCSlr5w6SFCVSzBJgn2HriuFX054Rw3GOJUQSoqpFKHGFdDWZ3+/L33jfqlhzNGn7y4RPM7r8Ldd925dTiq9qZZY56NbTDZVJUTImeUlQEDVYnCsRLhkSq6PsTLg0F9uo7ybJo0Hm002g+kjfZ9Sd4+LMRPDoajE2UVL3qPZVUMArhQ1SDCompIiIwakzBxyo4bJkmmfAxbtmzeuuNNr3k1nRoUWviIWzbN0LOPPaLHjz1/LsvsUox1xapxfdJr2eTRV53Nm7dObto0hSsXn0YxGiEGDzZjLgrb2ITnjx+RQX/QY6IRjZuAGJliYBJeqwPMPNSSoIZJYiARoagqIfi6sIlbOfH8kdVyVCNrbUJVDNfWLwCJnkYrj2D3rk0Nm6SzzNQhWvv2iaJqjCH4cpDn7vwXHnjgQn/hCq7bOIPCe6TO6j/+pnelM7OzVxPzdmvcNDtuENlMjSbjoqwco1XvOapKKaLDGKnvEZcrH68Ma3+hN6rO9UfFuVFRXigruRyElrxoVxlDBC0CXmR8R8bAOMNJYozLmd1Enudb6yAHX/e6181cEYPjC6u0ZbKtHAP+10c/1ieSc6Guuxq1UlEhUWaGS6xthbqa27f/4Ewsz2Lx4lGoAsw8vuSZTMHTOPrcU6MoWBKRYYzqlWOMIQh7krU7gDLzGqssVxLj2PgE9T5KYU26euHc+SunT59C8IKyGIHZQILHaNjHpVP3622338U7d+3YEetqjg03GdGNO/oYJNQjJlpcWrxy6iMf/YifyxzNtXKcXOrSlo0b9Wu/6ivm+qPyYN5sbiWyU8Zyg2AzZZOuO4HIqghLFeAjdCRihojUD6JdFe6qmFUR7kqUXlAMYtSRCFVeOVK0qsYQrxlfiTMlbsDaTtZobBoU1cGX3/7yfd/2jrfRsKpARNgz2cS9Dz2Mp5995mwzy877uu4zYgBFJRKj0JyYpxuNdOcdr35duzO9FVOz05TljfGsSgVZcx7BA8efe3rVmGSp8qFQlaDKwRiKhlmqioV5oMwDUmtYvGcxJkQTKarGoBorEPX6g+HFpx+7v87bO2liZhNcmr5w1XdJQlOz23H7y+/Y5Otye5baCSKkRGpIVFS1ClW52s7zUx/7+CcuPPXcERycn9JBVeNEd0ivf/Nb6RUvv33fsKyva3Y624y1U2xsi5BkykkKY52QGFVDRKQiLDHCe6FKlcpIOoqkowgtaqEqRqpVOca1bkdZmQArzClbl7F1DWNtJ0/zjUF079YtWw/90Hvfk1QgXSkqpNboyqiiP/joR3vw4YivywWIFAACK4gVSepsy1fFhn0HDmy9/qbb0L30oBLGm4ISIwb9HqpyRCeOPY4zZ85eNIlbVh/WUtCYTNbXlTDRGpc1k45ozLEcPInYGILnIBF1DHVfySw8/NDDy/nUTWhPbB9/GBskSQ7GCH74lL729W91M9OT20ll1hIajOiIoiLGEH0YiMiFYjR8+tf+x28MirKm3Fk9uTLAch31x3/w/0oPHDh4w7Csrmu1OluNTaYosS3m9ZSUJNHCKjOrmhdGFjGSvvj5wogBBmoMRUtWjUmEXEZqc4JpsXGTSdbYTIk7YJLs5u9497un0Ozo45eXqeEMXrF1Dh/52EfjA4cffLqRu5NVWXRJfU3ihUiMIc2yxE5IrDe/+u63TlnrMRqcIYUZbwsag0ZrGnM734pHHn6sXFlZPkfg1RikDGHMU8rshQ1JwWtE4hsnsyzaitVYTsgwQJZB471DUtdqtlpXLp/bcONNN2/asmM3BsvPEojXYPwGoR5g08676eiRJ5LjR48sJHljNcRYiCISOCiBYhRtNBrx1NlzWdZqb/qql72EBj7QSlHR5qmOvvzmm9xDjz85feHyZW23WkEkRAErK8BMBCVWYiYWUow5XcEAhAlYe1omhTXRqKXxDTsh2MSwyylxTXLJVLPR2KzEh9imL/2R7/++jbff/lI9fO4KJcbgJZtm9Imnn6af/YVfOOsID9ZFeUZi1SVoBREkRjNraZJJd8xOT1737f/ku2bi8EntLx8nkbXuMGFMzV2nnO2jX/3ln7m40u09GjWe9jGuSPDDEEMpEbVl9YFsSCSIac1UqRklbDWhKLUhA46OjWN1xGyT1GVVUU6mid3+0ld+pSt7RzT6IcUYwWygUhEbQp530vvvP+yJeUWiDAVUi2CMYACrQiVJknjkuaNTu3ftmrpl325dKCq6NCxo8+wMrrvxxnThyuUNx0+eajbypjKx6HizjZiJARhia8BshMBgGDJssPZUIkuGEhiTEHFqKE0N23G+T9K5RqO5c1DW18zOzr/kJ//vfzl328036fGlHnUrj6vnpzQOh/QDP/bjvdWVpcOI8Yj3o0UVKVh8NIiJIW018nRzOepf89avftuhG6+Zt2eO/ClAhgzzGLoKxsy2u+n+L96rf/ih33nWJvlTo1F5IYa6X0cqQtDKmaquShtQjmJiWczMDFInGZUuocwoRzGGrBoWssY6qxCXJY18efHixjtf/YapTqeBxQtPvABL9XWF5UtHcP3t34jlxaWJp594bJjnjdXoQzGmDEYkGrOZWLYxSJT7H3l07uYbbmju3b5Fjy126UJ/hKmJDr7hja91XjD/1LPPTgYfOM8aBoatkDLBGJAxY54qtsrGkpKDYQd2jsEpyKRMScrsmsaYts2ymUbe3BJB+6sYb775ppuu/d7v/d7O1qv24MhSl1Yrj22dhubO0s/+wi8Ujz762MN5ap+oiv5FjXHIMXpmMZbRSBIzC437du/cfuv3/eBPdJwZaqzP0fj7aANjGFlzkzambqVf/y+/2D9x4uTDouZYVdeL0cdBFCmYfRU8PKmJkBiLpCdmbg6JixlHW7FWlpPEs6HECKw1LE6UTN7I0uXFhfaWbTu2771qk1m69BQarc54+hgjrDVoT+/SvVff7u79/Ccao6JcVqKeQmoBIoQiiDWIRGdd7X1d3/vQQ9PX33Bjc/+2rRqCpyvDAtZafe2tL6GtO3ZOXLqysPHy0uJ0DLGVZ43EJi411qbKnJAxiSFOYE1KsBkZyq1JGmxc2zk3meX5nEuybVGxZ1TXh3Zs33HTP/lH37bjfd/5bpdMTOLRCwsgIty0aUanDNG//cmfKj/3hS881EjtY+Wgf04l9CGxthpgWTOGdBqNbLvUo5u++73v3713/z5dPPVhAilUgRgE0ReY2/ZKnLvQpw/82n88Lmoeq6viTAhh1cc4krX041j9CDZmiDHaSswGRlLkFbkiJWMdC5SJwQAbQ2SMJaMEZ4xNukuXNtz52jdNTk7Pa12OkYJQhXUOvrhMc9teoVmWtu793GfrrNFYqetYEBBIEQQkDIlBok9sUvSHg/LxJ56cuW7Prub1u7ZrUODU6pAGPmBy42a8802vTw/t2zfXG422XLqyMN0viukYZdpaN+ES17bOTSRJPmWSdDqx6Qwbu5HYbBHFjtqH/ZwkN1y1e/e1b3r9G676jnd/R+ulN16P57sjHF9chSXCy7bNa39lmX7wx3+ivP+B+x9upe7RcjQ4KzF0EUNJGsQwUkJsNfJ8YzHs7n/1a19/47u+9fuS7sU/QV1cpBgVEgNEAkRTnZi5mj70u38wOnz4gcPGZUfqsrwco/QFYRQjl6EufQw2UFXExLLQoIpm+wRsnYJtzLh0CeVGSNUwszIJmzE/I3PeaLjLly60Zma3bb/h1reZovvseEwOjGuBFgBqHLzhTfTMk/e1zpw+P8wb+SiEWKpB5KheiCNEJIjUSeKK7mpv9Okv3texievcdeN1NIqil/oj6o4KeJDetO8quvuuu9zOfQdmrtm3d2ur09keYtziY9ysZHaWld/uY9hGzLvSZvPqmdm5g1u3bb/6rjvv3Pueb/uWjd/6rq/Pb7/lZj4+9PrcwiqNQsD2yZZunOzQmVOn6N/+9M90H3/iiUcm8vTR0bB/Nga/iugLUo3GBGdIm0li5y1j79RE8+bv/p5vn6NwAquXHyIRBSCwLkGSJNh26Jtw8syA/tMv/tRzbJJHRkV5JoquBF8NlaQItVSG1ZdkQ6oxlmkvph5CW7ci71QwrjFhizpam+RWyac2NRlx2kgtt11ip5Ik25JlyXWT7cbr/8N/+o2dc1NRr5z6A4pREGMcMx2SBcycIr+OfvSH/+XC6bNn72XjnhkW1QWB7QdBreyIiFMyrpXkrTl27qpR5a+7+9Wv3vON3/Kt2Z6Nczg/qvTkUpeiKCayRJUNDs51KAdwaWUVx89dwFye4vLCAmofdCRKB3dtx9TkFLJGA+eLgGZisToq9HJ/SKqKje2mHpjpwJcV/c4f/qH89of+4Mygu/p46syxYti/KLHuAigphGiMt6RoJhZzjTzbp350+w//6E9edeut1+nxR36ZiA2sdbBJAsOK1vT12t7wOvqR7/+O3n333vcJtumDo8HoVO39UtC6WyuGxmtZUahidD6vi1Dn3TAcIpipKdgJBfpZRS8uxmPdhPHsCQRDCnJpageDfjbqL2995Wu+wYV6QYe9c6QKEBGqcoByuEQ7D75Rr77m5uZ9n/9kx3sZ8nicWxOpsGhUNkEgUWMsRaTfyLLlZ587Mnj0sUdyEWkd2LaFDmyYQTeIrhQViqqik8s9XC5qDcbBpw20pmcwv3U7zW3bTuhMwTZauhKB8/0Ci/0BXegOIKq0eaKt7UaD9k416f77H6Af+9mf7/3xJz7+JMX4IEGOlsXwEsT3EGNFItEYbxnScIam2o18V1V0b/7O737vgde+4Z3UvfxpMlwAGHNFWGvApomZHW/Hp/70D/D7v/3Bp5K8+ehgNDwt6leD9wOBKYP4CiHUZbAhKUexTHqx0UesE4iZm4PpCihNwalkJFVFCkfQQGzAQoYtMSsxQyI1Wx1+/uiz7T379mzYe+BGXDz5Ocqa7Re+HrTOwBcXaetVd+vWbZs7n/vMJzJrswEIlUYJChISiRAKgERRqYIPw7yRrXRXV5fufeDB6rP33Z8MB8Ns59YtfM22jbRrqo1Os6mDssaV/hAhRiz2h7i02sPFlS5q79Erx9TGURTNNMEt2+dpT6cJLof01KMP47/8xm/2fuO3/ufzSwtXHm5m6eN1MTrt/WgREgaQWJOqGFM7BjUSpqlWK9/WX1259mu//puv/4Zv+We2d/kTOlp9Ysz8tMbGS1DMbX+D9keGfvrf/tCl4ah+oKrqo977hei1HxFHHlraQLU36gEbU40RaRV7EZEZMBs3woQAag5Ag7TiRDOqXEINq6RqiVlZIERmfBNlJVICzp89PXfby27qdKY2K+Iy0XjfD8wWpCP44iLtveardaLjJu+/9zNpYlNvjA1RfABBQRqhFFQlikbvfSgsUS9N3cKg3798/0OPrBx+4IF49MgR11vtuglneMv0BE2023Rgfop2Tndox8wEuTSlHTNTdGi2Q1smmjSTGBr2VunUc8/iN3/vQ+V//sCvX/njP/nTZ0+deP6RLDGPI4bjxWhwUaXuqkjBMXrSqMwhsYpm4mi2mee7+r3l61/3ulfd8I/f/R3ZqPu49hcfIAVDQoCKIIYaIrlOb7qZPvBf/p/ivnvvvT9JsqdGo/J8jLFbxzDwdSzVS6Xq/V8W/c0mhG6+Ga7bBZcluNOBccMv1QKYkGhq0pTThoU2jXMTLrGznVZ7dzHqv+Qr3/b2V7/3+3+y0bvyKR0uHyZRgxjqNcwsg+xGTM5dj/sOP49f+fl/d3pYxEdB9mhZlRd9xCCCS4C9qiG11pBSQsZk5FwzdelEHWWqqvxGGLuh2WpObd28ub1z67Zms9lIZ2ZmLKkou4StMVhYWIiXrlypF5cWB6urq4NLC4sr0dfLWeIuJ8Ys+lh3Q+37EsKI1NcAwnjEoIZIU6vSSFI3mzm7qyr7N73t7e848I+/+wfcwsnfx/LlR5DlE2BmWJeAWeHyzZjb+U795B//Fn723//kYZe1vtAb9I6G0l+qfehqiP1K6pGvQonM1i/O/VNDhMU1BkX78MOIBw+CvIfmK5BusytJ7EhpWNqGokYffLC1MWQiRWdAveFweKHVmnzuY3/04dkNGzbe8s5vfp+Jvoei9yxEFKo1FAmGy0+grgrc9Zp3Y2Zmbsd/+MkfaVy8uJC2G03XL8pLHGJPSApVrSXGENVEiPcQX4S67BmTXMlTd9Za04x12Tx+9Ln82Weeaii4qYpMVcmY8ZIcgGANlcw8MJaHuXEjJTfyvhwNS19S1AqIgdZAf6qR2MTEQDMGWnkjmyXoTonlzd/xT96z7+3vfA+NVh5QwjI12zNQERjrwIZg3QTmdr5dn3nyYfrV//ifjrHLHx+NRmd9HZZ9kJEKikBSqbBPnAmD2sS0Gsow60trFXIxgzoAu3ePOeP04EHQcAjqCqjRAA1DRlldY8QpLJSwtvLJMKQAKRmoBskarfj4ww+0Nm2enTt449u0GJyiUf8y2FioxvF2gA4QqzPYeeBV+tKXv7Z57Mjjs6dPPc/NZpMMG0iMquO1YwUgShqhCAx4kVhJ8CNf+36UsGIIy0mSXMmcuZQmyblGas+mxp5LEnM2c+acZTqn0Evw9aKvymVfF70Y/ZAklirRK0JkFQWiTYxmRrWVJHa20ci2V8Xg4ETL3fz9P/Rvrnrdm7+Repc/of3F+2h9l4qI4BIH5gRzu96hly8t04/+0PdeXl7t3ycqzxVleVGidOsQBkooVHwlIdbRm8B1EbLERE0r6UXENB3rzvzZnyEaADh9GrpxIzgE0MQQkGaFRHLSNAVqJaKIaEEmGhIjBCUSqDBpNDYLjz70hfaha6+f3rFrvy6ef5AarQ6YDKACYgeVAYruMZrdsFdfcsu1ed6Y2fz80aemyrJMG80mDFRVBDxmXF2nro8kEkEIKsFrkBriS6nDyIdyGOq67+uq533VC3Xd974YxOCHCNUIKqXGUAPqOcYA1TEEiMQaaGqhTWcx2cjTzZC4T/zoJa985R03vP8Hfmxu+8YaC2c/gap/lJTMmAcpRoS6RgwlNu5+u1ahQz/2w9+zevL02fvYuCcGw8E5EazUPg5i1FEMWlZKtRr1HjYma31/3oPUCSTPoU88MVZeeoG4df0UDAhoDkDDrKKkZKpcQmqEVAMxCRSW2ASQMqIiWGu9D6F6/JHDneuvPzi159BbtC4XSUIXzAlUwnjVFB5LFw5TrHt65xvfa296yW3T3eULm06ffL4hYMqzzBomqyKGIESsxBpBEhUQZSIhVSFIZNXAGgNrDCQhskpg1UAqcY22UQhRjUaAhC0HZ1kyy2iljqYaebqBCDuqYnRo967tt37ne/757m/5jvclk61SF8/dQ6PeGShZkMoajT7BuCby9iHN2tvoP/z7H+vff/8D9yd567FBv39aQlyqYz1QCSOCljHE2mmoi2BDWhWxSm1Me6WsJpA0hbZa0IsXx+vgLzjg9Gnorl1jfZi+As0RMEwrymqG5xQNAgA7Hr3qmDqfhTWqD4lL6n63Vz7x+DOTB6972eS2Pa9RXy6QhCXEiPF1XRUhBIS6R1KfxrYd1+hdr3tXOjc/vfHKxVOzK0tXJrz3rTzP0iQxjgWWCQYMYxWsCGxICCIwROyMMlh5vJOlzKrrPEvMGi1TTCxpZlmb1lInS9xMlrjN0dd7fD26Zm5m6oY3veWNh77vB39iYv/Bq7F64U91+eI9xKxgk4CZYFwKNoBLJ7F5z9epbe6nn/q3/7L3uXs+d1+WtR4b9PunfJClGGPfBwwlxsLXUkGD12A9VUUcp55VGchY3uTF0f8X6OsvXgReSEUKSBPINIdUNRElAK1FswHAUBUFEYuPwWd5Wq+u9Ir7v/CJzqbNmyb3X/c2aBzpqHeaRGTMG401mngtMFh5igiVXrV7K9/xqtd09h96xVZIuWXhyoW5Qa/bIKaGS2wzTVzTOsotIwE0cZayuqqSQb/nqrpI66pI61GRQkKaN9LcEBrGUjtPksk0dbPWmo0qcUuoq10Ef93BQwdv+pqvfdf+73rvv5q+7ZZddvHsn2l/4T7y5XlSGMQQIDHAuhSGBS7dhPndX68XLi7Tj/3L96wcvv/B+9JG87Fef3Cq9nFREHpSx6GPvjQsZaiD12i9T8YDt1HSlc4AsXRfkjV55pm/grz7ywm8v1y4gcvMsY0OZBOXcMomyQ20aZ3rGMdTrUZjqzXmAKm/9dve/d173/Z1380Xj/+mFr1nKW90xjzS0YPWVt+ZFStLi5iY3a9b9r+ZgCkcP3oU93zqj4vHHn1w8cql86srK6ur3oclMsmSdclAQqg2bNzQ2LhpS1tkHTBhtN9bqU+cOtk1zEZiyOq6mjSMuYlOZ3Z2br5z1VVXTd1191dM3XLby2FsjXLlSe0uPU3dpdMgsrBJCsPjnVBfVwj1ELNbbtXZHV9HTz9xL37m3/3QpfMXFg67LHtq0Bucrn1ciD70IuKwrjBirsqq8DXE1t7ZkNVFKJNebA0RuhniiwTf/F8n4vPn1DNezKJeZw1j62DXnWAdZ2xcbgkNl7i2YTOZ5ummPMv2VqPeDV/zzndd+03f8vVZnia6eOGzVBcXoGD4ek1qlQh1VYKgyJstpPkGnd3yUlRlRWVNGJQdHH3ucT3y7JOj40efW15aWupduXxx9Pa3f/WWr3jLazYvLV4BsUWr2cCJ01dGP/OzP/9cu9ly7c5UftW+/dP79h3s7D94yG7dthMcTmLUPwdm1aL3PMVYgsiMkTAxjOFNxgIIYNuBy3bo5OxV9IV7j+gv/9yPPz8s/MNM5tn+YHDOB1mOGnqxiEMxKGIoyxqhysT4fnQ+KUexzmxwbkWGQ4R1easvp67/36ko8c03wywuwnxJR+DPO4E4JGScs44zYymzZBtsTMsZM5Fk6Xyz2dwx7K8cuvW222/6lu947+yBgzeh7B7W1Sv3UzFYhsiYbUtFIKpwbkyGykzornY1zSaxZectSFubCG4zRr3LWLh0FnlnD8rhAjJboaoHqMtVtCe2oA4WJp1E4lLUo+cxv2k3TJqg7p1CMTivo/4lLF85RdYlyBptEBnIuEEapxszRmw1Jw/qxKbXUne1jw/+958ffvTD/+sptvkTIYYTw6K4oD6uhugH0WMoEUXkqoQYT+rrdeOnjuOX6wb8VYpK9DfRDtsUQb0OTFlOmayOf8EJLuHUKGdwtpFYbhJzyzo702o1t9ajYl+nk1//lq/8mt3v+IZ3u3Ynx/nnflsHq0eoPTGN8WxlvPRLRCBilMUIEgPyZr6GzG+o94phr4vNO/YDZgupWiSuj5WFU8jbO0FmGhYnVVWwunQG3ZVFtDttMnYN0AceE3FLBDGB2UFVUBYDGMOYmt2vs1vuApIt9ImPfUh/5zd/9cLJk2cebTQ7zxVlea4uw5WoVb+u4iAojSTWBZFUlZo6E+//KuP/VcoZf62K0jPPQO+6a0y1vhxAZQnNspJqaiCtavg0BQfoeMRPYEcaoiqrRCaKquxDHYokT/sQs/zoI4dHD977Z2m7M9/af/B6mpzZDWNz9dUKEY2XvXxdj6FFZqxypGAwW6hG8vWAymJIxeA8GTeDGEYYrDyIQf8K6moE42bQX36EqqJLIoEwxkCOI110jFoBYJMUdq3+GGPQ7GzXNNuI+aveQCdOrtJ/+Ikf6H3odz74VH9QPWDT/OnRcHi6qusr4kNPovYjwkhiLAJLFQrvM9a/s/H/Wh2xZ5750i1ZFZgcAbHxYid4kE9AHAFlUbDAsGhQiTFEUfEhyiiG0G80W8vLK93FL9zz8dHZsxfzzsyB5tarXk6TG65HYlP1dQ/D/jI5Ny6IzOtSJ2NiWIjAOjv+Bi7ZCDYOsV4AkUGSToPsDKrRScgaUMNY94JcCjHB1yVCCEjTFMamaE/t17kdr6PWzO10eYnp93/zvw3+n1/5uaNHjz1/OM2aj1a1PzosyvMiYTnU0lMNgyrqiKClr6VCHbyK9QW58FcZf2ICct99/3sht7+RlOGLO6PZGlxMgctyvSaISXxujIuW2DlwdKqcWscpC2U2sbkxpsFk22nmpl2abCgHw2156vbuP3j1rrte+6bZl99xt5md24CFkx8CUanRD1BXfSIIqqqCrwPSvDHeyosF0uZ1UCJU/cdgjIPLNoKTq1CsfgFVVUNV0Wy1xvAlXQdwZDrsDzG/5TpMbrmbqrLGQ4fvw6c//kerjz780Jnllf6xrJGfgeilYVUsyFhXchhDHNXRl0S2Cr6sVNirBC/B+Nqa+GLjp6uQL+t4wl+nM/w3FvNco7nnF2rCWmFuhgl+saRh7cWScY4y46xyapVSMpRZZ3KQyY1BJ8/yqcTauaquNkP99k2bNm572Svv3njbrde3D1xzC5rtHEAfcXgB/dUzeuHUo2i0sjEVTBghbd1AMUb0l+5H3uwgzTaBkj2o+19AiNDVpSXMzG/FxPQ2ZK3NyNpbCWYO5XCAU88/gyeeOlV97lMfXTx+7Oi5OuipJM/OQnFlVFTLwUsPkFH0oVAJRRm0YpKq0ugT8V7F+HVV1fXxsnOQL4/8v4nx/9Zyti92wnp39GL17HUdYeOiZXaOjFjAJApOrKWUDaWObWbI5OS4mYw1aKajxNliNJxrtTtbtm7evGnXnr0z+6++rr3/wCG3fccuaH0cnam58Q6WlBj1A3xdY7j6KLKsibS5Az62MTnNgG2iHnQhakBuBy5eOIdjR4/E555+bHjs2NHl82dPX15cvHwxSRtXnMsWfPCLVV2vhhAGCLEIgnJdSdXXUgOxVmEvwQdJja9rE9dFPIe2K1mGmK98SXP+b2P8v5Oi9oudAADrlzXvJ7gZdewEH41PolnXFGYjlsg6C07VUmIsJ05sJgapMSa3zjaTNGmz6IQPfirGeoZVZ5rN5vTs3Fx711X7Opu27Gimaeo6kzPJjq3zZuNsYrzvw7ocIkBRWT1y/JIf9FbDYDCs+/3F+uhzz/avXLrQ73Z7yyHKgrFm0bh0hdl0faj7dRUGIjqSGCoVrWL0ldBYS7jW6KUIIXHGS/TB1xxDYsOXK2u/WGd+reD+reTN/06S5l+uLfxiYedmmOAXnwaXiAlBzLq4M7O1Ck4SYmcsJwpK2IzlzEEmc8bmNrUNZ0xDFM3oq0ZVlQ0JoZlmSePy5cv4vve//6avfPMr9i4sjEffjTzB2QvF4J/9s/d/opHlwcdYgrhI0nTkknRkmAcxysjHOJTaFzFKITHUQlrHoHWE1ERaazWWNRcbgos+xMghWI7ej/WDrWEpExOdW/l705b/u2rK/wV17RenpPXTEBrCITR53RG1j9a6xLARy2wt8VhfHmBnacwqqOPXVg0SY8hZNglbkxg2CVt2vgp2x66tG6/auXdjHaIBlKxNZGXpUu+pp585aQx7EXhVqaOPtQ+xFgQvETUgHqohBPFQ8QHsRSRAoxcJQSIHazjGWIdQc3TWxPIv0ZPP7Z9PObt3Q/42Ktp/Xw4AALrzTpiFBfCLT0MxBa5rcNNPsI/KIQqH/EuOCEGMdYkJVoxZo8okNtYYNURsKaohZkusRsgYVmUiNsJqrHW27A15td811vKaRFKMzjXCzMykxqBhDEmCqEpUWUN+coyqHFRjiJGjSggiHIwJMQaKwdfRWo7BcqxrE82a4Z1lGdquOIe/EPV5Dn34YcQvHy/8/9MBL6SkEyfALz4N0x5cTY51ydpxgl7siCwKx0zYhrEzkiTlYMVYUTbGmRjFGOvYRDFiLbMoC4thVYYBOU4NMY8HrGvg7jpG8bVEkiBMYzRi5CgcSQKN4VcSKY5xcF5ioGgNR+9rcYZiVbFUhuWvM7xz0BfJlv+tU84/iAP+qtPwv3OENFtjvYIorLmSDWIkKiepkkjKUZStGxPcqVOya8yOVkHqlFQdrX15RrRGtUDeaxhDf8QTKYcxIC4wCfsxs6uvK2FDYpnGKBUiLQ3Leo43TPpiwzuGLibjCP/7ivp/KAf8udpQFKAvd0QQUD0xFohuhgmOojR2BkikSQ0d/6y5UhLXqR0xdlSavcApEUX5z31iCqAan4R18FtFpXJFSjwGnzBB1w1eMKkxLDwcKBOpsyxM0KHrijHQL494AHhRrpf/06j/h3YAANA73gE+cQL85Y7YEMfKEXF6/LPIFDWDcJQxl7K0xoyyImNOtVzWyY3GP2fZl8iO/pzX17gXSialYh2FPjb2GI1IyjxYgwWRGiZlgvZNV5mhSQKxS9B1w7844v8hDL/++P8BienVdHobLnUAAAAASUVORK5CYII=";
    private const string B64_TIME_ORB_BIG = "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";
    private const string B64_TIME_ORB_MALUS = "iVBORw0KGgoAAAANSUhEUgAAAGAAAABgCAYAAADimHc4AABbEElEQVR42s39d5hlZ3Umir9rfd+39z6xcuyc1a1WB3UrIYSywAZEhjEY2xhPcJxrj8Ngw/h6ZgDPHRsYYxvbM4xtjHEALCSQBAiQhHLuVqtbnWN1qFx14t77C+v+cU41jSzG9oyf+/vV85znVJ/u6jpn5fguwj//F98I8DTAOUAWIAAYBNgC5ADKAQ4AVQCy1SoHEQoiFAAKIpSIcABIRCgBLr4OAAIQCgVI989LX0QkaLdBgAAAEwkDkgJC3e/bREKALP0dEwnX62KAUAeEAYmAoAGZA4Lq/l+m87oUAHkO8ADCPxex6J+R8HQjoF6N8G2APUAeoFKHERwqFQoi5ER4ieBehBOAfCIskpARYekSP0TCQAzTZcyrvgEiyTsfSohyoaxD5BwITCScpmHpz4ootIlEEYUlZph6PTAgzS7xYyAYQGa6BF9ixBAQHu68Fv7/gQH0LoCPA7zYlXIP0AhA7Q4zOHQJ76tVciHwEtG9CEcA+0TYhJgDwD6KWIWggghrEQ4GrGEoiLCIkAD0akygrnTbrsQTIJ5cYIvgiAITBUUUbJ53nikLnCJoopARBU0U0i4zNHMwtdr3aUUBCD+AER5dTfn/BQN4F6DaADUBfqXEW4BLANtKhV2X4HH3YZNEmRDYRaKURMqHoJSIYq2VElFeRCmtmUJQojWzCAcRVp33TKLU3zdBznUJT8JEwTsXhMh7R0Gx957IB+e8IvKeyHtmr/I85EDQWeY1UbBEPu0yZEkrmkD4QYzoAcJaIHyxw4j/zxjw98yNB6gf4KxrYi4lfCLCNgSlRZSOY+VElIo6RGcRTUrppWdSSusQNDFrUkoFEUXMikQUM7MAzCIkShGLMAAEokDeS+hIfgghBCHy7H0IRB4hOGH24r0T751l74Jnp9m5YMkHZueZvc5zbykLOiNviXzW1RpNFJYYYbrmaYkR/6dmif53pf5Sc/ODCO9FOOoSXsWxdpEoDkZzCJq01hSC0cwGShnNbITIgNmoQIY1RaRUrJSKI+YIxkQMGBHSRKJEhH0IJM6JjiIQUZDOh3cQcSGEzNuQ+2Az61zOQO5DsBCxPgSLEKznYBHYwnubsXPGsU2ZnbbWOyKvs+x/yYgYCEvOeokRlwP+n6IN/yQGvAtQ+wG1JPVL5iZfIny1yi4EtiIqukTibRR1iB6CgVLGMEeq+xCiiIki0hQrNoVI66I2psTM5eB91eV5yeV5SbwvalJFNirRpIwyiuM4Zl0oUGNhwUoIcNZ7Lz7zzrUCuKmNapgkabGOGoLQcNY2nXMt51xLRDJxLvMiuQ8hpxByH0Iu7C0828DsPOXe5eSjPHevZERcr/t6h/ChDPgls1QCwj/FN/yjGXAjoKcBbnbt+/dJfU8PZ94rJ8KRiDIiKo8irSNRFIzhELRRKhLmiJljIkpY61gBBTamGCtVNklSFe97bbs9ICEMGaWGent7+0fGl5XXbtxYGl25ykRxrAeGBk0URegdGECiFMJCDbangubiIhrNJpqLi75Wr9vG3Jw98vLLzXOnTzdnZ2cX8iybE62mWesZY8yC834hzbJ6CKHlvW+LSCoOmec883nIhdnCOStK2VdjhCHyS866CYQICDXAL2lDDxCeA9w/xAT6xxL/LKBsN4avdr7/PnMThdAhfBxrHYmC12ZJ4nWX6JHhGFAFVqpolKpESdJrlBq0uR217dbo4NDQyMp164fWrl/fu3nHjmTD5s0YGRuDnp1H6/QZlMbGgWYToZ3CpxlcoyGTR45geMtmSioVUCEBRRFQKaN96jT0hrWoScDxQ4dw8MW97vC+l+pnTp2cPTsxcU6AC0mpNOlEprN2e856X5cQmt77dhDJgrWpVyGH97k4cqKUFbbO5d8zTTmR10RBM4e0VvOXasM/lgn0TyH+YCfU1AVAXUp4K6JMkigdBWW90XGX8MI+jihKiChRShVZqaI2pieJ4wECj/isvdIQrVmzdt3YjXe+uXfnxsv0shUrUBgaBiankJ89L+1zF5DOzGDqxEkUikUqlMoQ6XweYkJ9cREIgkpvDyACgECKpbawgMr4OAY2bUAyPkoYHgRKRUweOYoX9++TRx78Tm3fc89N1dP0dBTHp8B8LrN2JsuyBQmh4b1vC1zq85CFEDIon4tjlzHbV/qInMhHzN7U66EN+B7A/WOZQP9Y4vcAqgWoCNB5uayiTtioXRwrLaKcMYpD0KxFm6AiJorJmIJSqqiZS6RUT7FQGGKi8azdXtVXqa7ftnPnslvf+pbSrtdcjyRO0H7yWZn47qMolspg70mCAEwAEdqtNryziJMExAoQgYjAW4sQAnRkoLTphqRAnmYQ71EoFgECSGvEA/2SNpsYu/1monWrcXDPHnzn7rvtUw9/d/rc5PljKo6PslJn0yybstYuiLVNB7Sdc20RSRGCzZ2zhtl6Zu8p9zonH1TufEouZ/aFRsO1AV8E/CLgDSDLAP9whwn/eAYsOdwmwEuSH1WrOvVeF6IoLhhjmt3YXYWguMuAJTuvlCoqpYqsdTU2ZrCYJMuzdnt9T7G48eZbblt++7velazfvh2YnkVj7z5pHjlOkuVotVrwziIpFkFEkBAgQRBCAIhARAjewzsHEGCiGMQMSICzFiICIobWGkECWGkorUBEgAiatTqiQoLeDeukZ9tWYPUKmpubxSNf+1r46t/8zflTE2eOxJXKUWvtmSxNp533ixJCc4kJPoQcIdhA5AI77y15lbAXxy6t1zPPbJNm0+WAW9KEEhB+UHSkflCoCUA3uxEOAcoApq216TWmUG+1klq7XVgxOtoTnItZKSNArJQqaOYiG1M2SlWNMUPlcnmVZt4S0vSaK3deufMXP/7xkTe8/R3aP/GMNF94EfWnn6f8whRJCJCuliqlO2IMgrMWNs+hjIbRGswEZkbWbCBttVAoFKCIwMRAELQaTbBiFIoFKKMhAFyeIzgPEQGrDjOk0aTGoSOUHjqGsolk3cgo3/Rj76/6tL381KFDQ877uFgscuhm3wwwaTALKSHSrJTRHlFfT08xb6Z6cmZG+nt7lcvz4JNECnmONoAMEAfQAkDTHTMk/xADaBegW90IpxdQMaDTclkXoiiue59cd+VV65YtX7bxoT17wnBPT7W3t7coIgViLrBSJWNMTxzHY6ViaW3ebOwcGxy+7id/4RfW/KsPf9gMqUjmv/kdahw5Tq2paSKlAGZ4a+GdB0AwkQETgQEoxcjyTFgpDKxfg2R4CJWVK6j/8s3gSGNgy2b0blyHZHAAxaEh8cEjhIBSfz9COyUGYLMczjsYE8HEERC6rFYKkudoHD1Bs4cOY3j1arn2R9+nLr/iit7pU6eWnT11qhIXCtBKIQBgMDOzNsZEpUKhpIypvHT8eDw6OrrsdddfP3bk1Km5aqEgPs+9i2Mp5DkMANsNUdcAdP4fYkA33FQWoL6O3deoVLQOQatCIRGRYqlSWv2bv/rv/8tt112//siRQ+7g4cNICoVCtVKpsFI9xSgaT+L4Mt9sX/2GN75x56988nd7tl1zrTQffgwL33mE/MIiOIpAzCBQ55kZtp0irdcRV6uorFgu1c2b0Hf9tTR44/XkIkN+0zpy46N0AR4zEeNkvSYnGwto9VVpsWBAK5cRj41QsmyMhl5/K1XWr0VpZFhAQP3CJAqlIjEApQ289/DWAhAEAogI9tQZchPnsGr3Lrn53e+KqpXyyNF9+/qzzKqkUIAToSRJ4hBCaeLcuXIcRSt++ic+eNsv//wv/OzU7MyFr3/3uy8PDw0F673PvA9cKEieZVIB0OrUqehWQA5cwoRX+gDe0jU9l0Y87XJZF7yPXalUGOnr63/6yJH+z//uJ3/5be9+9y0nDh9uHzh08MDf/NUXnn5h794Lw8PDlUKSrI1Au/7Nr/3aqlt3XY3FI8fETZwjWahBtLpow4kZWinAB5DRiFcsE66UoYoJmR1XYPLsWRw+cACH9r3YPnbo0ML0uXNNH4Jv1uuZtS61wWcSgkRaJ4pVVCqXIhXFuqe3p7ByzZr+Tdu2Fzdv307jo6PA8dOorFuDxp6XpH38BKULi8itg4kiKKPhnYOOoo5Eao3K7h1S3LiODh/Yj9/73d+tnzh54iBH0eGpycnJvt7e6B3vevfW66+7btuWjZv69x98eebdP/q+X6mUyyfbzs0gTZtZnmeiVF5oNFwK+D7AnQekBIQDHYccXskA2gXopRJDCdApoKJKRbP3RqIo1kolUZL0BifDy0eHdv3eJz/1q6bWKBTKZbhq2T/19NNH77n7K7NZq7X6F//Db47vvON2Wbz7fkw/8gSpQgKdJGAAIXQcps8yVMbHUNm4XorbtxJ6qzi0bx++9cUvpgf271+cnZqqzy/Mz1vvJ5XWs8qYlgC50tqKiCURD2aIiCIi7b3XFIIJQYre2QEWGSyXyn0DI8PVdRs39d3whteXrnrtDYhNhPSFF+XU/Q9QqViESRL4EBCcAyvV8RMiaNTrWPdTPyZzRtHv/tIvhZMnTly44bZbW7fffsf4aLlSnDp6DAMbN+DTf/LHX/yfn/vzv1u+bNlkvV6fTUNoc6ORtpTKY2aX1+uuDLhXi4ro1aKepZBzSfpL3kchimKlVKKMKfdW+oaPnDo2+l8/9vEP3nbl7msf/aP/7sa3XaHXXXcNmhKQG421O3Zi/p6vw56ZQIgMbDsFM4ONAXmPoDVCuYjBK7ZAtl6GJ77+DTx8332tF59/7my93T6ulJniSNeIuS4hNKy1Le99DhHnRRwTheC9LDVpiJmJWSkiRUCko6igmEsEVLxzVW/tcMS8av3Gjctec/sdPa+74w6uXphB1Ncri48/Tb5Wh/Ue3nlorSAE5O0UxYF+jL79zdIuxDRz8CB6wLhw8BAOf+chv+GmGzlbNjr7Ux/8wH8r9vQcbdRqF3LvayLSUs6lmbWZY3ZLoemlUdGSFiz5ACp0iM4WYAZUEVBpuaxNCDokiQlaG6NULEAMRlJIksLUhfN0+5137qJ2qo899F1Jm01sfOMPoShEixMTgGKELIdbrIG1ho4ikA+IV67A8NveJOWrdtI9X/k7+cOPfWz2/ru+cvT0xJm9FEV7SOsj3odTubPn8yybytJ83ueu5oNrOOdazvs2Qki9SBo6j4y8T0MnVGzn1ra8tY08z2vO+wUQzZkomuUkuTA9PT3z/GOP1R79xjdkNmsXNt78Oj14/XWgPEd6fhI2yzphqwAqSVBaPg7KLUWFAnq3bZOTjz2OA1++C4W+Pmx/x1v5S3ff9dQTTz31YqlcbnrvW0LOkgvemRB07kNGJJQk4vJcACAFhC5xyGpJ+k9e4nhzgKlaVXkIqiCimdmAKBIgjrVOiLlQrVQqx06cUJdddtnyHTt3DqRZht0/+iPUOnCYsv2HILPzoN4q9GXrgChC6/hJcBxj6Idvk9LNN9BLe56nT/3GbzTvve/e/Yut1nM6SfYJ0ZF2uz2RWTvtbL7onGsE59ri0fZwGYA8eJ+TiHUiNoi4IOJExCIEJyLWwzsSWHhvIZIHkcx6n1prGz53NaXVrCkWp3Jrpw689FL7mQe+VTJGFTff+SYUq1XMv3QAxWIJ8egwqju2guMIbnIa6f5DQPA0tHUz+dxiaO1qXtCU/t5/+9TjxXJ51uZ5A2JzWDhh9ggcciJRzoknkmKeSwZgAJBG1/Tc1I2CGB17z74T76oE0Jkx2ohoSRLttY6UCpEh3VFrpcqkVG+lVBo5NzHRf+11163c8obXE2cWiw89Btdug9IMNDwIVSzCHzoGKhRQ3LAW2fgo/dmnPuE/+8lPnJ24cP65qFDY6/L8WDtNz2VZNhtEaj6EloSQIoQshJB7EusBGxyciA8i4iESLn2ISAgiIkF5T+IF8AjBgciR905ErASfuRDaztqG91IvlEsLjVZr8cnvPIiDzz9XGlu5wmy841ZwsYj8xBmY/l5AKeQT5wHnkZ08g9aZCax+37tRHRykz332s83Dx45NxFE0F0JoSoB1ITh470nEw4TAmZecKEgco8sEWdKCNgB1I6AWvtck1zmgqFJRVqQj/QU24imOoRJWqsjGlLXh3iRKxmKtL4uVueLG199RKYLQfPwZMAikFPSVV0CPDME9/iyiwQEMf+D9cq6+QP/x539+4cknntjHSfysiBxsNNsT1rs5731dRFpibUbeZ04kF8D7QAFCQQuIFFgRqUQnOo60MXrpERtFSitFzCREHkICgZAEkuA7zPDUZYoLwUJC5pxrElEtKhVnz5w8VX/soYcKfSuWVza//U6QCOrP7oHq70G8Yhx2dg4ubYNcQDw4QGbdajx8z1fj8+fPBxNFs7lzDSeSMXmHABe6WmCZg3JOAnPQr6IFahBQjW7YmQFcAFQeRcqEoH0UGc3GKOZEGSpqZcpaqZ4kTkaTKNkQMV37oY99bOWW3VfJwsQEYX4RodGE2rkVarAP/tl9KKxZjerbflgev/sr9P986EPTk7XaM1ES72222yfSPJ8Kzi5CpCViU1ifWSIrRIEAsAgnWplSEiXkJfHexmmaFubn5gtTC/Px/OJivLi4WFhYXEia9XqUtVIdAkypWIzjOI5YgQlAEAkgCh7wEkJgwIeOKjnxPnPWNqMkrkPp5lMPPVjKZ+Z6r/qRdyPqqeL8fQ8gGR5EYeVy2LkFMAi6WIAql2THLbfQi999pDozN9cyWi8Ga1s+wEIp7/K8o51dLUgB4SSRLM9BXS1wAOnFbi+33XXAVKmwD4FjEYVIFJyPEEVRRCohpYpG675CobDS1hs7fvrf/fLqHbfcIvN//XfEvRXI8jHw6BB4oA/zX/smkv5+DN5+I+75zB/Rn/3BH5xzSj0LwqFms3nOeV9z1rYYyEIIVoK4QBQAkGI2idZx8IhmF+f0Qr0ejQyNlMaGRvpH+4b6l61Y1rdsaGTABOi2EqtAaqFRry0u1mbPnj9b27vvxZmF+mJdsWn39ffkPcWKTV2W+xCs77QohUVCIPK240estNu5MSYvlkr2b//y8/ns7PTaf/0rv6p6d+9Afuos9DqD0uWbYKdnAWbM330/DbzzTvnVT30y+dAHPrB1ZqE2HSVJ3WdZ2+d5rmOVWyuWAzuOySd5zk6ES4DkAI90WppCq4DklUmX8t4giiKjdUJExUTrsjKmJ9J6qFyprLOt1nVvfPOd1//sz/58dPar94tMz5EZHkDhhmtBISB//Fno8VGUtl+Ov/7TPw1/++UvHo9KpeezLDvazrIL4v2iDaFNVnIJuROiTpGK2RTjOFmsN/XMzExhoFweuXbX1etef8cdW4ccrxwYH+/rHehLEmFIrYELew5g6PKNMMUEQSnUzk+iFVyQlcOzx48eO7t3//5jz+3be3DPi3tO9/X2tas9PdYG285tNwXuMFtLpzmUaKUq2pihcqmyul2v79i59fItH/njP4rMQh3zX/0GSls2wgz2o3noGLJTE4jGR1G5eqc88vhj9IlPfWI/G/NwrdF4Obf2gji3YL2v2zxvOq1TqtczYbZBKRvX694Crgk4WgUklyZdWQi66H0klUqsyBUMTEkrVVVR1F9MkhVJFO0arFRu+8RffmGg2s5l8sv3kBcBC5Bs3wI5NwnT14vef/E2+dpnP0u//9v/5XChWnmq2Wwfty6fdtbXPEJbnMskBIeuqSnEccGJFCfOni/u3nT5hrf88Buv2r7zysuW9Q8MFT1w6luPYn7iPFRkkC3UgndeXG4RnIM2Bio2JCFQVCnR8t3b0bN8HNxfxckDB7Pj7YWX/+aeux5/8oVnD5dL1YXegd7U5nnLdX4/KWYNrQ0DBaV1WSs1WC1XV7aa9d03XP/abR/6zGdUtvcl1B5+HNGalWgfPwUSQd5sAT0VrPq5f4mP/dzPZQ89/NDjOo4fr7fqx5wNM97axdS5xlJekOZ57pWyl+YFaj0QvdL2hzg2miiKwQkrVdRaV7UxA6VSaV1ot6/54M//29VXXHedzN31NSIfOoVLZqiFOnRfL/re/VZ5+r776NP/+T+f40LxqVbaPJJlbso7WwvetRFCJiF4AFDMJomLlQvnz1ciVut/5d/8/Ft/9id/6u3LZtprkmZamnz8eTl630OhMT3bmXgDoTQ8wATw8LpVPLhmJRf7e9nanKJSiUgkXNhzIJx/8WWZO3AEdmLKXH3j60ZvfeMP77pq25Vrmu22vHhg30K1WmUGyIXgQ6fDE0gkeCAQkXfO5qVKJT959Egpm50dvPr974OdmcXMY09BxREkePgQYIhRWrlc1u++Uj/+jW+UrPdzIciiF2mL946JbHAuOBOCynzIicKleYEaAqL0ksgnDsFQUUXsKWatC2y4rFj3lkulZS7Lrrhy55VX/tRHPmLajzyB7OQZCgB87mBzi6zdwujb3yQnTp2gj//KL8+lwFOZzQ/a3E56Z2vifUtE8tAhPkVKFRWp6oWpC/0/8o533/rhX/q1f3Hz7ms3zO95mSeefiFMHzgiSikMb9usCsUiL7/5Wuq/bieZ9SvyRQ5zrYHSols50orWrXTUU8rj8UHe/Mbb9Njlm9i3U86aLQrehXNP7xVuZ7x9967BXes27hofHOn/7vPPTpPAF4tl9s5aEpEQKBCJBCCAyHvnXKFczfc9/1ypp1jsu2zDRskmpymOY0gQEACtFNzUNI3cerP4RrP07BOP20KpNJPneT0AGUJwHnAk7JcioqW8wAFCW4CyAXS7XNYcghFj4iXbH2tdMVr3xUkyXioWL49CuO3j/+N/bNy0ao1Mff6LFEKAz3MEEXjvUbxsg/ixIfqt//wfa2fOnXtSmPe22u0z3vuFYG1LRLIl4hdNUm63sworrPr1D/70u7YPLrssShKceeTpUD83SSqOsOUtr6fSxtWYaiy2X9qz5/Aze/funWnWFs+cPj0/1ajPNhYXnFirenp6omK5wn09vb3bL9u8bvvOnWv7cywbHRgcX7FqFY5951FM7jkQdBRBJRFt/4l3077JiXMf/S8fvevImdP7xsZHG+1msyFEXqCINUVQqqCVqiZJMlqIk02Spdd96P/+rRXX3nq7TH/+byhkOZy1YK3BIqi+5mrhHZfTv/+xH5s/cPDgA5752Xajfdq7bM6FrOZyaTjtU27YrMFsC0rZtFbzqgdICFC5MaooosEcKaLYaF1g5rLSurdcKCxLm83tb37b23fcsnO3Pnv3vWQbTUgIYK1hlEZ59SoMvPcd9Dd//ufukQcf3BMVy3tb7daE9X4hdBKrXC4hfqPRqJZjs+m3P/xbP37LDTevOfyVb4SzTz6PpKeKTW//Ia6sXUEvTk4c/dJD3/zWp//w9+/5wr1f+daLRw/tnzh1+kTLZ+e0C/OFUrJQKlYWrLi5rN2cnZ6dnnri2WeP3P3A1/d8+5nHn5mYnz1V7O2prH3tNQNFD7bewdaaWDhzVq647trqzbfdvr3Rarrn9+w939s/IFmeWSYRIQpgBomEAARmcj6AL0ycGbvpHW+PY2MkO3mGvAjEByitYWdmqbJ2LUpxXHjiscdSbfS0dbYW4DMvygrgSJR3zMF47x0gpTwX1QskXKmopZqPNiYipWKjVNEYU1bGDCRRtK5aKFzzsx/+yFC1ncninn1ExkApBa01wIzBt/6wHHjhefrj3/mvZ3Wh9Gy73TzhnJtDCE1yLgtdh5dEUanebFbHx0c2f/Kj//Unt6/dOLz3818O9RMTNHrVFbT1x95Jpxvz85//zv33/PYf/cEX97z44l5TjM4N9vYulpKkESdRQ0SaLqCZubyVubwNT+2gKI2Y076e/nygvzeNo2Lr4LGj5++69559Bw4dPFru74uvfcedY70rl9Hk8y9hcu8BDIwM66vWX7alEVz+6LNPToyOjFCaZTmLBAIkMAuJIIiEQrFAU2fPVaIQRna++53ITpyk9vQMiAjEhJDnmN/3kqx//W104MCB5OzpMzPK6LngQtOLWHHOWhFvQvCZ9yLdxEwtB4p5FCmEoCNm44hiDSRRZziqUiyVxlyeX3H1Nddsu/P9P2bqTzwDzm1nVFwEigg9r7katHYVferXf7199vy55wLhYDvLppy1DXSGnxwARCoqtrJ2Zc2ylVt/8/3/+l+NeN3z8le+LvncAo1ds4NooCfc/cR3H/nwx37rr5997rnnli9bNl8qJYsuz2vtLGta79uZSC7O5SKddJ9EvIj34px3zM65PLdZlrng0koxsX0D/dnExPnJrz7+0IFGo2Z33XjD2rHVq/SZJ57F7EuHQSB5/Y+/d9P5MxPt51/ad36wb0Css3kAPHcazCJEEBHExSIfP3Bg6JrXva5SjROZ2/sSxZUyxAek7TaImYZuuRHtViN5+tFH23EhmcytXZQQMgrBsvfORuL1Jc5YDVarRdstuoUCGxUoZqUKSuuSjqLeYhyvVs7tev/P/Myylf1DWHjsKRIIvO043mathp7NG3H/1+8PX/3K3x00xeKeRrs9EaxdDCJtCiEXQBRRFJm4N63VV/72R37rJzcOjva/+BdfDlGpRJe9580UbV7jP/3Fz3/pU3/x2a+MDw5PFkulhXq7Me/yvJUDGbx3JOJ9CEGAIJ0hlIuPjvcMQYmEEEJwRN46Z13qMlOM7PDAkDz+9FOnXti/78zq8WUrNm3fVkUcYeHwcRpcu4qvuenGjQcPH5w5PXnuQiEqeCfeikgAc2fyNwRExqDZbOvZiYmxa66+2sTEQllGIgJiRsQKURzL2K6d9PgD39SNdvuCIMw651sByB1gSdh7pbzx3nsi4SBCxe5MvpJIkVJaK2WIKI6Uqtg8H1m9du3oVTfdhNaL+4VC6EwqdKt4Q1duk7yngnu//KVZiqKDaZ6fD97XPZBRCDYAQUS4WCiVTp05Xf3ln/mFt+6+fNvI8UeeCiJCy19zJdWLpvWLv/qLf/a1r9/37a1r1i+2Wu3pZjudh0jbe59r750n8g4I9IPna4Q66X3wRF577+C9zTmkeZo26vWF6eUrxmePnTr+3M989Df/4KjKT2x+2w9RcWxYDv7t16THk/nQT/3su8qiVnqgoIgMAIG1VpzLRKTZbrWm43LxxDOPPzZx0uUYvPmGrh9UYGaQVqgfOEj9wyO45obX9WfN5vIoSnpIqVgRRaSCUZ3JQfbdnQheWpIwIWbVnVbWzEYrxDpJemyajt5wxx29MSksvnyIlpoWJopQqJQxcMuN9NLJY5g4O3FWa30uz/OFEEKbRPKlRKsYx8mZs+fiH33L265/+xvv3HHkvgdD7dhpWn79VZhrt9q/+pFf/9MXDh16fHRsfH6xNj+bi214Dpn8AMILQK/2uJQZS4xQ3nvPnDuRVm2xOVdKSvO9/X1nf+6Xf/HPXjh6cGrDHTdyOr+IfZ/7Uiidna384s/8/NsnJ8/1FpKkzCIciAJErPc+dR5159xk7sOZ73zlLouxETKDA4DvjM0IAW5+EeHkGbn1ne8wPeXyOJj7DXMRzMYEpb2IciIqAjiIEAeA4g432IsoUkoLkVEqKpBzfQODg2O7r9huJr94tzSmZuCsAysGiSAeHRFUSnjgi19qu4Cz1rk571wzOMklz13ojO3pdpoXLtu4YcO7rrvlTUf/6h6ZfGYPjb92t6x68y30N88+ct9TLz733MjI4OJiszZrQ2iD2SrnvAc8fW9NiHRnNL0z/KXEUPdhlBjWndcVoDTA0hlsEQ945ZwX55xwSFutdo3g5+Ji6fRH/st//vMDRw/PrbvjdXBpTgszc+G2W27b+vrrb7pmanquYJIkJkB8CC6I5CHYdpZlC7qQTDz96KMzU2fPoGfHFZK32wg+IPgAYsLis89jVaUHG7dsGcpbrYEojotMFJFSmrVWOorYd8f2eWk3yxmjWGtFSmnFHCmti87awZUrV46s3rEdRikUyyWw4s74HzN6r9mFowf246W9eybjYnIuy/OaABkFax2zE4CSqFCcnpoqv/MNb7xly87thcUz56UwOoS1t76W//ZLf/v8X3zxCw+uXbmmWa/V5kMIKZgtOxdct2ktAClAOS0aKhhWKo48JxS4kBAVE6IiPBWN5wIHlUAF47UoJaJ0t9DoOitJPjjnO0zIa0kxWTh9+vRLf/y1L/1dz/VXYnTXFVg8fBwyM4+feP+P32GYhpVHIgAv7RgEkdx63yDmyanp6ZPf/eYDgaplajXqAAHBOWR5jvMv7CXUGtiya1dPyO2wZl1WzAbMhkPQQYR9HHdM0NKqkBZhJaI0By1ExhhTCrkbXL9lS48mBVerERsDiCBttbAwN4fW4iI9+LV77WK9fjKEMO29b4au6SFAdAi6labR6tHxla+5+rorzu/ZL67dRhLHePiBB85/8s/+5Iurlq9cqDVrC69GfA2w0h2tVEHFynNREZVIU0UrVVVKV5XSVa11VWuqMFBSFJWM5wKU6jACUNIZp5clJgQOWaPdWBgfG28/+NRjex741jdfXHPza4jiCEe/8bBsW7Nh6J23/dDuiZlJneg4IkAkBEch2BBCavN8jo059cg3vj47f/48+tevkziOAWLYPEehWERcKsumrVdEhSQeYUVVKBVrEc1aKxWCirtrVp3luDjm0GGEYlFKERlmLhnNg5dt324wNw/fShFEEIJAvEdxZFhQKePlF/cukDHnbZ4vikiGYJ3rVjcLSRKdvXDWvO+977t21cBwceLx56Sychmtfvsb6L5nH/92vdackIBF71zLvQrxvRalgorgfYGBEmtdVpHqMdr0JwU9nMRmLImTsVIhGtZaD5pI9WqFCmsqGQ4FFVTslVw0SbazjBeEyHEIWbPRXBwZHl740y/99b2HDx9uJsUiNc9OyrEv3ovX7rrq6mKxPEAhxCzCQuR9ZxIjz6xt6CiaPX3s+OxCtYSRXTsA70FMMCZCUiwiPXES6zZuxED/wEBwrkpKxZ5ZUwiqa+45AYhFhOLu4pvSmsFBE1EkIZRL5XJlzfr15M5dEEA6Hl8pFAtFjO3cjnkSTJw6VdNRNG+9b3rnLAI5Igoswnnm9NoVa0e294/uOvhXd8M2W1h/2w10dPLszLcefOjFseHhtJE1GyD6gcRnDok2XNSxrmjNg5U4WlYuJutIwmZn8yvyLN1qfb45jqN11UJxhTFqmJXqIaXLmqgQB77IhCVzxM4Fy+xS224XdFw/eOLY4Xu/9Y2H1995O+kkRqvZkst3Xrnsqssu37TYqhvNrLta4L1zNoTQBlGt2W7NH9yzRzA8RODOyCNRd5j4wiT6e3sxtnJFxeZ5j2FOiLs7cFqzxCAnwpx0I4ggwhSCCqKUNibK0rS4bOXK8rIVK1E7eRpZmsHnFtpokGLo0WE6tHcParXaAjPXfQhZdzUokIdoZj23sGB279i2ce2mTdX61IyYaplCIcbX7r/voXramhT4lg8hD875S21+0MI6KKOYY0VcMKx6YuaRcjFZk7XTK6Sd3rhxdPmbbrh8+1tu2r7jrVeuWX9nCXRLs17bVYjMhlISLdPMvUpTkZljLSoKWviVTCDmPHVZc7jc0/7uvhf2NnsK2cCGNZxOz4WSC7j+musuX1hYSCKTmK5TDxLIBxHrnWt4odlDe19M0VOBLpfEphlC8AAR8rkFMCtsuGJb0Vlb1VonYNL+4gZoxAKQXtrPjY1hUcIswlqpKE3T0srVa8rZiwcwdeBlaG0QdQdbdakEjI3iyBf259a5GXauGURyEDkm8jmAkjG6mTaTLZs2r0tIwWc2FAsFtf/Z5+bue+jbT48MD7ebadoSIqeIQuhGOxpgElESQkQKiWJVjYwZjoxambfaW26/+uodr7/t1pEtW7dSsVyC5DnyVhunJ86uf/TJJ+tf+9a3Dy76fE8pjkwzyyEURJEPISgfxIt0V1iXHHNuJestl7OXDu0/c/DwoZO7Lt+46cxjz2Hx2Glcc+21lw1U+vpy5xbEgYKmwBQcObHO+7aK9NzJI0cXc+8KOQRZs4m43Nlf8FlO+ZHjWL1yZaSVKhNRzKKUgmMB2IqQJCAdREgioQ5XFJNiBeYI3pfG16yJi6MjqJQrCEzwuUXWasErltb5c3Ti6JEaaz1rvW8tSb90CRlEVKJ16fItW1Y1z00hrzdw+dvegD35wvmJyXPz61esSNMs5CoEb7tTAkvSr4I2SlHEpIoq4gGj1Sp2YfcvvO9Hr37L298SI4ngRMRHBhIbkGFs6N+CDddeVblq166rPvGZz1ROzcxIITIuDbm1gZ0WcbmGNx7BdZM2ck5EKZc7l4J54ZkX9+xdtTLfpBJDE8/tRdluHLxyx/axJ1544WS1XObUB6cMBaHgnXNpIUkWJqcnZ48+/uRoj/eIuiP1WZqiXa+D9+7D6JplnBQKBRdCpIiUVYrFuW7e0pkUBBBDOnABHJgVExlFqmgio7mziUJEhBA8Wo0G2o0GFs5fwNTUVJ2VaoRug4WJfPAUYgVqNBq4bMPmwX5RY+f2vISkp4Li8lHsf+mlEwR0oiUiv5TBLsX6SoQRgmGiWBlUEm1GJbNX/My/eM81b3n/e+OWeGm2WnB5TsFaYq2J44TaeU6t2oJsvf5a+Y2f+7nLRirV3YCMGa17iSmGUoZF1CsTtkDk87yd9fcO5I8+9ujLbnwwG1izihfOnA/VchVr1q4bbbbqmpViAknwPkiniWOVUu3a3Hx9AQHju6+kODJgxZ3pOqXRt2wcSbUKBhIwxySiWIRZd5bOgwjxxc3zTrxNprMPYJTWhf6hYYNW2ik9SEe2kzjG2JbNSNasRN5qOWLOvPdOiHzwPgAOSilaWGxg86bNAzg/G82fOitJfy9Pzc6EF/bvO9pTKOe5tbknCvYVGS4JlFZKE3NcNFFPu9VedvPu3dvf+CPvidI8FVZMqjs6GJyDBA82GioyYIAa83NYt2s7fvTOO7faVromik2vAhUUB0OidNAd+IMlX0DWigvBRlq7yZmphvSWW8X+XmhWUhnow3D/4LANIdLMamknORAFhOCks/rqc+dASdJdnSJorVHu7YFrtqSnWkWlUi165yJorTu/25ABqBO4doEvTHcDPYgwiLRWZApJQpKmFzdVlNFISiXoJKG5ySm0Wy3LzJ2ZG+8vSnIQYRbR2qikb80qmDiSrN6giZcONCemJs8nxdg77x079/0lBi0k0AwWrRQlRFRJmFfefuvNg4gjQfB0cQcJgIRwcUVp6TWlNdk8lxte+5po/bIV6/Pc9hqlCwhsGGCR758I547/CSYxfm5xsblYq9UKA31wWQq7UMfI2GgfARoKILglsI/QLVF4CT6fnZ5yiCMwMULohKMCwKcZIqURRVFMQMToLBhcCrPAFz/80vY5M0FEaWNU3/AwfJohbbVgsxzMChICdKkIJwKb5zmYXejM8YjvOjilNWXB8vDg4JAWgU9zqYwMYezqnRTyDAztfWcEBa+s77AIM8CKyaR5Xlozvnxk88aN5NpNIHSqjqx0J9xDRwuCtVjasGGtEBSjMjKEnZsvG8va7V4TqZgUFCtRGheF7fuYIJ5ChtA8d/LUhYWTZwClpT09h75CqT/WWsN3kVoAwHuhEEIQcS6Edp7lDpUyWs2GZO32RZHyaYZStYJKb49yzmli/n56L+UBrywsivfMxkBaLcwcPYp2BwYGAunWfgVTZ85Ibm0KIkcBAqKLkswi5AHoONIUAOccklIR9UYjnZtfsBxHRM79vaqmSLewJsxMrL33cX9vTykpxHB5Z1mKTQRS3I23Oz/UYYDvqDAzSBvAGAwNDRYJKDGRIREl0N9XtPt+rAkEAfxCo9aqLhuFjjSmXj6C7Py0JKWKWOd4yW+gM9wvEPEgyuZmpm3j5Em0mg1wZ1weAODaLbi5BbDWnR94FZQX/eobYgwCmLVBpb8frr8fQQQ2y9Fu1KGOH0OmASF2FIKQIrl0/SwQCTEHnTo5/8JLnQEcAZoLC3mWZ7ZUKiH/QduB+ntbVJ2UBry0L6aMARvdsf2dPdWOeZTQVebQWdjragcBBAKL8D9qH1pC4NJAf1zo74VtZ+hftwrN0ZI0Fxepv1K9uGLnL1ktIiJyeU7J8BAGRsc6dEozNGp1SL0ONT0DYg4i8qq85x/4ZrwHJRHi/r7Oj3U5q4jQv2YtVmzdQoYpCURKRAgipC7lcAhQkVYDG9cgSmLMnZ5AmKuZnsFB7bLsVSWRCALXRT4R8sTK1pqN1OWd7RXurqFKCAA6xpy1htIGHR9JF987nMPiYi0TSDuIuEAISzb80t+ZX6J9AGhkaLjkcwuIICok3d/1/aZSLckHkYJIMjQ2ZnSx2HlL1LH/zISBlSvQs3kjvLVg7sDo/D0GLL249BxCCEzK53ke5qenwVF0cZdJKYVKXx8oz8FBYKKoQJCuel9CUOckYebz87ML8dgQiIlMTwXLr9jSO1goDWTOk1KKX62hwkAI8MEGawtR3Dp+dmLq6PET0MUiggjEOYhznZ4YEVhpsIk6sRsA8QHkHbK5ebxw6OWpOIoXvPeZePLeITiQXBp5RV2iMhybxNDi8dNhav8hQCvoQoK5emMmR8hJX0I8pYiYGUSamSOtNUu92fmfRMDMKJbLiMtl1BcW0ajVRGntJYRwKb07n7fd/h4RvA+dqCDY4EKapim4kICIv7fiyYy81ZK+/n6USpU4OK+JmQWq2xjR5D1QKJRl4vTpuTR4JL1VtvWmFLUxK1au7EvbLUVKqaA1f19c7kgCkZdATkQygdQa1p755re/vQjrKTgnPs8vduS6IgRiArqS6rIMRhs89tiT7tDJ00ejOF6w3rdBwSoi3xVQfH/oK8qHoMuqUBkcGx5MeqtgYjTOTcLW6ymYcyYKgMZS2YY70aJiwAyNjWsCYLMMeZqBFHcYEcdwENgss0RkQ0AI3odLNYGpU6a9GI93W4jWBteemZrKUS4jz1Lkabb0dgHrYLSB1koJYJhIMwtzV6pzCiEpxv789MxcvdHMRQR5uy2qlWGwt68ndZmOmY2S749IOomRCyBvRSRr5/liqVg6/c3HH9/33Xu+GmJjyGW5BB9A0jFz4j2C8wjOwVknxSSRycPH6C++8pWDYtRR68KceNeiQDaQ92S/l/h1Mm/NRindzjK9YfmK8VXrN47b3EFFmpMVozh1/tyMBlwnxwGUSAeniFlRgNEm0pxlNLvvJdQW5hG8B3U/kikWaH5uDo16o0VaWwTnqNPmFAtI1tF4IFuKh4lCCCEQw3of2s45356eQm1hXrphEEIImDt5Cv7EKQyMjSYhz4ukTEzMSkRYKSFyEKOUn1ycnZ06fmKxUK3AWyeTjz6Ly9es2xSAkiETk4i+tJ1ou5mp8+SChMyHUM9ye1602vvJP/3z5x+9535fSoqURJGAIN55cWkqrt0WRSTlYonOHTpG//lTv3fs1Oz0U0brs2meLViRzIVgpVOrumjUlzLvyBSi+YUFvfvqa1b3RYmaO3Yi9K1ewbxueXhu355TfT09cHlnlJIVmJViJoogoVgsl6rDQ8OQ3KJQrkBpfTE64ySG8x7W5m0AmRD5pUSOOqhewkzUAbj7Xq3ci/WWtEonT55y1NODwZWrUCyVQEzI0gzNxUX0btiAtRs29njv+41RBQhpEu7UugkSx3E4d/ZsfTbhiXVvuBkhs9A9FezYvXvLeP/geBZ8AqVM0JqXtIAAYUcB7G0IIRPvmqnNZ5yXE83gnvj4f/+TR//403+4MHHkOCXCVIxiSsCUeKH6uSn66l9/Kf3Vj35s7/4zpx6KTHy8kWaTABoiIQWRDQ4XNX2p7gQRrbQq5ECyqtK7/MJDTyKrN2Vg7Sqcm7wwe+DA/guVco9k3gsr4SCsPAWttI69dz1Dg0MDa3dsR7G3V8qVCkwcwVuHeq2G+uQUzh06FFLnmgjIINJJWLv2HwA0A4Kcgo87yzWG2bsQcqN18/TJk81o9YpKaWQYrbPnukkQo5JUSYlg7aZNBcNqiJlLpCgiL4q9MINCbq2rlkrZtx/8zr4btu/eWV0xxgunJmTzLdeVbrnxlsv+9p6vHB8eHEwaaTOXiy61U6VkIu8D58LMikCtPEMSR46Vav7lN75+9oHHH1+7Zd26scH+/pIiQq3RyA6eODF5YvLCyThJTmkdnW9k6VQIYTE4aQXhzJF3+u9VXbVSbOIsbxfWjS9fvfPKK7fl+06AiFEeHcJz506cnm015nuHhh1pCIswKaWUsI60Tmya9q1ev74ascLMmbOQLo4FCChUqtJ78w008fnPZTbP6yqOM+u9D90hA0UUQpoGnXbgGYUsQjCdtNx6n5WSpDlx6mTj3OnTGB4bRevMBIgZJoqhCLCnzshlW7dSpVIeaIdQVeh0fFhEeRLvQnADfX3+ieeePnpuYaY+uGVD5fg3vuvDhVl19eatO//iy3/9SGRMptoqtYq88V6WqpTKkffa5wggOAYRSZpbZ9k3C4XibN3b4w/ueb4SfCgAgBCyQhw3SuXKYp7ni1nerjmPBkTaEkLqOOTK08Wqa6fho1mFoAvluHhmYqL4K//q52/YsmlzzwuP7AmcRDx/YRIvPP/sgShJmj5Y24H6AFMH2y5SWpedD32bdmxPKLfwrRaFEAAQkiRBMjwEKhZweN++tjGm4TotV8chBCYKOTKhpTA0A8QRBU8uIAQXvM+JuVFbrC2eOn4c0fIxAvGlcQPa585j+dq1GFu+vOqsrepIFZjIkOqEpJ2JCJNfmJk5/+K+F18KjRZUEtFLX75XNvcMX/bWN9551YWpyWKxFJe0iPFav6JrRcGzz0IIqbe2GYJf9N5PN7L0TJrlR0yU7C9WSnuKldKeQrG834OONFqt0y2XT7oQ5gNc04m0Mw6Z8t8bbVlyvBSCZjYJOSn1l3tHb7n5ll0Xnn8JtZMT2PzW11NtWf/MPd/6xktjQ0M+t9Z2d5EViLRiTiBSLZaKfRs2bOTWSwekMb+APMs7QwsiiIcHsVhbxNlTp5o6iure2gwhuOCc984FlXdQGbkDWpoJEwXl2Quz78z0oJE5O3PoxRctRoaByCBrtTuJCTNaF6bgjxzH2rXrq8HaIaN1lZWKJLBh6ay/Zi7L+gf6Wvfcc/dT0RUb/Pg1O6k9v4ih8TF+31ve+SYOYVzruMpsEupOCyw55M44CfnAPnMqtHMrTedd3dkwb52bbaf5hVY7O9dqZ+earfR8nudTmfXz3lMtOGm6EFqe/d8jfne0RXHguFoq9Z66cKH8njfe+Tqz/3jv0fsflMqqcapuXIOv3n/fE41Wa0Yz29BtsYJZs9aRVqrs83xw2cqVw6PlCiaffQGdagyBVQfLqLh8GU4eP4aZmel5Nqbmvc+Yghdmr7pl+BwI3CYSTjvgpp7Ii/cuiFgXXIOUmjr88oFa3myg2agLpPNLrHNYmDhL6Zlzcuvb35YU43gVKzWomEtKa6OYtQCUidieatU+eWDfkaePvnxg9Y3XUXGwT048+Jjs2nrFyI+/98duPHbqeKFaKvUyc0Jaa3VJUueA4B15eLZBhdRJaHmRpnNSt87VnXc1513NOVdzTuoBaLiQt3IOKTxZ5ejibNES8b1SSkKISqViZX5+rvKabduu+fH3/9ht0FpCO5WVr7kax86frd9z/73Pj46N5GmaZl3p14rIKKWSOI57g3Mrr77+tQODW7ei0ttHpWr1Yh2IjAHGR+nlvXtdO02nJYR68D53gVxwzjuikC1BKl/EUs7zEJzz4r1DCDbPspaOorlTx49Pnz9xAsM7tqFUKUMZAwkBJo5AEGy96ipctmXLCptly0wUVQmIQWRYRBEgWZalI8PDzT/673/8zbO1uXTFjdfS4rHTOP3g4/LDW6+8+aZrXnPN3PxcT0+h3EtEF5mwZI6Whqu0IwfPNnifWRXaUNLyElpeQsspaVkV2oF9SoFz7eniRN2lQ11eKRUHjpMkqYhINSkUVv76r3347WUHPbX3AFSpAJ+m9O0Hv/3ofKsxAahUiPyS9BNRpIhKAgz3lCsrb7nzzcodPCxufgGsFQBB2myh2WxKa+IsDr64ryZEF7xz9aVxHU/kmSioLOtAJmuisISlrIi8Ze98CNaHkHKk56enpib3HTsaqre8jiiKOngPxEjKZaQnThO3UtzypjeXlQsrjTEDxKbIWkeqwwT2IdgoidpHTp889Hdfv/e7WmnSlaKcfOBRFBt58lsf+siPDff0bV2o13vKhXIveUo6Mz3f8wlLOYIHfCBywZGznqz1nFvPuXiywXVe98D3jTJ2Ha4ipXQUONGJrsRRMnB++sLwL77n/e8ca/mB/X/1lQCB7P6ZH+f9rbkTf/z5P//WsvHRVp610iXp7062JVEc99h2e/TK11w3uHLTZWjse5nQ7YIRMyKjsewNt2JKHA7s2TsZFYvTaZ43SSRfAo511IFPTokCcxfA2lIWPJEPnjuLzEDq0nyRtL7w4N331BwExTUrBd1hVGKG5Dmylw7I9W/8YYyOjy4L3o/Gse4BkIgxhoS1B5C2260VK1e1Pvv5P//6vnOnTlzzsx/g0tiwXHjpoIxExcIn/p/fef9AT++Gmbnpal9vT79mLqoQIqeUVh20Lnq1utErH69SNFNea9WJ7zgpFAs9RkUDZ0+fHv+vH/6PP/7Dt73higNfvjfkiw3a9PY30Pms1fqv/+MP7yr19MzluW+HrvQrItPdmShHWg8pYMUNN91SsEdPoHbqNPJu8c5EEZLBASQ7ttHD3/6Wm5ufPcfMcxJCK4SQO/ZWEXmdk18CFFfDSVJIRShxYB9DEYvSijULGSGKiqVScX5qanTzFVcMrt68BY0Dhyj4gBB8ZzOk3qBSbw8Wm81k39697aRQWLDONUMIFgyPDoxwoOCDVibsPXV0Ztfuq7ZuunpX4cJz+zB/4gxWrVlT2r563eYL7VZzz769i6PDo4YgAVZEFMErRSqEpRSW/le1ZVlqq2qtmEizSGSMKVWr5b7FhbmKh6z+9H/5xE+9/oabLjv18FOhdvw0D1+5Vfp2beWP/s7H79p7+NCz/T3lRttmbSICMxthLkRal5M4HvPWXb512/btb3vTm6Ppe74utt0mpRS0MaAQUN26RbLeCv3P3/mduXra3mOtPZ56P++sbTqPtgCZk7blwE6IghrNssTHMYsIR9CsoBR70aSUEWYdGRPnWdrD3q+4/l3v1O2jJ9C8MAllOrhurelZZLWa7P6J9/MLjzxanZudqyulFgW+HYJ47tSWJAA+SSKanplt7n3hudmb73j95T3Vqjn32LOY3HsAK9auKb35J96/Q1mXfOfJx84apaXS02MUiZI8IDAIzKSUIg6BVAfXgly3p80AQUSRMYqIDIuKIlbFUqnS43LbN3Hu7OBVO6/a/Ws/8oH3bu0ZXnns24+GuRcP8uCOLWFw9XL+q2/d+/BffOWu+5ePjdcb7WYDREExazEmVsxFHUUDhTjZEBFd/Uu/9ZtDqzZukvzlI8ToFAO1MSCt0XvHzfToQw/ivrvuOqILyd5mlp311tbEuRaxSy35nFvetZm9YQ6qDMQqilgDFIxhUooDkVKdiocOQJQkSbIwPTVy/ete10uTU+LmFykuFuCdQwgCYwz1X7NbBgYGkke+9YCJkmQud76BEPLAfBFYwzrnquUqn52cnDt0/NjMVZu27Fh++WWc1uoyd/gEyj1Vvu0td65bOzC8YuLChWz/kUM5hFRPtRoVTKw1WHeAzMGdphmzYlbSsdHGRJFRogqFOCnFcdxj87w6MXmusmz58g2/+m9+/l0//VP/+s5Riqr7/vpusfUmrb3zdiy/9TX859/86rd//0//593jy5YttLN6HUIeUIoURax10SjVWy6Xl+WN+o4fetObLnvjBz9IC3ffT35+HqQYIQT4LENh2ZgkV26jP/vEJ5tnzk4854HDubUz4lwjt7aFQCmc2CwER8wubjS8GgBikySUilBsLYcYzB4MZq2U0hSCiuM4qtXrpYLIyte84x0KCzVIq92xzMzQISDU6rTuzT+M84cPVw4dOtgqFIuLztoUgKMQfLdlGbzLbbXaI0eOH5u5UJ+fv+q2W9dtes3VSe38pEw+tQeNqRmMihl580+8/+rXXH31usXFGr108mjz3Oy0trmNoiguFKM4jmKTFEyhmJi4oFkVTaRLzknZuqw0PTdbri/WRjauXbf5vW9+6y0fuO1N737d1detnX5qDx3/5qMCEdn8njdztG45ffLTn7r/Tz7/uXuXL1+x0M5adQR4gWKlybBSRcNcSeJ4BCIbl48v2/kr/+2TJT52ShrP7yVh7iAyhgDnHIob1uHIqRP011/4/FFR5oV2lp4Jzi1475tOpC1EmROx1EFx8VGeBzUERCbL+FIzFJRiDaggorpNBxXFcXzuzJnh6+58U+/g6tXSOniEOnidAjYGbnYehbFRWbdrp3r0vvuKufcNZm47J1mAdPatAodAErzLXaWnIgePHpv8zoPfOrV6zZrRq3/ojv6ZQ8dQO3JSauenROeOd1x91dC1u6/adeXyNZe99uab1/UVS4P1RiOabdf1wvRCdbo2W5ytL5ZSm5dCZoeH+vtXrVy+ctWdt9xx/f/1Mz//9h956zve8NqtOzbNPvRMfPSbD4f66XMY2LoRo5s38iL59Pf/5nNf+cLffemBNWvW1ptps9YdNSFltIbWBa11xRgzXCwW17ks2/3j73v/snX9Q5h+4CHyWdadFDEwrNB/zW6p3nIDffo//af6yTOnnyXC4TzLJnNrGz6ElncuC8rlqp3bNrOPlfKtLAu0BShfClNQ8D5GJYpiy0VEUSkyptcYM1gul9f6NH3tLTff8rp//4d/GNW+9g20Xz4C152FNMZA4giFDWvloG3Tx3/j1ydEmyfSduvl1Nrzzvua975NVvLOeKVwKSqUcu/K8zMzQ//2g//6jlvXb71p2epVfPrpFzD1wv6gIoPi6DBrEax5/Y2Qaglnz51rnT9yfLZvy3qZmZluBet8NjUrq7ZuGSgmhd6EOG488xJXR4ZQuzCNmYNHgrcOleVjWHvbDWzGh/DIM0++/Ad/8pmvnjh//sjw0FC73aw1OngVCmzYkFIJE1W0MUPVcnV9Wl+87t3v+9GNP/7v/h2d/e9/jmxqFqZQgDYKWhuocgmDH3iffOOv/4o++bGPvmjK5e/U6vWXbZZNWefmM+fqItJi57Isz7MluIIccGoloD1AUZ6Tj2MKIhxDs+toATOghIgDwKVSSZ85fnxw7cqV/etuvklaBw5R1mheDEuak1Nw1tGWH3+v9Jio5+lHHinF5VLDOdcOgCMgBBLhTsgYbHCWFdveSn9634PfOnQha5ztHRvpWb17Z9+aq7bz7OET1Dh3ITTnFsK5p/fK4rFTpBcaEZ+f7enz3DMazOAIzLA5NTlcaOYVe/SMWXjxIC2ePhsu7NkfslodfetXcbm3Sqtvv4FO+3T6d37vd7/2yT/+w7slUqcr5WojTTsOVwBWRhsoVdBEZa11f6VcXpk3m7tuvvnmLT/zsY9yfuAwwsmzUEZ3tuSjGBQCem95ndTE06f+w3+Yb+X5M3mWHbbWTlvn6j6EVnAuDUrlodVybWYXM/s0z30EBBV1gFm5AXAcx6RFKDjHEscs7BhQrJVSEOlMKDLrkwcPjt/6jnck0mhI4/BRSnp6EPIc8eYNUK02ZG6BLv8X75Rserr3hWee1pWenobrAO55kc4xGBCJdDYanXdZPjg04I8dO37hrq/d/dKL+188WRkdiYZHhgc23Hi9Ht2ykeNqheuTM1g4ORHyZiqzx07J1OHjYfrYqZC1WmHx9DnJGg3YLENUTPiyN9/Oa15/I/G65XJB+7N33X/vwx/9g09++fCJ4/tWLl+x6L1t5N6mQiSAUkorA60LiqistB6olisr0nZ729Yrtm3/97//aUMT52Xxmw9SvGwUrtlEsA4UAoob16F08w302f/0n/wzzz67l+Nob6vdPpt7vyjeN+B92wGZds7aECwp5eJGw/su0rrqBXRPJ9MkneecxzEgQoGIFWkyneUGVswchKhQSDA9NRWr3I7vvupqRQCo3gRVSkh2bYceHUK2Zz84CO1+73to6tDhvpf3v2RKPT156ECHeQChUwbsIHB7ZuetzQtxwff292dnp6bOf+mev9tzYm7m4EKwC75SQHXT2qh/1fK4Wqnwmhuv5dHLN/HY1k2slOLRzRt4/etv5JHd26h322WUGs7rg+XJbz712LOf+ex//9pnv/iX9z918KXn+nv6ZuNSoZmmrYbvoBaSYtakKEIHC6mitR7sqVZX563WjtVj4zt+5Tc+XCwLYf5r36Ti2lVI1q2CXVhENr+ALM8weNWVsv/gAfqff/D7JymJn2m3WsectbPBuYYPoWXJpR4ql3bbMndi/yjPAwF+Dgi0HojT7k2AJqALlYpi7w1CiFCpRMq5QhRFRc1cNcb0xnE8lhQKW5R1N/7mJz5x2ZW33iqz//MvCSODkEoZIIEqFOFfeAlq+RiSjevwl3/zV+Guv/zCcVMuvdDOsiM2yy4472uhg9Wfw3Z2ygidpkcHQSWO5hbqZn5+LlJAZXx4tG/HFdtGNq5dN1TqrVb7qj1DYBZqpmyM5gWXL5w9OzFzdvLC/OTM9IUDe1+arefNxsDAcF4pFvMgkluX5aHb/OnUd4xRppNoGaKyNvFguVRakzUbO7ddfvmWX/rEJ0z5zHmcueurGLruKhRGhuHnFsClIpovvYzeN71eGs7Sh37638ydnp56OITwQitNT7s8n3Uh1FLnGiGEtvI+pTzP65cAey+hq9MWIHo1pFzlvUmiKApax0RUNMaUNHPVqKi/UIxXGGO29xUKN330j/9kZNXyFTJz+DDJ4ePwUzMw1+0GG4PZu+/H0E2vRc/rb8Fdn/59fO6P/+icU+oZAQ6nzeaFPIRaCKElzmVLt12WxhwFoIiZIzZGNBmX5zw3t4h6u0ECGAKMAKSZA0KABUIM9nESuWJcDKXeSmAin1nruogl0iW86uKLGtI6ZnCBlarESTSUJIVVab125S0337Lp5z7+cVVsZzJ77zdJD/YhGh1GeuAIkDsUNq2FXrEcGB/BR3/uZ/Mnn3zySWXipxqtxnHr3LR1biF4X8/zvO21bqNez8GcL2GIpoBvAk4BorZ0TlBRA0Chc/uLTBxTDpCyliUh0qHjPhlgMDiISGSMtNuZ7H/2mYHtO68slrSGO34artkCpmdBY8MobN6A7LkXgVoD29/3HqxesbKy5/HH++v1OhXK5YvDhd1hJlJEnRVMEYAoiEiw1rvUuky8ZOVC0fYP9Nn+nv58oK83HejtbfeVe9K+nt60r7ev3dtTSeMkyVhHmctd5qy3QuIDgO4VJkNKRYo5htZFrVTVGD1YLpdWEHCZrzeu/JEPfGDDz/z2xxVOTcjcV+6jZNkYkvERtPcfAloZSARm7SpEmzfKZz78YXroO98+ZsrlZxuN+inn/az3vu6tbTqRNAC5staqEFyL2UdK+TTLfAEIeRfAVZ0CMNqFK+7pNEIuRkSdTrkm7uTFFDpjLMwACxFYqxCCT264cteK8csvRzY3j+zsOcRJgnDuAniwH2b1CmQvHoA/P4l1r7sBl69eU6q3mmOnjhztVZExUZIgeAEzUWBmAlh1MgxmEQKBiAleIF4QrMu9c9bmtvPIvHW5t9Y5a61zzgUOQUS4Uy9k6eKeaqU6dw2YC1qpslKqr1AojCVRtCFrtXatHl925U//xq+P3bb9Slp46jk0n36eiutWwwz2obnvIOz8IrzNUbx8EwrXXCnu3Hn6+t1310+dP/csRI5meT7lnasF55rO+7Z4n3ulcmm1bI3ZRcw+rtd96N6aiQEpd4Fb5VItKHW/j5MEmQglzjESInadOU1iZnS7EufPn9c/9VP/8sorN20a3n/PvTK2YxuVVq+En5mFKAVJEvDoEKAV3KHjmH78SQyOjeH1/+4XzejA4NDE4SOjszMzSaFYYBPHmoQME1iIFJRSrJQKHYB7pRQzIbAiWipDLMEV09L3YFaaRCnNBoAhpSLqXPJISKkis65EkekvFIsjhThe6fJ8c9lEu9/6nvds+rcf+1iycfPlWHzkCcw//RziZaMobViD0GghNJogEaC3isqV23DqyadRP3qMVu3c6e+/775nSauzWZbNhxAa3rmWELUDkDtrbQjBkVLONBohBS5KfwGQTUvQxacAWdKC/s68JMVZRiGOl6bd2ClFmpmDiIqiKM6zrLhifHzVT//0T//Q5PN71OGvfxO59xi75UZIKSE30AuOY2T7XoY7fhpBAmw7RTY5Dd1q47Ifej1e96Y3Jr7RHDt77PhAs17rVVqVkmIxUUoZArQwawaMdJohmjr9WE3MWinRLKSZSLOGIVKRZo6IKGbmWGmddEFHylqpahzHA+ViYVyRWmfT9uUR8/Yrt+/Y+ksf//jgbT/yI0QHj8jcV79OUqt3xu/rTfj5BZhKGfHoMJLNG1G5/SY58dB3se9zf0mtWl123n5rNDUzfeHJZ545VK5U6nme1y3QhrWZU8qqVssqpRyYfZbnPgbCQuf+mJQB+Vbn6lLn6yYAUx1HjBJALYBMktCSFnBCDCtKaa0LhUL57Nmz5X/5L//VHTvXb1j/wl9/yQ9sWEcrd2wjSCCbJBhas0bSJ56l1skzQHcMlJhBxAgzc2jvfxk9I6OyY/MWde2tt/T2L1+2rDk1s2x+amrQWVcySVJMoqhkTFzSRicKiEjriJhjZo7AOmbSETHFpExCzAWtdUEZLikdVWJj+uIkGYrjeMSwXo7g19hWa+twf/+uG2+/ffO/+tCHht/2w2+K9NGT0njqWWrtPUASAnzoTNopo0HWwc4uoLRzG8y61aifOEFRbikQMP3yoVAZ6OeRyzYVv3rPPc+Xi8WFNE3rzvt2IMqVtdaGYC2zvzTuT7tXWTd1ALzDq8LXL4Wll8LXe2MSo3USa13VUTRaiKKtf/SHn/m1ZLFeUQD1bNyA/YcPX/jqXV+eqS/Wxn7lt397YMW6dXL8U5+hyDqYYrFTPfW+A/NFBCbCwtwcxm54jVRuei21W0089dBD+O43vt44tH//9OLc3EKa5wtgNasjM6eUanggZyJHYAcR7xFAHSOkQwgaQIQQEmttVZwbMkoNViqV6rLly/tueMMP9d/whjeo4bFx4MyELD7/Iqb37CNigikWobo9Xec8fNpGeXwMI299o2Q9FfrMRz6Cwy8fmL/9zW/Or7vm2uG4ldKFw0cwvGOb/M6nPvUXX/7q3fcPDw5eaLZa85lIi71PW3l+Eb4+AXwN8AkQupeV7N874PCbAH/xlQccenpU0zlTikPkuHPA4bkjR/r/23/4v//NBz74wTsnJyZw6uzZk3d95e+efOCb3zxRLJWKpSRZP9Q/sOv/+shHRneuXY/25LQ0nn2BJLcIRHB5DladbZu0nUIzozQ4gOK61VK6ehe1zp3DfJbiQquBg8897w7t29c6ffLE7OLCwqLLc5dlWe6d5IKQCcFTQKQUx3GcFJhJl3p74vEVKwY2bLqsZ/P27fHarZejp5VB1+owcSK1F/eTnZtHdxa2g/3G3JF6IQgEobeKvss2or16Of7br38oe/b5F45D6ZdnZ6cnN27cWP4XP/Le7dsuv3zTipWr4meeeurUO9//vo+sGB8/U0/TGZG0ldfz1CtlS42GTQG/dF+sBIR3Ae63XuWAw6uermoAOqpUNLyPTLlc8CLVod7ey37/dz7x+41m49znPv+XD3/n4QePRlHUHB0eVsKcaKWGSWR9wnzle37yg2vf9pM/yVFmZeE7D1N24gzSNO2MljNDgocAiOIY8AEqiVFbWJDq6pUYvno3ob8PKBcxefQoJs+cQTQ6gqmzZ8WHEKbPnw95oxFG1qxRWmvuHxjguFSCmpzGisu3IOnvBy5MIT8/Kc2TpzH50gHSWqNQqYCM7hz26bZYlVKgIFD9vei/8Xrhjevoib+7C3/66d+bnpi8cMAUCgdbaXpOMTcWa7V8fnZWbd58+fh73/3u3ddcddVr/+wv/+J3f+9zn7tr3fh4s1GvN9p5ni0B8/2g4w0/6IzV95miEqCjLqpiZExhwbnC7Vddt3lsdHDTZ7/whaMDPT1hZGRExOfBZo5ZU8Skq4UkGTHGrM4bjW3btl6x5X2/8AvlnTfdBP/yYTl9z32ERhPFnh54EQTfJYTSIAha9QbEe5QqZbAxiAcHxHqHtNmksR3bO92nUhFQCjP7D6B//TqwCGy9Afgg80ePYXFyCqVymai7P0ZKwfrOFDV1AjkIOkcamAmlgQGUtm6W0g3X0fnTp/CFT3/aPvytB4455n3MfLzRbl9ACIve+zaYXRRF1Gg0cOjsWf/mm25avnJ8PP+ru+9+vLdYbLUajdbS+RILuFeYnu876kb/lBtiTeeinoopLM63k5k8N1etXVvJnJM0TYWVYoRgIuYYneijYnQ0WCwVlvs03xgrvvzG229f/v5f/nemeuY80gtTYi9MUz43D2KG8w7eug4AXhCIBChtOtAIANJmE41aDaViCXGxCEhnHWl+dhbiPXoHBjrrSZ0tTbSbLSitERUK37tHJh2UR1aqM27hPUIcIQ9BVtxxC9HmDbjrT/4Ed3/hC1OTMzMH42Lx5ba1Z/I8nw7O1UMILRGXemEr3jsikmKpxKfOnm0ttNvt5QMDFq1Ws8mcl5pN+8qrGZeann/SIbdLTVHbezMYx5EuFuNWmnaOLBtRFLTmELRijjiKYgBFbTpo63EUDcdxvCKt1TasGB9ff+fb3zF+07vepXp7+4BjJ2Xhxf1onj5DrXoDhVIRrHUHgcqHzry9YnjrELzr7OHGMToLh4I8TeF9gNYa2nxvhUnQOehG3AHQsFkOAVAsFUEC6P5eVLdskmjb5ZRnGZ554AF89at3L7zw7LPHTbF4SJhPtNrtSWftvHOuAaBtrU2DSCbsXXDkFLMP1nqdJD4o5dzsbNpkzhOlXF6ruX/MNb1/0inDBqCTalWl3uuoeyNYhaB91MGb4xA0lDJQIWKKEg0UtNYFaCobNn3FYnEoWL882Gzd8mXLN1zzuhuGb33r2/T6zZuBmTmc/tu7JGaFkGUkXVORZVkHIi2JuwMpHe1w1nY28BR3ThsuzQ/lna2vpFjojAmGABKBD4JGbVF616zG6G03AcvGaGZmGg/fe6889sC35g4dOXTKWns0KRZPt9N0MrV21jvX8N63ALRDnqedc7dsxTl36RFox+xDllnXzXhfaff/V/ck/6Htwe+7rHTpcZ+sXP6+87UujlX3fK0m740oFS1dUdWd9l4BROUkjnsjY4ZCCOO+3V7TU6ms3Lpz5/Atd76lsnl0HEObNgL1Bvy5C9I+ex6NiXOYO3MGlUqlkxN3EQrTVgtZlqHS2wumpfIdIU9T1OYX0DcyjEJPj5j+PhSXjSFauYJgNBYunMdZeDz4lbuzpx9+eHZyauqMaHU8iqKzufdTaZrOe+fqAWiJc6kF0pDnqbCzcPx95211lnlH5HNmb4h83Gj4V96R/D865vlqTBjsNG9UGeB2tapcCPyD7ghTCMaozmFP7myLF5RSBWIuxcZUozjuZ6KhvNUaUyJjqzZsGFu3YdPAhsu3lC/bto1XrlqFUrGE+mNPodzXB/gA22pJaKdwWYoLBw+h0teP8vAQyGjoYgGmXKbm4iJUsYDC7p2waYrzkxdwaP9Lcmj/gfaJA/vnjxx4eaqVZxeiQuEcaT2Z5flsnmWLQaTuvE/hXOekbef+TA7vrTDbwNbpnHx4lbvCzVotJJeEm5cQ3/+vzpz/Yw86042AWjJHHqBq99jPD7qkreJYW9M5Xx5pbeB9pDqHPhPqlLgTpVRBa10yOq7qSPW4VjrgXD6kgOFSqTQwOjbeu2ztmtKG9RsKY2vXmiiK1ODQEDQzegaH4C5MIi4W4SpltOs1tNMM9XoN9Xrd16emwpEjR9JTR4+0z09MLCwsLMw476dI6+m4VJoL3i9meb7oOm3DNpxLl4j+SsJ7tl7n5H2WuSWJv/Sy9tJB50vvzP+zHnR+5VXtS0+aN37AcefOjWFROsTKGqMpBBProOFV55T50llzYyICOgcUjOk4bq3LAlR8nldslpUhUmZQWWtVipMk0dqoJEmoUClro42qLS44l+WS5Zm11uZ5mjc90BaEhonjhjKmxkrVfAh1a23T5XkreN8WYIngefdKam69t98jfMfGLxE+JQqG2f9Dt+W7Dvef96T5pbvFuwC1ZJL+3nlzgLNyWQWALmWECrFWxijbvTkcBWWglAGzUSF0nokiYTZMFLFSkVIqjoyJiTlhooQAE0Q0OmulHJyj0EW0BbOw1o5EHIhcEMl8CFmwNrMhpOJ9FkRydM5f5T4EixCsC+Eiwb/nXK33ObklG/9Kwte6t+QjIFQBf75L+AiQf8o9+f9dBlw0Sa/Uhnb3/O2lZsl18TFt10foOFYuijo3iEPQS+PoUMogBE0dqBoNFs3CCsyaul2sblOFBehUooUZCvAhSBfTLXhAuDOP6iHixJMXDk689xKCc8wO3lvx3gVmF5zzgTohpdgO4CCnaXilqWEiufR+fAEIk516/sUb8m8C/G/9L+z9PycDLuYKxzuJ2kVtGOl01b7HCIBDpUJLpsmLcATw0iVuHwmrYJQSUV6LoqC0ElGsRfmglNKal4CORCnuLlpcRBu5dGJ6Ca2FvA8eEMXsvXOhi2XkFZH3XehKT+RV9yq2yik4zrxKKSw51yXCL5ka7kj43yP8/47U/7Mx4Adpw5JZcgBdqhFLMMlehOPucyTCIUnYiLCLRGmJOHRxTDtJnuHQ/d50sTYFINFC34c0YoGLDCBa2rYMnlxg29kAYqLOc54HTeQtZ0Gl39uPSLuS/o8lfAGQfyjK+f+CARd9w40Av5IRl2pE6FxpZV+tkguBlwADCyK0pBlBhJYYIt2/lyiiS4l/KebO94A+uhgMXSl0RIEoF8o6SABZRyMCtduiiUJGFBiQS4m+ZGbqXRuvOkR+VcKvBcIXO4SX/yPpxT/z128C/DVAtTvS//cY4TuvcQWgANClzFg6H77EkKT7b5ZeX0L36tZ7Xgm69L0CV0oCtKGWiLy0jwVIu6slursxr5mDqtVkSdpV93Ep4dFpUoV/TsIvff2/mjBoTrU3NCkAAAAASUVORK5CYII=";

    [MenuItem("Elemento/Visual Level Sketcher")]
    public static void Open()
    {
        var win = GetWindow<ElementoVisualLevelSketcher>("Level Sketcher v25.1");
        win.minSize = new Vector2(1140f, 650f);
    }

    private void OnEnable()
    {
        wantsMouseMove = true;
        LoadEmbeddedIcons();
        BuildCatalog();
        if (_doc.Items.Count == 0) LoadStarterTemplate();
    }

    private void LoadEmbeddedIcons()
    {
        _texTimeOrb = DecodeBase64Tex(B64_TIME_ORB);
        _texTimeOrbBig = DecodeBase64Tex(B64_TIME_ORB_BIG);
        _texTimeOrbMalus = DecodeBase64Tex(B64_TIME_ORB_MALUS);
    }

    private static Texture2D DecodeBase64Tex(string b64)
    {
        try
        {
            byte[] bytes = Convert.FromBase64String(b64);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.LoadImage(bytes);
            return tex;
        }
        catch { return null; }
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color c);
        return c;
    }

    private static Color CategoryAccent(string cat, Color worldEdge)
    {
        if (cat == "Terrain (World Color)") return worldEdge;
        switch (cat)
        {
            case "Parkour (Yellow)": return Hex("#ffd60a");
            case "Hazard (General)": return Hex("#ff2a6d");
            case "Hazard (Fire)": return Hex("#ff4d2e");
            case "Hazard (Earth)": return Hex("#4ade80");
            case "Hazard (Air)": return Hex("#e5e5b8");
            case "Hazard (Water)": return Hex("#4dffdb");
            case "Fire (Orange / Yellow)": return Hex("#ff8c1a");
            case "Earth (Green)": return Hex("#47d138");
            case "Air (White / Grey / Yel)": return Hex("#ebebdc");
            case "Water (White / Blue)": return Hex("#52ccff");
            case "Flow & Camera": return Hex("#38bdf8");
            default: return Hex("#64748b");
        }
    }

    private void PushUndo()
    {
        _undoStack.Add(JsonUtility.ToJson(_doc));
        if (_undoStack.Count > 50) _undoStack.RemoveAt(0);
        _redoStack.Clear();
    }

    private void PerformUndo()
    {
        if (_undoStack.Count == 0) return;
        _redoStack.Add(JsonUtility.ToJson(_doc));
        string json = _undoStack[_undoStack.Count - 1];
        _undoStack.RemoveAt(_undoStack.Count - 1);
        _doc = JsonUtility.FromJson<SketchDocument>(json);
        _selectedIds.Clear(); _selectedNoteId = null;
        Repaint();
    }

    private void PerformRedo()
    {
        if (_redoStack.Count == 0) return;
        _undoStack.Add(JsonUtility.ToJson(_doc));
        string json = _redoStack[_redoStack.Count - 1];
        _redoStack.RemoveAt(_redoStack.Count - 1);
        _doc = JsonUtility.FromJson<SketchDocument>(json);
        _selectedIds.Clear(); _selectedNoteId = null;
        Repaint();
    }

    private void BuildCatalog()
    {
        _catalog = new List<PrefabSpec>
        {
            // TERRAIN (World Color)
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "Ground_20x1", ShortName = "Ground", Desc = "Solid world-colored floor block (resize freely, Top-Left pivot)", Prefab = "Ground_20x1", Parent = "Environment", W = 20f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "grid", Resize = true, ShowDims = true, Neon = true, Cell = 1f, WorldColor = true, Color = Hex("#a855f7") },
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "Wall_1x12", ShortName = "Wall", Desc = "Solid vertical wall — pair 3-5u apart for wall-jump shafts", Prefab = "Wall_1x12", Parent = "Environment", W = 1f, H = 12f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "grid", Resize = true, ShowDims = true, Neon = true, Cell = 1f, WorldColor = true, Color = Hex("#a855f7") },
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "Ceiling_20x1", ShortName = "Ceiling", Desc = "Solid world-colored ceiling slab (walkable when gravity is flipped)", Prefab = "Ceiling_20x1", Parent = "Environment", W = 20f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "grid", Resize = true, ShowDims = true, Neon = true, Cell = 1f, WorldColor = true, Color = Hex("#a855f7") },
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "Block", ShortName = "Block", Desc = "Modular 1x1 solid world-colored terrain block (resize freely)", Prefab = "Block_1x1", Parent = "Environment", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "grid", Resize = true, ShowDims = true, Neon = true, Cell = 1f, WorldColor = true, Color = Hex("#a855f7") },
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "Ledge", ShortName = "Ledge", Desc = "Thick-bordered thin ledge (0.5u cell) for crisp visual platforms", Prefab = "Ledge_8x1", Parent = "Environment", W = 4f, H = 0.5f, MinW = 0.5f, MinH = 0.5f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "ledge", Resize = true, ShowDims = true, Neon = true, Cell = 0.5f, WorldColor = true, IsLedge = true, Color = Hex("#c084fc") },
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "OneWay", ShortName = "OneWay", Desc = "Pass-through platform from below; press Down to drop through", Prefab = "OneWayPlatform", Parent = "Environment", W = 4f, H = 0.5f, MinW = 0.5f, MinH = 0.5f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "oneway", Resize = true, ShowDims = true, Neon = true, Cell = 0.5f, WorldColor = true, IsOneWay = true, Color = Hex("#c084fc") },
            new PrefabSpec { Cat = "Terrain (World Color)", Label = "Slope_45", ShortName = "Slope", Desc = "45-degree solid ramp wedge (scales 1:1 uniformly)", Prefab = "Slope_45", Parent = "Environment", W = 2f, H = 2f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "slope", Resize = true, ShowDims = true, UniformResize = true, WorldColor = true, Color = Hex("#a855f7") },

            // PARKOUR (Yellow)
            new PrefabSpec { Cat = "Parkour (Yellow)", Label = "MovingPlat", ShortName = "Moving", Desc = "Moving platform — drag cyan handle to set Travel vector", Prefab = "MovingPlatform 1", Parent = "Environment", W = 4f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "moving", Resize = true, ShowDims = true, Neon = true, Cell = 1f, DefaultSet = "Travel=(0,6,0); Speed=4; PauseAtEnds=0.4; TimeOffset=0", Color = Hex("#ffd60a") },
            new PrefabSpec { Cat = "Parkour (Yellow)", Label = "ElevatorPlatform", ShortName = "Elevator", Desc = "Triggered elevator platform (ReturnWhenEmpty or StayAtEnd; cyan handle = Travel)", Prefab = "ElevatorPlatform", Parent = "Environment", W = 4f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "elevator", Resize = true, ShowDims = true, Neon = true, Cell = 1f, DefaultSet = "Mode=Elevator; Travel=(0,6,0); Speed=4; StartDelay=0.15; AtEnd=ReturnWhenEmpty; ReturnDelay=1; ReturnSpeed=0", Color = Hex("#e58e0b") },
            new PrefabSpec { Cat = "Parkour (Yellow)", Label = "Crumbling", ShortName = "Crumble", Desc = "Shakes and breaks shortly after touch, then respawns automatically", Prefab = "CrumblingBlock", Parent = "Environment", W = 2f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "cracked", Resize = true, ShowDims = true, Neon = true, Cell = 1f, DefaultSet = "CrumbleDelay=0.4; ReappearDelay=2.5", Color = Hex("#ffd60a") },
            new PrefabSpec { Cat = "Parkour (Yellow)", Label = "BouncePad", Desc = "Yellow spring pad — any touch launches (26); Ground Pound super-launches (36.5)", Prefab = "BouncePad", Parent = "Interactables", W = 3f, H = 0.5f, MinW = 3f, MinH = 0.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "pad", Resize = false, DefaultSet = "LaunchStrength=26; GroundPoundLaunchStrength=36.5; LaunchAlongPadUp=true; SideSpeedKeepTime=0.6", Color = Hex("#ffd60a") },
            new PrefabSpec { Cat = "Parkour (Yellow)", Label = "Cache_Block", Desc = "Disappearing touch cluster block — drag yellow handle to tile 2D grid", Prefab = "Cache_Block", Parent = "Interactables", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "cacheBlock", Resize = true, TileOnResize = true, TileMode = "2d", DefaultSet = "Delay=0.4", Color = Hex("#f2f8d0") },
            new PrefabSpec { Cat = "Parkour (Yellow)", Label = "Slope_45_Climb", ShortName = "ClimbSlope", Desc = "Yellow ClimbSlope boost ramp — converts speed into vertical wall-climb", Prefab = "Slope_45_Climb", Parent = "Environment", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "slopeClimb", Resize = true, ShowDims = true, UniformResize = true, Color = Hex("#ffd60a") },

            // HAZARD (General) — StompBlock is ONLY in Hazard (Earth)!
            new PrefabSpec { Cat = "Hazard (General)", Label = "Spike_1x1", Desc = "1x1 deadly spike — drag yellow handle to stamp a row along its rotated base", Prefab = "Spike", Parent = "Hazards", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "spike", Resize = true, TileOnResize = true, TileMode = "1d", Color = Hex("#ff2a85") },
            new PrefabSpec { Cat = "Hazard (General)", Label = "Spike_2x2", Desc = "2x2 big deadly spike (Radius=1.2, Height=2) — drag yellow handle to stamp a row", Prefab = "Spike", Parent = "Hazards", W = 2f, H = 2f, MinW = 2f, MinH = 2f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "spike", Resize = true, TileOnResize = true, TileMode = "1d", Color = Hex("#ff2a85") },
            new PrefabSpec { Cat = "Hazard (General)", Label = "Saw", Desc = "Spinning blade — resize uniformly; cyan handle = Travel", Prefab = "Saw", Parent = "Hazards", W = 2f, H = 2f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "saw", Resize = true, UniformResize = true, DefaultSet = "Travel=(4,0,0); Speed=3; TimeOffset=0", Color = Hex("#ff2a6d") },
            new PrefabSpec { Cat = "Hazard (General)", Label = "SpinArm", Desc = "Rotating blade on an arm — drag cyan handle to set ArmLength", Prefab = "SpinArm", Parent = "Hazards", W = 1.5f, H = 1f, MinW = 1.5f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "spinArm", DefaultSet = "ArmLength=2.5; SpinSpeed=120; TimeOffset=0", Color = Hex("#d946ef") },
            new PrefabSpec { Cat = "Hazard (General)", Label = "KillPit", ShortName = "KillPit", Desc = "3D NeonBlock hazard cube (resizes down to 0.25x0.25)", Prefab = "KillPit", Parent = "Hazards", W = 1f, H = 1f, MinW = 0.25f, MinH = 0.25f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "killpit", Resize = true, ShowDims = true, Neon = true, Cell = 0.25f, Color = Hex("#ff1744") },

            // HAZARD (Fire)
            new PrefabSpec { Cat = "Hazard (Fire)", Label = "FireJet", Desc = "Rhythmic flame nozzle — drag cyan handle to scale flame Height", Prefab = "FireJet", Parent = "Hazards", W = 1f, H = 3.5f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "firejet", Resize = false, DefaultSet = "Height=3; OnTime=1.2; OffTime=1.6; TimeOffset=0", Color = Hex("#ff3b1f") },
            new PrefabSpec { Cat = "Hazard (Fire)", Label = "LavaLeaper", Desc = "Jumping fireball hazard — drag cyan handle to set leap Height", Prefab = "LavaLeaper", Parent = "Hazards", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "leaper", DefaultSet = "Height=5; AirTime=1.2; RestTime=1.6; TimeOffset=0", Color = Hex("#ff4d2e") },
            new PrefabSpec { Cat = "Hazard (Fire)", Label = "Cannon", Desc = "Fires deadly projectiles — rotate to aim, drag cyan handle for Range", Prefab = "Cannon", Parent = "Hazards", W = 2f, H = 1.5f, MinW = 2f, MinH = 1.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "cannon", DefaultSet = "Range=16; Speed=10; Interval=2; Delay=0", Color = Hex("#ff334b") },

            // HAZARD (Earth) — StompBlock ONLY here!
            new PrefabSpec { Cat = "Hazard (Earth)", Label = "RotBeam_1B", Desc = "1-arm rotating laser hub — drag cyan handle to set beam Length", Prefab = "RotatingBeam", Parent = "Hazards", W = 3f, H = 3f, MinW = 3f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "beam1", DefaultSet = "BeamCount=1; Length=2.5; SpinSpeed=120; TimeOffset=0", Color = Hex("#ff33cc") },
            new PrefabSpec { Cat = "Hazard (Earth)", Label = "RotBeam_2B", Desc = "2-arm opposing rotating laser hub — drag cyan handle for Length", Prefab = "RotatingBeam", Parent = "Hazards", W = 3f, H = 3f, MinW = 3f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "beam2", DefaultSet = "BeamCount=2; Length=2.5; SpinSpeed=110; TimeOffset=0", Color = Hex("#ff33cc") },
            new PrefabSpec { Cat = "Hazard (Earth)", Label = "RotBeam_3B", Desc = "3-arm tri-blade rotating laser hub — drag cyan handle for Length", Prefab = "RotatingBeam", Parent = "Hazards", W = 3f, H = 3f, MinW = 3f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "beam3", DefaultSet = "BeamCount=3; Length=2.5; SpinSpeed=95; TimeOffset=0", Color = Hex("#ff33cc") },
            new PrefabSpec { Cat = "Hazard (Earth)", Label = "LaserBeam", Desc = "Rhythmic emitter beam — drag cyan handle to stretch Length", Prefab = "LaserBeam", Parent = "Hazards", W = 6f, H = 0.5f, MinW = 2f, MinH = 0.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.LeftCenter, Shape = "laser", Resize = true, DefaultSet = "Length=6; OnTime=1.5; OffTime=1.5; TimeOffset=0", Color = Hex("#ff2a85") },
            new PrefabSpec { Cat = "Hazard (Earth)", Label = "LaserBeam_Moving", Desc = "Sliding wall laser — cyan ◆ = Length, yellow ● = TravelDistance", Prefab = "LaserBeam_Moving", Parent = "Hazards", W = 6f, H = 0.5f, MinW = 2f, MinH = 0.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.LeftCenter, Shape = "laserMove", Resize = true, DefaultSet = "AlwaysOn=false; OnTime=1.5; OffTime=1.5; TimeOffset=0; TravelDistance=4; Speed=2; PauseTime=0.5; TravelOffset=0", Color = Hex("#ff2a85") },
            new PrefabSpec { Cat = "Hazard (Earth)", Label = "StompBlock", Desc = "Crusher block — rotates body + hazard face with SlamDirection; drag cyan handle for Drop", Prefab = "StompBlock", Parent = "Hazards", W = 3f, H = 3f, MinW = 3f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "stomp", DefaultSet = "SlamDirection=(0,-1,0); Drop=6; SlamSpeed=22; Delay=1.2", Color = Hex("#c724ff") },

            // HAZARD (Air)
            new PrefabSpec { Cat = "Hazard (Air)", Label = "ShipCannon", Desc = "Fires rideable moving platforms — set Direction & PlatformWidth", Prefab = "ShipCannon", Parent = "Platforms", W = 4f, H = 1.5f, MinW = 4f, MinH = 1.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "shipCannon", ExportNoRot = true, DefaultSet = "Range=14; PlatformWidth=4; Speed=8; Interval=2.5; Delay=0", Color = Hex("#22d3ee") },
            new PrefabSpec { Cat = "Hazard (Air)", Label = "Shards_Stream", Desc = "Overlay zone of rhythmic falling shard streams (On/Off cycle)", Prefab = "DataShards_Stream", Parent = "Hazards", W = 4f, H = 10f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopCenter, Shape = "shardZone", Resize = true, IsOverlay = true, ExportNoRot = true, ZoneTag = "STREAM", DefaultSet = "FallSpeed=3; OnTime=2.5; OffTime=1.5; TimeOffset=0", Color = Hex("#ff1e2d") },
            new PrefabSpec { Cat = "Hazard (Air)", Label = "Shards_Drift", Desc = "Overlay zone of swaying falling shards (kills on touch)", Prefab = "DataShards_Drift", Parent = "Hazards", W = 6f, H = 10f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopCenter, Shape = "shardZone", Resize = true, IsOverlay = true, ExportNoRot = true, ZoneTag = "DRIFT", DefaultSet = "FallSpeed=3; DriftCount=4; TimeOffset=0", Color = Hex("#ff2a9d") },

            // HAZARD (Water)
            new PrefabSpec { Cat = "Hazard (Water)", Label = "MemLeak_Sml", Desc = "Compact drifting jellyfish — slam while calm; yellow circle = KillRadius", Prefab = "MemoryLeak_Small", Parent = "Hazards", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "leakSmall", ExportNoRot = true, DefaultSet = "Drift=(2,0); CalmTime=2.2; ElectricTime=1.4; DriftPeriod=5; TimeOffset=0; KillRadius=1.7", Color = Hex("#4dffdb") },
            new PrefabSpec { Cat = "Hazard (Water)", Label = "MemoryLeak", Desc = "Drifting jellyfish — slam dome while calm; yellow circle = KillRadius, cyan = Drift", Prefab = "MemoryLeak", Parent = "Hazards", W = 1f, H = 2f, MinW = 1f, MinH = 2f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "leak", ExportNoRot = true, DefaultSet = "Drift=(3,0); CalmTime=2.5; ElectricTime=1.5; DriftPeriod=6; TimeOffset=0; KillRadius=1.7", Color = Hex("#4dffdb") },
            new PrefabSpec { Cat = "Hazard (Water)", Label = "IcicleShard", Desc = "Hanging shard — drops when player enters yellow TriggerRange below", Prefab = "IcicleShard", Parent = "Hazards", W = 1f, H = 1.5f, MinW = 1f, MinH = 1.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.TopCenter, Shape = "icicle", DefaultSet = "TriggerRange=8; MaxSpeed=24; Acceleration=45", Color = Hex("#80ecff") },

            // FIRE WORLD
            new PrefabSpec { Cat = "Fire (Orange / Yellow)", Label = "Gate_Fire", DisplayName = "Gate_Fire_Dash", Desc = "Grants Fire power (Dash) when crossed", Prefab = "ElementGate _Fire", Parent = "Interactables", W = 1f, H = 3f, MinW = 1f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "gateFire", Color = Hex("#ff8c1a") },
            new PrefabSpec { Cat = "Fire (Orange / Yellow)", Label = "Orb_Fire", DisplayName = "Orb_Fire_Dash", Desc = "Mid-air Fire recharge orb — refills 1 Dash charge on touch", Prefab = "Orb_Fire", Parent = "Interactables", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "orb", Color = Hex("#ff991a") },
            new PrefabSpec { Cat = "Fire (Orange / Yellow)", Label = "DashBoost", Desc = "Auto-boost dash zone — launches ball along arrow direction (26x0.25=6.5u, Exit 18)", Prefab = "DashBoost", Parent = "Interactables", W = 3f, H = 3f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "dashBoost", Resize = true, DefaultSet = "BoostSpeed=26; BoostTime=0.25; ExitSpeed=18", Color = Hex("#ffa62b") },
            new PrefabSpec { Cat = "Fire (Orange / Yellow)", Label = "DashHold", Desc = "DKC-style hold barrel — captures ball in center, then launches along arrow", Prefab = "DashHold", Parent = "Interactables", W = 2f, H = 2f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "dashHold", Resize = true, DefaultSet = "HoldLaunchSpeed=26; HoldLaunchTime=0.25; HoldExitSpeed=18; HoldMaxTime=4", Color = Hex("#ff3b14") },
            new PrefabSpec { Cat = "Fire (Orange / Yellow)", Label = "Crack_Dash_1x1", Desc = "Breakable block — Fire Dash only (chains); drag yellow handle to tile 2D grid", Prefab = "DashWall_Cracked", Parent = "Interactables", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "crackDash", Resize = true, TileOnResize = true, TileMode = "2d", DefaultSet = "BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true", Color = Hex("#ff8c1a") },

            // WATER WORLD
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "Gate_Water", DisplayName = "Gate_Water_Gravity", Desc = "Grants Water power (Wall Jump + Gravity Flip) when crossed", Prefab = "ElementGate_Water", Parent = "Interactables", W = 1f, H = 3f, MinW = 1f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "gateWater", Color = Hex("#78f0ff") },
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "Orb_Water", DisplayName = "Orb_Water_Gravity", Desc = "Mid-air Water recharge orb — refills 1 Gravity Flip on touch", Prefab = "Orb_Water", Parent = "Interactables", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "orb", Color = Hex("#78f0ff") },
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "IceSurface", ShortName = "Ice", Desc = "Slippery solid surface — tune Acceleration & Deceleration in SET", Prefab = "IceSurface", Parent = "Environment", W = 6f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "iceSurface", Resize = true, ShowDims = true, Neon = true, Cell = 1f, DefaultSet = "Acceleration=40; Deceleration=20", Color = Hex("#9eeeff") },
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "Pool_Gravity", Desc = "Swim pool overlay — slow gravity with stroke swimming (StrokeStrength)", Prefab = "CoolantPool", Parent = "Interactables", W = 12f, H = 8f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.Center, Shape = "poolZone", Resize = true, IsOverlay = true, ExportNoRot = true, ZoneTag = "GRAV", DefaultSet = "MaxSinkSpeed=4; MaxRiseSpeed=10; StrokeStrength=9", Color = Hex("#2e8bff") },
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "Pool_Float", Desc = "Low-gravity float pool overlay — bouncy underwater jumps (JumpScale)", Prefab = "CoolantPool_Float", Parent = "Interactables", W = 12f, H = 8f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.Center, Shape = "poolZone", Resize = true, IsOverlay = true, ExportNoRot = true, ZoneTag = "FLOAT", DefaultSet = "MaxSinkSpeed=5; MaxRiseSpeed=10; JumpScale=0.97", Color = Hex("#22e57a") },
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "GravPad_Ice", Desc = "Gravity flip pad (Ice) — returns ball down to normal floor gravity", Prefab = "IcePad", Parent = "Interactables", W = 3f, H = 0.25f, MinW = 1f, MinH = 0.25f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "gravIce", Resize = true, ResizeWOnly = true, Color = Hex("#b8f4ff") },
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "GravPad_Vap", Desc = "Gravity flip pad (Vapor) — flips ball up to ceiling gravity", Prefab = "VaporPad", Parent = "Interactables", W = 3f, H = 0.25f, MinW = 1f, MinH = 0.25f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "gravVapor", Resize = true, ResizeWOnly = true, Color = Hex("#e8d8ff") },
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "Polarity_Elec", Desc = "Timed floor panel that electrifies and kills during OnTime", Prefab = "PolarityPanel_Electric", Parent = "Interactables", W = 6f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "polarityElec", Resize = true, Neon = true, Cell = 1f, DefaultSet = "OnTime=1.5; OffTime=2; TimeOffset=0", Color = Hex("#00e5ff") },
            new PrefabSpec { Cat = "Water (White / Blue)", Label = "Polarity_Flip", Desc = "Timed floor panel that flips player gravity on activation", Prefab = "PolarityPanel_Flip", Parent = "Interactables", W = 6f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.TopLeft, Shape = "polarityFlip", Resize = true, Neon = true, Cell = 1f, DefaultSet = "Target=Toggle; OnTime=1.5; OffTime=2.5; TimeOffset=0", Color = Hex("#00e5ff") },

            // AIR WORLD
            new PrefabSpec { Cat = "Air (White / Grey / Yel)", Label = "Gate_Air", DisplayName = "Gate_Air_Jump", Desc = "Grants Air power (Double Jump + Glide) when crossed", Prefab = "ElementGate_Air", Parent = "Interactables", W = 1f, H = 3f, MinW = 1f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "gateAir", Color = Hex("#f0f0e4") },
            new PrefabSpec { Cat = "Air (White / Grey / Yel)", Label = "Orb_Air", DisplayName = "Orb_Air_Jump", Desc = "Mid-air Air recharge orb — grants 1 extra mid-air Jump on touch", Prefab = "Orb_Air", Parent = "Interactables", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "orb", Color = Hex("#f5f5e8") },
            new PrefabSpec { Cat = "Air (White / Grey / Yel)", Label = "GustLane", Desc = "Wind tunnel pushing ball along arrow (optional Intermittent cycle)", Prefab = "GustLane", Parent = "Interactables", W = 6f, H = 3f, MinW = 2f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "gustLane", Resize = true, DefaultSet = "PushSpeed=18; PushAcceleration=60; Intermittent=false; OnTime=2; OffTime=1.5; TimeOffset=0", Color = Hex("#e6e6c8") },
            new PrefabSpec { Cat = "Air (White / Grey / Yel)", Label = "UpdraftFan", Desc = "Rising air column — Glide inside to climb and hover at the top", Prefab = "UpdraftFan", Parent = "Interactables", W = 3f, H = 8f, MinW = 1f, MinH = 2f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "updraft", Resize = true, DefaultSet = "RiseSpeed=9; LiftAcceleration=45; ApexSoftness=4; Intermittent=false; OnTime=2; OffTime=1.5; TimeOffset=0", Color = Hex("#e6f5d8") },
            new PrefabSpec { Cat = "Air (White / Grey / Yel)", Label = "Conveyor", Desc = "Moving belt surface — carries ball along Direction (tune Speed & Grip)", Prefab = "ConveyorPanel", Parent = "Environment", W = 6f, H = 1f, MinW = 1f, MinH = 0.5f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.Center, Shape = "conveyor", Resize = true, ExportNoRot = true, DefaultSet = "Speed=7; Grip=60", Color = Hex("#e5e5b8") },

            // EARTH WORLD
            new PrefabSpec { Cat = "Earth (Green)", Label = "Gate_Earth", DisplayName = "Gate_Earth_Pound", Desc = "Grants Earth power (Ground Pound) when crossed", Prefab = "ElementGate_Earth", Parent = "Interactables", W = 1f, H = 3f, MinW = 1f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "gateEarth", Color = Hex("#c28e4c") },
            new PrefabSpec { Cat = "Earth (Green)", Label = "Orb_Earth", DisplayName = "Orb_Earth_Pound", Desc = "3x1 floating Earth pad — standable platform; Ground Pound to super-launch (40) & shatter", Prefab = "Orb_Earth", Parent = "Interactables", W = 3f, H = 1f, MinW = 3f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "earthPad", DefaultSet = "GroundPoundLaunchStrength=40; LaunchAlongPadUp=true; SideSpeedKeepTime=0.6; ReturnDelay=2", Color = Hex("#c28e4c") },
            new PrefabSpec { Cat = "Earth (Green)", Label = "Crack_Pound_1x1", Desc = "1x1 breakable block — Earth Ground Pound only (chains); drag yellow handle to tile 2D", Prefab = "CrackBlock", Parent = "Interactables", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.TopLeft, Shape = "crackPound", Resize = true, TileOnResize = true, TileMode = "2d", DefaultSet = "BreakableByDash=false; BreakableByGroundPound=true; HitsToBreak=1; ChainReaction=true", Color = Hex("#4ade80") },
            new PrefabSpec { Cat = "Earth (Green)", Label = "Crack_Pound_2v2", Desc = "2x2 breakable block — Earth Ground Pound only (chains); drag yellow handle to tile 2D", Prefab = "CrackedBlocks_4x4", Parent = "Interactables", W = 2f, H = 2f, MinW = 2f, MinH = 2f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.TopLeft, Shape = "crackPound", Resize = true, TileOnResize = true, TileMode = "2d", DefaultSet = "BreakableByDash=false; BreakableByGroundPound=true; HitsToBreak=1; ChainReaction=true", Color = Hex("#4ade80") },

            // FLOW & CAMERA
            new PrefabSpec { Cat = "Flow & Camera", Label = "CameraZone", Desc = "Overlay trigger — smoothly adjusts camera Distance & Y Offset inside zone", Prefab = "CameraZone", Parent = "Flow", W = 8f, H = 6f, MinW = 2f, MinH = 2f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.Center, Shape = "cameraZone", Resize = true, IsOverlay = true, ZoneTag = "CAM", DefaultSet = "ChangeDistance=true; CameraDistance=40; ChangeOffset=false; TargetOffset=(0,1,0); BlendTime=0.8", Color = Hex("#38bdf8") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "LevelCameraBounds", ShortName = "CamBounds", Desc = "Orange camera clamp box — camera never shows outside this box", Prefab = "LevelCameraBounds", Parent = "Flow", W = 60f, H = 24f, MinW = 8f, MinH = 8f, Anchor = GridAnchor.TopLeft, Pivot = UnityPivot.Center, Shape = "cameraBounds", Resize = true, IsOverlay = true, ExportNoRot = true, ZoneTag = "BOUNDS", Color = Hex("#ff8c1a") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "StartPortal", Desc = "Level spawn arch — BottomCenter pivot on floor", Prefab = "@existing:StartPortal", Parent = "Flow", W = 1.5f, H = 2.5f, MinW = 1.5f, MinH = 2.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "arch", Color = Hex("#a855f7") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "End_Portal", Desc = "Goal portal that finishes the level and records star time", Prefab = "@existing:End_Portal", Parent = "Flow", W = 2.5f, H = 2.5f, MinW = 2.5f, MinH = 2.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "portal", Color = Hex("#26ff73") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "CheckPoint", Desc = "Mid-level respawn gate (always respawns with normal floor gravity)", Prefab = "CheckPoint", Parent = "Checkpoints", W = 2.5f, H = 3f, MinW = 2.5f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "checkpoint", Color = Hex("#33f28c") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "DebugRespawn", Desc = "Invisible dev-only test teleport (max 3/level; press 8, 9, or 0 — BottomCenter on floor)", Prefab = "DebugRespawn", Parent = "Flow", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.BottomCenter, Shape = "debugRespawn", DefaultSet = "Slot=1; HotKey=Digit8", Color = Hex("#ff33e6") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "Diamond", Desc = "Collectible gem (always 3 per level — no ID needed)", Prefab = "Diamond", Parent = "Collectibles", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "diamond", DefaultSet = "", Color = Hex("#80f2ff") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "Atom", Desc = "Musical collectible atom (set unique NoteNumber 1..30)", Prefab = "Atom", Parent = "Collectibles", W = 1f, H = 1f, MinW = 1f, MinH = 1f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "atom", DefaultSet = "NoteNumber=1", Color = Hex("#ffffff") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "TimeOrb", Desc = "Small 0.5x0.5 time bonus orb (+0.5s off clock)", Prefab = "TimeOrb", Parent = "Flow", W = 0.5f, H = 0.5f, MinW = 0.5f, MinH = 0.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "timeOrb", DefaultSet = "Seconds=0.5", Color = Hex("#ffd13b") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "TimeOrb_Big", Desc = "Big gold 0.5x0.5 time bonus orb (+1.0s off clock)", Prefab = "TimeOrb_Big", Parent = "Flow", W = 0.5f, H = 0.5f, MinW = 0.5f, MinH = 0.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "timeOrbBig", DefaultSet = "Seconds=1", Color = Hex("#ffe885") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "TimeOrb_Malus", Desc = "Red 0.5x0.5 malus time orb (-0.5s soft hazard)", Prefab = "TimeOrb_Malus", Parent = "Flow", W = 0.5f, H = 0.5f, MinW = 0.5f, MinH = 0.5f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "timeOrbMalus", DefaultSet = "Seconds=-0.5", Color = Hex("#ff334b") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "Gate_Base", Desc = "Resets ball to Base Spark (neutral gold form)", Prefab = "ElementGate_Base", Parent = "Interactables", W = 1f, H = 3f, MinW = 1f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "gateWater", Color = Hex("#e6d88a") },
            new PrefabSpec { Cat = "Flow & Camera", Label = "Gate_Aether", Desc = "Grants Aether form when crossed", Prefab = "ElementGate_Aether", Parent = "Interactables", W = 1f, H = 3f, MinW = 1f, MinH = 3f, Anchor = GridAnchor.BottomLeft, Pivot = UnityPivot.Center, Shape = "gateWater", Color = Hex("#c084fc") }
        };
    }

    private void LoadStarterTemplate()
    {
        _doc.Items.Clear();
        var gnd = _catalog.First(s => s.Label == "Ground_20x1");
        var startDeck = AddItemFromSpec(gnd, 0f, 0f, 14f, 2f);
        AddItemFromSpec(_catalog.First(s => s.Label == "StartPortal"), 2f, 0f);
        AddItemFromSpec(gnd, 19f, 0f, 18f, 2f);
        AddItemFromSpec(_catalog.First(s => s.Label == "Spike_1x1"), 27f, 0f);
        AddItemFromSpec(_catalog.First(s => s.Label == "End_Portal"), 32f, 0f);
        _selectedIds.Clear();
        _selectedIds.Add(startDeck.Id);
    }

    private void OnGUI()
    {
        _lastMouseWindow = Event.current.mousePosition;
        HandleShortcuts();
        DrawTopToolbar();

        float drawerH = _valDrawerOpen ? ValDrawerHeight : 0f;
        float bodyH = Mathf.Max(200f, position.height - ToolbarHeight - StatusBarHeight - drawerH);
        Rect paletteRect = new Rect(0f, ToolbarHeight, _paletteWidth, bodyH);
        Rect splitL = new Rect(_paletteWidth, ToolbarHeight, SplitterWidth, bodyH);
        Rect inspectorRect = new Rect(position.width - _inspectorWidth, ToolbarHeight, _inspectorWidth, bodyH);
        Rect splitR = new Rect(inspectorRect.x - SplitterWidth, ToolbarHeight, SplitterWidth, bodyH);
        Rect canvasRect = new Rect(splitL.xMax, ToolbarHeight, Mathf.Max(200f, splitR.x - splitL.xMax), bodyH);

        HandleSplitters(splitL, splitR);

        // Process Left-Palette drag/drop BEFORE DrawGridCanvas so canvas MouseUp never swallows the drop!
        HandlePaletteDragInput(canvasRect);

        DrawGridCanvas(canvasRect);
        DrawPalette(paletteRect);
        DrawInspector(inspectorRect);

        EditorGUI.DrawRect(splitL, _draggingSplitter == 1 ? Hex("#1e3a6d") : Hex("#141622"));
        EditorGUI.DrawRect(splitR, _draggingSplitter == 2 ? Hex("#1e3a6d") : Hex("#141622"));
        EditorGUIUtility.AddCursorRect(splitL, MouseCursor.ResizeHorizontal);
        EditorGUIUtility.AddCursorRect(splitR, MouseCursor.ResizeHorizontal);

        // Draw floating drag description pill on top of all panels
        DrawPaletteDragPill();

        RunValidation();
        if (_valDrawerOpen)
            DrawValDrawer(new Rect(0f, ToolbarHeight + bodyH, position.width, drawerH), canvasRect);
        DrawStatusBar(new Rect(0f, position.height - StatusBarHeight, position.width, StatusBarHeight), canvasRect);
    }

    private void HandleSplitters(Rect splitL, Rect splitR)
    {
        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0)
        {
            if (splitL.Contains(e.mousePosition)) { _draggingSplitter = 1; e.Use(); }
            else if (splitR.Contains(e.mousePosition)) { _draggingSplitter = 2; e.Use(); }
        }
        else if (e.type == EventType.MouseDrag && _draggingSplitter != 0)
        {
            if (_draggingSplitter == 1) _paletteWidth = Mathf.Clamp(e.mousePosition.x, 190f, 460f);
            else if (_draggingSplitter == 2) _inspectorWidth = Mathf.Clamp(position.width - e.mousePosition.x, 230f, 520f);
            e.Use(); Repaint();
        }
        else if (e.type == EventType.MouseUp && _draggingSplitter != 0)
        {
            _draggingSplitter = 0; e.Use(); Repaint();
        }
    }

    private void HandlePaletteDragInput(Rect canvasRect)
    {
        if (_draggingSpec == null) return;
        Event e = Event.current;
        if (e.type == EventType.MouseDrag)
        {
            if (Vector2.Distance(e.mousePosition, _paletteDownPos) > 4f) _paletteDragMoved = true;
            e.Use();
            Repaint();
        }
        else if (e.type == EventType.MouseUp && e.button == 0)
        {
            if (canvasRect.Contains(e.mousePosition))
            {
                Vector2 mw = ScreenToWorldLocal(e.mousePosition - canvasRect.position);
                PushUndo();
                var it = AddItemFromSpec(_draggingSpec, Snap(mw.x), Snap(mw.y));
                _selectedIds.Clear(); _selectedIds.Add(it.Id); _selectedNoteId = null;
                _tool = ToolMode.Select;
            }
            else if (!_paletteDragMoved)
            {
                _activeStampLabel = _draggingSpec.Label;
                _tool = ToolMode.Stamp;
            }
            _draggingSpec = null;
            _paletteDragMoved = false;
            e.Use();
            Repaint();
        }
        else if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
        {
            _draggingSpec = null; _paletteDragMoved = false; e.Use(); Repaint();
        }
    }

    private void DrawPaletteDragPill()
    {
        if (_draggingSpec == null || !_paletteDragMoved) return;
        string shown = string.IsNullOrEmpty(_draggingSpec.DisplayName) ? _draggingSpec.Label : _draggingSpec.DisplayName;
        string txt = $"{shown} ({_draggingSpec.W:0.##}×{_draggingSpec.H:0.##}) — {_draggingSpec.Desc}";
        GUIStyle st = new GUIStyle(EditorStyles.miniBoldLabel) { padding = new RectOffset(8, 8, 4, 4) };
        st.normal.textColor = Hex("#e2e8f0");
        Vector2 sz = st.CalcSize(new GUIContent(txt));
        float px = Mathf.Clamp(_lastMouseWindow.x + 14f, 8f, position.width - sz.x - 10f);
        float py = Mathf.Clamp(_lastMouseWindow.y - 30f, ToolbarHeight + 4f, position.height - 34f);
        Rect pill = new Rect(px, py, sz.x + 4f, sz.y + 2f);
        EditorGUI.DrawRect(pill, new Color(0.04f, 0.05f, 0.09f, 0.95f));
        DrawOutline(pill, ResolveColor(_draggingSpec.WorldColor, _draggingSpec.Color), 1.6f);
        GUI.Label(pill, txt, st);
    }

    private void DrawTopToolbar()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar, GUILayout.Height(ToolbarHeight)))
        {
            GUILayout.Label("World:", EditorStyles.miniLabel, GUILayout.Width(36f));
            _doc.Theme = (WorldTheme)EditorGUILayout.EnumPopup(_doc.Theme, EditorStyles.toolbarDropDown, GUILayout.Width(68f));

            GUILayout.Space(2f);
            DrawToolButton(ToolMode.Select, "Sel(V)", 42f);
            DrawToolButton(ToolMode.Hand, "Hnd(H)", 44f);
            DrawToolButton(ToolMode.Stamp, "Stm", 32f);
            DrawToolButton(ToolMode.Rotate, "Rot(Q)", 44f);
            DrawToolButton(ToolMode.Pen, "Pen(P)", 44f);
            DrawToolButton(ToolMode.Arrow, "Arr(A)", 42f);
            DrawToolButton(ToolMode.Note, "Not(T)", 42f);
            DrawToolButton(ToolMode.Eraser, "Ers(E)", 42f, true);

            GUILayout.Space(2f);
            if (GUILayout.Button("↺45", EditorStyles.toolbarButton, GUILayout.Width(30f))) RotateSelected(45f);
            if (GUILayout.Button("↻45", EditorStyles.toolbarButton, GUILayout.Width(30f))) RotateSelected(-45f);
            if (GUILayout.Button("Dup", EditorStyles.toolbarButton, GUILayout.Width(28f))) DuplicateSelected();
            if (GUILayout.Button("Del", EditorStyles.toolbarButton, GUILayout.Width(26f))) DeleteSelected();
            if (GUILayout.Button("Undo", EditorStyles.toolbarButton, GUILayout.Width(34f))) PerformUndo();
            if (GUILayout.Button("Redo", EditorStyles.toolbarButton, GUILayout.Width(34f))) PerformRedo();

            GUILayout.Space(2f);
            _showRuler = GUILayout.Toggle(_showRuler, "Ruler(B)", EditorStyles.toolbarButton, GUILayout.Width(52f));
            GUI.backgroundColor = _rulerFree ? new Color(1f, 0.85f, 0.25f) : Color.white;
            bool nextFree = GUILayout.Toggle(_rulerFree, "Free(G)", EditorStyles.toolbarButton, GUILayout.Width(48f));
            if (nextFree != _rulerFree) { _rulerFree = nextFree; if (_rulerFree) _showRuler = true; }
            GUI.backgroundColor = Color.white;
            string dirLbl = _rulerMode == "left" ? "←(F)" : (_rulerMode == "up" ? "↑(F)" : (_rulerMode == "down" ? "↓(F)" : "→(F)"));
            if (GUILayout.Button(dirLbl, EditorStyles.toolbarButton, GUILayout.Width(34f))) FlipRulerDir();

            _showRanges = GUILayout.Toggle(_showRanges, "Rng", EditorStyles.toolbarButton, GUILayout.Width(32f));
            GUI.backgroundColor = _lockOverlays ? new Color(0.95f, 0.45f, 0.7f) : Color.white;
            bool nextLock = GUILayout.Toggle(_lockOverlays, "LkOVL", EditorStyles.toolbarButton, GUILayout.Width(44f));
            if (nextLock != _lockOverlays)
            {
                _lockOverlays = nextLock;
                if (_lockOverlays)
                    _selectedIds.RemoveAll(id => { var it = _doc.Items.FirstOrDefault(x => x.Id == id); return it != null && it.IsOverlay; });
            }
            GUI.backgroundColor = _lockCamBounds ? new Color(1f, 0.55f, 0.2f) : Color.white;
            bool nextLockCb = GUILayout.Toggle(_lockCamBounds, "LkCam", EditorStyles.toolbarButton, GUILayout.Width(44f));
            if (nextLockCb != _lockCamBounds)
            {
                _lockCamBounds = nextLockCb;
                if (_lockCamBounds)
                    _selectedIds.RemoveAll(id => { var it = _doc.Items.FirstOrDefault(x => x.Id == id); return it != null && (it.Shape == "cameraBounds" || it.Prefab == "LevelCameraBounds"); });
            }
            GUI.backgroundColor = Color.white;

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Save", EditorStyles.toolbarButton, GUILayout.Width(34f))) SaveJson(false);
            if (GUILayout.Button("Load", EditorStyles.toolbarButton, GUILayout.Width(34f))) LoadJson();
            if (GUILayout.Button("Copy", EditorStyles.toolbarButton, GUILayout.Width(36f)))
            {
                EditorGUIUtility.systemCopyBuffer = BuildMarkdownTable();
                ShowNotification(new GUIContent("Level Table copied!"));
            }
            GUI.backgroundColor = new Color(0.2f, 0.78f, 0.92f);
            if (GUILayout.Button("Save .md", EditorStyles.toolbarButton, GUILayout.Width(54f))) SaveMarkdownToInbox();
            GUI.backgroundColor = new Color(0.25f, 0.88f, 0.55f);
            if (GUILayout.Button("Send to Builder", EditorStyles.toolbarButton, GUILayout.Width(86f))) SendToTableBuilder();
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
       COLLAPSIBLE DRAG-AND-DROP 3-COLUMN PALETTE
       ================================================================ */
    private void DrawPalette(Rect rect)
    {
        EditorGUI.DrawRect(rect, Hex("#0e0f16"));
        GUILayout.BeginArea(rect);
        GUILayout.Space(5f);
        GUILayout.Label("PREFAB PALETTE (v25.1-BETA)", EditorStyles.boldLabel);
        GUILayout.Label("Drag to grid or click to Stamp · [G] Free Aim", EditorStyles.miniLabel);

        using (new EditorGUILayout.HorizontalScope())
        {
            _searchFilter = EditorGUILayout.TextField(_searchFilter, EditorStyles.toolbarSearchField);
            if (!string.IsNullOrEmpty(_searchFilter) && GUILayout.Button("×", EditorStyles.miniButton, GUILayout.Width(20f)))
            {
                _searchFilter = ""; GUI.FocusControl(null);
            }
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("▾ Expand All", EditorStyles.miniButton)) _collapsedCats.Clear();
            if (GUILayout.Button("▸ Collapse All", EditorStyles.miniButton))
                foreach (var c in CategoryOrder) _collapsedCats.Add(c);
        }
        GUILayout.Space(3f);

        _paletteScroll = EditorGUILayout.BeginScrollView(_paletteScroll);

        var groups = new Dictionary<string, List<PrefabSpec>>();
        bool hasQ = !string.IsNullOrEmpty(_searchFilter);
        foreach (var spec in _catalog)
        {
            string disp = string.IsNullOrEmpty(spec.DisplayName) ? spec.Label : spec.DisplayName;
            if (hasQ &&
                disp.IndexOf(_searchFilter, StringComparison.OrdinalIgnoreCase) < 0 &&
                spec.Label.IndexOf(_searchFilter, StringComparison.OrdinalIgnoreCase) < 0 &&
                spec.Cat.IndexOf(_searchFilter, StringComparison.OrdinalIgnoreCase) < 0 &&
                spec.Prefab.IndexOf(_searchFilter, StringComparison.OrdinalIgnoreCase) < 0 &&
                spec.Desc.IndexOf(_searchFilter, StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            if (!groups.ContainsKey(spec.Cat)) groups[spec.Cat] = new List<PrefabSpec>();
            groups[spec.Cat].Add(spec);
        }

        GUIStyle nameStyle = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 8, wordWrap = true };
        nameStyle.normal.textColor = Hex("#d4d8ec");
        GUIStyle dimStyle = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 8 };
        dimStyle.normal.textColor = Hex("#7b82a4");
        GUIStyle ovlStyle = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 7 };
        ovlStyle.normal.textColor = Hex("#93c5fd");

        int cols = Mathf.Max(2, Mathf.FloorToInt((rect.width - 18f) / 80f));
        float tileW = Mathf.Floor((rect.width - 20f - (cols - 1) * 4f) / cols);
        Color worldEdge = ResolveColor(true, Hex("#a855f7"));

        foreach (string cat in CategoryOrder)
        {
            if (!groups.TryGetValue(cat, out var list) || list.Count == 0) continue;
            bool collapsed = !hasQ && _collapsedCats.Contains(cat);
            Color acc = CategoryAccent(cat, worldEdge);

            GUILayout.Space(4f);
            Rect hdr = GUILayoutUtility.GetRect(rect.width - 20f, 20f);
            EditorGUI.DrawRect(hdr, collapsed ? Hex("#11131e") : Hex("#151828"));
            EditorGUI.DrawRect(new Rect(hdr.x, hdr.y, 3f, hdr.height), acc);
            DrawOutline(hdr, Hex("#24273c"), 1f);
            GUIStyle hs = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleLeft };
            hs.normal.textColor = collapsed ? Hex("#8c93b5") : Hex("#d8def8");
            GUI.Label(new Rect(hdr.x + 8f, hdr.y, hdr.width - 34f, hdr.height), $"{(collapsed ? "▸" : "▾")} {cat.ToUpperInvariant()}", hs);
            GUIStyle cs = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleRight };
            cs.normal.textColor = Hex("#8f96ba");
            GUI.Label(new Rect(hdr.xMax - 28f, hdr.y, 22f, hdr.height), list.Count.ToString(), cs);

            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && hdr.Contains(Event.current.mousePosition))
            {
                if (_collapsedCats.Contains(cat)) _collapsedCats.Remove(cat); else _collapsedCats.Add(cat);
                Event.current.Use(); Repaint();
            }

            if (collapsed) continue;
            GUILayout.Space(3f);

            for (int i = 0; i < list.Count; i += cols)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    for (int c = 0; c < cols; c++)
                    {
                        if (i + c < list.Count)
                        {
                            var spec = list[i + c];
                            string shown = string.IsNullOrEmpty(spec.DisplayName) ? spec.Label : spec.DisplayName;
                            bool active = (_tool == ToolMode.Stamp && _activeStampLabel == spec.Label) || _draggingSpec == spec;
                            Rect tileRect = GUILayoutUtility.GetRect(tileW, 78f, GUILayout.Width(tileW), GUILayout.Height(78f));

                            EditorGUI.DrawRect(tileRect, active ? Hex("#1a2d4d") : Hex("#141520"));
                            DrawOutline(tileRect, active ? Hex("#60a5fa") : Hex("#232638"), active ? 1.5f : 1f);

                            float iconSz = 42f;
                            Rect iconBg = new Rect(tileRect.x + (tileW - iconSz) * 0.5f, tileRect.y + 4f, iconSz, iconSz);
                            EditorGUI.DrawRect(iconBg, Hex("#08090e"));
                            DrawOutline(iconBg, Hex("#1e2132"), 1f);

                            Rect glyphRect = new Rect(iconBg.x + 6f, iconBg.y + 6f, iconSz - 12f, iconSz - 12f);
                            DrawNeonGlyph(glyphRect, spec.Shape, ResolveColor(spec.WorldColor, spec.Color), spec.IsLedge, spec.IsOneWay, 1f, 1f, true, spec.ZoneTag, spec.DefaultSet);

                            if (spec.IsOverlay)
                            {
                                Rect badge = new Rect(tileRect.xMax - 22f, tileRect.y + 2f, 20f, 11f);
                                EditorGUI.DrawRect(badge, new Color(0.38f, 0.65f, 0.98f, 0.25f));
                                GUI.Label(badge, "OVL", ovlStyle);
                            }

                            GUI.Label(new Rect(tileRect.x + 2f, tileRect.y + 47f, tileRect.width - 4f, 19f), shown, nameStyle);
                            GUI.Label(new Rect(tileRect.x + 2f, tileRect.y + 65f, tileRect.width - 4f, 11f), $"{spec.W:0.##}×{spec.H:0.##}", dimStyle);

                            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && tileRect.Contains(Event.current.mousePosition))
                            {
                                _draggingSpec = spec;
                                _paletteDownPos = _lastMouseWindow;
                                _paletteDragMoved = false;
                                Event.current.Use();
                                Repaint();
                            }
                        }
                        else GUILayout.Space(tileW);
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
        _overCanvas = localRect.Contains(Event.current.mousePosition);
        if (_overCanvas) _lastMouseWorld = ScreenToWorldLocal(Event.current.mousePosition);

        DrawGridLines(localRect);

        if (_showRanges)
            foreach (var it in _doc.Items) DrawEnemyRangeGizmo(it);

        foreach (var it in _doc.Items.Where(x => !x.IsOverlay)) DrawPlacedItem(it, false);
        DrawBreakBlockChains();
        DrawAutoCameraBoundsOverlay();
        foreach (var it in _doc.Items.Where(x => x.IsOverlay)) DrawPlacedItem(it, false);

        // Drag-to-tile live ghost preview
        if (_isTilingItem && _tilePreview.Count > 0)
            foreach (var gt in _tilePreview) DrawPlacedItem(gt, true);

        foreach (var it in _doc.Items.Where(x => _selectedIds.Contains(x.Id))) DrawSelectionFrame(it);

        // Cyan diamond range handle + yellow killRadius / laserTravel handle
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
                    Handles.color = Hex("#22d3ee"); Handles.DrawAAConvexPolygon(pts);
                    Handles.color = Color.white; Handles.DrawPolyLine(pts[0], pts[1], pts[2], pts[3], pts[0]);
                    Handles.EndGUI();
                }
                var kh = GetSecondaryHandleWorld(sel);
                if (kh.Valid)
                {
                    Vector2 sp = WorldToScreenLocal(kh.WorldPos);
                    Handles.BeginGUI();
                    Handles.color = Hex("#facc15"); Handles.DrawSolidDisc(sp, Vector3.forward, 6f);
                    Handles.color = Color.white; Handles.DrawWireDisc(sp, Vector3.forward, 6f);
                    Handles.EndGUI();
                }
            }
        }

        // Palette Drag OR Stamp ghost preview
        PrefabSpec ghostSpec = _draggingSpec != null ? _draggingSpec : (_tool == ToolMode.Stamp ? _catalog.FirstOrDefault(s => s.Label == _activeStampLabel) : null);
        if (ghostSpec != null && _overCanvas)
        {
            var ghost = MakeItemFromSpec(ghostSpec, Snap(_lastMouseWorld.x), Snap(_lastMouseWorld.y));
            DrawPlacedItem(ghost, true);
        }

        if (_showRuler)
        {
            if (_rulerFree && _overCanvas) DrawFreeBallRuler();
            else if (!_rulerFree && _selectedIds.Count > 0)
            {
                var primary = _doc.Items.FirstOrDefault(i => i.Id == _selectedIds[0]);
                if (primary != null) DrawSmartBallRuler(primary);
            }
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

        // Floating pill while Drag-to-Tiling or Resizing
        if (_isTilingItem && _selectedIds.Count == 1)
        {
            var tit = _doc.Items.FirstOrDefault(i => i.Id == _selectedIds[0]);
            if (tit != null)
            {
                int total = 1 + _tilePreview.Count;
                string txt = tit.TileMode == "1d" ? $"ROW {total}× {tit.Label}" : $"TILE {_tileCols}×{_tileRows} ({total}× {tit.Label})";
                DrawFloatingPill(Event.current.mousePosition + new Vector2(14f, -24f), txt, Hex("#22d3ee"));
            }
        }
        else if (_isResizingItem && _selectedIds.Count == 1)
        {
            var rit = _doc.Items.FirstOrDefault(i => i.Id == _selectedIds[0]);
            if (rit != null)
                DrawFloatingPill(WorldToScreenLocal(GetResizeHandleWorld(rit)) + new Vector2(12f, -12f), $"{rit.W:0.##} × {rit.H:0.##} u", Hex("#ffe047"));
        }

        if (_tool == ToolMode.Eraser && _overCanvas)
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

    private void DrawFloatingPill(Vector2 pos, string text, Color col)
    {
        GUIStyle st = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter };
        st.normal.textColor = col;
        Vector2 sz = st.CalcSize(new GUIContent(text));
        Rect r = new Rect(pos.x, pos.y, sz.x + 14f, 20f);
        EditorGUI.DrawRect(r, new Color(0.05f, 0.06f, 0.09f, 0.94f));
        DrawOutline(r, col, 1.5f);
        GUI.Label(r, text, st);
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

    private bool TryComputeAutoCameraBounds(out Rect worldRect)
    {
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        bool any = false;
        foreach (var it in _doc.Items)
        {
            if (it.IsOverlay || it.Shape == "cameraBounds" || it.Shape == "cameraZone") continue;
            Rect b = GetBounds(it);
            minX = Mathf.Min(minX, b.xMin); minY = Mathf.Min(minY, b.yMin);
            maxX = Mathf.Max(maxX, b.xMax); maxY = Mathf.Max(maxY, b.yMax);
            any = true;
        }
        if (!any) { worldRect = default; return false; }
        minX -= _doc.CamBufX; maxX += _doc.CamBufX;
        minY -= _doc.CamBufY; maxY += _doc.CamBufY;
        worldRect = Rect.MinMaxRect(minX, minY, maxX, maxY);
        return true;
    }

    private void DrawAutoCameraBoundsOverlay()
    {
        if (!_doc.AutoCamBounds) return;
        if (_doc.Items.Any(it => it.Shape == "cameraBounds" || it.Prefab == "LevelCameraBounds")) return;
        if (!TryComputeAutoCameraBounds(out Rect wb)) return;
        Vector2 tl = WorldToScreenLocal(new Vector2(wb.xMin, wb.yMax));
        Vector2 br = WorldToScreenLocal(new Vector2(wb.xMax, wb.yMin));
        Rect sr = new Rect(tl.x, tl.y, br.x - tl.x, br.y - tl.y);
        EditorGUI.DrawRect(sr, new Color(1f, 0.55f, 0.1f, 0.04f));
        DrawOutline(sr, new Color(1f, 0.55f, 0.1f, 0.65f), 1.5f);
        GUIStyle st = new GUIStyle(EditorStyles.miniBoldLabel); st.normal.textColor = Hex("#ffb347");
        GUI.Label(new Rect(sr.x + 6f, sr.y + 4f, 240f, 16f), $"AUTO CAM BOUNDS · {wb.width:0.#}×{wb.height:0.#}", st);
    }

    /* ================================================================
       CUSTOM NEON GLYPH RENDERER (1:1 Parity with HTML v25)
       ================================================================ */
    private void DrawPlacedItem(PlacedItem it, bool isGhost)
    {
        Rect b = GetBounds(it);
        Vector2 tl = WorldToScreenLocal(new Vector2(b.xMin, b.yMax));
        Vector2 br = WorldToScreenLocal(new Vector2(b.xMax, b.yMin));
        Rect sr = new Rect(tl.x, tl.y, Mathf.Max(8f, br.x - tl.x), Mathf.Max(6f, br.y - tl.y));
        Color col = ResolveColor(it.WorldColor, it.Color);
        if (isGhost) col.a = 0.52f;
        Vector2 piv = WorldToScreenLocal(GetCenterWorld(it));

        Matrix4x4 prev = GUI.matrix;
        if (Mathf.Abs(it.Rot) > 0.01f) GUIUtility.RotateAroundPivot(-it.Rot, piv);

        DrawNeonGlyph(sr, it.Shape, col, it.IsLedge, it.IsOneWay, it.W, it.H, false, it.ZoneTag, it.SetProps);

        if (it.Shape == "debugRespawn" && !isGhost && _ppu >= 11f)
        {
            int sl = Mathf.Clamp(Mathf.RoundToInt(GetSetNum(it.SetProps, "Slot", 1f)), 1, 3);
            string hk = GetSetStr(it.SetProps, "HotKey", sl == 2 ? "Digit9" : (sl == 3 ? "Digit0" : "Digit8"));
            string d = hk.StartsWith("Digit", StringComparison.OrdinalIgnoreCase) ? hk.Substring(5) : hk;
            GUIStyle ds = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter };
            ds.normal.textColor = sl == 2 ? Hex("#33ffe6") : (sl == 3 ? Hex("#ffd933") : Hex("#ff33e6"));
            GUI.Label(new Rect(sr.x - 20f, sr.y - 16f, sr.width + 40f, 15f), "DEBUG " + d, ds);
        }
        else if (!it.IsOverlay && _ppu >= 11f && it.Shape != "crackDash" && it.Shape != "crackPound" && it.Shape != "leak" && it.Shape != "leakSmall")
        {
            if (it.ShowDims)
            {
                string dimTxt = $"{it.W:0.##}×{it.H:0.##}";
                string fullTxt = string.IsNullOrEmpty(it.ShortName) ? dimTxt : $"{it.ShortName} {dimTxt}";
                GUIStyle ds = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter };
                ds.normal.textColor = new Color(1f, 1f, 1f, isGhost ? 0.55f : 0.94f);
                string txt = sr.width >= ds.CalcSize(new GUIContent(fullTxt)).x + 8f && sr.height >= 12f ? fullTxt : dimTxt;
                GUI.Label(sr, txt, ds);
            }
            else if (_ppu >= 15f && it.W >= 1.8f && it.H >= 0.45f)
            {
                GUIStyle ls = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter };
                ls.normal.textColor = new Color(1f, 1f, 1f, isGhost ? 0.55f : 0.88f);
                string shown = string.IsNullOrEmpty(it.DisplayName) ? it.Label : it.DisplayName;
                string lbl = (it.Shape == "laser" || it.Shape == "laserMove") ? $"{(it.Shape == "laserMove" ? "MoveLaser" : "Laser")} ({it.W:0.#}u)" : shown;
                GUI.Label(sr, lbl, ls);
            }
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
        if (it.Resize && it.Shape != "laser" && it.Shape != "laserMove")
        {
            Vector2 hPos = (it.ResizeWOnly || (it.TileOnResize && it.TileMode == "1d"))
                ? new Vector2(sr.xMax, sr.center.y)
                : new Vector2(sr.xMax, sr.yMax);
            Rect hr = new Rect(hPos.x - 5.5f, hPos.y - 5.5f, 11f, 11f);
            EditorGUI.DrawRect(hr, Hex("#ffe047"));
            DrawOutline(hr, Hex("#090a0f"), 1.2f);
        }

        GUI.matrix = prev;
    }

    private void DrawNeonGlyph(Rect r, string shape, Color color, bool isLedge, bool isOneWay, float worldW, float worldH, bool isIcon, string zoneTag, string setStr)
    {
        float x = r.x, y = r.y, w = r.width, h = r.height;
        if (isIcon)
        {
            if (shape == "earthPad") { float nh = Mathf.Max(11f, h * 0.46f); y += (h - nh) * 0.5f; h = nh; }
            else if (shape == "gravIce" || shape == "gravVapor" || shape == "pad" || shape == "oneway" || shape == "ledge")
            { float nh = Mathf.Max(8f, h * 0.34f); y += (h - nh) * 0.5f; h = nh; }
            else if (shape == "shipCannon" || shape == "laser" || shape == "laserMove" || shape == "spinArm")
            { float nh = h * 0.56f; y += (h - nh) * 0.5f; h = nh; }
            else if (shape.StartsWith("gate")) { float nw = w * 0.48f; x += (w - nw) * 0.5f; w = nw; }
            else if (shape == "icicle" || shape == "leak" || shape == "arch" || shape == "shardZone")
            { float nw = w * 0.72f; x += (w - nw) * 0.5f; w = nw; }
            r = new Rect(x, y, w, h);
        }

        Color fill = new Color(color.r, color.g, color.b, isOneWay ? 0.14f : 0.24f);
        Handles.BeginGUI();

        if (shape == "timeOrb" || shape == "timeOrbBig" || shape == "timeOrbMalus")
        {
            Texture2D tex = shape == "timeOrbBig" ? _texTimeOrbBig : (shape == "timeOrbMalus" ? _texTimeOrbMalus : _texTimeOrb);
            if (tex != null)
            {
                float pad = isIcon ? 2f : Mathf.Max(2f, Mathf.Min(w, h) * 0.14f);
                float sz = Mathf.Min(w, h) + pad * 2f;
                GUI.DrawTexture(new Rect(x + (w - sz) * 0.5f, y + (h - sz) * 0.5f, sz, sz), tex, ScaleMode.ScaleToFit);
            }
            else
            {
                Vector2 c = r.center; float rad = Mathf.Min(w, h) * 0.44f;
                Handles.color = color; Handles.DrawWireDisc(c, Vector3.forward, rad);
                Handles.DrawSolidDisc(c, Vector3.forward, rad * 0.35f);
            }
            if (!isIcon && w >= 12f)
            {
                GUIStyle ts = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 8 };
                ts.normal.textColor = color;
                GUI.Label(new Rect(x - 10f, y - 13f, w + 20f, 12f), shape == "timeOrbMalus" ? "-.5" : (shape == "timeOrbBig" ? "+1" : "+.5"), ts);
            }
        }
        else if (shape == "debugRespawn")
        {
            int sl = isIcon ? 1 : Mathf.Clamp(Mathf.RoundToInt(GetSetNum(setStr, "Slot", 1f)), 1, 3);
            string hk = isIcon ? "Digit8" : GetSetStr(setStr, "HotKey", sl == 2 ? "Digit9" : (sl == 3 ? "Digit0" : "Digit8"));
            string d = hk.StartsWith("Digit", StringComparison.OrdinalIgnoreCase) ? hk.Substring(5) : hk;
            Color sCol = sl == 2 ? Hex("#33ffe6") : (sl == 3 ? Hex("#ffd933") : Hex("#ff33e6"));
            Vector2 c = r.center;
            float rad = Mathf.Min(w, h) * 0.44f;
            Handles.color = new Color(sCol.r, sCol.g, sCol.b, 0.24f); Handles.DrawSolidDisc(c, Vector3.forward, rad);
            Handles.color = sCol; Handles.DrawWireDisc(c, Vector3.forward, rad);
            Handles.color = new Color(1f, 1f, 1f, 0.85f);
            Handles.DrawLine(new Vector2(c.x - rad * 0.6f, c.y), new Vector2(c.x + rad * 0.95f, c.y));
            Handles.DrawLine(new Vector2(c.x, c.y - rad * 0.6f), new Vector2(c.x, c.y + rad * 0.6f));
            Handles.DrawLine(new Vector2(c.x + rad * 0.62f, c.y - rad * 0.28f), new Vector2(c.x + rad * 0.98f, c.y));
            Handles.DrawLine(new Vector2(c.x + rad * 0.98f, c.y), new Vector2(c.x + rad * 0.62f, c.y + rad * 0.28f));
            GUIStyle bs = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = isIcon ? 9 : 10 };
            bs.normal.textColor = Color.white;
            GUI.Label(r, "D" + d, bs);
        }
        else if (shape == "cameraBounds")
        {
            Color tint = Hex("#ff8c1a");
            EditorGUI.DrawRect(r, new Color(1f, 0.55f, 0.1f, isIcon ? 0.14f : 0.05f));
            DrawOutline(r, tint, isIcon ? 2f : 2.2f);
            if (!isIcon)
            {
                GUIStyle cs = new GUIStyle(EditorStyles.miniBoldLabel); cs.normal.textColor = Hex("#ffb347");
                GUI.Label(new Rect(x + 8f, y + 4f, 220f, 16f), $"CAM BOUNDS · {worldW:0.#}×{worldH:0.#}", cs);
            }
        }
        else if (shape == "cameraZone")
        {
            bool chDist = GetSetBool(setStr, "ChangeDistance", true);
            float dist = GetSetNum(setStr, "CameraDistance", 40f);
            bool chOff = GetSetBool(setStr, "ChangeOffset", false);
            float blend = GetSetNum(setStr, "BlendTime", 0.8f);
            Color tint = isIcon ? color : (!chDist ? Hex("#a78bfa") : (dist <= 26f ? Hex("#fbbf24") : (dist >= 38f ? Hex("#38bdf8") : Hex("#818cf8"))));
            EditorGUI.DrawRect(r, new Color(tint.r, tint.g, tint.b, 0.11f));
            DrawOutline(r, new Color(tint.r, tint.g, tint.b, 0.7f), 1.4f);
            float sz = isIcon ? Mathf.Min(w, h) * 0.72f : Mathf.Min(40f, Mathf.Min(w, h) * 0.4f);
            float cx = x + w * 0.5f, cy = y + h * 0.5f;
            Rect body = new Rect(cx - sz * 0.38f, cy - sz * 0.18f, sz * 0.6f, sz * 0.42f);
            EditorGUI.DrawRect(body, new Color(tint.r, tint.g, tint.b, 0.35f));
            DrawOutline(body, Color.white, 1.2f);
            Handles.color = Color.white;
            Handles.DrawWireDisc(new Vector2(body.x + body.width * 0.28f, body.y - sz * 0.12f), Vector3.forward, sz * 0.12f);
            Handles.DrawWireDisc(new Vector2(body.x + body.width * 0.72f, body.y - sz * 0.12f), Vector3.forward, sz * 0.12f);
            if (!isIcon)
            {
                GUIStyle cs = new GUIStyle(EditorStyles.miniBoldLabel); cs.normal.textColor = tint;
                GUI.Label(new Rect(x + 6f, y + 4f, w - 10f, 16f), $"CAM · {(chDist ? $"DIST {dist:0}u" : "KEEP")}{(chOff ? " · OFF" : "")} · {blend:0.#}s", cs);
            }
        }
        else if (shape == "cacheBlock")
        {
            float rim = Mathf.Max(isIcon ? 4f : 3.5f, Mathf.Min(w, h) * 0.17f);
            EditorGUI.DrawRect(r, new Color(0.125f, 0.165f, 0.063f, 0.62f));
            DrawOutline(r, Hex("#f4fbd4"), rim);
        }
        else if (shape == "earthPad")
        {
            float bevel = Mathf.Min(w * 0.12f, h * 0.42f);
            Vector3[] deck = {
                new Vector3(x + bevel, y + 1f), new Vector3(x + w - bevel, y + 1f),
                new Vector3(x + w - 1f, y + h * 0.48f), new Vector3(x + w - bevel, y + h - 2f),
                new Vector3(x + bevel, y + h - 2f), new Vector3(x + 1f, y + h * 0.48f)
            };
            Handles.color = new Color(0.76f, 0.56f, 0.30f, 0.36f); Handles.DrawAAConvexPolygon(deck);
            Handles.color = Hex("#d99b43"); Handles.DrawPolyLine(deck[0], deck[1], deck[2], deck[3], deck[4], deck[5], deck[0]);
            EditorGUI.DrawRect(new Rect(x + bevel, y + 1f, w - bevel * 2f, Mathf.Max(3f, h * 0.24f)), Hex("#4ade80"));
            Handles.color = Hex("#fde68a"); Handles.DrawLine(new Vector2(x + bevel * 1.3f, y + h - 1f), new Vector2(x + w - bevel * 1.3f, y + h - 1f));
            Handles.color = Color.white;
            float cx = x + w * 0.5f, cy = y + h * 0.62f, cs = Mathf.Min(w * 0.12f, h * 0.24f);
            Handles.DrawLine(new Vector2(cx - cs, cy - cs * 0.55f), new Vector2(cx, cy + cs * 0.65f));
            Handles.DrawLine(new Vector2(cx, cy + cs * 0.65f), new Vector2(cx + cs, cy - cs * 0.55f));
        }
        else if (shape == "elevator")
        {
            EditorGUI.DrawRect(r, new Color(0.9f, 0.56f, 0.04f, 0.34f));
            DrawOutline(r, Hex("#f59e0b"), 2f);
            EditorGUI.DrawRect(new Rect(x + 1f, y + 1f, Mathf.Max(1f, w - 2f), Mathf.Max(2f, h * 0.16f)), Hex("#fbbf24"));
            Handles.color = Hex("#fef3c7");
            float cx = x + (isIcon ? w * 0.5f : Mathf.Min(16f, w * 0.18f)), cy = y + h * 0.56f, cs = Mathf.Min(5f, h * 0.28f);
            Handles.DrawLine(new Vector2(cx - cs, cy + cs * 0.5f), new Vector2(cx, cy - cs * 0.6f));
            Handles.DrawLine(new Vector2(cx, cy - cs * 0.6f), new Vector2(cx + cs, cy + cs * 0.5f));
        }
        else if (shape == "crackDash" || shape == "crackPound")
        {
            int hits = Mathf.Clamp(Mathf.RoundToInt(GetSetNum(setStr, "HitsToBreak", 1f)), 1, 3);
            EditorGUI.DrawRect(r, new Color(color.r, color.g, color.b, hits == 1 ? 0.18f : (hits == 2 ? 0.28f : 0.40f)));
            DrawOutline(r, color, hits == 3 ? 3f : (hits == 2 ? 2.2f : 1.6f));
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
            { Handles.DrawLine(new Vector2(cx - s * 0.7f, cy - s), new Vector2(cx + s * 0.8f, cy)); Handles.DrawLine(new Vector2(cx + s * 0.8f, cy), new Vector2(cx - s * 0.7f, cy + s)); }
            else
            { Handles.DrawLine(new Vector2(cx - s, cy - s * 0.6f), new Vector2(cx, cy + s * 0.8f)); Handles.DrawLine(new Vector2(cx, cy + s * 0.8f), new Vector2(cx + s, cy - s * 0.6f)); }
            if (!isIcon && w >= 18f)
            {
                Rect bg = new Rect(x + w - 15f, y + 2f, 13f, 13f);
                EditorGUI.DrawRect(bg, new Color(0.04f, 0.04f, 0.07f, 0.85f));
                GUIStyle hs = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 9 };
                hs.normal.textColor = hits == 3 ? Color.white : color;
                GUI.Label(bg, hits.ToString(), hs);
            }
        }
        else if (shape == "slope" || shape == "slopeClimb")
        {
            Vector3 p0 = new Vector3(x, y + h), p1 = new Vector3(x + w, y), p2 = new Vector3(x + w, y + h);
            Handles.color = shape == "slopeClimb" ? new Color(1f, 0.88f, 0.25f, 0.55f) : fill;
            Handles.DrawAAConvexPolygon(p0, p1, p2);
            Handles.color = shape == "slopeClimb" ? Hex("#fef08a") : color;
            Handles.DrawPolyLine(p0, p1, p2, p0);
            if (shape == "slopeClimb")
            {
                float mx = x + w * 0.56f, my = y + h * 0.56f, cs = Mathf.Min(w, h) * 0.16f;
                Handles.color = Color.white;
                Handles.DrawLine(new Vector2(mx - cs * 0.8f, my + cs * 0.2f), new Vector2(mx + cs * 0.5f, my - cs * 0.5f));
                Handles.DrawLine(new Vector2(mx + cs * 0.5f, my - cs * 0.5f), new Vector2(mx + cs * 0.2f, my + cs * 0.8f));
            }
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
            Vector2 c = r.center; Handles.color = Hex("#051923");
            if (shape == "polarityElec")
            {
                Handles.DrawLine(new Vector2(c.x + 2f, c.y - 5f), new Vector2(c.x - 2f, c.y));
                Handles.DrawLine(new Vector2(c.x - 2f, c.y), new Vector2(c.x + 2f, c.y));
                Handles.DrawLine(new Vector2(c.x + 2f, c.y), new Vector2(c.x - 2f, c.y + 5f));
            }
            else
            {
                Handles.DrawLine(new Vector2(c.x, c.y - 5f), new Vector2(c.x, c.y + 5f));
                Handles.DrawLine(new Vector2(c.x - 3f, c.y - 2f), new Vector2(c.x, c.y - 5f));
                Handles.DrawLine(new Vector2(c.x + 3f, c.y - 2f), new Vector2(c.x, c.y - 5f));
                Handles.DrawLine(new Vector2(c.x - 3f, c.y + 2f), new Vector2(c.x, c.y + 5f));
                Handles.DrawLine(new Vector2(c.x + 3f, c.y + 2f), new Vector2(c.x, c.y + 5f));
            }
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
            Handles.color = Color.white; Handles.DrawLine(new Vector2(x, y + 3f), new Vector2(x + w, y + 3f));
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
            Vector2 c = r.center; float sz = Mathf.Min(w, h) * 0.38f;
            Vector3[] kite = { new Vector3(c.x, c.y - sz), new Vector3(c.x + sz * 0.7f, c.y), new Vector3(c.x, c.y + sz), new Vector3(c.x - sz * 0.7f, c.y) };
            Handles.color = new Color(color.r, color.g, color.b, 0.75f); Handles.DrawAAConvexPolygon(kite);
            Handles.color = Color.white; Handles.DrawPolyLine(kite[0], kite[1], kite[2], kite[3], kite[0]);
            if (!isIcon)
            {
                GUIStyle ss = new GUIStyle(EditorStyles.miniBoldLabel); ss.normal.textColor = color;
                GUI.Label(new Rect(x + 4f, y + 2f, 65f, 14f), string.IsNullOrEmpty(zoneTag) ? "SHARDS" : zoneTag, ss);
            }
        }
        else if (shape == "laser" || shape == "laserMove")
        {
            float ew = isIcon ? Mathf.Max(5f, w * 0.22f) : Mathf.Min(12f, Mathf.Max(6f, h * 0.8f));
            Color endCol = shape == "laserMove" ? Hex("#fbbf24") : Hex("#50ebff");
            EditorGUI.DrawRect(new Rect(x, y + h * 0.1f, ew, h * 0.8f), endCol);
            EditorGUI.DrawRect(new Rect(x + w - ew, y + h * 0.1f, ew, h * 0.8f), endCol);
            EditorGUI.DrawRect(new Rect(x + ew, y + h * 0.32f, w - ew * 2f, Mathf.Max(3f, h * 0.36f)), color);
            EditorGUI.DrawRect(new Rect(x + ew, y + h * 0.45f, w - ew * 2f, 1.5f), Color.white);
            if (shape == "laserMove")
            {
                float cx = x + w * 0.5f, cy = y + h * 0.5f, ah = Mathf.Max(7f, h * 0.75f);
                Handles.color = Hex("#fde047");
                Handles.DrawLine(new Vector2(cx, cy - ah), new Vector2(cx, cy + ah));
            }
        }
        else if (shape == "orb")
        {
            Vector2 c = r.center; float rad = Mathf.Min(w, h) * 0.44f;
            DrawEllipseOutline(c, rad, rad * 0.72f, -0.25f, Hex("#e0fbff"));
            Handles.color = color; Handles.DrawSolidDisc(c, Vector3.forward, rad * 0.46f);
            Handles.color = Color.white; Handles.DrawSolidDisc(c, Vector3.forward, rad * 0.2f);
            Handles.color = color;
            Handles.DrawSolidDisc(c + new Vector2(-0.75f, -0.65f) * rad, Vector3.forward, isIcon ? 1.4f : 2.1f);
            Handles.DrawSolidDisc(c + new Vector2(0.8f, -0.5f) * rad, Vector3.forward, isIcon ? 1.4f : 2.1f);
            Handles.DrawSolidDisc(c + new Vector2(0.7f, 0.65f) * rad, Vector3.forward, isIcon ? 1.4f : 2.1f);
            Handles.DrawSolidDisc(c + new Vector2(-0.55f, 0.8f) * rad, Vector3.forward, isIcon ? 1.4f : 2.1f);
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
            Vector2 c = r.center; Handles.color = color;
            if (shape == "gateFire") { Handles.color = new Color(color.r, color.g, color.b, 0.78f); Handles.DrawSolidDisc(new Vector2(c.x, c.y + h * 0.05f), Vector3.forward, w * 0.24f); }
            else if (shape == "gateWater") { DrawEllipseOutline(c, w * 0.24f, h * 0.16f, 0f, color); }
            else if (shape == "gateAir") { DrawEllipseOutline(c, w * 0.26f, h * 0.18f, 0.4f, color); }
            else
            {
                Handles.DrawLine(new Vector2(c.x - w * 0.2f, c.y - h * 0.15f), new Vector2(c.x + w * 0.2f, c.y));
                Handles.DrawLine(new Vector2(c.x + w * 0.2f, c.y), new Vector2(c.x - w * 0.15f, c.y + h * 0.15f));
            }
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
        else if (shape == "updraft")
        {
            EditorGUI.DrawRect(r, fill); DrawOutline(r, color, 1.6f);
            Handles.color = Color.white;
            int n = isIcon ? 2 : Mathf.Max(2, Mathf.FloorToInt(h / 20f));
            for (int i = 0; i < n; i++)
            {
                float cy = y + h - (i + 0.5f) * (h / n);
                Handles.DrawLine(new Vector2(x + w * 0.22f, cy + 4f), new Vector2(x + w * 0.5f, cy - 4f));
                Handles.DrawLine(new Vector2(x + w * 0.5f, cy - 4f), new Vector2(x + w * 0.78f, cy + 4f));
            }
        }
        else if (shape == "dashBoost" || shape == "dashHold" || shape == "gustLane" || shape == "conveyor")
        {
            EditorGUI.DrawRect(r, fill);
            DrawOutline(r, shape == "conveyor" ? Color.white : color, 1.8f);
            Handles.color = Color.white;
            int n = isIcon ? 1 : Mathf.Max(1, Mathf.FloorToInt(w / 18f));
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
            Vector2 c = r.center; float rad = Mathf.Min(w, h) * 0.43f;
            Handles.color = color; Handles.DrawSolidDisc(c, Vector3.forward, rad * 0.2f);
            for (int i = 0; i < 3; i++) DrawEllipseOutline(c, rad, rad * 0.36f, i * Mathf.PI / 3f, color);
        }
        else if (shape == "arch")
        {
            float rad = w * 0.48f;
            Vector3[] pts = new Vector3[17];
            pts[0] = new Vector3(x, y + h);
            for (int i = 0; i <= 14; i++)
            {
                float a = Mathf.PI - (i / 14f) * Mathf.PI;
                pts[i + 1] = new Vector3(x + w * 0.5f + Mathf.Cos(a) * rad, y + rad - Mathf.Sin(a) * rad);
            }
            pts[16] = new Vector3(x + w, y + h);
            Handles.color = fill; Handles.DrawAAConvexPolygon(pts);
            Handles.color = color; Handles.DrawPolyLine(pts);
            Handles.DrawLine(pts[16], pts[0]);
        }
        else if (shape == "oneway")
        {
            EditorGUI.DrawRect(r, fill);
            Handles.color = color;
            Handles.DrawDottedLine(new Vector2(x, y), new Vector2(x + w, y), 3f);
            Handles.DrawDottedLine(new Vector2(x + w, y), new Vector2(x + w, y + h), 3f);
            Handles.DrawDottedLine(new Vector2(x + w, y + h), new Vector2(x, y + h), 3f);
            Handles.DrawDottedLine(new Vector2(x, y + h), new Vector2(x, y), 3f);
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
       v25 DEC-15 PHYSICS BALL RULER, EDGE-AWARE PADS, DASH ZONES & FREE AIM (G)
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

    private static ArcResult SimAsymArc(float sx, float sy, float vx0, float vy0,
        float gUp = 70f, float gDown = 98f, float maxFall = 28f, float sideKeep = 0.6f,
        bool stickHeld = true, float? steerVx = null, float boostAccel = 0f, float boostMax = 30f,
        float stopBelowY = -999f, float maxTime = 2.1f)
    {
        float dt = 1f / 300f;
        float x = sx, y = sy, vx = vx0, vy = vy0, t = 0f;
        float boostCap = Mathf.Max(16f, Mathf.Abs(vx0));
        if (stopBelowY < -900f) stopBelowY = sy - 6f;
        Vector2 peak = new Vector2(sx, sy);
        var pts = new List<Vector2> { new Vector2(sx, sy) };
        int steps = Mathf.CeilToInt(maxTime / dt);
        for (int i = 1; i <= steps; i++)
        {
            t += dt;
            float prevVy = vy;
            vy = vy > 0f ? (vy - gUp * dt) : Mathf.Max(-maxFall, vy - gDown * dt);
            if (stickHeld)
            {
                if (boostAccel > 0f && steerVx.HasValue && Mathf.Abs(steerVx.Value) > 0.01f)
                {
                    boostCap = Mathf.Min(boostMax, boostCap + boostAccel * dt);
                    float tgt = Mathf.Sign(steerVx.Value) * boostCap;
                    float diff = tgt - vx;
                    vx += Mathf.Sign(diff) * Mathf.Min(Mathf.Abs(diff), 80f * dt);
                }
                else if (steerVx.HasValue)
                {
                    float st = steerVx.Value;
                    if (!(t <= sideKeep && Mathf.Sign(vx) == Mathf.Sign(st) && Mathf.Abs(vx) > Mathf.Abs(st)))
                    {
                        float diff = st - vx;
                        vx += Mathf.Sign(diff) * Mathf.Min(Mathf.Abs(diff), 80f * dt);
                    }
                }
            }
            x += vx * dt;
            y += (prevVy + vy) * 0.5f * dt;
            if (y > peak.y) peak = new Vector2(x, y);
            if (i % 5 == 0) pts.Add(new Vector2(x, y));
            if (vy < 0f && y <= stopBelowY) { pts.Add(new Vector2(x, y)); break; }
        }
        return new ArcResult { Pts = pts, Peak = peak };
    }

    private static float FindCrossingX(List<Vector2> pts, float targetY)
    {
        for (int i = 1; i < pts.Count; i++)
        {
            Vector2 a = pts[i - 1], b = pts[i];
            if ((a.y >= targetY && b.y <= targetY) || (a.y <= targetY && b.y >= targetY))
            {
                float denom = b.y - a.y;
                float f = Mathf.Abs(denom) > 1e-5f ? (targetY - a.y) / denom : 0f;
                return a.x + (b.x - a.x) * f;
            }
        }
        return pts.Count > 0 ? pts[pts.Count - 1].x : 0f;
    }

    private void DrawSimCurve(ArcResult sim, Color col, float dash = 3f)
    {
        if (sim.Pts == null || sim.Pts.Count < 2) return;
        Handles.BeginGUI();
        Handles.color = col;
        Vector2 prev = WorldToScreenLocal(sim.Pts[0]);
        for (int i = 1; i < sim.Pts.Count; i++)
        {
            Vector2 p = WorldToScreenLocal(sim.Pts[i]);
            Handles.DrawDottedLine(prev, p, dash);
            prev = p;
        }
        Handles.EndGUI();
    }

    private void DrawLabelCenter(Vector2 screenPos, string text, Color col)
    {
        GUIStyle st = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter };
        st.normal.textColor = col;
        Vector2 sz = st.CalcSize(new GUIContent(text));
        GUI.Label(new Rect(screenPos.x - sz.x * 0.5f - 4f, screenPos.y - sz.y * 0.5f, sz.x + 8f, sz.y + 2f), text, st);
    }

    private void DrawGroundPoundRuler(PlacedItem it, Vector2? customAnchor = null)
    {
        Rect b = GetBounds(it);
        Vector2 c = GetCenterWorld(it);
        bool isHover = it.Label == "Orb_Earth";
        float normalStr = isHover ? 0f : GetSetNum(it.SetProps, "LaunchStrength", 26f);
        float gpStr = GetSetNum(it.SetProps, "GroundPoundLaunchStrength", isHover ? 40f : 36.5f);
        bool alongUp = GetSetBool(it.SetProps, "LaunchAlongPadUp", true);
        bool useRot = alongUp && Mathf.Abs(it.Rot) >= 1f;
        float keepT = GetSetNum(it.SetProps, "SideSpeedKeepTime", 0.6f);
        int dir = _rulerMode == "left" ? -1 : 1;

        if (useRot)
        {
            Vector2 up = RotVec(0f, 1f, it.Rot);
            Vector2 right = RotVec(1f, 0f, it.Rot);
            float localX = 0f;
            if (customAnchor.HasValue)
            {
                Vector2 d = customAnchor.Value - c;
                localX = Mathf.Clamp(Vector2.Dot(d, right), -b.width * 0.5f, b.width * 0.5f);
            }
            else if (_overCanvas)
            {
                Vector2 d = _lastMouseWorld - c;
                float lx = Vector2.Dot(d, right), ly = Vector2.Dot(d, up);
                if (Mathf.Abs(lx) <= b.width * 0.85f && Mathf.Abs(ly) <= 2.2f)
                    localX = Mathf.Clamp(SnapCustom(lx, 0.25f), -b.width * 0.5f, b.width * 0.5f);
            }
            float sx = c.x + right.x * localX + up.x * (b.height * 0.5f + 0.5f);
            float sy = c.y + right.y * localX + up.y * (b.height * 0.5f + 0.5f);
            int throwDir = up.x >= 0f ? 1 : -1;
            DrawBallAt(sx, sy, 0.92f, Hex("#facc15"));

            var gpHeld = SimAsymArc(sx, sy, up.x * gpStr, up.y * gpStr, sideKeep: keepT, stickHeld: true, steerVx: throwDir * 16f, stopBelowY: sy - 6f);
            var gpRel = SimAsymArc(sx, sy, up.x * gpStr, up.y * gpStr, sideKeep: keepT, stickHeld: false, stopBelowY: sy - 6f);
            DrawSimCurve(gpRel, new Color(0.99f, 0.88f, 0.28f, 0.55f), 2f);
            DrawSimCurve(gpHeld, Hex("#facc15"), 3f);
            DrawBallAt(gpHeld.Peak.x, gpHeld.Peak.y, 0.55f, Hex("#facc15"));
            float gpGapH = Mathf.Abs(FindCrossingX(gpHeld.Pts, sy) - sx);
            float gpGapR = Mathf.Abs(FindCrossingX(gpRel.Pts, sy) - sx);
            DrawLabelCenter(WorldToScreenLocal(gpHeld.Peak) + new Vector2(0f, -16f), $"GP Diag +{gpHeld.Peak.y - sy:0.0}u · Held {gpGapH:0.0}u / Rel {gpGapR:0.0}u", Hex("#facc15"));

            if (!isHover)
            {
                var spHeld = SimAsymArc(sx, sy, up.x * normalStr, up.y * normalStr, sideKeep: keepT, stickHeld: true, steerVx: throwDir * 16f, stopBelowY: sy - 6f);
                var spRel = SimAsymArc(sx, sy, up.x * normalStr, up.y * normalStr, sideKeep: keepT, stickHeld: false, stopBelowY: sy - 6f);
                DrawSimCurve(spRel, new Color(0.22f, 0.74f, 0.97f, 0.48f), 2f);
                DrawSimCurve(spHeld, Hex("#38bdf8"), 3f);
                DrawBallAt(spHeld.Peak.x, spHeld.Peak.y, 0.45f, Hex("#38bdf8"));
                float spGapH = Mathf.Abs(FindCrossingX(spHeld.Pts, sy) - sx);
                float spGapR = Mathf.Abs(FindCrossingX(spRel.Pts, sy) - sx);
                DrawLabelCenter(WorldToScreenLocal(spHeld.Peak) + new Vector2(0f, -14f), $"Spring +{spHeld.Peak.y - sy:0.0}u · Held {spGapH:0.0}u / Rel {spGapR:0.0}u", Hex("#38bdf8"));
            }
            return;
        }

        // Straight pad — anchor slides smoothly across entire width including left/right edges!
        float topY = b.yMax;
        float ax = dir == 1 ? (b.xMax - 0.5f) : (b.xMin + 0.5f);
        if (customAnchor.HasValue)
            ax = Mathf.Clamp(customAnchor.Value.x, b.xMin, b.xMax);
        else if (_overCanvas && _lastMouseWorld.x >= b.xMin - 1.5f && _lastMouseWorld.x <= b.xMax + 1.5f && _lastMouseWorld.y >= b.yMin - 2f && _lastMouseWorld.y <= topY + 4f)
            ax = Mathf.Clamp(SnapCustom(_lastMouseWorld.x, 0.25f), b.xMin, b.xMax);

        float sy0 = topY + 0.5f;
        float normalH = Mathf.Round((normalStr * normalStr / 140f) * 10f) / 10f;
        float gpH = Mathf.Round((gpStr * gpStr / 140f) * 10f) / 10f;
        DrawBallAt(ax, sy0, 0.92f, Hex("#facc15"));

        if (!isHover)
        {
            var spRun = SimAsymArc(ax, sy0, dir * 16f, normalStr, stickHeld: true, steerVx: dir * 16f, stopBelowY: sy0 - 4f);
            var spWalk = SimAsymArc(ax, sy0, dir * 11f, normalStr, stickHeld: true, steerVx: dir * 11f, stopBelowY: sy0 - 4f);
            DrawSimCurve(spWalk, new Color(0.18f, 0.83f, 0.75f, 0.52f), 2f);
            DrawSimCurve(spRun, Hex("#38bdf8"), 3f);
            DrawBallAt(spRun.Peak.x, spRun.Peak.y, 0.45f, Hex("#38bdf8"));
            DrawLabelCenter(WorldToScreenLocal(spRun.Peak) + new Vector2(0f, -15f), $"Spring +{normalH:0.0}u · Run {Mathf.Abs(FindCrossingX(spRun.Pts, sy0) - ax):0.0}u / Walk {Mathf.Abs(FindCrossingX(spWalk.Pts, sy0) - ax):0.0}u", Hex("#38bdf8"));
        }

        var gpRun = SimAsymArc(ax, sy0, 0f, gpStr, stickHeld: true, steerVx: dir * 16f, stopBelowY: sy0 - 4f);
        var gpWalk = SimAsymArc(ax, sy0, 0f, gpStr, stickHeld: true, steerVx: dir * 11f, stopBelowY: sy0 - 4f);
        DrawSimCurve(gpWalk, new Color(0.98f, 0.57f, 0.24f, 0.48f), 2f);
        DrawSimCurve(gpRun, Hex("#facc15"), 3f);
        DrawBallAt(gpRun.Peak.x, gpRun.Peak.y, 0.65f, Hex("#facc15"));
        DrawLabelCenter(WorldToScreenLocal(gpRun.Peak) + new Vector2(0f, -16f), $"GP Launch +{gpH:0.0}u · Run {Mathf.Abs(FindCrossingX(gpRun.Pts, sy0) - ax):0.0}u / Walk {Mathf.Abs(FindCrossingX(gpWalk.Pts, sy0) - ax):0.0}u", Hex("#facc15"));
    }

    private void DrawDashZoneRuler(PlacedItem it, Vector2? customEntry = null)
    {
        Rect b = GetBounds(it);
        Vector2 c = GetCenterWorld(it);
        bool isHold = it.Shape == "dashHold";
        float spd = GetSetNum(it.SetProps, isHold ? "HoldLaunchSpeed" : "BoostSpeed", 26f);
        float dur = GetSetNum(it.SetProps, isHold ? "HoldLaunchTime" : "BoostTime", 0.25f);
        float exitSpd = GetSetNum(it.SetProps, isHold ? "HoldExitSpeed" : "ExitSpeed", 18f);
        float dist = spd * dur;
        Vector2 dirVec = RotVec(1f, 0f, it.Rot);
        Vector2 perpVec = RotVec(0f, 1f, it.Rot);

        // DashHold always launches from center (DKC barrel); DashBoost starts where ball touches trigger edge
        Vector2 startW = c;
        if (!isHold)
        {
            if (customEntry.HasValue) startW = customEntry.Value;
            else if (_overCanvas)
            {
                Vector2 d = _lastMouseWorld - c;
                float lx = Vector2.Dot(d, dirVec), ly = Vector2.Dot(d, perpVec);
                if (Mathf.Abs(lx) <= b.width * 0.5f + 1.2f && Mathf.Abs(ly) <= b.height * 0.5f + 1.2f)
                    startW = c + dirVec * Mathf.Clamp(SnapCustom(lx, 0.25f), -b.width * 0.5f - 0.5f, b.width * 0.5f)
                               + perpVec * Mathf.Clamp(SnapCustom(ly, 0.25f), -b.height * 0.5f, b.height * 0.5f);
                else
                    startW = c - dirVec * (b.width * 0.5f + 0.5f);
            }
            else startW = c - dirVec * (b.width * 0.5f + 0.5f);
        }

        Vector2 exitW = startW + dirVec * dist;
        Vector2 pStart = WorldToScreenLocal(startW);
        Vector2 pExit = WorldToScreenLocal(exitW);
        Color mainCol = isHold ? Hex("#ff5a36") : Hex("#ffa62b");

        DrawBallAt(startW.x, startW.y, 0.88f, mainCol);
        Handles.BeginGUI();
        Handles.color = mainCol;
        Handles.DrawAAPolyLine(3f, pStart, pExit);
        DrawArrowHead(pStart, pExit, Color.white);
        Handles.color = Color.white;
        Handles.DrawLine(new Vector2(pExit.x - 8f, pExit.y), new Vector2(pExit.x + 8f, pExit.y));
        Handles.DrawLine(new Vector2(pExit.x, pExit.y - 8f), new Vector2(pExit.x, pExit.y + 8f));
        Handles.EndGUI();
        DrawBallAt(exitW.x, exitW.y, 0.72f, Hex("#fde047"));
        DrawLabelCenter((pStart + pExit) * 0.5f + new Vector2(0f, -12f), $"{(isHold ? "Hold Throw" : "Boost")} {dist:0.##}u ({spd:0.#}×{dur:0.##}s · Exit {exitSpd:0.#})", Hex("#fde047"));

        float vxExit = dirVec.x * exitSpd, vyExit = dirVec.y * exitSpd;
        int hDir = Mathf.Abs(dirVec.x) > 0.08f ? (dirVec.x > 0f ? 1 : -1) : 0;

        if (dirVec.y > 0.08f)
        {
            var simHeld = SimAsymArc(exitW.x, exitW.y, vxExit, vyExit, gUp: 70f, stickHeld: true, steerVx: hDir * 18f, boostAccel: hDir != 0 ? 12f : 0f, stopBelowY: exitW.y - 6f);
            var simCut = SimAsymArc(exitW.x, exitW.y, vxExit, vyExit, gUp: 175f, stickHeld: false, stopBelowY: exitW.y - 6f);
            DrawSimCurve(simCut, new Color(0.98f, 0.57f, 0.24f, 0.62f), 2f);
            DrawSimCurve(simHeld, Hex("#4ade80"), 3f);
            DrawBallAt(simHeld.Peak.x, simHeld.Peak.y, 0.55f, Hex("#4ade80"));
            DrawLabelCenter(WorldToScreenLocal(simHeld.Peak) + new Vector2(0f, -15f), $"Jump Held +{simHeld.Peak.y - exitW.y:0.00}u (tot +{simHeld.Peak.y - startW.y:0.0}u)", Hex("#86efac"));
            DrawLabelCenter(WorldToScreenLocal(simCut.Peak) + new Vector2(0f, 15f), $"Jump Cut +{simCut.Peak.y - exitW.y:0.00}u", Hex("#fdba74"));
        }
        else
        {
            var simHeld = SimAsymArc(exitW.x, exitW.y, vxExit, vyExit, stickHeld: true, steerVx: (hDir != 0 ? hDir : 1) * exitSpd, boostAccel: 12f, stopBelowY: exitW.y - 6f);
            var simRel = SimAsymArc(exitW.x, exitW.y, vxExit, vyExit, stickHeld: false, stopBelowY: exitW.y - 6f);
            DrawSimCurve(simRel, new Color(0.22f, 0.74f, 0.97f, 0.62f), 2f);
            DrawSimCurve(simHeld, Hex("#4ade80"), 3f);
            foreach (float drop in new[] { 2f, 4f })
            {
                float cx = FindCrossingX(simHeld.Pts, exitW.y - drop);
                Vector2 pt = WorldToScreenLocal(new Vector2(cx, exitW.y - drop));
                Handles.BeginGUI(); Handles.color = Hex("#4ade80"); Handles.DrawSolidDisc(pt, Vector3.forward, 3.5f); Handles.EndGUI();
                DrawLabelCenter(pt + new Vector2(hDir >= 0 ? 34f : -34f, 0f), $"-{drop:0}u: {Mathf.Abs(cx - startW.x):0.0}u", Hex("#86efac"));
            }
        }

        // +4.2u bonus Fire Dash from exit
        int fDir = Mathf.Abs(dirVec.x) > 0.1f ? (dirVec.x > 0f ? 1 : -1) : (_rulerMode == "left" ? -1 : 1);
        Vector2 pFire = WorldToScreenLocal(new Vector2(exitW.x + fDir * 4.2f, exitW.y));
        Handles.BeginGUI(); Handles.color = new Color(0.98f, 0.57f, 0.24f, 0.5f); Handles.DrawDottedLine(pExit, pFire, 3f); Handles.EndGUI();
        DrawLabelCenter((pExit + pFire) * 0.5f + new Vector2(0f, -10f), "+4.2u Dash", Hex("#fdba74"));
    }

    private void DrawGravityFlipRuler(float ox, float oy, int yDir, string lbl)
    {
        int dir = _rulerMode == "left" ? -1 : 1;
        float startY = oy + yDir * 0.5f;
        Color col = yDir > 0 ? Hex("#e8d8ff") : Hex("#78f0ff");
        DrawBallAt(ox, startY, 0.92f, col);
        Vector2 p0 = WorldToScreenLocal(new Vector2(ox, startY));
        Vector2 p1 = WorldToScreenLocal(new Vector2(ox, startY + yDir * 11f));
        Handles.BeginGUI();
        Handles.color = col; Handles.DrawDottedLine(p0, p1, 3f); DrawArrowHead(p0, p1, col);
        Handles.color = Hex("#38bdf8");
        Vector2 prev = p0;
        for (int i = 1; i <= 20; i++)
        {
            float t = (i / 20f) * 0.4f;
            Vector2 p = WorldToScreenLocal(new Vector2(ox + dir * 16f * t, startY + yDir * (10f * t + 35f * t * t)));
            Handles.DrawDottedLine(prev, p, 3f); prev = p;
        }
        Handles.EndGUI();
        Vector2 pEnd = WorldToScreenLocal(new Vector2(ox + dir * 16f * 0.36f, startY + yDir * 10f));
        DrawBallAt(ox + dir * 16f * 0.36f, startY + yDir * 10f, 0.52f, Hex("#38bdf8"));
        DrawLabelCenter(pEnd + new Vector2(0f, -yDir * 16f), $"{lbl} · 10u in 0.36s", Hex("#bae6fd"));
    }

    private void DrawEnvEffectRuler(PlacedItem it, float ox, float oy)
    {
        int dir = _rulerMode == "left" ? -1 : 1;
        if (it.Shape == "conveyor")
        {
            float beltSpd = GetSetNum(it.SetProps, "Speed", 7f);
            float a = NormAngle(it.Rot);
            int bDirX = Mathf.Abs(a) >= 135f ? -1 : (Mathf.Abs(a) <= 45f ? 1 : 0);
            float sy = oy + 0.5f;
            DrawBallAt(ox, sy, 0.92f, Hex("#e5e5b8"));
            var simR = SimAsymArc(ox, sy, dir * 16f + bDirX * beltSpd, 21f, sideKeep: 0.4f, stickHeld: true, steerVx: dir * 16f, stopBelowY: sy - 4f);
            DrawSimCurve(simR, Hex("#facc15"), 3f);
            DrawLabelCenter(WorldToScreenLocal(simR.Peak) + new Vector2(0f, -15f), $"Conveyor Jump: {Mathf.Abs(FindCrossingX(simR.Pts, sy) - ox):0.0}u", Hex("#fef08a"));
        }
        else if (it.Shape == "gustLane")
        {
            float pushSpd = GetSetNum(it.SetProps, "PushSpeed", 18f);
            Vector2 dv = RotVec(1f, 0f, it.Rot);
            Rect b = GetBounds(it); Vector2 c = GetCenterWorld(it);
            Vector2 loc = RotVec(ox - c.x, oy - c.y, -it.Rot);
            float rem = Mathf.Max(0.5f, b.width * 0.5f - loc.x);
            Vector2 ex = new Vector2(ox + dv.x * rem, oy + dv.y * rem);
            DrawBallAt(ox, oy, 0.9f, Hex("#e6e6c8"));
            Handles.BeginGUI(); Handles.color = Hex("#fef08a"); Handles.DrawAAPolyLine(2.5f, WorldToScreenLocal(new Vector2(ox, oy)), WorldToScreenLocal(ex)); Handles.EndGUI();
            var sim = SimAsymArc(ex.x, ex.y, dv.x * pushSpd, dv.y * pushSpd, sideKeep: 0.5f, stickHeld: true, steerVx: (dv.x >= 0 ? 1 : -1) * 16f, stopBelowY: ex.y - 6f);
            DrawSimCurve(sim, Hex("#38bdf8"), 3f);
            DrawLabelCenter(WorldToScreenLocal(ex) + new Vector2(0f, -14f), $"Gust {pushSpd:0.#}u/s → Exit", Hex("#fef08a"));
        }
        else if (it.Shape == "updraft")
        {
            float riseSpd = GetSetNum(it.SetProps, "RiseSpeed", 9f);
            float topY = GetBounds(it).yMax;
            DrawBallAt(ox, oy, 0.9f, Hex("#cbd5e1"));
            Vector2 p0 = WorldToScreenLocal(new Vector2(ox, oy)), p1 = WorldToScreenLocal(new Vector2(ox, topY));
            Handles.BeginGUI(); Handles.color = Hex("#38bdf8"); Handles.DrawDottedLine(p0, p1, 3f); DrawArrowHead(p0, p1, Hex("#38bdf8")); Handles.EndGUI();
            DrawBallAt(ox, topY, 0.55f, Hex("#38bdf8"));
            var sim = SimAsymArc(ox, topY, dir * 16f, riseSpd, stickHeld: true, steerVx: dir * 16f, stopBelowY: topY - 8f);
            DrawSimCurve(sim, Color.white, 3f);
            DrawLabelCenter(p1 + new Vector2(0f, -16f), $"Updraft {riseSpd:0.#}u/s → Exit", Hex("#bae6fd"));
        }
        else if (it.Shape == "poolZone")
        {
            bool isFloat = it.Label == "Pool_Float" || it.ZoneTag == "FLOAT";
            float gScale = isFloat ? 0.221f : 0.3f;
            float vy0 = isFloat ? (21f * GetSetNum(it.SetProps, "JumpScale", 0.97f)) : GetSetNum(it.SetProps, "StrokeStrength", 9f);
            float vx0 = dir * 11.2f;
            float sy = oy + 0.5f;
            DrawBallAt(ox, sy, 0.9f, isFloat ? Hex("#22e57a") : Hex("#2e8bff"));
            var sim = SimAsymArc(ox, sy, vx0, vy0, gUp: 70f * gScale, gDown: 70f * gScale, maxFall: GetSetNum(it.SetProps, "MaxSinkSpeed", 5f), stickHeld: true, steerVx: vx0, stopBelowY: sy - 6f);
            DrawSimCurve(sim, isFloat ? Hex("#4ade80") : Hex("#60a5fa"), 3f);
            DrawLabelCenter(WorldToScreenLocal(sim.Peak) + new Vector2(0f, -14f), isFloat ? $"Float Jump +{sim.Peak.y - sy:0.0}u" : $"Swim Stroke +{sim.Peak.y - sy:0.0}u", isFloat ? Hex("#86efac") : Hex("#93c5fd"));
        }
    }

    private void DrawHorizontalJumpRuler(float ox, float oy, int dir)
    {
        float sy = oy + 0.5f;
        DrawBallAt(ox - dir * 0.5f, sy, 0.95f, Hex("#ffd166"));
        var wSim = SimAsymArc(ox, sy, dir * 11f, 21f, stickHeld: true, steerVx: dir * 11f, stopBelowY: sy);
        var rSim = SimAsymArc(ox, sy, dir * 16f, 21f, stickHeld: true, steerVx: dir * 16f, stopBelowY: sy);
        DrawSimCurve(wSim, Hex("#4ade80"), 3f);
        DrawSimCurve(rSim, Hex("#facc15"), 3f);
        DrawLabelCenter(WorldToScreenLocal(wSim.Peak) + new Vector2(0f, -12f), "Walk 6.1u", Hex("#4ade80"));
        DrawLabelCenter(WorldToScreenLocal(rSim.Peak) + new Vector2(0f, -12f), "Run 8.9u", Hex("#facc15"));

        // Run + Dash 13.0u
        Handles.BeginGUI();
        Handles.color = Hex("#fb923c");
        Vector2 dStart = WorldToScreenLocal(rSim.Peak);
        Vector2 dEnd = WorldToScreenLocal(new Vector2(rSim.Peak.x + dir * 4.2f, rSim.Peak.y));
        Handles.DrawDottedLine(dStart, dEnd, 3f);
        Handles.EndGUI();
        var afterDash = SimAsymArc(rSim.Peak.x + dir * 4.2f, rSim.Peak.y, dir * 16f, 0f, stickHeld: true, steerVx: dir * 16f, stopBelowY: sy);
        DrawSimCurve(afterDash, Hex("#fb923c"), 3f);
        DrawBallAt(rSim.Peak.x + dir * 4.2f, rSim.Peak.y, 0.45f, Hex("#fb923c"));
        DrawLabelCenter(dEnd + new Vector2(0f, -16f), "Run+Dash 13.0u", Hex("#fb923c"));

        // Air DJ 15.3u (+6.3u)
        var djSim = SimAsymArc(rSim.Peak.x, rSim.Peak.y, dir * 16f, 21f, stickHeld: true, steerVx: dir * 16f, stopBelowY: sy);
        DrawSimCurve(djSim, Color.white, 3f);
        DrawBallAt(djSim.Peak.x, djSim.Peak.y, 0.35f, Color.white);
        DrawLabelCenter(WorldToScreenLocal(djSim.Peak) + new Vector2(0f, -15f), "Air DJ 15.3u (+6.3u)", Color.white);
    }

    private void DrawVerticalJumpRuler(float ax, float ay, int yDir)
    {
        string sign = yDir >= 0 ? "+" : "-";
        DrawBallAt(ax, ay + yDir * 0.5f, 0.92f, yDir >= 0 ? Hex("#ffd166") : Hex("#a78bfa"));
        Vector2 p0 = WorldToScreenLocal(new Vector2(ax, ay));
        Vector2 pTop = WorldToScreenLocal(new Vector2(ax, ay + yDir * 6.3f));
        Handles.BeginGUI();
        Handles.color = yDir >= 0 ? Hex("#94a3b8") : Hex("#a78bfa");
        Handles.DrawDottedLine(p0, pTop, 3f); DrawArrowHead(p0, pTop, yDir >= 0 ? Hex("#38bdf8") : Hex("#c084fc"));
        float hb = Mathf.Max(20f, 1.15f * _ppu);
        (float h, string col, string lbl)[] ticks = {
            (1.26f, "#2dd4bf", $"{sign}1.26u Tap Jump"),
            (2.7f,  "#4ade80", $"{sign}2.7u Comfy (85%)"),
            (3.15f, "#facc15", $"{sign}3.15u Max 1-Jump"),
            (6.3f,  "#ffffff", $"{sign}6.3u Air DJ")
        };
        foreach (var tk in ticks)
        {
            Vector2 pt = WorldToScreenLocal(new Vector2(ax, ay + yDir * tk.h));
            Handles.color = Hex(tk.col);
            Handles.DrawLine(new Vector2(pt.x - hb, pt.y), new Vector2(pt.x + hb, pt.y));
            GUIStyle st = new GUIStyle(EditorStyles.miniBoldLabel); st.normal.textColor = Hex(tk.col);
            GUI.Label(new Rect(pt.x + hb + 6f, pt.y - 7f, 140f, 16f), tk.lbl, st);
        }
        Handles.EndGUI();
    }

    private PlacedItem FindFreeAimContext(float ox, float oy, out string ctxType)
    {
        float padR = 0.55f;
        bool NearLocal(PlacedItem it, float mx, float my)
        {
            Rect b = GetBounds(it); Vector2 c = GetCenterWorld(it);
            Vector2 d = new Vector2(ox - c.x, oy - c.y);
            if (Mathf.Abs(it.Rot) > 0.01f) d = RotVec(d.x, d.y, -it.Rot);
            return Mathf.Abs(d.x) <= b.width * 0.5f + mx && Mathf.Abs(d.y) <= b.height * 0.5f + my;
        }
        for (int i = _doc.Items.Count - 1; i >= 0; i--)
        {
            var it = _doc.Items[i];
            if ((it.Label == "BouncePad" || it.Label == "Orb_Earth") && NearLocal(it, padR, padR + 0.35f)) { ctxType = "pad"; return it; }
        }
        for (int i = _doc.Items.Count - 1; i >= 0; i--)
        {
            var it = _doc.Items[i];
            if ((it.Shape == "dashHold" || it.Shape == "dashBoost") && NearLocal(it, padR, padR)) { ctxType = it.Shape; return it; }
        }
        for (int i = _doc.Items.Count - 1; i >= 0; i--)
        {
            var it = _doc.Items[i];
            if ((it.Shape == "gravVapor" || it.Shape == "gravIce" || it.Shape == "polarityFlip") && NearLocal(it, padR, padR + 0.25f)) { ctxType = "grav"; return it; }
        }
        for (int i = _doc.Items.Count - 1; i >= 0; i--)
        {
            var it = _doc.Items[i];
            if (it.Shape == "slopeClimb" && NearLocal(it, 1.0f, 0.8f)) { ctxType = "slopeClimb"; return it; }
            if ((it.Shape == "conveyor" || it.Shape == "gustLane" || it.Shape == "updraft") && NearLocal(it, padR, padR)) { ctxType = "env"; return it; }
        }
        for (int i = _doc.Items.Count - 1; i >= 0; i--)
        {
            var it = _doc.Items[i];
            if (it.Shape == "poolZone" && NearLocal(it, 0.1f, 0.1f)) { ctxType = "env"; return it; }
        }
        ctxType = ""; return null;
    }

    private void DrawFreeBallRuler()
    {
        float ox = SnapCustom(_lastMouseWorld.x, 0.25f);
        float oy = SnapCustom(_lastMouseWorld.y, 0.25f);
        Vector2 sp = WorldToScreenLocal(new Vector2(ox, oy));
        var hit = FindFreeAimContext(ox, oy, out string ctxType);

        string tag = hit == null ? "" :
            ctxType == "pad" ? $" · {hit.Label} BOUNCE" :
            ctxType == "dashBoost" ? " · DASH BOOST" :
            ctxType == "dashHold" ? " · DASH HOLD (CENTER)" :
            ctxType == "grav" ? " · GRAVITY FLIP" : $" · {hit.Label.ToUpperInvariant()}";

        Handles.BeginGUI();
        Handles.color = hit != null ? Hex("#38bdf8") : Hex("#facc15");
        Handles.DrawLine(new Vector2(sp.x - 9f, sp.y), new Vector2(sp.x + 9f, sp.y));
        Handles.DrawLine(new Vector2(sp.x, sp.y - 9f), new Vector2(sp.x, sp.y + 9f));
        Handles.EndGUI();

        GUIStyle fs = new GUIStyle(EditorStyles.miniBoldLabel); fs.normal.textColor = hit != null ? Hex("#7dd3fc") : Hex("#fef08a");
        GUI.Label(new Rect(sp.x + 11f, sp.y + 4f, 240f, 16f), $"FREE ({ox:0.##}, {oy:0.##}){tag}", fs);

        if (hit != null)
        {
            if (ctxType == "pad") { DrawGroundPoundRuler(hit, new Vector2(ox, oy)); return; }
            if (ctxType == "dashBoost") { DrawDashZoneRuler(hit, new Vector2(ox, oy)); return; }
            if (ctxType == "dashHold") { DrawDashZoneRuler(hit, null); return; }
            if (ctxType == "slopeClimb") { DrawSlopeClimbRuler(hit); return; }
            if (ctxType == "grav")
            {
                int yDir = hit.Shape == "gravIce" ? -1 : (hit.Shape == "gravVapor" ? 1 : (GetSetStr(hit.SetProps, "Target", "Toggle") == "ToFloor" ? -1 : 1));
                DrawGravityFlipRuler(ox, oy, yDir, hit.Label); return;
            }
            if (ctxType == "env") { DrawEnvEffectRuler(hit, ox, oy); return; }
        }

        // Wall-kick auto-detect near vertical wall face
        for (int i = 0; i < _doc.Items.Count; i++)
        {
            var it = _doc.Items[i];
            if (it.IsOverlay || it.Shape == "oneway") continue;
            Rect ob = GetBounds(it);
            if (ob.height < 2.5f || oy < ob.yMin - 0.5f || oy > ob.yMax + 0.3f) continue;
            int kDir = 0; float faceX = ox;
            if (Mathf.Abs(ox - ob.xMax) <= 1.25f) { kDir = 1; faceX = ob.xMax; }
            else if (Mathf.Abs(ox - ob.xMin) <= 1.25f) { kDir = -1; faceX = ob.xMin; }
            if (kDir != 0)
            {
                float sx = faceX + kDir * 0.5f;
                DrawBallAt(sx, oy, 0.92f, Hex("#38bdf8"));
                var sim = SimAsymArc(sx, oy, kDir * 12f, 20f, sideKeep: 0.15f, stickHeld: true, steerVx: kDir * 16f, stopBelowY: oy - 4f);
                DrawSimCurve(sim, Hex("#38bdf8"), 3f);
                DrawBallAt(sim.Peak.x, sim.Peak.y, 0.55f, Hex("#38bdf8"));
                DrawLabelCenter(WorldToScreenLocal(sim.Peak) + new Vector2(0f, -15f), "Wall Kick (+2.86u)", Hex("#38bdf8"));
                break;
            }
        }

        if (_rulerMode == "up") DrawVerticalJumpRuler(ox, oy, 1);
        else if (_rulerMode == "down") DrawVerticalJumpRuler(ox, oy, -1);
        else DrawHorizontalJumpRuler(ox, oy, _rulerMode == "left" ? -1 : 1);
    }

    private void DrawSmartBallRuler(PlacedItem it)
    {
        if (it.IsOverlay) return;
        Rect b = GetBounds(it);
        if (_rulerMode == "up" || _rulerMode == "down")
        {
            int yDir = _rulerMode == "up" ? 1 : -1;
            float ay = yDir == 1 ? b.yMax : b.yMin;
            float ax = _overCanvas ? Mathf.Clamp(SnapCustom(_lastMouseWorld.x, 0.25f), b.xMin, b.xMax) : b.center.x;
            DrawVerticalJumpRuler(ax, ay, yDir); return;
        }
        if (it.Shape == "slopeClimb") { DrawSlopeClimbRuler(it); return; }
        if (it.Label == "BouncePad" || it.Label == "Orb_Earth") { DrawGroundPoundRuler(it); return; }
        if (it.Shape == "dashBoost" || it.Shape == "dashHold") { DrawDashZoneRuler(it); return; }
        if (it.Shape == "gravVapor" || it.Shape == "gravIce" || it.Shape == "polarityFlip")
        {
            int yDir = it.Shape == "gravIce" ? -1 : (it.Shape == "gravVapor" ? 1 : (GetSetStr(it.SetProps, "Target", "Toggle") == "ToFloor" ? -1 : 1));
            DrawGravityFlipRuler(b.center.x, yDir > 0 ? b.yMax : b.yMin, yDir, it.Label); return;
        }
        if (it.Shape == "conveyor" || it.Shape == "gustLane" || it.Shape == "updraft")
        {
            int d = _rulerMode == "left" ? -1 : 1;
            DrawEnvEffectRuler(it, it.Shape == "conveyor" ? (d == 1 ? b.xMax : b.xMin) : b.center.x, it.Shape == "conveyor" ? b.yMax : b.center.y);
            return;
        }
        if (it.Label == "Wall_1x12" || (it.Shape == "grid" && b.height >= 3f && b.height > b.width)) { DrawWaterWallJumpPreviz(it); return; }

        int dir = _rulerMode == "left" ? -1 : 1;
        DrawHorizontalJumpRuler(dir == 1 ? b.xMax : b.xMin, b.yMax, dir);
    }

    private void DrawSlopeClimbRuler(PlacedItem it)
    {
        Rect b = GetBounds(it);
        int dir = _rulerMode == "left" ? -1 : 1;
        float edgeX = dir == 1 ? b.xMax : b.xMin;
        float baseY = b.yMax;
        float mem18 = 5.4f, mem22 = 6.6f;

        // Flat-floor Slope Memory zone (0.3s * speed)
        Vector2 sA = WorldToScreenLocal(new Vector2(Mathf.Min(edgeX, edgeX + dir * mem18), baseY + 0.35f));
        Vector2 sB = WorldToScreenLocal(new Vector2(Mathf.Max(edgeX, edgeX + dir * mem18), baseY - 0.15f));
        Rect memR = new Rect(sA.x, sA.y, sB.x - sA.x, sB.y - sA.y);
        EditorGUI.DrawRect(memR, new Color(0.98f, 0.8f, 0.08f, 0.14f));
        DrawOutline(memR, new Color(0.98f, 0.8f, 0.08f, 0.75f), 1.4f);
        DrawLabelCenter(new Vector2(memR.center.x, memR.yMax + 10f), $"Flat memory (0.3s): {mem18:0.#}u @18 · {mem22:0.#}u @22", Hex("#fde047"));

        // Detect vertical wall inside memory zone
        Rect hitWall = default; bool hasWall = false; float bestD = 999f;
        foreach (var other in _doc.Items)
        {
            if (other.Id == it.Id || other.IsOverlay || other.Shape == "oneway") continue;
            Rect ob = GetBounds(other);
            if (ob.height < 1f || ob.yMin > baseY + 0.6f || ob.yMax <= baseY + 0.4f) continue;
            float d = dir == 1 ? (ob.xMin - edgeX) : (edgeX - ob.xMax);
            if (d >= -0.15f && d <= mem22 + 0.15f && d < bestD) { bestD = d; hitWall = ob; hasWall = true; }
        }

        float wallFaceX = hasWall ? (dir == 1 ? hitWall.xMin : hitWall.xMax) : edgeX;
        float ballX = wallFaceX - dir * 0.5f;
        float capH = (22f * 22f) / 60f; // 8.07u
        Vector2 pBase = WorldToScreenLocal(new Vector2(ballX, baseY));
        Vector2 pCap = WorldToScreenLocal(new Vector2(ballX, baseY + capH));

        Handles.BeginGUI();
        Handles.color = Hex("#facc15"); Handles.DrawDottedLine(pBase, pCap, 3f); DrawArrowHead(pBase, pCap, Hex("#fde047"));
        DrawBallAt(ballX, baseY + 0.5f, 0.92f, Hex("#facc15"));
        float hb = Mathf.Max(16f, 0.85f * _ppu);
        (float spd, string col, string lbl)[] tiers = {
            (17f, "#38bdf8", "Min (17)"),
            (18f, "#4ade80", "Boost Exit (18)"),
            (20f, "#facc15", "Boost (20)"),
            (22f, "#fb923c", "Strong (22)"),
            (24.5f, "#f472b6", "Cap (24.5+)")
        };
        foreach (var tk in tiers)
        {
            float up = Mathf.Min(tk.spd * 0.9f, 22f);
            float h = (up * up) / 60f;
            Vector2 pt = WorldToScreenLocal(new Vector2(ballX, baseY + h));
            Handles.color = Hex(tk.col);
            Handles.DrawLine(new Vector2(pt.x - hb, pt.y), new Vector2(pt.x + hb, pt.y));
            GUIStyle st = new GUIStyle(EditorStyles.miniBoldLabel); st.normal.textColor = Hex(tk.col);
            GUI.Label(new Rect(dir == 1 ? (pt.x + hb + 5f) : (pt.x - hb - 145f), pt.y - 7f, 145f, 16f), $"+{h:0.0}u {tk.lbl}", st);
        }
        Handles.EndGUI();
    }

    private void DrawWaterWallJumpPreviz(PlacedItem wallItem)
    {
        Rect wb = GetBounds(wallItem);
        Rect bestOpp = default; bool hasOpp = false; float bestGap = 999f; int side = 1;
        foreach (var other in _doc.Items)
        {
            if (other.Id == wallItem.Id || other.IsOverlay || other.Shape == "oneway") continue;
            Rect ob = GetBounds(other);
            if (ob.height < 2f) continue;
            float overlapY = Mathf.Min(wb.yMax, ob.yMax) - Mathf.Max(wb.yMin, ob.yMin);
            if (overlapY < 1.5f) continue;
            float gapR = ob.xMin - wb.xMax;
            if (gapR >= 1.5f && gapR <= 7.5f && gapR < bestGap) { bestGap = gapR; bestOpp = ob; hasOpp = true; side = 1; }
            float gapL = wb.xMin - ob.xMax;
            if (gapL >= 1.5f && gapL <= 7.5f && gapL < bestGap) { bestGap = gapL; bestOpp = ob; hasOpp = true; side = -1; }
        }
        float hopH = 2.6f;
        if (hasOpp)
        {
            float leftX = side == 1 ? wb.xMax : bestOpp.xMax, rightX = side == 1 ? bestOpp.xMin : wb.xMin;
            float startY = Mathf.Max(wb.yMin, bestOpp.yMin) + 0.8f, endY = Mathf.Min(wb.yMax, bestOpp.yMax);
            Color col = (bestGap >= 2.8f && bestGap <= 5.2f) ? Hex("#38bdf8") : (bestGap < 2.8f ? Hex("#facc15") : Hex("#fb7185"));
            Vector2 m1 = WorldToScreenLocal(new Vector2(leftX, endY + 0.4f)), m2 = WorldToScreenLocal(new Vector2(rightX, endY + 0.4f));
            Handles.BeginGUI(); Handles.color = col; Handles.DrawLine(m1, m2); Handles.EndGUI();
            DrawLabelCenter((m1 + m2) * 0.5f + new Vector2(0f, -12f), $"Wall-Jump Shaft: {bestGap:0.0}u", col);
            float curY = startY; bool onLeft = true; int hops = 0;
            DrawBallAt(leftX + 0.5f, curY, 0.95f, Hex("#38bdf8"));
            while (curY + hopH <= endY + 1.2f && hops < 10)
            {
                float x0 = onLeft ? leftX + 0.5f : rightX - 0.5f, x1 = onLeft ? rightX - 0.5f : leftX + 0.5f;
                float y0 = curY, y1 = curY + hopH;
                Handles.BeginGUI(); Handles.color = col;
                Vector2 prev = Vector2.zero;
                for (int i = 0; i <= 12; i++)
                {
                    float t = i / 12f;
                    Vector2 p = WorldToScreenLocal(new Vector2(Mathf.Lerp(x0, x1, t), y0 + hopH * t + 0.65f * Mathf.Sin(t * Mathf.PI)));
                    if (i > 0) Handles.DrawDottedLine(prev, p, 3f); prev = p;
                }
                Handles.EndGUI();
                DrawBallAt(x1, y1, 0.52f, Hex("#38bdf8"));
                curY = y1; onLeft = !onLeft; hops++;
            }
        }
        else
        {
            int dir = _rulerMode == "left" ? -1 : 1;
            float wx = dir == 1 ? wb.xMax : wb.xMin;
            float zMinX = dir == 1 ? wx + 3f : wx - 5f, zMaxX = dir == 1 ? wx + 5f : wx - 3f;
            Vector2 s3 = WorldToScreenLocal(new Vector2(zMinX, wb.yMax)), s5 = WorldToScreenLocal(new Vector2(zMaxX, wb.yMin));
            Rect zone = new Rect(s3.x, s3.y, s5.x - s3.x, s5.y - s3.y);
            EditorGUI.DrawRect(zone, new Color(0.22f, 0.74f, 0.97f, 0.08f));
            DrawOutline(zone, new Color(0.22f, 0.74f, 0.97f, 0.7f), 1.4f);
            DrawLabelCenter(new Vector2(zone.center.x, zone.y - 10f), "Opposing wall (3–5u) · [F=Flip]", Hex("#38bdf8"));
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
            Handles.color = col; Handles.DrawWireDisc(c, Vector3.forward, armLen * _ppu);
            Handles.DrawDottedLine(c, WorldToScreenLocal(cw + RotVec(armLen, 0f, it.Rot)), 3f);
            DrawLabelCenter(new Vector2(c.x, c.y - armLen * _ppu - 10f), $"R={armLen:0.#}u · {tipSpeed:0.0} u/s{(tooFast ? " TOO FAST!" : "")}", col);
        }
        else if (it.Shape == "beam1" || it.Shape == "beam2" || it.Shape == "beam3")
        {
            float len = GetSetNum(it.SetProps, "Length", 2.5f);
            Handles.color = new Color(1f, 0.2f, 0.8f, 0.6f); Handles.DrawWireDisc(c, Vector3.forward, len * _ppu);
        }
        else if (it.Shape == "stomp")
        {
            float drop = GetSetNum(it.SetProps, "Drop", 6f);
            float hw = it.W * 0.5f, hh = it.H * 0.5f;
            Vector3[] pts = {
                WorldToScreenLocal(cw + RotVec(-hw, -hh, it.Rot)), WorldToScreenLocal(cw + RotVec(hw, -hh, it.Rot)),
                WorldToScreenLocal(cw + RotVec(hw, -hh - drop, it.Rot)), WorldToScreenLocal(cw + RotVec(-hw, -hh - drop, it.Rot))
            };
            Handles.color = new Color(0.78f, 0.14f, 1f, 0.12f); Handles.DrawAAConvexPolygon(pts);
            Handles.color = Hex("#e879f9"); Handles.DrawPolyLine(pts[0], pts[1], pts[2], pts[3], pts[0]);
            Vector2 a1 = WorldToScreenLocal(cw + RotVec(0f, -hh, it.Rot)), a2 = WorldToScreenLocal(cw + RotVec(0f, -hh - drop, it.Rot));
            Handles.DrawDottedLine(a1, a2, 3f); DrawArrowHead(a1, a2, Hex("#e879f9"));
        }
        else if (it.Shape == "firejet")
        {
            float flH = GetSetNum(it.SetProps, "Height", 3f);
            Vector2 baseW = cw + RotVec(0f, -it.H * 0.5f, it.Rot);
            Vector2 t1 = WorldToScreenLocal(baseW + RotVec(0f, 0.5f, it.Rot));
            Vector2 t2 = WorldToScreenLocal(baseW + RotVec(0f, 0.5f + flH, it.Rot));
            Handles.color = Hex("#ff6428"); Handles.DrawDottedLine(t1, t2, 3f); DrawArrowHead(t1, t2, Hex("#ff9a5c"));
            DrawLabelCenter(t2 + new Vector2(26f, 0f), $"Flame {flH:0.#}u", Hex("#ff9a5c"));
        }
        else if (it.Shape == "leaper")
        {
            float h = GetSetNum(it.SetProps, "Height", 5f);
            Vector2 apex = WorldToScreenLocal(cw + RotVec(0f, h, it.Rot));
            Handles.color = Hex("#fb923c"); Handles.DrawDottedLine(c, apex, 3f); DrawArrowHead(c, apex, Hex("#fb923c"));
        }
        else if (it.Shape == "icicle")
        {
            float rng = GetSetNum(it.SetProps, "TriggerRange", 8f);
            Vector2 end = WorldToScreenLocal(cw + RotVec(0f, -rng, it.Rot));
            Handles.color = Hex("#fde047"); Handles.DrawDottedLine(c, end, 3f); DrawArrowHead(c, end, Hex("#fde047"));
        }
        else if (it.Shape == "moving" || it.Shape == "elevator" || it.Shape == "saw")
        {
            Vector2 tr = GetSetVec2(it.SetProps, "Travel", Vector2.zero);
            if (tr.sqrMagnitude > 0.001f)
            {
                Vector2 p2 = WorldToScreenLocal(cw + RotVec(tr.x, tr.y, it.Rot));
                Color col = it.Shape == "elevator" ? Hex("#f59e0b") : (it.Shape == "moving" ? Hex("#ffd60a") : Hex("#ff2a6d"));
                Handles.color = col; Handles.DrawDottedLine(c, p2, 3f); DrawArrowHead(c, p2, col);
            }
        }
        else if (it.Shape == "laserMove")
        {
            float td = GetSetNum(it.SetProps, "TravelDistance", 4f);
            Vector2 side = RotVec(0f, td, it.Rot);
            Vector2 p2 = WorldToScreenLocal(cw + side);
            Handles.color = Hex("#fb923c"); Handles.DrawDottedLine(c, p2, 3f); DrawArrowHead(c, p2, Hex("#fb923c"));
        }
        else if (it.Shape == "leak" || it.Shape == "leakSmall")
        {
            float kr = GetSetNum(it.SetProps, "KillRadius", 1.7f);
            Handles.color = new Color(0.98f, 0.8f, 0.08f, 0.65f); Handles.DrawWireDisc(c, Vector3.forward, kr * _ppu);
            Vector2 dr = GetSetVec2(it.SetProps, "Drift", Vector2.zero);
            if (dr.sqrMagnitude > 0.001f)
            {
                Vector2 p2 = WorldToScreenLocal(cw + dr);
                Handles.color = Hex("#4dffdb"); Handles.DrawDottedLine(c, p2, 3f); DrawArrowHead(c, p2, Hex("#4dffdb"));
            }
        }
        else if (it.Shape == "cannon" || it.Shape == "shipCannon")
        {
            float rng = GetSetNum(it.SetProps, "Range", 16f);
            Vector2 p2 = WorldToScreenLocal(cw + RotVec(rng, 0f, it.Rot));
            Color col = it.Shape == "shipCannon" ? Hex("#22d3ee") : Hex("#ff465a");
            Handles.color = col; Handles.DrawDottedLine(c, p2, 4f); DrawArrowHead(c, p2, col);
        }
        else if (it.Shape == "dashBoost" || it.Shape == "dashHold")
        {
            bool isHold = it.Shape == "dashHold";
            float dist = GetSetNum(it.SetProps, isHold ? "HoldLaunchSpeed" : "BoostSpeed", 26f) * GetSetNum(it.SetProps, isHold ? "HoldLaunchTime" : "BoostTime", 0.25f);
            Vector2 p2 = WorldToScreenLocal(cw + RotVec(dist, 0f, it.Rot));
            Color col = isHold ? Hex("#ff5028") : Hex("#ffa62b");
            Handles.color = col; Handles.DrawDottedLine(c, p2, 3f); DrawArrowHead(c, p2, col);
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
        Handles.color = Hex("#c084fc"); Handles.DrawWireDisc(piv, Vector3.forward, r);
        for (int deg = 0; deg < 360; deg += 45)
        {
            float a = -deg * Mathf.Deg2Rad; Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Handles.DrawLine(piv + d * (r - 5f), piv + d * (r + 5f));
        }
        float rad = -item.Rot * Mathf.Deg2Rad; Vector2 n = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        Handles.color = Hex("#ffe047"); Handles.DrawLine(piv, piv + n * (r + 12f));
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
        if (st.IsArrow) DrawArrowHead(WorldToScreenLocal(st.Points[0]), WorldToScreenLocal(st.Points[st.Points.Count - 1]), st.StrokeColor);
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
       CANVAS INPUT EVENTS (INCLUDING DRAG-TO-TILE & SECONDARY HANDLES)
       ================================================================ */
    private void HandleCanvasEvents(Rect localRect)
    {
        if (_draggingSpec != null) return;
        Event e = Event.current;
        if (e.type == EventType.MouseMove && (_tool == ToolMode.Stamp || _tool == ToolMode.Eraser || _rulerFree || _showRuler || _draggingSpec != null))
            Repaint();
        if (!localRect.Contains(e.mousePosition) && !_isPanning && !_isDraggingItems && !_isDraggingNote && !_isResizingItem && !_isTilingItem && !_isDraggingRange && !_isRotatingItem && !_isMarqueeSelecting && !_isErasing && _activeStroke == null)
            return;

        Vector2 wPos = ScreenToWorldLocal(e.mousePosition);

        if (e.type == EventType.ScrollWheel)
        {
            if (e.shift)
            {
                float[] steps = { 0.25f, 0.5f, 1.0f };
                int idx = Array.FindIndex(steps, s => Mathf.Abs(s - _snapStep) < 0.05f);
                if (idx < 0) idx = 2;
                idx = (idx + (e.delta.y < 0 ? 1 : steps.Length - 1)) % steps.Length;
                _snapStep = steps[idx];
                ShowNotification(new GUIContent($"Grid Snap: {_snapStep:0.##} u"));
            }
            else
            {
                float oldPpu = _ppu;
                _ppu = Mathf.Clamp(_ppu * (e.delta.y < 0 ? 1.12f : 0.89f), 8f, 72f);
                _panOffset = e.mousePosition - (e.mousePosition - _panOffset) * (_ppu / oldPpu);
            }
            e.Use(); Repaint(); return;
        }

        if (e.type == EventType.MouseDown && (e.button == 2 || (e.button == 0 && (e.alt || _tool == ToolMode.Hand))))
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
                    PushUndo(); _isRotatingItem = true;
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
                    var kh = GetSecondaryHandleWorld(sel);
                    if (kh.Valid && Vector2.Distance(e.mousePosition, WorldToScreenLocal(kh.WorldPos)) <= 12f)
                    {
                        PushUndo(); _isDraggingRange = true; _activeRangeHandle = kh; e.Use(); return;
                    }
                    if (sel.Resize && sel.Shape != "laser" && sel.Shape != "laserMove")
                    {
                        Vector2 hs = WorldToScreenLocal(GetResizeHandleWorld(sel));
                        if (Vector2.Distance(e.mousePosition, hs) <= 15f)
                        {
                            if (sel.TileOnResize)
                            {
                                _isTilingItem = true; _tilePreview.Clear(); _tileCols = 1; _tileRows = 1;
                                e.Use(); return;
                            }
                            PushUndo(); _isResizingItem = true; _dragStartMouse = wPos; _resizeStartSize = new Vector2(sel.W, sel.H);
                            e.Use(); return;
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

            if (_isTilingItem && _selectedIds.Count == 1)
            {
                var it = _doc.Items.FirstOrDefault(i => i.Id == _selectedIds[0]);
                if (it != null) { BuildTilePreview(it, wPos); e.Use(); Repaint(); }
                return;
            }

            if (_isDraggingRange && _selectedIds.Count == 1)
            {
                var it = _doc.Items.FirstOrDefault(i => i.Id == _selectedIds[0]);
                if (it != null)
                {
                    Vector2 c = GetCenterWorld(it);
                    Vector2 dw = wPos - c;
                    if (_activeRangeHandle.IsKillRadius)
                    {
                        float r = Mathf.Max(0.5f, SnapCustom(dw.magnitude, 0.25f));
                        it.SetProps = SetSetVal(it.SetProps, "KillRadius", r.ToString("0.##", CultureInfo.InvariantCulture));
                    }
                    else if (_activeRangeHandle.IsLaserTravel)
                    {
                        Vector2 loc = RotVec(dw.x, dw.y, -it.Rot);
                        it.SetProps = SetSetVal(it.SetProps, "TravelDistance", SnapCustom(loc.y, 0.5f).ToString("0.##", CultureInfo.InvariantCulture));
                    }
                    else if (_activeRangeHandle.Radial)
                        it.SetProps = SetSetVal(it.SetProps, _activeRangeHandle.Key, Mathf.Max(_activeRangeHandle.Min, SnapCustom(dw.magnitude, 0.5f)).ToString("0.##", CultureInfo.InvariantCulture));
                    else if (_activeRangeHandle.IsLaser)
                    {
                        Vector2 loc = RotVec(dw.x, dw.y, -it.Rot);
                        float len = Mathf.Max(_activeRangeHandle.Min, SnapCustom(loc.x * 2f, 0.5f));
                        it.W = len; it.SetProps = SetSetVal(it.SetProps, "Length", len.ToString("0.##", CultureInfo.InvariantCulture));
                    }
                    else if (_activeRangeHandle.IsFireJet)
                    {
                        Vector2 baseW = c + RotVec(0f, -it.H * 0.5f, it.Rot);
                        Vector2 loc = RotVec(wPos.x - baseW.x, wPos.y - baseW.y, -it.Rot);
                        float fh = Mathf.Max(0.5f, SnapCustom(loc.y - 0.5f, 0.5f));
                        it.SetProps = SetSetVal(it.SetProps, "Height", fh.ToString("0.##", CultureInfo.InvariantCulture));
                    }
                    else if (_activeRangeHandle.IsTravel || _activeRangeHandle.IsDrift)
                    {
                        Vector2 loc = RotVec(dw.x, dw.y, _activeRangeHandle.IsDrift ? 0f : -it.Rot);
                        if (e.shift) { if (Mathf.Abs(loc.x) >= Mathf.Abs(loc.y)) loc.y = 0f; else loc.x = 0f; }
                        string val = _activeRangeHandle.IsDrift
                            ? string.Format(CultureInfo.InvariantCulture, "({0:0.##},{1:0.##})", SnapCustom(loc.x, 0.5f), SnapCustom(loc.y, 0.5f))
                            : string.Format(CultureInfo.InvariantCulture, "({0:0.##},{1:0.##},0)", SnapCustom(loc.x, 0.5f), SnapCustom(loc.y, 0.5f));
                        it.SetProps = SetSetVal(it.SetProps, _activeRangeHandle.Key, val);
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
                        if (!sel.ResizeWOnly) sel.H = Mathf.Max(sel.MinH, SnapCustom(_resizeStartSize.y + rawDh, step));
                    }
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
            if (_isTilingItem)
            {
                if (_tilePreview.Count > 0 && _selectedIds.Count == 1)
                {
                    PushUndo();
                    var createdIds = new List<string> { _selectedIds[0] };
                    foreach (var gt in _tilePreview)
                    {
                        gt.Id = Guid.NewGuid().ToString("N").Substring(0, 8);
                        _doc.Items.Add(gt);
                        createdIds.Add(gt.Id);
                    }
                    _selectedIds.Clear(); _selectedIds.AddRange(createdIds);
                    ShowNotification(new GUIContent($"Stamped {createdIds.Count}× tiles!"));
                }
                _tilePreview.Clear();
                _isTilingItem = false;
            }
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
                    if (_lockCamBounds && it.Shape == "cameraBounds") continue;
                    if (GetBounds(it).Overlaps(mw) && !_selectedIds.Contains(it.Id)) _selectedIds.Add(it.Id);
                }
                _isMarqueeSelecting = false;
            }
            _isDraggingItems = false; _isDraggingNote = false; _isResizingItem = false;
            _isDraggingRange = false; _isRotatingItem = false; _isErasing = false;
            e.Use(); Repaint();
        }
    }

    private void BuildTilePreview(PlacedItem it, Vector2 mouseW)
    {
        _tilePreview.Clear();
        Vector2 c = GetCenterWorld(it);
        Vector2 loc = RotVec(mouseW.x - c.x, mouseW.y - c.y, -it.Rot);
        int maxN = 32;
        if (it.TileMode == "1d")
        {
            // 1D row along local +X / -X (rotated Spike base!)
            int count = Mathf.Clamp(Mathf.RoundToInt(loc.x / Mathf.Max(0.25f, it.W)), -maxN, maxN);
            int stepDir = count >= 0 ? 1 : -1;
            int absC = Mathf.Abs(count);
            _tileCols = absC + 1; _tileRows = 1;
            for (int i = 1; i <= absC; i++)
            {
                Vector2 off = RotVec(stepDir * i * it.W, 0f, it.Rot);
                var copy = JsonUtility.FromJson<PlacedItem>(JsonUtility.ToJson(it));
                copy.X = it.X + off.x; copy.Y = it.Y + off.y;
                _tilePreview.Add(copy);
            }
        }
        else
        {
            // 2D grid (Cache_Block, Crack_Dash_1x1, Crack_Pound_1x1, Crack_Pound_2v2)
            int nx = Mathf.Clamp(Mathf.RoundToInt(loc.x / Mathf.Max(0.25f, it.W)), -16, 16);
            int ny = Mathf.Clamp(Mathf.RoundToInt(loc.y / Mathf.Max(0.25f, it.H)), -16, 16);
            int sx = nx >= 0 ? 1 : -1, sy = ny >= 0 ? 1 : -1;
            _tileCols = Mathf.Abs(nx) + 1; _tileRows = Mathf.Abs(ny) + 1;
            for (int ix = 0; ix <= Mathf.Abs(nx); ix++)
            {
                for (int iy = 0; iy <= Mathf.Abs(ny); iy++)
                {
                    if (ix == 0 && iy == 0) continue;
                    Vector2 off = RotVec(sx * ix * it.W, sy * iy * it.H, it.Rot);
                    var copy = JsonUtility.FromJson<PlacedItem>(JsonUtility.ToJson(it));
                    copy.X = it.X + off.x; copy.Y = it.Y + off.y;
                    _tilePreview.Add(copy);
                }
            }
        }
    }

    private void FlipRulerDir()
    {
        _showRuler = true;
        if (_rulerMode == "right") _rulerMode = "left";
        else if (_rulerMode == "left") _rulerMode = "right";
        else if (_rulerMode == "up") _rulerMode = "down";
        else _rulerMode = "up";
        Repaint();
    }

    private void HandleShortcuts()
    {
        Event e = Event.current;
        if (e.type != EventType.KeyDown || EditorGUIUtility.editingTextField) return;
        if ((e.control || e.command) && e.keyCode == KeyCode.S) { SaveJson(e.shift); e.Use(); return; }
        if ((e.control || e.command) && e.keyCode == KeyCode.Z) { if (e.shift) PerformRedo(); else PerformUndo(); e.Use(); return; }
        if ((e.control || e.command) && e.keyCode == KeyCode.Y) { PerformRedo(); e.Use(); return; }
        if ((e.control || e.command) && e.keyCode == KeyCode.D) { DuplicateSelected(); e.Use(); return; }
        if (e.control || e.command) return;

        if (_showRuler && _rulerFree)
        {
            if (e.keyCode == KeyCode.RightArrow) { _rulerMode = "right"; e.Use(); Repaint(); return; }
            if (e.keyCode == KeyCode.LeftArrow) { _rulerMode = "left"; e.Use(); Repaint(); return; }
            if (e.keyCode == KeyCode.UpArrow) { _rulerMode = "up"; e.Use(); Repaint(); return; }
            if (e.keyCode == KeyCode.DownArrow) { _rulerMode = "down"; e.Use(); Repaint(); return; }
        }

        switch (e.keyCode)
        {
            case KeyCode.V: _tool = ToolMode.Select; e.Use(); Repaint(); break;
            case KeyCode.H: _tool = ToolMode.Hand; e.Use(); Repaint(); break;
            case KeyCode.Q: _tool = ToolMode.Rotate; e.Use(); Repaint(); break;
            case KeyCode.P: _tool = ToolMode.Pen; e.Use(); Repaint(); break;
            case KeyCode.A: _tool = ToolMode.Arrow; e.Use(); Repaint(); break;
            case KeyCode.T: _tool = ToolMode.Note; e.Use(); Repaint(); break;
            case KeyCode.E: _tool = ToolMode.Eraser; e.Use(); Repaint(); break;
            case KeyCode.B: _showRuler = !_showRuler; e.Use(); Repaint(); break;
            case KeyCode.G: _rulerFree = !_rulerFree; if (_rulerFree) _showRuler = true; e.Use(); Repaint(); break;
            case KeyCode.F: FlipRulerDir(); e.Use(); break;
            case KeyCode.Delete:
            case KeyCode.Backspace:
                DeleteSelected(); e.Use(); break;
        }
    }

    /* ================================================================
       STRUCTURED INSPECTOR PANEL (1:1 SET FIELDS)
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
        _doc.AutoCamBounds = EditorGUILayout.Toggle("Auto Cam Bounds", _doc.AutoCamBounds);
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label("Buf X", EditorStyles.miniLabel, GUILayout.Width(36f));
            _doc.CamBufX = Mathf.Max(0f, EditorGUILayout.FloatField(_doc.CamBufX, GUILayout.Width(48f)));
            GUILayout.Label("Buf Y", EditorStyles.miniLabel, GUILayout.Width(36f));
            _doc.CamBufY = Mathf.Max(0f, EditorGUILayout.FloatField(_doc.CamBufY, GUILayout.Width(48f)));
        }
        if (GUILayout.Button("⊡ Fit Manual Cam Bounds", EditorStyles.miniButton)) FitManualCamBounds();
        _snapStep = EditorGUILayout.FloatField("Grid Snap (u)", _snapStep);

        GUILayout.Space(8f);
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
                if (!string.IsNullOrEmpty(it.DisplayName))
                {
                    GUI.enabled = false;
                    EditorGUILayout.TextField("View Name", it.DisplayName);
                    GUI.enabled = true;
                }
                it.Prefab = EditorGUILayout.TextField("Prefab", it.Prefab);
                it.Parent = EditorGUILayout.TextField("Parent", it.Parent);
                it.X = EditorGUILayout.FloatField("Grid X", it.X);
                it.Y = EditorGUILayout.FloatField("Grid Y", it.Y);

                if (it.TileOnResize)
                {
                    EditorGUILayout.HelpBox($"Drag the yellow handle on canvas to stamp {(it.TileMode == "1d" ? "a row of" : "a 2D grid of")} {it.Label} copies.", MessageType.Info);
                }
                else if (it.Resize)
                {
                    if (it.UniformResize)
                    {
                        float s = Mathf.Max(it.MinW, EditorGUILayout.FloatField("Scale (1:1)", it.W));
                        it.W = s; it.H = s;
                    }
                    else
                    {
                        it.W = Mathf.Max(it.MinW, EditorGUILayout.FloatField($"Width (min {it.MinW})", it.W));
                        if (!it.ResizeWOnly && it.Shape != "laser" && it.Shape != "laserMove")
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

                DrawStructuredSetInspector(it);

                if (it.Neon) it.MatOverride = EditorGUILayout.TextField("Material", it.MatOverride);
                if (it.Shape != "diamond")
                {
                    GUILayout.Label("Raw Set (Field=Val; ...)", EditorStyles.miniLabel);
                    it.SetProps = EditorGUILayout.TextArea(it.SetProps, GUILayout.Height(36f));
                }
                it.Notes = EditorGUILayout.TextField("Notes", it.Notes);

                if (EditorGUI.EndChangeCheck()) Repaint();
            }
        }
        else
        {
            GUILayout.Label("Drag any tile from the left palette onto the grid, or select an object to edit.", EditorStyles.wordWrappedMiniLabel);
        }

        GUILayout.Space(8f);
        GUILayout.Label("PEN, NOTES & ERASER", EditorStyles.boldLabel);
        _inkColor = EditorGUILayout.ColorField("Ink Color", _inkColor);
        _pendingNoteText = EditorGUILayout.TextField("Next Note", _pendingNoteText);
        if (GUILayout.Button("Clear All Strokes & Notes", EditorStyles.miniButton))
        {
            PushUndo(); _doc.Strokes.Clear(); _doc.Notes.Clear(); _selectedNoteId = null; Repaint();
        }

        GUILayout.Space(8f);
        GUILayout.Label("QUICK SECTION STAMPS", EditorStyles.boldLabel);
        if (GUILayout.Button("+ Wall-Jump Shaft (4u)", EditorStyles.miniButton)) StampChunk("shaft");
        if (GUILayout.Button("+ 3-Step OneWay Climb", EditorStyles.miniButton)) StampChunk("oneway");
        if (GUILayout.Button("+ Fire Dash Gap + Smash (13u)", EditorStyles.miniButton)) StampChunk("fireDash");
        if (GUILayout.Button("+ Checkpoint Safe Deck", EditorStyles.miniButton)) StampChunk("cp");

        EditorGUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private void DrawSetFloat(PlacedItem it, string key, string label, float def, float min = -9999f)
    {
        float cur = GetSetNum(it.SetProps, key, def);
        float nxt = Mathf.Max(min, EditorGUILayout.FloatField(label, cur));
        if (!Mathf.Approximately(nxt, cur)) it.SetProps = SetSetVal(it.SetProps, key, nxt.ToString("0.##", CultureInfo.InvariantCulture));
    }
    private void DrawSetInt(PlacedItem it, string key, string label, int def, int min = -9999, int max = 9999)
    {
        int cur = Mathf.RoundToInt(GetSetNum(it.SetProps, key, def));
        int nxt = Mathf.Clamp(EditorGUILayout.IntField(label, cur), min, max);
        if (nxt != cur) it.SetProps = SetSetVal(it.SetProps, key, nxt.ToString(CultureInfo.InvariantCulture));
    }
    private void DrawSetBool(PlacedItem it, string key, string label, bool def)
    {
        bool cur = GetSetBool(it.SetProps, key, def);
        bool nxt = EditorGUILayout.Toggle(label, cur);
        if (nxt != cur) it.SetProps = SetSetVal(it.SetProps, key, nxt ? "true" : "false");
    }

    private void DrawStructuredSetInspector(PlacedItem it)
    {
        if (it.Shape == "diamond") return; // Diamonds have no Id or SET fields!

        if (it.Shape == "debugRespawn")
        {
            GUILayout.Space(4f);
            GUILayout.Label("SET — DebugRespawn (Max 3 / Level)", EditorStyles.miniBoldLabel);
            int curSlotIdx = Mathf.Clamp(Mathf.RoundToInt(GetSetNum(it.SetProps, "Slot", 1f)) - 1, 0, 2);
            int nextSlotIdx = EditorGUILayout.Popup("Slot (1–3)", curSlotIdx, DebugSlots);
            if (nextSlotIdx != curSlotIdx)
            {
                it.SetProps = SetSetVal(it.SetProps, "Slot", DebugSlots[nextSlotIdx]);
                it.SetProps = SetSetVal(it.SetProps, "HotKey", DebugKeys[nextSlotIdx]);
            }
            string curKey = GetSetStr(it.SetProps, "HotKey", DebugKeys[curSlotIdx]);
            int curKeyIdx = Mathf.Max(0, Array.IndexOf(DebugKeys, curKey));
            int nextKeyIdx = EditorGUILayout.Popup("HotKey", curKeyIdx, DebugKeys);
            if (nextKeyIdx != curKeyIdx)
                it.SetProps = SetSetVal(it.SetProps, "HotKey", DebugKeys[nextKeyIdx]);
        }
        else if (it.Label == "BouncePad")
        {
            GUILayout.Space(4f); GUILayout.Label("SET — BouncePad", EditorStyles.miniBoldLabel);
            DrawSetFloat(it, "LaunchStrength", "LaunchStrength", 26f, 5f);
            DrawSetFloat(it, "GroundPoundLaunchStrength", "GP LaunchStrength", 36.5f, 5f);
            DrawSetBool(it, "LaunchAlongPadUp", "LaunchAlongPadUp", true);
            if (GetSetBool(it.SetProps, "LaunchAlongPadUp", true)) DrawSetFloat(it, "SideSpeedKeepTime", "SideSpeedKeep (s)", 0.6f, 0f);
            DrawSetBool(it, "BreakOnSlam", "BreakOnSlam", false);
            if (GetSetBool(it.SetProps, "BreakOnSlam", false)) DrawSetFloat(it, "ReturnDelay", "ReturnDelay (s)", 2f, 0f);
        }
        else if (it.Label == "Orb_Earth")
        {
            GUILayout.Space(4f); GUILayout.Label("SET — Orb_Earth (SlamOnly)", EditorStyles.miniBoldLabel);
            DrawSetFloat(it, "GroundPoundLaunchStrength", "GP LaunchStrength", 40f, 5f);
            DrawSetBool(it, "LaunchAlongPadUp", "LaunchAlongPadUp", true);
            if (GetSetBool(it.SetProps, "LaunchAlongPadUp", true)) DrawSetFloat(it, "SideSpeedKeepTime", "SideSpeedKeep (s)", 0.6f, 0f);
            DrawSetFloat(it, "ReturnDelay", "ReturnDelay (s)", 2f, 0f);
        }
        else if (it.Shape == "dashBoost")
        {
            GUILayout.Space(4f); GUILayout.Label("SET — DashBoost", EditorStyles.miniBoldLabel);
            DrawSetFloat(it, "BoostSpeed", "BoostSpeed", 26f, 1f);
            DrawSetFloat(it, "BoostTime", "BoostTime (s)", 0.25f, 0.05f);
            DrawSetFloat(it, "ExitSpeed", "ExitSpeed", 18f, 1f);
        }
        else if (it.Shape == "dashHold")
        {
            GUILayout.Space(4f); GUILayout.Label("SET — DashHold (Center Barrel)", EditorStyles.miniBoldLabel);
            DrawSetFloat(it, "HoldLaunchSpeed", "HoldLaunchSpeed", 26f, 1f);
            DrawSetFloat(it, "HoldLaunchTime", "HoldLaunchTime (s)", 0.25f, 0.05f);
            DrawSetFloat(it, "HoldExitSpeed", "HoldExitSpeed", 18f, 1f);
            DrawSetFloat(it, "HoldMaxTime", "HoldMaxTime (s)", 4f, 0f);
        }
        else if (it.Shape == "stomp")
        {
            GUILayout.Space(4f); GUILayout.Label("SET — StompBlock", EditorStyles.miniBoldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("↓ Down")) { it.Rot = 0f; SyncItemRotationSet(it); }
                if (GUILayout.Button("→ Right")) { it.Rot = 90f; SyncItemRotationSet(it); }
                if (GUILayout.Button("↑ Up")) { it.Rot = 180f; SyncItemRotationSet(it); }
                if (GUILayout.Button("← Left")) { it.Rot = -90f; SyncItemRotationSet(it); }
            }
            DrawSetFloat(it, "Drop", "Drop (u)", 6f, 1f);
            DrawSetFloat(it, "SlamSpeed", "SlamSpeed", 22f, 1f);
            DrawSetFloat(it, "Delay", "Delay (s)", 1.2f, 0f);
        }
        else if (it.Shape == "firejet")
        {
            GUILayout.Space(4f); GUILayout.Label("SET — FireJet", EditorStyles.miniBoldLabel);
            DrawSetFloat(it, "Height", "Height (u)", 3f, 0.5f);
            DrawSetFloat(it, "OnTime", "OnTime (s)", 1.2f, 0.1f);
            DrawSetFloat(it, "OffTime", "OffTime (s)", 1.6f, 0.1f);
            DrawSetFloat(it, "TimeOffset", "TimeOffset (s)", 0f, 0f);
        }
        else if (it.Shape == "laserMove")
        {
            GUILayout.Space(4f); GUILayout.Label("SET — LaserBeam_Moving", EditorStyles.miniBoldLabel);
            DrawSetBool(it, "AlwaysOn", "AlwaysOn", false);
            if (!GetSetBool(it.SetProps, "AlwaysOn", false))
            {
                DrawSetFloat(it, "OnTime", "OnTime (s)", 1.5f, 0.1f);
                DrawSetFloat(it, "OffTime", "OffTime (s)", 1.5f, 0.1f);
                DrawSetFloat(it, "TimeOffset", "TimeOffset (s)", 0f, 0f);
            }
            DrawSetFloat(it, "TravelDistance", "TravelDistance (u)", 4f);
            DrawSetFloat(it, "Speed", "Speed (u/s)", 2f, 0.1f);
            DrawSetFloat(it, "PauseTime", "PauseTime (s)", 0.5f, 0f);
            DrawSetFloat(it, "TravelOffset", "TravelOffset (s)", 0f, 0f);
        }
        else if (it.Shape == "atom")
        {
            GUILayout.Space(4f); GUILayout.Label("SET — Atom", EditorStyles.miniBoldLabel);
            DrawSetInt(it, "NoteNumber", "NoteNumber (1–30)", 1, 1, 30);
        }
        else if (it.Shape == "crackDash" || it.Shape == "crackPound")
        {
            GUILayout.Space(4f); GUILayout.Label(it.Shape == "crackDash" ? "SET — Fire Dash ONLY" : "SET — Earth Ground-Pound ONLY", EditorStyles.miniBoldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("1 Hit")) it.SetProps = SetSetVal(it.SetProps, "HitsToBreak", "1");
                if (GUILayout.Button("2 Hits")) it.SetProps = SetSetVal(it.SetProps, "HitsToBreak", "2");
                if (GUILayout.Button("3 Hits")) it.SetProps = SetSetVal(it.SetProps, "HitsToBreak", "3");
            }
            DrawSetBool(it, "ChainReaction", "ChainReaction", true);
        }
        else if (it.Shape == "cameraZone")
        {
            GUILayout.Space(4f); GUILayout.Label("SET — CameraZone", EditorStyles.miniBoldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Close (22)")) { it.SetProps = SetSetVal(it.SetProps, "ChangeDistance", "true"); it.SetProps = SetSetVal(it.SetProps, "CameraDistance", "22"); }
                if (GUILayout.Button("Norm (32)")) { it.SetProps = SetSetVal(it.SetProps, "ChangeDistance", "true"); it.SetProps = SetSetVal(it.SetProps, "CameraDistance", "32"); }
                if (GUILayout.Button("Wide (44)")) { it.SetProps = SetSetVal(it.SetProps, "ChangeDistance", "true"); it.SetProps = SetSetVal(it.SetProps, "CameraDistance", "44"); }
            }
            DrawSetBool(it, "ChangeDistance", "ChangeDistance", true);
            DrawSetFloat(it, "CameraDistance", "CameraDistance", 40f, 5f);
            DrawSetBool(it, "ChangeOffset", "ChangeOffset", false);
            DrawSetFloat(it, "BlendTime", "BlendTime (s)", 0.8f, 0.05f);
        }
        else if (it.Shape == "polarityFlip")
        {
            GUILayout.Space(4f); GUILayout.Label("SET — Polarity_Flip", EditorStyles.miniBoldLabel);
            string[] opts = { "Toggle", "ToCeiling", "ToFloor" };
            int idx = Mathf.Max(0, Array.IndexOf(opts, GetSetStr(it.SetProps, "Target", "Toggle")));
            int nxt = EditorGUILayout.Popup("Target", idx, opts);
            if (nxt != idx) it.SetProps = SetSetVal(it.SetProps, "Target", opts[nxt]);
            DrawSetFloat(it, "OnTime", "OnTime (s)", 1.5f, 0.1f);
            DrawSetFloat(it, "OffTime", "OffTime (s)", 2.5f, 0.1f);
            DrawSetFloat(it, "TimeOffset", "TimeOffset (s)", 0f, 0f);
        }
    }

    /* ================================================================
       LIVE LEVEL VALIDATOR BAR + DRAWER
       ================================================================ */
    private void RunValidation()
    {
        _valIssues.Clear(); _valErrCount = 0; _valWarnCount = 0;
        void AddErr(string m, List<string> ids = null) { _valErrCount++; _valIssues.Add(new ValIssue { IsError = true, Msg = m, Ids = ids }); }
        void AddWarn(string m, List<string> ids = null) { _valWarnCount++; _valIssues.Add(new ValIssue { IsError = false, Msg = m, Ids = ids }); }

        if (_doc.ThreeStar <= 0 || _doc.TwoStar <= _doc.ThreeStar || _doc.OneStar <= _doc.TwoStar)
            AddErr("Star times must satisfy 0 < 3-Star < 2-Star < 1-Star.");

        var starts = _doc.Items.Where(i => i.Label == "StartPortal" || i.Prefab == "@existing:StartPortal").ToList();
        if (starts.Count != 1) AddErr($"Need exactly 1 StartPortal ({starts.Count} placed).", starts.Select(x => x.Id).ToList());
        var ends = _doc.Items.Where(i => i.Label == "End_Portal" || i.Prefab == "@existing:End_Portal").ToList();
        if (ends.Count != 1) AddErr($"Need exactly 1 End_Portal ({ends.Count} placed).", ends.Select(x => x.Id).ToList());

        // Exactly 3 Diamonds — NO Id check!
        var dias = _doc.Items.Where(i => i.Shape == "diamond" || i.Prefab == "Diamond").ToList();
        if (dias.Count != 3) AddErr($"Need exactly 3 Diamonds ({dias.Count}/3 placed).", dias.Select(x => x.Id).ToList());

        // DebugRespawn max 3 + unique Slot & HotKey
        var dbgs = _doc.Items.Where(i => i.Shape == "debugRespawn" || i.Prefab == "DebugRespawn").ToList();
        if (dbgs.Count > 3) AddErr($"Too many DebugRespawn points ({dbgs.Count}/3 max).", dbgs.Select(x => x.Id).ToList());
        var bySlot = new Dictionary<string, List<string>>();
        var byKey = new Dictionary<string, List<string>>();
        foreach (var d in dbgs)
        {
            string sl = Mathf.Clamp(Mathf.RoundToInt(GetSetNum(d.SetProps, "Slot", 1f)), 1, 3).ToString();
            string hk = GetSetStr(d.SetProps, "HotKey", sl == "2" ? "Digit9" : (sl == "3" ? "Digit0" : "Digit8"));
            if (!bySlot.ContainsKey(sl)) bySlot[sl] = new List<string>(); bySlot[sl].Add(d.Id);
            if (!byKey.ContainsKey(hk)) byKey[hk] = new List<string>(); byKey[hk].Add(d.Id);
        }
        foreach (var kv in bySlot) if (kv.Value.Count > 1) AddErr($"Duplicate DebugRespawn Slot={kv.Key}.", kv.Value);
        foreach (var kv in byKey) if (kv.Value.Count > 1) AddErr($"Duplicate DebugRespawn HotKey={kv.Key}.", kv.Value);

        // Duplicate Atom NoteNumber
        var atoms = _doc.Items.Where(i => i.Shape == "atom" || i.Prefab == "Atom").ToList();
        var byNote = new Dictionary<int, List<string>>();
        foreach (var a in atoms)
        {
            int nn = Mathf.RoundToInt(GetSetNum(a.SetProps, "NoteNumber", 1f));
            if (!byNote.ContainsKey(nn)) byNote[nn] = new List<string>(); byNote[nn].Add(a.Id);
            if (nn < 1 || nn > 30) AddWarn($"Atom NoteNumber={nn} out of 1..30 range.", new List<string> { a.Id });
        }
        foreach (var kv in byNote) if (kv.Value.Count > 1) AddErr($"Duplicate Atom NoteNumber={kv.Key}.", kv.Value);

        // CheckPoint > 1 warning
        var cps = _doc.Items.Where(i => i.Shape == "checkpoint" || i.Prefab == "CheckPoint").ToList();
        if (cps.Count > 1) AddWarn($"More than 1 CheckPoint ({cps.Count} placed — recommended max 1).", cps.Select(x => x.Id).ToList());
    }

    private void DrawValDrawer(Rect rect, Rect canvasRect)
    {
        EditorGUI.DrawRect(rect, Hex("#0c0d14"));
        DrawOutline(rect, Hex("#2d3149"), 1f);
        GUILayout.BeginArea(rect);
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            GUILayout.Label($"LEVEL VALIDATOR — {_valErrCount} Error(s), {_valWarnCount} Warning(s)", EditorStyles.miniBoldLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close ▾", EditorStyles.toolbarButton, GUILayout.Width(58f))) _valDrawerOpen = false;
        }
        _valScroll = EditorGUILayout.BeginScrollView(_valScroll);
        if (_valIssues.Count == 0)
            GUILayout.Label("✓ All checks passed — ready to export!", EditorStyles.miniBoldLabel);
        foreach (var iss in _valIssues)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.color = iss.IsError ? Hex("#fca5a5") : Hex("#fde047");
                GUILayout.Label(iss.IsError ? "[ERR]" : "[WARN]", EditorStyles.miniBoldLabel, GUILayout.Width(42f));
                GUILayout.Label(iss.Msg, EditorStyles.miniLabel);
                GUI.color = Color.white;
                if (iss.Ids != null && iss.Ids.Count > 0 && GUILayout.Button("Locate →", EditorStyles.miniButton, GUILayout.Width(64f)))
                {
                    _selectedIds.Clear(); _selectedIds.AddRange(iss.Ids);
                    var first = _doc.Items.FirstOrDefault(x => x.Id == iss.Ids[0]);
                    if (first != null)
                    {
                        Vector2 c = GetCenterWorld(first);
                        _panOffset = new Vector2(canvasRect.width * 0.5f - c.x * _ppu, canvasRect.height * 0.5f + c.y * _ppu);
                    }
                    Repaint();
                }
            }
        }
        EditorGUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private void DrawStatusBar(Rect rect, Rect canvasRect)
    {
        EditorGUI.DrawRect(rect, Hex("#101119"));
        Vector2 mw = ScreenToWorldLocal(Event.current.mousePosition - canvasRect.position);
        Rect pill = new Rect(rect.x + 6f, rect.y + 3f, 132f, 18f);
        GUI.backgroundColor = _valErrCount > 0 ? Hex("#ef4444") : (_valWarnCount > 0 ? Hex("#eab308") : Hex("#22c55e"));
        string pillTxt = _valErrCount > 0 ? $"✕ {_valErrCount} Err · {_valWarnCount} Warn" : (_valWarnCount > 0 ? $"⚠ {_valWarnCount} Warning(s)" : "✓ Valid");
        if (GUI.Button(pill, pillTxt, EditorStyles.miniButton)) _valDrawerOpen = !_valDrawerOpen;
        GUI.backgroundColor = Color.white;

        GUI.Label(new Rect(rect.x + 146f, rect.y + 3f, rect.width - 154f, 18f),
            $"Cursor: ({Snap(mw.x):0.##}, {Snap(mw.y):0.##}) | Items: {_doc.Items.Count} | Tool: {_tool.ToString().ToUpper()} | [G] Free Aim  [F] Flip  [Shift+Wheel] Snap ({_snapStep:0.##}u)",
            EditorStyles.miniLabel);
    }

    /* ================================================================
       HELPERS, AUTO-SLOT DEBUGRESPAWN, EXPORT & SAVE/LOAD
       ================================================================ */
    private PlacedItem MakeItemFromSpec(PrefabSpec spec, float x, float y, float ow = -1f, float oh = -1f)
    {
        return new PlacedItem
        {
            Id = Guid.NewGuid().ToString("N").Substring(0, 8),
            Label = spec.Label,
            DisplayName = spec.DisplayName,
            ShortName = spec.ShortName,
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
            ResizeWOnly = spec.ResizeWOnly,
            UniformResize = spec.UniformResize,
            ShowDims = spec.ShowDims,
            TileOnResize = spec.TileOnResize,
            TileMode = spec.TileMode,
            Neon = spec.Neon,
            Cell = spec.Cell,
            WorldColor = spec.WorldColor,
            IsLedge = spec.IsLedge,
            IsOneWay = spec.IsOneWay,
            IsOverlay = spec.IsOverlay,
            ExportNoRot = spec.ExportNoRot,
            ZoneTag = spec.ZoneTag,
            Color = spec.Color,
            SetProps = spec.DefaultSet
        };
    }

    private PlacedItem AddItemFromSpec(PrefabSpec spec, float x, float y, float ow = -1f, float oh = -1f)
    {
        var it = MakeItemFromSpec(spec, x, y, ow, oh);
        if (it.Shape == "debugRespawn")
        {
            var existing = _doc.Items.Where(p => p.Shape == "debugRespawn" || p.Prefab == "DebugRespawn").ToList();
            var used = new HashSet<int>(existing.Select(p => Mathf.RoundToInt(GetSetNum(p.SetProps, "Slot", 1f))));
            int freeSlot = 1;
            for (int s = 1; s <= 3; s++) if (!used.Contains(s)) { freeSlot = s; break; }
            it.SetProps = $"Slot={freeSlot}; HotKey={DebugKeys[freeSlot - 1]}";
            if (existing.Count >= 3) ShowNotification(new GUIContent("Max 3 DebugRespawn points per level!"));
        }
        _doc.Items.Add(it);
        return it;
    }

    private void FitManualCamBounds()
    {
        if (!TryComputeAutoCameraBounds(out Rect wb)) return;
        PushUndo();
        _doc.Items.RemoveAll(i => i.Shape == "cameraBounds" || i.Prefab == "LevelCameraBounds");
        var spec = _catalog.First(s => s.Label == "LevelCameraBounds");
        var it = AddItemFromSpec(spec, wb.xMin, wb.yMax, wb.width, wb.height);
        _selectedIds.Clear(); _selectedIds.Add(it.Id);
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
        { PushUndo(); _doc.Notes.RemoveAll(n => n.Id == _selectedNoteId); _selectedNoteId = null; Repaint(); return; }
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
            float h = GetSetNum(it.SetProps, "Height", 5f);
            return new RangeHandleInfo { Valid = true, WorldPos = c + RotVec(0f, h, it.Rot), Key = "Height", Axis = Vector2.up, BaseOffset = 0f, Min = 1f };
        }
        if (it.Shape == "icicle")
        {
            float rng = GetSetNum(it.SetProps, "TriggerRange", 8f);
            return new RangeHandleInfo { Valid = true, WorldPos = c + RotVec(0f, -rng, it.Rot), Key = "TriggerRange", Axis = Vector2.down, BaseOffset = 0f, Min = 1f };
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
        if (it.Shape == "laser" || it.Shape == "laserMove")
            return new RangeHandleInfo { Valid = true, WorldPos = c + RotVec(it.W * 0.5f, 0f, it.Rot), Key = "Length", IsLaser = true, Min = it.MinW };
        if (it.Shape == "firejet")
        {
            float flH = GetSetNum(it.SetProps, "Height", 3f);
            Vector2 baseW = c + RotVec(0f, -it.H * 0.5f, it.Rot);
            return new RangeHandleInfo { Valid = true, WorldPos = baseW + RotVec(0f, 0.5f + flH, it.Rot), Key = "Height", IsFireJet = true, Min = 0.5f };
        }
        if (it.Shape == "moving" || it.Shape == "elevator" || it.Shape == "saw")
        {
            Vector2 tr = GetSetVec2(it.SetProps, "Travel", Vector2.zero);
            return new RangeHandleInfo { Valid = true, WorldPos = c + RotVec(tr.x, tr.y, it.Rot), Key = "Travel", IsTravel = true };
        }
        if (it.Shape == "leak" || it.Shape == "leakSmall")
        {
            Vector2 dr = GetSetVec2(it.SetProps, "Drift", new Vector2(3f, 0f));
            return new RangeHandleInfo { Valid = true, WorldPos = c + dr, Key = "Drift", IsDrift = true };
        }
        return default;
    }

    private RangeHandleInfo GetSecondaryHandleWorld(PlacedItem it)
    {
        Vector2 c = GetCenterWorld(it);
        if (it.Shape == "leak" || it.Shape == "leakSmall")
        {
            float kr = GetSetNum(it.SetProps, "KillRadius", 1.7f);
            return new RangeHandleInfo { Valid = true, WorldPos = new Vector2(c.x, c.y + kr), Key = "KillRadius", IsKillRadius = true, Min = 0.5f };
        }
        if (it.Shape == "laserMove")
        {
            float td = GetSetNum(it.SetProps, "TravelDistance", 4f);
            return new RangeHandleInfo { Valid = true, WorldPos = c + RotVec(0f, td, it.Rot), Key = "TravelDistance", IsLaserTravel = true };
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
            {
                var it = _doc.Items[i];
                if (!it.IsOverlay) continue;
                if (_lockCamBounds && it.Shape == "cameraBounds") continue;
                if (PointInItem(w, it)) return it;
            }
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

    private static Rect GetBounds(PlacedItem it) => it.Anchor == GridAnchor.TopLeft ? new Rect(it.X, it.Y - it.H, it.W, it.H) : new Rect(it.X, it.Y, it.W, it.H);
    private static Vector2 GetCenterWorld(PlacedItem it) => GetBounds(it).center;
    private static Vector2 GetResizeHandleWorld(PlacedItem it)
    {
        Vector2 c = GetCenterWorld(it);
        Vector2 v = (it.ResizeWOnly || (it.TileOnResize && it.TileMode == "1d"))
            ? RotVec(it.W * 0.5f, 0f, it.Rot) : RotVec(it.W * 0.5f, -it.H * 0.5f, it.Rot);
        return c + v;
    }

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
        var m = Regex.Match(s, @"\b" + key + @"\s*=\s*(-?[\d.]+)", RegexOptions.IgnoreCase);
        return m.Success && float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fb;
    }
    private static string GetSetStr(string s, string key, string fb)
    {
        if (string.IsNullOrEmpty(s)) return fb;
        var m = Regex.Match(s, @"\b" + key + @"\s*=\s*([^;]+)", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value.Trim() : fb;
    }
    private static bool GetSetBool(string s, string key, bool fb)
    {
        string v = GetSetStr(s, key, "");
        return string.IsNullOrEmpty(v) ? fb : v.Equals("true", StringComparison.OrdinalIgnoreCase);
    }
    private static Vector2 GetSetVec2(string s, string key, Vector2 fb)
    {
        if (string.IsNullOrEmpty(s)) return fb;
        var m = Regex.Match(s, @"\b" + key + @"\s*=\s*\(\s*(-?[\d.]+)\s*,\s*(-?[\d.]+)", RegexOptions.IgnoreCase);
        if (m.Success && float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float x) && float.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float y))
            return new Vector2(x, y);
        return fb;
    }
    private static string SetSetVal(string s, string key, string val)
    {
        string rx = @"(\b" + key + @"\s*=\s*)([^;]+)";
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
            WorldTheme.Earth => Hex("#47d138"),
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
            WorldTheme.Earth => "Earth_Green",
            WorldTheme.Air => "Air",
            WorldTheme.Water => "Water",
            _ => "Tutorial"
        };
        if (it.IsLedge) return $"M_Ledge_{w}";
        if (it.IsOneWay) return $"M_OneWay_{w}";
        return $"M_Level_{w}";
    }

    private string BuildExportSet(PlacedItem it)
    {
        if (it.Shape == "diamond" || it.Prefab == "Diamond") return ""; // Never export Id on Diamond
        string s = it.SetProps ?? "";
        if (it.Shape == "cameraZone") s = SetSetVal(s, "BoxCollider.m_Size", string.Format(CultureInfo.InvariantCulture, "({0:0.##},{1:0.##},10)", it.W, it.H));
        else if (it.Shape == "cameraBounds") s = SetSetVal(s, "Scale", string.Format(CultureInfo.InvariantCulture, "({0:0.##},{1:0.##},10)", it.W, it.H));
        else if (it.Shape == "poolZone") s = SetSetVal(s, "WaterZone.Size", string.Format(CultureInfo.InvariantCulture, "({0:0.##},{1:0.##})", it.W, it.H));
        else if (it.Shape == "dashBoost" || it.Shape == "dashHold") s = SetSetVal(s, "DashZone.Size", string.Format(CultureInfo.InvariantCulture, "({0:0.##},{1:0.##})", it.W, it.H));
        else if (it.Shape == "gustLane") { s = SetSetVal(s, "Length", it.W.ToString("0.##", CultureInfo.InvariantCulture)); s = SetSetVal(s, "Width", it.H.ToString("0.##", CultureInfo.InvariantCulture)); }
        else if (it.Shape == "updraft") { s = SetSetVal(s, "Width", it.W.ToString("0.##", CultureInfo.InvariantCulture)); s = SetSetVal(s, "Height", it.H.ToString("0.##", CultureInfo.InvariantCulture)); }
        else if (it.Shape == "conveyor")
        {
            float a = NormAngle(it.Rot);
            string dirName = Mathf.Abs(a) >= 135f ? "Left" : (a >= 45f ? "Up" : (a <= -45f ? "Down" : "Right"));
            s = SetSetVal(s, "Direction", dirName);
            s = SetSetVal(s, "ConveyorPanel.Size", string.Format(CultureInfo.InvariantCulture, "({0:0.##},{1:0.##})", it.W, it.H));
        }
        else if (it.Shape == "slope" || (it.Shape == "slopeClimb" && (Mathf.Abs(it.W - 1f) > 0.01f || Mathf.Abs(it.H - 1f) > 0.01f)))
            s = SetSetVal(s, "NeonShapeMesh.WedgeSize", string.Format(CultureInfo.InvariantCulture, "({0:0.##},{1:0.##},2)", it.W, it.H));
        else if (it.Shape == "gravIce" || it.Shape == "gravVapor") s = SetSetVal(s, "Width", it.W.ToString("0.##", CultureInfo.InvariantCulture));
        else if (it.Shape == "laser") s = SetSetVal(s, "Length", it.W.ToString("0.##", CultureInfo.InvariantCulture));
        else if (it.Shape == "laserMove")
        {
            float td = GetSetNum(s, "TravelDistance", 4f);
            float spd = Mathf.Max(0.1f, GetSetNum(s, "Speed", 2f));
            s = SetSetVal(s, "Length", it.W.ToString("0.##", CultureInfo.InvariantCulture));
            s = SetSetVal(s, "MoveAlongWalls", "true");
            s = SetSetVal(s, "TravelTime", Mathf.Max(0.1f, Mathf.Abs(td) / spd).ToString("0.##", CultureInfo.InvariantCulture));
        }
        else if (it.Shape == "spike" && (Mathf.Abs(it.W - 1f) > 0.01f || Mathf.Abs(it.H - 1f) > 0.01f))
        {
            s = SetSetVal(s, "NeonShapeMesh.Radius", (0.6f * it.W).ToString("0.##", CultureInfo.InvariantCulture));
            s = SetSetVal(s, "NeonShapeMesh.Height", it.H.ToString("0.##", CultureInfo.InvariantCulture));
        }
        return s;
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

        int step = 1;
        for (int i = 0; i < _doc.Items.Count; i++)
        {
            var it = _doc.Items[i];
            bool isEx = it.Prefab.StartsWith("@existing:");
            string pCol = isEx ? "@existing" : it.Prefab;
            string nCol = isEx ? it.Prefab.Substring(10) : $"{pCol}_{step}";

            Rect b = GetBounds(it);
            float ux = b.center.x, uy = b.center.y;
            if (it.Pivot == UnityPivot.TopLeft) { ux = b.xMin; uy = b.yMax; }
            else if (it.Pivot == UnityPivot.BottomCenter) { ux = b.center.x; uy = b.yMin; }
            else if (it.Pivot == UnityPivot.LeftCenter) { ux = b.xMin; uy = b.center.y; }
            else if (it.Pivot == UnityPivot.TopCenter) { ux = b.center.x; uy = b.yMax; }

            string posCol = string.Format(CultureInfo.InvariantCulture, "({0:0.##}, {1:0.##}, 0)", ux, uy);
            string rotCol = (!it.ExportNoRot && Mathf.Abs(it.Rot) > 0.01f) ? string.Format(CultureInfo.InvariantCulture, "(0, 0, {0:0.##})", it.Rot) : "";
            string sizeCol = "";
            if (it.Neon) sizeCol = string.Format(CultureInfo.InvariantCulture, "({0}, {1}, 2)", Mathf.RoundToInt(it.W / Mathf.Max(0.01f, it.Cell)), Mathf.RoundToInt(it.H / Mathf.Max(0.01f, it.Cell)));

            sb.AppendLine($"| 1.{step} | {pCol} | {nCol} | {it.Parent} | {posCol} | {rotCol} | {sizeCol} | {ResolveWorldMaterial(it)} | {BuildExportSet(it)} | {it.Notes} |");
            step++;
        }

        // Auto LevelCameraBounds if enabled and no manual one placed
        if (_doc.AutoCamBounds && !_doc.Items.Any(i => i.Shape == "cameraBounds" || i.Prefab == "LevelCameraBounds") && TryComputeAutoCameraBounds(out Rect ab))
        {
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "| 1.{0} | LevelCameraBounds | LevelCameraBounds_Auto | Flow | ({1:0.##}, {2:0.##}, 0) |  |  |  | Scale=({3:0.##},{4:0.##},10) | Auto Cam Bounds |",
                step, ab.center.x, ab.center.y, ab.width, ab.height));
        }

        return sb.ToString();
    }

    private void SendToTableBuilder()
    {
        string table = BuildMarkdownTable();
        EditorGUIUtility.systemCopyBuffer = table;
        // Prefer Claude's public OpenWithTable(string, bool) if present
        var builderType = AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => a.GetTypes()).FirstOrDefault(t => t.Name == "ElementoLevelTableBuilder");
        if (builderType != null)
        {
            var openM = builderType.GetMethod("OpenWithTable", BindingFlags.Public | BindingFlags.Static);
            if (openM != null)
            {
                openM.Invoke(null, new object[] { table, true });
                ShowNotification(new GUIContent("Sent to Builder & Checked!"));
                return;
            }
        }
        EditorApplication.ExecuteMenuItem("Elemento/Build Level From Table");
        var builderWin = Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(w => w.GetType().Name == "ElementoLevelTableBuilder");
        if (builderWin != null)
        {
            FieldInfo tf = builderWin.GetType().GetField("_text", BindingFlags.NonPublic | BindingFlags.Instance);
            if (tf != null) { tf.SetValue(builderWin, table); builderWin.Repaint(); ShowNotification(new GUIContent("Sent to Builder! Click 1. Check table.")); return; }
        }
        ShowNotification(new GUIContent("Table copied! Paste into Elemento > Build Level From Table."));
    }

    private void SaveMarkdownToInbox()
    {
        string inboxPref = EditorPrefs.GetString(BuilderInboxKey, DefaultBuilderInbox).Replace('\\', '/');
        string projRoot = Directory.GetParent(Application.dataPath).FullName.Replace('\\', '/');
        string inboxDir = Path.IsPathRooted(inboxPref) ? inboxPref : (projRoot + "/" + inboxPref);
        if (!Directory.Exists(inboxDir)) Directory.CreateDirectory(inboxDir);
        string safeName = Regex.Replace(string.IsNullOrWhiteSpace(_doc.SceneTitle) ? "W1_L01" : _doc.SceneTitle.Trim(), @"[^A-Za-z0-9_\-]", "_");
        string fullPath = inboxDir + "/" + safeName + ".md";
        if (File.Exists(fullPath) && !EditorUtility.DisplayDialog("Overwrite Level Table?", $"Replace existing {safeName}.md in {inboxPref}?", "Overwrite", "Cancel"))
            return;
        File.WriteAllText(fullPath, BuildMarkdownTable(), Encoding.UTF8);
        AssetDatabase.Refresh();
        ShowNotification(new GUIContent($"Saved {safeName}.md to Inbox!"));
    }

    private void SaveJson(bool saveAs)
    {
        string path = (!saveAs && !string.IsNullOrEmpty(_currentJsonPath)) ? _currentJsonPath
            : EditorUtility.SaveFilePanel("Save Level Sketch", Application.dataPath, _doc.SceneTitle + "_sketch", "json");
        if (!string.IsNullOrEmpty(path))
        {
            File.WriteAllText(path, JsonUtility.ToJson(_doc, true));
            _currentJsonPath = path;
            ShowNotification(new GUIContent("Saved " + Path.GetFileName(path)));
        }
    }

    private void LoadJson()
    {
        string path = EditorUtility.OpenFilePanel("Load Level Sketch", Application.dataPath, "json");
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            _doc = JsonUtility.FromJson<SketchDocument>(File.ReadAllText(path));
            // Auto-upgrade legacy items so Spike / Crack / Cache_Block support Drag-to-Tile!
            foreach (var it in _doc.Items)
            {
                if (it.Shape == "spike") { it.Resize = true; it.TileOnResize = true; it.TileMode = "1d"; }
                else if (it.Shape == "crackDash" || it.Shape == "crackPound" || it.Shape == "cacheBlock") { it.Resize = true; it.TileOnResize = true; it.TileMode = "2d"; }
                else if (it.Shape == "diamond") { it.SetProps = ""; }
            }
            _currentJsonPath = path;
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

    private void StampChunk(string type)
    {
        PushUndo();
        float maxX = _doc.Items.Count > 0 ? _doc.Items.Max(i => GetBounds(i).xMax) : 0f;
        float bx = Mathf.Ceil(maxX + 5f);
        var gnd = _catalog.First(s => s.Label == "Ground_20x1");
        if (type == "shaft")
        {
            var wl = _catalog.First(s => s.Label == "Wall_1x12");
            var w1 = AddItemFromSpec(wl, bx, 12f, 2f, 12f); AddItemFromSpec(wl, bx + 6f, 12f, 2f, 12f);
            _selectedIds.Clear(); _selectedIds.Add(w1.Id);
        }
        else if (type == "oneway")
        {
            var ow = _catalog.First(s => s.Label == "OneWay");
            AddItemFromSpec(ow, bx, 2f, 4f, 0.5f); AddItemFromSpec(ow, bx + 5f, 4f, 4f, 0.5f); AddItemFromSpec(ow, bx + 10f, 6f, 4f, 0.5f);
        }
        else if (type == "fireDash")
        {
            var cd = _catalog.First(s => s.Label == "Crack_Dash_1x1");
            AddItemFromSpec(gnd, bx, 0f, 7f, 2f); AddItemFromSpec(gnd, bx + 18f, 0f, 7f, 2f);
            AddItemFromSpec(cd, bx + 18f, 0f); AddItemFromSpec(cd, bx + 18f, 1f);
        }
        else if (type == "cp")
        {
            AddItemFromSpec(gnd, bx, 0f, 10f, 2f);
            AddItemFromSpec(_catalog.First(s => s.Label == "CheckPoint"), bx + 4f, 0f);
        }
        Repaint();
    }

    private static void DrawEllipseOutline(Vector2 c, float rx, float ry, float rotRad, Color col)
    {
        Handles.color = col;
        float cosR = Mathf.Cos(rotRad), sinR = Mathf.Sin(rotRad);
        Vector3[] pts = new Vector3[25];
        for (int i = 0; i <= 24; i++)
        {
            float a = (i / 24f) * Mathf.PI * 2f;
            float lx = Mathf.Cos(a) * rx, ly = Mathf.Sin(a) * ry;
            pts[i] = new Vector3(c.x + lx * cosR - ly * sinR, c.y + lx * sinR + ly * cosR);
        }
        Handles.DrawPolyLine(pts);
    }

    private static void DrawOutline(Rect r, Color c, float t)
    {
        EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, t), c);
        EditorGUI.DrawRect(new Rect(r.x, r.yMax - t, r.width, t), c);
        EditorGUI.DrawRect(new Rect(r.x, r.y, t, r.height), c);
        EditorGUI.DrawRect(new Rect(r.xMax - t, r.y, t, r.height), c);
    }
}
#endif
