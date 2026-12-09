#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// EDITOR ONLY. Menu: Elemento > Build Level From Table
//
// WHAT IT DOES
//   You paste a level table (from Gemini, as a markdown table, CSV or tab-separated text).
//   1. CHECK reads the table and lists what it WILL do. Nothing in the scene changes.
//   2. BUILD asks once more, then places the prefabs, sets sizes and Inspector values, and leaves the scene
//      UNSAVED so you can look at it and press Ctrl+Z (one undo removes the whole build).
//
// WHAT IT NEVER DOES
//   It never edits a prefab or material asset, never saves, never commits, never touches Build Settings.
//   It refuses to build inside the LEVEL_TEMPLATE scene.
//
// TABLE COLUMNS (names are not case sensitive; extra columns such as Notes are ignored)
//   Step      a label, e.g. 1.4         (used in the object name)
//   Prefab    exact prefab name, e.g. Ground_20x1. Type Interactables/DashWall to pick one of two same-named prefabs.
//             Write @existing to move an object that is ALREADY in the scene (StartPortal, End_Portal, LevelCore...).
//   Name      optional, e.g. Start Deck
//   Parent    container, e.g. Environment (created if missing). Empty = Environment. Use A/B for a sub-group.
//   Pos       (x, y, z) pivot position. z may be left out.  Several positions "(1,2,0) (5,2,0)" = several copies.
//             (Or separate X, Y, Z columns.)
//   Rot       (x, y, z) degrees, optional
//   Size      (x, y, z) for a NeonBlock. Optional. Only used on NeonBlock prefabs (ignored, with a warning, on others).
//             - checkbox "Size is in WORLD UNITS" OFF: BOXES, whole numbers.
//             - checkbox ON: world units. The builder divides by the prefab's CellSize. A value that does not fit
//               but is a multiple of 0.25 (0.25, 0.5, 0.75...) switches that block to CellSize 0.25.
//   Material  name of an existing material, put on the NeonBlock's visual. Optional.
//   Set       Field=value; Field=value   (Inspector values on the object, e.g. Travel=(10,0,0); Speed=4.5)
//             Component.Field=value picks a component. Scale=(1,1,1) sets the scale. Objects are not supported.
//             CellSize=0.25 on a NeonBlock row forces that cell size (Size is then divided by it).
//   Count, DX, DY   optional: repeat an object Count times, moving DX, DY each time.
public class ElementoLevelTableBuilder : EditorWindow
{
    private const string TemplatePath = "Assets/Scenes/Templates/LEVEL_TEMPLATE.unity";
    private const string DefaultParent = "Environment";
    private const string PrefKey = "Elemento.LevelTable.LastFolder";
    private const string UnitsKey = "Elemento.LevelTable.SizeInUnits";
    private const float FineCell = 0.25f;

    // ---------- data ----------

    private class Msg
    {
        public int Level; // 0 info, 1 warning, 2 error
        public string Text;
    }

    private class Item
    {
        public int Line;
        public string Label;
        public string Prefab;
        public string Parent;
        public string Material;
        public string Set;
        public Vector3 Pos;
        public Vector3 Rot;
        public bool HasSize;
        public Vector3 SizeV;       // as written in the table (-1 = not given on that axis)
        public Vector3 Cells;       // final number of boxes per axis (-1 = keep the prefab's), filled by Check
        public float CellOverride;  // 0 = keep the prefab's CellSize, otherwise set it on the block
        public bool Existing;
        public string AssetPath;
        public GameObject Asset;
    }

    private string _text = "";
    private Vector2 _tableScroll;
    private Vector2 _reportScroll;
    private List<Msg> _report = new List<Msg>();
    private List<Item> _items = new List<Item>();
    private int _checkedHash;
    private string _checkedScene = "";
    private bool _checkOk;
    private int _toCreate, _toReplace, _toMove, _newContainers;
    private bool _linkSpawn = true;
    private bool _movePlayer = true;
    private bool _sizeInUnits;

    private Dictionary<string, List<string>> _index;
    private List<string> _unused;

    [MenuItem("Elemento/Build Level From Table")]
    private static void Open()
    {
        ElementoLevelTableBuilder w = GetWindow<ElementoLevelTableBuilder>("Level Table");
        w.minSize = new Vector2(520f, 520f);
    }

    private void OnEnable()
    {
        _sizeInUnits = EditorPrefs.GetBool(UnitsKey, false);
    }

    // ---------- window ----------

    private void OnGUI()
    {
        Scene scene = SceneManager.GetActiveScene();
        bool inTemplate = scene.path.Replace('\\', '/').Contains("/Templates/");

        EditorGUILayout.HelpBox(
            "Scene: " + (string.IsNullOrEmpty(scene.name) ? "(none)" : scene.name) +
            "\n1) Make a scene from the template. 2) Paste the table. 3) Check. 4) Build. 5) Look, then save (Ctrl+S).",
            inTemplate ? MessageType.Error : MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("New scene from template...")) NewSceneFromTemplate();
            if (GUILayout.Button("Load table from file...")) LoadFile();
            if (GUILayout.Button("Copy prefab list for Gemini")) CopyPrefabList();
        }

