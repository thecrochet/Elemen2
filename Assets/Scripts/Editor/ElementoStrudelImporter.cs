#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Elemento.Audio;
using UnityEditor;
using UnityEngine;

namespace Elemento.Editor
{
    /// <summary>
    /// Unity Editor importer that converts Strudel (.js) code sketches directly into MusicTrackAsset ScriptableObjects.
    /// Supports single-track paste, single .js file import, and full-folder batch import with dry-run preview & confirmation.
    /// Menu: Elemento > Audio > Import Strudel Track
    ///
    /// The window remembers its Output Folder, the "Assign" checkbox and the last batch folder (per computer).
    /// A track name that already exists in ANOTHER folder is never duplicated silently: you choose (overwrite that one, or cancel).
    /// </summary>
    public class ElementoStrudelImporter : EditorWindow
    {
        private const string DefaultOutputFolder = "Assets/Audio/MusicTracks";
        private const string PrefOutput = "Elemento.Strudel.OutputFolder";
        private const string PrefAssign = "Elemento.Strudel.AssignToEngine";
        private const string PrefBatch = "Elemento.Strudel.LastBatchFolder";
        private const string PrefJsFolder = "Elemento.Strudel.LastJsFolder";

        private string _strudelCode = "";
        private string _trackName = "W1_Stage1_Cold_Filament";
        private string _outputFolder = DefaultOutputFolder;
        private bool _assignToSceneEngine = false;
        private string _lastBatchFolder = "";

        private Vector2 _codeScroll;
        private Vector2 _reportScroll;
        private string _previewReport = "Paste Strudel code or load a .js file, then click '1. Preview / Parse' (changes nothing).";
        private MusicTrackAsset _previewAsset;
        private bool _previewHasErrors;

        [MenuItem("Elemento/Audio/Import Strudel Track")]
        public static void ShowWindow()
        {
            var win = GetWindow<ElementoStrudelImporter>("Strudel Importer");
            win.minSize = new Vector2(540f, 560f);
            win.Show();
        }

        // remembered settings (per computer)
        private void OnEnable()
        {
            _outputFolder = EditorPrefs.GetString(PrefOutput, DefaultOutputFolder);
            _assignToSceneEngine = EditorPrefs.GetBool(PrefAssign, false);
            _lastBatchFolder = EditorPrefs.GetString(PrefBatch, "");
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Elemento — Strudel to Unity Music Importer", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Draft tracks fast in strudel.cc, then paste code here or batch-import a folder of .js files.\n" +
                "Nothing is written to Assets/ until you review the preview and confirm.",
                MessageType.Info);

            EditorGUILayout.Space(4);

            // Output folder (with Browse) & Track Name
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            _outputFolder = EditorGUILayout.TextField("Output Folder", _outputFolder);
            if (EditorGUI.EndChangeCheck()) EditorPrefs.SetString(PrefOutput, _outputFolder);
            if (GUILayout.Button("Browse...", GUILayout.Width(80)))
                BrowseOutputFolder();
            EditorGUILayout.EndHorizontal();

            _trackName = EditorGUILayout.TextField("Track Asset Name", _trackName);

            EditorGUI.BeginChangeCheck();
            _assignToSceneEngine = EditorGUILayout.Toggle(
                new GUIContent("Assign to Scene Music Engine", "After Create: put the new track in the Track field of the music engine of the OPEN scene."),
                _assignToSceneEngine);
            if (EditorGUI.EndChangeCheck()) EditorPrefs.SetBool(PrefAssign, _assignToSceneEngine);
            if (_assignToSceneEngine)
            {
                ElementoMusicEngine target = FindTargetEngine();
                EditorGUILayout.HelpBox(target == null
                        ? "The open scene has no music engine: Create will only make the asset."
                        : $"Create will also put the track into '{target.gameObject.name}' of scene '{target.gameObject.scene.name}' (it plays '{(target.Track != null ? target.Track.name : "nothing")}' now).",
                    target != null && target.Track != null ? MessageType.Warning : MessageType.Info);
            }

            EditorGUILayout.Space(4);

            // File / Clipboard buttons
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Paste Clipboard + Preview", GUILayout.Height(26)))
            {
                _strudelCode = EditorGUIUtility.systemCopyBuffer ?? "";
                RunPreview();
            }
            if (GUILayout.Button("Load Single .js File...", GUILayout.Height(26)))
            {
                string path = EditorUtility.OpenFilePanel("Select Strudel .js File", EditorPrefs.GetString(PrefJsFolder, ""), "js");
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    EditorPrefs.SetString(PrefJsFolder, Path.GetDirectoryName(path));
                    _strudelCode = File.ReadAllText(path);
                    _trackName = Path.GetFileNameWithoutExtension(path);
                    RunPreview();
                }
            }
            if (GUILayout.Button("Batch Import Folder (.js)...", GUILayout.Height(26)))
            {
                string folder = EditorUtility.OpenFolderPanel("Select Folder Containing Strudel .js Files", _lastBatchFolder, "");
                RunBatchImportFolder(folder);
            }
            EditorGUILayout.EndHorizontal();

