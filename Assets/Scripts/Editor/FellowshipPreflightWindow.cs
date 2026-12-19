#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

/// <summary>
/// Read-only campaign & submission validator for Elemento.
/// Menu: Elemento > Fellowship Pre-Flight Checker
/// Headless CLI entry point: FellowshipPreflightWindow.RunAllChecksSilent()
/// </summary>
public class FellowshipPreflightWindow : EditorWindow
{
    private const string ExportRelativePath = "AI_CONTEXT/PREFLIGHT_REPORT.md";
    private const string LevelCoreDefaultPath = "Assets/Prefabs/Managers/LevelCore.prefab";
    private const string SfxDefaultPath = "Assets/Prefabs/Managers/Sfx.prefab";
    private const string MaterialsRoot = "Assets/ART/Materials";
    private const string SettingsRoot = "Assets/Settings";

    public enum Status { Pass, Warn, Fail }

    private enum Category
    {
        BuildAndTransitions,
        LevelValidator,
        CollectiblesAndStars,
        MissingScriptsAndLayers,
        CoreAssetsSanity
    }

    private sealed class Finding
    {
        public Category Group;
        public Status Level;
        public string Message;
        public string ScenePath;
        public string AssetPath;
        public string HierarchyPath;
    }

    private sealed class PreflightReport
    {
        public string Timestamp;
        public double ElapsedSeconds;
        public bool Aborted;
        public string AbortReason;
        public string RestoredScenePath;
        public bool RestoredSceneDirty;
        public int PassCount;
        public int WarnCount;
        public int FailCount;
        public readonly List<Finding> Findings = new List<Finding>();

        public void Add(Category group, Status level, string message, string scenePath = null, string assetPath = null, string hierarchyPath = null)
        {
            Findings.Add(new Finding
            {
                Group = group,
                Level = level,
                Message = message,
                ScenePath = scenePath,
                AssetPath = assetPath,
                HierarchyPath = hierarchyPath
            });

            switch (level)
            {
                case Status.Pass: PassCount++; break;
                case Status.Warn: WarnCount++; break;
                case Status.Fail: FailCount++; break;
            }
        }
    }

    private PreflightReport _report;
    private Vector2 _scroll;
    private bool _showPass = true;
    private bool _showWarn = true;
    private bool _showFail = true;
    private readonly Dictionary<Category, bool> _foldouts = new Dictionary<Category, bool>
    {
        { Category.BuildAndTransitions, true },
        { Category.LevelValidator, true },
        { Category.CollectiblesAndStars, true },
        { Category.MissingScriptsAndLayers, true },
        { Category.CoreAssetsSanity, true }
    };

    private static readonly Regex LegacySegmentRegex = new Regex(@"(^|[\\/])(Legacy|ThirdParty)([\\/]|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    [MenuItem("Elemento/Fellowship Pre-Flight Checker")]
    public static void Open()
    {
        var window = GetWindow<FellowshipPreflightWindow>("Fellowship Pre-Flight");
        window.minSize = new Vector2(680f, 520f);
        window.Show();
    }

    /// <summary>
    /// Headless entry point for unity-pipeline. Strictly read-only: aborts cleanly if the active scene is dirty
    /// or Play Mode is active, scans all Build Settings scenes & core assets, restores the original scene cleanly,
    /// and returns a compact human-readable report.
    /// </summary>
    public static string RunAllChecksSilent()
    {
        PreflightReport report = ExecuteScan(isSilent: true);
        return FormatMarkdownReport(report, includePassDetails: true);
    }

    private void OnGUI()
    {
        DrawToolbar();

        if (_report == null)
        {
            EditorGUILayout.HelpBox(
                "Click 'Run All Pre-Flight Checks' to validate Build Settings, scene transitions, ElementoLevelValidator across all playable levels, " +
                "campaign Atom/Diamond uniqueness, Star Times, missing scripts, unnamed layers, LevelCore/Sfx prefabs, materials, and VolumeProfiles.\n\n" +
                "Strictly read-only: modifies zero scenes or assets and restores your open scene cleanly.",
                MessageType.Info);
            return;
        }

        if (_report.Aborted)
        {
            EditorGUILayout.HelpBox(_report.AbortReason, MessageType.Warning);
            return;
        }

        DrawSummaryBanner();
        DrawFilterBar();

        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        DrawGroup(Category.BuildAndTransitions, "1. Build Settings & Scene Transition Graph");
        DrawGroup(Category.LevelValidator, "2. All-Levels ElementoLevelValidator Rollup");
        DrawGroup(Category.CollectiblesAndStars, "3. Global Cross-Scene Uniqueness & Collectibles");
        DrawGroup(Category.MissingScriptsAndLayers, "4. Missing Scripts & Unnamed Layers");
        DrawGroup(Category.CoreAssetsSanity, "5. Core Prefab, Material & Audio Sanity");
        EditorGUILayout.EndScrollView();
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

        EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode);
        if (GUILayout.Button("Run All Pre-Flight Checks", EditorStyles.toolbarButton, GUILayout.Width(180)))
        {
            RunFromUI();
            GUIUtility.ExitGUI();
        }
        EditorGUI.EndDisabledGroup();

        GUILayout.FlexibleSpace();

        EditorGUI.BeginDisabledGroup(_report == null || _report.Aborted);
        if (GUILayout.Button("Copy Report", EditorStyles.toolbarButton, GUILayout.Width(95)))
        {
            EditorGUIUtility.systemCopyBuffer = FormatMarkdownReport(_report, includePassDetails: true);
            ShowNotification(new GUIContent("Report copied to clipboard."));
        }

        if (GUILayout.Button("Export Report (AI_CONTEXT/PREFLIGHT_REPORT.md)", EditorStyles.toolbarButton, GUILayout.Width(300)))
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string outPath = Path.Combine(projectRoot, "AI_CONTEXT", "PREFLIGHT_REPORT.md");
            string dir = Path.GetDirectoryName(outPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(outPath, FormatMarkdownReport(_report, includePassDetails: true), new UTF8Encoding(false));
            ShowNotification(new GUIContent("Exported " + ExportRelativePath));
            Debug.Log("[Preflight] Exported " + ExportRelativePath);
        }
        EditorGUI.EndDisabledGroup();

        EditorGUILayout.EndHorizontal();
    }