        EditorGUILayout.LabelField("Table (paste it here)", EditorStyles.boldLabel);
        _tableScroll = EditorGUILayout.BeginScrollView(_tableScroll, GUILayout.Height(190f));
        _text = EditorGUILayout.TextArea(_text, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();

        using (new EditorGUILayout.HorizontalScope())
        {
            _linkSpawn = EditorGUILayout.ToggleLeft("Link RespawnManager spawn point if empty", _linkSpawn);
            _movePlayer = EditorGUILayout.ToggleLeft("Move Player to StartPortal/SpawnPoint", _movePlayer);
        }

        EditorGUI.BeginChangeCheck();
        _sizeInUnits = EditorGUILayout.ToggleLeft(
            "Size column is in WORLD UNITS (0.25 steps allowed). Off = Size is a number of boxes (whole numbers).", _sizeInUnits);
        if (EditorGUI.EndChangeCheck())
        {
            EditorPrefs.SetBool(UnitsKey, _sizeInUnits);
            _checkOk = false;   // the table must be checked again with the new meaning
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("1. Check table (changes nothing)", GUILayout.Height(28f))) Check();

            bool fresh = _checkOk && _checkedHash == _text.GetHashCode() && _checkedScene == scene.path && !inTemplate;
            using (new EditorGUI.DisabledScope(!fresh))
            {
                if (GUILayout.Button("2. Build in this scene", GUILayout.Height(28f))) Build();
            }
        }

