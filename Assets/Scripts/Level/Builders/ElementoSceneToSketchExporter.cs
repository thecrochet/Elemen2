#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// EDITOR ONLY (v28). Menu: Elemento > Export Scene to Sketch JSON
// Reverse-engineers the currently open Unity level scene back into an ElementoLevelSketcher-v25-BETA.html
// compatible `_sketch.json` file (no compile-time dependency on gameplay MonoBehaviours).
// Flagged for Claude review before committing to the Designing-Levels branch.
public class ElementoSceneToSketchExporter : EditorWindow
{
    private class Spec
    {
        public string Label, Prefab, Parent, GridAnchor, UnityPivot, Shape, ZoneTag, Color;
        public float W, H, BaseW, BaseH, PivOffX, PivOffY, Cell, DefZ;
        public bool Neon, WorldColor, IsLedge, IsOneWay, IsOverlay, IsProp, ExportNoRot;

        public Spec(string label, string prefab, string parent, float w, float h, float baseW, float baseH,
            float pivOffX, float pivOffY, string gridAnchor, string unityPivot, string shape, bool neon, float cell,
            bool worldColor, bool isLedge, bool isOneWay, bool isOverlay, bool isProp, bool exportNoRot,
            string zoneTag, string color, float defZ)
        {
            Label = label; Prefab = prefab; Parent = parent; W = w; H = h; BaseW = baseW; BaseH = baseH;
            PivOffX = pivOffX; PivOffY = pivOffY; GridAnchor = gridAnchor; UnityPivot = unityPivot;
            Shape = shape; Neon = neon; Cell = cell; WorldColor = worldColor; IsLedge = isLedge;
            IsOneWay = isOneWay; IsOverlay = isOverlay; IsProp = isProp; ExportNoRot = exportNoRot;
            ZoneTag = zoneTag; Color = color; DefZ = defZ;
        }
    }

    private class ExportItem
    {
        public string Id, Label, Prefab, Parent, Shape, GridAnchor, UnityPivot, ZoneTag, Color, MatOverride, SetStr, Notes;
        public float X, Y, W, H, Rot, Z;
        public int Num;                // number at the end of the object name (Ground_20x1_37): keeps names stable
        public float? RangeVal;
        public int BeamCount;
        public float VecX, VecY;
        public int Hits = 1;
        public bool Chained = true;
        public bool WorldColor, IsLedge, IsOneWay, IsOverlay, IsProp, ExportNoRot, Neon;
        public float Cell = 1f;
        public List<Vector2> Points;   // ElectricCable: the path, relative to its start node
        public Dictionary<string, object> Params = new Dictionary<string, object>();
    }

    private static readonly string[] KnownContainers = {
        "Environment", "Hazards", "Interactables", "Platforms", "Checkpoints", "Collectibles", "Flow", "PROPS"
    };

    private static readonly string[] IgnoredRootNames = {
        "Main Camera", "Directional Light", "Global Volume", "EventSystem", "LevelCore", "DebugOverlay",
        "Canvas", "HUD", "UI", "Player", "Ball", "PlayerBall", "CC_ELEMENTO", "Background", "VFX"
    };

    private bool _includeProps = false;   // props are decorated in Unity, the Sketcher does not need them
    private bool _skipAutoCamBounds = true;
    private string _worldOverride = "Auto";
    private string _lastReport = "";
    private Vector2 _scroll;
    private List<Spec> _specs;

    [MenuItem("Elemento/Export Scene to Sketch JSON")]
    public static void Open()
    {
        var win = GetWindow<ElementoSceneToSketchExporter>("Scene → Sketch JSON");
        win.minSize = new Vector2(460f, 380f);
    }

    private void OnEnable()
    {
        BuildSpecs();
    }

