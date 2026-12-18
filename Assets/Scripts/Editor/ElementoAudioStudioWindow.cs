#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Elemento.Audio;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Elemento.Editor
{
    /// <summary>
    /// Elemento > Audio > Audio Studio Mixer
    ///   1. Live mixer (Play Mode): transport, bar scrubber, A/B compare on the same bar, flow, layers solo/mute, hub quadrants
    ///   2. Engine settings: mix trims and "the music answers the game sounds" switches (saved with the scene, Undo works)
    ///   3. Scene Music table: one line per Build Settings scene, choose its track, Apply (asks first, then saves those scenes)
    ///   4. WebGL bake: renders a track to a .wav for browser builds, or every track the Build Settings scenes use (asks first)
    /// Nothing is created or saved without a confirmation window first.
    /// </summary>
    public class ElementoAudioStudioWindow : EditorWindow
    {
        private static readonly string[] QuadNames = { "Fire", "Earth", "Air", "Water", "Core" };
        private const string BakeFolder = "Assets/Audio/MusicBaked_WebGL";

        private MusicTrackAsset _slotA;
        private MusicTrackAsset _slotB;
        private MusicTrackAsset _bakeTrack;
        private int _soloLayerIndex = -1;
        private Vector2 _scroll;
        private string _status = "";

        private bool _showLive = true, _showSettings = true, _showScenes = true, _showBake = false;

        // ---------------------------------------------------------------- scene table
        [Serializable]
        private class SceneRow
        {
            public string Path;
            public string Name;
            public int EngineCount;
            public string EnginePath;           // hierarchy path of the engine that plays ("LevelCore/Music")
            public MusicTrackAsset Current;     // the track saved in the scene now
            public MusicTrackAsset Chosen;      // the track picked in this window
            public bool PlayOnStart;
            public int OldMusicVolume;          // old MusicVolume scripts still in the scene
        }
        [SerializeField] private List<SceneRow> _rows = new List<SceneRow>();
        private string _sceneFilter = "";

        [MenuItem("Elemento/Audio/Audio Studio Mixer")]
        public static void ShowWindow()
        {
            var win = GetWindow<ElementoAudioStudioWindow>("Audio Studio Mixer");
            win.minSize = new Vector2(480f, 560f);
            win.Show();
        }

        // redraw ~10 times a second in Play Mode so the readout moves
        private void OnInspectorUpdate()
        {
            if (EditorApplication.isPlaying) Repaint();
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField("ELEMENTO — Audio Studio Mixer", EditorStyles.boldLabel);

            ElementoMusicEngine engine = FindPlayingEngine();
            DrawToolbar(engine);

            if (!string.IsNullOrEmpty(_status))
                EditorGUILayout.HelpBox(_status, MessageType.None);

            EditorGUILayout.Space(4);
            if (engine == null)
            {
                EditorGUILayout.HelpBox(
                    "No ElementoMusicEngine in the open scene.\n" +
                    "Levels: it lives on LevelCore > Music (see the guide). Other scenes: add a 'Music' object with the button below.",
                    MessageType.Warning);
                EditorGUI.BeginDisabledGroup(EditorApplication.isPlaying);
                if (GUILayout.Button("Create 'Music' GameObject...", GUILayout.Height(24)))
                    CreateMusicObject();
                EditorGUI.EndDisabledGroup();
            }
            else
            {
                _showLive = EditorGUILayout.Foldout(_showLive, "1. Live Mixer (Play Mode)", true, EditorStyles.foldoutHeader);
                if (_showLive)
                {
                    DrawTransport(engine);
                    DrawAbCompare(engine);
                    DrawMeters(engine);
                    DrawLayersAndQuads(engine);
                }

                _showSettings = EditorGUILayout.Foldout(_showSettings, "2. Engine Settings (this scene)", true, EditorStyles.foldoutHeader);
                if (_showSettings) DrawEngineSettings(engine);
            }

            EditorGUILayout.Space(6);
            _showScenes = EditorGUILayout.Foldout(_showScenes, "3. Scene Music (all Build Settings scenes)", true, EditorStyles.foldoutHeader);
            if (_showScenes) DrawSceneTable();

            EditorGUILayout.Space(6);
            _showBake = EditorGUILayout.Foldout(_showBake, "4. WebGL Bake (browser builds only)", true, EditorStyles.foldoutHeader);
            if (_showBake) DrawBake(engine);

            EditorGUILayout.EndScrollView();
        }

        // The engine that really plays: the Instance in Play Mode, otherwise the one with a track (the empty LevelCore one steps aside)
        private static ElementoMusicEngine FindPlayingEngine()
        {
            if (ElementoMusicEngine.Instance != null) return ElementoMusicEngine.Instance;
            ElementoMusicEngine[] all = FindObjectsByType<ElementoMusicEngine>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (all.Length == 0) return null;
            foreach (ElementoMusicEngine e in all)
                if (e.Track != null) return e;
            return all[0];
        }

        private void DrawToolbar(ElementoMusicEngine engine)
        {
            EditorGUILayout.BeginHorizontal();
            // through the menu, so this window still compiles if the importer script is missing
            if (GUILayout.Button("Strudel Importer...", GUILayout.Height(24)) &&
                !EditorApplication.ExecuteMenuItem("Elemento/Audio/Import Strudel Track"))
                _status = "The Strudel Importer is not in this project: add ElementoStrudelImporter.cs to Assets/Scripts/Editor/.";
            if (GUILayout.Button("SFX Generator...", GUILayout.Height(24)) &&
                !EditorApplication.ExecuteMenuItem("Elemento/Audio/Retro Electro SFX Generator"))
                _status = "The SFX Generator is not in this project: add ElementoElectroSfxGenerator.cs to Assets/Scripts/Editor/.";
            if (engine != null && GUILayout.Button("Select Engine", GUILayout.Height(24)))
            {
                Selection.activeGameObject = engine.gameObject;
                EditorGUIUtility.PingObject(engine.gameObject);
            }
            if (GUILayout.Button(EditorApplication.isPlaying ? "■ Stop" : "▶ Play", GUILayout.Width(70), GUILayout.Height(24)))
                EditorApplication.isPlaying = !EditorApplication.isPlaying;
            EditorGUILayout.EndHorizontal();
        }

        private void CreateMusicObject()
        {
            if (!EditorUtility.DisplayDialog("Create Music Object",
                    "Creates ONE new GameObject named 'Music' (AudioSource + ElementoMusicEngine) at the top of the active scene.\n" +
                    "For levels, prefer LevelCore > Music (it is in every level already).\n\nProceed?",
                    "Create", "Cancel"))
                return;

            var go = new GameObject("Music");
            go.AddComponent<ElementoMusicEngine>();   // adds the AudioSource by itself (RequireComponent)
            Undo.RegisterCreatedObjectUndo(go, "Create Elemento Music Object");
            Selection.activeGameObject = go;
            _status = "Created 'Music'. Drag a track into its Track field, then save the scene (Ctrl+S).";
        }

        // ================================================================ 1. LIVE MIXER

        private void DrawTransport(ElementoMusicEngine engine)
        {
            EditorGUILayout.BeginVertical("box");
            MusicTrackAsset track = engine.Track;
            int totalBars = track != null ? Mathf.Max(1, track.TotalBars) : 1;

            EditorGUILayout.LabelField("Now: " + (track != null ? track.TrackName : "(no Track)") + "   on   " + engine.gameObject.name, EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                $"Bar {engine.CurrentBar + 1}/{totalBars}  ·  Beat {engine.CurrentBeat + 1}/4  ·  {engine.EffectiveBpm:0.0} BPM  ·  Flashes {(GameSettings.Flashes ? "ON" : "OFF")}",
                EditorStyles.miniLabel);

            EditorGUI.BeginDisabledGroup(!EditorApplication.isPlaying);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(engine.IsPlaying ? "■ Stop Music" : "▶ Play Track", GUILayout.Height(24)))
            {
                if (engine.IsPlaying) engine.StopPlayback();
                else if (track != null) engine.LoadTrack(track, true);
            }
            if (GUILayout.Button("Death Dip", GUILayout.Height(24))) engine.TriggerDeathDip();
            if (GUILayout.Button("Stomp Accent", GUILayout.Height(24))) engine.TriggerInKeyHazardAccent();
            if (GUILayout.Button("Unlock Layer", GUILayout.Height(24))) engine.UnlockNextLayer();
            if (GUILayout.Button("Flow +0.3", GUILayout.Height(24))) engine.AddFlowBurst(0.3f);
            EditorGUILayout.EndHorizontal();

            // Bar scrubber: jumps on release of a whole bar, so dragging does not chop the sound every frame
            float curBar = (float)engine.CurrentBarPosition;
            EditorGUI.BeginChangeCheck();
            float nextBar = EditorGUILayout.Slider("Bar Scrubber", curBar, 0f, Mathf.Max(0.01f, totalBars - 0.05f));
            if (EditorGUI.EndChangeCheck() && Mathf.Floor(nextBar) != Mathf.Floor(curBar))
                engine.SeekToBar(Mathf.Floor(nextBar));

            // 32-bar tracks: jump to each act
            if (totalBars == 32)
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Act 1 (1–8)")) engine.SeekToBar(0);
                if (GUILayout.Button("Act 2 (9–16)")) engine.SeekToBar(8);
                if (GUILayout.Button("Act 3 (17–24)")) engine.SeekToBar(16);
                if (GUILayout.Button("Act 4 (25–32)")) engine.SeekToBar(24);
                EditorGUILayout.EndHorizontal();
            }

            engine.OverrideFlowManually = EditorGUILayout.Toggle("Override Flow Manually", engine.OverrideFlowManually);
            if (engine.OverrideFlowManually)
                engine.ManualFlowSlider = EditorGUILayout.Slider("Manual Flow", engine.ManualFlowSlider, 0f, 1f);

            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndVertical();
        }

        private void DrawAbCompare(ElementoMusicEngine engine)
        {
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("A/B Compare (switches on the same bar)", EditorStyles.boldLabel);

            if (_slotA == null && engine.Track != null) _slotA = engine.Track;
            _slotA = (MusicTrackAsset)EditorGUILayout.ObjectField("Slot A", _slotA, typeof(MusicTrackAsset), false);
            _slotB = (MusicTrackAsset)EditorGUILayout.ObjectField("Slot B", _slotB, typeof(MusicTrackAsset), false);

            EditorGUI.BeginDisabledGroup(!EditorApplication.isPlaying);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("▶ A") && _slotA != null) engine.LoadTrackSeamless(_slotA);
            if (GUILayout.Button("▶ B") && _slotB != null) engine.LoadTrackSeamless(_slotB);
            string tag = engine.Track == _slotA ? " (A playing)" : engine.Track == _slotB ? " (B playing)" : "";
            if (GUILayout.Button("⇄ Flip" + tag))
            {
                MusicTrackAsset next = engine.Track == _slotA ? _slotB : _slotA;
                if (next != null) engine.LoadTrackSeamless(next);
            }
            EditorGUILayout.EndHorizontal();
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndVertical();
        }

        private void DrawMeters(ElementoMusicEngine engine)
        {
            EditorGUILayout.BeginVertical("box");
            Meter($"Flow (player speed)  {Mathf.RoundToInt(engine.FlowEnergy * 100f)}%", engine.FlowEnergy);
            Meter($"_BeatPulse (kick)  {engine.BeatPulse:0.00}", engine.BeatPulse);
            Meter($"_AudioSub (bass)  {engine.AudioSub:0.00}", engine.AudioSub);
            Meter($"_AudioMid (chords, snares)  {engine.AudioMid:0.00}", engine.AudioMid);
            Meter($"_AudioHigh (arps, hats)  {engine.AudioHigh:0.00}", engine.AudioHigh);
            EditorGUILayout.EndVertical();
        }

        private static void Meter(string label, float value)
        {
            EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(false, 15f), Mathf.Clamp01(value), label);
        }

        private void DrawLayersAndQuads(ElementoMusicEngine engine)
        {
            MusicTrackAsset track = engine.Track;
            if (track == null || track.Layers == null || track.Layers.Length == 0) return;

            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField($"Layers ({track.Layers.Length})", EditorStyles.boldLabel);
            EditorGUI.BeginDisabledGroup(!EditorApplication.isPlaying);

            bool hasQuads = false;
            foreach (MusicLayerData l in track.Layers)
                if (l.Role == MusicLayerRole.HubQuadrant) { hasQuads = true; break; }

            if (hasQuads)
            {
                EditorGUILayout.BeginHorizontal();
                for (int q = 0; q < 5; q++)
                {
                    bool on = false;
                    for (int i = 0; i < track.Layers.Length; i++)
                        if (track.Layers[i].Role == MusicLayerRole.HubQuadrant && track.Layers[i].QuadrantIndex == q && engine.IsLayerActive(i))
                            on = true;
                    if (GUILayout.Toggle(on, QuadNames[q], "Button") != on)
                        engine.SetQuadrantActive(q, !on, false);
                }
                EditorGUILayout.EndHorizontal();
            }

            int showCount = Mathf.Min(track.Layers.Length, 16);
            for (int i = 0; i < showCount; i++)
            {
                MusicLayerData l = track.Layers[i];
                bool isOn = engine.IsLayerActive(i);
                EditorGUILayout.BeginHorizontal();
                bool nextOn = GUILayout.Toggle(isOn, $"[{i}] {l.Name}  ({l.Role})", "Button");
                if (nextOn != isOn)
                {
                    _soloLayerIndex = -1;
                    engine.SetLayerActive(i, nextOn, true);
                }

                bool isSolo = _soloLayerIndex == i;
                if (GUILayout.Button(isSolo ? "UNSOLO" : "SOLO", GUILayout.Width(64)))
                {
                    _soloLayerIndex = isSolo ? -1 : i;
                    for (int k = 0; k < track.Layers.Length; k++)
                        engine.SetLayerActive(k, isSolo ? track.Layers[k].StartActive : k == i, true);
                }
                EditorGUILayout.EndHorizontal();
            }
            if (track.Layers.Length > showCount)
                EditorGUILayout.LabelField($"... and {track.Layers.Length - showCount} more (arranged segments).", EditorStyles.miniLabel);

            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndVertical();
        }

        // ================================================================ 2. ENGINE SETTINGS

        // Through SerializedObject: Undo works, the scene / prefab override is saved like a normal Inspector edit
        private void DrawEngineSettings(ElementoMusicEngine engine)
        {
            EditorGUILayout.BeginVertical("box");
            if (EditorApplication.isPlaying)
                EditorGUILayout.HelpBox("Play Mode: you hear the changes live, but Unity forgets them when you press Stop. Note the values, then set them again after Stop.", MessageType.Info);

            var so = new SerializedObject(engine);
            so.Update();
            Prop(so, "Track");
            Prop(so, "PlayOnStart");
            Prop(so, "MasterVolume");
            Prop(so, "ReverbMix");
            Prop(so, "DelayMix");
            Prop(so, "PauseCutoffHz");
            Prop(so, "FlashesOffVisualScale");

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("The music answers the game sounds", EditorStyles.boldLabel);
            Prop(so, "ReactToSfx");
            EditorGUI.BeginDisabledGroup(!so.FindProperty("ReactToSfx").boolValue);
            Prop(so, "FlowBurstOnMoves");
            Prop(so, "DeathDipOnDeath");
            Prop(so, "UnlockLayerOnGates");
            Prop(so, "AnswerHazardsInKey");
            EditorGUI.EndDisabledGroup();
            so.ApplyModifiedProperties();
            EditorGUILayout.EndVertical();
        }

        private static void Prop(SerializedObject so, string name)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null) EditorGUILayout.PropertyField(p);
        }

        // ================================================================ 3. SCENE MUSIC TABLE

        private void DrawSceneTable()
        {
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField(
                "Scan reads every enabled Build Settings scene (changes nothing). Pick a track per scene, then Apply.",
                EditorStyles.wordWrappedMiniLabel);

            EditorGUI.BeginDisabledGroup(EditorApplication.isPlaying);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Scan Scenes...", GUILayout.Height(24))) ScanScenes();
            int changes = CountChanges();
            EditorGUI.BeginDisabledGroup(changes == 0);
            if (GUILayout.Button($"Apply {changes} Change(s)...", GUILayout.Height(24))) ApplySceneChanges();
            if (GUILayout.Button("Undo Picks", GUILayout.Width(80), GUILayout.Height(24)))
                foreach (SceneRow r in _rows) r.Chosen = r.Current;
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
            EditorGUI.EndDisabledGroup();

            if (_rows.Count == 0)
            {
                EditorGUILayout.EndVertical();
                return;
            }

            _sceneFilter = EditorGUILayout.TextField("Filter", _sceneFilter);
            string filter = (_sceneFilter ?? "").Trim().ToLowerInvariant();

            for (int i = 0; i < _rows.Count; i++)
            {
                SceneRow r = _rows[i];
                if (filter.Length > 0 && !r.Name.ToLowerInvariant().Contains(filter)) continue;

                EditorGUILayout.BeginHorizontal();
                bool changed = r.Chosen != r.Current;
                EditorGUILayout.LabelField((changed ? "* " : "") + r.Name, changed ? EditorStyles.boldLabel : EditorStyles.label, GUILayout.Width(150));

                EditorGUI.BeginDisabledGroup(r.EngineCount == 0 || EditorApplication.isPlaying);
                r.Chosen = (MusicTrackAsset)EditorGUILayout.ObjectField(r.Chosen, typeof(MusicTrackAsset), false);
                // copy this track to the next line (same stage = same song)
                if (GUILayout.Button(new GUIContent("↓", "Copy this track to the next scene"), GUILayout.Width(24)) && i + 1 < _rows.Count && _rows[i + 1].EngineCount > 0)
                    _rows[i + 1].Chosen = r.Chosen;
                EditorGUI.EndDisabledGroup();
                EditorGUILayout.EndHorizontal();

                string info;
                if (r.EngineCount == 0) info = "no music engine (add LevelCore, or a 'Music' object)";
                else info = $"engine: {r.EnginePath}" + (r.EngineCount > 1 ? $"  ({r.EngineCount} engines: the empty one steps aside)" : "") + (r.PlayOnStart ? "" : "  · Play On Start OFF (a script starts it)");
                if (r.OldMusicVolume > 0) info += $"  · old MusicVolume x{r.OldMusicVolume}";
                EditorGUILayout.LabelField("      " + info, EditorStyles.miniLabel);
            }
            EditorGUILayout.EndVertical();
        }

        private int CountChanges()
        {
            int n = 0;
            foreach (SceneRow r in _rows)
                if (r.EngineCount > 0 && r.Chosen != r.Current) n++;
            return n;
        }

        // Unity asks to save the open scene if needed (its own window). Returns false if the user cancelled.
        private static bool PrepareToOpenScenes()
        {
            return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        }

        private void ScanScenes()
        {
            if (!EditorUtility.DisplayDialog("Scan Scenes",
                    "Opens every enabled scene of Build Settings, one by one, to read which track it plays.\n" +
                    "Nothing is changed or saved. Your current scene is reopened at the end.\n\nProceed?",
                    "Scan", "Cancel"))
                return;
            if (!PrepareToOpenScenes()) return;

            string original = SceneManager.GetActiveScene().path;
            var rows = new List<SceneRow>();
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            try
            {
                for (int i = 0; i < scenes.Length; i++)
                {
                    EditorBuildSettingsScene s = scenes[i];
                    if (!s.enabled || !File.Exists(s.path)) continue;
                    EditorUtility.DisplayProgressBar("Scan Scenes", s.path, i / (float)scenes.Length);
                    EditorSceneManager.OpenScene(s.path, OpenSceneMode.Single);

                    var row = new SceneRow { Path = s.path, Name = Path.GetFileNameWithoutExtension(s.path) };
                    ElementoMusicEngine[] engines = FindObjectsByType<ElementoMusicEngine>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    row.EngineCount = engines.Length;
                    ElementoMusicEngine main = PickMainEngine(engines);
                    if (main != null)
                    {
                        row.EnginePath = HierarchyPath(main.transform);
                        row.Current = main.Track;
                        row.Chosen = main.Track;
                        row.PlayOnStart = main.PlayOnStart;
                    }
                    foreach (MusicVolume mv in FindObjectsByType<MusicVolume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (mv.enabled) row.OldMusicVolume++;
                    rows.Add(row);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                if (!string.IsNullOrEmpty(original) && File.Exists(original))
                    EditorSceneManager.OpenScene(original, OpenSceneMode.Single);
            }

            _rows = rows;
            int withEngine = 0, withTrack = 0;
            foreach (SceneRow r in rows) { if (r.EngineCount > 0) withEngine++; if (r.Current != null) withTrack++; }
            _status = $"Scanned {rows.Count} scenes: {withEngine} have an engine, {withTrack} have a track.";
        }

        private void ApplySceneChanges()
        {
            var todo = new List<SceneRow>();
            foreach (SceneRow r in _rows)
                if (r.EngineCount > 0 && r.Chosen != r.Current) todo.Add(r);
            if (todo.Count == 0) return;

            var lines = new List<string>();
            for (int i = 0; i < todo.Count && i < 18; i++)
                lines.Add($"• {todo[i].Name}:  {TrackLabel(todo[i].Current)}  →  {TrackLabel(todo[i].Chosen)}");
            if (todo.Count > 18) lines.Add($"... and {todo.Count - 18} more");

            if (!EditorUtility.DisplayDialog("Apply Scene Music",
                    $"Changes the Track of the music engine in {todo.Count} scene(s), and SAVES those scenes:\n\n" +
                    string.Join("\n", lines) +
                    "\n\nNothing else in the scenes is touched. (Ctrl+Z cannot undo saved scenes: git can.)\n\nProceed?",
                    "Apply & Save", "Cancel"))
                return;
            if (!PrepareToOpenScenes()) return;

            string original = SceneManager.GetActiveScene().path;
            int done = 0;
            var problems = new List<string>();
            try
            {
                for (int i = 0; i < todo.Count; i++)
                {
                    SceneRow r = todo[i];
                    EditorUtility.DisplayProgressBar("Apply Scene Music", r.Name, i / (float)todo.Count);
                    Scene scene = EditorSceneManager.OpenScene(r.Path, OpenSceneMode.Single);

                    ElementoMusicEngine[] engines = FindObjectsByType<ElementoMusicEngine>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    ElementoMusicEngine target = null;
                    foreach (ElementoMusicEngine e in engines)
                        if (HierarchyPath(e.transform) == r.EnginePath) { target = e; break; }
                    if (target == null) target = PickMainEngine(engines);
                    if (target == null) { problems.Add(r.Name + ": engine not found"); continue; }

                    // like dragging the track into the Inspector: for LevelCore it becomes a prefab override of this scene only
                    var so = new SerializedObject(target);
                    so.FindProperty("Track").objectReferenceValue = r.Chosen;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (EditorSceneManager.SaveScene(scene)) { r.Current = r.Chosen; done++; }
                    else problems.Add(r.Name + ": could not save");
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                if (!string.IsNullOrEmpty(original) && File.Exists(original))
                    EditorSceneManager.OpenScene(original, OpenSceneMode.Single);
            }

            _status = $"Saved {done} scene(s)." + (problems.Count > 0 ? "\nProblems:\n" + string.Join("\n", problems) : "");
        }

        // the engine with a track plays (the empty one inside LevelCore steps aside); if none has a track, the LevelCore one
        private static ElementoMusicEngine PickMainEngine(ElementoMusicEngine[] engines)
        {
            if (engines == null || engines.Length == 0) return null;
            foreach (ElementoMusicEngine e in engines)
                if (e.Track != null) return e;
            foreach (ElementoMusicEngine e in engines)
                if (e.transform.parent != null && e.transform.parent.name.StartsWith("LevelCore")) return e;
            return engines[0];
        }

        private static string HierarchyPath(Transform t)
        {
            string path = t.name;
            while (t.parent != null) { t = t.parent; path = t.name + "/" + path; }
            return path;
        }

        private static string TrackLabel(MusicTrackAsset t) => t != null ? t.name : "(none)";

        // ================================================================ 4. WEBGL BAKE

        private void DrawBake(ElementoMusicEngine engine)
        {
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField(
                "Only for browser (WebGL / itch.io) builds: there the live synth is silent, so the engine plays this baked clip instead. " +
                "The bake plays the layers that start ON (no unlocks, no flow changes). Desktop builds don't need it.",
                EditorStyles.wordWrappedMiniLabel);

            if (_bakeTrack == null && engine != null) _bakeTrack = engine.Track;
            _bakeTrack = (MusicTrackAsset)EditorGUILayout.ObjectField("Track to bake", _bakeTrack, typeof(MusicTrackAsset), false);

            EditorGUI.BeginDisabledGroup(_bakeTrack == null);
            if (GUILayout.Button("Bake to .wav...", GUILayout.Height(24)))
                BakeTrackToWav(_bakeTrack, engine != null ? engine.ReverbMix : 1f, engine != null ? engine.DelayMix : 1f);
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.Space(4);
            EditorGUI.BeginDisabledGroup(EditorApplication.isPlaying);
            if (GUILayout.Button("Bake All Tracks Used in Build Scenes...", GUILayout.Height(24)))
                BakeAllUsedTracks();
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.LabelField("Finds every track the enabled scenes in the active Build Profile (or Build Settings) use (without opening them), " +
                                       "and bakes only the missing or outdated ones (music changed since its last bake).", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndVertical();
        }

        // Reads the active Unity 6 Build Profile's scene list when available, falling back to global Build Settings.
        internal static EditorBuildSettingsScene[] GetActiveBuildScenes()
        {
            BuildProfile profile = BuildProfile.GetActiveBuildProfile();
            return profile != null ? profile.GetScenesForBuild() : EditorBuildSettings.scenes;
        }

        private void BakeAllUsedTracks()
        {
            // 1. every MusicTrackAsset the active Build Profile / Build Settings scenes point to (engine Track, TutorialMusic Next Track, LevelCore overrides...)
            var tracks = new List<MusicTrackAsset>();
            var usedBy = new Dictionary<MusicTrackAsset, List<string>>();
            foreach (EditorBuildSettingsScene s in GetActiveBuildScenes())
            {
                if (!s.enabled || !File.Exists(s.path)) continue;
                foreach (string dep in AssetDatabase.GetDependencies(s.path, true))
                {
                    if (AssetDatabase.GetMainAssetTypeAtPath(dep) != typeof(MusicTrackAsset)) continue;
                    MusicTrackAsset t = AssetDatabase.LoadAssetAtPath<MusicTrackAsset>(dep);
                    if (t == null) continue;
                    if (!usedBy.ContainsKey(t)) { usedBy[t] = new List<string>(); tracks.Add(t); }
                    usedBy[t].Add(Path.GetFileNameWithoutExtension(s.path));
                }
            }
            if (tracks.Count == 0)
            {
                EditorUtility.DisplayDialog("Bake All Tracks", "No enabled scene in the active Build Profile / Build Settings uses a music track yet.", "OK");
                return;
            }

            // 2. which ones need a bake: no baked clip yet, or the music changed since (its fingerprint differs from the one stamped on the .wav)
            var todo = new List<MusicTrackAsset>();
            var lines = new List<string>();
            float seconds = 0f;
            foreach (MusicTrackAsset t in tracks)
            {
                string state;
                if (t.WebGLFallbackClip == null) { state = "NEW"; todo.Add(t); }
                else if (!(AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t.WebGLFallbackClip)) is AudioImporter ai) || ai.userData != TrackStamp(t)) { state = "OUTDATED"; todo.Add(t); }
                else state = "up to date";
                if (state != "up to date") seconds += 240f / Mathf.Max(40f, t.Bpm) * Mathf.Max(1, t.TotalBars);
                if (lines.Count < 16) lines.Add($"[{state}] {t.name}  ({string.Join(", ", usedBy[t])})");
            }
            if (tracks.Count > 16) lines.Add($"... and {tracks.Count - 16} more");

            int choice = EditorUtility.DisplayDialogComplex("Bake All Tracks Used in Build Scenes",
                $"{tracks.Count} track(s) used, {todo.Count} need a bake (about {seconds:0} s of music to render):\n\n" +
                string.Join("\n", lines) +
                $"\n\nEach goes to {BakeFolder} and into the track's WebGL Fallback Clip. Unity freezes a little during each one. " +
                "Mix trims: 1 (the sound of the track itself).",
                todo.Count > 0 ? $"Bake {todo.Count}" : "Nothing to bake", "Cancel", $"Re-bake all {tracks.Count}");
            if (choice == 1) return;
            List<MusicTrackAsset> list = choice == 2 ? tracks : todo;
            if (list.Count == 0) return;

            // 3. bake, one by one (Cancel on the progress bar stops after the current track)
            int done = 0;
            var problems = new List<string>();
            try
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("Bake All Tracks", $"{list[i].name} ({i + 1}/{list.Count})", i / (float)list.Count))
                        break;
                    string err = BakeCore(list[i], 1f, 1f);
                    if (err == null) done++; else problems.Add(list[i].name + ": " + err);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            _status = $"Baked {done}/{list.Count} track(s) into {BakeFolder}." + (problems.Count > 0 ? "\nProblems:\n" + string.Join("\n", problems) : "");
        }

        private void BakeTrackToWav(MusicTrackAsset track, float revTrim, float delTrim)
        {
            string outAssetPath = BakedPath(track);

            float seconds = 240f / Mathf.Max(40f, track.Bpm) * Mathf.Max(1, track.TotalBars);
            if (!EditorUtility.DisplayDialog("Bake Track to .wav",
                    $"Renders '{track.TrackName}' ({track.TotalBars} bars @ {track.Bpm:0.#} BPM, about {seconds:0} s) into:\n{outAssetPath}\n\n" +
                    "and puts it in the WebGL Fallback Clip field of the track.\nUnity freezes a few seconds while it renders.\n\nProceed?",
                    "Bake", "Cancel"))
                return;

            string err;
            try
            {
                EditorUtility.DisplayProgressBar("Bake Track", "Rendering " + track.TrackName + "...", 0.3f);
                err = BakeCore(track, revTrim, delTrim);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            _status = err == null
                ? $"Baked {BakedPath(track)} and set it as the track's WebGL Fallback Clip."
                : "Bake failed: " + err;
        }

        // fingerprint of the music in a track (every field except the baked clip itself): changes when the track is re-imported with other notes
        private static string TrackStamp(MusicTrackAsset track)
        {
            string json = EditorJsonUtility.ToJson(track);
            json = Regex.Replace(json, "\"WebGLFallbackClip\":\\{[^}]*\\},?", "");
            using (var md5 = System.Security.Cryptography.MD5.Create())
                return BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes(json))).Replace("-", "");
        }

        private static string BakedPath(MusicTrackAsset track)
        {
            string safeName = string.IsNullOrWhiteSpace(track.TrackName) ? track.name : track.TrackName;
            foreach (char c in Path.GetInvalidFileNameChars()) safeName = safeName.Replace(c, '_');
            return $"{BakeFolder}/{safeName.Replace(' ', '_')}.wav";
        }

        // renders one track, writes the .wav, imports it compressed, puts it in the track. Returns null, or what went wrong.
        internal static string BakeCore(MusicTrackAsset track, float revTrim, float delTrim)
        {
            string outAssetPath = BakedPath(track);
            float[] stereo = ElementoSynthDsp.RenderOfflineStereo(track, 44100, -1f, revTrim, delTrim);
            if (stereo == null || stereo.Length == 0) return "the track is empty";

            if (!AssetDatabase.IsValidFolder(BakeFolder))
                AssetDatabase.CreateFolder("Assets/Audio", "MusicBaked_WebGL");
            WriteWavStereo16(Path.GetFullPath(outAssetPath), stereo, 44100);

            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset(outAssetPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(outAssetPath) is AudioImporter importer)
            {
                AudioImporterSampleSettings s = importer.defaultSampleSettings;
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.65f;
                importer.defaultSampleSettings = s;
                importer.userData = TrackStamp(track);   // remembers which version of the music this .wav is
                importer.SaveAndReimport();
            }

            AudioClip baked = AssetDatabase.LoadAssetAtPath<AudioClip>(outAssetPath);
            if (baked != null)
            {
                Undo.RecordObject(track, "Assign WebGL Fallback Clip");
                track.WebGLFallbackClip = baked;
                EditorUtility.SetDirty(track);
                AssetDatabase.SaveAssets();
                return null;
            }
            return "the .wav was written but Unity could not load it";
        }

        private static void WriteWavStereo16(string path, float[] stereo, int sr)
        {
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                int dataBytes = stereo.Length * 2;
                bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + dataBytes);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1);  // PCM
                bw.Write((short)2);  // stereo
                bw.Write(sr);
                bw.Write(sr * 4);
                bw.Write((short)4);
                bw.Write((short)16);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                bw.Write(dataBytes);

                // loudest sample at 92%, so the clip never clips
                float peak = 0.001f;
                for (int i = 0; i < stereo.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(stereo[i]));
                float scale = Mathf.Min(1f, 0.92f / peak);
                for (int i = 0; i < stereo.Length; i++)
                    bw.Write((short)Mathf.RoundToInt(Mathf.Clamp(stereo[i] * scale, -1f, 1f) * 32767f));
            }
        }
    }
}
#endif