        EditorGUILayout.LabelField("Report", EditorStyles.boldLabel);
        _reportScroll = EditorGUILayout.BeginScrollView(_reportScroll);
        StringBuilder info = new StringBuilder();
        int shown = 0;
        foreach (Msg m in _report)
        {
            if (m.Level == 0) { info.AppendLine(m.Text); continue; }
            if (shown++ > 60) continue;
            EditorGUILayout.HelpBox(m.Text, m.Level == 2 ? MessageType.Error : MessageType.Warning);
        }
        if (shown > 61) EditorGUILayout.HelpBox((shown - 61) + " more messages not shown.", MessageType.None);
        if (info.Length > 0)
        {
            string s = info.ToString();
            EditorGUILayout.SelectableLabel(s, EditorStyles.textArea,
                GUILayout.Height(Mathf.Max(40f, 15f * (s.Split('\n').Length + 1))));
        }
        EditorGUILayout.EndScrollView();
    }

    // ---------- helpers for the buttons ----------

    private void NewSceneFromTemplate()
    {
        if (!File.Exists(TemplatePath))
        {
            EditorUtility.DisplayDialog("Template not found", TemplatePath + " does not exist.", "OK");
            return;
        }

        string start = EditorPrefs.GetString(PrefKey, "Assets/Scenes/Levels");
        string path = EditorUtility.SaveFilePanelInProject("New level scene (copy of LEVEL_TEMPLATE)", "W2_L01", "unity",
            "This copies LEVEL_TEMPLATE.unity to the name you choose and opens it. The template is not changed.", start);
        if (string.IsNullOrEmpty(path)) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        EditorPrefs.SetString(PrefKey, Path.GetDirectoryName(path).Replace('\\', '/'));
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

        if (!AssetDatabase.CopyAsset(TemplatePath, path))
        {
            EditorUtility.DisplayDialog("Copy failed", "Could not copy the template to " + path, "OK");
            return;
        }
        AssetDatabase.Refresh();
        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        _checkOk = false;
        Repaint();
    }

    private void LoadFile()
    {
        string path = EditorUtility.OpenFilePanel("Level table (.md, .csv, .txt)", "", "");
        if (string.IsNullOrEmpty(path)) return;
        _text = File.ReadAllText(path);
        _checkOk = false;
        GUI.FocusControl(null);
    }

    // Puts every level prefab name, folder and Inspector field name on the clipboard, so Gemini uses real names.
    private void CopyPrefabList()
    {
        EnsureIndex();
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("PREFAB LIST (from the project, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ")");
        sb.AppendLine("Format: Prefab | folder | Component: field=default value [enum options]. Any of these may go in the Set column; keep values sensible (stay near the defaults unless the design needs it).");
        sb.AppendLine();

        List<string> paths = _index.Values.SelectMany(v => v).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(p => p.IndexOf("/Level/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        p.IndexOf("/Managers/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        p.IndexOf("/UI/ControlPrompt", StringComparison.OrdinalIgnoreCase) >= 0)
            .Where(p => p.IndexOf("/VFX/", StringComparison.OrdinalIgnoreCase) < 0)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();

        foreach (string p in paths)
        {
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go == null) continue;
            string name = Path.GetFileNameWithoutExtension(p);
            string folder = Path.GetDirectoryName(p).Replace('\\', '/').Replace("Assets/", "");
            StringBuilder fields = new StringBuilder();
            foreach (Component c in go.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                Type t = c.GetType();
                if (t.Namespace != null && t.Namespace.StartsWith("UnityEngine", StringComparison.Ordinal)) continue;
                List<string> names = new List<string>();
                SerializedObject so = new SerializedObject(c);
                SerializedProperty it = so.GetIterator();
                bool enter = true;
                while (it.NextVisible(enter))
                {
                    enter = false;
                    if (it.name == "m_Script" || it.propertyType == SerializedPropertyType.ObjectReference) continue;
                    names.Add(it.name + ValueText(it));
                }
                if (names.Count > 0) fields.Append(" " + t.Name + ": " + string.Join(", ", names) + ".");
            }
            sb.AppendLine(name + " | " + folder + " |" + fields);
        }

        GUIUtility.systemCopyBuffer = sb.ToString();
        EditorUtility.DisplayDialog("Copied", paths.Count + " prefabs copied to the clipboard. Paste them into Gemini.", "OK");
    }


    // " = default" text for the prefab list, so Gemini sees sensible starting values and the enum options
    private static string ValueText(SerializedProperty p)
    {
        switch (p.propertyType)
        {
            case SerializedPropertyType.Integer: return "=" + p.intValue;
            case SerializedPropertyType.Float: return "=" + p.floatValue.ToString("0.###", CultureInfo.InvariantCulture);
            case SerializedPropertyType.Boolean: return "=" + (p.boolValue ? "true" : "false");
            case SerializedPropertyType.String: return "=\"" + p.stringValue + "\"";
            case SerializedPropertyType.Enum:
                return p.enumValueIndex >= 0 && p.enumValueIndex < p.enumNames.Length
                    ? "=" + p.enumNames[p.enumValueIndex] + " [" + string.Join("/", p.enumNames) + "]" : "";
            case SerializedPropertyType.Vector3:
                Vector3 v = p.vector3Value;
                return "=(" + v.x.ToString("0.##", CultureInfo.InvariantCulture) + "," + v.y.ToString("0.##", CultureInfo.InvariantCulture) + "," + v.z.ToString("0.##", CultureInfo.InvariantCulture) + ")";
            case SerializedPropertyType.Vector2:
                Vector2 w = p.vector2Value;
                return "=(" + w.x.ToString("0.##", CultureInfo.InvariantCulture) + "," + w.y.ToString("0.##", CultureInfo.InvariantCulture) + ")";
            default: return "";
        }
    }

    // ---------- prefab index ----------

    private static string Norm(string s)
    {
        return Regex.Replace(s ?? "", "[^A-Za-z0-9]", "").ToLowerInvariant();
    }

    private void EnsureIndex()
    {
        _index = new Dictionary<string, List<string>>();
        _unused = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (p.Contains("/New Folder/") || p.Contains("/ThirdParty/") || p.Contains("/KCC/")) continue;
            if (p.IndexOf("/Unused/", StringComparison.OrdinalIgnoreCase) >= 0) { _unused.Add(p); continue; }
            string key = Norm(Path.GetFileNameWithoutExtension(p));
            if (!_index.TryGetValue(key, out List<string> list)) { list = new List<string>(); _index[key] = list; }
            list.Add(p);
        }
    }

    private string ResolvePrefab(string cell, out string error)
    {
        error = null;
        string name = cell.Replace('\\', '/');
        string folderHint = null;
        int slash = name.LastIndexOf('/');
        if (slash >= 0) { folderHint = name; name = name.Substring(slash + 1); }
        if (name.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 7);

        if (!_index.TryGetValue(Norm(name), out List<string> found))
        {
            string hint = _unused.Any(u => Norm(Path.GetFileNameWithoutExtension(u)) == Norm(name))
                ? " It exists only in an Unused folder: move it in Unity first."
                : " Check the spelling against the prefab list.";
            error = "Prefab not found: \"" + cell + "\"." + hint;
            return null;
        }

        List<string> c = found.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (folderHint != null)
        {
            string tail = "/" + folderHint + ".prefab";
            if (folderHint.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) tail = "/" + folderHint;
            c = c.Where(p => p.EndsWith(tail, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        if (c.Count > 1)
        {
            List<string> exact = c.Where(p => string.Equals(Path.GetFileNameWithoutExtension(p), name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (exact.Count >= 1) c = exact;
        }
        if (c.Count == 1) return c[0];
        if (c.Count == 0) { error = "No prefab matches \"" + cell + "\"."; return null; }
        error = "More than one prefab is called \"" + name + "\": " + string.Join("  |  ", c) +
                ". Write the last folder in front, e.g. Interactables/" + name + ".";
        return null;
    }

    // ---------- table reading ----------

    private static List<string> SplitCsv(string line)
    {
        List<string> cells = new List<string>();
        StringBuilder cur = new StringBuilder();
        int depth = 0;
        bool quote = false;
        foreach (char ch in line)
        {
            if (ch == '"') { quote = !quote; continue; }
            if (!quote)
            {
                if (ch == '(' || ch == '[') depth++;
                else if (ch == ')' || ch == ']') depth = Mathf.Max(0, depth - 1);
                else if (ch == ',' && depth == 0) { cells.Add(cur.ToString().Trim()); cur.Length = 0; continue; }
            }
            cur.Append(ch);
        }
        cells.Add(cur.ToString().Trim());
        return cells;
    }

    private static List<string> SplitCells(string line)
    {
        string t = line.Trim();
        if (t.Length == 0) return null;
        if (t.Count(ch => ch == '|') >= 2)
        {
            if (t.StartsWith("|", StringComparison.Ordinal)) t = t.Substring(1);
            if (t.EndsWith("|", StringComparison.Ordinal)) t = t.Substring(0, t.Length - 1);
            return t.Split('|').Select(x => x.Trim()).ToList();
        }
        if (t.Contains("\t")) return t.Split('\t').Select(x => x.Trim()).ToList();
        if (t.Contains(",")) return SplitCsv(t);
        return null;
    }

    private static string Clean(string s)
    {
        return (s ?? "").Replace("**", "").Replace("`", "").Trim();
    }

    private static string ColumnKey(string header)
    {
        string n = Regex.Replace(header ?? "", "[^A-Za-z]", "").ToLowerInvariant();
        switch (n)
        {
            case "step": case "id": case "no": return "step";
            case "name": case "label": return "name";
            case "parent": case "container": return "parent";
            case "x": case "y": case "z": return n;
            case "rotx": case "roty": case "rotz": return n;
            case "sizex": case "sizey": case "sizez": return n;
            case "set": case "settings": case "values": return "set";
            case "count": case "dx": case "dy": return n;
            case "mat": return "material";
        }
        if (n.StartsWith("prefab", StringComparison.Ordinal)) return "prefab";
        if (n.StartsWith("pos", StringComparison.Ordinal)) return "pos";
        if (n.StartsWith("rot", StringComparison.Ordinal)) return "rot";
        if (n.StartsWith("size", StringComparison.Ordinal)) return "size";
        if (n.StartsWith("material", StringComparison.Ordinal)) return "material";
        return null;
    }

    private static List<float> Numbers(string s)
    {
        List<float> r = new List<float>();
        foreach (Match m in Regex.Matches(s ?? "", @"-?\d+(?:\.\d+)?"))
            r.Add(float.Parse(m.Value, CultureInfo.InvariantCulture));
        return r;
    }

    private static bool Whole(float v)
    {
        return Mathf.Abs(v - Mathf.Round(v)) < 0.0001f;
    }

    private void ReadTable(List<Msg> report, List<Item> items)
    {
        Dictionary<string, int> col = null;
        string[] lines = _text.Replace("\r", "").Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            int lineNo = i + 1;
            List<string> raw = SplitCells(lines[i]);
            if (raw == null) continue;
            List<string> cells = raw.Select(Clean).ToList();
            if (cells.All(c => Regex.IsMatch(c, @"^:?-{2,}:?$") || c.Length == 0)) continue; // |---|---|

            // a header line?
            Dictionary<string, int> map = new Dictionary<string, int>();
            for (int k = 0; k < cells.Count; k++)
            {
                string key = ColumnKey(cells[k]);
                if (key != null && !map.ContainsKey(key)) map[key] = k;
            }
            if (map.ContainsKey("prefab") && (map.ContainsKey("pos") || map.ContainsKey("x")) &&
                cells.Count(c => Regex.IsMatch(c, @"\d")) == 0)
            {
                col = map;
                continue;
            }
            if (col == null) continue; // text before any header

            Func<string, string> get = key =>
                col.TryGetValue(key, out int idx) && idx < cells.Count ? cells[idx] : "";

            string prefabCell = get("prefab");
            if (prefabCell.Length == 0 || prefabCell == "-" || prefabCell == "—") continue;

            // number columns must hold numbers only, so prose can never be read as a position or size
            string badCol = null;
            foreach (string k in new[] { "pos", "x", "y", "z", "rot", "rotx", "roty", "rotz", "size", "sizex", "sizey", "sizez", "count", "dx", "dy" })
                if (col.ContainsKey(k) && !Regex.IsMatch(get(k), @"^[\s\(\)\[\],;\-\d\.uU]*$")) { badCol = k; break; }
            if (badCol != null)
            {
                report.Add(new Msg { Level = 2, Text = "Line " + lineNo + " (" + prefabCell + "): the " + badCol + " column has text (\"" + get(badCol) + "\"). Numbers only, like (12, 3, 0). Put words in Notes." });
                continue;
            }

            string label = get("name");
            Match paren = Regex.Match(prefabCell, @"^(.*?)\s*\((.*)\)\s*$");
            if (paren.Success && paren.Groups[1].Value.Length > 0)
            {
                prefabCell = paren.Groups[1].Value.Trim();
                if (label.Length == 0) label = paren.Groups[2].Value.Trim();
            }

            // positions
            List<Vector3> positions = new List<Vector3>();
            if (col.ContainsKey("pos"))
            {
                List<float> n = Numbers(get("pos"));
                if (n.Count == 2) positions.Add(new Vector3(n[0], n[1], 0f));
                else if (n.Count >= 3 && n.Count % 3 == 0)
                    for (int k = 0; k < n.Count; k += 3) positions.Add(new Vector3(n[k], n[k + 1], n[k + 2]));
            }
            else if (col.ContainsKey("x") && col.ContainsKey("y"))
            {
                List<float> x = Numbers(get("x")), y = Numbers(get("y")), z = Numbers(get("z"));
                if (x.Count == 1 && y.Count == 1) positions.Add(new Vector3(x[0], y[0], z.Count > 0 ? z[0] : 0f));
            }
            if (positions.Count == 0)
            {
                report.Add(new Msg { Level = 2, Text = "Line " + lineNo + " (" + prefabCell + "): position missing or not readable. Use Pos like (12, 3, 0)." });
                continue;
            }

            Vector3 rot = Vector3.zero;
            if (col.ContainsKey("rot"))
            {
                List<float> n = Numbers(get("rot"));
                if (n.Count == 1) rot = new Vector3(0f, n[0], 0f);
                else if (n.Count >= 3) rot = new Vector3(n[0], n[1], n[2]);
            }
            else
            {
                List<float> rx = Numbers(get("rotx")), ry = Numbers(get("roty")), rz = Numbers(get("rotz"));
                rot = new Vector3(rx.Count > 0 ? rx[0] : 0f, ry.Count > 0 ? ry[0] : 0f, rz.Count > 0 ? rz[0] : 0f);
            }

            // Size is only read here. Whether it is valid depends on the prefab, so Check() decides that.
            bool hasSize = false;
            Vector3 sizeV = new Vector3(-1f, -1f, -1f);
            if (col.ContainsKey("size"))
            {
                List<float> n = Numbers(get("size"));
                if (n.Count >= 1) { hasSize = true; sizeV.x = n[0]; }
                if (n.Count >= 2) sizeV.y = n[1];
                if (n.Count >= 3) sizeV.z = n[2];
            }
            else
            {
                List<float> sx = Numbers(get("sizex")), sy = Numbers(get("sizey")), sz = Numbers(get("sizez"));
                if (sx.Count > 0 || sy.Count > 0 || sz.Count > 0)
                {
                    hasSize = true;
                    if (sx.Count > 0) sizeV.x = sx[0];
                    if (sy.Count > 0) sizeV.y = sy[0];
                    if (sz.Count > 0) sizeV.z = sz[0];
                }
            }

            int count = 1;
            List<float> cn = Numbers(get("count"));
            if (cn.Count > 0) count = Mathf.Clamp(Mathf.RoundToInt(cn[0]), 1, 200);
            List<float> ddx = Numbers(get("dx")), ddy = Numbers(get("dy"));
            Vector3 step = new Vector3(ddx.Count > 0 ? ddx[0] : 0f, ddy.Count > 0 ? ddy[0] : 0f, 0f);

            string stepName = get("step");
            bool existing = prefabCell.StartsWith("@", StringComparison.Ordinal);
            string baseName = existing ? (label.Length > 0 ? label : "") : (label.Length > 0 ? label : prefabCell);
            if (existing && baseName.Length == 0)
            {
                report.Add(new Msg { Level = 2, Text = "Line " + lineNo + ": @existing needs the object's name in the Name column." });
                continue;
            }
            int total = positions.Count * count;
            int serial = 0;

            foreach (Vector3 basePos in positions)
            {
                for (int c = 0; c < count; c++)
                {
                    serial++;
                    string finalName = existing ? baseName
                        : ((stepName.Length > 0 ? stepName + " " : "") + baseName + (total > 1 ? " #" + serial : ""));
                    items.Add(new Item
                    {
                        Line = lineNo,
                        Label = finalName,
                        Prefab = prefabCell,
                        Parent = get("parent").Length > 0 ? get("parent") : DefaultParent,
                        Material = get("material"),
                        Set = get("set"),
                        Pos = basePos + step * c,
                        Rot = rot,
                        HasSize = hasSize,
                        SizeV = sizeV,
                        Cells = new Vector3(-1f, -1f, -1f),
                        CellOverride = 0f,
                        Existing = existing
                    });
                }
            }
        }
    }

    // ---------- Size -> number of boxes ----------

    // True when every given axis is a whole number of cells. "cells" gets -1 for axes that were not given.
    private static bool TryCells(Vector3 size, float cell, bool inUnits, out Vector3 cells)
    {
        cells = new Vector3(-1f, -1f, -1f);
        for (int a = 0; a < 3; a++)
        {
            float v = size[a];
            if (v < 0f) continue;                       // not given: keep the prefab's value
            float q = inUnits ? v / cell : v;
            if (!Whole(q) || Mathf.RoundToInt(q) < 1) return false;
            cells[a] = Mathf.RoundToInt(q);
        }
        return true;
    }

    // Works out the final boxes (and a CellSize override if needed) for one NeonBlock row.
    private void ResolveSize(Item it, NeonBlock nb, string who, List<Msg> report)
    {
        // a CellSize written in Set always wins
        float setCell = 0f;
        Match m = Regex.Match(it.Set ?? "", @"\bCellSize\s*=\s*(-?\d+(?:\.\d+)?)", RegexOptions.IgnoreCase);
        if (m.Success) setCell = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        if (m.Success && setCell <= 0f)
        {
            report.Add(new Msg { Level = 2, Text = who + ": CellSize must be above 0." });
            return;
        }

        float cell = setCell > 0f ? setCell : nb.CellSize;

        if (!_sizeInUnits)
        {
            if (TryCells(it.SizeV, 1f, false, out Vector3 boxes))
            {
                it.Cells = boxes;
            }
            else
            {
                report.Add(new Msg
                {
                    Level = 2,
                    Text = who + ": Size must be whole numbers of boxes (got " + Fmt(it.SizeV) +
                           "). If the table is in world units, tick \"Size column is in WORLD UNITS\" in this window."
                });
            }
            return;
        }

        // world units: divide by the cell size of this block
        if (TryCells(it.SizeV, cell, true, out Vector3 c1))
        {
            it.Cells = c1;
            return;
        }

        // not a whole number of boxes: try the fine cell (0.25), unless the table forced a CellSize
        if (setCell <= 0f && TryCells(it.SizeV, FineCell, true, out Vector3 c2))
        {
            it.Cells = c2;
            it.CellOverride = FineCell;
            report.Add(new Msg
            {
                Level = 1,
                Text = who + ": Size " + Fmt(it.SizeV) + " does not fit CellSize " + cell.ToString("0.##", CultureInfo.InvariantCulture) +
                       ". This block gets CellSize 0.25 (its material grid lines will be finer than the neighbours)."
            });
            return;
        }

        report.Add(new Msg
        {
            Level = 2,
            Text = who + ": Size " + Fmt(it.SizeV) + " is not a multiple of " +
                   (setCell > 0f ? "the CellSize you set (" + setCell.ToString("0.##", CultureInfo.InvariantCulture) + ")" : "0.25") + "."
        });
    }

    // ---------- Inspector values ----------

    private static List<string> SplitPairs(string set)
    {
        List<string> parts = new List<string>();
        StringBuilder cur = new StringBuilder();
        int depth = 0;
        foreach (char ch in set ?? "")
        {
            if (ch == '(') depth++;
            else if (ch == ')') depth = Mathf.Max(0, depth - 1);
            if (ch == ';' && depth == 0) { parts.Add(cur.ToString().Trim()); cur.Length = 0; continue; }
            cur.Append(ch);
        }
        if (cur.Length > 0) parts.Add(cur.ToString().Trim());
        return parts.Where(p => p.Length > 0).ToList();
    }

    private static SerializedProperty FindProp(SerializedObject so, string field)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p != null) return p;
        SerializedProperty it = so.GetIterator();
        bool enter = true;
        while (it.NextVisible(enter))
        {
            enter = false;
            if (string.Equals(it.name, field, StringComparison.OrdinalIgnoreCase)) return so.FindProperty(it.name);
        }
        return null;
    }

    private static bool WriteProp(SerializedProperty p, string v, out string err)
    {
        err = null;
        v = v.Trim().Trim('"');
        List<float> n = Numbers(v);
        switch (p.propertyType)
        {
            case SerializedPropertyType.Integer:
                if (n.Count < 1) { err = "needs a number"; return false; }
                p.intValue = Mathf.RoundToInt(n[0]); return true;
            case SerializedPropertyType.Float:
                if (n.Count < 1) { err = "needs a number"; return false; }
                p.floatValue = n[0]; return true;
            case SerializedPropertyType.Boolean:
                string b = v.ToLowerInvariant();
                if (b == "true" || b == "1" || b == "yes" || b == "on") { p.boolValue = true; return true; }
                if (b == "false" || b == "0" || b == "no" || b == "off") { p.boolValue = false; return true; }
                err = "needs true or false"; return false;
            case SerializedPropertyType.String:
                p.stringValue = v; return true;
            case SerializedPropertyType.Enum:
                int idx = Array.FindIndex(p.enumNames, e => string.Equals(e, v, StringComparison.OrdinalIgnoreCase));
                if (idx < 0 && n.Count == 1 && n[0] >= 0 && n[0] < p.enumNames.Length) idx = (int)n[0];
                if (idx < 0) { err = "options are: " + string.Join(", ", p.enumNames); return false; }
                p.enumValueIndex = idx; return true;
            case SerializedPropertyType.Vector3:
                if (n.Count != 3) { err = "needs 3 numbers like (1,0,0)"; return false; }
                p.vector3Value = new Vector3(n[0], n[1], n[2]); return true;
            case SerializedPropertyType.Vector2:
                if (n.Count != 2) { err = "needs 2 numbers like (1,0)"; return false; }
                p.vector2Value = new Vector2(n[0], n[1]); return true;
            case SerializedPropertyType.Vector3Int:
                if (n.Count != 3) { err = "needs 3 whole numbers"; return false; }
                p.vector3IntValue = new Vector3Int(Mathf.RoundToInt(n[0]), Mathf.RoundToInt(n[1]), Mathf.RoundToInt(n[2])); return true;
            default:
                err = "type " + p.propertyType + " cannot be set from a table"; return false;
        }
    }

    // apply = false: only test that every field exists and every value can be read (nothing is written).
    private static void ApplySet(GameObject target, string set, bool apply, string who, List<Msg> report)
    {
        foreach (string pair in SplitPairs(set))
        {
            int eq = pair.IndexOf('=');
            if (eq <= 0) { report.Add(new Msg { Level = 1, Text = who + ": \"" + pair + "\" is not Field=value." }); continue; }
            string key = pair.Substring(0, eq).Trim();
            string val = pair.Substring(eq + 1).Trim();

            if (string.Equals(key, "Scale", StringComparison.OrdinalIgnoreCase))
            {
                List<float> n = Numbers(val);
                if (n.Count != 3) { report.Add(new Msg { Level = 1, Text = who + ": Scale needs 3 numbers." }); continue; }
                if (apply) { Undo.RecordObject(target.transform, "Scale"); target.transform.localScale = new Vector3(n[0], n[1], n[2]); }
                continue;
            }

            string compName = null, field = key;
            int dot = key.IndexOf('.');
            if (dot > 0) { compName = key.Substring(0, dot); field = key.Substring(dot + 1); }

            bool done = false;
            string lastErr = null;
            foreach (Component c in target.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform) continue;
                if (compName != null && !string.Equals(c.GetType().Name, compName, StringComparison.OrdinalIgnoreCase)) continue;
                SerializedObject so = new SerializedObject(c);
                SerializedProperty p = FindProp(so, field);
                if (p == null) continue;
                if (WriteProp(p, val, out string err))
                {
                    if (apply) so.ApplyModifiedProperties();
                    done = true;
                }
                else lastErr = err;
                break;
            }
            if (!done)
                report.Add(new Msg
                {
                    Level = 1,
                    Text = who + ": " + key + "=" + val + " was NOT set. " +
                           (lastErr != null ? "Value " + lastErr + "." : "No field with that name on this prefab (check the prefab list).")
                });
        }
    }

    // ---------- scene helpers ----------

    private static GameObject FindInScene(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.gameObject;
        return null;
    }

    private static Transform FindContainer(Scene scene, string path)
    {
        string[] parts = path.Split('/');
        GameObject root = null;
        foreach (GameObject r in scene.GetRootGameObjects()) if (r.name == parts[0]) { root = r; break; }
        if (root == null) return null;
        Transform t = root.transform;
        for (int i = 1; i < parts.Length; i++)
        {
            t = t.Find(parts[i]);
            if (t == null) return null;
        }
        return t;
    }

    private static Transform GetOrCreateContainer(Scene scene, string path)
    {
        string[] parts = path.Split('/');
        Transform t = FindContainer(scene, parts[0]);
        if (t == null)
        {
            GameObject g = new GameObject(parts[0]);
            SceneManager.MoveGameObjectToScene(g, scene);
            Undo.RegisterCreatedObjectUndo(g, "Create container");
            t = g.transform;
        }
        for (int i = 1; i < parts.Length; i++)
        {
            Transform child = t.Find(parts[i]);
            if (child == null)
            {
                GameObject g = new GameObject(parts[i]);
                Undo.RegisterCreatedObjectUndo(g, "Create group");
                g.transform.SetParent(t, false);
                child = g.transform;
            }
            t = child;
        }
        return t;
    }

    private static Material FindMaterial(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Material " + name))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (string.Equals(Path.GetFileNameWithoutExtension(p), name, StringComparison.OrdinalIgnoreCase))
                return AssetDatabase.LoadAssetAtPath<Material>(p);
        }
        return null;
    }

    // ---------- CHECK (changes nothing) ----------

    private void Check()
    {
        _report = new List<Msg>();
        _items = new List<Item>();
        _checkOk = false;
        _toCreate = _toReplace = _toMove = _newContainers = 0;

        Scene scene = SceneManager.GetActiveScene();
        _checkedScene = scene.path;
        _checkedHash = _text.GetHashCode();

        if (scene.path.Replace('\\', '/').Contains("/Templates/"))
            _report.Add(new Msg { Level = 2, Text = "The open scene is in Templates. Use \"New scene from template...\" first, so the template is never changed." });
        if (!scene.isLoaded || string.IsNullOrEmpty(scene.path))
            _report.Add(new Msg { Level = 1, Text = "The open scene has never been saved. Building works, but save it with a name soon." });

        EnsureIndex();
        ReadTable(_report, _items);

        if (_items.Count == 0 && !_report.Any(m => m.Level == 2))
            _report.Add(new Msg { Level = 2, Text = "No rows found. The table needs a header line with at least Prefab and Pos columns." });

        Dictionary<string, GameObject> assets = new Dictionary<string, GameObject>();
        HashSet<string> seenNames = new HashSet<string>();
        HashSet<string> newContainers = new HashSet<string>();
        List<int> noteNumbers = new List<int>();
        List<string> diamondIds = new List<string>();
        Dictionary<string, int> perParent = new Dictionary<string, int>();
        StringBuilder detail = new StringBuilder();
        HashSet<string> sizeMessages = new HashSet<string>();   // the same size problem is only reported once per row

        foreach (Item it in _items)
        {
            string who = "Line " + it.Line + " " + it.Label;

            if (Mathf.Abs(it.Pos.z) > 0.001f)
                _report.Add(new Msg { Level = 1, Text = who + ": Z is " + it.Pos.z + ". Everything in the 2.5D plane should sit at Z = 0." });

            if (it.Existing)
            {
                string objName = it.Label;
                GameObject found = FindInScene(scene, objName);
                if (found == null)
                {
                    _report.Add(new Msg { Level = 2, Text = who + ": no object called \"" + objName + "\" in the open scene to move." });
                    continue;
                }
                it.Asset = null;
                ApplySet(found, it.Set, false, who, _report);
                _toMove++;
                detail.AppendLine("MOVE   " + objName + " -> " + Fmt(it.Pos));
                continue;
            }

            if (!assets.TryGetValue(it.Prefab, out GameObject asset))
            {
                string path = ResolvePrefab(it.Prefab, out string err);
                if (path == null) { _report.Add(new Msg { Level = 2, Text = who + ": " + err }); assets[it.Prefab] = null; continue; }
                asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                assets[it.Prefab] = asset;
                _report.Add(new Msg { Level = 0, Text = "Prefab \"" + it.Prefab + "\" = " + path });
            }
            if (asset == null) continue;
            it.Asset = asset;
            it.AssetPath = AssetDatabase.GetAssetPath(asset);

            string parentKey = it.Parent + "/" + it.Label;
            if (!seenNames.Add(parentKey))
                _report.Add(new Msg { Level = 2, Text = who + ": two rows would create \"" + it.Label + "\" in " + it.Parent + ". Give one a different Step or Name." });

            Transform existingParent = FindContainer(scene, it.Parent);
            if (existingParent == null) newContainers.Add(it.Parent.Split('/')[0]);
            if (existingParent != null && existingParent.Find(it.Label) != null) _toReplace++;
            _toCreate++;
            perParent[it.Parent] = perParent.TryGetValue(it.Parent, out int cnt) ? cnt + 1 : 1;

            NeonBlock assetBlock = asset.GetComponent<NeonBlock>();

            if (it.HasSize)
            {
                if (assetBlock == null)
                {
                    // not a NeonBlock: Size means nothing here, so it is only a warning (never an error)
                    _report.Add(new Msg { Level = 1, Text = who + ": Size given, but " + it.Prefab + " is not a NeonBlock. Size ignored." });
                }
                else
                {
                    // the same row repeated by Count / several positions is only reported once
                    List<Msg> sizeReport = new List<Msg>();
                    ResolveSize(it, assetBlock, who, sizeReport);
                    foreach (Msg sm in sizeReport)
                    {
                        string key = it.Line + "|" + sm.Level + "|" + Regex.Replace(sm.Text, @"^Line \d+ .*?: ", "");
                        if (sizeMessages.Add(key)) _report.Add(sm);
                    }
                }
            }

            if (it.Material.Length > 0)
            {
                if (assetBlock == null)
                    _report.Add(new Msg { Level = 1, Text = who + ": Material only works on NeonBlock prefabs. Ignored." });
                else if (FindMaterial(it.Material) == null)
                    _report.Add(new Msg { Level = 2, Text = who + ": material \"" + it.Material + "\" not found." });
            }

            ApplySet(asset, it.Set, false, who, _report);

            string pn = Path.GetFileNameWithoutExtension(it.AssetPath).ToLowerInvariant();
            if (pn.StartsWith("atom", StringComparison.Ordinal))
            {
                Match m = Regex.Match(it.Set ?? "", @"NoteNumber\s*=\s*(\d+)", RegexOptions.IgnoreCase);
                int note = m.Success ? int.Parse(m.Groups[1].Value) : 0;
                if (note < 1 || note > 30) _report.Add(new Msg { Level = 1, Text = who + ": Atom needs NoteNumber=1..30 (unique in the whole game)." });
                else if (noteNumbers.Contains(note)) _report.Add(new Msg { Level = 2, Text = who + ": NoteNumber " + note + " is used twice in this table." });
                else noteNumbers.Add(note);
            }
            if (pn.StartsWith("diamond", StringComparison.Ordinal))
            {
                Match m = Regex.Match(it.Set ?? "", @"\bId\s*=\s*(\d+)", RegexOptions.IgnoreCase);
                int id = m.Success ? int.Parse(m.Groups[1].Value) : 0;
                if (id > 3) _report.Add(new Msg { Level = 1, Text = who + ": the shop only counts Diamond Id 0 to 3." });
                if (diamondIds.Contains(id.ToString())) _report.Add(new Msg { Level = 2, Text = who + ": Diamond Id " + id + " is used twice in this table." });
                diamondIds.Add(id.ToString());
            }
        }

        _newContainers = newContainers.Count;

        bool errors = _report.Any(m => m.Level == 2);
        _report.Insert(0, new Msg
        {
            Level = 0,
            Text = "TABLE RESULT: " + _toCreate + " prefabs to place (" + _toReplace + " replace objects of the same name), " +
                   _toMove + " existing objects to move, " + _newContainers + " new containers (" + string.Join(", ", newContainers) + ")." +
                   "\nSize column read as: " + (_sizeInUnits ? "WORLD UNITS" : "BOXES (whole numbers)") + "." +
                   "\nPer parent: " + string.Join(", ", perParent.Select(kv => kv.Key + " " + kv.Value)) +
                   "\nNothing has been changed yet. Cross-level checks (Atom numbers used in other levels) are NOT done here."
        });
        if (errors) _report.Insert(1, new Msg { Level = 2, Text = "Fix the errors below, then Check again. Build stays locked until there are none." });
        if (detail.Length > 0) _report.Add(new Msg { Level = 0, Text = detail.ToString() });

        _checkOk = !errors && (_toCreate + _toMove) > 0;
        Repaint();
    }

    private static string Fmt(Vector3 v)
    {
        return "(" + v.x.ToString("0.##", CultureInfo.InvariantCulture) + ", " + v.y.ToString("0.##", CultureInfo.InvariantCulture) + ", " +
               v.z.ToString("0.##", CultureInfo.InvariantCulture) + ")";
    }

    // ---------- BUILD ----------

    private void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!EditorUtility.DisplayDialog("Build into \"" + scene.name + "\"?",
                "This will:\n\n- place " + _toCreate + " prefabs (" + _toReplace + " replace objects with the same name)\n- move " + _toMove +
                " existing objects\n- create " + _newContainers + " empty containers if missing" +
                (_linkSpawn ? "\n- link the respawn spawn point if it is empty" : "") +
                (_movePlayer ? "\n- move the Player to StartPortal/SpawnPoint" : "") +
                "\n\nIt does NOT save. One Ctrl+Z undoes the whole build.",
                "Build", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Build level from table");

        List<Msg> log = new List<Msg>();
        int placed = 0, moved = 0;

        try
        {
            for (int i = 0; i < _items.Count; i++)
            {
                Item it = _items[i];
                if (i % 10 == 0)
                    EditorUtility.DisplayProgressBar("Building level", it.Label, (float)i / _items.Count);

                string who = "Line " + it.Line + " " + it.Label;

                if (it.Existing)
                {
                    GameObject found = FindInScene(scene, it.Label);
                    if (found == null) { log.Add(new Msg { Level = 1, Text = who + ": object not found, skipped." }); continue; }
                    Undo.RecordObject(found.transform, "Move");
                    found.transform.position = it.Pos;
                    if (it.Rot != Vector3.zero) found.transform.rotation = Quaternion.Euler(it.Rot);
                    ApplySet(found, it.Set, true, who, log);
                    moved++;
                    continue;
                }

                Transform parent = GetOrCreateContainer(scene, it.Parent);
                Transform old = parent.Find(it.Label);
                if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(it.Asset, scene);
                Undo.RegisterCreatedObjectUndo(go, "Place " + it.Label);
                go.transform.SetParent(parent, true);
                go.name = it.Label;
                go.transform.SetPositionAndRotation(it.Pos, Quaternion.Euler(it.Rot));

                NeonBlock nb = go.GetComponent<NeonBlock>();
                if (nb != null)
                {
                    if (it.CellOverride > 0f) nb.CellSize = it.CellOverride;

                    if (it.HasSize)
                    {
                        Vector3Int s = nb.Size;
                        if (it.Cells.x >= 0f) s.x = Mathf.RoundToInt(it.Cells.x);
                        if (it.Cells.y >= 0f) s.y = Mathf.RoundToInt(it.Cells.y);
                        if (it.Cells.z >= 0f) s.z = Mathf.RoundToInt(it.Cells.z);
                        nb.Size = s;
                    }
                    if (it.Material.Length > 0)
                    {
                        Material mat = FindMaterial(it.Material);
                        Renderer r = nb.Visual != null ? nb.Visual.GetComponent<Renderer>() : null;
                        if (mat != null && r != null) r.sharedMaterial = mat;
                        else log.Add(new Msg { Level = 1, Text = who + ": material not applied (no visual renderer found)." });
                    }
                    nb.Apply();
                    EditorUtility.SetDirty(nb);
                }

                ApplySet(go, it.Set, true, who, log);
                placed++;
            }

            FinishTouches(scene, log);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);

        _report = log;
        _report.Insert(0, new Msg
        {
            Level = 0,
            Text = "BUILT: " + placed + " prefabs placed, " + moved + " objects moved. The scene is NOT saved. " +
                   "Look at it, run Elemento > Validate Current Level, then save with Ctrl+S."
        });
        _checkOk = false;
        Repaint();
    }

    private void FinishTouches(Scene scene, List<Msg> log)
    {
        GameObject portal = FindInScene(scene, "StartPortal");
        Transform spawn = portal != null ? portal.transform.Find("SpawnPoint") : null;
        if (spawn == null) { if (_linkSpawn || _movePlayer) log.Add(new Msg { Level = 1, Text = "No StartPortal/SpawnPoint in the scene: spawn point and Player left as they were." }); return; }

        if (_linkSpawn)
        {
            RespawnManager rm = UnityEngine.Object.FindFirstObjectByType<RespawnManager>();
            if (rm != null && rm.SpawnPoint == null)
            {
                SerializedObject so = new SerializedObject(rm);
                SerializedProperty p = so.FindProperty("SpawnPoint");
                if (p != null) { p.objectReferenceValue = spawn; so.ApplyModifiedProperties(); log.Add(new Msg { Level = 0, Text = "RespawnManager.SpawnPoint linked to StartPortal/SpawnPoint." }); }
            }
        }

        if (_movePlayer)
        {
            CC_ELEMENTO player = UnityEngine.Object.FindFirstObjectByType<CC_ELEMENTO>();
            if (player != null)
            {
                Undo.RecordObject(player.transform, "Move player");
                player.transform.position = spawn.position;
                log.Add(new Msg { Level = 0, Text = "Player moved to StartPortal/SpawnPoint " + Fmt(spawn.position) + "." });
            }
        }
    }
}
#endif