    private void OnGUI()
    {
        if (_specs == null) BuildSpecs();
        Scene sc = SceneManager.GetActiveScene();

        GUILayout.Space(6f);
        GUILayout.Label("REVERSE-ENGINEER UNITY SCENE → SKETCHER JSON (v25)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            $"Active Scene: {(string.IsNullOrEmpty(sc.name) ? "(Unsaved)" : sc.name)}\n" +
            "Reads LevelCore times/KillY, containers (Environment, Hazards, Interactables, Platforms, Checkpoints, Collectibles, Flow, PROPS), " +
            "exact NeonBlock/Collider/Shape sizes, inverted pivots, and Inspector SET fields into a v25 _sketch.json.",
            MessageType.Info);

        GUILayout.Space(4f);
        string[] worldOpts = { "Auto", "Tutorial", "Fire", "Earth", "Air", "Water" };
        int wIdx = Mathf.Max(0, Array.IndexOf(worldOpts, _worldOverride));
        _worldOverride = worldOpts[EditorGUILayout.Popup("World Theme", wIdx, worldOpts)];
        _includeProps = EditorGUILayout.Toggle("Include 2.5D Props (PROPS)", _includeProps);
        _skipAutoCamBounds = EditorGUILayout.Toggle("Treat LevelCameraBounds_Auto as Auto", _skipAutoCamBounds);

        GUILayout.Space(8f);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("1. Scan Scene (Dry Run)", GUILayout.Height(28f)))
            {
                ScanScene(sc, out var meta, out var items, out var skipped);
                _lastReport = BuildReport(meta, items, skipped, null);
            }
            GUI.backgroundColor = new Color(0.28f, 0.86f, 0.56f);
            if (GUILayout.Button("2. Export _sketch.json...", GUILayout.Height(28f)))
            {
                ScanScene(sc, out var meta, out var items, out var skipped);
                string summary = $"Scene: {meta.Scene} (World: {meta.World})\n" +
                                 $"Matched items: {items.Count}\n" +
                                 $"Skipped/unrecognized: {skipped.Count}\n\n" +
                                 "Choose where to save the recovered _sketch.json file.";
                if (EditorUtility.DisplayDialog("Export Scene to Sketch JSON?", summary, "Choose Save Location...", "Cancel"))
                {
                    string defName = $"{meta.Scene}_recovered_sketch";
                    string path = EditorUtility.SaveFilePanel("Save Recovered Sketch JSON", Directory.GetParent(Application.dataPath).FullName, defName, "json");
                    if (!string.IsNullOrEmpty(path))
                    {
                        string json = SerializeSketchJson(meta, items);
                        File.WriteAllText(path, json, new UTF8Encoding(false));
                        _lastReport = BuildReport(meta, items, skipped, path);
                        ShowNotification(new GUIContent($"Exported {items.Count} items!"));
                    }
                }
            }
            GUI.backgroundColor = Color.white;
        }

        GUILayout.Space(8f);
        GUILayout.Label("SCAN / EXPORT REPORT", EditorStyles.miniBoldLabel);
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        EditorGUILayout.TextArea(_lastReport, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private struct SceneMeta
    {
        public string World;
        public string Scene;
        public float ThreeStar, TwoStar, OneStar, KillY, KillTopY;
        public bool AutoCamBounds;
        public float CamBufX, CamBufY;
    }

    private void ScanScene(Scene sc, out SceneMeta meta, out List<ExportItem> items, out List<string> skipped)
    {
        items = new List<ExportItem>();
        skipped = new List<string>();
        string scName = string.IsNullOrWhiteSpace(sc.name) ? "W1_L01" : sc.name.Trim();
        meta = new SceneMeta
        {
            Scene = scName,
            World = _worldOverride != "Auto" ? _worldOverride : InferWorld(scName),
            ThreeStar = 18f,
            TwoStar = 28f,
            OneStar = 56f,
            KillY = -8f,
            KillTopY = 200f,
            AutoCamBounds = true,
            CamBufX = 0f,
            CamBufY = 2f
        };

        var roots = sc.GetRootGameObjects();

        // 1. Read LevelCore metadata if present anywhere in scene
        foreach (var root in roots)
        {
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                if (tr.name.Equals("LevelCore", StringComparison.OrdinalIgnoreCase) ||
                    tr.name.Equals("LevelManager", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryReadFloat(tr.gameObject, "ThreeStarTime", out float t3)) meta.ThreeStar = t3;
                    if (TryReadFloat(tr.gameObject, "TwoStarTime", out float t2)) meta.TwoStar = t2;
                    if (TryReadFloat(tr.gameObject, "OneStarTime", out float t1)) meta.OneStar = t1;
                    if (TryReadFloat(tr.gameObject, "KillY", out float ky)) meta.KillY = ky;
                    if (TryReadFloat(tr.gameObject, "KillTopY", out float kt)) meta.KillTopY = kt;
                }
            }
        }

        // 2. Collect candidate GameObjects from standard containers (+ any stray top-level gameplay prefabs)
        var candidates = new List<(GameObject go, string container)>();
        var visited = new HashSet<int>();

        foreach (var root in roots)
        {
            if (IsKnownContainer(root.name))
            {
                CollectContainerChildren(root.transform, root.name, candidates, visited);
            }
            else if (!IsIgnoredRoot(root.name))
            {
                // Top-level object outside standard containers (e.g. StartPortal / End_Portal placed at root)
                if (visited.Add(root.GetInstanceID()))
                    candidates.Add((root, "Flow"));
            }
        }

        // 3. Reverse-engineer each candidate
        int idx = 0;
        foreach (var (go, container) in candidates)
        {
            if (!go.activeInHierarchy && container != "Flow") continue;
            if (go.name.Equals("LevelCore", StringComparison.OrdinalIgnoreCase) ||
                go.name.Equals("DebugOverlay", StringComparison.OrdinalIgnoreCase))
                continue;

            if (_skipAutoCamBounds && StripInstanceSuffix(go.name).Equals("LevelCameraBounds_Auto", StringComparison.OrdinalIgnoreCase))
            {
                meta.AutoCamBounds = true;
                continue;
            }

            Spec spec = ResolveSpec(go, container);
            if (spec == null)
            {
                skipped.Add($"{container}/{go.name} (prefab: {GetPrefabAssetName(go)})");
                continue;
            }
            if (spec.IsProp && !_includeProps) continue;

            var item = ReverseEngineerObject(go, spec, container, meta.World, ++idx);
            if (item != null)
            {
                Match nm = Regex.Match(go.name, @"_(\d{1,6})$");
                if (nm.Success)
                {
                    int num = int.Parse(nm.Groups[1].Value);
                    if (!items.Any(x => x.Num == num)) item.Num = num;
                }
                items.Add(item);
            }
        }

        // every item gets its own number, so the Sketcher never has to renumber one that already has a name in the scene
        int next = items.Select(i => i.Num).DefaultIfEmpty(0).Max() + 1;
        foreach (var it in items) if (it.Num == 0) it.Num = next++;

        if (items.Any(i => i.Shape == "cameraBounds"))
            meta.AutoCamBounds = false;
    }

    private void CollectContainerChildren(Transform containerTr, string containerName, List<(GameObject, string)> list, HashSet<int> visited)
    {
        for (int i = 0; i < containerTr.childCount; i++)
        {
            Transform child = containerTr.GetChild(i);
            // If PROPS has sub-folders (e.g. BG / FG / FX), recurse into empty folder GameObjects
            if (containerName.Equals("PROPS", StringComparison.OrdinalIgnoreCase) &&
                child.childCount > 0 &&
                !PrefabUtility.IsAnyPrefabInstanceRoot(child.gameObject) &&
                child.GetComponents<Component>().Length == 1)
            {
                CollectContainerChildren(child, containerName, list, visited);
                continue;
            }
            if (visited.Add(child.gameObject.GetInstanceID()))
                list.Add((child.gameObject, containerName));
        }
    }

    private Spec ResolveSpec(GameObject go, string container)
    {
        string assetName = GetPrefabAssetName(go);
        string goName = go.name.Trim();
        string strippedGo = StripInstanceSuffix(goName);

        // Special @existing portals
        if (goName.Equals("StartPortal", StringComparison.OrdinalIgnoreCase) || assetName.Equals("StartPortal", StringComparison.OrdinalIgnoreCase))
            return _specs.FirstOrDefault(s => s.Label == "StartPortal");
        if (goName.Equals("End_Portal", StringComparison.OrdinalIgnoreCase) || assetName.Equals("End_Portal", StringComparison.OrdinalIgnoreCase))
            return _specs.FirstOrDefault(s => s.Label == "End_Portal");

        // RotatingBeam: distinguish 1B / 2B / 3B via BeamCount
        if (assetName.Equals("RotatingBeam", StringComparison.OrdinalIgnoreCase) || strippedGo.Equals("RotatingBeam", StringComparison.OrdinalIgnoreCase))
        {
            int bc = TryReadInt(go, "BeamCount", out int v) ? Mathf.Clamp(v, 1, 3) : 1;
            return _specs.FirstOrDefault(s => s.Label == $"RotBeam_{bc}B");
        }

        // Spike: distinguish Spike_1x1 vs Spike_2x2 via NeonShapeMesh.Height or scale
        if (assetName.Equals("Spike", StringComparison.OrdinalIgnoreCase) || strippedGo.Equals("Spike", StringComparison.OrdinalIgnoreCase))
        {
            float sh = TryReadFloat(go, "Height", out float hVal) ? hVal : go.transform.lossyScale.y;
            return _specs.FirstOrDefault(s => s.Label == (sh >= 1.75f ? "Spike_2x2" : "Spike_1x1"));
        }

        // MovingPlatform: distinguish MovingPlat vs ElevatorPlatform via Mode == Elevator
        if (assetName.Equals("MovingPlatform 1", StringComparison.OrdinalIgnoreCase) || assetName.Equals("ElevatorPlatform", StringComparison.OrdinalIgnoreCase) ||
            strippedGo.StartsWith("MovingPlatform", StringComparison.OrdinalIgnoreCase) || strippedGo.StartsWith("ElevatorPlatform", StringComparison.OrdinalIgnoreCase))
        {
            if (assetName.Equals("ElevatorPlatform", StringComparison.OrdinalIgnoreCase) ||
                (TryReadEnumName(go, "Mode", out string modeStr) && modeStr.Equals("Elevator", StringComparison.OrdinalIgnoreCase)))
                return _specs.FirstOrDefault(s => s.Label == "ElevatorPlatform");
            return _specs.FirstOrDefault(s => s.Label == "MovingPlat");
        }

        // LaserBeam: distinguish LaserBeam vs LaserBeam_Moving via MoveAlongWalls
        if (assetName.Equals("LaserBeam", StringComparison.OrdinalIgnoreCase) || assetName.Equals("LaserBeam_Moving", StringComparison.OrdinalIgnoreCase) ||
            strippedGo.Equals("LaserBeam", StringComparison.OrdinalIgnoreCase) || strippedGo.Equals("LaserBeam_Moving", StringComparison.OrdinalIgnoreCase))
        {
            bool moving = assetName.Equals("LaserBeam_Moving", StringComparison.OrdinalIgnoreCase) ||
                          (TryReadBool(go, "MoveAlongWalls", out bool mv) && mv);
            return _specs.FirstOrDefault(s => s.Label == (moving ? "LaserBeam_Moving" : "LaserBeam"));
        }

        // Exact prefab name match
        if (!string.IsNullOrEmpty(assetName))
        {
            var m = _specs.FirstOrDefault(s => s.Prefab.Equals(assetName, StringComparison.OrdinalIgnoreCase) ||
                                               s.Label.Equals(assetName, StringComparison.OrdinalIgnoreCase));
            if (m != null) return m;
        }

        // A variant the Sketcher does not have: use its base prefab
        string baseName = BasePrefabName(go);
        if (!string.IsNullOrEmpty(baseName) && !baseName.Equals(assetName, StringComparison.OrdinalIgnoreCase))
        {
            var b = _specs.FirstOrDefault(s => s.Prefab.Equals(baseName, StringComparison.OrdinalIgnoreCase));
            if (b != null) return b;
        }

        // Fallback: stripped GameObject name match
        var byName = _specs.FirstOrDefault(s => s.Prefab.Equals(strippedGo, StringComparison.OrdinalIgnoreCase) ||
                                                s.Label.Equals(strippedGo, StringComparison.OrdinalIgnoreCase));
        if (byName != null) return byName;

        // Fallback for ElementGate_Fire (prefab has space "ElementGate _Fire")
        if (strippedGo.Replace(" ", "").Equals("ElementGate_Fire", StringComparison.OrdinalIgnoreCase))
            return _specs.FirstOrDefault(s => s.Label == "Gate_Fire");

        return null;
    }

    private ExportItem ReverseEngineerObject(GameObject go, Spec spec, string container, string world, int seqIdx)
    {
        var it = new ExportItem
        {
            Id = "u" + seqIdx.ToString("x4"),
            Label = spec.Label,
            Prefab = spec.Prefab,
            Parent = string.IsNullOrEmpty(spec.Parent) ? container : spec.Parent,
            Shape = spec.Shape,
            GridAnchor = spec.GridAnchor,
            UnityPivot = spec.UnityPivot,
            ZoneTag = spec.ZoneTag,
            Color = spec.Color,
            WorldColor = spec.WorldColor,
            IsLedge = spec.IsLedge,
            IsOneWay = spec.IsOneWay,
            IsOverlay = spec.IsOverlay,
            IsProp = spec.IsProp,
            ExportNoRot = spec.ExportNoRot,
            Neon = spec.Neon,
            Cell = spec.Cell,
            W = spec.W,
            H = spec.H,
            Rot = NormAngle(go.transform.eulerAngles.z),
            Z = spec.IsProp ? Clean(go.transform.position.z) : 0f,
            MatOverride = "",
            SetStr = "",
            Notes = ""
        };

        // 1. Read exact dimensions (w, h)
        if (spec.Neon)
        {
            if (TryReadVector3(go, "Size", out Vector3 sz) && sz.x > 0.01f && sz.y > 0.01f)
            {
                float cell = TryReadFloat(go, "CellSize", out float cs) && cs > 0.01f ? cs : spec.Cell;
                it.Cell = cell;
                it.W = Clean(sz.x * cell);
                it.H = Clean(sz.y * cell);
            }
        }
        else if (spec.Shape == "cameraZone")
        {
            if (TryReadComponentVector3(go, "BoxCollider", "m_Size", out Vector3 bs))
            { it.W = Clean(bs.x); it.H = Clean(bs.y); }
        }
        else if (spec.Shape == "cameraBounds")
        {
            it.W = Clean(Mathf.Abs(go.transform.localScale.x));
            it.H = Clean(Mathf.Abs(go.transform.localScale.y));
        }
        else if (spec.Shape == "poolZone" || spec.Shape == "dashBoost" || spec.Shape == "dashHold" || spec.Shape == "conveyor")
        {
            if (TryReadVector2(go, "Size", out Vector2 s2) && s2.x > 0.01f)
            { it.W = Clean(s2.x); it.H = Clean(s2.y); }
        }
        else if (spec.Shape == "gustLane")
        {
            if (TryReadFloat(go, "Length", out float gl)) it.W = Clean(gl);
            if (TryReadFloat(go, "Width", out float gw)) it.H = Clean(gw);
        }
        else if (spec.Shape == "updraft")
        {
            if (TryReadFloat(go, "Width", out float uw)) it.W = Clean(uw);
            if (TryReadFloat(go, "Height", out float uh)) it.H = Clean(uh);
        }
        else if (spec.Shape == "shardZone")
        {
            if (TryReadFloat(go, "StreamWidth", out float sw)) it.W = Clean(sw);
            else if (TryReadFloat(go, "Width", out float dw)) it.W = Clean(dw);
            if (TryReadFloat(go, "Height", out float sh)) it.H = Clean(sh);
        }
        else if (spec.Shape == "slope" || spec.Shape == "slopeClimb")
        {
            if (TryReadVector3(go, "WedgeSize", out Vector3 ws) && ws.x > 0.01f)
            { it.W = Clean(ws.x); it.H = Clean(ws.y); }
        }
        else if (spec.Shape == "gravIce" || spec.Shape == "gravVapor")
        {
            if (TryReadFloat(go, "Width", out float gw)) it.W = Clean(gw);
        }
        else if (spec.Shape == "laser" || spec.Shape == "laserMove")
        {
            if (TryReadFloat(go, "Length", out float ll)) it.W = Clean(ll);
        }
        else if (spec.Shape == "saw")
        {
            if (TryReadFloat(go, "Radius", out float rad) && rad > 0.1f)
            { it.W = Clean(rad * 2f); it.H = Clean(rad * 2f); }
        }
        else if (spec.IsProp)
        {
            float sc = Mathf.Max(0.1f, Mathf.Abs(go.transform.localScale.x));
            it.W = Clean(spec.BaseW * sc);
            it.H = Clean(spec.BaseH * sc);
        }

        // 2. Special rotation-from-fields overrides (Conveyor Direction, ShipCannon Direction, StompBlock SlamDirection)
        if (spec.Shape == "conveyor" && TryReadEnumName(go, "Direction", out string cDir))
        {
            it.Rot = cDir == "Left" ? 180f : (cDir == "Up" ? 90f : (cDir == "Down" ? -90f : 0f));
        }
        else if (spec.Shape == "shipCannon" && TryReadVector2(go, "Direction", out Vector2 sDir) && sDir.sqrMagnitude > 0.01f)
        {
            it.Rot = NormAngle(Mathf.Round(Mathf.Atan2(sDir.y, sDir.x) * Mathf.Rad2Deg));
        }
        else if (spec.Shape == "stomp" && Mathf.Abs(it.Rot) < 0.1f && TryReadVector3(go, "SlamDirection", out Vector3 slam) && slam.sqrMagnitude > 0.01f)
        {
            // Default SlamDirection (0,-1,0) = 0 deg
            float ang = Mathf.Atan2(slam.y, slam.x) * Mathf.Rad2Deg + 90f;
            it.Rot = NormAngle(Mathf.Round(ang));
        }

        // 3. Exact Inverse Pivot Math (Unity Pos → Sketcher GridAnchor X, Y)
        float rotForPivot = spec.ExportNoRot ? 0f : it.Rot;
        float lx = 0f, ly = 0f;
        if (spec.IsProp || spec.UnityPivot == "PropPivot")
        {
            float sc = it.W / Mathf.Max(0.01f, spec.BaseW);
            lx = -spec.PivOffX * sc;
            ly = -spec.PivOffY * sc;
        }
        else if (spec.UnityPivot == "TopLeft") { lx = -it.W * 0.5f; ly = it.H * 0.5f; }
        else if (spec.UnityPivot == "TopCenter") { lx = 0f; ly = it.H * 0.5f; }
        else if (spec.UnityPivot == "BottomCenter") { lx = 0f; ly = -it.H * 0.5f; }
        else if (spec.UnityPivot == "LeftCenter") { lx = -it.W * 0.5f; ly = 0f; }

        Vector2 off = Mathf.Abs(rotForPivot) > 0.01f ? RotVec(lx, ly, rotForPivot) : new Vector2(lx, ly);
        float cx = go.transform.position.x - off.x;
        float cy = go.transform.position.y - off.y;
        float bx = cx - it.W * 0.5f;
        float by = cy - it.H * 0.5f;
        it.X = Clean(bx);
        it.Y = Clean(spec.GridAnchor == "TopLeft" ? (by + it.H) : by);

        // 4. Read handle vectors / ranges & Inspector SET params
        ReadItemParameters(go, spec, it);

        // 5. Material override on NeonBlocks (only if custom / non-default for world)
        if (spec.Neon)
        {
            var rend = go.GetComponentInChildren<Renderer>();
            if (rend != null && rend.sharedMaterial != null)
            {
                string matName = rend.sharedMaterial.name;
                string expected = ExpectedWorldMaterial(world, spec);
                if (!string.IsNullOrEmpty(matName) && !matName.Equals(expected, StringComparison.OrdinalIgnoreCase) &&
                    !matName.StartsWith("Default", StringComparison.OrdinalIgnoreCase))
                {
                    if (spec.WorldColor) it.MatOverride = matName;
                }
            }
        }

        return it;
    }

    private void ReadItemParameters(GameObject go, Spec spec, ExportItem it)
    {
        void ReadNum(string key) { if (TryReadFloat(go, key, out float v)) it.Params[key] = Clean(v); }
        void ReadInt(string key) { if (TryReadInt(go, key, out int v)) it.Params[key] = v; }
        void ReadBool(string key) { if (TryReadBool(go, key, out bool v)) it.Params[key] = v; }
        void ReadText(string key)
        {
            SerializedProperty p = FindPropOnAnyComponent(go, key);
            if (p != null && p.propertyType == SerializedPropertyType.String) it.Params[key] = p.stringValue;
        }
        void ReadEnum(string key) { if (TryReadEnumName(go, key, out string v)) it.Params[key] = v; }

        switch (spec.Shape)
        {
            case "moving":
                if (TryReadVector3(go, "Travel", out Vector3 mt)) { it.VecX = Clean(mt.x); it.VecY = Clean(mt.y); }
                ReadNum("Speed"); ReadNum("PauseAtEnds"); ReadNum("TimeOffset");
                break;
            case "elevator":
                if (TryReadVector3(go, "Travel", out Vector3 et)) { it.VecX = Clean(et.x); it.VecY = Clean(et.y); }
                ReadNum("Speed"); ReadNum("StartDelay"); ReadEnum("AtEnd"); ReadNum("ReturnDelay"); ReadNum("ReturnSpeed");
                break;
            case "cracked":
                ReadNum("CrumbleDelay"); ReadNum("ReappearDelay");
                break;
            case "pad":
                ReadNum("LaunchStrength"); ReadNum("GroundPoundLaunchStrength"); ReadBool("LaunchAlongPadUp");
                ReadNum("SideSpeedKeepTime"); ReadBool("BreakOnSlam"); ReadNum("ReturnDelay");
                break;
            case "earthPad":
                ReadNum("GroundPoundLaunchStrength"); ReadBool("LaunchAlongPadUp"); ReadNum("SideSpeedKeepTime"); ReadNum("ReturnDelay");
                break;
            case "cacheBlock":
                ReadNum("LeaveDelay"); ReadBool("FuseDetonates"); ReadNum("FuseTime"); ReadNum("BlastRadius");
                ReadBool("ExplodeOnTouch"); ReadBool("ExplodeOnDash"); ReadBool("ExplodeOnSlam");
                ReadBool("WholeClusterIsOnePlatform"); ReadNum("ChainDelay"); ReadBool("LockItemsInside");
                break;
            case "orb":
                ReadNum("ReturnDelay");
                break;
            case "cable":
                var pts = FindPropOnAnyComponent(go, "Points");
                if (pts != null && pts.isArray)
                {
                    it.Points = new List<Vector2>();
                    for (int i = 0; i < pts.arraySize; i++)
                    {
                        Vector3 pt = pts.GetArrayElementAtIndex(i).vector3Value;
                        it.Points.Add(new Vector2(Clean(pt.x), Clean(pt.y)));
                    }
                }
                ReadNum("Speed"); ReadNum("CornerRadius"); ReadNum("JumpKeepSpeed"); ReadBool("RefillsAirMoves"); ReadNum("EndSpeed"); ReadNum("EndHop");
                break;
            case "powerSwitch":
                ReadText("Group"); ReadBool("HitByStep"); ReadBool("HitByDash"); ReadBool("HitByGroundPound"); ReadBool("CanTurnOff"); ReadNum("LineRise");
                break;
            case "switchBlock":
                ReadText("Group"); ReadEnum("WhenHit");
                break;
            case "teleportPair":
                Transform pa = go.transform.Find("Portal_A"), pb = go.transform.Find("Portal_B");
                if (pa == null || pb == null) break;
                // the sketch item sits on portal A; the vector goes from A to B
                it.X = Clean(pa.position.x - it.W * 0.5f);
                it.Y = Clean(pa.position.y - it.H * 0.5f);
                it.VecX = Clean(pb.position.x - pa.position.x);
                it.VecY = Clean(pb.position.y - pa.position.y);
                it.Rot = 0f;
                it.Params["RotA"] = NormAngle(pa.eulerAngles.z);
                it.Params["RotB"] = NormAngle(pb.eulerAngles.z);
                if (TryReadEnumName(pa.gameObject, "ComesOut", out string outA)) it.Params["ComesOutA"] = outA;
                if (TryReadEnumName(pb.gameObject, "ComesOut", out string outB)) it.Params["ComesOutB"] = outB;
                var back = FindPropOnAnyComponent(pb.gameObject, "Exit");
                it.Params["TwoWay"] = back != null && back.objectReferenceValue != null;
                break;
            case "saw":
                if (TryReadVector3(go, "Travel", out Vector3 st)) { it.VecX = Clean(st.x); it.VecY = Clean(st.y); }
                ReadNum("Speed"); ReadNum("TimeOffset");
                break;
            case "spinArm":
                if (TryReadFloat(go, "ArmLength", out float al)) it.RangeVal = Clean(al);
                ReadNum("SpinSpeed"); ReadNum("TimeOffset");
                break;
            case "beam1":
            case "beam2":
            case "beam3":
                it.BeamCount = TryReadInt(go, "BeamCount", out int bc) ? bc : (spec.Shape == "beam3" ? 3 : (spec.Shape == "beam2" ? 2 : 1));
                if (TryReadFloat(go, "Length", out float bl)) it.RangeVal = Clean(bl);
                ReadNum("SpinSpeed"); ReadNum("TimeOffset");
                break;
            case "stomp":
                if (TryReadFloat(go, "Drop", out float dr)) it.RangeVal = Clean(dr);
                ReadNum("SlamSpeed"); ReadNum("WaitTime"); ReadNum("RestTime"); ReadNum("Delay");
                break;
            case "firejet":
                if (TryReadFloat(go, "Height", out float fh)) { it.RangeVal = Clean(fh); it.Params["Height"] = Clean(fh); }
                ReadNum("OnTime"); ReadNum("OffTime"); ReadNum("TimeOffset");
                break;
            case "leaper":
                if (TryReadFloat(go, "Height", out float lh)) it.RangeVal = Clean(lh);
                ReadNum("AirTime"); ReadNum("RestTime"); ReadNum("TimeOffset");
                break;
            case "cannon":
                if (TryReadFloat(go, "Range", out float cr)) it.RangeVal = Clean(cr);
                ReadNum("Speed"); ReadNum("Interval"); ReadNum("Delay");
                break;
            case "shipCannon":
                if (TryReadFloat(go, "Range", out float sr)) it.RangeVal = Clean(sr);
                ReadNum("PlatformWidth"); ReadNum("Speed"); ReadNum("Interval"); ReadNum("Delay");
                break;
            case "laser":
                ReadBool("AlwaysOn"); ReadNum("OnTime"); ReadNum("OffTime"); ReadNum("TimeOffset");
                break;
            case "laserMove":
                ReadBool("AlwaysOn"); ReadNum("OnTime"); ReadNum("OffTime"); ReadNum("TimeOffset");
                ReadNum("TravelDistance"); ReadNum("PauseTime"); ReadNum("TravelOffset");
                if (TryReadFloat(go, "TravelDistance", out float td) && TryReadFloat(go, "TravelTime", out float tt) && tt > 0.01f)
                    it.Params["Speed"] = Clean(Mathf.Abs(td) / tt);
                break;
            case "icicle":
                if (TryReadFloat(go, "TriggerRange", out float ir)) it.RangeVal = Clean(ir);
                ReadNum("WarnTime"); ReadNum("MaxSpeed"); ReadNum("ReturnDelay"); ReadNum("Acceleration");
                break;
            case "leak":
            case "leakSmall":
                if (TryReadVector2(go, "Drift", out Vector2 dk)) { it.VecX = Clean(dk.x); it.VecY = Clean(dk.y); }
                ReadNum("CalmTime"); ReadNum("ElectricTime"); ReadNum("DriftPeriod"); ReadNum("TimeOffset"); ReadNum("KillRadius");
                break;
            case "shardZone":
                ReadNum("FallSpeed"); ReadInt("DriftCount"); ReadNum("SwayAmount"); ReadInt("StrandCount"); ReadNum("OnTime"); ReadNum("OffTime"); ReadNum("TimeOffset");
                break;
            case "dashBoost":
                ReadNum("BoostSpeed"); ReadNum("BoostTime"); ReadNum("ExitSpeed");
                break;
            case "dashHold":
                ReadNum("HoldLaunchSpeed"); ReadNum("HoldLaunchTime"); ReadNum("HoldExitSpeed"); ReadNum("HoldMaxTime");
                break;
            case "iceSurface":
                ReadNum("Acceleration"); ReadNum("Deceleration");
                break;
            case "poolZone":
                ReadNum("MaxSinkSpeed"); ReadNum("MaxRiseSpeed"); ReadNum("StrokeStrength"); ReadNum("JumpScale");
                break;
            case "polarityElec":
                ReadNum("OnTime"); ReadNum("OffTime"); ReadNum("TimeOffset");
                break;
            case "polarityFlip":
                ReadEnum("Target"); ReadNum("OnTime"); ReadNum("OffTime"); ReadNum("TimeOffset");
                break;
            case "gustLane":
                ReadNum("PushSpeed"); ReadNum("PushAcceleration"); ReadBool("Intermittent"); ReadNum("OnTime"); ReadNum("OffTime"); ReadNum("TimeOffset");
                break;
            case "updraft":
                ReadNum("RiseSpeed"); ReadNum("LiftAcceleration"); ReadNum("ApexSoftness"); ReadBool("Intermittent"); ReadNum("OnTime"); ReadNum("OffTime"); ReadNum("TimeOffset");
                break;
            case "conveyor":
                ReadNum("Speed"); ReadNum("Grip");
                break;
            case "crackDash":
            case "crackPound":
                if (TryReadInt(go, "HitsToBreak", out int hb)) it.Hits = Mathf.Clamp(hb, 1, 3);
                if (TryReadBool(go, "ChainReaction", out bool ch)) it.Chained = ch;
                break;
            case "atom":
                ReadInt("NoteNumber");
                break;
            case "timeOrb":
            case "timeOrbBig":
            case "timeOrbMalus":
                ReadNum("Seconds");
                break;
            case "debugRespawn":
                if (TryReadInt(go, "Slot", out int sl)) it.Params["Slot"] = Mathf.Clamp(sl, 1, 3).ToString();
                if (TryReadEnumName(go, "HotKey", out string hk)) it.Params["HotKey"] = hk;
                break;
            case "cameraZone":
                var parts = new List<string>();
                if (TryReadBool(go, "ChangeDistance", out bool cd)) parts.Add($"ChangeDistance={(cd ? "true" : "false")}");
                if (TryReadFloat(go, "CameraDistance", out float dist)) parts.Add($"CameraDistance={Clean(dist).ToString("0.##", CultureInfo.InvariantCulture)}");
                if (TryReadBool(go, "ChangeOffset", out bool co)) parts.Add($"ChangeOffset={(co ? "true" : "false")}");
                if (TryReadVector3(go, "TargetOffset", out Vector3 to)) parts.Add(string.Format(CultureInfo.InvariantCulture, "TargetOffset=({0:0.##},{1:0.##},0)", Clean(to.x), Clean(to.y)));
                if (TryReadFloat(go, "BlendTime", out float bt)) parts.Add($"BlendTime={Clean(bt).ToString("0.##", CultureInfo.InvariantCulture)}");
                it.SetStr = string.Join("; ", parts);
                break;
        }
    }

    /* ================================================================
       JSON SERIALIZER (EXACT MATCH FOR ElementoLevelSketcher-v25-BETA.html)
       ================================================================ */
    private static string SerializeSketchJson(SceneMeta meta, List<ExportItem> items)
    {
        var sb = new StringBuilder(16384);
        sb.AppendLine("{");
        // 28 = the values below are the real Unity values: the Sketcher must not "migrate" them like an old sketch
        sb.AppendLine("  \"sketchVersion\": 28,");
        sb.AppendLine($"  \"nextNum\": {items.Select(i => i.Num).DefaultIfEmpty(0).Max() + 1},");
        sb.AppendLine($"  \"world\": {JStr(meta.World)},");
        sb.AppendLine($"  \"scene\": {JStr(meta.Scene)},");
        sb.AppendLine($"  \"threeStar\": {JNum(meta.ThreeStar)},");
        sb.AppendLine($"  \"twoStar\": {JNum(meta.TwoStar)},");
        sb.AppendLine($"  \"oneStar\": {JNum(meta.OneStar)},");
        sb.AppendLine($"  \"killY\": {JNum(meta.KillY)},");
        sb.AppendLine($"  \"killTopY\": {JNum(meta.KillTopY)},");
        sb.AppendLine($"  \"autoCamBounds\": {(meta.AutoCamBounds ? "true" : "false")},");
        sb.AppendLine($"  \"camBufX\": {JNum(meta.CamBufX)},");
        sb.AppendLine($"  \"camBufY\": {JNum(meta.CamBufY)},");
        sb.AppendLine("  \"items\": [");

        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i];
            sb.Append("    {");
            sb.Append($"\"id\":{JStr(it.Id)},");
            if (it.Num > 0) sb.Append($"\"num\":{it.Num},");
            sb.Append($"\"label\":{JStr(it.Label)},");
            sb.Append($"\"prefab\":{JStr(it.Prefab)},");
            sb.Append($"\"parent\":{JStr(it.Parent)},");
            sb.Append($"\"x\":{JNum(it.X)},\"y\":{JNum(it.Y)},\"w\":{JNum(it.W)},\"h\":{JNum(it.H)},\"rot\":{JNum(it.Rot)},");
            sb.Append($"\"rangeVal\":{(it.RangeVal.HasValue ? JNum(it.RangeVal.Value) : "null")},");
            sb.Append($"\"beamCount\":{it.BeamCount},\"vecX\":{JNum(it.VecX)},\"vecY\":{JNum(it.VecY)},");
            sb.Append($"\"hits\":{it.Hits},\"chained\":{(it.Chained ? "true" : "false")},");
            sb.Append($"\"gridAnchor\":{JStr(it.GridAnchor)},\"unityPivot\":{JStr(it.UnityPivot)},\"shape\":{JStr(it.Shape)},");
            sb.Append($"\"neon\":{(it.Neon ? "true" : "false")},\"cell\":{JNum(it.Cell)},");
            sb.Append($"\"worldColor\":{(it.WorldColor ? "true" : "false")},\"isLedge\":{(it.IsLedge ? "true" : "false")},\"isOneWay\":{(it.IsOneWay ? "true" : "false")},");
            sb.Append($"\"isOverlay\":{(it.IsOverlay ? "true" : "false")},\"isProp\":{(it.IsProp ? "true" : "false")},\"z\":{JNum(it.Z)},");
            sb.Append($"\"zoneTag\":{JStr(it.ZoneTag)},\"exportNoRot\":{(it.ExportNoRot ? "true" : "false")},\"color\":{JStr(it.Color)},");
            sb.Append($"\"matOverride\":{JStr(it.MatOverride)},");
            if (it.Points != null && it.Points.Count > 0)
                sb.Append("\"points\":[" + string.Join(",", it.Points.Select(v => "[" + JNum(v.x) + "," + JNum(v.y) + "]")) + "],");
            sb.Append("\"params\":{");
            int pk = 0;
            foreach (var kv in it.Params)
            {
                if (pk++ > 0) sb.Append(",");
                sb.Append($"{JStr(kv.Key)}:");
                if (kv.Value is bool bv) sb.Append(bv ? "true" : "false");
                else if (kv.Value is int iv) sb.Append(iv.ToString(CultureInfo.InvariantCulture));
                else if (kv.Value is float fv) sb.Append(JNum(fv));
                else sb.Append(JStr(kv.Value?.ToString() ?? ""));
            }
            sb.Append($"}},\"set\":{JStr(it.SetStr)},\"notes\":{JStr(it.Notes)}}}");
            if (i < items.Count - 1) sb.Append(",");
            sb.AppendLine();
        }

        sb.AppendLine("  ],");
        sb.AppendLine("  \"strokes\": [],");
        sb.AppendLine("  \"notes\": []");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static string BuildReport(SceneMeta meta, List<ExportItem> items, List<string> skipped, string savedPath)
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrEmpty(savedPath)) sb.AppendLine($"SAVED: {savedPath}\n");
        sb.AppendLine($"Scene: {meta.Scene} | World: {meta.World} | Stars: {meta.ThreeStar}s / {meta.TwoStar}s / {meta.OneStar}s | KillY: {meta.KillY}");
        sb.AppendLine($"Matched Items: {items.Count} | Skipped: {skipped.Count}");
        var byCat = items.GroupBy(i => i.Parent).OrderBy(g => g.Key);
        foreach (var g in byCat) sb.AppendLine($"  • {g.Key}: {g.Count()}");
        if (skipped.Count > 0)
        {
            sb.AppendLine("\nSkipped / Unrecognized objects:");
            foreach (var s in skipped) sb.AppendLine("  - " + s);
        }
        return sb.ToString();
    }

    /* ================================================================
       SERIALIZEDPROPERTY HELPERS (ZERO HARD MONOBEHAVIOUR DEPENDENCIES)
       ================================================================ */
    private static SerializedProperty FindPropOnAnyComponent(GameObject go, string propName)
    {
        foreach (var c in go.GetComponents<Component>())
        {
            if (c == null || c is Transform) continue;
            var so = new SerializedObject(c);
            var p = FindPropCaseInsensitive(so, propName);
            if (p != null) return p;
        }
        return null;
    }

    private static SerializedProperty FindPropCaseInsensitive(SerializedObject so, string propName)
    {
        var p = so.FindProperty(propName);
        if (p != null) return p;
        string lower = char.ToLowerInvariant(propName[0]) + propName.Substring(1);
        p = so.FindProperty(lower);
        if (p != null) return p;
        p = so.FindProperty("_" + lower);
        if (p != null) return p;
        p = so.FindProperty("m_" + propName);
        if (p != null) return p;
        return null;
    }

    private static bool TryReadFloat(GameObject go, string name, out float val)
    {
        var p = FindPropOnAnyComponent(go, name);
        if (p != null && p.propertyType == SerializedPropertyType.Float) { val = p.floatValue; return true; }
        if (p != null && p.propertyType == SerializedPropertyType.Integer) { val = p.intValue; return true; }
        val = 0f; return false;
    }
    private static bool TryReadInt(GameObject go, string name, out int val)
    {
        var p = FindPropOnAnyComponent(go, name);
        if (p != null && p.propertyType == SerializedPropertyType.Integer) { val = p.intValue; return true; }
        val = 0; return false;
    }
    private static bool TryReadBool(GameObject go, string name, out bool val)
    {
        var p = FindPropOnAnyComponent(go, name);
        if (p != null && p.propertyType == SerializedPropertyType.Boolean) { val = p.boolValue; return true; }
        val = false; return false;
    }
    private static bool TryReadVector2(GameObject go, string name, out Vector2 val)
    {
        var p = FindPropOnAnyComponent(go, name);
        if (p != null && p.propertyType == SerializedPropertyType.Vector2) { val = p.vector2Value; return true; }
        if (p != null && p.propertyType == SerializedPropertyType.Vector3) { var v = p.vector3Value; val = new Vector2(v.x, v.y); return true; }
        val = Vector2.zero; return false;
    }
    private static bool TryReadVector3(GameObject go, string name, out Vector3 val)
    {
        var p = FindPropOnAnyComponent(go, name);
        if (p != null && p.propertyType == SerializedPropertyType.Vector3) { val = p.vector3Value; return true; }
        if (p != null && p.propertyType == SerializedPropertyType.Vector3Int) { var v = p.vector3IntValue; val = new Vector3(v.x, v.y, v.z); return true; }
        val = Vector3.zero; return false;
    }
    private static bool TryReadEnumName(GameObject go, string name, out string val)
    {
        var p = FindPropOnAnyComponent(go, name);
        if (p != null && p.propertyType == SerializedPropertyType.Enum && p.enumValueIndex >= 0 && p.enumValueIndex < p.enumNames.Length)
        { val = p.enumNames[p.enumValueIndex]; return true; }
        val = ""; return false;
    }
    private static bool TryReadComponentVector3(GameObject go, string compTypeName, string propName, out Vector3 val)
    {
        foreach (var c in go.GetComponents<Component>())
        {
            if (c == null || !c.GetType().Name.Equals(compTypeName, StringComparison.OrdinalIgnoreCase)) continue;
            var p = FindPropCaseInsensitive(new SerializedObject(c), propName);
            if (p != null && p.propertyType == SerializedPropertyType.Vector3) { val = p.vector3Value; return true; }
        }
        val = Vector3.zero; return false;
    }

    private static string GetPrefabAssetName(GameObject go)
    {
        // The prefab that was really placed. (The "original source" of a variant is its BASE prefab: with it,
        // every coloured gate came back as Gate_Base and TimeOrb_Big as TimeOrb.)
        string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
        if (!string.IsNullOrEmpty(path)) return Path.GetFileNameWithoutExtension(path);
        return BasePrefabName(go);
    }

    // For a variant the Sketcher does not have (Saw_Fast...): its base prefab (Saw).
    private static string BasePrefabName(GameObject go)
    {
        var orig = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
        return orig != null ? orig.name : "";
    }

    private static string StripInstanceSuffix(string name)
    {
        string s = Regex.Replace(name, @"^\d+(?:\.\w+)*\s+(?=\S)", "");   // step written in front by older builds
        s = Regex.Replace(s, @"\s*\(\d+\)\s*$", "");
        s = Regex.Replace(s, @"_\d+$", "");
        return s.Trim();
    }

    private static bool IsKnownContainer(string name) => KnownContainers.Any(c => c.Equals(name, StringComparison.OrdinalIgnoreCase));
    private static bool IsIgnoredRoot(string name) => IgnoredRootNames.Any(n => name.StartsWith(n, StringComparison.OrdinalIgnoreCase));

    private static string InferWorld(string sceneName)
    {
        string u = sceneName.ToUpperInvariant();
        if (u.StartsWith("W1_")) return "Fire";
        if (u.StartsWith("W2_")) return "Earth";
        if (u.StartsWith("W3_")) return "Air";
        if (u.StartsWith("W4_")) return "Water";
        return "Tutorial";
    }

    private static string ExpectedWorldMaterial(string world, Spec spec)
    {
        string suf = world;
        if (spec.IsLedge) return $"M_Ledge_{suf}";
        if (spec.IsOneWay) return $"M_OneWay_{suf}";
        return $"M_Level_{suf}";
    }

    private static Vector2 RotVec(float vx, float vy, float deg) { float r = deg * Mathf.Deg2Rad; float c = Mathf.Cos(r), s = Mathf.Sin(r); return new Vector2(vx * c - vy * s, vx * s + vy * c); }
    private static float NormAngle(float deg) { float a = ((deg % 360f) + 360f) % 360f; return Clean(a > 180f ? a - 360f : a); }
    private static float Clean(float v) { float r = Mathf.Round(v * 100f) / 100f; return Mathf.Abs(r) < 0.0001f ? 0f : r; }
    private static string JNum(float v) => Clean(v).ToString("0.##", CultureInfo.InvariantCulture);
    private static string JStr(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "") + "\"";

    private void BuildSpecs()
    {
        _specs = new List<Spec>
        {
            new Spec("Ground_20x1", "Ground_20x1", "Environment", 20f, 1f, 20f, 1f, 0f, 0f, "TopLeft", "TopLeft", "grid", true, 1f, true, false, false, false, false, false, "", "#a855f7", 0f),
            new Spec("Wall_1x12", "Wall_1x12", "Environment", 1f, 12f, 1f, 12f, 0f, 0f, "TopLeft", "TopLeft", "grid", true, 1f, true, false, false, false, false, false, "", "#a855f7", 0f),
            new Spec("Ceiling_20x1", "Ceiling_20x1", "Environment", 20f, 1f, 20f, 1f, 0f, 0f, "TopLeft", "TopLeft", "grid", true, 1f, true, false, false, false, false, false, "", "#a855f7", 0f),
            new Spec("Block", "Block_1x1", "Environment", 1f, 1f, 1f, 1f, 0f, 0f, "TopLeft", "TopLeft", "grid", true, 1f, true, false, false, false, false, false, "", "#a855f7", 0f),
            new Spec("Ledge", "Ledge_8x1", "Environment", 4f, 0.5f, 4f, 0.5f, 0f, 0f, "TopLeft", "TopLeft", "ledge", true, 0.5f, true, true, false, false, false, false, "", "#c084fc", 0f),
            new Spec("OneWay", "OneWayPlatform", "Environment", 4f, 0.5f, 4f, 0.5f, 0f, 0f, "TopLeft", "TopLeft", "oneway", true, 0.5f, true, false, true, false, false, false, "", "#c084fc", 0f),
            new Spec("Slope_45", "Slope_45", "Environment", 2f, 2f, 2f, 2f, 0f, 0f, "BottomLeft", "BottomCenter", "slope", false, 1f, true, false, false, false, false, false, "", "#a855f7", 0f),
            new Spec("MovingPlat", "MovingPlatform 1", "Environment", 4f, 1f, 4f, 1f, 0f, 0f, "BottomLeft", "Center", "moving", true, 1f, false, false, false, false, false, false, "", "#ffd60a", 0f),
            new Spec("ElevatorPlatform", "ElevatorPlatform", "Environment", 4f, 1f, 4f, 1f, 0f, 0f, "BottomLeft", "Center", "elevator", true, 1f, false, false, false, false, false, false, "", "#e58e0b", 0f),
            new Spec("Crumbling", "CrumblingBlock", "Environment", 2f, 1f, 2f, 1f, 0f, 0f, "BottomLeft", "Center", "cracked", true, 1f, false, false, false, false, false, false, "", "#ffd60a", 0f),
            new Spec("BouncePad", "BouncePad", "Interactables", 3f, 0.5f, 3f, 0.5f, 0f, 0f, "BottomLeft", "BottomCenter", "pad", false, 1f, false, false, false, false, false, false, "", "#ffd60a", 0f),
            new Spec("Cache_Block", "Cache_Block", "Interactables", 1f, 1f, 1f, 1f, 0f, 0f, "BottomLeft", "Center", "cacheBlock", false, 1f, false, false, false, false, false, false, "", "#f2f8d0", 0f),
            new Spec("Slope_45_Climb", "Slope_45 Climb", "Environment", 1f, 1f, 1f, 1f, 0f, 0f, "BottomLeft", "BottomCenter", "slopeClimb", false, 1f, false, false, false, false, false, false, "", "#ffd60a", 0f),
            new Spec("ElectricCable", "ElectricCable", "Interactables", 2f, 2f, 2f, 2f, 0f, 0f, "BottomLeft", "Center", "cable", false, 1f, false, false, false, false, false, true, "", "#ffd60a", 0f),
            new Spec("PowerSwitch", "PowerSwitch", "Interactables", 1f, 1f, 1f, 1f, 0f, 0f, "TopLeft", "TopLeft", "powerSwitch", true, 1f, false, false, false, false, false, true, "", "#ffe9a3", 0f),
            new Spec("SwitchBlock", "SwitchBlock", "Interactables", 3f, 1f, 3f, 1f, 0f, 0f, "TopLeft", "TopLeft", "switchBlock", true, 1f, false, false, false, false, false, true, "", "#ffe9a3", 0f),
            new Spec("TeleportPortals", "TeleportPortals", "Interactables", 2.5f, 2.5f, 2.5f, 2.5f, 0f, 0f, "BottomLeft", "Center", "teleportPair", false, 1f, false, false, false, false, false, true, "", "#a78bfa", 0f),
            new Spec("Spike_1x1", "Spike", "Hazards", 1f, 1f, 1f, 1f, 0f, 0f, "BottomLeft", "BottomCenter", "spike", false, 1f, false, false, false, false, false, false, "", "#ff2a85", 0f),
            new Spec("Spike_2x2", "Spike", "Hazards", 2f, 2f, 2f, 2f, 0f, 0f, "BottomLeft", "BottomCenter", "spike", false, 1f, false, false, false, false, false, false, "", "#ff2a85", 0f),
            new Spec("Saw", "Saw", "Hazards", 2f, 2f, 2f, 2f, 0f, 0f, "BottomLeft", "Center", "saw", false, 1f, false, false, false, false, false, false, "", "#ff2a6d", 0f),
            new Spec("SpinArm", "SpinArm", "Hazards", 1.5f, 1f, 1.5f, 1f, 0f, 0f, "BottomLeft", "Center", "spinArm", false, 1f, false, false, false, false, false, false, "", "#d946ef", 0f),
            new Spec("KillPit", "KillPit", "Hazards", 1f, 1f, 1f, 1f, 0f, 0f, "TopLeft", "TopLeft", "killpit", true, 0.25f, false, false, false, false, false, false, "", "#ff1744", 0f),
            new Spec("FireJet", "FireJet", "Hazards", 1f, 3.5f, 1f, 3.5f, 0f, 0f, "BottomLeft", "BottomCenter", "firejet", false, 1f, false, false, false, false, false, false, "", "#ff3b1f", 0f),
            new Spec("LavaLeaper", "LavaLeaper", "Hazards", 1f, 1f, 1f, 1f, 0f, 0f, "BottomLeft", "Center", "leaper", false, 1f, false, false, false, false, false, false, "", "#ff4d2e", 0f),
            new Spec("Cannon", "Cannon", "Hazards", 2f, 1.5f, 2f, 1.5f, 0f, 0f, "BottomLeft", "Center", "cannon", false, 1f, false, false, false, false, false, false, "", "#ff334b", 0f),
            new Spec("RotBeam_1B", "RotatingBeam", "Hazards", 3f, 3f, 3f, 3f, 0f, 0f, "BottomLeft", "Center", "beam1", false, 1f, false, false, false, false, false, false, "", "#ff33cc", 0f),
            new Spec("RotBeam_2B", "RotatingBeam", "Hazards", 3f, 3f, 3f, 3f, 0f, 0f, "BottomLeft", "Center", "beam2", false, 1f, false, false, false, false, false, false, "", "#ff33cc", 0f),
            new Spec("RotBeam_3B", "RotatingBeam", "Hazards", 3f, 3f, 3f, 3f, 0f, 0f, "BottomLeft", "Center", "beam3", false, 1f, false, false, false, false, false, false, "", "#ff33cc", 0f),
            new Spec("LaserBeam", "LaserBeam", "Hazards", 6f, 0.5f, 6f, 0.5f, 0f, 0f, "BottomLeft", "LeftCenter", "laser", false, 1f, false, false, false, false, false, false, "", "#ff2a85", 0f),
            new Spec("LaserBeam_Moving", "LaserBeam_Moving", "Hazards", 6f, 0.5f, 6f, 0.5f, 0f, 0f, "BottomLeft", "LeftCenter", "laserMove", false, 1f, false, false, false, false, false, false, "", "#ff2a85", 0f),
            new Spec("StompBlock", "StompBlock", "Hazards", 3f, 3f, 3f, 3f, 0f, 0f, "BottomLeft", "Center", "stomp", false, 1f, false, false, false, false, false, false, "", "#c724ff", 0f),
            new Spec("ShipCannon", "ShipCannon", "Platforms", 4f, 1.5f, 4f, 1.5f, 0f, 0f, "BottomLeft", "Center", "shipCannon", false, 1f, false, false, false, false, false, true, "", "#22d3ee", 0f),
            new Spec("Shards_Stream", "DataShards_Stream", "Hazards", 4f, 10f, 4f, 10f, 0f, 0f, "TopLeft", "TopCenter", "shardZone", false, 1f, false, false, false, true, false, true, "STREAM", "#ff1e2d", 0f),
            new Spec("Shards_Drift", "DataShards_Drift", "Hazards", 6f, 10f, 6f, 10f, 0f, 0f, "TopLeft", "TopCenter", "shardZone", false, 1f, false, false, false, true, false, true, "DRIFT", "#ff2a9d", 0f),
            new Spec("MemLeak_Sml", "MemoryLeak_Small", "Hazards", 1f, 1f, 1f, 1f, 0f, 0f, "BottomLeft", "Center", "leakSmall", false, 1f, false, false, false, false, false, true, "", "#4dffdb", 0f),
            new Spec("MemoryLeak", "MemoryLeak", "Hazards", 1f, 2f, 1f, 2f, 0f, 0f, "BottomLeft", "Center", "leak", false, 1f, false, false, false, false, false, true, "", "#4dffdb", 0f),
            new Spec("IcicleShard", "IcicleShard", "Hazards", 1f, 1.5f, 1f, 1.5f, 0f, 0f, "BottomLeft", "TopCenter", "icicle", false, 1f, false, false, false, false, false, false, "", "#80ecff", 0f),
            new Spec("Gate_Fire", "ElementGate _Fire", "Interactables", 1f, 3f, 1f, 3f, 0f, 0f, "BottomLeft", "Center", "gateFire", false, 1f, false, false, false, false, false, false, "", "#ff8c1a", 0f),
            new Spec("Orb_Fire", "Orb_Fire", "Interactables", 1f, 1f, 1f, 1f, 0f, 0f, "BottomLeft", "Center", "orb", false, 1f, false, false, false, false, false, false, "", "#ff991a", 0f),
            new Spec("DashBoost", "DashBoost", "Interactables", 3f, 3f, 3f, 3f, 0f, 0f, "BottomLeft", "Center", "dashBoost", false, 1f, false, false, false, false, false, false, "", "#ffa62b", 0f),
            new Spec("DashHold", "DashHold", "Interactables", 2f, 2f, 2f, 2f, 0f, 0f, "BottomLeft", "Center", "dashHold", false, 1f, false, false, false, false, false, false, "", "#ff3b14", 0f),
            new Spec("Crack_Dash_1x1", "DashWall_Cracked", "Interactables", 1f, 1f, 1f, 1f, 0f, 0f, "BottomLeft", "Center", "crackDash", false, 1f, false, false, false, false, false, false, "", "#ff8c1a", 0f),
            new Spec("Gate_Water", "ElementGate_Water", "Interactables", 1f, 3f, 1f, 3f, 0f, 0f, "BottomLeft", "Center", "gateWater", false, 1f, false, false, false, false, false, false, "", "#78f0ff", 0f),
            new Spec("Orb_Water", "Orb_Water", "Interactables", 1f, 1f, 1f, 1f, 0f, 0f, "BottomLeft", "Center", "orb", false, 1f, false, false, false, false, false, false, "", "#78f0ff", 0f),
            new Spec("IceSurface", "IceSurface", "Environment", 6f, 1f, 6f, 1f, 0f, 0f, "TopLeft", "TopLeft", "iceSurface", true, 1f, false, false, false, false, false, false, "", "#9eeeff", 0f),
            new Spec("Pool_Gravity", "CoolantPool", "Interactables", 12f, 8f, 12f, 8f, 0f, 0f, "TopLeft", "Center", "poolZone", false, 1f, false, false, false, true, false, true, "GRAV", "#2e8bff", 0f),
            new Spec("Pool_Float", "CoolantPool_Float", "Interactables", 12f, 8f, 12f, 8f, 0f, 0f, "TopLeft", "Center", "poolZone", false, 1f, false, false, false, true, false, true, "FLOAT", "#22e57a", 0f),
            new Spec("GravPad_Ice", "IcePad", "Interactables", 3f, 0.25f, 3f, 0.25f, 0f, 0f, "BottomLeft", "BottomCenter", "gravIce", false, 1f, false, false, false, false, false, false, "", "#b8f4ff", 0f),
            new Spec("GravPad_Vap", "VaporPad", "Interactables", 3f, 0.25f, 3f, 0.25f, 0f, 0f, "BottomLeft", "BottomCenter", "gravVapor", false, 1f, false, false, false, false, false, false, "", "#e8d8ff", 0f),
            new Spec("Polarity_Elec", "PolarityPanel_Electric", "Interactables", 6f, 1f, 6f, 1f, 0f, 0f, "TopLeft", "TopLeft", "polarityElec", true, 1f, false, false, false, false, false, false, "", "#00e5ff", 0f),
            new Spec("Polarity_Flip", "PolarityPanel_Flip", "Interactables", 6f, 1f, 6f, 1f, 0f, 0f, "TopLeft", "TopLeft", "polarityFlip", true, 1f, false, false, false, false, false, false, "", "#00e5ff", 0f),
            new Spec("Gate_Air", "ElementGate_Air", "Interactables", 1f, 3f, 1f, 3f, 0f, 0f, "BottomLeft", "Center", "gateAir", false, 1f, false, false, false, false, false, false, "", "#f0f0e4", 0f),
            new Spec("Orb_Air", "Orb_Air", "Interactables", 1f, 1f, 1f, 1f, 0f, 0f, "BottomLeft", "Center", "orb", false, 1f, false, false, false, false, false, false, "", "#f5f5e8", 0f),
            new Spec("GustLane", "GustLane", "Interactables", 6f, 3f, 6f, 3f, 0f, 0f, "BottomLeft", "Center", "gustLane", false, 1f, false, false, false, false, false, false, "", "#e6e6c8", 0f),
            new Spec("UpdraftFan", "UpdraftFan", "Interactables", 3f, 8f, 3f, 8f, 0f, 0f, "BottomLeft", "BottomCenter", "updraft", false, 1f, false, false, false, false, false, false, "", "#e6f5d8", 0f),
            new Spec("Conveyor", "ConveyorPanel", "Environment", 6f, 1f, 6f, 1f, 0f, 0f, "TopLeft", "Center", "conveyor", false, 1f, false, false, false, false, false, true, "", "#e5e5b8", 0f),
            new Spec("Gate_Earth", "ElementGate_Earth", "Interactables", 1f, 3f, 1f, 3f, 0f, 0f, "BottomLeft", "Center", "gateEarth", false, 1f, false, false, false, false, false, false, "", "#c28e4c", 0f),
            new Spec("Orb_Earth", "Orb_Earth", "Interactables", 3f, 1f, 3f, 1f, 0f, 0f, "BottomLeft", "BottomCenter", "earthPad", false, 1f, false, false, false, false, false, false, "", "#c28e4c", 0f),
            new Spec("Crack_Pound_1x1", "CrackBlock", "Interactables", 1f, 1f, 1f, 1f, 0f, 0f, "BottomLeft", "TopLeft", "crackPound", false, 1f, false, false, false, false, false, false, "", "#4ade80", 0f),
            new Spec("Crack_Pound_2v2", "CrackedBlocks_4x4", "Interactables", 2f, 2f, 2f, 2f, 0f, 0f, "BottomLeft", "TopLeft", "crackPound", false, 1f, false, false, false, false, false, false, "", "#4ade80", 0f),
            new Spec("CameraZone", "CameraZone", "Flow", 8f, 6f, 8f, 6f, 0f, 0f, "TopLeft", "Center", "cameraZone", false, 1f, false, false, false, true, false, false, "CAM", "#38bdf8", 0f),
            new Spec("LevelCameraBounds", "LevelCameraBounds", "Flow", 60f, 24f, 60f, 24f, 0f, 0f, "TopLeft", "Center", "cameraBounds", false, 1f, false, false, false, true, false, true, "BOUNDS", "#ff8c1a", 0f),
            new Spec("StartPortal", "@existing:StartPortal", "Flow", 1.5f, 2.5f, 1.5f, 2.5f, 0f, 0f, "BottomLeft", "BottomCenter", "arch", false, 1f, false, false, false, false, false, false, "", "#a855f7", 0f),
            new Spec("End_Portal", "@existing:End_Portal", "Flow", 2.5f, 2.5f, 2.5f, 2.5f, 0f, 0f, "BottomLeft", "Center", "portal", false, 1f, false, false, false, false, false, false, "", "#26ff73", 0f),
            new Spec("CheckPoint", "CheckPoint", "Checkpoints", 2.5f, 3f, 2.5f, 3f, 0f, 0f, "BottomLeft", "Center", "checkpoint", false, 1f, false, false, false, false, false, false, "", "#33f28c", 0f),
            new Spec("DebugRespawn", "DebugRespawn", "Flow", 1f, 1f, 1f, 1f, 0f, 0f, "BottomLeft", "BottomCenter", "debugRespawn", false, 1f, false, false, false, false, false, false, "", "#ff33e6", 0f),
            new Spec("Diamond", "Diamond", "Collectibles", 1f, 1f, 1f, 1f, 0f, 0f, "BottomLeft", "Center", "diamond", false, 1f, false, false, false, false, false, false, "", "#80f2ff", 0f),
            new Spec("Atom", "Atom", "Collectibles", 1f, 1f, 1f, 1f, 0f, 0f, "BottomLeft", "Center", "atom", false, 1f, false, false, false, false, false, false, "", "#ffffff", 0f),
            new Spec("TimeOrb", "TimeOrb", "Flow", 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, "BottomLeft", "Center", "timeOrb", false, 1f, false, false, false, false, false, false, "", "#ffd13b", 0f),
            new Spec("TimeOrb_Big", "TimeOrb_Big", "Flow", 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, "BottomLeft", "Center", "timeOrbBig", false, 1f, false, false, false, false, false, false, "", "#ffe885", 0f),
            new Spec("TimeOrb_Malus", "TimeOrb_Malus", "Flow", 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, "BottomLeft", "Center", "timeOrbMalus", false, 1f, false, false, false, false, false, false, "", "#ff334b", 0f),
            new Spec("Gate_Base", "ElementGate_Base", "Interactables", 1f, 3f, 1f, 3f, 0f, 0f, "BottomLeft", "Center", "gateWater", false, 1f, false, false, false, false, false, false, "", "#e6d88a", 0f),
            new Spec("Gate_Aether", "ElementGate_Aether", "Interactables", 1f, 3f, 1f, 3f, 0f, 0f, "BottomLeft", "Center", "gateWater", false, 1f, false, false, false, false, false, false, "", "#c084fc", 0f),
            new Spec("BG_CoreBus_Radiator", "BG_CoreBus_Radiator", "", 11.2f, 7f, 11.2f, 7f, 0f, 0f, "BottomLeft", "PropPivot", "propSlats", false, 1f, false, false, false, false, true, false, "", "#e879f9", 8f),
            new Spec("BG_GlitchFrame_Wire", "BG_GlitchFrame_Wire", "", 6f, 6f, 6f, 6f, 0f, 0f, "BottomLeft", "PropPivot", "propFrame", false, 1f, false, false, false, false, true, false, "", "#e879f9", 8f),
            new Spec("BG_InvertedTower", "BG_InvertedTower", "", 3.6f, 16.6f, 3.6f, 16.6f, 0f, -8.3f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#e879f9", 24f),
            new Spec("BG_NestedHypercube", "BG_NestedHypercube", "", 7.8f, 8.2f, 7.8f, 8.2f, 0f, 0f, "BottomLeft", "PropPivot", "propCube", false, 1f, false, false, false, false, true, false, "", "#e879f9", 24f),
            new Spec("BG_AirflowStream", "BG_AirflowStream", "", 14f, 2.2f, 14f, 2.2f, 0f, 0f, "BottomLeft", "PropPivot", "propLine", false, 1f, false, false, false, false, true, false, "", "#e5e5c8", 8f),
            new Spec("BG_CoolingFan_BladeHub", "BG_CoolingFan_BladeHub", "", 15.7f, 15.7f, 15.7f, 15.7f, 0f, 0f, "BottomLeft", "PropPivot", "propFan", false, 1f, false, false, false, false, true, false, "", "#e5e5c8", 24f),
            new Spec("BG_FloatingRack_Open", "BG_FloatingRack_Open", "", 4.4f, 6.7f, 4.4f, 6.7f, 0f, 0f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#e5e5c8", 8f),
            new Spec("BG_VentGrate_Slats", "BG_VentGrate_Slats", "", 6.8f, 6f, 6.8f, 6f, 0f, 3f, "BottomLeft", "PropPivot", "propSlats", false, 1f, false, false, false, false, true, false, "", "#e5e5c8", 8f),
            new Spec("BG_CapacitorPillar", "BG_CapacitorPillar", "", 3.4f, 15.2f, 3.4f, 15.2f, 0f, 7.6f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_ChipMonolith", "BG_ChipMonolith", "", 5.9f, 22f, 5.9f, 22f, 0f, 11f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_ChipMonolith_B", "BG_ChipMonolith_B", "", 4.3f, 15f, 4.3f, 15f, 0f, 7.5f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_ChipPedestal_A", "BG_ChipPedestal_A", "", 4.1f, 3.2f, 4.1f, 3.2f, 0f, 1.5f, "BottomLeft", "PropPivot", "propBox", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_ChipPedestal_B", "BG_ChipPedestal_B", "", 6f, 4.5f, 6f, 4.5f, 0f, 2.2f, "BottomLeft", "PropPivot", "propBox", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_CircuitBoard_Panel_A", "BG_CircuitBoard_Panel_A", "", 8f, 6.5f, 8f, 6.5f, 0f, 3.3f, "BottomLeft", "PropPivot", "propBox", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_CircuitBoard_Panel_B", "BG_CircuitBoard_Panel_B", "", 12f, 9f, 12f, 9f, 0f, 4.5f, "BottomLeft", "PropPivot", "propBox", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_CircuitTrace_Floor", "BG_CircuitTrace_Floor", "", 10.3f, 1f, 10.3f, 1f, 0f, 0f, "BottomLeft", "PropPivot", "propLine", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_CircuitTrace_Wall", "BG_CircuitTrace_Wall", "", 8.3f, 3.2f, 8.3f, 3.2f, 0f, 0f, "BottomLeft", "PropPivot", "propLine", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_Conduit_Bundle_A", "BG_Conduit_Bundle_A", "", 9f, 1.8f, 9f, 1.8f, 0f, 0f, "BottomLeft", "PropPivot", "propBeam", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_Conduit_Bundle_B", "BG_Conduit_Bundle_B", "", 14f, 3f, 14f, 3f, 0f, 0f, "BottomLeft", "PropPivot", "propBeam", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_CPUFan_Giant", "BG_CPUFan_Giant", "", 13.6f, 13.6f, 13.6f, 13.6f, 0f, 0f, "BottomLeft", "PropPivot", "propFan", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_CPUFan_Giant_B", "BG_CPUFan_Giant_B", "", 18.8f, 18.8f, 18.8f, 18.8f, 0f, 0f, "BottomLeft", "PropPivot", "propFan", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_DataGrid_FloorPlane", "BG_DataGrid_FloorPlane", "", 60f, 1f, 60f, 1f, 0f, 0f, "BottomLeft", "PropPivot", "propFloor", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_DataGrid_FloorPlane_B", "BG_DataGrid_FloorPlane_B", "", 100f, 1f, 100f, 1f, 0f, 0f, "BottomLeft", "PropPivot", "propFloor", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_DataPyramid_L", "BG_DataPyramid_L", "", 11f, 11f, 11f, 11f, 0f, 0f, "BottomLeft", "PropPivot", "propPyramid", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_DataPyramid_M", "BG_DataPyramid_M", "", 7f, 7f, 7f, 7f, 0f, 0f, "BottomLeft", "PropPivot", "propPyramid", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_DataPyramid_S", "BG_DataPyramid_S", "", 4f, 4f, 4f, 4f, 0f, 0f, "BottomLeft", "PropPivot", "propPyramid", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_ElementVein_A", "BG_ElementVein_A", "", 8f, 3f, 8f, 3f, 0f, 0f, "BottomLeft", "PropPivot", "propLine", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_ElementVein_B", "BG_ElementVein_B", "", 14f, 4f, 14f, 4f, 0f, 0f, "BottomLeft", "PropPivot", "propLine", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_FloatingWireCube_L", "BG_FloatingWireCube_L", "", 7.6f, 7.9f, 7.6f, 7.9f, 0f, 0f, "BottomLeft", "PropPivot", "propCube", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_FloatingWireCube_M", "BG_FloatingWireCube_M", "", 4.6f, 4.8f, 4.6f, 4.8f, 0f, 0f, "BottomLeft", "PropPivot", "propCube", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_FloatingWireCube_Nested", "BG_FloatingWireCube_Nested", "", 6.5f, 6.8f, 6.5f, 6.8f, 0f, 0f, "BottomLeft", "PropPivot", "propCube", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_FloatingWireCube_S", "BG_FloatingWireCube_S", "", 2.4f, 2.5f, 2.4f, 2.5f, 0f, 0f, "BottomLeft", "PropPivot", "propCube", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_HeatsinkWall", "BG_HeatsinkWall", "", 10f, 15.1f, 10f, 15.1f, 0f, 7.6f, "BottomLeft", "PropPivot", "propSlats", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_HorizonGlow_A", "BG_HorizonGlow_A", "", 48f, 10f, 48f, 10f, 0f, 5f, "BottomLeft", "PropPivot", "propGlow", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 45f),
            new Spec("BG_HorizonGlow_B", "BG_HorizonGlow_B", "", 84f, 16f, 84f, 16f, 0f, 8f, "BottomLeft", "PropPivot", "propGlow", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 45f),
            new Spec("BG_InductorRing", "BG_InductorRing", "", 4.4f, 4.4f, 4.4f, 4.4f, 0f, 0f, "BottomLeft", "PropPivot", "propRing", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_InductorRing_B", "BG_InductorRing_B", "", 7f, 7f, 7f, 7f, 0f, 0f, "BottomLeft", "PropPivot", "propRing", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_LEDRow", "BG_LEDRow", "", 2.7f, 1f, 2.7f, 1f, 0f, 0f, "BottomLeft", "PropPivot", "propBeam", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_LEDRow_B", "BG_LEDRow_B", "", 4.4f, 1f, 4.4f, 1f, 0f, 0f, "BottomLeft", "PropPivot", "propBeam", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_NodeFlare_A", "BG_NodeFlare_A", "", 1.2f, 1.2f, 1.2f, 1.2f, 0f, 0f, "BottomLeft", "PropPivot", "propGlow", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_NodeFlare_B", "BG_NodeFlare_B", "", 2.2f, 2.2f, 2.2f, 2.2f, 0f, 0f, "BottomLeft", "PropPivot", "propGlow", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_PCB_FloorTiles_A", "BG_PCB_FloorTiles_A", "", 16f, 1.6f, 16f, 1.6f, 0f, 0.7f, "BottomLeft", "PropPivot", "propFloor", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_PCB_FloorTiles_B", "BG_PCB_FloorTiles_B", "", 26f, 2.5f, 26f, 2.5f, 0f, 1.2f, "BottomLeft", "PropPivot", "propFloor", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_PyramidCluster_A", "BG_PyramidCluster_A", "", 9f, 6f, 9f, 6f, 0f, 0f, "BottomLeft", "PropPivot", "propPyramid", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_PyramidCluster_B", "BG_PyramidCluster_B", "", 14f, 9f, 14f, 9f, 0f, 0f, "BottomLeft", "PropPivot", "propPyramid", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_PyramidStack_A", "BG_PyramidStack_A", "", 5f, 10f, 5f, 10f, 0f, 0f, "BottomLeft", "PropPivot", "propPyramid", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_PyramidStack_B", "BG_PyramidStack_B", "", 7f, 15f, 7f, 15f, 0f, 0f, "BottomLeft", "PropPivot", "propPyramid", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_QFPChip", "BG_QFPChip", "", 5.7f, 5.7f, 5.7f, 5.7f, 0f, 0f, "BottomLeft", "PropPivot", "propBox", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_RAMStick_Tower", "BG_RAMStick_Tower", "", 4.2f, 16.8f, 4.2f, 16.8f, 0f, 8.4f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_Resistor", "BG_Resistor", "", 3.5f, 1f, 3.5f, 1f, 0f, 0f, "BottomLeft", "PropPivot", "propBeam", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_Resistor_B", "BG_Resistor_B", "", 5.4f, 1.5f, 5.4f, 1.5f, 0f, 0f, "BottomLeft", "PropPivot", "propBeam", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_RibbonCable_Bundle", "BG_RibbonCable_Bundle", "", 12f, 4f, 12f, 4f, 0f, 0f, "BottomLeft", "PropPivot", "propLine", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_ServerRack_Tall", "BG_ServerRack_Tall", "", 2.4f, 10f, 2.4f, 10f, 0f, 5f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_ServerRack_Wide", "BG_ServerRack_Wide", "", 5f, 5.2f, 5f, 5.2f, 0f, 2.6f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_ServerTower_Cluster_A", "BG_ServerTower_Cluster_A", "", 9.7f, 16.6f, 9.7f, 16.6f, 0f, 8.3f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_ServerTower_Cluster_B", "BG_ServerTower_Cluster_B", "", 13.1f, 24.6f, 13.1f, 24.6f, -0.1f, 12.3f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("BG_ServerTower_LED_A", "BG_ServerTower_LED_A", "", 3.4f, 16f, 3.4f, 16f, 0f, 8f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_ServerTower_LED_B", "BG_ServerTower_LED_B", "", 4.6f, 22f, 4.6f, 22f, 0f, 11f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_SupportBeam", "BG_SupportBeam", "", 10.1f, 1.1f, 10.1f, 1.1f, 0f, 0f, "BottomLeft", "PropPivot", "propBeam", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 4f),
            new Spec("BG_SupportBeam_B", "BG_SupportBeam_B", "", 16.1f, 1.4f, 16.1f, 1.4f, 0f, 0f, "BottomLeft", "PropPivot", "propBeam", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 4f),
            new Spec("BG_TrussPillar", "BG_TrussPillar", "", 1.2f, 10.1f, 1.2f, 10.1f, 0f, 5f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 4f),
            new Spec("BG_TrussPillar_B", "BG_TrussPillar_B", "", 1.6f, 15.1f, 1.6f, 15.1f, 0f, 7.5f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 4f),
            new Spec("BG_DrivePlatter_Ring", "BG_DrivePlatter_Ring", "", 8.9f, 5.2f, 8.9f, 5.2f, 0f, 1.7f, "BottomLeft", "PropPivot", "propRing", false, 1f, false, false, false, false, true, false, "", "#4ade80", 8f),
            new Spec("BG_HeavyMonolith_Stack", "BG_HeavyMonolith_Stack", "", 5.1f, 17.7f, 5.1f, 17.7f, -0.1f, 9f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#4ade80", 24f),
            new Spec("BG_Pillar_Cracked", "BG_Pillar_Cracked", "", 3.2f, 16f, 3.2f, 16f, 0f, 8f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#4ade80", 8f),
            new Spec("BG_SecurityGate_Frame", "BG_SecurityGate_Frame", "", 9.6f, 10.1f, 9.6f, 10.1f, 0f, 5.1f, "BottomLeft", "PropPivot", "propFrame", false, 1f, false, false, false, false, true, false, "", "#4ade80", 8f),
            new Spec("FG_CabinetFrame", "FG_CabinetFrame", "", 10f, 7.4f, 10f, 7.4f, 0f, 0.2f, "BottomLeft", "PropPivot", "propFrame", false, 1f, false, false, false, false, true, false, "", "#94a3b8", -6f),
            new Spec("FG_CableSwoop", "FG_CableSwoop", "", 12f, 3f, 12f, 3f, 0f, 0f, "BottomLeft", "PropPivot", "propLine", false, 1f, false, false, false, false, true, false, "", "#94a3b8", -6f),
            new Spec("FG_CableSwoop_B", "FG_CableSwoop_B", "", 18f, 4f, 18f, 4f, 0f, 0f, "BottomLeft", "PropPivot", "propLine", false, 1f, false, false, false, false, true, false, "", "#94a3b8", -6f),
            new Spec("FG_CapacitorEdge", "FG_CapacitorEdge", "", 5.5f, 14f, 5.5f, 14f, 0f, 7f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#94a3b8", -6f),
            new Spec("FG_CapacitorEdge_B", "FG_CapacitorEdge_B", "", 7.5f, 18f, 7.5f, 18f, 0f, 9f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#94a3b8", -6f),
            new Spec("FG_ChassisPost", "FG_ChassisPost", "", 0.9f, 18f, 0.9f, 18f, 0f, 9f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#94a3b8", -6f),
            new Spec("FG_CornerBracket", "FG_CornerBracket", "", 4.2f, 4.2f, 4.2f, 4.2f, 2.1f, 2.1f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#94a3b8", -6f),
            new Spec("FG_HeatsinkCorner", "FG_HeatsinkCorner", "", 3.9f, 7f, 3.9f, 7f, 1.7f, 3.5f, "BottomLeft", "PropPivot", "propSlats", false, 1f, false, false, false, false, true, false, "", "#94a3b8", -6f),
            new Spec("FG_HeatsinkCorner_B", "FG_HeatsinkCorner_B", "", 6.6f, 10f, 6.6f, 10f, 3f, 5f, "BottomLeft", "PropPivot", "propSlats", false, 1f, false, false, false, false, true, false, "", "#94a3b8", -6f),
            new Spec("FG_PinHeader", "FG_PinHeader", "", 4.6f, 1.6f, 4.6f, 1.6f, 0f, 0.8f, "BottomLeft", "PropPivot", "propBeam", false, 1f, false, false, false, false, true, false, "", "#94a3b8", -6f),
            new Spec("FG_PinHeader_B", "FG_PinHeader_B", "", 7.6f, 2f, 7.6f, 2f, 0f, 1f, "BottomLeft", "PropPivot", "propBeam", false, 1f, false, false, false, false, true, false, "", "#94a3b8", -6f),
            new Spec("BG_HeatRise_Curtain", "BG_HeatRise_Curtain", "", 7f, 12f, 7f, 12f, 0f, 6f, "BottomLeft", "PropPivot", "propBox", false, 1f, false, false, false, false, true, false, "", "#fb923c", 8f),
            new Spec("BG_Heatsink_Fins", "BG_Heatsink_Fins", "", 9.8f, 17.1f, 9.8f, 17.1f, 0f, 8.6f, "BottomLeft", "PropPivot", "propSlats", false, 1f, false, false, false, false, true, false, "", "#fb923c", 8f),
            new Spec("BG_ThermalPipe_Vertical", "BG_ThermalPipe_Vertical", "", 1.5f, 14f, 1.5f, 14f, 0f, 7f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#fb923c", 8f),
            new Spec("BG_WarningBar_Frame", "BG_WarningBar_Frame", "", 7.9f, 5.9f, 7.9f, 5.9f, 0f, 0f, "BottomLeft", "PropPivot", "propFrame", false, 1f, false, false, false, false, true, false, "", "#fb923c", 8f),
            new Spec("FX_GlowPool_A", "FX_GlowPool_A", "", 4.5f, 1f, 4.5f, 1f, 0f, 0f, "BottomLeft", "PropPivot", "propGlow", false, 1f, false, false, false, false, true, false, "", "#fde047", 1f),
            new Spec("FX_GlowPool_B", "FX_GlowPool_B", "", 8.5f, 1f, 8.5f, 1f, 0f, 0f, "BottomLeft", "PropPivot", "propGlow", false, 1f, false, false, false, false, true, false, "", "#fde047", 1f),
            new Spec("FX_SparkArc", "FX_SparkArc", "", 4f, 2f, 4f, 2f, 0f, 0f, "BottomLeft", "PropPivot", "propLine", false, 1f, false, false, false, false, true, false, "", "#fde047", 1f),
            new Spec("Prop_FloatingShape", "Prop_FloatingShape", "", 3f, 3f, 3f, 3f, 0f, 0f, "BottomLeft", "PropPivot", "propCube", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("Prop_GridPlane", "Prop_GridPlane", "", 20f, 12f, 20f, 12f, 0f, 0f, "BottomLeft", "PropPivot", "propFloor", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 24f),
            new Spec("Prop_Pillar", "Prop_Pillar", "", 2f, 12f, 2f, 12f, 0f, 0f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#7dd3fc", 8f),
            new Spec("BG_BrokenBusLine", "BG_BrokenBusLine", "", 8f, 3f, 8f, 3f, 0f, 0f, "BottomLeft", "PropPivot", "propLine", false, 1f, false, false, false, false, true, false, "", "#c084fc", 8f),
            new Spec("BG_DeadRack_Unlit", "BG_DeadRack_Unlit", "", 3f, 11f, 3f, 11f, 0f, 5.5f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#c084fc", 8f),
            new Spec("BG_DistantGuideFrame", "BG_DistantGuideFrame", "", 7.4f, 8.9f, 7.4f, 8.9f, 0f, 0f, "BottomLeft", "PropPivot", "propFrame", false, 1f, false, false, false, false, true, false, "", "#c084fc", 24f),
            new Spec("BG_LooseCable_Spark", "BG_LooseCable_Spark", "", 3f, 6f, 3f, 6f, 0f, 0f, "BottomLeft", "PropPivot", "propLine", false, 1f, false, false, false, false, true, false, "", "#c084fc", 8f),
            new Spec("BG_Cascade_Strip", "BG_Cascade_Strip", "", 3f, 12f, 3f, 12f, 0f, 0f, "BottomLeft", "PropPivot", "propBox", false, 1f, false, false, false, false, true, false, "", "#52ccff", 8f),
            new Spec("BG_CoolantPipe_Bend", "BG_CoolantPipe_Bend", "", 6f, 6f, 6f, 6f, 2.5f, 2.5f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#52ccff", 8f),
            new Spec("BG_CoolantTank_Column", "BG_CoolantTank_Column", "", 3.7f, 16.6f, 3.7f, 16.6f, 0f, 8.3f, "BottomLeft", "PropPivot", "propTower", false, 1f, false, false, false, false, true, false, "", "#52ccff", 8f),
            new Spec("BG_FrostCrystal_Slab", "BG_FrostCrystal_Slab", "", 5.4f, 7.9f, 5.4f, 7.9f, 0.5f, 3.8f, "BottomLeft", "PropPivot", "propBox", false, 1f, false, false, false, false, true, false, "", "#52ccff", 8f)
        };
    }
}
#endif