    private void RunFromUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Pre-Flight Checker", "Stop Play Mode before running multi-scene Pre-Flight checks.", "OK");
            return;
        }

        Scene active = SceneManager.GetActiveScene();
        if (active.isDirty)
        {
            EditorUtility.DisplayDialog(
                "Unsaved Scene Changes",
                "The active scene '" + (string.IsNullOrEmpty(active.name) ? "<untitled>" : active.name) + "' has unsaved changes.\n\n" +
                "Please save (Ctrl+S) or discard your changes before running the read-only multi-scene Pre-Flight Checker.",
                "OK");
            return;
        }

        _report = ExecuteScan(isSilent: false);
        Repaint();
    }

    private void DrawSummaryBanner()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
        DrawBadge(_report.FailCount > 0 ? Status.Fail : (_report.WarnCount > 0 ? Status.Warn : Status.Pass));
        GUILayout.Space(6);
        EditorGUILayout.LabelField(
            $"FAIL: {_report.FailCount}    WARN: {_report.WarnCount}    PASS: {_report.PassCount}    " +
            $"({_report.ElapsedSeconds:0.00} s)   Restored: {Path.GetFileName(_report.RestoredScenePath)} (dirty={_report.RestoredSceneDirty})",
            EditorStyles.boldLabel);
        EditorGUILayout.EndHorizontal();
    }

    private void DrawFilterBar()
    {
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("Show:", GUILayout.Width(42));
        _showFail = GUILayout.Toggle(_showFail, $"FAIL ({_report.FailCount})", "Button", GUILayout.Width(90));
        _showWarn = GUILayout.Toggle(_showWarn, $"WARN ({_report.WarnCount})", "Button", GUILayout.Width(90));
        _showPass = GUILayout.Toggle(_showPass, $"PASS ({_report.PassCount})", "Button", GUILayout.Width(90));
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.Space(4);
    }

    private void DrawGroup(Category category, string title)
    {
        int f = 0, w = 0, p = 0;
        for (int i = 0; i < _report.Findings.Count; i++)
        {
            Finding item = _report.Findings[i];
            if (item.Group != category) continue;
            if (item.Level == Status.Fail) f++;
            else if (item.Level == Status.Warn) w++;
            else p++;
        }

        string header = $"{title}   [FAIL: {f} | WARN: {w} | PASS: {p}]";
        _foldouts[category] = EditorGUILayout.Foldout(_foldouts[category], header, true, EditorStyles.foldoutHeader);
        if (!_foldouts[category]) return;

        EditorGUI.indentLevel++;
        for (int i = 0; i < _report.Findings.Count; i++)
        {
            Finding item = _report.Findings[i];
            if (item.Group != category) continue;
            if (item.Level == Status.Fail && !_showFail) continue;
            if (item.Level == Status.Warn && !_showWarn) continue;
            if (item.Level == Status.Pass && !_showPass) continue;

            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            DrawBadge(item.Level);
            EditorGUILayout.LabelField(item.Message, EditorStyles.wordWrappedLabel);

            if (!string.IsNullOrEmpty(item.AssetPath))
            {
                if (GUILayout.Button("Ping", GUILayout.Width(52)))
                {
                    Object asset = AssetDatabase.LoadAssetAtPath<Object>(item.AssetPath);
                    if (asset != null)
                    {
                        Selection.activeObject = asset;
                        EditorGUIUtility.PingObject(asset);
                    }
                }
            }

            if (!string.IsNullOrEmpty(item.ScenePath))
            {
                bool isCurrent = string.Equals(SceneManager.GetActiveScene().path, item.ScenePath, StringComparison.OrdinalIgnoreCase);
                string btnLabel = isCurrent && !string.IsNullOrEmpty(item.HierarchyPath) ? "Ping Obj" : "Open Scene";
                if (GUILayout.Button(btnLabel, GUILayout.Width(84)))
                {
                    if (!isCurrent)
                    {
                        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                        {
                            EditorSceneManager.OpenScene(item.ScenePath, OpenSceneMode.Single);
                            PingInActiveScene(item.HierarchyPath, item.ScenePath);
                        }
                    }
                    else
                    {
                        PingInActiveScene(item.HierarchyPath, item.ScenePath);
                    }
                }
            }

            EditorGUILayout.EndHorizontal();
        }
        EditorGUI.indentLevel--;
        EditorGUILayout.Space(4);
    }

    private static void PingInActiveScene(string hierarchyPath, string scenePath)
    {
        if (!string.IsNullOrEmpty(hierarchyPath))
        {
            GameObject target = FindByHierarchyPath(SceneManager.GetActiveScene(), hierarchyPath);
            if (target != null)
            {
                Selection.activeGameObject = target;
                EditorGUIUtility.PingObject(target);
                return;
            }
        }

        SceneAsset sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
        if (sceneAsset != null)
            EditorGUIUtility.PingObject(sceneAsset);
    }

    private static void DrawBadge(Status status)
    {
        Color prev = GUI.backgroundColor;
        string label;
        switch (status)
        {
            case Status.Fail:
                GUI.backgroundColor = new Color(0.92f, 0.25f, 0.25f);
                label = "FAIL";
                break;
            case Status.Warn:
                GUI.backgroundColor = new Color(0.95f, 0.72f, 0.18f);
                label = "WARN";
                break;
            default:
                GUI.backgroundColor = new Color(0.26f, 0.78f, 0.42f);
                label = "PASS";
                break;
        }

        GUIStyle style = new GUIStyle(EditorStyles.miniButton)
        {
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        GUILayout.Box(label, style, GUILayout.Width(48), GUILayout.Height(18));
        GUI.backgroundColor = prev;
    }

    // ==================================================================
    // CORE SCAN ENGINE (STRICTLY READ-ONLY)
    // ==================================================================
    private static PreflightReport ExecuteScan(bool isSilent)
    {
        var sw = Stopwatch.StartNew();
        var report = new PreflightReport
        {
            Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture)
        };

        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            report.Aborted = true;
            report.AbortReason = "ABORTED: Cannot run multi-scene Pre-Flight checks while Unity is in Play Mode.";
            return report;
        }

        Scene originalScene = SceneManager.GetActiveScene();
        string originalPath = originalScene.path;
        if (originalScene.isDirty)
        {
            report.Aborted = true;
            report.AbortReason = "ABORTED: Active scene '" + (string.IsNullOrEmpty(originalScene.name) ? "<untitled>" : originalScene.name) + "' is dirty. Save or discard changes first.";
            return report;
        }

        EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
        var enabledScenes = new List<EditorBuildSettingsScene>();
        var enabledNamesExact = new HashSet<string>(StringComparer.Ordinal);
        var enabledNamesIgnoreCase = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // 1a. Build Settings scene existence check
        if (buildScenes == null || buildScenes.Length == 0)
        {
            report.Add(Category.BuildAndTransitions, Status.Fail, "EditorBuildSettings has no scenes.");
        }
        else
        {
            for (int i = 0; i < buildScenes.Length; i++)
            {
                EditorBuildSettingsScene s = buildScenes[i];
                if (!s.enabled) continue;

                if (string.IsNullOrEmpty(s.path) || !File.Exists(s.path))
                {
                    report.Add(Category.BuildAndTransitions, Status.Fail, $"Enabled Build Settings scene [{i}] is missing on disk: '{s.path}'.");
                    continue;
                }

                enabledScenes.Add(s);
                string sceneName = Path.GetFileNameWithoutExtension(s.path);
                if (!enabledNamesExact.Add(sceneName))
                    report.Add(Category.BuildAndTransitions, Status.Warn, $"Duplicate enabled scene name '{sceneName}' in Build Settings ('{s.path}').", s.path, s.path);
                if (!enabledNamesIgnoreCase.ContainsKey(sceneName))
                    enabledNamesIgnoreCase[sceneName] = sceneName;
            }

            if (enabledScenes.Count > 0)
                report.Add(Category.BuildAndTransitions, Status.Pass, $"All {enabledScenes.Count} enabled Build Settings scenes exist on disk.");
        }

        var atomsByNote = new Dictionary<int, List<AtomPlacement>>();

        try
        {
            for (int i = 0; i < enabledScenes.Count; i++)
            {
                EditorBuildSettingsScene s = enabledScenes[i];
                if (!isSilent)
                    EditorUtility.DisplayProgressBar("Fellowship Pre-Flight Checker", $"Scanning {Path.GetFileNameWithoutExtension(s.path)} ({i + 1}/{enabledScenes.Count})", i / (float)Math.Max(1, enabledScenes.Count));

                Scene scene = EditorSceneManager.OpenScene(s.path, OpenSceneMode.Single);
                ScanSingleScene(scene, s.path, i, enabledScenes, enabledNamesExact, enabledNamesIgnoreCase, atomsByNote, report);
            }
        }
        finally
        {
            if (!isSilent)
                EditorUtility.ClearProgressBar();

            if (!string.IsNullOrEmpty(originalPath) && File.Exists(originalPath))
            {
                Scene restored = EditorSceneManager.OpenScene(originalPath, OpenSceneMode.Single);
                report.RestoredScenePath = restored.path;
                report.RestoredSceneDirty = restored.isDirty;
            }
        }

        // 3a. Cross-scene Atom.NoteNumber uniqueness
        CheckGlobalAtoms(atomsByNote, report);

        // 5. Core Prefab, Material & Audio Sanity
        CheckLevelCorePrefab(report);
        CheckSfxPrefab(report);
        CheckMaterials(report);
        CheckVolumeProfiles(report);

        sw.Stop();
        report.ElapsedSeconds = sw.Elapsed.TotalSeconds;
        return report;
    }

    private struct AtomPlacement
    {
        public string ScenePath;
        public string SceneName;
        public string ObjectName;
        public string HierarchyPath;
        public int Id;
    }

    private static void ScanSingleScene(
        Scene scene,
        string scenePath,
        int enabledIndex,
        List<EditorBuildSettingsScene> enabledScenes,
        HashSet<string> enabledNamesExact,
        Dictionary<string, string> enabledNamesIgnoreCase,
        Dictionary<int, List<AtomPlacement>> atomsByNote,
        PreflightReport report)
    {
        string sceneName = scene.name;

        // 4. Missing Scripts & Unnamed Layers in scene
        CheckSceneMissingScriptsAndLayers(scene, scenePath, sceneName, report);

        // Inspect LevelManager(s) for transition graph & playable-level status
        LevelManager[] levelManagers = Object.FindObjectsByType<LevelManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        bool isPlayableLevel = IsPlayableLevelScene(scenePath, sceneName, levelManagers);

        // 1b. Scene Transition Graph
        for (int i = 0; i < levelManagers.Length; i++)
        {
            LevelManager lm = levelManagers[i];
            string hPath = HierarchyPath(lm.transform);
            string nextName = lm.NextSceneName;

            if (string.IsNullOrEmpty(nextName))
            {
                if (enabledIndex + 1 < enabledScenes.Count)
                {
                    string resolved = Path.GetFileNameWithoutExtension(enabledScenes[enabledIndex + 1].path);
                    report.Add(Category.BuildAndTransitions, Status.Pass,
                        $"[{sceneName}] NextSceneName is empty -> resolves to next Build Settings scene '{resolved}'.",
                        scenePath, null, hPath);
                }
                else
                {
                    report.Add(Category.BuildAndTransitions, Status.Warn,
                        $"[{sceneName}] NextSceneName is empty on the last enabled Build Settings scene (wraps to index 0).",
                        scenePath, null, hPath);
                }
            }
            else if (enabledNamesExact.Contains(nextName))
            {
                report.Add(Category.BuildAndTransitions, Status.Pass,
                    $"[{sceneName}] NextSceneName '{nextName}' matches enabled Build Settings scene.",
                    scenePath, null, hPath);
            }
            else if (enabledNamesIgnoreCase.TryGetValue(nextName, out string exactMatch))
            {
                report.Add(Category.BuildAndTransitions, Status.Fail,
                    $"[{sceneName}] NextSceneName '{nextName}' has case mismatch vs Build Settings '{exactMatch}'.",
                    scenePath, null, hPath);
            }
            else
            {
                report.Add(Category.BuildAndTransitions, Status.Fail,
                    $"[{sceneName}] NextSceneName '{nextName}' does NOT exist in enabled Build Settings scenes.",
                    scenePath, null, hPath);
            }
        }

        // Collect all Atoms across ALL Build Settings scenes (including HUB)
        Atom[] atoms = Object.FindObjectsByType<Atom>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < atoms.Length; i++)
        {
            Atom a = atoms[i];
            string hPath = HierarchyPath(a.transform);
            if (a.NoteNumber <= 0 || a.NoteNumber > 30)
            {
                report.Add(Category.CollectiblesAndStars, Status.Fail,
                    $"[{sceneName}] Atom '{a.name}' has invalid NoteNumber {a.NoteNumber} (must be 1..30).",
                    scenePath, null, hPath);
            }

            if (!atomsByNote.TryGetValue(a.NoteNumber, out List<AtomPlacement> list))
            {
                list = new List<AtomPlacement>();
                atomsByNote[a.NoteNumber] = list;
            }
            list.Add(new AtomPlacement
            {
                ScenePath = scenePath,
                SceneName = sceneName,
                ObjectName = a.name,
                HierarchyPath = hPath,
                Id = a.Id
            });
        }

        if (!isPlayableLevel)
            return;

        // 2. Run ElementoLevelValidator on playable level
        RunValidatorForScene(scenePath, sceneName, report);

        // 3b. Diamonds & Star Times for non-tutorial levels
        bool isTutorial = (levelManagers.Length > 0 && !levelManagers[0].EnableStars)
                          || sceneName.IndexOf("Tutorial", StringComparison.OrdinalIgnoreCase) >= 0
                          || sceneName.StartsWith("W0_", StringComparison.OrdinalIgnoreCase);

        if (!isTutorial)
        {
            Diamond[] diamonds = Object.FindObjectsByType<Diamond>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var seenIds = new HashSet<int>();
            bool diamondFail = false;

            if (diamonds.Length != Diamond.PerLevel)
            {
                diamondFail = true;
                report.Add(Category.CollectiblesAndStars, Status.Fail,
                    $"[{sceneName}] Has {diamonds.Length} Diamond(s) (expected exactly {Diamond.PerLevel}).",
                    scenePath, null, diamonds.Length > 0 ? HierarchyPath(diamonds[0].transform) : null);
            }

            for (int i = 0; i < diamonds.Length; i++)
            {
                Diamond d = diamonds[i];
                if (d.Id < 0 || d.Id >= Diamond.PerLevel)
                {
                    diamondFail = true;
                    report.Add(Category.CollectiblesAndStars, Status.Fail,
                        $"[{sceneName}] Diamond '{d.name}' has invalid Id {d.Id} (expected 0, 1, or 2).",
                        scenePath, null, HierarchyPath(d.transform));
                }
                else if (!seenIds.Add(d.Id))
                {
                    diamondFail = true;
                    report.Add(Category.CollectiblesAndStars, Status.Fail,
                        $"[{sceneName}] Duplicate Diamond Id {d.Id} on '{d.name}'.",
                        scenePath, null, HierarchyPath(d.transform));
                }
            }

            if (levelManagers.Length == 0)
            {
                report.Add(Category.CollectiblesAndStars, Status.Fail,
                    $"[{sceneName}] Missing LevelManager (cannot verify Star Times).",
                    scenePath);
            }
            else
            {
                LevelManager lm = levelManagers[0];
                string lmPath = HierarchyPath(lm.transform);
                bool starFail = false;

                if (!lm.EnableStars)
                {
                    starFail = true;
                    report.Add(Category.CollectiblesAndStars, Status.Warn,
                        $"[{sceneName}] Non-tutorial level has EnableStars = false.",
                        scenePath, null, lmPath);
                }

                if (!(lm.ThreeStarTime > 0f && lm.ThreeStarTime < lm.TwoStarTime && lm.TwoStarTime < lm.OneStarTime))
                {
                    starFail = true;
                    report.Add(Category.CollectiblesAndStars, Status.Fail,
                        $"[{sceneName}] Invalid Star Times (require 0 < 3★ < 2★ < 1★): 3★={lm.ThreeStarTime:0.##}, 2★={lm.TwoStarTime:0.##}, 1★={lm.OneStarTime:0.##}.",
                        scenePath, null, lmPath);
                }

                if (!diamondFail && !starFail)
                {
                    report.Add(Category.CollectiblesAndStars, Status.Pass,
                        $"[{sceneName}] 3 Diamonds [0,1,2] & Star Times OK (3★={lm.ThreeStarTime:0.##}s < 2★={lm.TwoStarTime:0.##}s < 1★={lm.OneStarTime:0.##}s).",
                        scenePath, null, lmPath);
                }
            }
        }
        else
        {
            report.Add(Category.CollectiblesAndStars, Status.Pass,
                $"[{sceneName}] Tutorial level (Star Times / 3-Diamond rule waived).",
                scenePath);
        }
    }

    private static bool IsPlayableLevelScene(string scenePath, string sceneName, LevelManager[] levelManagers)
    {
        if (sceneName.IndexOf("CINE", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;

        if (levelManagers != null && levelManagers.Length > 0)
            return true;

        if (sceneName.Equals("W0_Tutorial", StringComparison.OrdinalIgnoreCase))
            return true;

        if (Regex.IsMatch(sceneName, @"^W\d+_L\d+", RegexOptions.IgnoreCase))
            return true;

        return false;
    }

    private static void RunValidatorForScene(string scenePath, string sceneName, PreflightReport report)
    {
        var valErrors = new List<string>();
        var valWarnings = new List<string>();

        void CaptureLog(string condition, string stackTrace, LogType type)
        {
            if (string.IsNullOrEmpty(condition) || !condition.StartsWith("[Validate] ", StringComparison.Ordinal))
                return;
            if (condition.StartsWith("[Validate] Scene:", StringComparison.Ordinal) ||
                condition.StartsWith("[Validate] Done:", StringComparison.Ordinal))
                return;

            string trimmed = condition.Substring("[Validate] ".Length);
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
                valErrors.Add(trimmed);
            else if (type == LogType.Warning)
                valWarnings.Add(trimmed);
        }

        Application.logMessageReceived += CaptureLog;
        try
        {
            ElementoLevelValidator.Run();
        }
        finally
        {
            Application.logMessageReceived -= CaptureLog;
        }

        if (valErrors.Count == 0 && valWarnings.Count == 0)
        {
            report.Add(Category.LevelValidator, Status.Pass,
                $"[{sceneName}] 0 errors, 0 warnings.",
                scenePath);
            return;
        }

        Status status = valErrors.Count > 0 ? Status.Fail : Status.Warn;
        var details = new StringBuilder();
        details.Append($"[{sceneName}] {valErrors.Count} error(s), {valWarnings.Count} warning(s)");

        int shown = 0;
        for (int i = 0; i < valErrors.Count && shown < 5; i++, shown++)
            details.Append(" | ERR: ").Append(valErrors[i]);
        for (int i = 0; i < valWarnings.Count && shown < 5; i++, shown++)
            details.Append(" | WARN: ").Append(valWarnings[i]);
        int remaining = (valErrors.Count + valWarnings.Count) - shown;
        if (remaining > 0)
            details.Append($" (+{remaining} more)");

        report.Add(Category.LevelValidator, status, details.ToString(), scenePath);
    }

    private static void CheckGlobalAtoms(Dictionary<int, List<AtomPlacement>> atomsByNote, PreflightReport report)
    {
        int totalAtoms = 0;
        int dupGroups = 0;

        foreach (KeyValuePair<int, List<AtomPlacement>> kv in atomsByNote)
        {
            totalAtoms += kv.Value.Count;
            if (kv.Key <= 0 || kv.Key > 30) continue; // already flagged per-scene
            if (kv.Value.Count <= 1) continue;

            dupGroups++;
            var sb = new StringBuilder();
            sb.Append($"Duplicate Atom.NoteNumber {kv.Key} across {kv.Value.Count} placements: ");
            for (int i = 0; i < kv.Value.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(kv.Value[i].SceneName).Append("/").Append(kv.Value[i].ObjectName);
            }

            AtomPlacement first = kv.Value[0];
            report.Add(Category.CollectiblesAndStars, Status.Fail, sb.ToString(), first.ScenePath, null, first.HierarchyPath);
        }

        if (dupGroups == 0)
        {
            report.Add(Category.CollectiblesAndStars, Status.Pass,
                $"Global Atom uniqueness OK ({totalAtoms} Atom(s) scanned across Build Settings scenes, 0 duplicate NoteNumbers).");
        }
    }

    private static void CheckSceneMissingScriptsAndLayers(Scene scene, string scenePath, string sceneName, PreflightReport report)
    {
        int missingObjects = 0;
        int missingScriptsTotal = 0;
        var unnamedCounts = new Dictionary<int, int>();
        var unnamedFirstPath = new Dictionary<int, string>();
        var unnamedFirstName = new Dictionary<int, string>();

        GameObject[] roots = scene.GetRootGameObjects();
        for (int r = 0; r < roots.Length; r++)
        {
            Transform[] transforms = roots[r].GetComponentsInChildren<Transform>(true);
            for (int t = 0; t < transforms.Length; t++)
            {
                GameObject go = transforms[t].gameObject;
                int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                if (missing > 0)
                {
                    missingObjects++;
                    missingScriptsTotal += missing;
                    report.Add(Category.MissingScriptsAndLayers, Status.Fail,
                        $"[{sceneName}] Missing Script ({missing}) on '{go.name}'.",
                        scenePath, null, HierarchyPath(go.transform));
                }

                int layer = go.layer;
                if (string.IsNullOrEmpty(LayerMask.LayerToName(layer)))
                {
                    if (!unnamedCounts.ContainsKey(layer))
                    {
                        unnamedCounts[layer] = 0;
                        unnamedFirstPath[layer] = HierarchyPath(go.transform);
                        unnamedFirstName[layer] = go.name;
                    }
                    unnamedCounts[layer]++;
                }
            }
        }

        foreach (KeyValuePair<int, int> kv in unnamedCounts)
        {
            report.Add(Category.MissingScriptsAndLayers, Status.Fail,
                $"[{sceneName}] {kv.Value} object(s) on unnamed Layer {kv.Key} (first: '{unnamedFirstName[kv.Key]}').",
                scenePath, null, unnamedFirstPath[kv.Key]);
        }

        if (missingObjects == 0 && unnamedCounts.Count == 0)
        {
            report.Add(Category.MissingScriptsAndLayers, Status.Pass,
                $"[{sceneName}] 0 missing scripts, 0 unnamed layers.",
                scenePath);
        }
    }

    // ==================================================================
    // 5. CORE PREFAB, MATERIAL & AUDIO SANITY
    // ==================================================================
    private static void CheckLevelCorePrefab(PreflightReport report)
    {
        string path = FindAssetPath(LevelCoreDefaultPath, "LevelCore t:Prefab", "LevelCore.prefab");
        if (string.IsNullOrEmpty(path))
        {
            report.Add(Category.CoreAssetsSanity, Status.Fail, "LevelCore.prefab not found.");
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            report.Add(Category.CoreAssetsSanity, Status.Fail, $"Failed to load '{path}'.", null, path);
            return;
        }

        bool anyIssue = false;

        // Missing scripts & unnamed layers inside LevelCore.prefab
        Transform[] transforms = prefab.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < transforms.Length; i++)
        {
            GameObject go = transforms[i].gameObject;
            int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            if (missing > 0)
            {
                anyIssue = true;
                report.Add(Category.MissingScriptsAndLayers, Status.Fail,
                    $"[LevelCore.prefab] Missing Script ({missing}) on '{HierarchyPath(go.transform)}'.",
                    null, path);
            }

            int layer = go.layer;
            if (string.IsNullOrEmpty(LayerMask.LayerToName(layer)))
            {
                anyIssue = true;
                report.Add(Category.MissingScriptsAndLayers, Status.Fail,
                    $"[LevelCore.prefab] Object '{HierarchyPath(go.transform)}' is on unnamed Layer {layer}.",
                    null, path);
            }
        }

        // Duplicate direct child names (e.g. duplicate Vfx or PowerCard)
        var childNames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < prefab.transform.childCount; i++)
        {
            string childName = prefab.transform.GetChild(i).name;
            childNames.TryGetValue(childName, out int c);
            childNames[childName] = c + 1;
        }
        foreach (KeyValuePair<string, int> kv in childNames)
        {
            if (kv.Value > 1)
            {
                anyIssue = true;
                report.Add(Category.CoreAssetsSanity, Status.Fail,
                    $"[LevelCore.prefab] Duplicate top-level child '{kv.Key}' (x{kv.Value}).",
                    null, path);
            }
        }

        // Duplicate manager MonoBehaviours
        anyIssue |= CheckUniqueComponent<Vfx>(prefab, path, "Vfx", report);
        anyIssue |= CheckUniqueComponent<Sfx>(prefab, path, "Sfx", report);
        anyIssue |= CheckUniqueComponent<RespawnManager>(prefab, path, "RespawnManager", report);
        anyIssue |= CheckUniqueComponent<LevelManager>(prefab, path, "LevelManager", report);
        anyIssue |= CheckUniqueComponent<PowerCard>(prefab, path, "PowerCard", report);
        anyIssue |= CheckUniqueComponent<LevelHUD>(prefab, path, "LevelHUD", report);
        anyIssue |= CheckUniqueComponent<LevelEndCard>(prefab, path, "LevelEndCard", report);
        anyIssue |= CheckUniqueComponent<CabinetMenu>(prefab, path, "CabinetMenu", report);
        anyIssue |= CheckUniqueComponent<SystemAlertCard>(prefab, path, "SystemAlertCard", report);
        anyIssue |= CheckUniqueComponent<Elemento.Audio.ElementoMusicEngine>(prefab, path, "ElementoMusicEngine", report);

        if (!anyIssue)
        {
            report.Add(Category.CoreAssetsSanity, Status.Pass,
                $"LevelCore.prefab OK ({prefab.transform.childCount} children, 0 duplicate managers, 0 missing scripts).",
                null, path);
        }
    }

    private static bool CheckUniqueComponent<T>(GameObject root, string assetPath, string label, PreflightReport report) where T : Component
    {
        T[] found = root.GetComponentsInChildren<T>(true);
        if (found.Length > 1)
        {
            report.Add(Category.CoreAssetsSanity, Status.Fail,
                $"[LevelCore.prefab] Duplicate manager component '{label}' (x{found.Length}).",
                null, assetPath);
            return true;
        }
        return false;
    }

    private static void CheckSfxPrefab(PreflightReport report)
    {
        string path = FindAssetPath(SfxDefaultPath, "Sfx t:Prefab", "Sfx.prefab");
        if (string.IsNullOrEmpty(path))
        {
            report.Add(Category.CoreAssetsSanity, Status.Fail, "Sfx.prefab not found.");
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Sfx sfx = prefab != null ? prefab.GetComponentInChildren<Sfx>(true) : null;
        if (sfx == null)
        {
            report.Add(Category.CoreAssetsSanity, Status.Fail, $"No Sfx component found on '{path}'.", null, path);
            return;
        }

        bool anyFail = false;
        var counts = new Dictionary<SfxType, int>();
        var emptyClipTypes = new List<string>();
        var nullClipSlotTypes = new List<string>();

        if (sfx.Sounds != null)
        {
            for (int i = 0; i < sfx.Sounds.Length; i++)
            {
                SfxEntry entry = sfx.Sounds[i];
                if (entry == null)
                {
                    anyFail = true;
                    report.Add(Category.CoreAssetsSanity, Status.Fail, $"[Sfx.prefab] Sounds[{i}] is null.", null, path);
                    continue;
                }

                counts.TryGetValue(entry.Type, out int c);
                counts[entry.Type] = c + 1;

                if (entry.Clips == null || entry.Clips.Length == 0)
                {
                    emptyClipTypes.Add(entry.Type.ToString());
                }
                else
                {
                    int nullSlots = 0;
                    for (int k = 0; k < entry.Clips.Length; k++)
                    {
                        if (entry.Clips[k] == null) nullSlots++;
                    }
                    if (nullSlots > 0)
                        nullClipSlotTypes.Add($"{entry.Type} ({nullSlots}/{entry.Clips.Length} null)");
                }
            }
        }

        foreach (KeyValuePair<SfxType, int> kv in counts)
        {
            if (kv.Value > 1)
            {
                anyFail = true;
                report.Add(Category.CoreAssetsSanity, Status.Fail,
                    $"[Sfx.prefab] Duplicate SfxType '{kv.Key}' (x{kv.Value}).",
                    null, path);
            }
        }

        if (nullClipSlotTypes.Count > 0)
        {
            anyFail = true;
            report.Add(Category.CoreAssetsSanity, Status.Fail,
                $"[Sfx.prefab] Null AudioClip slot(s) inside populated entries: {string.Join(", ", nullClipSlotTypes)}.",
                null, path);
        }

        var missingEnumTypes = new List<string>();
        foreach (SfxType t in Enum.GetValues(typeof(SfxType)))
        {
            if (!counts.ContainsKey(t))
                missingEnumTypes.Add(t.ToString());
        }

        if (missingEnumTypes.Count > 0)
        {
            report.Add(Category.CoreAssetsSanity, Status.Warn,
                $"[Sfx.prefab] Missing SfxType entries ({missingEnumTypes.Count}): {string.Join(", ", missingEnumTypes)}.",
                null, path);
        }

        if (emptyClipTypes.Count > 0)
        {
            report.Add(Category.CoreAssetsSanity, Status.Warn,
                $"[Sfx.prefab] {emptyClipTypes.Count} SfxType(s) have 0 AudioClips (rely on FallbackOf): {string.Join(", ", emptyClipTypes)}.",
                null, path);
        }

        if (!anyFail && missingEnumTypes.Count == 0 && emptyClipTypes.Count == 0)
        {
            report.Add(Category.CoreAssetsSanity, Status.Pass,
                $"Sfx.prefab OK ({counts.Count} unique SfxTypes, all AudioClips assigned).",
                null, path);
        }
    }

    private static void CheckMaterials(PreflightReport report)
    {
        if (!AssetDatabase.IsValidFolder(MaterialsRoot))
        {
            report.Add(Category.CoreAssetsSanity, Status.Warn, $"Folder '{MaterialsRoot}' not found.");
            return;
        }

        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { MaterialsRoot });
        int checkedCount = 0;
        int issueCount = 0;

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (string.IsNullOrEmpty(path) || LegacySegmentRegex.IsMatch(path)) continue;
            checkedCount++;

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null || mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader")
            {
                issueCount++;
                report.Add(Category.CoreAssetsSanity, Status.Fail,
                    $"[Material] '{path}' has missing or error shader.",
                    null, path);
                continue;
            }

            string shaderPath = AssetDatabase.GetAssetPath(mat.shader);
            if ((!string.IsNullOrEmpty(shaderPath) && LegacySegmentRegex.IsMatch(shaderPath)) ||
                mat.shader.name.IndexOf("Legacy", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                issueCount++;
                report.Add(Category.CoreAssetsSanity, Status.Fail,
                    $"[Material] '{path}' references Legacy shader '{mat.shader.name}' ('{shaderPath}').",
                    null, path);
            }

            if ((mat.isVariant && mat.parent == null) || (mat.parent == null && HasDanglingParentGuidInYaml(projectRoot, path)))
            {
                issueCount++;
                report.Add(Category.CoreAssetsSanity, Status.Fail,
                    $"[Material] '{path}' has a broken Material Variant parent.",
                    null, path);
            }
            else if (mat.parent != null)
            {
                string parentPath = AssetDatabase.GetAssetPath(mat.parent);
                if (!string.IsNullOrEmpty(parentPath) && LegacySegmentRegex.IsMatch(parentPath))
                {
                    issueCount++;
                    report.Add(Category.CoreAssetsSanity, Status.Warn,
                        $"[Material] '{path}' inherits from Legacy Material Variant parent '{parentPath}'.",
                        null, path);
                }
            }
        }

        if (issueCount == 0)
        {
            report.Add(Category.CoreAssetsSanity, Status.Pass,
                $"Materials OK ({checkedCount} materials under '{MaterialsRoot}' checked, 0 Legacy shaders or broken variants).");
        }
    }

    private static void CheckVolumeProfiles(PreflightReport report)
    {
        if (!AssetDatabase.IsValidFolder(SettingsRoot))
        {
            report.Add(Category.CoreAssetsSanity, Status.Warn, $"Folder '{SettingsRoot}' not found.");
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:VolumeProfile", new[] { SettingsRoot });
        int checkedCount = 0;
        int issueCount = 0;

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (string.IsNullOrEmpty(path) || LegacySegmentRegex.IsMatch(path)) continue;
            checkedCount++;

            VolumeProfile vp = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (vp == null)
            {
                issueCount++;
                report.Add(Category.CoreAssetsSanity, Status.Fail,
                    $"[VolumeProfile] Failed to load '{path}'.",
                    null, path);
                continue;
            }

            if (vp.components == null || vp.components.Count == 0)
            {
                issueCount++;
                report.Add(Category.CoreAssetsSanity, Status.Fail,
                    $"[VolumeProfile] '{path}' is empty (0 overrides).",
                    null, path);
                continue;
            }

            int nullComps = 0;
            for (int c = 0; c < vp.components.Count; c++)
            {
                if (vp.components[c] == null) nullComps++;
            }
            if (nullComps > 0)
            {
                issueCount++;
                report.Add(Category.CoreAssetsSanity, Status.Warn,
                    $"[VolumeProfile] '{path}' contains {nullComps} missing/null VolumeComponent(s).",
                    null, path);
            }
        }

        if (issueCount == 0)
        {
            report.Add(Category.CoreAssetsSanity, Status.Pass,
                $"VolumeProfiles OK ({checkedCount} profiles under '{SettingsRoot}' checked, 0 empty profiles).");
        }
    }

    // ==================================================================
    // HELPERS
    // ==================================================================
    private static string FindAssetPath(string preferredPath, string filter, string exactFileName)
    {
        if (File.Exists(preferredPath))
            return preferredPath;

        string[] guids = AssetDatabase.FindAssets(filter);
        for (int i = 0; i < guids.Length; i++)
        {
            string p = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (!LegacySegmentRegex.IsMatch(p) &&
                string.Equals(Path.GetFileName(p), exactFileName, StringComparison.OrdinalIgnoreCase))
                return p;
        }
        return null;
    }

    private static bool HasDanglingParentGuidInYaml(string projectRoot, string assetPath)
    {
        try
        {
            string fullPath = Path.Combine(projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullPath)) return false;
            foreach (string line in File.ReadLines(fullPath))
            {
                if (line.IndexOf("m_Parent:", StringComparison.Ordinal) >= 0)
                    return line.IndexOf("guid:", StringComparison.Ordinal) >= 0;
            }
        }
        catch
        {
            // Best-effort read-only inspection.
        }
        return false;
    }

    private static string HierarchyPath(Transform t)
    {
        if (t == null) return string.Empty;
        var sb = new StringBuilder(t.name);
        Transform cur = t.parent;
        while (cur != null)
        {
            sb.Insert(0, '/');
            sb.Insert(0, cur.name);
            cur = cur.parent;
        }
        return sb.ToString();
    }

    private static GameObject FindByHierarchyPath(Scene scene, string hierarchyPath)
    {
        if (!scene.IsValid() || string.IsNullOrEmpty(hierarchyPath)) return null;
        string[] parts = hierarchyPath.Split('/');
        if (parts.Length == 0) return null;

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i].name != parts[0]) continue;
            Transform cur = roots[i].transform;
            bool ok = true;
            for (int p = 1; p < parts.Length; p++)
            {
                cur = cur.Find(parts[p]);
                if (cur == null) { ok = false; break; }
            }
            if (ok) return cur.gameObject;
        }
        return null;
    }

    private static string FormatMarkdownReport(PreflightReport report, bool includePassDetails)
    {
        var sb = new StringBuilder(8192);
        sb.AppendLine("# FELLOWSHIP PRE-FLIGHT REPORT");
        sb.AppendLine();
        sb.AppendLine($"- **Timestamp:** {report.Timestamp}");
        if (report.Aborted)
        {
            sb.AppendLine($"- **Status:** ABORTED — {report.AbortReason}");
            return sb.ToString();
        }

        sb.AppendLine($"- **Summary:** FAIL: {report.FailCount} | WARN: {report.WarnCount} | PASS: {report.PassCount}");
        sb.AppendLine($"- **Duration:** {report.ElapsedSeconds:0.00} s");
        sb.AppendLine($"- **Restored Scene:** `{report.RestoredScenePath}` (isDirty = {report.RestoredSceneDirty})");
        sb.AppendLine();

        AppendSection(sb, report, Category.BuildAndTransitions, "1. Build Settings & Scene Transition Graph", includePassDetails);
        AppendSection(sb, report, Category.LevelValidator, "2. All-Levels ElementoLevelValidator Rollup", includePassDetails);
        AppendSection(sb, report, Category.CollectiblesAndStars, "3. Global Cross-Scene Uniqueness & Collectibles", includePassDetails);
        AppendSection(sb, report, Category.MissingScriptsAndLayers, "4. Missing Scripts & Unnamed Layers", includePassDetails);
        AppendSection(sb, report, Category.CoreAssetsSanity, "5. Core Prefab, Material & Audio Sanity", includePassDetails);

        return sb.ToString();
    }

    private static void AppendSection(StringBuilder sb, PreflightReport report, Category group, string title, bool includePassDetails)
    {
        sb.AppendLine($"## {title}");
        int shown = 0;
        int passCount = 0;
        for (int i = 0; i < report.Findings.Count; i++)
        {
            Finding f = report.Findings[i];
            if (f.Group != group) continue;
            if (f.Level == Status.Pass)
            {
                passCount++;
                if (!includePassDetails) continue;
            }
            string tag = f.Level == Status.Fail ? "FAIL" : (f.Level == Status.Warn ? "WARN" : "PASS");
            sb.AppendLine($"- **[{tag}]** {f.Message}");
            shown++;
        }
        if (shown == 0)
            sb.AppendLine($"- (0 issues; {passCount} PASS)");
        sb.AppendLine();
    }
}
#endif