            // the same folder again, in one click (after you saved new .js files into it)
            if (!string.IsNullOrEmpty(_lastBatchFolder) && Directory.Exists(_lastBatchFolder))
            {
                if (GUILayout.Button("Re-import Last Folder:  " + _lastBatchFolder, EditorStyles.miniButton))
                    RunBatchImportFolder(_lastBatchFolder);
            }

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Strudel Code:", EditorStyles.boldLabel);
            _codeScroll = EditorGUILayout.BeginScrollView(_codeScroll, GUILayout.Height(210));
            _strudelCode = EditorGUILayout.TextArea(_strudelCode, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(6);

            // Action Buttons
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("1. Preview / Parse (Changes Nothing)", GUILayout.Height(30)))
            {
                RunPreview();
            }
            GUI.enabled = _previewAsset != null && !_previewHasErrors;
            if (GUILayout.Button("2. Create MusicTrackAsset...", GUILayout.Height(30)))
            {
                ConfirmAndSaveSingleAsset();
            }
            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Parse Preview Report:", EditorStyles.boldLabel);
            _reportScroll = EditorGUILayout.BeginScrollView(_reportScroll, GUILayout.ExpandHeight(true));
            EditorGUILayout.TextArea(_previewReport, EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndScrollView();
        }

        private void RunPreview()
        {
            if (_previewAsset != null)
            {
                DestroyImmediate(_previewAsset);
                _previewAsset = null;
            }

            if (string.IsNullOrWhiteSpace(_strudelCode))
            {
                _previewHasErrors = true;
                _previewReport = "ERROR: Strudel code box is empty.";
                return;
            }

            try
            {
                _previewAsset = StrudelParser.Parse(_strudelCode, _trackName, out string report);
                _previewHasErrors = _previewAsset == null || _previewAsset.Layers == null || _previewAsset.Layers.Length == 0;
                _previewReport = report;
            }
            catch (Exception ex)
            {
                _previewHasErrors = true;
                _previewReport = "PARSE ERROR: " + ex.Message;
            }
        }

        private void ConfirmAndSaveSingleAsset()
        {
            if (_previewAsset == null) return;

            string safeName = SanitizeFileName(_trackName);
            string assetPath = Path.Combine(_outputFolder, safeName + ".asset").Replace("\\", "/");

            // the same track name in ANOTHER folder: overwrite that one (keeps every scene linked to it), or cancel
            string elsewhere = FindTrackPathByName(safeName);
            if (elsewhere != null && !string.Equals(elsewhere, assetPath, StringComparison.OrdinalIgnoreCase))
            {
                int choice = EditorUtility.DisplayDialogComplex("Track already exists",
                    $"A track named '{safeName}' already exists here:\n{elsewhere}\n\n" +
                    "Update that one (recommended: the scenes using it keep it), or make a second copy in the Output Folder?",
                    "Update the existing one", "Cancel", "Make a second copy");
                if (choice == 1) return;
                if (choice == 0) assetPath = elsewhere;
            }
            bool exists = File.Exists(assetPath);
            ElementoMusicEngine assignTarget = _assignToSceneEngine ? FindTargetEngine() : null;

            string summary =
                $"Action: {(exists ? "OVERWRITE existing" : "CREATE new")} MusicTrackAsset\n" +
                $"Path: {assetPath}\n" +
                $"BPM: {_previewAsset.Bpm:0.#} | Bars: {_previewAsset.TotalBars} | Layers: {_previewAsset.Layers.Length}\n" +
                (assignTarget != null ? $"Then: put it in '{assignTarget.gameObject.name}' of scene '{assignTarget.gameObject.scene.name}' (unsaved, Ctrl+Z works)\n" : "") +
                "\nProceed?";

            if (!EditorUtility.DisplayDialog("Confirm MusicTrackAsset Creation", summary, "Create Asset", "Cancel"))
                return;

            EnsureFolderExists(Path.GetDirectoryName(assetPath).Replace("\\", "/"));
            MusicTrackAsset saved = SaveOrOverwriteAsset(_previewAsset, assetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = saved;
            EditorGUIUtility.PingObject(saved);

            if (assignTarget != null)
            {
                // like dragging it into the Inspector (on LevelCore it becomes an override of this scene only)
                var so = new SerializedObject(assignTarget);
                so.FindProperty("Track").objectReferenceValue = saved;
                so.ApplyModifiedProperties();
                _previewReport += $"\n[ASSIGNED] {assignTarget.gameObject.scene.name} > {assignTarget.gameObject.name}. Save the scene (Ctrl+S) to keep it.";
            }

            _previewReport += $"\n\n[SAVED] {assetPath}";
        }

        private void RunBatchImportFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            _lastBatchFolder = folder;
            EditorPrefs.SetString(PrefBatch, folder);

            string[] files = Directory.GetFiles(folder, "*.js", SearchOption.AllDirectories);
            if (files.Length == 0)
            {
                EditorUtility.DisplayDialog("Batch Import", "No .js files found inside:\n" + folder, "OK");
                return;
            }

            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            var parsedList = new List<(string sourcePath, string assetPath, MusicTrackAsset asset)>();
            var errors = new List<string>();

            foreach (string f in files)
            {
                string name = SanitizeFileName(Path.GetFileNameWithoutExtension(f));
                string relDir = Path.GetDirectoryName(f).Substring(folder.Length).TrimStart('\\', '/');
                string destDir = string.IsNullOrEmpty(relDir)
                    ? _outputFolder
                    : Path.Combine(_outputFolder, relDir).Replace("\\", "/");
                string assetPath = Path.Combine(destDir, name + ".asset").Replace("\\", "/");

                // a track with this name already somewhere else: update that one instead of making a duplicate
                string elsewhere = FindTrackPathByName(name);
                if (elsewhere != null) assetPath = elsewhere;

                try
                {
                    string code = File.ReadAllText(f);
                    MusicTrackAsset asset = StrudelParser.Parse(code, name, out _);
                    asset.SourceFileName = Path.GetFileName(f);
                    parsedList.Add((f, assetPath, asset));
                }
                catch (Exception ex)
                {
                    errors.Add($"{Path.GetFileName(f)}: {ex.Message}");
                }
            }

            // Build explicit confirmation list before writing anything
            int createCount = 0, overwriteCount = 0;
            var previewLines = new List<string>();
            foreach (var item in parsedList)
            {
                bool exists = File.Exists(item.assetPath);
                if (exists) overwriteCount++; else createCount++;
                if (previewLines.Count < 14)
                    previewLines.Add($"  {(exists ? "[OVERWRITE]" : "[NEW]")} {item.assetPath} ({item.asset.Bpm:0} BPM, {item.asset.Layers.Length} layers)");
            }
            if (parsedList.Count > 14)
                previewLines.Add($"  ... and {parsedList.Count - 14} more.");

            string msg =
                $"Found {files.Length} Strudel .js file(s).\n" +
                $"Will create {createCount} new asset(s) and overwrite {overwriteCount} existing asset(s).\n" +
                (errors.Count > 0 ? $"Parse errors skipped: {errors.Count}\n" : "") +
                "(A name that already exists anywhere in Assets updates that file, so no duplicates are made.)\n" +
                "\nDestination:\n" + string.Join("\n", previewLines) +
                "\n\nProceed with batch import?";

            bool proceed = EditorUtility.DisplayDialog("Confirm Batch Import", msg, "Import All Valid", "Cancel");

            if (!proceed)
            {
                foreach (var item in parsedList) DestroyImmediate(item.asset);
                return;
            }

            foreach (var item in parsedList)
            {
                EnsureFolderExists(Path.GetDirectoryName(item.assetPath).Replace("\\", "/"));
                SaveOrOverwriteAsset(item.asset, item.assetPath);
                DestroyImmediate(item.asset);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            _previewReport = $"[BATCH COMPLETE] Imported {parsedList.Count} MusicTrackAsset(s) into {_outputFolder}." +
                             (errors.Count > 0 ? "\nErrors:\n" + string.Join("\n", errors) : "");
            Repaint();
        }

        // Browse button: pick a folder inside this project's Assets
        private void BrowseOutputFolder()
        {
            string start = Directory.Exists(_outputFolder) ? Path.GetFullPath(_outputFolder) : Application.dataPath;
            string picked = EditorUtility.OpenFolderPanel("Output Folder for Music Tracks", start, "");
            if (string.IsNullOrEmpty(picked)) return;

            string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace("\\", "/").TrimEnd('/');
            picked = picked.Replace("\\", "/").TrimEnd('/');
            if (!picked.StartsWith(project + "/Assets", StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog("Not inside Assets", "Pick a folder inside this project's Assets folder.", "OK");
                return;
            }
            _outputFolder = picked.Substring(project.Length + 1);
            EditorPrefs.SetString(PrefOutput, _outputFolder);
            GUI.FocusControl(null);
        }

        // asset path of a MusicTrackAsset with this exact file name anywhere in Assets, or null
        private static string FindTrackPathByName(string name)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:MusicTrackAsset " + name))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (string.Equals(Path.GetFileNameWithoutExtension(p), name, StringComparison.OrdinalIgnoreCase))
                    return p;
            }
            return null;
        }

