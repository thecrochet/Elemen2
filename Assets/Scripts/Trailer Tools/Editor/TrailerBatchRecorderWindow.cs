#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Elemento.TrailerTools;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace Elemento.TrailerTools.Editor
{
    public enum BatchResolutionPreset
    {
        FullHD_1920x1080 = 0,
        UHD4K_3840x2160 = 1
    }

    public class TrailerBatchRecorderWindow : EditorWindow
    {
        private const string DefaultBuildProfilePath = "Assets/Settings/Build Profiles/Web Demo - Desktop - Release.asset";
        private const string FallbackBuildProfilePath = "Assets/Settings/Build Profiles/EKA_WEB.asset";
        private const string DefaultOutputFolder = "Recordings/Trailer/";
        private const string PrefPrefix = "Elemento.TrailerTools.Window.";

        [Serializable]
        private class ClipEntry
        {
            public string filePath;
            public string suffix;
            public string clipName;
            public float duration;
            public bool hasPlayer = true;
            public float clipStartTime;
            public float clipDuration;
            public bool selected;
        }

        [Serializable]
        private class SceneEntry
        {
            public string scenePath;
            public string sceneName;
            public bool enabledInProfile;
            public bool selected;
            public bool hasSlot1;
            public bool hasSlot2;
            public RunInfo run1;
            public RunInfo run2;
            public RunStatus status1;
            public RunStatus status2;

            // chip times written in the level (0 = not found)
            public bool hasStarTimes;
            public float star3;
            public float star2;
            public float star1;
            public List<ClipEntry> clips = new List<ClipEntry>();
        }

        private BuildProfile _buildProfile;
        private bool _recordSlot1Diamonds = true;
        private bool _recordSlot2Fast = true;
        private BatchResolutionPreset _resolution = BatchResolutionPreset.FullHD_1920x1080;
        private float _frameRate = 60f;
        private int _preRollFrames = 2;
        private float _postRollSeconds = 0.75f;
        private bool _captureEndCardAnimation = true;
        private float _endCardHoldSeconds = 4.0f;
        private bool _clearLevelRecordsBeforeEachLevel;
        private bool _captureAudio = true;
        private string _outputFolder = DefaultOutputFolder;

        private readonly List<SceneEntry> _scenes = new List<SceneEntry>();
        private readonly Dictionary<string, bool> _selectionCache = new Dictionary<string, bool>();
        private readonly Dictionary<string, bool> _clipSelectionCache = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private string _renamingClipPath;
        private string _renameDraft = string.Empty;
        private Vector2 _scrollPos;
        private double _lastStatusRefresh;
        private float _allowedDriftSeconds = 0.5f;
        private bool _showKeys;
        private bool _showStarTimes;
        private bool _showLog;
        private Vector2 _logScroll;
        private Vector2 _starScroll;
        private List<RunLogLine> _log = new List<RunLogLine>();
        private int _oldFolderFiles;

        [MenuItem("Elemento/Trailer Batch Recorder")]
        public static void OpenWindow()
        {
            TrailerBatchRecorderWindow window = GetWindow<TrailerBatchRecorderWindow>("Trailer Batch Recorder");
            window.minSize = new Vector2(720f, 520f);
            window.Show();
        }

        private void OnEnable()
        {
            TrailerKeys.Load();
            LoadPreferences();
            if (_buildProfile == null)
            {
                _buildProfile = AssetDatabase.LoadAssetAtPath<BuildProfile>(DefaultBuildProfilePath)
                    ?? AssetDatabase.LoadAssetAtPath<BuildProfile>(FallbackBuildProfilePath);
            }

            RefreshSceneList();
            EditorApplication.update += OnWindowUpdate;
            EditorApplication.playModeStateChanged += OnWindowPlayModeChanged;
            EditorSceneManager.activeSceneChangedInEditMode += OnActiveSceneChanged;
        }

        private void OnDisable()
        {
            SavePreferences();
            EditorApplication.update -= OnWindowUpdate;
            EditorApplication.playModeStateChanged -= OnWindowPlayModeChanged;
            EditorSceneManager.activeSceneChangedInEditMode -= OnActiveSceneChanged;
        }

        private void OnWindowPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
                RefreshSceneList();

            Repaint();
        }

        private void OnActiveSceneChanged(Scene prev, Scene next)
        {
            Repaint();
        }

        private void OnWindowUpdate()
        {
            if (TrailerBatchCoordinator.IsBatchActive && EditorApplication.timeSinceStartup - _lastStatusRefresh > 0.15)
            {
                _lastStatusRefresh = EditorApplication.timeSinceStartup;
                Repaint();
            }
        }

        private void LoadPreferences()
        {
            string profilePath = EditorPrefs.GetString(PrefPrefix + "BuildProfilePath", DefaultBuildProfilePath);
            if (!string.IsNullOrEmpty(profilePath))
                _buildProfile = AssetDatabase.LoadAssetAtPath<BuildProfile>(profilePath);

            if (_buildProfile == null)
            {
                _buildProfile = AssetDatabase.LoadAssetAtPath<BuildProfile>(DefaultBuildProfilePath)
                    ?? AssetDatabase.LoadAssetAtPath<BuildProfile>(FallbackBuildProfilePath);
            }

            _recordSlot1Diamonds = EditorPrefs.GetBool(PrefPrefix + "RecordSlot1Diamonds", true);
            _recordSlot2Fast = EditorPrefs.GetBool(PrefPrefix + "RecordSlot2Fast", true);
            _resolution = (BatchResolutionPreset)EditorPrefs.GetInt(PrefPrefix + "Resolution", (int)BatchResolutionPreset.FullHD_1920x1080);
            _frameRate = Mathf.Max(1f, EditorPrefs.GetFloat(PrefPrefix + "FrameRate", 60f));
            _preRollFrames = Mathf.Max(0, EditorPrefs.GetInt(PrefPrefix + "PreRollFrames", 2));
            _postRollSeconds = Mathf.Max(0f, EditorPrefs.GetFloat(PrefPrefix + "PostRollSeconds", 0.75f));
            _captureEndCardAnimation = EditorPrefs.GetBool(PrefPrefix + "CaptureEndCardAnimation", true);
            _endCardHoldSeconds = Mathf.Max(0f, EditorPrefs.GetFloat(PrefPrefix + "EndCardHoldSeconds", 4.0f));
            _clearLevelRecordsBeforeEachLevel = EditorPrefs.GetBool(
                PrefPrefix + "ClearLevelRecordsBeforeEachLevel",
                EditorPrefs.GetBool(PrefPrefix + "ClearPrefsBeforeEachScene", false));
            _allowedDriftSeconds = Mathf.Max(0.1f, EditorPrefs.GetFloat(PrefPrefix + "AllowedDriftSeconds", 0.5f));
            _captureAudio = EditorPrefs.GetBool(PrefPrefix + "CaptureAudio", true);
            _outputFolder = EditorPrefs.GetString(PrefPrefix + "OutputFolder", DefaultOutputFolder);

            string cachedSelection = EditorPrefs.GetString(PrefPrefix + "SelectedPaths", string.Empty);
            _selectionCache.Clear();
            if (!string.IsNullOrEmpty(cachedSelection))
            {
                string[] parts = cachedSelection.Split('|');
                for (int i = 0; i < parts.Length; i++)
                {
                    if (!string.IsNullOrEmpty(parts[i]))
                        _selectionCache[parts[i]] = true;
                }
            }

            string cachedClips = EditorPrefs.GetString(PrefPrefix + "SelectedClips", string.Empty);
            _clipSelectionCache.Clear();
            if (!string.IsNullOrEmpty(cachedClips))
            {
                string[] parts = cachedClips.Split('|');
                for (int i = 0; i < parts.Length; i++)
                {
                    if (!string.IsNullOrEmpty(parts[i]))
                        _clipSelectionCache[parts[i]] = true;
                }
            }
        }

        private void SavePreferences()
        {
            string profilePath = _buildProfile != null ? AssetDatabase.GetAssetPath(_buildProfile) : string.Empty;
            EditorPrefs.SetString(PrefPrefix + "BuildProfilePath", profilePath);
            EditorPrefs.SetBool(PrefPrefix + "RecordSlot1Diamonds", _recordSlot1Diamonds);
            EditorPrefs.SetBool(PrefPrefix + "RecordSlot2Fast", _recordSlot2Fast);
            EditorPrefs.SetInt(PrefPrefix + "Resolution", (int)_resolution);
            EditorPrefs.SetFloat(PrefPrefix + "FrameRate", _frameRate);
            EditorPrefs.SetInt(PrefPrefix + "PreRollFrames", _preRollFrames);
            EditorPrefs.SetFloat(PrefPrefix + "PostRollSeconds", _postRollSeconds);
            EditorPrefs.SetBool(PrefPrefix + "CaptureEndCardAnimation", _captureEndCardAnimation);
            EditorPrefs.SetFloat(PrefPrefix + "EndCardHoldSeconds", _endCardHoldSeconds);
            EditorPrefs.SetBool(PrefPrefix + "ClearLevelRecordsBeforeEachLevel", _clearLevelRecordsBeforeEachLevel);
            EditorPrefs.SetFloat(PrefPrefix + "AllowedDriftSeconds", _allowedDriftSeconds);
            EditorPrefs.SetBool(PrefPrefix + "CaptureAudio", _captureAudio);
            EditorPrefs.SetString(PrefPrefix + "OutputFolder", _outputFolder);

            List<string> selectedPaths = new List<string>();
            foreach (KeyValuePair<string, bool> kv in _selectionCache)
            {
                if (kv.Value)
                    selectedPaths.Add(kv.Key);
            }
            EditorPrefs.SetString(PrefPrefix + "SelectedPaths", string.Join("|", selectedPaths));

            List<string> selectedClips = new List<string>();
            foreach (KeyValuePair<string, bool> kv in _clipSelectionCache)
            {
                if (kv.Value)
                    selectedClips.Add(kv.Key);
            }
            EditorPrefs.SetString(PrefPrefix + "SelectedClips", string.Join("|", selectedClips));
        }

        private void RefreshSceneList()
        {
            for (int i = 0; i < _scenes.Count; i++)
            {
                _selectionCache[_scenes[i].scenePath] = _scenes[i].selected;
                for (int c = 0; c < _scenes[i].clips.Count; c++)
                    _clipSelectionCache[Path.GetFileName(_scenes[i].clips[c].filePath)] = _scenes[i].clips[c].selected;
            }

            _scenes.Clear();
            _log = TrailerRunLibrary.ReadLog(200);
            _oldFolderFiles = Directory.Exists(TrailerRunLibrary.OldFolder)
                ? Directory.GetFiles(TrailerRunLibrary.OldFolder, "*.json").Length
                : 0;

            if (_buildProfile == null)
                return;

            SerializedObject so = new SerializedObject(_buildProfile);
            SerializedProperty scenesProp = so.FindProperty("m_Scenes");
            if (scenesProp == null || !scenesProp.isArray)
                return;

            for (int i = 0; i < scenesProp.arraySize; i++)
            {
                SerializedProperty elem = scenesProp.GetArrayElementAtIndex(i);
                SerializedProperty pathProp = elem.FindPropertyRelative("m_path") ?? elem.FindPropertyRelative("m_Path");
                SerializedProperty enabledProp = elem.FindPropertyRelative("m_enabled") ?? elem.FindPropertyRelative("m_Enabled");

                string scenePath = pathProp != null ? pathProp.stringValue : string.Empty;
                if (string.IsNullOrEmpty(scenePath))
                    continue;

                bool enabled = enabledProp == null || enabledProp.boolValue;
                string sceneName = Path.GetFileNameWithoutExtension(scenePath);
                bool hasSlot1 = TrailerReplayManager.HasReplay(sceneName, 1);
                bool hasSlot2 = TrailerReplayManager.HasReplay(sceneName, 2);
                string path1 = TrailerReplayManager.GetReplayPath(sceneName, 1);
                string path2 = TrailerReplayManager.GetReplayPath(sceneName, 2);

                _selectionCache.TryGetValue(scenePath, out bool wasSelected);

                List<ReplayClipInfo> diskClips = TrailerReplayManager.GetClipFiles(sceneName);
                List<ClipEntry> clipEntries = new List<ClipEntry>(diskClips.Count);
                for (int c = 0; c < diskClips.Count; c++)
                {
                    ReplayClipInfo info = diskClips[c];
                    string key = Path.GetFileName(info.filePath);
                    _clipSelectionCache.TryGetValue(key, out bool clipSelected);
                    clipEntries.Add(new ClipEntry
                    {
                        filePath = info.filePath,
                        suffix = info.suffix,
                        clipName = info.clipName,
                        duration = info.durationSeconds,
                        hasPlayer = info.hasPlayer,
                        clipStartTime = info.clipStartTime,
                        clipDuration = info.clipDuration,
                        selected = clipSelected
                    });
                }

                SceneEntry sceneEntry = new SceneEntry
                {
                    scenePath = scenePath,
                    sceneName = sceneName,
                    enabledInProfile = enabled,
                    selected = wasSelected,
                    hasSlot1 = hasSlot1,
                    hasSlot2 = hasSlot2,
                    run1 = TrailerRunLibrary.GetInfo(path1),
                    run2 = TrailerRunLibrary.GetInfo(path2),
                    status1 = TrailerRunLibrary.GetStatus(path1),
                    status2 = TrailerRunLibrary.GetStatus(path2),
                    clips = clipEntries
                };

                sceneEntry.hasStarTimes = TrailerStarTimes.TryRead(scenePath, out sceneEntry.star3, out sceneEntry.star2, out sceneEntry.star1);
                _scenes.Add(sceneEntry);
            }

            TrailerRunLibrary.SaveIndex();
        }

        private void OnGUI()
        {
            bool batchRunning = TrailerBatchCoordinator.IsBatchActive;

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Elemento Trailer Batch Recorder", EditorStyles.boldLabel);

            using (new EditorGUI.DisabledScope(batchRunning))
            {
                DrawOldFolderSection();
                DrawKeysSection();
                DrawConfigurationSection();
                EditorGUILayout.Space(6f);
                DrawSceneListSection(batchRunning);
                DrawStarTimesSection();
                DrawLogSection();
            }

            EditorGUILayout.Space(6f);
            DrawActionSection(batchRunning);
        }

        // ------------------------------------------------------------------
        // OLD FOLDER (the first version saved the runs inside Assets, so they went in the web build)
        // ------------------------------------------------------------------
        private void DrawOldFolderSection()
        {
            if (_oldFolderFiles <= 0) return;

            EditorGUILayout.HelpBox(
                string.Format(CultureInfo.InvariantCulture, "{0} run file(s) are still in Assets/StreamingAssets. They would go in your builds.", _oldFolderFiles),
                MessageType.Warning);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (!GUILayout.Button("Move them out of Assets...")) return;
            }

            string target = TrailerRunLibrary.Folder;
            if (!EditorUtility.DisplayDialog(
                "Move the runs",
                "This moves " + _oldFolderFiles + " .json file(s)\n\nfrom: " + TrailerRunLibrary.OldFolder + "\nto: " + target
                + "\n\nA file that already exists there is left where it is. The empty folder is then deleted from Assets.",
                "Move",
                "Cancel"))
                return;

            Directory.CreateDirectory(target);
            int left = 0;

            foreach (string file in Directory.GetFiles(TrailerRunLibrary.OldFolder, "*.json"))
            {
                string destination = Path.Combine(target, Path.GetFileName(file));
                if (File.Exists(destination))
                {
                    left++;
                    continue;
                }

                File.Move(file, destination);
                if (File.Exists(file + ".meta"))
                    File.Delete(file + ".meta");
            }

            if (left == 0)
                AssetDatabase.DeleteAsset("Assets/StreamingAssets/TrailerReplays");
            else
                EditorUtility.DisplayDialog("Move the runs", left + " file(s) were not moved: the same name already exists in the new folder. Delete the one you do not want.", "OK");

            AssetDatabase.Refresh();
            RefreshSceneList();
            GUIUtility.ExitGUI();
        }

        // ------------------------------------------------------------------
        // KEYS
        // ------------------------------------------------------------------
        private void DrawKeysSection()
        {
            _showKeys = EditorGUILayout.Foldout(
                _showKeys,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Keys:  {0} diamonds run   |   {1} fast run   |   {2} clip   |   {3} stop   (Shift + key = replay)",
                    TrailerKeys.Diamonds, TrailerKeys.Fast, TrailerKeys.Clip, TrailerKeys.Stop),
                true);

            string conflict = TrailerKeys.FindConflict();
            if (conflict != null)
                EditorGUILayout.HelpBox("Key conflict: " + conflict, MessageType.Warning);

            if (!_showKeys) return;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUI.BeginChangeCheck();
            TrailerKeys.Diamonds = (Key)EditorGUILayout.EnumPopup("Record diamonds run", TrailerKeys.Diamonds);
            TrailerKeys.Fast = (Key)EditorGUILayout.EnumPopup("Record fast run", TrailerKeys.Fast);
            TrailerKeys.Clip = (Key)EditorGUILayout.EnumPopup("Start / stop a clip", TrailerKeys.Clip);
            TrailerKeys.Stop = (Key)EditorGUILayout.EnumPopup("Stop / cancel", TrailerKeys.Stop);
            if (EditorGUI.EndChangeCheck())
                TrailerKeys.Save();

            if (GUILayout.Button("Back to the default keys", GUILayout.Width(180f)))
                TrailerKeys.ResetToDefaults();
            EditorGUILayout.EndVertical();
        }

        // ------------------------------------------------------------------
        // CHIP TIMES
        // ------------------------------------------------------------------
        private void DrawStarTimesSection()
        {
            _showStarTimes = EditorGUILayout.Foldout(_showStarTimes, "Chip times (from your fast runs)", true);
            if (!_showStarTimes) return;

            SceneEntry pending = null;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Rule: 3 chips = fast run x 1.15, 2 chips = x 1.6, 1 chip = double of 2 chips. Time orbs are not counted.", EditorStyles.miniLabel);
            _starScroll = EditorGUILayout.BeginScrollView(_starScroll, GUILayout.Height(170f));

            for (int i = 0; i < _scenes.Count; i++)
            {
                SceneEntry item = _scenes[i];
                if (!item.hasStarTimes || (item.run1 == null && item.run2 == null)) continue;

                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(item.sceneName, EditorStyles.miniBoldLabel, GUILayout.Width(110f));

                bool outdated = IsOutdated(item.status2);
                if (item.run2 == null || outdated)
                {
                    GUILayout.Label(outdated ? "The fast run is outdated: record it again." : "No fast run yet: record one first.", EditorStyles.miniLabel);
                    EditorGUILayout.EndHorizontal();
                    continue;
                }

                GetSuggestion(item, out float three, out float two, out float one);
                bool same = Mathf.Approximately(three, item.star3) && Mathf.Approximately(two, item.star2) && Mathf.Approximately(one, item.star1);

                GUILayout.Label(string.Format(CultureInfo.InvariantCulture, "fast {0:F2}s", FastestClock(item)), EditorStyles.miniLabel, GUILayout.Width(80f));
                GUILayout.Label(string.Format(CultureInfo.InvariantCulture, "now {0} / {1} / {2}", item.star3, item.star2, item.star1), EditorStyles.miniLabel, GUILayout.Width(140f));
                GUILayout.Label(string.Format(CultureInfo.InvariantCulture, "suggested {0} / {1} / {2}", three, two, one), EditorStyles.miniBoldLabel, GUILayout.Width(170f));

                using (new EditorGUI.DisabledScope(same || EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button(same ? "Same" : "Apply...", EditorStyles.miniButton, GUILayout.Width(64f)))
                        pending = item;
                }

                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();

            if (pending != null)
            {
                ApplyStarTimes(pending);
                GUIUtility.ExitGUI();
            }
        }

        // a diamonds run can be faster than the fast run: then it counts
        private static float FastestClock(SceneEntry item)
        {
            float clock = item.run2.clock;
            if (item.run1 != null && item.run1.clock > 0f && !IsOutdated(item.status1))
                clock = Mathf.Min(clock, item.run1.clock);
            return clock;
        }

        private static void GetSuggestion(SceneEntry item, out float three, out float two, out float one)
        {
            TrailerRunLibrary.SuggestStarTimes(FastestClock(item), out three, out two, out one);
        }

        private static bool IsOutdated(RunStatus status)
        {
            return status != null && status.match == RunMatch.Outdated;
        }

        private void ApplyStarTimes(SceneEntry item)
        {
            GetSuggestion(item, out float three, out float two, out float one);

            string message = string.Format(
                CultureInfo.InvariantCulture,
                "{0}\n\nnow:  {1} / {2} / {3}\nnew:  {4} / {5} / {6}\n\nThis opens the level, changes these 3 values on its LevelManager and SAVES the scene. Nothing else changes."
                + "\n\nRebuilding the level from its table later puts the table's times back: update them in the Level Sketcher too.",
                item.sceneName, item.star3, item.star2, item.star1, three, two, one);

            if (!EditorUtility.DisplayDialog("Apply chip times", message, "Apply and save", "Cancel")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            string previousScene = SceneManager.GetActiveScene().path;
            Scene scene = EditorSceneManager.OpenScene(item.scenePath, OpenSceneMode.Single);
            LevelManager level = UnityEngine.Object.FindFirstObjectByType<LevelManager>();

            if (level == null)
            {
                EditorUtility.DisplayDialog("Apply chip times", "No LevelManager found in " + item.sceneName + ". Nothing was changed.", "OK");
            }
            else
            {
                SerializedObject so = new SerializedObject(level);
                so.FindProperty("ThreeStarTime").floatValue = three;
                so.FindProperty("TwoStarTime").floatValue = two;
                so.FindProperty("OneStarTime").floatValue = one;
                so.ApplyModifiedProperties();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log(string.Format(CultureInfo.InvariantCulture, "[TrailerTools] {0}: chip times are now {1} / {2} / {3}", item.sceneName, three, two, one));
            }

            if (!string.IsNullOrEmpty(previousScene) && previousScene != item.scenePath)
                EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);

            RefreshSceneList();
        }

        // ------------------------------------------------------------------
        // RUN LOG
        // ------------------------------------------------------------------
        private void DrawLogSection()
        {
            _showLog = EditorGUILayout.Foldout(_showLog, string.Format(CultureInfo.InvariantCulture, "Run log ({0})", _log.Count), true);
            if (!_showLog) return;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            DrawLogRow("Date", "Level", "Type", "Time", "No orbs", "Chips", "Diamonds", "Kept", "Why", EditorStyles.miniBoldLabel);
            _logScroll = EditorGUILayout.BeginScrollView(_logScroll, GUILayout.Height(150f));

            for (int i = 0; i < _log.Count; i++)
            {
                RunLogLine line = _log[i];
                DrawLogRow(line.date, line.level, line.type, line.time, line.clock, line.chips, line.diamonds, line.kept, line.note, EditorStyles.miniLabel);
            }

            EditorGUILayout.EndScrollView();

            if (GUILayout.Button("Open the runs folder", GUILayout.Width(150f)))
                OpenOutputFolderInExplorer(TrailerRunLibrary.Folder);
            EditorGUILayout.EndVertical();
        }

        private static void DrawLogRow(string date, string level, string type, string time, string clock, string chips, string diamonds, string kept, string note, GUIStyle style)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(date, style, GUILayout.Width(118f));
            GUILayout.Label(level, style, GUILayout.Width(80f));
            GUILayout.Label(type, style, GUILayout.Width(60f));
            GUILayout.Label(time, style, GUILayout.Width(46f));
            GUILayout.Label(clock, style, GUILayout.Width(50f));
            GUILayout.Label(chips, style, GUILayout.Width(38f));
            GUILayout.Label(diamonds, style, GUILayout.Width(60f));
            GUILayout.Label(kept, style, GUILayout.Width(34f));
            GUILayout.Label(note, style);
            EditorGUILayout.EndHorizontal();
        }

        private void DrawConfigurationSection()
        {
            float prevLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 235f;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUI.BeginChangeCheck();
            BuildProfile nextProfile = (BuildProfile)EditorGUILayout.ObjectField("Build Profile", _buildProfile, typeof(BuildProfile), false);
            if (EditorGUI.EndChangeCheck())
            {
                _buildProfile = nextProfile;
                RefreshSceneList();
            }

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel("Runs to use");
            _recordSlot1Diamonds = GUILayout.Toggle(_recordSlot1Diamonds, "Diamonds runs (S1)", GUILayout.Width(145f));
            _recordSlot2Fast = GUILayout.Toggle(_recordSlot2Fast, "Fast runs (S2)", GUILayout.Width(120f));
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUI.BeginChangeCheck();
            bool showHud = EditorGUILayout.Toggle(
                new GUIContent("Show HUD", "Previews and videos only. Off = no timer, chips, power cross, hub counters or tutorial prompts. Menus, cards and the finish screen always stay."),
                TrailerReplayManager.ShowHud);
            if (EditorGUI.EndChangeCheck())
                TrailerReplayManager.ShowHud = showHud;

            _resolution = (BatchResolutionPreset)EditorGUILayout.EnumPopup("Resolution", _resolution);
            _frameRate = Mathf.Max(1f, EditorGUILayout.FloatField("Frame Rate", _frameRate));
            _preRollFrames = Mathf.Max(0, EditorGUILayout.IntField("Pre-Roll Frames", _preRollFrames));
            _postRollSeconds = Mathf.Max(0f, EditorGUILayout.FloatField("Post-Roll Seconds", _postRollSeconds));
            _captureEndCardAnimation = EditorGUILayout.Toggle("Capture End Card Animation", _captureEndCardAnimation);
            using (new EditorGUI.DisabledScope(!_captureEndCardAnimation))
                _endCardHoldSeconds = Mathf.Max(0f, EditorGUILayout.FloatField("End Card Hold Seconds", _endCardHoldSeconds));

            _clearLevelRecordsBeforeEachLevel = EditorGUILayout.Toggle(
                new GUIContent("Hide Best Time And Chips In Videos", "The level looks like a first visit in the video. Your real save comes back after each video."),
                _clearLevelRecordsBeforeEachLevel);
            _allowedDriftSeconds = Mathf.Max(0.1f, EditorGUILayout.FloatField(
                new GUIContent("Allowed Drift (seconds)", "A replay that is off its recorded path longer than this no longer matches the level. Raise it if good runs are refused."),
                _allowedDriftSeconds));
            _captureAudio = EditorGUILayout.Toggle("Capture Audio", _captureAudio);

            EditorGUILayout.BeginHorizontal();
            _outputFolder = EditorGUILayout.TextField("Output Folder", _outputFolder);
            if (GUILayout.Button("Browse...", GUILayout.Width(76f)))
            {
                string initialDir = ResolveOutputFolder(_outputFolder);
                string picked = EditorUtility.OpenFolderPanel("Select Trailer Output Folder", initialDir, string.Empty);
                if (!string.IsNullOrEmpty(picked))
                    _outputFolder = MakeProjectRelativeIfInsideRoot(picked);
            }
            if (GUILayout.Button("Open Folder", GUILayout.Width(90f)))
                OpenOutputFolderInExplorer(ResolveOutputFolder(_outputFolder));
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.LabelField("Resolved Output Path", ResolveOutputFolder(_outputFolder), EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();
            EditorGUIUtility.labelWidth = prevLabelWidth;
        }

        private void DrawSceneListSection(bool batchRunning)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(string.Format(CultureInfo.InvariantCulture, "Build Profile Scenes ({0})", _scenes.Count), EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Refresh", GUILayout.Width(72f)))
                RefreshSceneList();

            if (GUILayout.Button("Select All Ready", GUILayout.Width(120f)))
            {
                for (int i = 0; i < _scenes.Count; i++)
                {
                    SceneEntry entry = _scenes[i];
                    bool anyCheckedSlotReady = (_recordSlot1Diamonds && entry.hasSlot1)
                        || (_recordSlot2Fast && entry.hasSlot2);
                    entry.selected = anyCheckedSlotReady && entry.enabledInProfile;
                    _selectionCache[entry.scenePath] = entry.selected;

                    for (int c = 0; c < entry.clips.Count; c++)
                    {
                        entry.clips[c].selected = entry.enabledInProfile;
                        _clipSelectionCache[Path.GetFileName(entry.clips[c].filePath)] = entry.clips[c].selected;
                    }
                }
            }

            if (GUILayout.Button("Clear", GUILayout.Width(64f)))
            {
                for (int i = 0; i < _scenes.Count; i++)
                {
                    SceneEntry entry = _scenes[i];
                    entry.selected = false;
                    _selectionCache[entry.scenePath] = false;

                    for (int c = 0; c < entry.clips.Count; c++)
                    {
                        entry.clips[c].selected = false;
                        _clipSelectionCache[Path.GetFileName(entry.clips[c].filePath)] = false;
                    }
                }
            }
            EditorGUILayout.EndHorizontal();

            if (_buildProfile == null)
            {
                EditorGUILayout.HelpBox("Assign a Build Profile to populate the scene list.", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            if (_scenes.Count == 0)
            {
                EditorGUILayout.HelpBox("No scenes found in the selected Build Profile's m_Scenes list.", MessageType.Warning);
                EditorGUILayout.EndVertical();
                return;
            }

            SceneEntry pendingRenameItem = null;
            ClipEntry pendingRenameClip = null;
            string pendingRenameValue = null;
            SceneEntry pendingDeleteItem = null;
            ClipEntry pendingDeleteClip = null;
            SceneEntry pendingDeleteSlotItem = null;
            int pendingDeleteSlot = 0;
            string pendingOpenScenePath = null;
            string pendingCreateTimedSceneName = null;
            SceneEntry pendingPreviewItem = null;
            ClipEntry pendingPreviewClip = null;
            SceneEntry pendingRerecordItem = null;
            ClipEntry pendingRerecordClip = null;

            bool disableOpen = batchRunning || EditorApplication.isPlayingOrWillChangePlaymode;
            string activeScenePath = SceneManager.GetActiveScene().path;

            bool anySceneHasClips = false;
            for (int i = 0; i < _scenes.Count; i++)
            {
                if (_scenes[i].clips.Count > 0)
                {
                    anySceneHasClips = true;
                    break;
                }
            }

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos, GUILayout.ExpandHeight(true));
            for (int i = 0; i < _scenes.Count; i++)
            {
                SceneEntry item = _scenes[i];
                bool isOpenScene = !string.IsNullOrEmpty(activeScenePath)
                    && string.Equals(activeScenePath, item.scenePath, StringComparison.OrdinalIgnoreCase);

                EditorGUILayout.BeginHorizontal();

                Color prevColor = GUI.color;
                if (isOpenScene)
                    GUI.color = new Color(1f, 0.9f, 0.45f);

                EditorGUI.BeginChangeCheck();
                string sceneLabel = isOpenScene ? "● " + item.sceneName : item.sceneName;
                bool nextSelected = EditorGUILayout.ToggleLeft(
                    new GUIContent(sceneLabel, item.scenePath),
                    item.selected,
                    isOpenScene ? EditorStyles.boldLabel : EditorStyles.label,
                    GUILayout.Width(134f));
                if (EditorGUI.EndChangeCheck())
                {
                    item.selected = nextSelected;
                    _selectionCache[item.scenePath] = nextSelected;
                }

                GUI.color = prevColor;

                using (new EditorGUI.DisabledScope(disableOpen))
                {
                    if (GUILayout.Button(new GUIContent("Open", "Open " + item.scenePath), EditorStyles.miniButton, GUILayout.Width(40f)))
                        pendingOpenScenePath = item.scenePath;
                }

                if (GUILayout.Button(new GUIContent("+ Timed", "Create a playerless timed clip for " + item.sceneName), EditorStyles.miniButton, GUILayout.Width(54f)))
                    pendingCreateTimedSceneName = item.sceneName;

                GUILayout.FlexibleSpace();

                if (!item.enabledInProfile)
                    GUILayout.Label("Disabled", EditorStyles.miniLabel, GUILayout.Width(50f));

                bool hasCheckedS1 = _recordSlot1Diamonds && item.hasSlot1;
                bool hasCheckedS2 = _recordSlot2Fast && item.hasSlot2;

                string s1Text = RunText("S1", item.run1, item.status1, true);
                GUI.color = IsOutdated(item.status1) ? new Color(1f, 0.55f, 0.5f) : hasCheckedS1
                    ? new Color(0.55f, 1f, 0.55f)
                    : (item.hasSlot1 ? new Color(0.65f, 0.9f, 1f) : new Color(0.75f, 0.75f, 0.75f));
                GUILayout.Label(
                    new GUIContent(s1Text, RunTooltip(item.run1, item.status1)),
                    hasCheckedS1 ? EditorStyles.miniBoldLabel : EditorStyles.miniLabel,
                    GUILayout.Width(126f));
                GUI.color = prevColor;

                if (item.hasSlot1)
                {
                    if (GUILayout.Button(new GUIContent("Del S1", "Delete Slot 1 (Diamonds) replay"), EditorStyles.miniButton, GUILayout.Width(42f)))
                    {
                        pendingDeleteSlotItem = item;
                        pendingDeleteSlot = 1;
                    }
                }
                else
                {
                    GUILayout.Space(45f);
                }

                GUILayout.Label("|", EditorStyles.miniLabel, GUILayout.Width(6f));

                string s2Text = RunText("S2", item.run2, item.status2, false);
                GUI.color = IsOutdated(item.status2) ? new Color(1f, 0.55f, 0.5f) : hasCheckedS2
                    ? new Color(0.55f, 1f, 0.55f)
                    : (item.hasSlot2 ? new Color(0.65f, 0.9f, 1f) : new Color(0.75f, 0.75f, 0.75f));
                GUILayout.Label(
                    new GUIContent(s2Text, RunTooltip(item.run2, item.status2)),
                    hasCheckedS2 ? EditorStyles.miniBoldLabel : EditorStyles.miniLabel,
                    GUILayout.Width(126f));
                GUI.color = prevColor;

                if (item.hasSlot2)
                {
                    if (GUILayout.Button(new GUIContent("Del S2", "Delete Slot 2 (Fast) replay"), EditorStyles.miniButton, GUILayout.Width(42f)))
                    {
                        pendingDeleteSlotItem = item;
                        pendingDeleteSlot = 2;
                    }
                }
                else
                {
                    GUILayout.Space(45f);
                }

                if (anySceneHasClips)
                {
                    if (item.clips.Count > 0)
                    {
                        GUI.color = new Color(0.65f, 0.9f, 1f);
                        GUILayout.Label(
                            string.Format(CultureInfo.InvariantCulture, "| Clips:{0}", item.clips.Count),
                            EditorStyles.miniBoldLabel,
                            GUILayout.Width(54f));
                        GUI.color = prevColor;
                    }
                    else
                    {
                        GUILayout.Space(57f);
                    }
                }

                EditorGUILayout.EndHorizontal();

                for (int c = 0; c < item.clips.Count; c++)
                {
                    ClipEntry clip = item.clips[c];
                    bool isRenaming = string.Equals(_renamingClipPath, clip.filePath, StringComparison.OrdinalIgnoreCase);

                    EditorGUILayout.BeginHorizontal();
                    GUILayout.Space(22f);

                    EditorGUI.BeginChangeCheck();
                    bool nextClipSelected = EditorGUILayout.Toggle(clip.selected, GUILayout.Width(18f));
                    if (EditorGUI.EndChangeCheck())
                    {
                        clip.selected = nextClipSelected;
                        _clipSelectionCache[Path.GetFileName(clip.filePath)] = nextClipSelected;
                    }

                    if (isRenaming)
                    {
                        GUILayout.Label(item.sceneName + "_clip_", EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
                        _renameDraft = EditorGUILayout.TextField(_renameDraft, GUILayout.MinWidth(90f));
                        if (GUILayout.Button("Save", GUILayout.Width(48f)))
                        {
                            pendingRenameItem = item;
                            pendingRenameClip = clip;
                            pendingRenameValue = _renameDraft;
                        }
                        if (GUILayout.Button("Cancel", GUILayout.Width(54f)))
                        {
                            _renamingClipPath = null;
                            _renameDraft = string.Empty;
                            GUI.FocusControl(null);
                        }
                    }
                    else if (!clip.hasPlayer)
                    {
                        GUI.color = clip.selected ? new Color(0.65f, 1f, 0.75f) : new Color(0.75f, 0.9f, 1f);
                        GUILayout.Label(
                            new GUIContent(clip.clipName + " (Timed)", clip.filePath),
                            EditorStyles.miniLabel,
                            GUILayout.MinWidth(78f));
                        GUI.color = prevColor;

                        GUILayout.FlexibleSpace();

                        GUILayout.Label("Start", EditorStyles.miniLabel, GUILayout.Width(28f));
                        EditorGUI.BeginChangeCheck();
                        float nextStart = EditorGUILayout.FloatField(clip.clipStartTime, GUILayout.Width(38f));
                        GUILayout.Label("s", EditorStyles.miniLabel, GUILayout.Width(10f));

                        GUILayout.Label("Dur", EditorStyles.miniLabel, GUILayout.Width(22f));
                        float nextDur = EditorGUILayout.FloatField(clip.clipDuration, GUILayout.Width(38f));
                        GUILayout.Label("s", EditorStyles.miniLabel, GUILayout.Width(10f));
                        if (EditorGUI.EndChangeCheck())
                        {
                            nextStart = Mathf.Max(0f, nextStart);
                            nextDur = Mathf.Max(0.1f, nextDur);
                            clip.clipStartTime = nextStart;
                            clip.clipDuration = nextDur;
                            clip.duration = nextDur;
                            TrailerReplayManager.TryUpdateTimedClipTiming(clip.filePath, nextStart, nextDur);
                        }

                        DrawClipActionButtons(
                            item,
                            clip,
                            disableOpen,
                            ref pendingDeleteItem,
                            ref pendingDeleteClip,
                            ref pendingPreviewItem,
                            ref pendingPreviewClip,
                            ref pendingRerecordItem,
                            ref pendingRerecordClip);
                    }
                    else
                    {
                        GUI.color = clip.selected ? new Color(0.65f, 1f, 0.75f) : new Color(0.85f, 0.85f, 0.85f);
                        GUILayout.Label(
                            new GUIContent(
                                string.Format(CultureInfo.InvariantCulture, "{0} ({1:F1}s)", clip.clipName, clip.duration),
                                clip.filePath),
                            EditorStyles.miniLabel,
                            GUILayout.MinWidth(105f));
                        GUI.color = prevColor;

                        GUILayout.FlexibleSpace();

                        DrawClipActionButtons(
                            item,
                            clip,
                            disableOpen,
                            ref pendingDeleteItem,
                            ref pendingDeleteClip,
                            ref pendingPreviewItem,
                            ref pendingPreviewClip,
                            ref pendingRerecordItem,
                            ref pendingRerecordClip);
                    }

                    EditorGUILayout.EndHorizontal();
                }
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.EndVertical();

            if (pendingRenameClip != null)
                CommitClipRename(pendingRenameItem, pendingRenameClip, pendingRenameValue);
            else if (pendingDeleteClip != null)
                DeleteClipWithConfirmation(pendingDeleteItem, pendingDeleteClip);
            else if (pendingDeleteSlotItem != null && pendingDeleteSlot > 0)
                DeleteSlotWithConfirmation(pendingDeleteSlotItem, pendingDeleteSlot);
            else if (!string.IsNullOrEmpty(pendingOpenScenePath))
                OpenSceneInEditor(pendingOpenScenePath);
            else if (!string.IsNullOrEmpty(pendingCreateTimedSceneName))
            {
                TrailerReplayManager.CreateTimedClipFile(pendingCreateTimedSceneName, 0f, 10f);
                AssetDatabase.Refresh();
                RefreshSceneList();
            }
            else if (pendingPreviewClip != null)
                StartSingleClipAction(pendingPreviewItem, pendingPreviewClip, isRerecord: false);
            else if (pendingRerecordClip != null)
                StartSingleClipAction(pendingRerecordItem, pendingRerecordClip, isRerecord: true);
        }

        // "S1: 20.68s 3/3 OK"
        private static string RunText(string label, RunInfo run, RunStatus status, bool showDiamonds)
        {
            if (run == null) return label + ": --";

            float time = run.levelTime > 0f ? run.levelTime : (status != null && status.levelTime > 0f ? status.levelTime : run.clock);
            string text = string.Format(CultureInfo.InvariantCulture, "{0}: {1:F2}s", label, time);

            if (showDiamonds)
            {
                int diamonds = run.diamonds >= 0 ? run.diamonds : (status != null ? status.diamonds : -1);
                text += diamonds >= 0
                    ? string.Format(CultureInfo.InvariantCulture, " {0}/{1}", diamonds, run.diamondsTotal)
                    : " ?/3";
            }

            if (status == null || status.match == RunMatch.NotChecked) return text;
            return text + (status.match == RunMatch.Ok ? " OK" : " REDO");
        }

        private static string RunTooltip(RunInfo run, RunStatus status)
        {
            if (run == null) return "No run recorded.";
            if (status == null || status.match == RunMatch.NotChecked) return "Not checked yet: use Check Selected Runs.";

            string drift = string.Format(CultureInfo.InvariantCulture, " (off the path for {0:F2}s)", status.driftSeconds);
            return status.match == RunMatch.Ok
                ? "Matches the level" + drift
                : "RECORD AGAIN: " + status.note + drift;
        }

        private void DrawClipActionButtons(
            SceneEntry item,
            ClipEntry clip,
            bool disablePlayActions,
            ref SceneEntry pendingDeleteItem,
            ref ClipEntry pendingDeleteClip,
            ref SceneEntry pendingPreviewItem,
            ref ClipEntry pendingPreviewClip,
            ref SceneEntry pendingRerecordItem,
            ref ClipEntry pendingRerecordClip)
        {
            using (new EditorGUI.DisabledScope(disablePlayActions))
            {
                if (GUILayout.Button(new GUIContent("▶", "Open scene in Play Mode and preview " + clip.clipName), EditorStyles.miniButton, GUILayout.Width(24f)))
                {
                    pendingPreviewItem = item;
                    pendingPreviewClip = clip;
                }

                if (GUILayout.Button(new GUIContent("Re-rec", "Open scene in Play Mode to re-record over " + clip.clipName), EditorStyles.miniButton, GUILayout.Width(48f)))
                {
                    pendingRerecordItem = item;
                    pendingRerecordClip = clip;
                }
            }

            if (GUILayout.Button("Rename", GUILayout.Width(52f)))
            {
                _renamingClipPath = clip.filePath;
                _renameDraft = clip.suffix;
                GUI.FocusControl(null);
            }

            if (GUILayout.Button("Delete", GUILayout.Width(48f)))
            {
                pendingDeleteItem = item;
                pendingDeleteClip = clip;
            }
        }

        private void StartSingleClipAction(SceneEntry item, ClipEntry clip, bool isRerecord)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || TrailerBatchCoordinator.IsBatchActive)
                return;

            if (item == null || clip == null)
                return;

            if (!File.Exists(item.scenePath))
            {
                EditorUtility.DisplayDialog("Scene Missing", "Scene file not found:\n" + item.scenePath, "OK");
                return;
            }

            if (!File.Exists(clip.filePath))
            {
                EditorUtility.DisplayDialog("Clip Missing", "Clip file not found:\n" + clip.filePath, "OK");
                RefreshSceneList();
                return;
            }

            SavePreferences();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            TrailerBatchCoordinator.QueueSingleClipPlayModeAction(
                item.scenePath,
                item.sceneName,
                clip.filePath,
                clip.clipName,
                isRerecord);
        }

        private void OpenSceneInEditor(string scenePath)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || TrailerBatchCoordinator.IsBatchActive)
                return;

            if (string.IsNullOrEmpty(scenePath) || !File.Exists(scenePath))
            {
                EditorUtility.DisplayDialog("Open Scene", "Scene file not found:\n" + scenePath, "OK");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            GUI.FocusControl(null);
            Repaint();
        }

        private void CommitClipRename(SceneEntry item, ClipEntry clip, string rawNewSuffix)
        {
            string sanitized = TrailerReplayManager.SanitizeClipSuffix(rawNewSuffix);
            if (string.IsNullOrEmpty(sanitized))
            {
                EditorUtility.DisplayDialog("Rename Clip", "Clip name cannot be empty.", "OK");
                return;
            }

            string newClipDisplayName = "clip_" + sanitized;
            string dir = Path.GetDirectoryName(clip.filePath);
            string newFileName = item.sceneName + "_clip_" + sanitized + ".json";
            string newPath = string.IsNullOrEmpty(dir) ? newFileName : Path.Combine(dir, newFileName);

            if (!string.Equals(clip.filePath, newPath, StringComparison.Ordinal))
            {
                bool caseOnlyRename = string.Equals(clip.filePath, newPath, StringComparison.OrdinalIgnoreCase);
                if (!caseOnlyRename && File.Exists(newPath))
                {
                    EditorUtility.DisplayDialog(
                        "Rename Clip",
                        string.Format(CultureInfo.InvariantCulture, "A clip named '{0}' already exists for {1}.", newClipDisplayName, item.sceneName),
                        "OK");
                    return;
                }

                TrailerReplayManager.TryUpdateClipNameInFile(clip.filePath, newClipDisplayName);

                if (caseOnlyRename)
                {
                    string tempPath = clip.filePath + ".tmp_rename";
                    File.Move(clip.filePath, tempPath);
                    File.Move(tempPath, newPath);
                }
                else
                {
                    File.Move(clip.filePath, newPath);
                }

                string oldMeta = clip.filePath + ".meta";
                if (File.Exists(oldMeta))
                    File.Delete(oldMeta);

                string oldKey = Path.GetFileName(clip.filePath);
                string newKey = Path.GetFileName(newPath);
                if (_clipSelectionCache.TryGetValue(oldKey, out bool wasSelected))
                {
                    _clipSelectionCache.Remove(oldKey);
                    _clipSelectionCache[newKey] = wasSelected;
                }
                else
                {
                    _clipSelectionCache[newKey] = clip.selected;
                }
            }

            _renamingClipPath = null;
            _renameDraft = string.Empty;
            GUI.FocusControl(null);
            AssetDatabase.Refresh();
            RefreshSceneList();
        }

        private void DeleteClipWithConfirmation(SceneEntry item, ClipEntry clip)
        {
            bool confirmed = EditorUtility.DisplayDialog(
                "Delete Clip",
                string.Format(CultureInfo.InvariantCulture, "Delete '{0}_{1}.json'?\nThis cannot be undone.", item.sceneName, clip.clipName),
                "Delete",
                "Cancel");
            if (!confirmed)
                return;

            DeleteJsonAndMeta(clip.filePath);

            _clipSelectionCache.Remove(Path.GetFileName(clip.filePath));
            if (string.Equals(_renamingClipPath, clip.filePath, StringComparison.OrdinalIgnoreCase))
            {
                _renamingClipPath = null;
                _renameDraft = string.Empty;
            }

            GUI.FocusControl(null);
            AssetDatabase.Refresh();
            RefreshSceneList();
        }

        private void DeleteSlotWithConfirmation(SceneEntry item, int slot)
        {
            string slotLabel = slot == 2 ? "Slot 2 (Fast)" : "Slot 1 (Diamonds)";
            string path = TrailerReplayManager.GetReplayPath(item.sceneName, slot);
            string fileName = Path.GetFileName(path);

            bool confirmed = EditorUtility.DisplayDialog(
                "Delete " + slotLabel,
                string.Format(CultureInfo.InvariantCulture, "Delete '{0}'?\nThis cannot be undone.", fileName),
                "Delete",
                "Cancel");
            if (!confirmed)
                return;

            DeleteJsonAndMeta(path);

            bool remainingCheckedSlot = (slot == 1 && _recordSlot2Fast && item.hasSlot2)
                || (slot == 2 && _recordSlot1Diamonds && item.hasSlot1);
            if (!remainingCheckedSlot)
            {
                item.selected = false;
                _selectionCache[item.scenePath] = false;
            }

            GUI.FocusControl(null);
            AssetDatabase.Refresh();
            RefreshSceneList();
        }

        private static void DeleteJsonAndMeta(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath))
                return;

            string projectRoot = (Directory.GetParent(Application.dataPath)?.FullName ?? Directory.GetCurrentDirectory())
                .Replace('\\', '/')
                .TrimEnd('/');
            string normalizedFull = Path.GetFullPath(fullPath).Replace('\\', '/');

            if (normalizedFull.StartsWith(projectRoot + "/Assets/", StringComparison.OrdinalIgnoreCase))
            {
                string assetRelPath = normalizedFull.Substring(projectRoot.Length + 1);
                if (AssetDatabase.DeleteAsset(assetRelPath))
                    return;
            }

            if (File.Exists(fullPath))
                File.Delete(fullPath);

            string metaPath = fullPath + ".meta";
            if (File.Exists(metaPath))
                File.Delete(metaPath);
        }

        private static void OpenOutputFolderInExplorer(string resolvedDir)
        {
            if (string.IsNullOrEmpty(resolvedDir))
                return;

            if (!Directory.Exists(resolvedDir))
                Directory.CreateDirectory(resolvedDir);

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = resolvedDir,
                    UseShellExecute = true
                });
            }
            catch
            {
                EditorUtility.RevealInFinder(resolvedDir);
            }
        }

        private void DrawActionSection(bool batchRunning)
        {
            List<TrailerBatchCoordinator.BatchSceneTarget> queuedJobs = new List<TrailerBatchCoordinator.BatchSceneTarget>();
            int checkedWithoutReadySlot = 0;

            for (int i = 0; i < _scenes.Count; i++)
            {
                SceneEntry item = _scenes[i];
                bool addedForScene = false;

                if (item.selected)
                {
                    if (_recordSlot1Diamonds && item.hasSlot1)
                    {
                        queuedJobs.Add(new TrailerBatchCoordinator.BatchSceneTarget
                        {
                            scenePath = item.scenePath,
                            sceneName = item.sceneName,
                            slot = 1,
                            isClip = false,
                            outputBaseName = item.sceneName + "_Diamonds"
                        });
                        addedForScene = true;
                    }

                    if (_recordSlot2Fast && item.hasSlot2)
                    {
                        queuedJobs.Add(new TrailerBatchCoordinator.BatchSceneTarget
                        {
                            scenePath = item.scenePath,
                            sceneName = item.sceneName,
                            slot = 2,
                            isClip = false,
                            outputBaseName = item.sceneName + "_Fast"
                        });
                        addedForScene = true;
                    }
                }

                for (int c = 0; c < item.clips.Count; c++)
                {
                    ClipEntry clip = item.clips[c];
                    if (!clip.selected)
                        continue;

                    queuedJobs.Add(new TrailerBatchCoordinator.BatchSceneTarget
                    {
                        scenePath = item.scenePath,
                        sceneName = item.sceneName,
                        slot = 0,
                        isClip = true,
                        clipHasPlayer = clip.hasPlayer,
                        clipStartTime = clip.clipStartTime,
                        clipDuration = clip.clipDuration,
                        clipFilePath = clip.filePath,
                        outputBaseName = item.sceneName + "_" + clip.clipName
                    });
                    addedForScene = true;
                }

                if (item.selected && !addedForScene)
                    checkedWithoutReadySlot++;
            }

            if (!_recordSlot1Diamonds && !_recordSlot2Fast && queuedJobs.Count == 0 && !batchRunning)
            {
                EditorGUILayout.HelpBox("Tick at least one kind of run under Runs to use.", MessageType.Warning);
            }
            else if (checkedWithoutReadySlot > 0 && !batchRunning)
            {
                EditorGUILayout.HelpBox(
                    string.Format(CultureInfo.InvariantCulture, "{0} checked scene(s) have no saved run of the ticked kind(s) and will be skipped.", checkedWithoutReadySlot),
                    MessageType.Info);
            }

            if (batchRunning)
            {
                EditorGUILayout.HelpBox(TrailerBatchCoordinator.StatusSummary, MessageType.Info);
            }
            else if (!string.IsNullOrEmpty(TrailerBatchCoordinator.LastCompletedMessage))
            {
                EditorGUILayout.HelpBox(TrailerBatchCoordinator.LastCompletedMessage, MessageType.None);
            }

            EditorGUILayout.BeginHorizontal();

            bool canStart = !batchRunning && queuedJobs.Count > 0;
            using (new EditorGUI.DisabledScope(!canStart))
            {
                string buttonText = queuedJobs.Count > 0
                    ? string.Format(CultureInfo.InvariantCulture, "Batch Record Selected ({0} MP4)", queuedJobs.Count)
                    : "Batch Record Selected";
                if (GUILayout.Button(buttonText, GUILayout.Height(32f)))
                    StartJobs(queuedJobs, checkOnly: false);
            }

            List<TrailerBatchCoordinator.BatchSceneTarget> runJobs = queuedJobs.FindAll(j => !j.isClip);
            using (new EditorGUI.DisabledScope(batchRunning || runJobs.Count == 0))
            {
                if (GUILayout.Button(
                    new GUIContent(
                        string.Format(CultureInfo.InvariantCulture, "Check Selected Runs ({0})", runJobs.Count),
                        "Replays the runs without making a video, and says which ones must be recorded again."),
                    GUILayout.Height(32f), GUILayout.Width(190f)))
                    StartJobs(runJobs, checkOnly: true);
            }

            using (new EditorGUI.DisabledScope(!batchRunning))
            {
                if (GUILayout.Button("Stop Batch", GUILayout.Height(32f), GUILayout.Width(130f)))
                    TrailerBatchCoordinator.RequestStop();
            }

            EditorGUILayout.EndHorizontal();
        }

        private void StartJobs(List<TrailerBatchCoordinator.BatchSceneTarget> jobs, bool checkOnly)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Trailer Batch Recorder", "Leave Play Mode first.", "OK");
                return;
            }

            SavePreferences();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            GetResolutionPixels(_resolution, out int width, out int height);
            TrailerBatchCoordinator.StartBatch(new TrailerBatchCoordinator.BatchConfig
            {
                scenes = jobs,
                currentIndex = 0,
                checkOnly = checkOnly,
                allowedDriftSeconds = _allowedDriftSeconds,
                width = width,
                height = height,
                frameRate = _frameRate,
                preRollFrames = _preRollFrames,
                postRollSeconds = _postRollSeconds,
                captureEndCardAnimation = _captureEndCardAnimation,
                endCardHoldSeconds = _endCardHoldSeconds,
                clearLevelRecordsBeforeEachLevel = _clearLevelRecordsBeforeEachLevel,
                captureAudio = _captureAudio,
                outputFolderResolved = ResolveOutputFolder(_outputFolder)
            });
        }

        private static void GetResolutionPixels(BatchResolutionPreset preset, out int width, out int height)
        {
            if (preset == BatchResolutionPreset.UHD4K_3840x2160)
            {
                width = 3840;
                height = 2160;
            }
            else
            {
                width = 1920;
                height = 1080;
            }
        }

        private static string ResolveOutputFolder(string configuredPath)
        {
            string trimmed = string.IsNullOrEmpty(configuredPath) ? DefaultOutputFolder : configuredPath.Trim();
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Directory.GetCurrentDirectory();
            string combined = Path.IsPathRooted(trimmed) ? trimmed : Path.Combine(projectRoot, trimmed);
            return Path.GetFullPath(combined);
        }

        private static string MakeProjectRelativeIfInsideRoot(string absolutePath)
        {
            string fullPicked = Path.GetFullPath(absolutePath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string projectRoot = (Directory.GetParent(Application.dataPath)?.FullName ?? Directory.GetCurrentDirectory())
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (fullPicked.StartsWith(projectRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                string rel = fullPicked.Substring(projectRoot.Length + 1).Replace('\\', '/');
                return rel.EndsWith("/") ? rel : rel + "/";
            }

            return fullPicked;
        }
    }

    /// <summary>
    /// SessionState-backed batch state machine surviving Play Mode domain reloads.
    /// </summary>
    [InitializeOnLoad]
    internal static class TrailerBatchCoordinator
    {
        private const string KeyActive = "Elemento.TrailerTools.Batch.Active";
        private const string KeyPhase = "Elemento.TrailerTools.Batch.Phase";
        private const string KeyConfigJson = "Elemento.TrailerTools.Batch.ConfigJson";
        private const string KeyStopRequested = "Elemento.TrailerTools.Batch.StopRequested";
        private const string KeyLastMessage = "Elemento.TrailerTools.Batch.LastMessage";
        private const string KeySingleMode = "Elemento.TrailerTools.Single.Mode";
        private const string KeySingleClipPath = "Elemento.TrailerTools.Single.ClipPath";
        private const string KeySingleSceneName = "Elemento.TrailerTools.Single.SceneName";
        private const string KeySingleClipName = "Elemento.TrailerTools.Single.ClipName";

        private enum BatchPhase
        {
            Idle = 0,
            OpeningNextScene = 1,
            EnteringPlayMode = 2,
            PreRoll = 3,
            WaitingClipStartTime = 4,
            RecordingReplay = 5,
            WaitingEndCard = 6,
            EndCardHold = 7,
            PostRoll = 8,
            StoppingRecorder = 9,
            WaitingFinalize = 10,
            Finishing = 11,
            Aborted = 12
        }

        [Serializable]
        internal class BatchSceneTarget
        {
            public string scenePath;
            public string sceneName;
            public int slot = 1;
            public bool isClip;
            public bool clipHasPlayer = true;
            public float clipStartTime;
            public float clipDuration;
            public string clipFilePath;
            public string outputBaseName;
        }

        [Serializable]
        internal class BatchConfig
        {
            public List<BatchSceneTarget> scenes = new List<BatchSceneTarget>();
            public int currentIndex;
            public int width = 1920;
            public int height = 1080;
            public float frameRate = 60f;
            public int preRollFrames = 2;
            public float postRollSeconds = 0.75f;
            public bool captureEndCardAnimation = true;
            public float endCardHoldSeconds = 4.0f;
            public bool clearLevelRecordsBeforeEachLevel;
            public bool captureAudio = true;
            public string outputFolderResolved;

            public bool checkOnly;                                  // replay without making a video
            public float allowedDriftSeconds = 0.5f;
            public int doneCount;
            public List<string> redo = new List<string>();          // runs that no longer match their level
        }

        private static BatchConfig s_Config;
        private static RecorderController s_RecorderController;
        private static RecorderControllerSettings s_ControllerSettings;
        private static MovieRecorderSettings s_MovieSettings;
        private static LevelEndCard s_CachedEndCard;

        private static int s_PreRollStartFrame;
        private static bool s_ReplayFinished;
        private static int s_HoldEndFrame;
        private static int s_EndCardWaitEndFrame;
        private static double s_PhaseStartRealtime;
        private static double s_FinalizeStartRealtime;
        private static double s_LastProgressRealtime;
        private static float s_LastProgress;
        private static string s_CurrentExpectedMp4;
        private static string s_CurrentTempMp4;      // the video is made under this name, so a failed one never erases a good one
        private static string s_FailReason;          // why the current run must be recorded again (null = fine)

        public static bool IsBatchActive => SessionState.GetBool(KeyActive, false);
        public static string LastCompletedMessage => SessionState.GetString(KeyLastMessage, string.Empty);

        public static string StatusSummary
        {
            get
            {
                if (!IsBatchActive)
                    return "Idle";

                BatchConfig cfg = GetConfig();
                BatchPhase phase = GetPhase();
                BatchSceneTarget activeTarget = (cfg != null && cfg.currentIndex >= 0 && cfg.currentIndex < cfg.scenes.Count)
                    ? cfg.scenes[cfg.currentIndex]
                    : null;
                string targetLabel = activeTarget != null
                    ? (activeTarget.isClip
                        ? activeTarget.outputBaseName
                        : string.Format(CultureInfo.InvariantCulture, "{0} (Slot {1})", activeTarget.outputBaseName, activeTarget.slot))
                    : "-";
                int total = cfg != null ? cfg.scenes.Count : 0;
                int displayIndex = cfg != null ? Mathf.Clamp(cfg.currentIndex + 1, 1, Mathf.Max(1, total)) : 0;
                return string.Format(
                    CultureInfo.InvariantCulture,
                    cfg != null && cfg.checkOnly ? "Checking [{0}/{1}] {2} — Phase: {3}" : "Recording [{0}/{1}] {2} — Phase: {3}",
                    displayIndex,
                    total,
                    targetLabel,
                    phase);
            }
        }

        static TrailerBatchCoordinator()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.update += OnEditorUpdate;
            if (IsBatchActive)
                s_Config = GetConfig();

            EditorApplication.delayCall += RestoreSaveIfForgotten;
        }

        // Unity closed or crashed in the middle of a replay: give the player's save back
        private static void RestoreSaveIfForgotten()
        {
            if (!IsBatchActive && !EditorApplication.isPlayingOrWillChangePlaymode)
                TrailerSaveGuard.Restore();
        }

        public static void StartBatch(BatchConfig config)
        {
            if (config == null || config.scenes == null || config.scenes.Count == 0)
                return;

            CleanupRecorder();
            ClearSessionKeys();
            ClearSingleActionKeys();
            if (!config.checkOnly)
                Directory.CreateDirectory(config.outputFolderResolved);

            s_Config = config;
            SessionState.SetString(KeyConfigJson, JsonUtility.ToJson(config));
            SessionState.SetBool(KeyStopRequested, false);
            SessionState.SetString(KeyLastMessage, string.Empty);
            SessionState.SetBool(KeyActive, true);
            SetPhase(BatchPhase.OpeningNextScene);

            OpenCurrentSceneAndPlay();
        }

        public static void RequestStop()
        {
            if (!IsBatchActive)
                return;

            SessionState.SetBool(KeyStopRequested, true);
            BatchPhase phase = GetPhase();

            if (!EditorApplication.isPlaying)
            {
                CleanupRecorder();
                TrailerReplayManager.ClearBatchMode();
                FinishBatchSession("Batch recording stopped before next scene.", revealOutput: false);
                return;
            }

            if (phase == BatchPhase.PreRoll
                || phase == BatchPhase.WaitingClipStartTime
                || phase == BatchPhase.RecordingReplay
                || phase == BatchPhase.WaitingEndCard
                || phase == BatchPhase.EndCardHold
                || phase == BatchPhase.PostRoll)
            {
                TransitionToStopRecorder();
            }
        }

        private static BatchPhase GetPhase()
        {
            return (BatchPhase)SessionState.GetInt(KeyPhase, (int)BatchPhase.Idle);
        }

        private static void SetPhase(BatchPhase phase)
        {
            SessionState.SetInt(KeyPhase, (int)phase);
        }

        private static BatchConfig GetConfig()
        {
            if (s_Config != null)
                return s_Config;

            string json = SessionState.GetString(KeyConfigJson, string.Empty);
            if (string.IsNullOrEmpty(json))
                return null;

            s_Config = JsonUtility.FromJson<BatchConfig>(json);
            return s_Config;
        }

        private static void SaveConfig(BatchConfig config)
        {
            s_Config = config;
            SessionState.SetString(KeyConfigJson, JsonUtility.ToJson(config));
        }

        public static void QueueSingleClipPlayModeAction(
            string scenePath,
            string sceneName,
            string clipFilePath,
            string clipName,
            bool isRerecord)
        {
            if (IsBatchActive || EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            ClearSingleActionKeys();
            SessionState.SetInt(KeySingleMode, isRerecord ? 2 : 1);
            SessionState.SetString(KeySingleClipPath, clipFilePath ?? string.Empty);
            SessionState.SetString(KeySingleSceneName, sceneName ?? string.Empty);
            SessionState.SetString(KeySingleClipName, clipName ?? string.Empty);

            string activeScenePath = SceneManager.GetActiveScene().path;
            if (!string.Equals(activeScenePath, scenePath, StringComparison.OrdinalIgnoreCase))
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            EditorApplication.isPlaying = true;
        }

        private static void ClearSingleActionKeys()
        {
            SessionState.EraseInt(KeySingleMode);
            SessionState.EraseString(KeySingleClipPath);
            SessionState.EraseString(KeySingleSceneName);
            SessionState.EraseString(KeySingleClipName);
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            // every replay ends here: the save comes back before anything else happens
            if (change == PlayModeStateChange.EnteredEditMode)
                TrailerSaveGuard.Restore();

            if (!IsBatchActive)
            {
                if (change == PlayModeStateChange.EnteredPlayMode && EditorApplication.isPlaying && Application.isPlaying)
                {
                    int singleMode = SessionState.GetInt(KeySingleMode, 0);
                    if (singleMode != 0)
                    {
                        string clipPath = SessionState.GetString(KeySingleClipPath, string.Empty);
                        string sceneName = SessionState.GetString(KeySingleSceneName, string.Empty);
                        string clipName = SessionState.GetString(KeySingleClipName, string.Empty);
                        ClearSingleActionKeys();

                        if (singleMode == 1)
                            TrailerReplayManager.StartSingleClipPreview(clipPath);
                        else if (singleMode == 2)
                            TrailerReplayManager.ArmClipOverwriteTarget(clipPath, sceneName, clipName);
                    }
                }
                else if (change == PlayModeStateChange.EnteredEditMode && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    ClearSingleActionKeys();
                }

                return;
            }

            BatchPhase phase = GetPhase();

            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                if (phase == BatchPhase.EnteringPlayMode && EditorApplication.isPlaying && Application.isPlaying)
                {
                    TrailerReplayManager.ArmBatchWait();
                    s_PreRollStartFrame = Time.frameCount;
                    SetPhase(BatchPhase.PreRoll);
                }
            }
            else if (change == PlayModeStateChange.ExitingPlayMode)
            {
                // User manually pressed Stop in the Editor toolbar mid-capture.
                if (phase != BatchPhase.OpeningNextScene && phase != BatchPhase.Finishing)
                {
                    CleanupRecorder();
                    TrailerReplayManager.ClearBatchMode();
                    SetPhase(BatchPhase.Aborted);
                }
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                if (phase == BatchPhase.OpeningNextScene)
                {
                    OpenCurrentSceneAndPlay();
                }
                else if (phase == BatchPhase.Finishing)
                {
                    BatchConfig cfg = GetConfig();
                    bool wasStopped = SessionState.GetBool(KeyStopRequested, false);
                    FinishBatchSession(MakeSummary(cfg, wasStopped), revealOutput: cfg != null && !cfg.checkOnly && cfg.doneCount > 0);
                }
                else if (phase == BatchPhase.Aborted)
                {
                    string why = SessionState.GetString(KeyLastMessage, string.Empty);
                    FinishBatchSession(string.IsNullOrEmpty(why) ? "Batch recording aborted." : "Aborted: " + why, revealOutput: false);
                }
            }
        }

        private static string MakeSummary(BatchConfig cfg, bool wasStopped)
        {
            if (cfg == null) return "Done.";

            string summary = string.Format(
                CultureInfo.InvariantCulture,
                cfg.checkOnly ? "{0}: {1} run(s) still match their level." : "{0}: {1} video(s) exported.",
                wasStopped ? "Stopped" : "Finished",
                cfg.doneCount);

            if (cfg.redo.Count > 0)
                summary += string.Format(CultureInfo.InvariantCulture, "\n{0} run(s) to RECORD AGAIN:\n- ", cfg.redo.Count) + string.Join("\n- ", cfg.redo);

            return summary;
        }

        private static void OnEditorUpdate()
        {
            if (!IsBatchActive)
                return;

            BatchPhase phase = GetPhase();
            if (!EditorApplication.isPlaying || !Application.isPlaying)
            {
                // Recover cleanly if a previous batch crashed or left an active Play-Mode phase while stuck in Edit Mode.
                if (!EditorApplication.isPlayingOrWillChangePlaymode
                    && phase != BatchPhase.Idle
                    && phase != BatchPhase.OpeningNextScene
                    && phase != BatchPhase.Finishing
                    && phase != BatchPhase.Aborted)
                {
                    CleanupRecorder();
                    TrailerReplayManager.ClearBatchMode();
                    FinishBatchSession("Cleared stale batch state from interrupted session.", revealOutput: false);
                }
                return;
            }

            BatchConfig cfg = GetConfig();
            if (cfg == null)
            {
                AbortAndExitPlayMode("Batch configuration missing in SessionState.");
                return;
            }

            bool stopRequested = SessionState.GetBool(KeyStopRequested, false);

            switch (phase)
            {
                case BatchPhase.EnteringPlayMode:
                    TrailerReplayManager.ArmBatchWait();
                    s_PreRollStartFrame = Time.frameCount;
                    SetPhase(BatchPhase.PreRoll);
                    break;

                case BatchPhase.PreRoll:
                    if (stopRequested)
                    {
                        SetPhase(BatchPhase.Finishing);
                        TrailerReplayManager.ClearBatchMode();
                        EditorApplication.isPlaying = false;
                        return;
                    }

                    if (!TrailerReplayManager.IsReplaying)
                        TrailerReplayManager.ArmBatchWait();

                    if (Time.frameCount - s_PreRollStartFrame >= cfg.preRollFrames)
                        BeginRecordingAndReplay(cfg);
                    break;

                case BatchPhase.WaitingClipStartTime:
                    if (stopRequested)
                    {
                        SetPhase(BatchPhase.Finishing);
                        TrailerReplayManager.ClearBatchMode();
                        EditorApplication.isPlaying = false;
                        return;
                    }

                    if (s_ReplayFinished || HasSceneChangedForActiveClip(cfg))
                    {
                        Debug.LogWarning("[TrailerBatchRecorder] Scene ended before ClipStartTime was reached.");
                        CompleteCurrentSceneCapture(cfg);
                        return;
                    }

                    if (TrailerReplayManager.PlayerlessClipPhase != TimedClipPlaybackPhase.WaitingStartTime)
                        StartRecorderForPendingClip(cfg);
                    break;

                case BatchPhase.RecordingReplay:
                    if (!string.IsNullOrEmpty(TrailerReplayManager.RunMismatch))
                    {
                        // the run no longer matches the level: no broken video, on to the next one
                        s_FailReason = TrailerReplayManager.RunMismatch;
                        TransitionToStopRecorder();
                    }
                    else if (stopRequested || HasSceneChangedForActiveClip(cfg) || IsReplayStuck(cfg))
                    {
                        TransitionToStopRecorder();
                    }
                    else if (s_ReplayFinished)
                    {
                        if (cfg.checkOnly)
                            TransitionToStopRecorder();
                        else
                            BeginAfterReplayWait(cfg);
                    }
                    break;

                case BatchPhase.WaitingEndCard:
                    if (stopRequested || HasSceneChangedForActiveClip(cfg))
                    {
                        TransitionToStopRecorder();
                        break;
                    }

                    if (IsEndCardVisible())
                    {
                        s_HoldEndFrame = FrameAfter(cfg, cfg.endCardHoldSeconds);
                        s_PhaseStartRealtime = EditorApplication.timeSinceStartup;
                        SetPhase(BatchPhase.EndCardHold);
                        break;
                    }

                    if (Time.frameCount >= s_EndCardWaitEndFrame
                        || EditorApplication.timeSinceStartup - s_PhaseStartRealtime >= 90.0)
                    {
                        s_HoldEndFrame = FrameAfter(cfg, cfg.postRollSeconds);
                        s_PhaseStartRealtime = EditorApplication.timeSinceStartup;
                        SetPhase(BatchPhase.PostRoll);
                    }
                    break;

                case BatchPhase.EndCardHold:
                    if (stopRequested
                        || Time.frameCount >= s_HoldEndFrame
                        || EditorApplication.timeSinceStartup - s_PhaseStartRealtime >= cfg.endCardHoldSeconds * 30.0 + 60.0)
                    {
                        TransitionToStopRecorder();
                    }
                    break;

                case BatchPhase.PostRoll:
                    if (stopRequested
                        || HasSceneChangedForActiveClip(cfg)
                        || Time.frameCount >= s_HoldEndFrame
                        || EditorApplication.timeSinceStartup - s_PhaseStartRealtime >= cfg.postRollSeconds * 30.0 + 60.0)
                    {
                        TransitionToStopRecorder();
                    }
                    break;

                case BatchPhase.StoppingRecorder:
                    if (s_RecorderController != null && s_RecorderController.IsRecording())
                        s_RecorderController.StopRecording();

                    s_FinalizeStartRealtime = EditorApplication.timeSinceStartup;
                    SetPhase(BatchPhase.WaitingFinalize);
                    break;

                case BatchPhase.WaitingFinalize:
                    bool stillRecording = s_RecorderController != null && s_RecorderController.IsRecording();
                    double elapsedFinalize = EditorApplication.timeSinceStartup - s_FinalizeStartRealtime;

                    // the encoder may still hold the file for a moment: try again until it lets go
                    if (elapsedFinalize >= 10.0 || (!stillRecording && elapsedFinalize >= 0.25 && TryFinalizeVideo(cfg)))
                        CompleteCurrentSceneCapture(cfg);
                    break;
            }
        }

        private static void OpenCurrentSceneAndPlay()
        {
            BatchConfig cfg = GetConfig();
            if (cfg == null || cfg.currentIndex < 0 || cfg.currentIndex >= cfg.scenes.Count)
            {
                FinishBatchSession("Batch capture complete.", revealOutput: true);
                return;
            }

            BatchSceneTarget target = cfg.scenes[cfg.currentIndex];
            if (!File.Exists(target.scenePath))
            {
                Debug.LogError(string.Format(CultureInfo.InvariantCulture, "[TrailerBatchRecorder] Scene not found: {0}", target.scenePath));
                FinishBatchSession("Batch failed: missing scene " + target.scenePath, revealOutput: false);
                return;
            }

            s_FailReason = null;
            s_CurrentExpectedMp4 = null;
            s_CurrentTempMp4 = null;

            EditorSceneManager.OpenScene(target.scenePath, OpenSceneMode.Single);

            // photo of the real save: the replay will finish the level, and that must not count
            TrailerSaveGuard.Begin(target.sceneName, skipPowerCards: !target.isClip);
            if (cfg.clearLevelRecordsBeforeEachLevel && !target.isClip)
                TrailerReplayManager.ClearLevelRecords(target.sceneName);

            SetPhase(BatchPhase.EnteringPlayMode);
            EditorApplication.isPlaying = true;
        }

        private static BatchSceneTarget GetActiveTarget(BatchConfig cfg)
        {
            if (cfg == null || cfg.scenes == null || cfg.currentIndex < 0 || cfg.currentIndex >= cfg.scenes.Count)
                return null;

            return cfg.scenes[cfg.currentIndex];
        }

        private static bool HasSceneChangedForActiveClip(BatchConfig cfg)
        {
            BatchSceneTarget activeTarget = GetActiveTarget(cfg);
            if (activeTarget == null || !activeTarget.isClip)
                return false;

            if (TrailerReplayManager.EndedBySceneTransition)
                return true;

            string activeSceneName = SceneManager.GetActiveScene().name;
            return !string.IsNullOrEmpty(activeTarget.sceneName)
                && !string.Equals(activeSceneName, activeTarget.sceneName, StringComparison.Ordinal);
        }

        // The number of the frame that comes "seconds" of VIDEO later (a slow computer needs more real time for it)
        private static int FrameAfter(BatchConfig cfg, float seconds)
        {
            float rate = Time.captureDeltaTime > 0f ? 1f / Time.captureDeltaTime : cfg.frameRate;
            return Time.frameCount + Mathf.CeilToInt(seconds * rate);
        }

        // Nothing moved for 20 real seconds: the replay waits for something that never comes
        private static bool IsReplayStuck(BatchConfig cfg)
        {
            BatchSceneTarget target = GetActiveTarget(cfg);
            if (target == null) return false;

            float progress = target.isClip ? TrailerReplayManager.PlaybackClipElapsed : TrailerReplayManager.PlaybackFrameIndex;
            if (target.isClip && !target.clipHasPlayer)
                progress += TrailerReplayManager.PlayerlessClipRemainingSeconds;

            if (EditorApplication.isPaused || s_LastProgressRealtime <= 0.0 || !Mathf.Approximately(progress, s_LastProgress))
            {
                s_LastProgress = progress;
                s_LastProgressRealtime = EditorApplication.timeSinceStartup;
                return false;
            }

            if (EditorApplication.timeSinceStartup - s_LastProgressRealtime < 20.0) return false;

            s_FailReason = "the replay got stuck";
            TrailerReplayManager.ReportStuckReplay();
            Debug.LogWarning("[TrailerBatchRecorder] " + GetTargetOutputBaseName(target) + ": the replay got stuck, skipped.");
            return true;
        }

        private static void BeginAfterReplayWait(BatchConfig cfg)
        {
            s_PhaseStartRealtime = EditorApplication.timeSinceStartup;
            BatchSceneTarget activeTarget = GetActiveTarget(cfg);

            if (HasSceneChangedForActiveClip(cfg))
            {
                TransitionToStopRecorder();
                return;
            }

            if (activeTarget != null && activeTarget.isClip && !activeTarget.clipHasPlayer)
            {
                TransitionToStopRecorder();
                return;
            }

            bool skipEndCard = activeTarget != null && activeTarget.isClip;

            if (cfg.captureEndCardAnimation && !skipEndCard)
            {
                LevelManager level = LevelManager.Instance != null
                    ? LevelManager.Instance
                    : UnityEngine.Object.FindFirstObjectByType<LevelManager>();
                s_CachedEndCard = UnityEngine.Object.FindFirstObjectByType<LevelEndCard>(FindObjectsInactive.Include);

                if (s_CachedEndCard != null && (level == null || level.ShowEndCard))
                {
                    if (IsEndCardVisible())
                    {
                        s_HoldEndFrame = FrameAfter(cfg, cfg.endCardHoldSeconds);
                        SetPhase(BatchPhase.EndCardHold);
                        return;
                    }

                    // Allow time for any remaining portal dive + OpenDelay (0.05s) before falling back.
                    s_EndCardWaitEndFrame = FrameAfter(cfg, 3f);
                    SetPhase(BatchPhase.WaitingEndCard);
                    return;
                }
            }

            s_HoldEndFrame = FrameAfter(cfg, cfg.postRollSeconds);
            SetPhase(BatchPhase.PostRoll);
        }

        private static bool IsEndCardVisible()
        {
            if (s_CachedEndCard == null)
                s_CachedEndCard = UnityEngine.Object.FindFirstObjectByType<LevelEndCard>(FindObjectsInactive.Include);

            return s_CachedEndCard != null
                && s_CachedEndCard.CardCanvas != null
                && s_CachedEndCard.CardCanvas.enabled
                && s_CachedEndCard.CardCanvas.gameObject.activeInHierarchy;
        }

        private static void BeginRecordingAndReplay(BatchConfig cfg)
        {
            if (cfg.currentIndex < 0 || cfg.currentIndex >= cfg.scenes.Count)
            {
                AbortAndExitPlayMode("Invalid batch scene index.");
                return;
            }

            BatchSceneTarget target = cfg.scenes[cfg.currentIndex];
            if (target.isClip)
            {
                if (string.IsNullOrEmpty(target.clipFilePath) || !File.Exists(target.clipFilePath))
                {
                    AbortAndExitPlayMode(string.Format(CultureInfo.InvariantCulture, "Missing clip file for {0}: {1}", target.sceneName, target.clipFilePath));
                    return;
                }
            }
            else if (!TrailerReplayManager.HasReplay(target.sceneName, target.slot))
            {
                AbortAndExitPlayMode(string.Format(CultureInfo.InvariantCulture, "Missing slot{0} replay for {1}.", target.slot, target.sceneName));
                return;
            }

            string outputBaseName = GetTargetOutputBaseName(target);
            TrailerReplayManager.AllowedDriftSeconds = cfg.allowedDriftSeconds;
            s_LastProgressRealtime = 0.0;

            try
            {
                if (target.isClip && !target.clipHasPlayer)
                {
                    s_ReplayFinished = false;
                    s_CachedEndCard = null;
                    TrailerReplayManager.OnReplayFinished -= HandleReplayFinished;
                    TrailerReplayManager.OnReplayFinished += HandleReplayFinished;

                    if (!TrailerReplayManager.BeginBatchClipReplay(target.clipFilePath, holdNeutralAfterFinish: true))
                    {
                        AbortAndExitPlayMode("Failed to start timed clip playback for " + outputBaseName);
                        return;
                    }

                    if (TrailerReplayManager.PlayerlessClipPhase == TimedClipPlaybackPhase.WaitingStartTime)
                    {
                        s_PhaseStartRealtime = EditorApplication.timeSinceStartup;
                        SetPhase(BatchPhase.WaitingClipStartTime);
                        return;
                    }

                    if (!StartUnityRecorder(cfg, target.sceneName, outputBaseName))
                        return;

                    TrailerReplayManager.BeginTimedCaptureCountdown();
                    SetPhase(BatchPhase.RecordingReplay);
                    return;
                }

                if (!StartUnityRecorder(cfg, target.sceneName, outputBaseName))
                    return;

                s_ReplayFinished = false;
                s_CachedEndCard = null;
                TrailerReplayManager.OnReplayFinished -= HandleReplayFinished;
                TrailerReplayManager.OnReplayFinished += HandleReplayFinished;

                bool started = target.isClip
                    ? TrailerReplayManager.BeginBatchClipReplay(target.clipFilePath, holdNeutralAfterFinish: true)
                    : TrailerReplayManager.BeginBatchReplay(target.sceneName, target.slot, holdNeutralAfterFinish: true);

                if (!started)
                {
                    AbortAndExitPlayMode("Failed to start replay playback for " + outputBaseName);
                    return;
                }

                SetPhase(BatchPhase.RecordingReplay);
            }
            catch (Exception ex)
            {
                AbortAndExitPlayMode("Exception starting recording: " + ex.Message);
            }
        }

        private static void StartRecorderForPendingClip(BatchConfig cfg)
        {
            if (cfg.currentIndex < 0 || cfg.currentIndex >= cfg.scenes.Count)
            {
                AbortAndExitPlayMode("Invalid batch scene index.");
                return;
            }

            BatchSceneTarget target = cfg.scenes[cfg.currentIndex];
            string outputBaseName = GetTargetOutputBaseName(target);

            try
            {
                if (!StartUnityRecorder(cfg, target.sceneName, outputBaseName))
                    return;

                TrailerReplayManager.BeginTimedCaptureCountdown();
                SetPhase(BatchPhase.RecordingReplay);
            }
            catch (Exception ex)
            {
                AbortAndExitPlayMode("Exception starting timed clip recording: " + ex.Message);
            }
        }

        private static string GetTargetOutputBaseName(BatchSceneTarget target)
        {
            if (!string.IsNullOrEmpty(target.outputBaseName))
                return target.outputBaseName;

            if (target.isClip)
                return target.sceneName + "_clip";

            return target.slot == 2 ? target.sceneName + "_Fast" : target.sceneName + "_Diamonds";
        }

        private static bool StartUnityRecorder(BatchConfig cfg, string sceneName, string outputBaseName)
        {
            // only checking the runs: nothing to film
            if (cfg.checkOnly) return true;

            Directory.CreateDirectory(cfg.outputFolderResolved);
            s_CurrentExpectedMp4 = Path.Combine(cfg.outputFolderResolved, outputBaseName + ".mp4");
            string tempBaseName = outputBaseName + "_recording";
            s_CurrentTempMp4 = Path.Combine(cfg.outputFolderResolved, tempBaseName + ".mp4");
            if (File.Exists(s_CurrentTempMp4))
                File.Delete(s_CurrentTempMp4);

            s_ControllerSettings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            s_ControllerSettings.hideFlags = HideFlags.DontSave;
            s_ControllerSettings.SetRecordModeToManual();
            s_ControllerSettings.FrameRatePlayback = FrameRatePlayback.Constant;
            s_ControllerSettings.FrameRate = cfg.frameRate;
            s_ControllerSettings.CapFrameRate = true;
            s_ControllerSettings.ExitPlayMode = false;

            s_MovieSettings = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            s_MovieSettings.hideFlags = HideFlags.DontSave;
            s_MovieSettings.name = "TrailerMovieRecorder";
            s_MovieSettings.Enabled = true;
            s_MovieSettings.CaptureAudio = cfg.captureAudio;
            s_MovieSettings.CaptureAlpha = false;
            s_MovieSettings.ImageInputSettings = new GameViewInputSettings
            {
                OutputWidth = cfg.width,
                OutputHeight = cfg.height
            };
            s_MovieSettings.EncoderSettings = new CoreEncoderSettings
            {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
            };
            s_MovieSettings.OutputFile = Path.Combine(cfg.outputFolderResolved, tempBaseName).Replace('\\', '/');

            s_ControllerSettings.AddRecorderSettings(s_MovieSettings);
            s_RecorderController = new RecorderController(s_ControllerSettings);
            s_RecorderController.PrepareRecording();

            if (!s_RecorderController.StartRecording())
            {
                AbortAndExitPlayMode("Unity Recorder failed to start recording for " + sceneName);
                return false;
            }

            return true;
        }

        private static void HandleReplayFinished()
        {
            s_ReplayFinished = true;
        }

        private static void TransitionToStopRecorder()
        {
            s_CachedEndCard = null;
            TrailerReplayManager.OnReplayFinished -= HandleReplayFinished;
            if (s_RecorderController != null && s_RecorderController.IsRecording())
                s_RecorderController.StopRecording();

            s_FinalizeStartRealtime = EditorApplication.timeSinceStartup;
            SetPhase(BatchPhase.WaitingFinalize);
        }

        // The video is complete: give it its real name (or delete it when the run was not good).
        // Returns false while the file is still in use.
        private static bool TryFinalizeVideo(BatchConfig cfg)
        {
            if (cfg.checkOnly || string.IsNullOrEmpty(s_CurrentTempMp4) || !File.Exists(s_CurrentTempMp4))
                return true;

            try
            {
                // stopped by hand or not matching: the older good video stays
                if (!string.IsNullOrEmpty(s_FailReason) || SessionState.GetBool(KeyStopRequested, false))
                {
                    File.Delete(s_CurrentTempMp4);
                    return true;
                }

                if (File.Exists(s_CurrentExpectedMp4))
                    File.Delete(s_CurrentExpectedMp4);

                File.Move(s_CurrentTempMp4, s_CurrentExpectedMp4);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static void CompleteCurrentSceneCapture(BatchConfig cfg)
        {
            CleanupRecorder();
            TrailerReplayManager.ClearBatchMode();

            bool stopped = SessionState.GetBool(KeyStopRequested, false);

            if (!string.IsNullOrEmpty(s_FailReason))
            {
                cfg.redo.Add(GetTargetOutputBaseName(cfg.scenes[cfg.currentIndex]) + ": " + s_FailReason);
            }
            else if (cfg.checkOnly)
            {
                if (!stopped) cfg.doneCount++;
            }
            else if (!string.IsNullOrEmpty(s_CurrentExpectedMp4) && File.Exists(s_CurrentExpectedMp4) && !File.Exists(s_CurrentTempMp4))
            {
                cfg.doneCount++;
                Debug.Log(string.Format(CultureInfo.InvariantCulture, "[TrailerBatchRecorder] Exported: {0}", s_CurrentExpectedMp4));
            }
            else
            {
                Debug.LogWarning(string.Format(CultureInfo.InvariantCulture, "[TrailerBatchRecorder] No finished video for {0} (an unfinished one may be at {1})", GetTargetOutputBaseName(cfg.scenes[cfg.currentIndex]), s_CurrentTempMp4));
            }

            cfg.currentIndex++;
            SaveConfig(cfg);

            bool stopRequested = SessionState.GetBool(KeyStopRequested, false);
            if (stopRequested || cfg.currentIndex >= cfg.scenes.Count)
                SetPhase(BatchPhase.Finishing);
            else
                SetPhase(BatchPhase.OpeningNextScene);

            EditorApplication.isPlaying = false;
        }

        private static void AbortAndExitPlayMode(string reason)
        {
            Debug.LogError("[TrailerBatchRecorder] " + reason);
            CleanupRecorder();
            TrailerReplayManager.ClearBatchMode();
            SessionState.SetString(KeyLastMessage, reason);
            SetPhase(BatchPhase.Aborted);
            EditorApplication.isPlaying = false;
        }

        private static void CleanupRecorder()
        {
            s_CachedEndCard = null;
            TrailerReplayManager.OnReplayFinished -= HandleReplayFinished;

            if (s_RecorderController != null)
            {
                if (s_RecorderController.IsRecording())
                    s_RecorderController.StopRecording();
                s_RecorderController = null;
            }

            if (s_MovieSettings != null)
            {
                UnityEngine.Object.DestroyImmediate(s_MovieSettings);
                s_MovieSettings = null;
            }

            if (s_ControllerSettings != null)
            {
                UnityEngine.Object.DestroyImmediate(s_ControllerSettings);
                s_ControllerSettings = null;
            }
        }

        private static void ClearSessionKeys()
        {
            SessionState.EraseBool(KeyActive);
            SessionState.EraseInt(KeyPhase);
            SessionState.EraseString(KeyConfigJson);
            SessionState.EraseBool(KeyStopRequested);
            s_Config = null;
        }

        private static void FinishBatchSession(string summaryMessage, bool revealOutput)
        {
            BatchConfig cfg = GetConfig();
            string outputFolder = cfg != null ? cfg.outputFolderResolved : string.Empty;

            ClearSessionKeys();
            SessionState.SetString(KeyLastMessage, summaryMessage);

            Debug.Log("[TrailerBatchRecorder] " + summaryMessage);

            if (revealOutput && !string.IsNullOrEmpty(outputFolder) && Directory.Exists(outputFolder))
            {
                string[] mp4s = Directory.GetFiles(outputFolder, "*.mp4");
                string revealTarget = mp4s.Length > 0 ? mp4s[mp4s.Length - 1] : outputFolder;
                EditorUtility.RevealInFinder(revealTarget);
            }
        }
    }

    // Reads the 3 chip times of a level straight from its scene file (without opening the scene)
    internal static class TrailerStarTimes
    {
        public static bool TryRead(string scenePath, out float three, out float two, out float one)
        {
            three = 0f;
            two = 0f;
            one = 0f;

            if (!File.Exists(scenePath)) return false;

            bool has3 = false;
            bool has2 = false;
            bool has1 = false;
            string wanted = null;

            foreach (string raw in File.ReadLines(scenePath))
            {
                if (has3 && has2 && has1) break;

                // a value changed on the prefab: "propertyPath: ThreeStarTime", then "value: 18" on the next line
                if (wanted != null)
                {
                    string value = raw.Trim();
                    if (value.StartsWith("value:", StringComparison.Ordinal))
                        Store(wanted, value.Substring(6), ref three, ref two, ref one, ref has3, ref has2, ref has1);
                    wanted = null;
                    continue;
                }

                if (raw.IndexOf("StarTime", StringComparison.Ordinal) < 0) continue;

                string line = raw.Trim();
                if (line.StartsWith("propertyPath:", StringComparison.Ordinal))
                {
                    wanted = line.Substring(13).Trim();
                    continue;
                }

                // a LevelManager placed directly in the scene: "ThreeStarTime: 18"
                int colon = line.IndexOf(':');
                if (colon > 0)
                    Store(line.Substring(0, colon), line.Substring(colon + 1), ref three, ref two, ref one, ref has3, ref has2, ref has1);
            }

            return has3 && has2 && has1;
        }

        private static void Store(string name, string text, ref float three, ref float two, ref float one, ref bool has3, ref bool has2, ref bool has1)
        {
            if (!float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)) return;

            switch (name)
            {
                case "ThreeStarTime": three = value; has3 = true; break;
                case "TwoStarTime": two = value; has2 = true; break;
                case "OneStarTime": one = value; has1 = true; break;
            }
        }
    }
}
#endif