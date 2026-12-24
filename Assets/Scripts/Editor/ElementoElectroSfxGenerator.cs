#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Elemento.Editor
{
    /// <summary>
    /// Retro-Electro Procedural SFX Generator tailored to Elemento's 39 SfxType events.
    /// Synthesizes cohesive Kavinsky / Tron analog SFX tuned to A Minor, previews live in Edit Mode,
    /// bakes 16-bit PCM .wav variations with explicit confirmation, and optionally auto-assigns to Sfx.
    /// Menu: Elemento > Audio > Retro Electro SFX Generator
    ///
    /// IMPORT SFX MANIFEST (section at the top): reads the sfx_manifest.json exported by the Audio Studio (Radical SFX tab)
    /// and puts YOUR choices on the Target Sfx: which variations to keep (A / B / C = SFX_Type_01 / _02 / _03.wav),
    /// Volume, Pitch Variation, Min Interval. Check changes nothing; Apply asks first; only the listed sounds change.
    /// Format:
    /// { "version": 1, "sfxFolder": "Assets/Audio/Sfx",
    ///   "sounds": [ { "type": "Jump", "keep": ["B"], "volume": 0.65, "pitchVariation": 0.05, "minInterval": 0.04 } ] }
    ///   keep = letters A/B/C, or "files": ["SFX_Jump_02.wav"]. Missing values = the prefab's value stays.
    ///   A type the game doesn't have yet (a planned sound) is skipped.
    /// </summary>
    public class ElementoElectroSfxGenerator : EditorWindow
    {
        private const string DefaultOutputFolder = "Assets/Audio/Sfx";
        private const int SampleRate = 44100;

        private string _outputFolder = DefaultOutputFolder;
        private int _variationsPerEvent = 2;
        private float _masterGrit = 0.25f;
        private float _variationSpread = 0.045f;
        private int _rootTransposeSemitones = 0; // 0 = A Minor (matches Fire/Air/Hub/BSOD)
        private string _searchFilter = "";
        private int _selectedCategory = 0;
        private Vector2 _scroll;
        private string _statusMessage = "Click Play on any sound to audition. Nothing is written until you confirm.";

        private static readonly string[] CategoryTabs = { "All (39)", "Movement", "Flow & Pickups", "Blocks", "Hazards", "Death & UI" };

        private AudioClip _previewClip;
        private Sfx _targetSfx;

        // ---- Import SFX Manifest ----
        private const string DefaultSfxPrefab = "Assets/PREFABS/Managers/Sfx.prefab";
        private const string PrefManifest = "Elemento.SfxManifest.LastFile";
        private string _manifestPath = "";
        private bool _showManifest = true;
        private Vector2 _manifestScroll;
        private readonly List<string> _manifestReport = new List<string>();
        private readonly List<PlannedSound> _manifestPlan = new List<PlannedSound>();
        private bool _manifestChecked;

        [Serializable]
        private class SfxManifest
        {
            public int version = 1;
            public string sfxFolder = "";
            public ManifestSound[] sounds;
        }

        [Serializable]
        private class ManifestSound
        {
            public string type = "";
            public string[] keep;
            public string[] files;
            public float volume = -1f;          // -1 = not in the manifest: the prefab's value stays
            public float pitchVariation = -1f;
            public float minInterval = -1f;
        }

        // one checked manifest line: what Apply will do
        private class PlannedSound
        {
            public SfxType Type;
            public AudioClip[] Clips;           // null = keep the clips already on the Sfx
            public float Volume = -1f, Pitch = -1f, MinInterval = -1f;
        }

        [MenuItem("Elemento/Audio/Retro Electro SFX Generator")]
        public static void ShowWindow()
        {
            var win = GetWindow<ElementoElectroSfxGenerator>("Electro SFX Generator");
            win.minSize = new Vector2(620f, 600f);
            win.Show();
        }

        private void OnEnable()
        {
            _manifestPath = EditorPrefs.GetString(PrefManifest, "");
            if (_targetSfx == null) _targetSfx = AssetDatabase.LoadAssetAtPath<Sfx>(DefaultSfxPrefab);
        }

        private void OnDisable()
        {
            StopPreview();
            if (_previewClip != null)
            {
                DestroyImmediate(_previewClip);
                _previewClip = null;
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Elemento — Retro Electro SFX Generator (All 39 Events)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Generates cohesive Tron / Kavinsky analog SFX tuned to A Minor directly into 16-bit .wav assets.\n" +
                "Zero changes to Sfx.cs or prefabs unless you explicitly click Auto-Assign and confirm.",
                MessageType.Info);

            // Global synthesis settings
            EditorGUILayout.BeginVertical("box");
            _outputFolder = EditorGUILayout.TextField("Output Folder", _outputFolder);
            _variationsPerEvent = EditorGUILayout.IntSlider("Variations Per Event", _variationsPerEvent, 1, 3);
            _masterGrit = EditorGUILayout.Slider("Analog Grit / Saturation", _masterGrit, 0f, 0.8f);
            _variationSpread = EditorGUILayout.Slider("Variation Pitch Spread", _variationSpread, 0f, 0.1f);
            _rootTransposeSemitones = EditorGUILayout.IntSlider("Musical Root Shift (st)", _rootTransposeSemitones, -5, 7);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(4);

            // Batch actions
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button($"Bake All 39 SFX ({39 * _variationsPerEvent} .wav files)...", GUILayout.Height(30)))
                BakeAllWithConfirm();

            if (GUILayout.Button("Auto-Assign Baked Clips to Sfx...", GUILayout.Height(30)))
                AutoAssignToSfxWithConfirm();

            if (GUILayout.Button("Stop Preview", GUILayout.Width(100), GUILayout.Height(30)))
                StopPreview();
            EditorGUILayout.EndHorizontal();

            // Optional target Sfx override
            EditorGUILayout.BeginHorizontal();
            _targetSfx = (Sfx)EditorGUILayout.ObjectField("Target Sfx (Scene or Prefab)", _targetSfx, typeof(Sfx), true);
            if (GUILayout.Button("Find in Scene", GUILayout.Width(105)))
                _targetSfx = FindAnyObjectByType<Sfx>();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4);
            DrawManifestSection();

            EditorGUILayout.Space(4);

            // Category filter + search
            _selectedCategory = GUILayout.Toolbar(_selectedCategory, CategoryTabs);
            _searchFilter = EditorGUILayout.TextField("Filter Event Name", _searchFilter);

            EditorGUILayout.Space(4);

            // Event table
            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
            SfxType[] allTypes = (SfxType[])Enum.GetValues(typeof(SfxType));
            string filterLower = (_searchFilter ?? "").Trim().ToLowerInvariant();

            for (int i = 0; i < allTypes.Length; i++)
            {
                SfxType t = allTypes[i];
                if (_selectedCategory > 0 && GetCategory(t) != _selectedCategory) continue;
                if (!string.IsNullOrEmpty(filterLower) && !t.ToString().ToLowerInvariant().Contains(filterLower)) continue;

                EditorGUILayout.BeginHorizontal("box");
                EditorGUILayout.LabelField($"{(int)t:00}. {t}", EditorStyles.boldLabel, GUILayout.Width(175));
                EditorGUILayout.LabelField(GetDescription(t), EditorStyles.miniLabel, GUILayout.ExpandWidth(true));

                if (GUILayout.Button("▶ Play", GUILayout.Width(58)))
                    PreviewEvent(t, 0);

                if (_variationsPerEvent > 1 && GUILayout.Button("Var 2", GUILayout.Width(48)))
                    PreviewEvent(t, 1);

                if (GUILayout.Button("Bake", GUILayout.Width(50)))
                    BakeSingleWithConfirm(t);

                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.HelpBox(_statusMessage, MessageType.None);
        }

        // =========================================================================
        // PREVIEW & BAKE WORKFLOW (Always asks before creating / overwriting)
        // =========================================================================

        private void PreviewEvent(SfxType type, int variationIndex)
        {
            StopPreview();
            if (_previewClip != null)
            {
                DestroyImmediate(_previewClip);
                _previewClip = null;
            }

            float[] samples = SfxSynth.Generate(type, variationIndex, SampleRate, _masterGrit, _variationSpread, _rootTransposeSemitones);
            _previewClip = AudioClip.Create($"Preview_{type}_{variationIndex}", samples.Length, 1, SampleRate, false);
            _previewClip.SetData(samples, 0);

            PlayEditorPreviewClip(_previewClip);
            _statusMessage = $"Previewing {type} (var {variationIndex + 1}, {samples.Length / (float)SampleRate:0.00}s)";
        }

        private void BakeSingleWithConfirm(SfxType type)
        {
            var paths = GetPlannedPaths(type);
            int overwrites = CountExisting(paths);
            string msg =
                $"Event: {type}\n" +
                $"Folder: {_outputFolder}\n" +
                $"Files to write: {paths.Count} ({paths.Count - overwrites} new, {overwrites} overwrite)\n" +
                (overwrites > 0 ? "⚠ The files it overwrites may be sounds you downloaded from the Audio Studio.\n" : "") + "\n" +
                string.Join("\n", paths) + "\n\nProceed?";

            if (!EditorUtility.DisplayDialog("Confirm Bake Single SFX", msg, "Bake .wav", "Cancel"))
                return;

            EnsureFolderExists(_outputFolder);
            for (int v = 0; v < _variationsPerEvent; v++)
            {
                float[] samples = SfxSynth.Generate(type, v, SampleRate, _masterGrit, _variationSpread, _rootTransposeSemitones);
                WriteWav16Bit(paths[v], samples, SampleRate);
            }

            AssetDatabase.Refresh();
            ConfigureClipImportSettings(paths);
            _statusMessage = $"Baked {_variationsPerEvent} variation(s) for {type} into {_outputFolder}.";
        }

        private void BakeAllWithConfirm()
        {
            SfxType[] allTypes = (SfxType[])Enum.GetValues(typeof(SfxType));
            var allPaths = new List<string>(allTypes.Length * _variationsPerEvent);
            for (int i = 0; i < allTypes.Length; i++)
                allPaths.AddRange(GetPlannedPaths(allTypes[i]));

            int overwrites = CountExisting(allPaths);
            string msg =
                $"Destination: {_outputFolder}\n" +
                $"Events: {allTypes.Length} SfxTypes × {_variationsPerEvent} variation(s) = {allPaths.Count} .wav files\n" +
                $"New files: {allPaths.Count - overwrites} | Overwrites: {overwrites}\n" +
                (overwrites > 0 ? "⚠ The files it overwrites may be sounds you downloaded from the Audio Studio.\n" : "") + "\n" +
                "Proceed and bake all Retro Electro SFX?";

            if (!EditorUtility.DisplayDialog("Confirm Batch Bake All 39 SFX", msg, "Bake All", "Cancel"))
                return;

            EnsureFolderExists(_outputFolder);
            try
            {
                for (int i = 0; i < allTypes.Length; i++)
                {
                    SfxType t = allTypes[i];
                    EditorUtility.DisplayProgressBar("Baking Elemento Retro Electro SFX", $"Synthesizing {t}...", (float)i / allTypes.Length);
                    var paths = GetPlannedPaths(t);
                    for (int v = 0; v < paths.Count; v++)
                    {
                        float[] samples = SfxSynth.Generate(t, v, SampleRate, _masterGrit, _variationSpread, _rootTransposeSemitones);
                        WriteWav16Bit(paths[v], samples, SampleRate);
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            AssetDatabase.Refresh();
            ConfigureClipImportSettings(allPaths);
            _statusMessage = $"[DONE] Baked {allPaths.Count} .wav files into {_outputFolder}. Click 'Auto-Assign Baked Clips to Sfx...' to link them.";
        }

        private void AutoAssignToSfxWithConfirm()
        {
            Sfx target = _targetSfx != null ? _targetSfx : FindAnyObjectByType<Sfx>();
            if (target == null)
            {
                EditorUtility.DisplayDialog(
                    "No Sfx Component Found",
                    "Drag your Sfx prefab (e.g. Assets/Prefabs/Managers/Sfx.prefab) or scene Sfx object into 'Target Sfx' first.",
                    "OK");
                return;
            }

            SfxType[] allTypes = (SfxType[])Enum.GetValues(typeof(SfxType));
            int foundEvents = 0;
            int totalClips = 0;
            var clipMap = new Dictionary<SfxType, AudioClip[]>();

            for (int i = 0; i < allTypes.Length; i++)
            {
                SfxType t = allTypes[i];
                var found = new List<AudioClip>();
                for (int v = 0; v < 3; v++)
                {
                    string p = GetWavPath(t, v);
                    AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                    if (clip != null) found.Add(clip);
                }
                if (found.Count > 0)
                {
                    clipMap[t] = found.ToArray();
                    foundEvents++;
                    totalClips += found.Count;
                }
            }

            if (foundEvents == 0)
            {
                EditorUtility.DisplayDialog("No Baked Clips Found", $"No SFX_*.wav clips found in {_outputFolder}. Bake the SFX first.", "OK");
                return;
            }

            string targetLabel = AssetDatabase.Contains(target)
                ? AssetDatabase.GetAssetPath(target)
                : $"Scene Object '{target.name}'";

            string msg =
                $"Target: {targetLabel}\n" +
                $"Will assign {totalClips} clip(s) across {foundEvents}/{allTypes.Length} SfxTypes\n" +
                "and apply balanced default Volume / PitchVariation / MinInterval values.\n\n" +
                "Supports Ctrl+Z Undo. Proceed?";

            if (!EditorUtility.DisplayDialog("Confirm Auto-Assign to Sfx", msg, "Assign Clips", "Cancel"))
                return;

            Undo.RecordObject(target, "Auto-Assign Retro Electro SFX");

            var list = new List<SfxEntry>();
            if (target.Sounds != null) list.AddRange(target.Sounds);

            foreach (SfxType t in allTypes)
            {
                SfxEntry entry = list.Find(e => e != null && e.Type == t);
                if (entry == null)
                {
                    entry = new SfxEntry { Type = t, Name = t.ToString() };
                    list.Add(entry);
                }
                entry.Name = t.ToString();

                if (clipMap.TryGetValue(t, out AudioClip[] clips))
                {
                    entry.Clips = clips;
                    GetDefaultMix(t, out float vol, out float pitchVar, out float minInt);
                    entry.Volume = vol;
                    entry.PitchVariation = pitchVar;
                    entry.MinInterval = minInt;
                }
            }

            target.Sounds = list.ToArray();
            EditorUtility.SetDirty(target);
            if (AssetDatabase.Contains(target))
                AssetDatabase.SaveAssets();

            _statusMessage = $"[LINKED] Assigned {totalClips} clips across {foundEvents} events on {targetLabel}. Press Ctrl+S to save scene/prefab.";
        }

        // =========================================================================
        // IMPORT SFX MANIFEST (Audio Studio choices -> Target Sfx)
        // =========================================================================

        private void DrawManifestSection()
        {
            EditorGUILayout.BeginVertical("box");
            _showManifest = EditorGUILayout.Foldout(_showManifest, "Import SFX Manifest (your Audio Studio choices)", true, EditorStyles.foldoutHeader);
            if (_showManifest)
            {
                EditorGUILayout.LabelField(
                    "Put the .wav files in Assets/Audio/Sfx first. Pick the sfx_manifest.json, Check, then Apply. It uses Target Sfx (above).",
                    EditorStyles.wordWrappedMiniLabel);

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.TextField("Manifest (.json)", _manifestPath);
                if (GUILayout.Button("Browse...", GUILayout.Width(80)))
                {
                    string start = string.IsNullOrEmpty(_manifestPath) ? "" : Path.GetDirectoryName(_manifestPath);
                    string picked = EditorUtility.OpenFilePanel("Select sfx_manifest.json", start, "json");
                    if (!string.IsNullOrEmpty(picked))
                    {
                        _manifestPath = picked;
                        EditorPrefs.SetString(PrefManifest, picked);
                        _manifestChecked = false;
                    }
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("1. Check Manifest (changes nothing)", GUILayout.Height(24))) CheckManifest();
                EditorGUI.BeginDisabledGroup(!_manifestChecked);
                if (GUILayout.Button($"2. Apply {_manifestPlan.Count} sound(s)...", GUILayout.Height(24))) ApplyManifest();
                EditorGUI.EndDisabledGroup();
                if (GUILayout.Button(new GUIContent("Copy format", "Copies the manifest format, to paste to Gemini"), GUILayout.Width(90), GUILayout.Height(24)))
                {
                    EditorGUIUtility.systemCopyBuffer = ManifestFormatForGemini;
                    _statusMessage = "Manifest format copied: paste it to Gemini.";
                }
                EditorGUILayout.EndHorizontal();

                if (_manifestReport.Count > 0)
                {
                    _manifestScroll = EditorGUILayout.BeginScrollView(_manifestScroll, GUILayout.Height(120));
                    foreach (string line in _manifestReport)
                        EditorGUILayout.LabelField(line, EditorStyles.wordWrappedMiniLabel);
                    EditorGUILayout.EndScrollView();
                }
            }
            EditorGUILayout.EndVertical();
        }

        private void CheckManifest()
        {
            _manifestReport.Clear();
            _manifestPlan.Clear();
            _manifestChecked = false;

            if (_targetSfx == null) { _manifestReport.Add("✖ Drag the Sfx prefab (Assets/PREFABS/Managers/Sfx.prefab) into Target Sfx."); return; }
            if (string.IsNullOrEmpty(_manifestPath) || !File.Exists(_manifestPath)) { _manifestReport.Add("✖ Pick the sfx_manifest.json with Browse."); return; }

            SfxManifest man;
            try { man = JsonUtility.FromJson<SfxManifest>(File.ReadAllText(_manifestPath)); }
            catch (Exception e) { _manifestReport.Add("✖ The manifest is not valid JSON: " + e.Message); return; }
            if (man == null || man.sounds == null || man.sounds.Length == 0) { _manifestReport.Add("✖ The manifest has no \"sounds\" list."); return; }

            string folder = string.IsNullOrWhiteSpace(man.sfxFolder) ? _outputFolder : man.sfxFolder;
            folder = folder.Replace('\\', '/').TrimEnd('/');
            // an older Audio Studio writes "SFX": same folder, the real name on the disk is "Sfx"
            if (string.Equals(folder, DefaultOutputFolder, StringComparison.OrdinalIgnoreCase)) folder = DefaultOutputFolder;
            if (!AssetDatabase.IsValidFolder(folder)) { _manifestReport.Add("✖ The SFX folder does not exist: " + folder); return; }

            int skipped = 0;
            var seen = new HashSet<SfxType>();
            foreach (ManifestSound line in man.sounds)
            {
                if (line == null || string.IsNullOrWhiteSpace(line.type)) continue;
                if (!Enum.TryParse(line.type.Trim(), false, out SfxType type)) { skipped++; continue; }   // planned sound, no game event yet
                if (!seen.Add(type)) { _manifestReport.Add($"⚠ {type}: listed twice, the second line is skipped."); continue; }

                var p = new PlannedSound { Type = type, Volume = line.volume, Pitch = line.pitchVariation, MinInterval = line.minInterval };

                // the files: "files" first, otherwise the keep letters (A = _01, B = _02, C = _03)
                var wanted = new List<string>();
                if (line.files != null && line.files.Length > 0)
                {
                    foreach (string f in line.files)
                    {
                        if (string.IsNullOrWhiteSpace(f)) continue;
                        string ff = f.Trim().Replace('\\', '/');
                        wanted.Add(ff.StartsWith("Assets/") ? ff : folder + "/" + ff);
                    }
                }
                else if (line.keep != null)
                {
                    foreach (string k in line.keep)
                    {
                        int idx = string.IsNullOrWhiteSpace(k) ? -1 : char.ToUpperInvariant(k.Trim()[0]) - 'A';
                        if (idx < 0 || idx > 2) { _manifestReport.Add($"⚠ {type}: keep \"{k}\" is not A, B or C."); continue; }
                        wanted.Add($"{folder}/SFX_{type}_{idx + 1:00}.wav");
                    }
                }

                var clips = new List<AudioClip>();
                var missing = new List<string>();
                foreach (string path in wanted)
                {
                    AudioClip c = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    if (c != null) clips.Add(c); else missing.Add(Path.GetFileName(path));
                }
                if (clips.Count > 0) p.Clips = clips.ToArray();

                string what = (p.Clips != null ? string.Join(", ", clips.ConvertAll(c => c.name)) : "clips unchanged") +
                              ManifestVal(" · vol ", p.Volume) + ManifestVal(" · pitch ", p.Pitch) + ManifestVal(" · min ", p.MinInterval);
                _manifestReport.Add(missing.Count > 0
                    ? $"⚠ {type}: not found in {folder}: {string.Join(", ", missing)}  →  {what}"
                    : $"✔ {type}  →  {what}");

                if (p.Clips != null || p.Volume >= 0f || p.Pitch >= 0f || p.MinInterval >= 0f)
                    _manifestPlan.Add(p);
            }

            if (skipped > 0) _manifestReport.Add($"· {skipped} sound(s) are not game events yet (planned sounds): skipped.");
            _manifestReport.Insert(0, $"CHECK: {_manifestPlan.Count} sound(s) will change on {SfxTargetLabel()}. Press 2. Apply to do it.");
            _manifestChecked = _manifestPlan.Count > 0;
        }

        private void ApplyManifest()
        {
            if (!_manifestChecked || _targetSfx == null) return;

            if (!EditorUtility.DisplayDialog("Apply SFX Manifest",
                    $"Changes {_manifestPlan.Count} sound(s) on {SfxTargetLabel()}:\n" +
                    "their clips (when the files exist) and the values the manifest gives.\n" +
                    "Sounds not in the manifest are not touched. Ctrl+Z works.\n\nProceed?",
                    "Apply", "Cancel"))
                return;

            Undo.RecordObject(_targetSfx, "Import SFX Manifest");
            var list = new List<SfxEntry>();
            if (_targetSfx.Sounds != null) list.AddRange(_targetSfx.Sounds);

            foreach (PlannedSound p in _manifestPlan)
            {
                SfxEntry e = list.Find(x => x != null && x.Type == p.Type);
                if (e == null)
                {
                    e = new SfxEntry { Type = p.Type };
                    list.Add(e);
                }
                e.Name = p.Type.ToString();
                if (p.Clips != null) e.Clips = p.Clips;
                if (p.Volume >= 0f) e.Volume = Mathf.Clamp01(p.Volume);
                if (p.Pitch >= 0f) e.PitchVariation = Mathf.Clamp(p.Pitch, 0f, 0.3f);
                if (p.MinInterval >= 0f) e.MinInterval = p.MinInterval;
            }

            _targetSfx.Sounds = list.ToArray();
            EditorUtility.SetDirty(_targetSfx);
            bool isAsset = AssetDatabase.Contains(_targetSfx);
            if (isAsset) AssetDatabase.SaveAssets();

            _manifestReport.Insert(0, $"APPLIED: {_manifestPlan.Count} sound(s) on {SfxTargetLabel()}." + (isAsset ? " The prefab is saved." : " Save the scene (Ctrl+S)."));
            _statusMessage = $"[MANIFEST] {_manifestPlan.Count} sound(s) set on {SfxTargetLabel()}.";
            _manifestChecked = false;
        }

        private static string ManifestVal(string label, float v) => v >= 0f ? label + v.ToString("0.###") : "";

        private string SfxTargetLabel() =>
            _targetSfx == null ? "(none)" : AssetDatabase.Contains(_targetSfx) ? AssetDatabase.GetAssetPath(_targetSfx) : $"scene object '{_targetSfx.name}'";

        private const string ManifestFormatForGemini =
@"Add an ""Export sfx_manifest.json"" button to the Radical SFX tab. One line per SFX type that has at least one variant marked Keep:
{
  ""version"": 1,
  ""sfxFolder"": ""Assets/Audio/Sfx"",
  ""sounds"": [
    { ""type"": ""Jump"", ""keep"": [""B""], ""volume"": 0.65, ""pitchVariation"": 0.05, ""minInterval"": 0.04 }
  ]
}
- type = the exact SFX type name (Jump, DoubleJump, GateCross...).
- keep = the variant letters marked Keep (A, B, C). The .wav files are named SFX_<type>_01/02/03.wav (A=01, B=02, C=03).
- volume (0..1), pitchVariation (0..0.3), minInterval (seconds) = optional; add a small volume slider per SFX card to set them.
Also add ""↓ Download all Keep"" that downloads every kept variant .wav with those names.";

        private List<string> GetPlannedPaths(SfxType type)
        {
            var list = new List<string>(_variationsPerEvent);
            for (int v = 0; v < _variationsPerEvent; v++)
                list.Add(GetWavPath(type, v));
            return list;
        }

        private string GetWavPath(SfxType type, int variationIndex)
        {
            string folder = _outputFolder.Replace("\\", "/").TrimEnd('/');
            return $"{folder}/SFX_{type}_{variationIndex + 1:00}.wav";
        }

        private static int CountExisting(List<string> paths)
        {
            int count = 0;
            for (int i = 0; i < paths.Count; i++)
                if (File.Exists(paths[i])) count++;
            return count;
        }

        private static void ConfigureClipImportSettings(List<string> assetPaths)
        {
            foreach (string p in assetPaths)
            {
                AudioImporter importer = AssetImporter.GetAtPath(p) as AudioImporter;
                if (importer == null) continue;
                importer.forceToMono = true;
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.PCM;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
        }

        private static void EnsureFolderExists(string assetFolderPath)
        {
            assetFolderPath = assetFolderPath.Replace("\\", "/").TrimEnd('/');
            if (AssetDatabase.IsValidFolder(assetFolderPath)) return;
            string[] parts = assetFolderPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        private static void WriteWav16Bit(string path, float[] samples, int sampleRate)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            int sampleCount = samples.Length;
            int dataBytes = sampleCount * 2;

            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + dataBytes);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);               // PCM chunk size
                bw.Write((short)1);         // PCM format
                bw.Write((short)1);         // Mono
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2);   // Byte rate
                bw.Write((short)2);         // Block align
                bw.Write((short)16);        // Bits per sample
                bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                bw.Write(dataBytes);

                for (int i = 0; i < sampleCount; i++)
                {
                    float clamped = Mathf.Clamp(samples[i], -1f, 1f);
                    short pcm = (short)Mathf.RoundToInt(clamped * 32767f);
                    bw.Write(pcm);
                }
            }
        }

        // Safe Edit-Mode AudioClip playback via Unity's internal AudioUtil (works in Unity 2020..Unity 6)
        private static void PlayEditorPreviewClip(AudioClip clip)
        {
            if (clip == null) return;
            Assembly unityEditorAssembly = typeof(AudioImporter).Assembly;
            Type audioUtilClass = unityEditorAssembly.GetType("UnityEditor.AudioUtil");
            if (audioUtilClass == null) return;

            MethodInfo playPreview = audioUtilClass.GetMethod(
                "PlayPreviewClip",
                BindingFlags.Static | BindingFlags.Public,
                null,
                new[] { typeof(AudioClip), typeof(int), typeof(bool) },
                null);

            if (playPreview != null)
            {
                playPreview.Invoke(null, new object[] { clip, 0, false });
                return;
            }

            MethodInfo legacyPlay = audioUtilClass.GetMethod(
                "PlayClip",
                BindingFlags.Static | BindingFlags.Public,
                null,
                new[] { typeof(AudioClip) },
                null);

            legacyPlay?.Invoke(null, new object[] { clip });
        }

        private static void StopPreview()
        {
            Assembly unityEditorAssembly = typeof(AudioImporter).Assembly;
            Type audioUtilClass = unityEditorAssembly.GetType("UnityEditor.AudioUtil");
            if (audioUtilClass == null) return;

            MethodInfo stopAll = audioUtilClass.GetMethod("StopAllPreviewClips", BindingFlags.Static | BindingFlags.Public)
                              ?? audioUtilClass.GetMethod("StopAllClips", BindingFlags.Static | BindingFlags.Public);
            stopAll?.Invoke(null, null);
        }

        // =========================================================================
        // METADATA: CATEGORIES, DESCRIPTIONS & MIX DEFAULTS
        // =========================================================================

        private static int GetCategory(SfxType t)
        {
            switch (t)
            {
                case SfxType.Jump:
                case SfxType.DoubleJump:
                case SfxType.WallJump:
                case SfxType.Land:
                case SfxType.Dash:
                case SfxType.DashBoost:
                case SfxType.GroundPoundStart:
                case SfxType.GroundPoundImpact:
                case SfxType.PadLaunch:
                case SfxType.GlideOpen:
                case SfxType.GravityFlip:
                case SfxType.LaneEnter:
                    return 1; // Movement

                case SfxType.PowerUp:
                case SfxType.Checkpoint:
                case SfxType.GateCross:
                case SfxType.DiamondCollect:
                case SfxType.AtomCollect:
                case SfxType.ChargeGain:
                case SfxType.RechargeUse:
                case SfxType.RechargeReturn:
                case SfxType.TimeOrbCollect:
                case SfxType.LevelFinish:
                    return 2; // Flow & Pickups

                case SfxType.CrackHit:
                case SfxType.BlockBreak:
                case SfxType.CrumbleWarn:
                case SfxType.CrumbleFall:
                    return 3; // Blocks

                case SfxType.StompWarn:
                case SfxType.StompImpact:
                case SfxType.FireJetWarn:
                case SfxType.FireJetOn:
                case SfxType.LeaperWarn:
                case SfxType.LeaperLeap:
                case SfxType.LeaperSplash:
                case SfxType.CannonShoot:
                    return 4; // Hazards

                default:
                    return 5; // Death & UI
            }
        }

        private static string GetDescription(SfxType t)
        {
            switch (t)
            {
                case SfxType.Jump: return "Crisp upward synth chirp (A3 -> D5)";
                case SfxType.DoubleJump: return "Airy high-octave harmonic lift";
                case SfxType.WallJump: return "Snappy metallic click + upward kick";
                case SfxType.Land: return "Soft low-pass sub thud (low fatigue)";
                case SfxType.Dash: return "Resonant saw + filtered jet whoosh";
                case SfxType.DashBoost: return "Turbo harmonic surge + sub punch";
                case SfxType.GroundPoundStart: return "Tight lock-in ping + downward dive";
                case SfxType.GroundPoundImpact: return "Heavy 808 seismic slam + grit";
                case SfxType.PadLaunch: return "Elastic Tron spring synth sweep";
                case SfxType.GlideOpen: return "Silky airy noise bloom + fifth shimmer";
                case SfxType.GravityFlip: return "Magnetic phase-inversion swoop";
                case SfxType.LaneEnter: return "Filtered wind-tunnel chime whoosh";
                case SfxType.PowerUp: return "A-Minor retro synth arp (A-C-E-A)";
                case SfxType.Checkpoint: return "Warm resonant beacon triad";
                case SfxType.GateCross: return "Electric portal phase shimmer + Am9";
                case SfxType.DiamondCollect: return "Sparkly glassy crystal dual-ping";
                case SfxType.AtomCollect: return "Ethereal 3-note orbital shimmer";
                case SfxType.ChargeGain: return "Crisp upward energy zip";
                case SfxType.RechargeUse: return "Bright glass-spark pop";
                case SfxType.RechargeReturn: return "Soft crystalline reform ping";
                case SfxType.TimeOrbCollect: return "Crisp clock-tick + bright chime";
                case SfxType.TimeOrbMalus: return "Detuned minor-2nd glitch penalty";
                case SfxType.LevelFinish: return "Heroic A-Major Aether victory fanfare";
                case SfxType.CrackHit: return "Brittle glass/neon fracture snap";
                case SfxType.BlockBreak: return "Punchy shatter + crushed shard burst";
                case SfxType.CrumbleWarn: return "Rapid 3-tick structural rattle";
                case SfxType.CrumbleFall: return "Tumbling low-pass debris rumble";
                case SfxType.StompWarn: return "Hydraulic hum + 2 sharp warning ticks";
                case SfxType.StompImpact: return "Massive industrial piston slam";
                case SfxType.FireJetWarn: return "Pressurized gas hiss + pilot whistle";
                case SfxType.FireJetOn: return "Roaring saturated flame ignition";
                case SfxType.LeaperWarn: return "Molten sub-boil + warning chirp";
                case SfxType.LeaperLeap: return "Upward plasma surge whoosh";
                case SfxType.LeaperSplash: return "Sizzling plasma splash + bubbles";
                case SfxType.CannonShoot: return "Punchy arcade plasma thump";
                case SfxType.HazardHit: return "Sharp electric zap + crushed buzz";
                case SfxType.Death: return "Fast 0.28s Hotline digital shatter-drop";
                case SfxType.Respawn: return "Clean Tron materialization zip";
                case SfxType.StarLost: return "Somber descending 2-tone synth sigh";
                default: return "";
            }
        }

        private static void GetDefaultMix(SfxType t, out float volume, out float pitchVar, out float minInterval)
        {
            volume = 0.8f;
            pitchVar = 0.04f;
            minInterval = 0.05f;

            switch (t)
            {
                case SfxType.Land: volume = 0.45f; pitchVar = 0.08f; minInterval = 0.06f; break;
                case SfxType.Jump:
                case SfxType.DoubleJump:
                case SfxType.WallJump: volume = 0.65f; pitchVar = 0.05f; minInterval = 0.04f; break;
                case SfxType.GroundPoundImpact:
                case SfxType.StompImpact:
                case SfxType.BlockBreak: volume = 0.92f; pitchVar = 0.05f; minInterval = 0.06f; break;
                case SfxType.Death:
                case SfxType.HazardHit: volume = 0.88f; pitchVar = 0.04f; minInterval = 0.12f; break;
                case SfxType.PowerUp:
                case SfxType.Checkpoint:
                case SfxType.LevelFinish:
                case SfxType.AtomCollect: volume = 0.85f; pitchVar = 0.015f; minInterval = 0.1f; break;
                case SfxType.CrumbleWarn:
                case SfxType.FireJetWarn:
                case SfxType.StompWarn:
                case SfxType.LeaperWarn: volume = 0.6f; pitchVar = 0.04f; minInterval = 0.12f; break;
            }
        }

        // =========================================================================
        // PURE C# RETRO-ELECTRO SFX SYNTHESIZER (All 39 Bespoke Recipes)
        // =========================================================================
        private static class SfxSynth
        {
            private const float TwoPi = 6.283185307179586f;

            public static float[] Generate(SfxType type, int varIndex, int sr, float grit, float spread, int rootShiftSt)
            {
                uint seed = (uint)((int)type * 7919 + varIndex * 104729 + 31337);
                float varPitch = 1f + (varIndex == 0 ? 0f : (varIndex == 1 ? spread : -spread * 0.85f));
                float rootMult = Mathf.Pow(2f, rootShiftSt / 12f) * varPitch;

                float[] buf;
                switch (type)
                {
                    case SfxType.Jump: buf = SynthSweep(sr, 0.14f, 220f * rootMult, 587.33f * rootMult, 0.6f, 0.35f, 0.05f, 3400f, grit, ref seed); break;
                    case SfxType.DoubleJump: buf = SynthDoubleJump(sr, rootMult, grit, ref seed); break;
                    case SfxType.WallJump: buf = SynthWallJump(sr, rootMult, grit, ref seed); break;
                    case SfxType.Land: buf = SynthImpact(sr, 0.095f, 118f * varPitch, 40f, 0.12f, 450f, grit * 0.5f, ref seed); break;
                    case SfxType.Dash: buf = SynthWhoosh(sr, 0.19f, 1800f, 360f, 140f * varPitch, 55f, 0.55f, grit + 0.15f, ref seed); break;
                    case SfxType.DashBoost: buf = SynthDashBoost(sr, rootMult, grit, ref seed); break;
                    case SfxType.GroundPoundStart: buf = SynthGroundPoundStart(sr, rootMult, grit, ref seed); break;
                    case SfxType.GroundPoundImpact: buf = SynthImpact(sr, 0.42f, 155f * varPitch, 32f, 0.48f, 1600f, grit + 0.35f, ref seed); break;
                    case SfxType.PadLaunch: buf = SynthPadLaunch(sr, rootMult, grit, ref seed); break;
                    case SfxType.GlideOpen: buf = SynthGlideOpen(sr, rootMult, ref seed); break;
                    case SfxType.GravityFlip: buf = SynthGravityFlip(sr, rootMult, grit, ref seed); break;
                    case SfxType.LaneEnter: buf = SynthLaneEnter(sr, rootMult, ref seed); break;

                    case SfxType.PowerUp: buf = SynthArp(sr, new[] { 440f, 523.25f, 659.25f, 880f }, 0.082f, 0.24f, rootMult, true, grit, ref seed); break;
                    case SfxType.Checkpoint: buf = SynthArp(sr, new[] { 440f, 659.25f, 880f }, 0.095f, 0.28f, rootMult, false, grit * 0.5f, ref seed); break;
                    case SfxType.GateCross: buf = SynthGateCross(sr, rootMult, grit, ref seed); break;
                    case SfxType.DiamondCollect: buf = SynthArp(sr, new[] { 659.25f, 880f }, 0.065f, 0.18f, rootMult, false, 0f, ref seed); break;
                    case SfxType.AtomCollect: buf = SynthArp(sr, new[] { 440f, 659.25f, 987.77f }, 0.085f, 0.26f, rootMult, false, 0.08f, ref seed); break;
                    case SfxType.ChargeGain: buf = SynthSweep(sr, 0.17f, 329.63f * rootMult, 659.25f * rootMult, 0.45f, 0.55f, 0f, 4500f, grit * 0.4f, ref seed); break;
                    case SfxType.RechargeUse: buf = SynthArp(sr, new[] { 440f, 880f }, 0.045f, 0.15f, rootMult, false, 0.05f, ref seed); break;
                    case SfxType.RechargeReturn: buf = SynthBellPing(sr, 0.24f, 659.25f * rootMult, 1318.5f * rootMult, ref seed); break;
                    case SfxType.TimeOrbCollect: buf = SynthTimeOrb(sr, rootMult, false, grit, ref seed); break;
                    case SfxType.TimeOrbMalus: buf = SynthTimeOrb(sr, rootMult, true, grit + 0.25f, ref seed); break;
                    case SfxType.LevelFinish: buf = SynthLevelFinish(sr, rootMult, grit, ref seed); break;

                    case SfxType.CrackHit: buf = SynthCrack(sr, varPitch, grit + 0.2f, ref seed); break;
                    case SfxType.BlockBreak: buf = SynthBlockBreak(sr, varPitch, grit + 0.3f, ref seed); break;
                    case SfxType.CrumbleWarn: buf = SynthRattle(sr, 0.24f, 3, 950f * varPitch, ref seed); break;
                    case SfxType.CrumbleFall: buf = SynthCrumbleFall(sr, varPitch, grit, ref seed); break;

                    case SfxType.StompWarn: buf = SynthStompWarn(sr, rootMult, grit, ref seed); break;
                    case SfxType.StompImpact: buf = SynthImpact(sr, 0.46f, 132f * varPitch, 29f, 0.55f, 1300f, grit + 0.4f, ref seed); break;
                    case SfxType.FireJetWarn: buf = SynthFireJetWarn(sr, varPitch, ref seed); break;
                    case SfxType.FireJetOn: buf = SynthFireJetOn(sr, varPitch, grit + 0.3f, ref seed); break;
                    case SfxType.LeaperWarn: buf = SynthLeaperWarn(sr, rootMult, ref seed); break;
                    case SfxType.LeaperLeap: buf = SynthWhoosh(sr, 0.30f, 260f, 1650f, 180f * varPitch, 520f * varPitch, 0.48f, grit + 0.2f, ref seed); break;
                    case SfxType.LeaperSplash: buf = SynthLeaperSplash(sr, varPitch, grit, ref seed); break;
                    case SfxType.CannonShoot: buf = SynthCannon(sr, varPitch, grit + 0.25f, ref seed); break;

                    case SfxType.HazardHit: buf = SynthHazardHit(sr, varPitch, grit + 0.35f, ref seed); break;
                    case SfxType.Death: buf = SynthDeath(sr, rootMult, grit + 0.4f, ref seed); break;
                    case SfxType.Respawn: buf = SynthRespawn(sr, rootMult, ref seed); break;
                    case SfxType.StarLost: buf = SynthStarLost(sr, rootMult, grit * 0.4f, ref seed); break;

                    default: buf = SynthSweep(sr, 0.15f, 300f, 600f, 0.5f, 0.5f, 0f, 3000f, grit, ref seed); break;
                }

                NormalizeAndFadeEdges(buf, sr, 0.88f);
                return buf;
            }

            // --- Core Building Blocks ---

            private static float[] SynthSweep(int sr, float dur, float f0, float f1, float triMix, float sawMix, float noiseMix, float lpfHz, float grit, ref uint seed)
            {
                int n = (int)(sr * dur);
                float[] outBuf = new float[n];
                float phase = 0f, lp = 0f;

                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float t = i / (float)sr;
                    float freq = f0 * Mathf.Pow(f1 / Mathf.Max(20f, f0), Mathf.Pow(u, 0.72f));
                    phase += freq / sr;
                    if (phase >= 1f) phase -= 1f;

                    float tri = 4f * Mathf.Abs(phase - 0.5f) - 1f;
                    float saw = 2f * phase - 1f;
                    float nz = NextNoise(ref seed);
                    float env = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-u * 4.2f);
                    float raw = (tri * triMix + saw * sawMix + nz * noiseMix) * env;

                    lp = OnePoleLP(lp, raw, lpfHz * (1.2f - 0.6f * u), sr);
                    outBuf[i] = SoftSat(lp, 1f + grit * 2.5f);
                }
                return outBuf;
            }

            private static float[] SynthDoubleJump(int sr, float rootMult, float grit, ref uint seed)
            {
                int n = (int)(sr * 0.17f);
                float[] outBuf = new float[n];
                float p1 = 0f, p2 = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float f1 = 329.63f * rootMult * Mathf.Pow(2.6f, Mathf.Pow(u, 0.68f));
                    float f2 = f1 * 1.498f; // Musical fifth shimmer
                    p1 = (p1 + f1 / sr) % 1f;
                    p2 = (p2 + f2 / sr) % 1f;
                    float env = Mathf.Min(1f, u / 0.04f) * Mathf.Exp(-u * 4.8f);
                    float s = (Mathf.Sin(p1 * TwoPi) * 0.6f + (4f * Mathf.Abs(p2 - 0.5f) - 1f) * 0.35f + NextNoise(ref seed) * 0.08f * Mathf.Exp(-u * 14f)) * env;
                    outBuf[i] = SoftSat(s, 1f + grit);
                }
                return outBuf;
            }

            private static float[] SynthWallJump(int sr, float rootMult, float grit, ref uint seed)
            {
                int n = (int)(sr * 0.13f);
                float[] outBuf = new float[n];
                float p = 0f, clickP = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float t = i / (float)sr;
                    float f = 261.63f * rootMult * Mathf.Pow(2.4f, Mathf.Pow(u, 0.65f));
                    p = (p + f / sr) % 1f;
                    clickP = (clickP + 1380f / sr) % 1f;
                    float body = (4f * Mathf.Abs(p - 0.5f) - 1f) * Mathf.Exp(-u * 5f);
                    float tap = (Mathf.Sin(clickP * TwoPi) * 0.5f + NextNoise(ref seed) * 0.5f) * Mathf.Exp(-t * 95f);
                    outBuf[i] = SoftSat(body * 0.72f + tap * 0.55f, 1f + grit * 1.8f);
                }
                return outBuf;
            }

            private static float[] SynthImpact(int sr, float dur, float fStart, float fEnd, float crunch, float lpfHz, float grit, ref uint seed)
            {
                int n = (int)(sr * dur);
                float[] outBuf = new float[n];
                float p = 0f, metalP = 0f, lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)sr;
                    float u = i / (float)n;
                    float freq = fEnd + (fStart - fEnd) * Mathf.Exp(-t * 26f);
                    p = (p + freq / sr) % 1f;
                    metalP = (metalP + 412f / sr) % 1f;

                    float sub = Mathf.Sin(p * TwoPi) * Mathf.Exp(-t * (6.5f / dur * 0.25f + 5.5f));
                    float nz = NextNoise(ref seed) * Mathf.Exp(-t * 18f) * crunch;
                    float clang = (2f * metalP - 1f) * Mathf.Exp(-t * 28f) * crunch * 0.35f;
                    float click = t < 0.005f ? (1f - t / 0.005f) * 0.5f : 0f;

                    float raw = sub + nz + clang + click;
                    lp = OnePoleLP(lp, raw, lpfHz * (1.1f - 0.7f * u), sr);
                    outBuf[i] = SoftSat(lp, 1f + grit * 4.5f);
                }
                return outBuf;
            }

            private static float[] SynthWhoosh(int sr, float dur, float filterStart, float filterEnd, float toneStart, float toneEnd, float noiseAmt, float grit, ref uint seed)
            {
                int n = (int)(sr * dur);
                float[] outBuf = new float[n];
                float p = 0f, svL = 0f, svB = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float freq = toneStart * Mathf.Pow(toneEnd / Mathf.Max(20f, toneStart), u);
                    p = (p + freq / sr) % 1f;

                    float saw = 2f * p - 1f;
                    float nz = NextNoise(ref seed);
                    float env = Mathf.Min(1f, u / 0.07f) * Mathf.Exp(-u * 3.6f);
                    float raw = (saw * (1f - noiseAmt) + nz * noiseAmt) * env;

                    float fc = filterStart * Mathf.Pow(filterEnd / Mathf.Max(40f, filterStart), u);
                    float bp = SvfBand(raw, fc, 0.45f, sr, ref svL, ref svB);
                    outBuf[i] = SoftSat(bp * 1.4f + raw * 0.28f, 1f + grit * 3f);
                }
                return outBuf;
            }

            private static float[] SynthDashBoost(int sr, float rootMult, float grit, ref uint seed)
            {
                int n = (int)(sr * 0.30f);
                float[] outBuf = new float[n];
                float p1 = 0f, p2 = 0f, svL = 0f, svB = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float f1 = 220f * rootMult * Mathf.Pow(4.0f, Mathf.Pow(u, 0.75f));
                    p1 = (p1 + f1 / sr) % 1f;
                    p2 = (p2 + (f1 * 1.008f) / sr) % 1f;
                    float env = Mathf.Min(1f, u / 0.05f) * Mathf.Exp(-u * 3.4f);
                    float synth = ((2f * p1 - 1f) + (2f * p2 - 1f)) * 0.38f;
                    float air = SvfBand(NextNoise(ref seed), 600f + 3600f * u, 0.35f, sr, ref svL, ref svB);
                    outBuf[i] = SoftSat((synth + air * 0.6f) * env, 1f + grit * 3f);
                }
                return outBuf;
            }

            private static float[] SynthGroundPoundStart(int sr, float rootMult, float grit, ref uint seed)
            {
                int n = (int)(sr * 0.19f);
                float[] outBuf = new float[n];
                float p = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float freq = u < 0.22f
                        ? Mathf.Lerp(440f, 659.25f, u / 0.22f) * rootMult
                        : Mathf.Lerp(587.33f, 110f, (u - 0.22f) / 0.78f) * rootMult;
                    p = (p + freq / sr) % 1f;
                    float env = Mathf.Min(1f, u / 0.03f) * Mathf.Exp(-u * 3.0f);
                    outBuf[i] = SoftSat(((2f * p - 1f) * 0.6f + Mathf.Sin(p * TwoPi) * 0.4f + NextNoise(ref seed) * 0.08f) * env, 1f + grit * 2.5f);
                }
                return outBuf;
            }

            private static float[] SynthPadLaunch(int sr, float rootMult, float grit, ref uint seed)
            {
                int n = (int)(sr * 0.30f);
                float[] outBuf = new float[n];
                float p = 0f, modP = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float f = 165f * rootMult * Mathf.Pow(5.2f, Mathf.Pow(u, 0.58f));
                    modP = (modP + (f * 2.0f) / sr) % 1f;
                    p = (p + f / sr) % 1f;
                    float fm = Mathf.Sin(p * TwoPi + Mathf.Sin(modP * TwoPi) * (1.6f * (1f - u)));
                    float env = Mathf.Min(1f, u / 0.03f) * Mathf.Exp(-u * 3.5f);
                    outBuf[i] = SoftSat((fm * 0.85f + NextNoise(ref seed) * 0.06f * Mathf.Exp(-u * 12f)) * env, 1f + grit * 2f);
                }
                return outBuf;
            }

            private static float[] SynthGlideOpen(int sr, float rootMult, ref uint seed)
            {
                int n = (int)(sr * 0.28f);
                float[] outBuf = new float[n];
                float p1 = 0f, p2 = 0f, svL = 0f, svB = 0f;
                float f1 = 440f * rootMult;
                float f2 = 659.25f * rootMult;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    p1 = (p1 + f1 / sr) % 1f;
                    p2 = (p2 + f2 / sr) % 1f;
                    float env = Mathf.Sin(Mathf.Min(1f, u * 3f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 3.2f);
                    float air = SvfBand(NextNoise(ref seed), 1800f + 2200f * u, 0.5f, sr, ref svL, ref svB);
                    float chime = (Mathf.Sin(p1 * TwoPi) * 0.5f + Mathf.Sin(p2 * TwoPi) * 0.4f) * 0.45f;
                    outBuf[i] = (air * 0.65f + chime) * env;
                }
                return outBuf;
            }

            private static float[] SynthGravityFlip(int sr, float rootMult, float grit, ref uint seed)
            {
                int n = (int)(sr * 0.30f);
                float[] outBuf = new float[n];
                float p1 = 0f, p2 = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float f = u < 0.48f
                        ? Mathf.Lerp(659.25f, 165f, u / 0.48f) * rootMult
                        : Mathf.Lerp(165f, 523.25f, (u - 0.48f) / 0.52f) * rootMult;
                    p1 = (p1 + f / sr) % 1f;
                    p2 = (p2 + (f * 1.5f) / sr) % 1f;
                    float env = Mathf.Min(1f, u / 0.05f) * Mathf.Exp(-u * 3.1f);
                    float s = (Mathf.Sin(p1 * TwoPi) * 0.65f + (4f * Mathf.Abs(p2 - 0.5f) - 1f) * 0.35f) * env;
                    outBuf[i] = SoftSat(s + NextNoise(ref seed) * 0.04f * env, 1f + grit * 1.5f);
                }
                return outBuf;
            }

            private static float[] SynthLaneEnter(int sr, float rootMult, ref uint seed)
            {
                int n = (int)(sr * 0.25f);
                float[] outBuf = new float[n];
                float p = 0f, svL = 0f, svB = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float f = Mathf.Lerp(329.63f, 659.25f, u) * rootMult;
                    p = (p + f / sr) % 1f;
                    float env = Mathf.Min(1f, u / 0.1f) * Mathf.Exp(-u * 3.2f);
                    float wind = SvfBand(NextNoise(ref seed), 900f + 2600f * u, 0.4f, sr, ref svL, ref svB);
                    outBuf[i] = (wind * 0.55f + (4f * Mathf.Abs(p - 0.5f) - 1f) * 0.45f) * env;
                }
                return outBuf;
            }

            private static float[] SynthArp(int sr, float[] notes, float stepSec, float tailSec, float rootMult, bool useSaw, float grit, ref uint seed)
            {
                float dur = notes.Length * stepSec + tailSec;
                int n = (int)(sr * dur);
                float[] outBuf = new float[n];

                for (int k = 0; k < notes.Length; k++)
                {
                    int startIdx = (int)(k * stepSec * sr);
                    int noteLen = (int)((stepSec + tailSec) * sr);
                    float freq = notes[k] * rootMult;
                    float p1 = 0f, p2 = 0f, lp = 0f;

                    for (int i = 0; i < noteLen && startIdx + i < n; i++)
                    {
                        float t = i / (float)sr;
                        p1 = (p1 + freq / sr) % 1f;
                        p2 = (p2 + (freq * 1.006f) / sr) % 1f;
                        float env = Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t * (useSaw ? 7.5f : 9.5f));
                        float raw = useSaw
                            ? ((2f * p1 - 1f) + (2f * p2 - 1f)) * 0.35f
                            : (Mathf.Sin(p1 * TwoPi) * 0.65f + (4f * Mathf.Abs(p2 - 0.5f) - 1f) * 0.35f);
                        lp = OnePoleLP(lp, raw, useSaw ? (1200f + 3200f * env) : 6500f, sr);
                        outBuf[startIdx + i] += SoftSat(lp * env * 0.65f, 1f + grit * 2f);
                    }
                }
                AddSimpleEcho(outBuf, sr, 0.095f, 0.32f);
                return outBuf;
            }

            private static float[] SynthGateCross(int sr, float rootMult, float grit, ref uint seed)
            {
                float[] chord = { 440f, 523.25f, 659.25f, 987.77f }; // Am9 shimmer
                int n = (int)(sr * 0.38f);
                float[] outBuf = new float[n];
                float[] ph = new float[chord.Length];
                float svL = 0f, svB = 0f;

                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)sr;
                    float u = i / (float)n;
                    float sum = 0f;
                    for (int c = 0; c < chord.Length; c++)
                    {
                        ph[c] = (ph[c] + (chord[c] * rootMult) / sr) % 1f;
                        sum += (2f * ph[c] - 1f) * 0.22f + Mathf.Sin(ph[c] * TwoPi) * 0.16f;
                    }
                    float shimmer = SvfBand(NextNoise(ref seed), 1200f + 4200f * u, 0.3f, sr, ref svL, ref svB) * 0.35f;
                    float env = Mathf.Min(1f, t / 0.012f) * Mathf.Exp(-t * 6.5f);
                    outBuf[i] = SoftSat((sum + shimmer) * env, 1f + grit * 1.6f);
                }
                AddSimpleEcho(outBuf, sr, 0.08f, 0.3f);
                return outBuf;
            }

            private static float[] SynthBellPing(int sr, float dur, float f1, float f2, ref uint seed)
            {
                int n = (int)(sr * dur);
                float[] outBuf = new float[n];
                float p1 = 0f, p2 = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)sr;
                    p1 = (p1 + f1 / sr) % 1f;
                    p2 = (p2 + f2 / sr) % 1f;
                    float env = Mathf.Min(1f, t / 0.008f) * Mathf.Exp(-t * 11f);
                    outBuf[i] = (Mathf.Sin(p1 * TwoPi) * 0.75f + Mathf.Sin(p2 * TwoPi) * 0.25f) * env;
                }
                return outBuf;
            }

            private static float[] SynthTimeOrb(int sr, float rootMult, bool isMalus, float grit, ref uint seed)
            {
                if (!isMalus)
                {
                    float[] buf = SynthArp(sr, new[] { 523.25f, 783.99f, 1046.5f }, 0.055f, 0.18f, rootMult, false, 0f, ref seed);
                    // Add crisp mechanical clock tick at start
                    int tickLen = Mathf.Min(buf.Length, (int)(sr * 0.025f));
                    float p = 0f;
                    for (int i = 0; i < tickLen; i++)
                    {
                        float t = i / (float)sr;
                        p = (p + 2400f / sr) % 1f;
                        buf[i] += Mathf.Sin(p * TwoPi) * Mathf.Exp(-t * 140f) * 0.45f;
                    }
                    return buf;
                }
                else
                {
                    // Malus: tense detuned minor-2nd downward glitch buzz
                    int n = (int)(sr * 0.34f);
                    float[] outBuf = new float[n];
                    float p1 = 0f, p2 = 0f, hold = 0f;
                    for (int i = 0; i < n; i++)
                    {
                        float u = i / (float)n;
                        float f1 = Mathf.Lerp(329.63f, 220f, u) * rootMult;
                        float f2 = f1 * 1.06f; // Dissonant minor 2nd
                        p1 = (p1 + f1 / sr) % 1f;
                        p2 = (p2 + f2 / sr) % 1f;
                        float env = Mathf.Min(1f, u / 0.03f) * Mathf.Exp(-u * 3.2f);
                        float raw = ((2f * p1 - 1f) + (2f * p2 - 1f)) * 0.5f * env;
                        if (i % 5 == 0) hold = Mathf.Round(raw * 12f) / 12f;
                        outBuf[i] = SoftSat(hold, 1f + grit * 3f);
                    }
                    return outBuf;
                }
            }

            private static float[] SynthLevelFinish(int sr, float rootMult, float grit, ref uint seed)
            {
                // Heroic A-Major Aether flash chord + ascending arp
                float[] arp = SynthArp(sr, new[] { 440f, 554.37f, 659.25f, 880f }, 0.095f, 0.58f, rootMult, true, grit * 0.6f, ref seed);
                int n = arp.Length;
                float[] padNotes = { 220f, 329.63f, 440f, 554.37f };
                float[] ph = new float[padNotes.Length];
                float lp = 0f;

                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)sr;
                    float u = i / (float)n;
                    float sum = 0f;
                    for (int c = 0; c < padNotes.Length; c++)
                    {
                        ph[c] = (ph[c] + (padNotes[c] * rootMult) / sr) % 1f;
                        sum += (2f * ph[c] - 1f) * 0.14f;
                    }
                    float env = Mathf.Min(1f, t / 0.14f) * Mathf.Exp(-u * 2.1f);
                    lp = OnePoleLP(lp, sum * env, 900f + 2600f * Mathf.Sin(u * Mathf.PI), sr);
                    arp[i] = SoftSat(arp[i] * 0.72f + lp * 0.65f, 1.3f);
                }
                AddSimpleEcho(arp, sr, 0.14f, 0.38f);
                return arp;
            }

            private static float[] SynthCrack(int sr, float varPitch, float grit, ref uint seed)
            {
                int n = (int)(sr * 0.15f);
                float[] outBuf = new float[n];
                float p1 = 0f, p2 = 0f, svL = 0f, svB = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)sr;
                    p1 = (p1 + (1750f * varPitch) / sr) % 1f;
                    p2 = (p2 + (2890f * varPitch) / sr) % 1f;
                    float snap = SvfBand(NextNoise(ref seed), 3200f * varPitch, 0.5f, sr, ref svL, ref svB) * Mathf.Exp(-t * 42f);
                    float glass = (Mathf.Sin(p1 * TwoPi) + Mathf.Sin(p2 * TwoPi)) * 0.25f * Mathf.Exp(-t * 36f);
                    outBuf[i] = SoftSat(snap * 1.1f + glass, 1f + grit * 2.5f);
                }
                return outBuf;
            }

            private static float[] SynthBlockBreak(int sr, float varPitch, float grit, ref uint seed)
            {
                float[] impact = SynthImpact(sr, 0.38f, 170f * varPitch, 42f, 0.5f, 2400f, grit, ref seed);
                // Layer 4 cascading glass/neon shard pings
                float[] shardFreqs = { 1120f, 1680f, 940f, 2240f };
                float[] shardStarts = { 0.01f, 0.045f, 0.09f, 0.14f };
                for (int s = 0; s < shardFreqs.Length; s++)
                {
                    int start = (int)(shardStarts[s] * sr);
                    float p = 0f;
                    for (int i = 0; i < (int)(0.12f * sr) && start + i < impact.Length; i++)
                    {
                        float t = i / (float)sr;
                        p = (p + (shardFreqs[s] * varPitch) / sr) % 1f;
                        float env = Mathf.Exp(-t * 28f);
                        impact[start + i] += ((4f * Mathf.Abs(p - 0.5f) - 1f) * 0.26f + NextNoise(ref seed) * 0.15f) * env;
                    }
                }
                return impact;
            }

            private static float[] SynthRattle(int sr, float dur, int ticks, float freq, ref uint seed)
            {
                int n = (int)(sr * dur);
                float[] outBuf = new float[n];
                int step = n / Mathf.Max(1, ticks);
                for (int k = 0; k < ticks; k++)
                {
                    int st = k * step;
                    float p = 0f;
                    for (int i = 0; i < Mathf.Min(step, (int)(0.045f * sr)) && st + i < n; i++)
                    {
                        float t = i / (float)sr;
                        p = (p + (freq * (1f + k * 0.08f)) / sr) % 1f;
                        float env = Mathf.Exp(-t * 85f);
                        outBuf[st + i] += (Mathf.Sin(p * TwoPi) * 0.45f + NextNoise(ref seed) * 0.55f) * env * 0.75f;
                    }
                }
                return outBuf;
            }

            private static float[] SynthCrumbleFall(int sr, float varPitch, float grit, ref uint seed)
            {
                int n = (int)(sr * 0.38f);
                float[] outBuf = new float[n];
                float lp = 0f, p = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float f = Mathf.Lerp(140f, 45f, u) * varPitch;
                    p = (p + f / sr) % 1f;
                    float rumble = (NextNoise(ref seed) * 0.7f + Mathf.Sin(p * TwoPi) * 0.45f) * Mathf.Exp(-u * 2.6f);
                    lp = OnePoleLP(lp, rumble, Mathf.Lerp(950f, 180f, u), sr);
                    outBuf[i] = SoftSat(lp, 1f + grit * 2.2f);
                }
                return outBuf;
            }

            private static float[] SynthStompWarn(int sr, float rootMult, float grit, ref uint seed)
            {
                int n = (int)(sr * 0.28f);
                float[] outBuf = new float[n];
                float p = 0f, tickP = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float f = Mathf.Lerp(140f, 260f, u) * rootMult;
                    p = (p + f / sr) % 1f;
                    tickP = (tickP + (880f * rootMult) / sr) % 1f;
                    float hum = (2f * p - 1f) * 0.35f * Mathf.Sin(u * Mathf.PI);
                    float tick1 = u < 0.25f ? Mathf.Exp(-u * 38f) : 0f;
                    float tick2 = u >= 0.45f ? Mathf.Exp(-(u - 0.45f) * 38f) : 0f;
                    float tick = Mathf.Sin(tickP * TwoPi) * (tick1 + tick2) * 0.55f;
                    outBuf[i] = SoftSat(hum + tick + NextNoise(ref seed) * 0.04f, 1f + grit * 1.5f);
                }
                return outBuf;
            }

            private static float[] SynthFireJetWarn(int sr, float varPitch, ref uint seed)
            {
                int n = (int)(sr * 0.28f);
                float[] outBuf = new float[n];
                float p = 0f, svL = 0f, svB = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float hiss = SvfBand(NextNoise(ref seed), Mathf.Lerp(1400f, 3600f, u) * varPitch, 0.35f, sr, ref svL, ref svB);
                    float f = Mathf.Lerp(580f, 1320f, u) * varPitch;
                    p = (p + f / sr) % 1f;
                    float env = Mathf.Sin(u * Mathf.PI);
                    outBuf[i] = (hiss * 0.7f + Mathf.Sin(p * TwoPi) * 0.28f) * env;
                }
                return outBuf;
            }

            private static float[] SynthFireJetOn(int sr, float varPitch, float grit, ref uint seed)
            {
                int n = (int)(sr * 0.48f);
                float[] outBuf = new float[n];
                float svL = 0f, svB = 0f, lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float nz = NextNoise(ref seed);
                    float roar = SvfBand(nz, Mathf.Lerp(950f, 420f, u) * varPitch, 0.65f, sr, ref svL, ref svB);
                    lp = OnePoleLP(lp, nz, 320f, sr);
                    float env = Mathf.Min(1f, u / 0.05f) * Mathf.Exp(-u * 2.2f);
                    outBuf[i] = SoftSat((roar * 0.9f + lp * 0.8f) * env, 1f + grit * 3.5f);
                }
                return outBuf;
            }

            private static float[] SynthLeaperWarn(int sr, float rootMult, ref uint seed)
            {
                int n = (int)(sr * 0.26f);
                float[] outBuf = new float[n];
                float p = 0f, lfo = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    lfo = (lfo + 18f / sr) % 1f;
                    float f = (Mathf.Lerp(130f, 290f, u) + Mathf.Sin(lfo * TwoPi) * 28f) * rootMult;
                    p = (p + f / sr) % 1f;
                    float env = Mathf.Sin(u * Mathf.PI);
                    outBuf[i] = (Mathf.Sin(p * TwoPi) * 0.65f + NextNoise(ref seed) * 0.14f) * env;
                }
                return outBuf;
            }

            private static float[] SynthLeaperSplash(int sr, float varPitch, float grit, ref uint seed)
            {
                int n = (int)(sr * 0.34f);
                float[] outBuf = new float[n];
                float svL = 0f, svB = 0f, p = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float sizzle = SvfBand(NextNoise(ref seed), Mathf.Lerp(2600f, 750f, u) * varPitch, 0.45f, sr, ref svL, ref svB);
                    float f = Mathf.Lerp(420f, 110f, u) * varPitch;
                    p = (p + f / sr) % 1f;
                    float env = Mathf.Min(1f, u / 0.03f) * Mathf.Exp(-u * 3.2f);
                    outBuf[i] = SoftSat((sizzle * 0.85f + Mathf.Sin(p * TwoPi) * 0.35f) * env, 1f + grit * 2f);
                }
                return outBuf;
            }

            private static float[] SynthCannon(int sr, float varPitch, float grit, ref uint seed)
            {
                int n = (int)(sr * 0.25f);
                float[] outBuf = new float[n];
                float p = 0f, lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)sr;
                    float f = (55f + 320f * Mathf.Exp(-t * 28f)) * varPitch;
                    p = (p + f / sr) % 1f;
                    float body = (Mathf.Sin(p * TwoPi) * 0.65f + (2f * p - 1f) * 0.35f) * Mathf.Exp(-t * 11f);
                    float blast = NextNoise(ref seed) * Mathf.Exp(-t * 22f) * 0.5f;
                    lp = OnePoleLP(lp, body + blast, 1800f, sr);
                    outBuf[i] = SoftSat(lp, 1f + grit * 4f);
                }
                return outBuf;
            }

            private static float[] SynthHazardHit(int sr, float varPitch, float grit, ref uint seed)
            {
                int n = (int)(sr * 0.19f);
                float[] outBuf = new float[n];
                float p1 = 0f, p2 = 0f, hold = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float f = Mathf.Lerp(520f, 110f, u) * varPitch;
                    p1 = (p1 + f / sr) % 1f;
                    p2 = (p2 + (f * 1.414f) / sr) % 1f;
                    float env = Mathf.Exp(-u * 4.5f);
                    float raw = ((2f * p1 - 1f) * 0.55f + (2f * p2 - 1f) * 0.35f + NextNoise(ref seed) * 0.3f) * env;
                    if (i % 4 == 0) hold = Mathf.Round(raw * 10f) / 10f;
                    outBuf[i] = SoftSat(hold, 1f + grit * 4f);
                }
                return outBuf;
            }

            private static float[] SynthDeath(int sr, float rootMult, float grit, ref uint seed)
            {
                int n = (int)(sr * 0.28f); // Fits cleanly inside 0.25s instant respawn loop
                float[] outBuf = new float[n];
                float p1 = 0f, p2 = 0f, hold = 0f, lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float f = 440f * rootMult * Mathf.Pow(0.12f, Mathf.Pow(u, 0.7f));
                    p1 = (p1 + f / sr) % 1f;
                    p2 = (p2 + (f * 1.33f) / sr) % 1f;
                    float env = Mathf.Exp(-u * 3.4f);
                    float raw = ((2f * p1 - 1f) * 0.5f + (2f * p2 - 1f) * 0.35f + NextNoise(ref seed) * 0.42f * Mathf.Exp(-u * 8f)) * env;
                    if (i % 5 == 0) hold = Mathf.Round(raw * 8f) / 8f;
                    lp = OnePoleLP(lp, hold, Mathf.Lerp(3800f, 380f, u), sr);
                    outBuf[i] = SoftSat(lp, 1f + grit * 4.5f);
                }
                return outBuf;
            }

            private static float[] SynthRespawn(int sr, float rootMult, ref uint seed)
            {
                int n = (int)(sr * 0.21f);
                float[] outBuf = new float[n];
                float p1 = 0f, p2 = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float f = 165f * rootMult * Mathf.Pow(4.0f, Mathf.Pow(u, 0.65f));
                    p1 = (p1 + f / sr) % 1f;
                    p2 = (p2 + (f * 1.5f) / sr) % 1f;
                    float env = Mathf.Sin(Mathf.Min(1f, u * 2.2f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 3.8f);
                    outBuf[i] = (Mathf.Sin(p1 * TwoPi) * 0.65f + (4f * Mathf.Abs(p2 - 0.5f) - 1f) * 0.35f) * env;
                }
                return outBuf;
            }

            private static float[] SynthStarLost(int sr, float rootMult, float grit, ref uint seed)
            {
                return SynthArp(sr, new[] { 329.63f, 261.63f }, 0.12f, 0.24f, rootMult, false, grit, ref seed);
            }

            // --- DSP Utilities ---

            private static void AddSimpleEcho(float[] buf, int sr, float delaySec, float feedback)
            {
                int offset = Mathf.Clamp((int)(delaySec * sr), 1, buf.Length - 1);
                for (int i = offset; i < buf.Length; i++)
                    buf[i] += buf[i - offset] * feedback;
            }

            private static float OnePoleLP(float state, float input, float cutoffHz, int sr)
            {
                float c = Mathf.Clamp(cutoffHz, 40f, sr * 0.45f);
                float a = 1f - Mathf.Exp(-TwoPi * c / sr);
                return state + (input - state) * a;
            }

            private static float SvfBand(float input, float cutoffHz, float q, int sr, ref float low, ref float band)
            {
                float c = Mathf.Clamp(cutoffHz, 50f, sr * 0.24f);
                float f = 2f * Mathf.Sin(Mathf.PI * c / sr);
                float hp = input - low - q * band;
                band += f * hp;
                low += f * band;
                return band;
            }

            private static float SoftSat(float x, float drive)
            {
                float d = x * drive;
                if (d > 3f) return 1f;
                if (d < -3f) return -1f;
                return (float)Math.Tanh(d);
            }

            private static float NextNoise(ref uint s)
            {
                s ^= s << 13;
                s ^= s >> 17;
                s ^= s << 5;
                return (s / 2147483648f) - 1f;
            }

            private static void NormalizeAndFadeEdges(float[] buf, int sr, float peakTarget)
            {
                float peak = 0.0001f;
                for (int i = 0; i < buf.Length; i++)
                {
                    float a = Mathf.Abs(buf[i]);
                    if (a > peak) peak = a;
                }
                float scale = peakTarget / peak;
                int fadeIn = Mathf.Min(buf.Length / 10, (int)(sr * 0.003f));
                int fadeOut = Mathf.Min(buf.Length / 4, (int)(sr * 0.012f));

                for (int i = 0; i < buf.Length; i++)
                {
                    float g = scale;
                    if (i < fadeIn) g *= i / (float)Mathf.Max(1, fadeIn);
                    int fromEnd = buf.Length - 1 - i;
                    if (fromEnd < fadeOut) g *= fromEnd / (float)Mathf.Max(1, fadeOut);
                    buf[i] = Mathf.Clamp(buf[i] * g, -1f, 1f);
                }
            }
        }
    }
}
#endif