        // the engine that really plays in the open scene: the one with a track first (the empty LevelCore one steps aside)
        private static ElementoMusicEngine FindTargetEngine()
        {
            ElementoMusicEngine[] all = FindObjectsByType<ElementoMusicEngine>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (all.Length == 0) return null;
            foreach (ElementoMusicEngine e in all)
                if (e.Track != null) return e;
            return all[0];
        }

        private static MusicTrackAsset SaveOrOverwriteAsset(MusicTrackAsset tempAsset, string assetPath)
        {
            MusicTrackAsset existing = AssetDatabase.LoadAssetAtPath<MusicTrackAsset>(assetPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(tempAsset, existing);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            MusicTrackAsset created = Instantiate(tempAsset);
            AssetDatabase.CreateAsset(created, assetPath);
            EditorUtility.SetDirty(created);
            return created;
        }

        private static void EnsureFolderExists(string assetFolderPath)
        {
            assetFolderPath = assetFolderPath.Replace("\\", "/").TrimEnd('/');
            if (AssetDatabase.IsValidFolder(assetFolderPath)) return;

            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static string SanitizeFileName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "ImportedTrack";
            string s = Regex.Replace(raw.Trim(), @"[^A-Za-z0-9_\-]", "_");
            return string.IsNullOrEmpty(s) ? "ImportedTrack" : s;
        }

        // =========================================================================
        // STRUDEL PARSER (Supports our complete 24-method subset + arrange())
        // =========================================================================
        private static class StrudelParser
        {
            private static readonly Regex CpsRegex = new Regex(
                @"setcps\s*\(\s*([0-9]+(?:\.[0-9]+)?)\s*/\s*60\s*/\s*4\s*\)", RegexOptions.Compiled);
            private static readonly Regex SliderRegex = new Regex(
                @"const\s+([A-Za-z_][A-Za-z0-9_]*)\s*=\s*slider\s*\(\s*([0-9.]+)\s*,\s*([0-9.]+)\s*,\s*([0-9.]+)\s*\)",
                RegexOptions.Compiled);
            private static readonly Regex NotePitchRegex = new Regex(
                @"^([a-gA-G])([#b]?)(-?\d+)$", RegexOptions.Compiled);

            public static MusicTrackAsset Parse(string code, string trackName, out string report)
            {
                var asset = ScriptableObject.CreateInstance<MusicTrackAsset>();
                asset.TrackName = string.IsNullOrWhiteSpace(trackName) ? "ImportedTrack" : trackName;
                asset.Bpm = 120f;
                asset.FlowCutoffDefault = 1200f;
                asset.FlowCutoffMin = 240f;
                asset.FlowCutoffMax = 4500f;
                asset.LoopTrack = true;

                // 1. Extract BPM
                Match cpsMatch = CpsRegex.Match(code);
                if (cpsMatch.Success)
                    asset.Bpm = ParseFloat(cpsMatch.Groups[1].Value, 120f);

                // 2. Extract slider variable (flow / wake / warmth)
                string sliderVar = "flow";
                Match sliderMatch = SliderRegex.Match(code);
                if (sliderMatch.Success)
                {
                    sliderVar = sliderMatch.Groups[1].Value;
                    asset.FlowCutoffDefault = ParseFloat(sliderMatch.Groups[2].Value, 1200f);
                    asset.FlowCutoffMin = ParseFloat(sliderMatch.Groups[3].Value, 240f);
                    asset.FlowCutoffMax = ParseFloat(sliderMatch.Groups[4].Value, 4500f);
                }

                // 3. Split into top-level `$:` / `_$:` layer blocks with preceding comment label
                var blocks = ExtractLayerBlocks(code);
                var layers = new List<MusicLayerData>();
                int maxBars = 1;
                int unlockIdx = 0;

                for (int i = 0; i < blocks.Count; i++)
                {
                    var blk = blocks[i];
                    if (blk.Body.TrimStart().StartsWith("arrange("))
                    {
                        var arranged = ParseArrangeBlock(blk, sliderVar, ref maxBars);
                        layers.AddRange(arranged);
                    }
                    else
                    {
                        MusicLayerData layer = ParseSingleExpression(blk.Body, blk.Comment, blk.StartsMuted, sliderVar, ref unlockIdx);
                        if (layer != null && layer.Bars != null && layer.Bars.Length > 0)
                        {
                            if (layer.Bars.Length > maxBars) maxBars = layer.Bars.Length;
                            layers.Add(layer);
                        }
                    }
                }

                asset.TotalBars = Math.Max(1, maxBars);
                asset.Layers = layers.ToArray();

                // Build human-readable summary
                var lines = new List<string>
                {
                    $"Track: {asset.TrackName}",
                    $"BPM: {asset.Bpm:0.#}  |  Total Bars: {asset.TotalBars}  |  Flow Filter: {asset.FlowCutoffMin:0}..{asset.FlowCutoffMax:0} Hz (default {asset.FlowCutoffDefault:0} Hz)",
                    $"Parsed Layers: {asset.Layers.Length}",
                    "------------------------------------------------------------"
                };

                for (int i = 0; i < asset.Layers.Length; i++)
                {
                    var l = asset.Layers[i];
                    int evTotal = 0;
                    if (l.Bars != null)
                        foreach (var b in l.Bars) if (b?.Events != null) evTotal += b.Events.Length;
                    string win = l.EndBar >= 0 ? $"bars {l.StartBar}..{l.EndBar}" : $"loops {l.Bars.Length}b";
                    string qTag = l.QuadrantIndex >= 0 ? $" (Q{l.QuadrantIndex})" : "";
                    lines.Add($"  [{i}] {l.Name} | {l.Waveform} | Role={l.Role}{qTag} | On={l.StartActive} | {win} | {evTotal} events | Gain={l.Gain:0.00}");
                }

                report = string.Join("\n", lines);
                return asset;
            }

            private struct LayerBlock
            {
                public string Comment;
                public bool StartsMuted;
                public string Body;
            }

            private static List<LayerBlock> ExtractLayerBlocks(string code)
            {
                var result = new List<LayerBlock>();
                string[] lines = code.Replace("\r\n", "\n").Split('\n');
                string lastComment = "";
                bool inBlock = false;
                bool startsMuted = false;
                var currentBody = new List<string>();
                string blockComment = "";

                void Flush()
                {
                    if (!inBlock) return;
                    string joined = string.Join("\n", currentBody).Trim();
                    if (!string.IsNullOrEmpty(joined))
                        result.Add(new LayerBlock { Comment = blockComment, StartsMuted = startsMuted, Body = joined });
                    currentBody.Clear();
                    inBlock = false;
                }

                for (int i = 0; i < lines.Length; i++)
                {
                    string raw = lines[i];
                    string trimmed = raw.Trim();

                    if (trimmed.StartsWith("//"))
                    {
                        if (inBlock) Flush();
                        string clean = trimmed.TrimStart('/').Trim();
                        if (!string.IsNullOrEmpty(clean) && !clean.StartsWith("==="))
                            lastComment = clean;
                        continue;
                    }

                    if (trimmed.StartsWith("$:") || trimmed.StartsWith("_$:"))
                    {
                        Flush();
                        inBlock = true;
                        startsMuted = trimmed.StartsWith("_$:");
                        blockComment = lastComment;
                        int colon = trimmed.IndexOf(':');
                        currentBody.Add(trimmed.Substring(colon + 1).Trim());
                        continue;
                    }

                    if (inBlock)
                    {
                        if (string.IsNullOrWhiteSpace(trimmed))
                        {
                            // Keep reading if inside unclosed backtick/parens
                            string soFar = string.Join("\n", currentBody);
                            if (CountChar(soFar, '`') % 2 == 0 && ParenBalance(soFar) == 0)
                                Flush();
                            else
                                currentBody.Add(raw);
                        }
                        else
                        {
                            currentBody.Add(raw);
                        }
                    }
                }
                Flush();
                return result;
            }

            private static List<MusicLayerData> ParseArrangeBlock(LayerBlock blk, string sliderVar, ref int maxBars)
            {
                var list = new List<MusicLayerData>();
                int openIdx = blk.Body.IndexOf('(');
                int closeIdx = FindMatchingClose(blk.Body, openIdx, '(', ')');
                if (openIdx < 0 || closeIdx < 0) return list;

                string inner = blk.Body.Substring(openIdx + 1, closeIdx - openIdx - 1);
                string outerChain = blk.Body.Substring(closeIdx + 1);

                var entries = SplitTopLevel(inner, ',');
                int barCursor = 0;
                int dummyUnlock = 0;
                int segIndex = 0;

                foreach (string entry in entries)
                {
                    string t = entry.Trim();
                    if (!t.StartsWith("[") || !t.EndsWith("]")) continue;
                    string inside = t.Substring(1, t.Length - 2);
                    var pair = SplitTopLevel(inside, ',');
                    if (pair.Count < 2) continue;

                    int durBars = Math.Max(1, (int)Math.Round(ParseFloat(pair[0].Trim(), 4f)));
                    string expr = pair[1].Trim();

                    if (!expr.Equals("silence", StringComparison.OrdinalIgnoreCase))
                    {
                        string combined = expr + outerChain;
                        MusicLayerData seg = ParseSingleExpression(combined, $"{blk.Comment} #{++segIndex}", blk.StartsMuted, sliderVar, ref dummyUnlock);
                        if (seg != null && seg.Bars != null && seg.Bars.Length > 0)
                        {
                            seg.StartBar = barCursor;
                            seg.EndBar = barCursor + durBars;
                            seg.Role = MusicLayerRole.AlwaysOn;
                            seg.StartActive = true;
                            list.Add(seg);
                        }
                    }

                    barCursor += durBars;
                }

                if (barCursor > maxBars) maxBars = barCursor;
                return list;
            }

            private static MusicLayerData ParseSingleExpression(string expr, string comment, bool startsMuted, string sliderVar, ref int unlockOrder)
            {
                var layer = new MusicLayerData
                {
                    Name = string.IsNullOrEmpty(comment) ? "Layer" : comment,
                    StartActive = !startsMuted,
                    Orbit = 0,
                    BaseLpfHz = 18000f,
                    ResonanceQ = 1f,
                    Gain = 0.6f,
                    Attack = 0.01f,
                    Decay = 0.22f,
                    Sustain = 0.25f,
                    Release = 0.15f,
                    DelayTimeSec = 0.375f,
                    DelayFeedback = 0.45f,
                    StartBar = 0,
                    EndBar = -1
                };

                // Detect head function: note(...) or s(...)
                string trimmed = expr.Trim();
                bool isNoteHead = trimmed.StartsWith("note(");
                bool isSampleHead = trimmed.StartsWith("s(");
                if (!isNoteHead && !isSampleHead) return null;

                int headOpen = trimmed.IndexOf('(');
                int headClose = FindMatchingClose(trimmed, headOpen, '(', ')');
                if (headOpen < 0 || headClose < 0) return null;

                string patternRaw = Unquote(trimmed.Substring(headOpen + 1, headClose - headOpen - 1));
                string chainStr = trimmed.Substring(headClose + 1);

                // Parse all chained methods
                string structPattern = null;
                float slowFactor = 1f;
                layer.Waveform = isSampleHead ? SynthWaveform.DrumKit : SynthWaveform.Sawtooth;

                var calls = ParseChainedCalls(chainStr);
                foreach (var call in calls)
                {
                    string m = call.Method;
                    string arg = call.Arg.Trim();

                    switch (m)
                    {
                        case "s":
                            {
                                string w = Unquote(arg).ToLowerInvariant();
                                if (w == "sine") layer.Waveform = SynthWaveform.Sine;
                                else if (w == "triangle") layer.Waveform = SynthWaveform.Triangle;
                                else if (w == "supersaw") layer.Waveform = SynthWaveform.Supersaw;
                                else layer.Waveform = SynthWaveform.Sawtooth;
                                break;
                            }
                        case "struct":
                            structPattern = Unquote(arg);
                            break;
                        case "slow":
                            slowFactor = Math.Max(0.25f, ParseFloat(arg, 1f));
                            break;
                        case "gain":
                            layer.Gain = ParseFloat(arg, layer.Gain);
                            break;
                        case "orbit":
                            layer.Orbit = (int)Math.Round(ParseFloat(arg, 2f));
                            break;
                        case "duck":
                            if (layer.DuckDepth <= 0f) layer.DuckDepth = 0.72f;
                            break;
                        case "duckdepth":
                            layer.DuckDepth = ParseFloat(arg, 0.72f);
                            break;
                        case "duckattack":
                            layer.DuckAttack = ParseFloat(arg, 0.14f);
                            break;
                        case "lpf":
                            if (arg == sliderVar || arg == "flow" || arg == "wake" || arg == "warmth")
                            {
                                layer.FollowsFlowFilter = true;
                            }
                            else if (TryParseRangeLfo(arg, out float minHz, out float maxHz, out float slowBars, out bool isSaw))
                            {
                                layer.LpfLfoMinHz = minHz;
                                layer.LpfLfoMaxHz = maxHz;
                                layer.LpfLfoSlowBars = slowBars;
                                layer.LpfLfoIsSaw = isSaw;
                                layer.BaseLpfHz = maxHz;
                            }
                            else
                            {
                                layer.BaseLpfHz = ParseFloat(arg, 18000f);
                            }
                            break;
                        case "lpq":
                            layer.ResonanceQ = ParseFloat(arg, 1f);
                            break;
                        case "hpf":
                            layer.HpfHz = ParseFloat(arg, 0f);
                            break;
                        case "bpf":
                            if (TryParseRangeLfo(arg, out float bMin, out float bMax, out float bSlow, out _))
                            {
                                layer.BpfLfoMinHz = bMin;
                                layer.BpfLfoMaxHz = bMax;
                                layer.BpfLfoSlowBars = bSlow;
                                layer.BpfHz = bMin;
                            }
                            else
                            {
                                layer.BpfHz = ParseFloat(arg, 0f);
                            }
                            break;
                        case "distort":
                            layer.Distort = ParseFloat(arg, 0f);
                            break;
                        case "crush":
                            layer.BitCrush = ParseFloat(arg, 0f);
                            break;
                        case "attack":
                            layer.Attack = ParseFloat(arg, layer.Attack);
                            break;
                        case "decay":
                            layer.Decay = ParseFloat(arg, layer.Decay);
                            break;
                        case "sustain":
                            layer.Sustain = ParseFloat(arg, layer.Sustain);
                            break;
                        case "release":
                            layer.Release = ParseFloat(arg, layer.Release);
                            break;
                        case "delay":
                            layer.DelayMix = ParseFloat(arg, 0f);
                            break;
                        case "delaytime":
                            layer.DelayTimeSec = ParseFloat(arg, 0.375f);
                            break;
                        case "delayfeedback":
                            layer.DelayFeedback = ParseFloat(arg, 0.45f);
                            break;
                        case "room":
                            layer.ReverbSend = ParseFloat(arg, 0f);
                            break;
                        case "pan":
                            if (arg.Contains("sine"))
                            {
                                Match sm = Regex.Match(arg, @"slow\s*\(\s*([0-9.]+)\s*\)");
                                layer.PanLfoSlowBars = sm.Success ? ParseFloat(sm.Groups[1].Value, 4f) : 4f;
                            }
                            else
                            {
                                layer.StaticPan = ParseFloat(arg, 0f);
                            }
                            break;
                    }
                }

                // Assign semantic LayerRole from comment & mute prefix
                string cLow = (comment ?? "").ToLowerInvariant();
                Match qm = Regex.Match(cLow, @"quad\s*(\d+)");
                if (qm.Success)
                {
                    layer.Role = MusicLayerRole.HubQuadrant;
                    layer.QuadrantIndex = Math.Max(0, int.Parse(qm.Groups[1].Value) - 1);
                    layer.StartActive = !startsMuted;
                }
                else if (cLow.Contains("flow overdrive"))
                {
                    layer.Role = MusicLayerRole.FlowOverdrive;
                    layer.StartActive = !startsMuted;
                }
                else if (startsMuted || cLow.Contains("gate") || cLow.Contains("checkpoint"))
                {
                    layer.Role = MusicLayerRole.Unlockable;
                    layer.UnlockOrder = unlockOrder++;
                    // Keep audible by default on regular tracks unless `_$:` was explicitly used
                    layer.StartActive = !startsMuted;
                }
                else if (isSampleHead)
                {
                    layer.Role = MusicLayerRole.Drive;
                }
                else
                {
                    layer.Role = MusicLayerRole.AlwaysOn;
                }

                // Expand mini-notation into bars
                layer.Bars = ParseMiniNotationToBars(patternRaw, isSampleHead, structPattern, slowFactor);
                return layer;
            }

            // =====================================================================
            // MINI-NOTATION PARSER (<bar1 bar2>, [a b], [c,e,g], ~, *N, struct, slow)
            // =====================================================================
            private static MusicBarData[] ParseMiniNotationToBars(string raw, bool isDrum, string structPattern, float slowFactor)
            {
                string clean = Regex.Replace(raw ?? "", @"\s+", " ").Trim();
                if (string.IsNullOrEmpty(clean)) return Array.Empty<MusicBarData>();

                List<string> barExprs;
                if (clean.StartsWith("<") && FindMatchingClose(clean, 0, '<', '>') == clean.Length - 1)
                {
                    string inner = clean.Substring(1, clean.Length - 2).Trim();
                    barExprs = TokenizeSpaceItems(inner);
                }
                else
                {
                    barExprs = new List<string> { clean };
                }

                int slowMult = Math.Max(1, (int)Math.Round(slowFactor));
                var bars = new List<MusicBarData>();

                for (int b = 0; b < barExprs.Count; b++)
                {
                    var evList = new List<MusicStepEvent>();
                    if (!string.IsNullOrEmpty(structPattern) && !isDrum)
                    {
                        // Stamp bar's chord/notes onto struct rhythm triggers
                        var chordEvs = new List<MusicStepEvent>();
                        ExpandExpr(barExprs[b], 0f, 1f, false, chordEvs);
                        int[] chordNotes = (chordEvs.Count > 0 && chordEvs[0].MidiNotes != null) ? chordEvs[0].MidiNotes : Array.Empty<int>();

                        var structTokens = new List<(float time, float dur)>();
                        CollectStructTriggers(structPattern.Trim(), 0f, 1f, structTokens);
                        foreach (var st in structTokens)
                        {
                            if (chordNotes.Length > 0)
                            {
                                evList.Add(new MusicStepEvent
                                {
                                    NormalizedTime = st.time,
                                    DurationBars = st.dur * slowMult,
                                    MidiNotes = (int[])chordNotes.Clone(),
                                    DrumMask = DrumHitFlags.None
                                });
                            }
                        }
                    }
                    else
                    {
                        ExpandExpr(barExprs[b], 0f, 1f, isDrum, evList);
                        if (slowMult > 1)
                        {
                            for (int e = 0; e < evList.Count; e++)
                            {
                                var ev = evList[e];
                                ev.DurationBars *= slowMult;
                                evList[e] = ev;
                            }
                        }
                    }

                    evList.Sort((a, c) => a.NormalizedTime.CompareTo(c.NormalizedTime));
                    bars.Add(new MusicBarData { Events = evList.ToArray() });

                    // Pad sustained bars if .slow(N) > 1
                    for (int s = 1; s < slowMult; s++)
                        bars.Add(new MusicBarData { Events = Array.Empty<MusicStepEvent>() });
                }

                return bars.ToArray();
            }

            private static void CollectStructTriggers(string expr, float start, float span, List<(float, float)> outHits)
            {
                var items = TokenizeSpaceItems(expr);
                if (items.Count == 0) return;
                float step = span / items.Count;
                for (int i = 0; i < items.Count; i++)
                {
                    string tok = items[i].Trim();
                    if (tok == "~") continue;
                    outHits.Add((start + i * step, step));
                }
            }

            private static void ExpandExpr(string expr, float start, float span, bool isDrum, List<MusicStepEvent> output)
            {
                expr = expr.Trim();
                if (string.IsNullOrEmpty(expr) || expr == "~") return;

                // Top-level space-separated sequence
                var items = TokenizeSpaceItems(expr);
                if (items.Count > 1)
                {
                    float slot = span / items.Count;
                    for (int i = 0; i < items.Count; i++)
                        ExpandExpr(items[i], start + i * slot, slot, isDrum, output);
                    return;
                }

                string single = items[0];

                // Handle *N multiplier suffix outside brackets
                int starIdx = FindTopLevelCharRight(single, '*');
                if (starIdx > 0)
                {
                    string lhs = single.Substring(0, starIdx).Trim();
                    int rep = Math.Max(1, (int)Math.Round(ParseFloat(single.Substring(starIdx + 1).Trim(), 1f)));
                    float subSpan = span / rep;
                    for (int r = 0; r < rep; r++)
                        ExpandExpr(lhs, start + r * subSpan, subSpan, isDrum, output);
                    return;
                }

                // Unwrap [...] group
                if (single.StartsWith("[") && FindMatchingClose(single, 0, '[', ']') == single.Length - 1)
                {
                    string inner = single.Substring(1, single.Length - 2).Trim();
                    // Check if comma-separated chord / simultaneous hit: [a2,e3,b3] or [sd,cp]
                    var commaParts = SplitTopLevel(inner, ',');
                    if (commaParts.Count > 1)
                    {
                        var notes = new List<int>();
                        DrumHitFlags drums = DrumHitFlags.None;
                        foreach (string part in commaParts)
                        {
                            string p = part.Trim();
                            if (isDrum) drums |= ParseDrumToken(p);
                            else if (TryParseMidi(p, out int midi)) notes.Add(midi);
                        }
                        if (notes.Count > 0 || drums != DrumHitFlags.None)
                        {
                            output.Add(new MusicStepEvent
                            {
                                NormalizedTime = start,
                                DurationBars = span,
                                MidiNotes = notes.ToArray(),
                                DrumMask = drums
                            });
                        }
                        return;
                    }

                    ExpandExpr(inner, start, span, isDrum, output);
                    return;
                }

                // Single leaf token (note or drum)
                if (isDrum)
                {
                    DrumHitFlags flag = ParseDrumToken(single);
                    if (flag != DrumHitFlags.None)
                    {
                        output.Add(new MusicStepEvent
                        {
                            NormalizedTime = start,
                            DurationBars = span,
                            MidiNotes = Array.Empty<int>(),
                            DrumMask = flag
                        });
                    }
                }
                else
                {
                    if (TryParseMidi(single, out int midi))
                    {
                        output.Add(new MusicStepEvent
                        {
                            NormalizedTime = start,
                            DurationBars = span,
                            MidiNotes = new[] { midi },
                            DrumMask = DrumHitFlags.None
                        });
                    }
                }
            }

            private static DrumHitFlags ParseDrumToken(string tok)
            {
                switch (tok.Trim().ToLowerInvariant())
                {
                    case "bd": return DrumHitFlags.Kick;
                    case "sd": return DrumHitFlags.Snare;
                    case "cp": return DrumHitFlags.Clap;
                    case "hh": return DrumHitFlags.ClosedHat;
                    case "oh": return DrumHitFlags.OpenHat;
                    case "rim": return DrumHitFlags.Rim;
                    default: return DrumHitFlags.None;
                }
            }

            private static bool TryParseMidi(string tok, out int midi)
            {
                midi = 60;
                Match m = NotePitchRegex.Match(tok.Trim());
                if (!m.Success) return false;

                int semitone;
                switch (char.ToLowerInvariant(m.Groups[1].Value[0]))
                {
                    case 'c': semitone = 0; break;
                    case 'd': semitone = 2; break;
                    case 'e': semitone = 4; break;
                    case 'f': semitone = 5; break;
                    case 'g': semitone = 7; break;
                    case 'a': semitone = 9; break;
                    case 'b': semitone = 11; break;
                    default: return false;
                }

                string acc = m.Groups[2].Value;
                if (acc == "#") semitone++;
                else if (acc == "b") semitone--;

                if (!int.TryParse(m.Groups[3].Value, out int octave)) return false;
                midi = (octave + 1) * 12 + semitone;
                return true;
            }

            private static bool TryParseRangeLfo(string arg, out float minVal, out float maxVal, out float slowBars, out bool isSaw)
            {
                minVal = maxVal = slowBars = 0f;
                isSaw = arg.TrimStart().StartsWith("saw");
                Match rm = Regex.Match(arg, @"range\s*\(\s*([0-9.]+)\s*,\s*([0-9.]+)\s*\)");
                if (!rm.Success) return false;
                minVal = ParseFloat(rm.Groups[1].Value, 200f);
                maxVal = ParseFloat(rm.Groups[2].Value, 2000f);
                Match sm = Regex.Match(arg, @"slow\s*\(\s*([0-9.]+)\s*\)");
                slowBars = sm.Success ? ParseFloat(sm.Groups[1].Value, 8f) : 8f;
                return true;
            }

            private struct MethodCall { public string Method; public string Arg; }

            private static List<MethodCall> ParseChainedCalls(string chain)
            {
                var list = new List<MethodCall>();
                int i = 0;
                while (i < chain.Length)
                {
                    int dot = chain.IndexOf('.', i);
                    if (dot < 0) break;
                    int open = chain.IndexOf('(', dot + 1);
                    if (open < 0) break;

                    string name = chain.Substring(dot + 1, open - dot - 1).Trim();
                    int close = FindMatchingClose(chain, open, '(', ')');
                    if (close < 0) break;

                    string arg = chain.Substring(open + 1, close - open - 1);
                    list.Add(new MethodCall { Method = name, Arg = arg });
                    i = close + 1;
                }
                return list;
            }

            private static List<string> TokenizeSpaceItems(string s)
            {
                var items = new List<string>();
                int depthSq = 0, depthAng = 0;
                int start = -1;

                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    if (c == '[') depthSq++;
                    else if (c == ']') depthSq--;
                    else if (c == '<') depthAng++;
                    else if (c == '>') depthAng--;

                    if (char.IsWhiteSpace(c) && depthSq == 0 && depthAng == 0)
                    {
                        if (start >= 0)
                        {
                            items.Add(s.Substring(start, i - start));
                            start = -1;
                        }
                    }
                    else if (start < 0)
                    {
                        start = i;
                    }
                }
                if (start >= 0) items.Add(s.Substring(start));
                return items;
            }

            private static List<string> SplitTopLevel(string s, char sep)
            {
                var list = new List<string>();
                int dParen = 0, dSq = 0, dAng = 0;
                bool inQuote = false;
                char quoteChar = '\0';
                int start = 0;

                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    if (inQuote)
                    {
                        if (c == quoteChar) inQuote = false;
                        continue;
                    }
                    if (c == '"' || c == '\'' || c == '`') { inQuote = true; quoteChar = c; continue; }
                    if (c == '(') dParen++;
                    else if (c == ')') dParen--;
                    else if (c == '[') dSq++;
                    else if (c == ']') dSq--;
                    else if (c == '<') dAng++;
                    else if (c == '>') dAng--;
                    else if (c == sep && dParen == 0 && dSq == 0 && dAng == 0)
                    {
                        list.Add(s.Substring(start, i - start));
                        start = i + 1;
                    }
                }
                list.Add(s.Substring(start));
                return list;
            }

