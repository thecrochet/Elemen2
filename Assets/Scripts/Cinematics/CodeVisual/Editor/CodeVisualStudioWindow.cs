#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Elemento.Cinematics
{
    // Elemento > Cinematics > Code-Visual Studio
    //
    // The Unity side of the HTML Code-Visual Studio, like the Strudel Importer for the music:
    //   1. IMPORT  the .ascii.json of the HTML (paste, one file, or a whole folder)
    //   2. ADJUST  the same options as the HTML, with a live picture
    //   3. BAKE    reads your videos / images from the sources folder (they never enter the project)
    //   4. USE     put the film in an archive note
    //
    // Nothing is created or replaced without a question first.
    public class CodeVisualStudioWindow : EditorWindow
    {
        private const string DefaultOutput = "Assets/Cinematics/CodeVisual";
        private const string DrawShaderName = "Elemento/Cinematics/CodeVisual";
        private const string NotesPath = "Assets/Data/NoteLibrary.asset";
        private const string Pref = "Elemento.CodeVisual.";

        private static readonly string[] FpsNames = { "12", "15", "24", "30" };
        private static readonly int[] FpsValues = { 12, 15, 24, 30 };
        private static readonly string[] DetailNames = { "160 columns", "240 columns (best)" };
        private static readonly int[] DetailValues = { 160, 240 };

        [SerializeField] private CodeVisualAsset _film;
        [SerializeField] private int _shot;
        [SerializeField] private float _time;

        private CodeVisualAsset _pending;       // imported, not saved yet
        private CodeVisualAsset _pendingOld;    // the film it would update
        private string _report = "1. In the HTML: Export .ascii.json\n2. Here: Load .ascii.json, or Paste";
        private string _sources, _ffmpeg;
        private int _fps, _detail;
        private bool _light;
        private bool _showSetup;
        private int _note = 1;
        private Font _font;

        private CodeVisualRenderer _renderer;
        private RenderTexture _picture;
        private bool _playing, _shotOnly;
        private bool _pulse = true;
        private bool _soundOn = true;

        // the sounds you hear in this window (a hidden object, never saved)
        private GameObject _soundHost;
        private AudioSource _voicePreview;
        private CodeVisualSound _sound;
        private bool _soundRunning;
        private double _lastTick;
        private Vector2 _leftScroll, _rightScroll;

        private CodeVisualVideoReader _reader;
        private readonly List<int> _toBake = new List<int>();
        private CodeVisualAsset _bakeFilm;
        private int _bakeShot = -1;
        private string _bakeKey;
        private string _bakeLog = "";

        private CodeVisualAsset Shown => _pending != null ? _pending : _film;
        private bool Baking => _bakeFilm != null;

        [MenuItem("Elemento/Cinematics/Code-Visual Studio")]
        public static void ShowWindow()
        {
            var window = GetWindow<CodeVisualStudioWindow>("Code-Visual Studio");
            window.minSize = new Vector2(1080f, 620f);
            window.Show();
        }

        private void OnEnable()
        {
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace("\\", "/");
            _sources = EditorPrefs.GetString(Pref + "Sources", project + "/CinematicSources");
            _ffmpeg = EditorPrefs.GetString(Pref + "Ffmpeg", "");
            _fps = EditorPrefs.GetInt(Pref + "Fps", 24);
            _detail = EditorPrefs.GetInt(Pref + "Detail", 240);
            _light = EditorPrefs.GetBool(Pref + "Light", false);
            _font = AssetDatabase.LoadAssetAtPath<Font>(CodeVisualGlyphAtlas.DefaultFont);
            _renderer = new CodeVisualRenderer();
            _lastTick = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            Undo.undoRedoPerformed += Repaint;
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            Undo.undoRedoPerformed -= Repaint;
            _reader?.Cancel();
            _reader = null;
            _bakeFilm = null;
            StopSound();
            if (_soundHost != null) DestroyImmediate(_soundHost);
            _renderer?.Dispose();
            if (_picture != null) { _picture.Release(); DestroyImmediate(_picture); }
            DropPending();
        }

        private void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            float dt = (float)Math.Min(0.1, now - _lastTick);
            _lastTick = now;

            if (Baking) { StopSound(); BakeTick(); Repaint(); return; }

            CodeVisualAsset film = Shown;
            if (!_playing || film == null || film.Shots.Length == 0) { StopSound(); return; }
            _shot = Mathf.Clamp(_shot, 0, film.Shots.Length - 1);
            _time += dt;
            if (_shotOnly)
            {
                float start = film.StartOf(_shot), length = film.Shots[_shot].SafeDuration;
                if (_time >= start + length || _time < start) _time = start;
            }
            else
            {
                if (_time >= film.Duration) _time = 0f;
                _shot = Mathf.Max(0, film.ShotAt(_time, out _));
            }
            PreviewSound(film, dt);
            Repaint();
        }

        // ================================================================== SOUND PREVIEW
        // The voice goes on when the film starts again, like in the game. It restarts when it is finished.
        private void PreviewSound(CodeVisualAsset film, float dt)
        {
            if (!_soundOn) { StopSound(); return; }

            float from = _shotOnly ? film.StartOf(_shot) : 0f;
            float to = _shotOnly ? from + film.Shots[_shot].SafeDuration : film.Duration;

            if (!_soundRunning)
            {
                if (_soundHost == null)
                {
                    _soundHost = EditorUtility.CreateGameObjectWithHideFlags("CodeVisual_Sound", HideFlags.HideAndDontSave, typeof(AudioSource));
                    _voicePreview = _soundHost.GetComponent<AudioSource>();
                    _voicePreview.playOnAwake = false;
                    _voicePreview.spatialBlend = 0f;
                    _sound = new CodeVisualSound();
                }
                _soundRunning = true;
                _soundTime = _time;
                _sound.Begin(_soundHost, film, _time, 1f, true);
                PlayVoicePreview(film, _time);
            }

            bool startedAgain = _time < _soundTime;
            if (startedAgain && !_voicePreview.isPlaying) PlayVoicePreview(film, from);
            _soundTime = _time;
            _sound.Follow(film, _time, from, to, false, _voicePreview.isPlaying ? 1f : 0f, 1f, dt);
        }

        private float _soundTime;

        private void PlayVoicePreview(CodeVisualAsset film, float at)
        {
            _voicePreview.Stop();
            _voicePreview.clip = film.VoiceOver;
            if (film.VoiceOver == null || at >= film.VoiceOver.length) return;
            _voicePreview.time = at;
            _voicePreview.Play();
        }

        // also called after a click on the timeline: the next frame starts the sounds at the new place
        private void StopSound()
        {
            if (!_soundRunning) return;
            _soundRunning = false;
            _sound?.Stop();
            if (_voicePreview != null) _voicePreview.Stop();
        }

        // ================================================================== WINDOW
        private void OnGUI()
        {
            DrawToolbar();
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(300f)))
                {
                    _leftScroll = EditorGUILayout.BeginScrollView(_leftScroll);
                    DrawImport();
                    DrawShots();
                    DrawBake();
                    DrawUse();
                    EditorGUILayout.EndScrollView();
                }
                using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
                    DrawStage();
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(350f)))
                {
                    _rightScroll = EditorGUILayout.BeginScrollView(_rightScroll);
                    using (new EditorGUI.DisabledScope(Baking)) DrawInspector();
                    EditorGUILayout.EndScrollView();
                }
            }
        }

        // questions and changes run just after the window is drawn: Unity does not like them in the middle
        private void Later(Action action)
        {
            EditorApplication.delayCall += () =>
            {
                if (this == null) return;
                action();
                Repaint();
            };
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            using (new EditorGUI.DisabledScope(Baking))
            {
                GUILayout.Label("Film", GUILayout.Width(32f));
                EditorGUI.BeginChangeCheck();
                var picked = (CodeVisualAsset)EditorGUILayout.ObjectField(_film, typeof(CodeVisualAsset), false, GUILayout.Width(260f));
                if (EditorGUI.EndChangeCheck()) OpenFilm(picked);
                if (GUILayout.Button("Load .ascii.json...", EditorStyles.toolbarButton)) Later(LoadJson);
                if (GUILayout.Button("Paste", EditorStyles.toolbarButton)) Later(() => Read(EditorGUIUtility.systemCopyBuffer));
                if (GUILayout.Button("Import a Folder...", EditorStyles.toolbarButton)) Later(ImportFolder);
                if (GUILayout.Button("New Empty Film...", EditorStyles.toolbarButton)) Later(NewFilm);
                GUILayout.FlexibleSpace();
                _showSetup = GUILayout.Toggle(_showSetup, "Setup", EditorStyles.toolbarButton);
            }
            if (_showSetup) DrawSetup();
        }

        private void DrawSetup()
        {
            using (new EditorGUILayout.VerticalScope("box"))
            {
                PathRow("Sources folder", ref _sources, "Sources", true, "Where your .mp4 / .png files live. Keep it OUTSIDE of Assets, so they are never in the game.");
                if (_sources.Replace("\\", "/").StartsWith(Application.dataPath, StringComparison.OrdinalIgnoreCase))
                    EditorGUILayout.HelpBox("This folder is inside Assets: Unity will import the videos. Move it next to Assets.", MessageType.Warning);
                PathRow("ffmpeg (optional)", ref _ffmpeg, "Ffmpeg", false, "Leave empty. Only for videos Unity cannot read: the path of ffmpeg.exe.");
                using (new EditorGUILayout.HorizontalScope())
                {
                    _font = (Font)EditorGUILayout.ObjectField(new GUIContent("Font of the characters", "Used for every film."), _font, typeof(Font), false);
                    if (GUILayout.Button("Draw the Characters Again", GUILayout.Width(190f)) &&
                        EditorUtility.DisplayDialog("Draw the characters again?", "This replaces " + CodeVisualGlyphAtlas.Path + ".\nEvery film will use the new letters.", "Replace", "Cancel"))
                        Later(() => MakeAtlas());
                }
            }
        }

        private void PathRow(string label, ref string value, string key, bool folder, string tip)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                value = EditorGUILayout.TextField(new GUIContent(label, tip), value);
                if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
                {
                    string picked = folder ? EditorUtility.OpenFolderPanel(label, value, "") : EditorUtility.OpenFilePanel(label, "", "");
                    if (!string.IsNullOrEmpty(picked)) { value = picked; GUI.changed = true; GUI.FocusControl(null); }
                }
                if (EditorGUI.EndChangeCheck()) EditorPrefs.SetString(Pref + key, value);
            }
        }

        // ================================================================== 1. IMPORT
        private void DrawImport()
        {
            Title("1. Import");
            EditorGUILayout.HelpBox(_report, _report.StartsWith("ERROR") ? MessageType.Error : MessageType.None);
            if (_pending == null) return;

            EditorGUILayout.HelpBox("This is a preview. Nothing is saved yet.", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(_pendingOld != null ? "Update the Film..." : "Create the Film...", GUILayout.Height(28f))) Later(SavePending);
                if (GUILayout.Button("Cancel", GUILayout.Height(28f), GUILayout.Width(70f))) Later(() => { DropPending(); _report = "Import cancelled."; });
            }
        }

        private void LoadJson()
        {
            string path = EditorUtility.OpenFilePanel("Code-Visual file", EditorPrefs.GetString(Pref + "JsonFolder", ""), "json");
            if (string.IsNullOrEmpty(path)) return;
            EditorPrefs.SetString(Pref + "JsonFolder", Path.GetDirectoryName(path));
            Read(File.ReadAllText(path));
        }

        private void Read(string json)
        {
            DropPending();
            CodeVisualAsset fresh = CreateInstance<CodeVisualAsset>();
            _report = CodeVisualJson.Read(json, fresh, null, out bool ok);
            if (!ok) { DestroyImmediate(fresh); return; }

            // the film is already here? read again, and keep the Unity-only choices
            _pendingOld = FindFilm(fresh.CinematicId);
            if (_pendingOld != null)
            {
                _report = CodeVisualJson.Read(json, fresh, _pendingOld, out _);
                _report += "\nTHIS FILM EXISTS. Changes:\n" + Shorten(CodeVisualJson.Compare(_pendingOld, fresh), 14);
            }
            fresh.hideFlags = HideFlags.HideAndDontSave;
            fresh.DrawShader = Shader.Find(DrawShaderName);
            fresh.GlyphAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>(CodeVisualGlyphAtlas.Path);
            _pending = fresh;
            _shot = 0;
            _time = 0f;
            _renderer.ForgetPictures();
        }

        private void SavePending()
        {
            CodeVisualAsset old = _pendingOld;
            string message;
            if (old != null)
            {
                message = "UPDATE " + AssetDatabase.GetAssetPath(old) + "\n\n" + Shorten(CodeVisualJson.Compare(old, _pending), 16)
                          + "\nThe HTML wins for the picture. Voice Over, Ambience, Sound Cues, React To, Video Start and the baked pictures are kept.";
                int choice = EditorUtility.DisplayDialogComplex("Update this film?", message, "Update", "Cancel", "Make a new film");
                if (choice == 1) return;
                if (choice == 2) { old = null; _pending.CinematicId = FreeId(_pending.CinematicId); }
            }
            else
            {
                message = "This will create:\n- " + FilmPath(_pending.CinematicId) + Missing();
                if (!EditorUtility.DisplayDialog("Create this film?", message, "Create", "Cancel")) return;
            }
            CodeVisualAsset saved = Save(_pending, old);
            DropPending();
            OpenFilm(saved);
            _report = "Saved: " + AssetDatabase.GetAssetPath(saved) + "\nNext: 3. Bake (only needed for Video, Image and JS shots).";
        }

        private CodeVisualAsset Save(CodeVisualAsset fresh, CodeVisualAsset old)
        {
            fresh.DrawShader = Shader.Find(DrawShaderName);
            fresh.GlyphAtlas = MakeAtlasIfMissing();
            if (fresh.DrawShader == null) Debug.LogError("Code-Visual Studio: the shader " + DrawShaderName + " is missing. Add CodeVisual.shader to Assets/ART/Shaders/Cinematics.");

            CodeVisualAsset target = old;
            if (target == null)
            {
                string path = FilmPath(fresh.CinematicId);
                CodeVisualFiles.EnsureFolder(Path.GetDirectoryName(path).Replace("\\", "/"));
                target = CreateInstance<CodeVisualAsset>();
                AssetDatabase.CreateAsset(target, path);
            }
            else Undo.RecordObject(target, "Import Code-Visual film");

            // copy the fields one by one: the asset keeps its name, its place and every link to it
            target.CinematicId = fresh.CinematicId;
            target.Bpm = fresh.Bpm;
            target.SkipMode = fresh.SkipMode;
            target.VoiceOver = fresh.VoiceOver;
            target.ReactTo = fresh.ReactTo;
            target.Ambience = fresh.Ambience;
            target.AmbienceVolume = fresh.AmbienceVolume;
            target.AmbienceUnderVoice = fresh.AmbienceUnderVoice;
            target.Cues = fresh.Cues;
            target.DrawShader = fresh.DrawShader;
            target.GlyphAtlas = fresh.GlyphAtlas;
            target.Shots = fresh.Shots;
            EditorUtility.SetDirty(target);
            AssetDatabase.SaveAssets();
            return target;
        }

        private void ImportFolder()
        {
            string folder = EditorUtility.OpenFolderPanel("Folder with .ascii.json files", EditorPrefs.GetString(Pref + "JsonFolder", ""), "");
            if (string.IsNullOrEmpty(folder)) return;
            DropPending();

            var films = new List<CodeVisualAsset>();
            var olds = new List<CodeVisualAsset>();
            var seen = new HashSet<string>();
            string list = "", problems = "";
            foreach (string file in Directory.GetFiles(folder, "*.json"))
            {
                string json = File.ReadAllText(file);
                CodeVisualAsset film = CreateInstance<CodeVisualAsset>();
                string report = CodeVisualJson.Read(json, film, null, out bool ok);
                if (!ok || !seen.Add(film.CinematicId))
                {
                    problems += "\n- " + Path.GetFileName(file) + ": " + (ok ? "same Cinematic ID as another file (" + film.CinematicId + ")" : report.Split('\n')[0]);
                    DestroyImmediate(film);
                    continue;
                }
                CodeVisualAsset old = FindFilm(film.CinematicId);
                if (old != null) CodeVisualJson.Read(json, film, old, out _);
                films.Add(film);
                olds.Add(old);
                list += "\n- " + film.CinematicId + (old != null ? "  (UPDATE)" : "  (new)");
            }

            if (films.Count == 0) { _report = "ERROR: no usable .ascii.json in this folder." + problems; return; }
            if (EditorUtility.DisplayDialog("Import " + films.Count + " film(s)?", Shorten(list.Trim(), 20) + (problems != "" ? "\n\nSKIPPED:" + problems : "") + "\n\nFor updates, the HTML wins for the picture." + Missing(), "Import", "Cancel"))
            {
                CodeVisualAsset last = null;
                for (int i = 0; i < films.Count; i++) last = Save(films[i], olds[i]);
                OpenFilm(last);
                _report = films.Count + " film(s) imported. Open each one and Bake it." + (problems != "" ? "\nSKIPPED:" + problems : "");
            }
            foreach (CodeVisualAsset film in films) DestroyImmediate(film);
        }

        private void NewFilm()
        {
            string id = FreeId("CINE_NEW");
            if (!EditorUtility.DisplayDialog("New empty film?", "This will create:\n- " + FilmPath(id) + Missing(), "Create", "Cancel")) return;
            DropPending();
            CodeVisualAsset fresh = CreateInstance<CodeVisualAsset>();
            fresh.CinematicId = id;
            fresh.Shots = new[] { NewShot("Shot 1") };
            OpenFilm(Save(fresh, null));
            DestroyImmediate(fresh);
            _report = "New film: " + id;
        }

        private static string Missing()
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>(CodeVisualGlyphAtlas.Path) == null ? "\n- " + CodeVisualGlyphAtlas.Path + " (the characters, shared by every film)" : "";
        }

        private Texture2D MakeAtlasIfMissing()
        {
            Texture2D atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(CodeVisualGlyphAtlas.Path);
            return atlas != null ? atlas : MakeAtlas();
        }

        private Texture2D MakeAtlas()
        {
            if (_font == null) { _report = "ERROR: choose a font in Setup (JetBrainsMono-Bold)."; return null; }
            Texture2D atlas = CodeVisualGlyphAtlas.Build(_font);
            if (atlas == null) _report = "ERROR: Unity could not draw the letters of this font. Try again, or choose another font in Setup.";
            return atlas;
        }

        private static string FilmPath(string id) => DefaultOutput + "/" + CodeVisualFiles.Safe(id) + "/" + CodeVisualFiles.Safe(id) + ".asset";

        private static string FreeId(string id)
        {
            string free = id;
            for (int i = 2; File.Exists(FilmPath(free)) || FindFilm(free) != null; i++) free = id + "_" + i;
            return free;
        }

        private static CodeVisualAsset FindFilm(string id)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:CodeVisualAsset"))
            {
                var film = AssetDatabase.LoadAssetAtPath<CodeVisualAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (film != null && film.CinematicId == id) return film;
            }
            return null;
        }

        private void OpenFilm(CodeVisualAsset film)
        {
            DropPending();
            _film = film;
            _shot = 0;
            _time = 0f;
            _bakeLog = "";
            _renderer?.ForgetPictures();
        }

        private void DropPending()
        {
            if (_pending != null) DestroyImmediate(_pending);
            _pending = null;
            _pendingOld = null;
        }

        // ================================================================== 2. SHOTS
        private void DrawShots()
        {
            CodeVisualAsset film = Shown;
            if (film == null) return;
            Title("2. Shots");

            for (int i = 0; i < film.Shots.Length; i++)
            {
                CodeVisualShot s = film.Shots[i];
                string state = BakeState(s);
                string label = (i + 1) + ". " + s.Name + "   " + s.Duration.ToString("0.0") + " s   " + s.SourceMode + (state != "" ? "\n     " + state : "");
                bool on = GUILayout.Toggle(i == _shot, label, "Button", GUILayout.Height(state != "" ? 36f : 24f));
                if (on && i != _shot) { _shot = i; _time = film.StartOf(i); GUI.FocusControl(null); }
            }
            if (_pending != null) return;

            using (new EditorGUI.DisabledScope(Baking))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("+ Shot")) EditShots("Add shot", list => { list.Add(NewShot("Shot " + (list.Count + 1))); _shot = list.Count - 1; });
                if (GUILayout.Button("Copy")) EditShots("Copy shot", list => { list.Insert(_shot + 1, CopyShot(list[_shot])); _shot++; });
                using (new EditorGUI.DisabledScope(_shot <= 0))
                    if (GUILayout.Button("Up")) EditShots("Move shot", list => { (list[_shot - 1], list[_shot]) = (list[_shot], list[_shot - 1]); _shot--; });
                using (new EditorGUI.DisabledScope(_shot >= film.Shots.Length - 1))
                    if (GUILayout.Button("Down")) EditShots("Move shot", list => { (list[_shot + 1], list[_shot]) = (list[_shot], list[_shot + 1]); _shot++; });
                using (new EditorGUI.DisabledScope(film.Shots.Length < 2))
                    if (GUILayout.Button("Delete")) EditShots("Delete shot", list => { list.RemoveAt(_shot); _shot = Mathf.Clamp(_shot, 0, list.Count - 1); });
            }
        }

        private void EditShots(string name, Action<List<CodeVisualShot>> change) => Later(() => ChangeShots(name, change));

        private void ChangeShots(string name, Action<List<CodeVisualShot>> change)
        {
            if (_film == null) return;
            Undo.RecordObject(_film, name);
            var list = new List<CodeVisualShot>(_film.Shots);
            _shot = Mathf.Clamp(_shot, 0, list.Count - 1);
            change(list);
            _film.Shots = list.ToArray();
            EditorUtility.SetDirty(_film);
            _time = _film.StartOf(_shot);
        }

        private static CodeVisualShot NewShot(string name) => new CodeVisualShot { Id = NewId(), Name = name };
        private static string NewId() => "u_" + Guid.NewGuid().ToString("N").Substring(0, 6);

        private static CodeVisualShot CopyShot(CodeVisualShot source)
        {
            var copy = new CodeVisualShot();
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(source), copy);
            copy.Id = NewId();
            copy.Name = source.Name + " copy";
            // the copy keeps the same baked pictures until you bake it again
            copy.Frames = source.Frames;
            copy.JsShader = source.JsShader;
            return copy;
        }

        // ================================================================== 3. BAKE
        private void DrawBake()
        {
            if (_film == null || _pending != null) return;
            Title("3. Bake");

            using (new EditorGUI.DisabledScope(Baking))
            {
                EditorGUI.BeginChangeCheck();
                _fps = EditorGUILayout.IntPopup("Pictures per second", _fps, FpsNames, FpsValues);
                _detail = EditorGUILayout.IntPopup("Detail kept", _detail, DetailNames, DetailValues);
                _light = EditorGUILayout.Toggle(new GUIContent("Light colours", "Fewer colour steps: about 25% smaller."), _light);
                if (EditorGUI.EndChangeCheck())
                {
                    EditorPrefs.SetInt(Pref + "Fps", _fps);
                    EditorPrefs.SetInt(Pref + "Detail", _detail);
                    EditorPrefs.SetBool(Pref + "Light", _light);
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Bake This Shot", GUILayout.Height(28f))) Later(() => AskBake(false));
                    if (GUILayout.Button("Bake What Is Missing", GUILayout.Height(28f))) Later(() => AskBake(true));
                }
            }

            if (Baking)
            {
                Rect bar = GUILayoutUtility.GetRect(100f, 20f);
                EditorGUI.ProgressBar(bar, _reader != null ? _reader.Progress : 0f, _bakeShot >= 0 ? _bakeFilm.Shots[_bakeShot].Name : "...");
                if (_reader != null && _reader.Note != "") EditorGUILayout.LabelField(_reader.Note, EditorStyles.miniLabel);
                EditorGUILayout.LabelField("Keep this window open. Reading takes about as long as the video.", EditorStyles.wordWrappedMiniLabel);
                if (GUILayout.Button("Stop")) { _toBake.Clear(); _reader?.Cancel(); }
            }
            if (_bakeLog != "") EditorGUILayout.HelpBox(_bakeLog.Trim(), _bakeLog.Contains("ERROR") ? MessageType.Error : MessageType.None);
        }

        private string SourcePath(CodeVisualShot s) => Path.Combine(_sources, s.FileName).Replace("\\", "/");

        // what the baked pictures were made from. Different = bake again.
        private static string KeyOf(CodeVisualShot s)
        {
            switch (s.SourceMode)
            {
                case CodeVisualShot.Source.Video: return "video|" + s.FileName + "|" + s.VideoStart.ToString("0.00") + "|" + s.SafeDuration.ToString("0.00") + "|" + s.MaxPool;
                case CodeVisualShot.Source.Image: return "image|" + s.FileName + "|" + s.MaxPool;
                case CodeVisualShot.Source.JS: return "js|" + Hash128.Compute(s.JsCode ?? "");
                default: return "";
            }
        }

        private static string BakeState(CodeVisualShot s)
        {
            if (s.SourceMode == CodeVisualShot.Source.Code) return "";
            bool done = s.SourceMode == CodeVisualShot.Source.JS ? s.JsShader != null : s.Frames != null;
            return !done ? "NOT BAKED" : s.BakedFrom != KeyOf(s) ? "CHANGED: BAKE AGAIN" : "baked";
        }

        private void AskBake(bool everything)
        {
            _shot = Mathf.Clamp(_shot, 0, _film.Shots.Length - 1);
            _toBake.Clear();
            for (int i = 0; i < _film.Shots.Length; i++)
            {
                string state = BakeState(_film.Shots[i]);
                if (everything ? state != "" && state != "baked" : i == _shot && state != "") _toBake.Add(i);
            }
            if (_toBake.Count == 0)
            {
                _bakeLog = everything ? "Everything is already baked." : "This shot is a Code scene: nothing to bake, it already works.";
                return;
            }

            string list = "";
            foreach (int i in _toBake)
            {
                CodeVisualShot s = _film.Shots[i];
                bool js = s.SourceMode == CodeVisualShot.Source.JS;
                list += "\n- " + Path.GetFileName(OutputPath(_film, s)) + (js ? "  (from your JS code)" : "  (from " + (s.FileName == "" ? "NO FILE NAME" : s.FileName) + ")");
            }
            if (!EditorUtility.DisplayDialog("Bake " + _toBake.Count + " shot(s)?",
                    "This will create or replace in " + Path.GetDirectoryName(AssetDatabase.GetAssetPath(_film)).Replace("\\", "/") + ":\n" + list + "\n\nYour videos are only read, never copied.", "Bake", "Cancel"))
            {
                _toBake.Clear();
                return;
            }
            _bakeLog = "";
            _playing = false;
            _bakeFilm = _film;
            _bakeShot = -1;
        }

        private static string OutputPath(CodeVisualAsset film, CodeVisualShot s)
        {
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(film)).Replace("\\", "/");
            return folder + "/" + CodeVisualFiles.Safe(film.CinematicId) + "_" + CodeVisualFiles.Safe(s.Id) + (s.SourceMode == CodeVisualShot.Source.JS ? ".shader" : ".bytes");
        }

        private static int RowsFor(int columns) => Mathf.Max(12, Mathf.FloorToInt(720f / (1280f / columns * 1.66f)));

        // one small step per Editor update, so Unity never freezes
        private void BakeTick()
        {
            if (_reader != null)
            {
                if (_reader.Running) return;
                CodeVisualVideoReader reader = _reader;
                _reader = null;
                CodeVisualShot shot = _bakeFilm.Shots[_bakeShot];
                if (reader.Error != "") Log(shot, "ERROR: " + reader.Error);
                else SaveFrames(shot, reader.Frames, _fps, reader.Note);
                return;
            }

            if (_toBake.Count == 0)
            {
                EditorUtility.SetDirty(_bakeFilm);
                AssetDatabase.SaveAssets();
                _bakeFilm = null;
                _bakeShot = -1;
                _renderer.Dispose();   // read the new pictures
                return;
            }

            _bakeShot = _toBake[0];
            _toBake.RemoveAt(0);
            CodeVisualShot next = _bakeFilm.Shots[_bakeShot];
            _bakeKey = KeyOf(next);
            try
            {
                if (next.SourceMode == CodeVisualShot.Source.JS) { BakeJs(next); return; }
                if (string.IsNullOrEmpty(next.FileName)) { Log(next, "ERROR: File Name is empty (Source, on the right)."); return; }
                if (next.SourceMode == CodeVisualShot.Source.Image) { BakeImage(next); return; }

                _reader = new CodeVisualVideoReader();
                _reader.Begin(new CodeVisualVideoReader.Request
                {
                    Path = SourcePath(next), Start = next.VideoStart, Length = next.SafeDuration, Fps = _fps,
                    Columns = _detail, Rows = RowsFor(_detail), MaxPool = next.MaxPool, Ffmpeg = _ffmpeg
                });
            }
            catch (Exception e)
            {
                _reader = null;
                Log(next, "ERROR: " + e.Message);
            }
        }

        private void Log(CodeVisualShot shot, string text) => _bakeLog += shot.Name + ": " + text + "\n";

        private void SaveFrames(CodeVisualShot shot, List<byte[]> frames, float fps, string note)
        {
            byte[] file = CodeVisualFrames.Pack(frames, _detail, RowsFor(_detail), fps, _light);
            string path = OutputPath(_bakeFilm, shot);
            File.WriteAllBytes(path, file);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            shot.Frames = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            shot.BakedFrom = _bakeKey;
            EditorUtility.SetDirty(_bakeFilm);

            float kb = file.Length / 1024f, seconds = frames.Count / fps;
            string text = "OK, " + (kb > 1024f ? (kb / 1024f).ToString("0.0") + " MB" : kb.ToString("0") + " KB") + (frames.Count > 1 ? "  (" + (kb / seconds).ToString("0") + " KB per second)" : "") + "\n" + note;
            if (frames.Count > 1 && kb / seconds > 250f) text += "\nHeavy: a busy picture. 12 pictures per second and Light colours make it smaller.";
            Log(shot, text);
        }

        private void BakeImage(CodeVisualShot shot)
        {
            string path = SourcePath(shot);
            if (!File.Exists(path)) { Log(shot, "ERROR: the file is not in the sources folder:\n" + path); return; }
            var picture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            bool ok = picture.LoadImage(File.ReadAllBytes(path));
            if (ok)
            {
                byte[] rgb = null;
                CodeVisualVideoReader.TopDown(picture.GetPixels32(), picture.width, picture.height, ref rgb);
                byte[] grid = CodeVisualFrames.Shrink(rgb, picture.width, picture.height, _detail, RowsFor(_detail), shot.MaxPool);
                SaveFrames(shot, new List<byte[]> { grid }, 1f, "1 picture");
            }
            else Log(shot, "ERROR: Unity only reads .png and .jpg pictures here.");
            DestroyImmediate(picture);
        }

        private void BakeJs(CodeVisualShot shot)
        {
            string text;
            string name = "Hidden/Elemento/CodeVisualJS/" + CodeVisualFiles.Safe(_bakeFilm.CinematicId) + "_" + CodeVisualFiles.Safe(shot.Id);
            try { text = CodeVisualJsTranslator.BuildShader(name, shot.JsCode); }
            catch (FormatException e) { Log(shot, "ERROR: " + e.Message); return; }

            string path = OutputPath(_bakeFilm, shot);
            File.WriteAllText(path, text);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            if (shader == null || ShaderUtil.ShaderHasError(shader)) { Log(shot, "ERROR: the translated code does not compile. Select " + path + " to read the message."); return; }
            shot.JsShader = shader;
            shot.BakedFrom = _bakeKey;
            EditorUtility.SetDirty(_bakeFilm);
            Log(shot, "OK, translated to a shader (almost no weight)");
        }

        // ================================================================== 4. USE
        private void DrawUse()
        {
            if (_film == null || _pending != null) return;
            Title("4. Use in an Archive Note");
            var notes = AssetDatabase.LoadAssetAtPath<NoteLibrary>(NotesPath);
            if (notes == null) { EditorGUILayout.HelpBox("No " + NotesPath, MessageType.Warning); return; }

            _note = EditorGUILayout.IntSlider("Note number", _note, 1, NoteLibrary.NoteCount);
            NoteLibrary.Note note = notes.Get(_note);
            if (note == null) return;
            EditorGUILayout.LabelField("Now: " + note.Title + "  (" + note.Type + (note.Film != null ? ", " + note.Film.name : "") + ")", EditorStyles.wordWrappedMiniLabel);

            using (new EditorGUI.DisabledScope(Baking))
            {
                if (GUILayout.Button("Put This Film in Note " + _note)) Later(PutInNote);
            }
        }

        private void PutInNote()
        {
            var notes = AssetDatabase.LoadAssetAtPath<NoteLibrary>(NotesPath);
            NoteLibrary.Note note = notes != null ? notes.Get(_note) : null;
            if (note == null || _film == null) return;

            string voice = note.Voice != null ? note.Voice.name + " (already in the note, it is used first)" : _film.VoiceOver != null ? _film.VoiceOver.name + " (from the film)" : "none";
            if (!EditorUtility.DisplayDialog("Put the film in note " + _note + "?",
                    "In " + NotesPath + ", note " + _note + " \"" + note.Title + "\":\n- Type: " + note.Type + " -> Video\n- Film: " + (note.Film != null ? note.Film.name : "empty") + " -> " + _film.name
                    + "\n- Voice: " + voice + (note.Video != null ? "\n- the old video clip slot is emptied, so it leaves the build" : "") + "\n\nCtrl+Z works.", "Put It", "Cancel")) return;
            Undo.RecordObject(notes, "Film in note");
            note.Type = NoteLibrary.MediaType.Video;
            note.Film = _film;
            note.Video = null;
            EditorUtility.SetDirty(notes);
            AssetDatabase.SaveAssets();
        }

        // ================================================================== STAGE (picture + timeline)
        private void DrawStage()
        {
            CodeVisualAsset film = Shown;
            Rect area = GUILayoutUtility.GetRect(200f, 4000f, 200f, 4000f);
            float width = Mathf.Min(area.width - 12f, (area.height - 12f) * 16f / 9f), height = width * 9f / 16f;
            var screen = new Rect(area.center.x - width * 0.5f, area.center.y - height * 0.5f, width, height);

            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(area, new Color(0.03f, 0.035f, 0.05f));
                if (film != null && film.Shots.Length > 0 && !Baking)
                {
                    int w = Mathf.Clamp(Mathf.RoundToInt(width * EditorGUIUtility.pixelsPerPoint), 320, 1920), h = w * 9 / 16;
                    if (_picture == null || _picture.width != w || _picture.height != h)
                    {
                        if (_picture != null) { _picture.Release(); DestroyImmediate(_picture); }
                        _picture = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { hideFlags = HideFlags.HideAndDontSave };
                        _picture.Create();
                    }
                    float beat = _pulse ? Mathf.Pow(1f - Mathf.Repeat(_time * film.Bpm / 60f, 1f), 3.2f) : 0f;
                    // Blit changes the active target: put it back or the window draws in the wrong place
                    RenderTexture before = RenderTexture.active;
                    bool drawn = _renderer.Draw(film, _time, beat, true, _picture);
                    RenderTexture.active = before;
                    if (drawn) GUI.DrawTexture(screen, _picture, ScaleMode.StretchToFill, false);
                }
            }

            if (film == null || film.Shots.Length == 0) { GUI.Label(area, "Load an .ascii.json to start", CenterStyle); return; }
            CodeVisualShot shot = film.Shots[Mathf.Clamp(_shot, 0, film.Shots.Length - 1)];
            string state = BakeState(shot);
            if (Baking) GUI.Label(screen, "BAKING...", CenterStyle);
            else if (film.GlyphAtlas == null) GUI.Label(screen, "The picture appears after Create the Film\n(the characters are drawn once, for all films)", CenterStyle);
            else if (state == "NOT BAKED") GUI.Label(screen, "NOT BAKED YET\nPress Bake This Shot", CenterStyle);

            // timeline
            Rect line = GUILayoutUtility.GetRect(100f, 30f, GUILayout.ExpandWidth(true));
            line = new Rect(line.x + 6f, line.y + 2f, line.width - 12f, line.height - 4f);
            float total = Mathf.Max(0.01f, film.Duration);
            float x = line.x;
            for (int i = 0; i < film.Shots.Length; i++)
            {
                float w = film.Shots[i].SafeDuration / total * line.width;
                EditorGUI.DrawRect(new Rect(x, line.y, w - 1f, line.height), i == _shot ? new Color(0.6f, 0.38f, 0.05f) : new Color(0.12f, 0.28f, 0.38f));
                GUI.Label(new Rect(x + 4f, line.y, Mathf.Max(0f, w - 6f), line.height), (i + 1) + ". " + film.Shots[i].Name, EditorStyles.whiteMiniLabel);
                x += w;
            }
            // the sound cues: small yellow marks
            if (film.Cues != null)
                foreach (CodeVisualCue cue in film.Cues)
                    if (cue.Time <= total) EditorGUI.DrawRect(new Rect(line.x + cue.Time / total * line.width - 2f, line.yMax - 9f, 4f, 9f), new Color(1f, 0.85f, 0.2f));

            EditorGUI.DrawRect(new Rect(line.x + _time / total * line.width - 1f, line.y - 2f, 2f, line.height + 4f), Color.white);
            Event e = Event.current;
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && line.Contains(e.mousePosition))
            {
                _time = Mathf.Clamp01((e.mousePosition.x - line.x) / line.width) * total * 0.9999f;
                _shot = Mathf.Max(0, film.ShotAt(_time, out _));
                GUI.FocusControl(null);
                StopSound();
                e.Use();
                Repaint();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(6f);
                if (GUILayout.Button(_playing && !_shotOnly ? "Pause" : "Play Film", GUILayout.Width(90f))) { bool on = _playing && !_shotOnly; _shotOnly = false; _playing = !on; }
                if (GUILayout.Button(_playing && _shotOnly ? "Pause" : "Loop Shot", GUILayout.Width(90f))) { bool on = _playing && _shotOnly; _shotOnly = true; _playing = !on; }
                if (GUILayout.Button("Start", GUILayout.Width(60f))) { _playing = false; _time = 0f; _shot = 0; }
                _pulse = GUILayout.Toggle(_pulse, "Pulse (BPM)", GUILayout.Width(100f));
                _soundOn = GUILayout.Toggle(_soundOn, "Sound", GUILayout.Width(65f));
                GUILayout.FlexibleSpace();
                film.ShotAt(_time, out float local);
                GUILayout.Label(_time.ToString("0.0") + " / " + total.ToString("0.0") + " s     " + shot.ColumnsAt(local).ToString("0") + " columns");
                GUILayout.Space(6f);
            }
            GUILayout.Space(4f);
        }

        // ================================================================== INSPECTOR (same groups as the HTML)
        private void DrawInspector()
        {
            if (_pending != null) { EditorGUILayout.HelpBox("Save the film first (Create or Update, on the left). Then every option shows here.", MessageType.Info); return; }
            if (_film == null) { EditorGUILayout.HelpBox("Choose a Film at the top left, or import one.", MessageType.Info); return; }

            var so = new SerializedObject(_film);
            Title("Film");
            Show(so, "CinematicId", "Bpm", "ReactTo");

            Title("Sound");
            Show(so, "VoiceOver", "Ambience");
            if (_film.Ambience != null) Show(so, "AmbienceVolume", "AmbienceUnderVoice");
            DrawCues(so.FindProperty("Cues"));

            SerializedProperty shots = so.FindProperty("Shots");
            if (shots.arraySize == 0) { so.ApplyModifiedProperties(); return; }
            _shot = Mathf.Clamp(_shot, 0, shots.arraySize - 1);
            SerializedProperty p = shots.GetArrayElementAtIndex(_shot);
            CodeVisualShot shot = _film.Shots[_shot];

            Title("Shot " + (_shot + 1) + ": Timing");
            Show(p, "Name", "Duration", "FadeIn", "FadeOut", "CutToBlackEnd");

            Title("Source");
            Show(p, "SourceMode");
            switch (shot.SourceMode)
            {
                case CodeVisualShot.Source.Code: Show(p, "CodeScene", "Speed"); break;
                case CodeVisualShot.Source.JS: Show(p, "JsCode", "Speed"); break;
                default:
                    Show(p, "FileName");
                    if (GUILayout.Button("Choose the file...")) Later(() => ChooseFile(shot));
                    if (shot.SourceMode == CodeVisualShot.Source.Video) Show(p, "VideoStart", "LoopVideo");
                    Show(p, "MaxPool", "DirectionGlyphs", "EdgeBoost", "Invert");
                    break;
            }

            Title("Resolution, Ramp & Colors");
            Show(p, "DensityRamp");
            if (shot.DensityRamp == CodeVisualShot.Ramp.Custom) Show(p, "CustomRamp");
            Show(p, "ColorMode");
            Rect swatch = GUILayoutUtility.GetRect(100f, 12f);
            for (int i = 0; i < 4; i++)
                EditorGUI.DrawRect(new Rect(swatch.x + swatch.width * i / 4f, swatch.y, swatch.width / 4f, swatch.height), CodeVisualLook.ColorOf(shot, i));
            if (shot.ColorMode == CodeVisualShot.Palette.Custom) Show(p, "CustomColors", "CustomBackground");
            if (!shot.AnimateColumns) Show(p, "Columns");
            Show(p, "AnimateColumns");
            if (shot.AnimateColumns)
            {
                EditorGUILayout.CurveField(p.FindPropertyRelative("ColumnsOverTime"), Color.yellow, new Rect(0f, 40f, 1f, 200f), new GUIContent("Columns Over Time"), GUILayout.Height(50f));
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Rough to Detailed")) p.FindPropertyRelative("ColumnsOverTime").animationCurveValue = AnimationCurve.EaseInOut(0f, 48f, 1f, 240f);
                    if (GUILayout.Button("Detailed to Rough")) p.FindPropertyRelative("ColumnsOverTime").animationCurveValue = AnimationCurve.EaseInOut(0f, 240f, 1f, 48f);
                }
            }
            Show(p, "Saturation", "Contrast", "Brightness", "Gamma", "Bloom", "Scanlines");

            Title("Reactive FX");
            Show(p, "BeatReactivity", "GlitchTear", "WaveDistortion");

            Title("Terminal Text Overlay");
            Show(p, "Text", "TextAnimation", "TextPosition", "TextSize");

            if (so.ApplyModifiedProperties()) Repaint();
        }

        private void DrawCues(SerializedProperty cues)
        {
            EditorGUILayout.LabelField("Sound Cues (play again each time the film starts again)", EditorStyles.miniLabel);
            int remove = -1;
            for (int i = 0; i < cues.arraySize; i++)
            {
                SerializedProperty cue = cues.GetArrayElementAtIndex(i);
                using (new EditorGUILayout.VerticalScope("box"))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.PropertyField(cue.FindPropertyRelative("Sound"), true);
                        if (GUILayout.Button("X", GUILayout.Width(22f))) remove = i;
                    }
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.PropertyField(cue.FindPropertyRelative("Time"), true);
                        if (GUILayout.Button("Playhead", GUILayout.Width(70f))) cue.FindPropertyRelative("Time").floatValue = Mathf.Round(_time * 100f) / 100f;
                    }
                    EditorGUILayout.PropertyField(cue.FindPropertyRelative("Volume"), true);
                    if (cue.FindPropertyRelative("Time").floatValue > _film.Duration)
                        EditorGUILayout.HelpBox("This is after the end of the film: it never plays.", MessageType.Warning);
                }
            }
            if (remove >= 0) cues.DeleteArrayElementAtIndex(remove);

            if (GUILayout.Button("+ Sound at the Playhead (" + _time.ToString("0.00") + " s)"))
            {
                cues.arraySize++;
                SerializedProperty fresh = cues.GetArrayElementAtIndex(cues.arraySize - 1);
                fresh.FindPropertyRelative("Sound").objectReferenceValue = null;
                fresh.FindPropertyRelative("Time").floatValue = Mathf.Round(_time * 100f) / 100f;
                fresh.FindPropertyRelative("Volume").floatValue = 1f;
            }
        }

        private void ChooseFile(CodeVisualShot shot)
        {
            string picked = EditorUtility.OpenFilePanel("File in the sources folder", _sources, shot.SourceMode == CodeVisualShot.Source.Video ? "mp4,webm,mov" : "png,jpg,jpeg");
            if (string.IsNullOrEmpty(picked) || _film == null) return;
            picked = picked.Replace("\\", "/");
            string root = _sources.Replace("\\", "/").TrimEnd('/') + "/";
            if (!picked.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog("Not in the sources folder", "Put this file in:\n" + _sources + "\n\nor change the Sources folder (Setup, top right).", "OK");
                return;
            }
            Undo.RecordObject(_film, "Choose file");
            shot.FileName = picked.Substring(root.Length);
            EditorUtility.SetDirty(_film);
        }

        private static void Show(SerializedObject so, params string[] names)
        {
            foreach (string name in names) EditorGUILayout.PropertyField(so.FindProperty(name), true);
        }

        private static void Show(SerializedProperty parent, params string[] names)
        {
            foreach (string name in names) EditorGUILayout.PropertyField(parent.FindPropertyRelative(name), true);
        }

        private static void Title(string text)
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
        }

        private static GUIStyle _center;
        private static GUIStyle CenterStyle => _center ?? (_center = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 15, normal = { textColor = Color.white } });

        private static string Shorten(string text, int lines)
        {
            string[] all = text.TrimEnd().Split('\n');
            if (all.Length <= lines) return text.TrimEnd() + "\n";
            return string.Join("\n", all, 0, lines) + "\n... and " + (all.Length - lines) + " more\n";
        }
    }
}
#endif