            private static int FindMatchingClose(string s, int openIdx, char openCh, char closeCh)
            {
                if (openIdx < 0 || openIdx >= s.Length) return -1;
                int depth = 0;
                bool inQuote = false;
                char quoteChar = '\0';

                for (int i = openIdx; i < s.Length; i++)
                {
                    char c = s[i];
                    if (openCh == '(')
                    {
                        if (inQuote)
                        {
                            if (c == quoteChar) inQuote = false;
                            continue;
                        }
                        if (c == '"' || c == '\'' || c == '`') { inQuote = true; quoteChar = c; continue; }
                    }
                    if (c == openCh) depth++;
                    else if (c == closeCh)
                    {
                        depth--;
                        if (depth == 0) return i;
                    }
                }
                return -1;
            }

            private static int FindTopLevelCharRight(string s, char target)
            {
                int depth = 0;
                for (int i = s.Length - 1; i >= 0; i--)
                {
                    char c = s[i];
                    if (c == ']' || c == '>') depth++;
                    else if (c == '[' || c == '<') depth--;
                    else if (c == target && depth == 0) return i;
                }
                return -1;
            }

            private static string Unquote(string s)
            {
                s = s.Trim();
                if (s.Length >= 2)
                {
                    char a = s[0], b = s[s.Length - 1];
                    if ((a == '"' && b == '"') || (a == '\'' && b == '\'') || (a == '`' && b == '`'))
                        return s.Substring(1, s.Length - 2);
                }
                return s;
            }

            private static int CountChar(string s, char ch)
            {
                int c = 0;
                for (int i = 0; i < s.Length; i++) if (s[i] == ch) c++;
                return c;
            }

            private static int ParenBalance(string s)
            {
                int bal = 0;
                bool inQ = false;
                char qCh = '\0';
                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    if (inQ) { if (c == qCh) inQ = false; continue; }
                    if (c == '"' || c == '\'' || c == '`') { inQ = true; qCh = c; continue; }
                    if (c == '(') bal++;
                    else if (c == ')') bal--;
                }
                return bal;
            }

            private static float ParseFloat(string s, float fallback)
            {
                return float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;
            }
        }
    }
}
#endif