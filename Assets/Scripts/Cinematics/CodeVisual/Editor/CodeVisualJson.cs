#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Elemento.Cinematics
{
    // Reads the .ascii.json of the HTML Code-Visual Studio and fills a CodeVisualAsset.
    // Options Unity does not know are listed in the report, never ignored in silence.
    public static class CodeVisualJson
    {
        private static readonly string[] SceneIds = { "lab_blast_ascii", "spark_ignition", "energy_seed", "crimson_eye", "jellyfish", "spiderlings", "void_rings", "thermal_wave", "human_silhouette" };
        private static readonly string[] RampIds = { "classic", "detailed", "binary", "blocks", "glitch", "custom" };
        private static readonly string[] PaletteIds = { "source_rgb", "elemento_all", "gold", "void", "fire", "earth", "air", "water", "aether", "crimson", "custom4" };

        // fields that do nothing in the HTML either, or that Unity does not need
        private static readonly HashSet<string> Skipped = new HashSet<string> { "refCols", "refRows", "refGridHex", "refVideoMuted", "refAnimMode" };

        // 'film' is filled with the content of the file. 'old' (can be null) = the film already in the project:
        // the HTML wins for everything it exports, the Unity-only choices of 'old' are kept.
        public static string Read(string json, CodeVisualAsset film, CodeVisualAsset old, out bool ok)
        {
            ok = false;
            var report = new StringBuilder();
            Dictionary<string, object> root;
            try { root = new Parser(json).ParseRoot(); }
            catch (FormatException e) { return "ERROR: this is not a valid .ascii.json file.\n" + e.Message; }

            if (!(Get(root, "shots") is List<object> list))
            {
                // one single shot pasted alone is fine too
                if (!root.ContainsKey("sourceMode")) return "ERROR: no \"shots\" found. Use the green Export button of the Code-Visual Studio.";
                list = new List<object> { root };
            }

            film.CinematicId = Text(root, "cinematicId", old != null ? old.CinematicId : "CINE_IMPORTED");
            film.Bpm = Mathf.Clamp(Number(root, "referenceBpm", 104f), 40f, 220f);
            film.SkipMode = Text(root, "skipMode", "AnyKey") == "None" ? CodeVisualAsset.SkipKind.None
                          : Text(root, "skipMode", "AnyKey") == "HoldToSkip" ? CodeVisualAsset.SkipKind.HoldToSkip : CodeVisualAsset.SkipKind.AnyKey;
            if (old != null)
            {
                film.VoiceOver = old.VoiceOver;
                film.ReactTo = old.ReactTo;
                film.Ambience = old.Ambience;
                film.AmbienceVolume = old.AmbienceVolume;
                film.AmbienceUnderVoice = old.AmbienceUnderVoice;
                film.Cues = old.Cues;
            }

            report.AppendLine("Film: " + film.CinematicId + "   BPM " + film.Bpm.ToString("0.#", CultureInfo.InvariantCulture) + "   " + list.Count + " shot(s)");
            string voFile = Text(root, "voFile", "");
            if (voFile != "") report.AppendLine("Voice in the HTML: " + voFile + ". Put this sound in Unity, then in the Voice Over slot.");

            var shots = new List<CodeVisualShot>();
            var unknown = new SortedSet<string>();
            foreach (object item in list)
            {
                if (!(item is Dictionary<string, object> data)) continue;
                CodeVisualShot before = FindOld(old, data);
                CodeVisualShot shot = ReadShot(data, before, report, unknown, shots.Count + 1);
                shots.Add(shot);
            }
            if (shots.Count == 0) return "ERROR: the film has no shot.";
            film.Shots = shots.ToArray();

            if (unknown.Count > 0)
                report.AppendLine("\nNEW OPTIONS of the HTML that Unity does not draw yet: " + string.Join(", ", unknown) + "\n(everything else was imported)");
            ok = true;
            return report.ToString();
        }

        private static CodeVisualShot FindOld(CodeVisualAsset old, Dictionary<string, object> data)
        {
            if (old == null || old.Shots == null) return null;
            string id = Text(data, "id", ""), name = Text(data, "name", "");
            foreach (CodeVisualShot s in old.Shots) if (id != "" && s.Id == id) return s;
            foreach (CodeVisualShot s in old.Shots) if (name != "" && s.Name == name) return s;
            return null;
        }

        private static CodeVisualShot ReadShot(Dictionary<string, object> d, CodeVisualShot old, StringBuilder report, SortedSet<string> unknown, int number)
        {
            var s = new CodeVisualShot();
            var used = new HashSet<string>();
            float F(string key, float value) { used.Add(key); return Number(d, key, value); }
            bool B(string key, bool value) { used.Add(key); return Get(d, key) is bool b ? b : value; }
            string T(string key, string value) { used.Add(key); return Text(d, key, value); }

            s.Id = T("id", old != null ? old.Id : "u_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            s.Name = T("name", "Shot " + number);
            s.Duration = Mathf.Max(0.2f, F("duration", 6f));
            s.FadeIn = Mathf.Max(0f, F("fadeIn", 0.4f));
            s.FadeOut = Mathf.Max(0f, F("fadeOut", 0.4f));
            s.CutToBlackEnd = B("cutToBlackEnd", false);

            string scene = T("sceneId", "lab_blast_ascii");
            s.JsCode = T("customCode", "");
            switch (T("sourceMode", "procedural"))
            {
                case "video": s.SourceMode = CodeVisualShot.Source.Video; break;
                case "image": s.SourceMode = CodeVisualShot.Source.Image; break;
                case "custom": s.SourceMode = CodeVisualShot.Source.JS; break;
                default: s.SourceMode = CodeVisualShot.Source.Code; break;
            }
            int sceneIndex = Array.IndexOf(SceneIds, scene);
            if (sceneIndex >= 0) s.CodeScene = (CodeVisualShot.Scene)sceneIndex;
            else if (s.SourceMode == CodeVisualShot.Source.Code)
            {
                // a scene Gemini added after this importer was written: its code can still be translated
                s.SourceMode = CodeVisualShot.Source.JS;
                // every shot of the HTML carries the example code: that is not the code of the new scene
                bool example = s.JsCode == "" || s.JsCode.Contains("0.45 + 0.12 * beat");
                report.AppendLine("  ! Shot " + number + ": the scene '" + scene + "' is new" + (example
                    ? " and the file does not hold its code, so Unity cannot draw it. Ask Gemini to export it in \"customCode\"."
                    : ". Unity will use the code in \"customCode\": check the picture."));
                if (example) s.JsCode = "";
            }

            string video = T("refVideoName", ""), image = T("refImageName", "");
            s.FileName = s.SourceMode == CodeVisualShot.Source.Image ? image : video;
            s.LoopVideo = B("refVideoLoop", true);
            s.MaxPool = B("wireframeMaxPool", true);
            s.DirectionGlyphs = B("directionalGlyphs", false);
            s.EdgeBoost = Mathf.Clamp(F("edgeBoost", 0.35f), 0f, 2f);
            s.Invert = B("refInvert", false);
            s.Speed = Mathf.Clamp(F("speed", 1f), 0f, 4f);

            // ramp
            string ramp = T("rampId", "classic");
            s.CustomRamp = T("customRamp", s.CustomRamp);
            string rampChars = T("rampChars", "");
            int rampIndex = Array.IndexOf(RampIds, ramp);
            if (rampIndex >= 0) s.DensityRamp = (CodeVisualShot.Ramp)rampIndex;
            else
            {
                s.DensityRamp = CodeVisualShot.Ramp.Custom;
                if (rampChars != "") s.CustomRamp = rampChars;
                else report.AppendLine("  ! Shot " + number + ": unknown ramp '" + ramp + "', the custom ramp is used.");
            }

            // colours
            string palette = T("paletteId", "elemento_all");
            ReadColors(d, "customStops", s.CustomColors); used.Add("customStops");
            s.CustomBackground = Hex(T("customBg", "#030408"), s.CustomBackground);
            used.Add("paletteStops"); used.Add("paletteBg");
            int paletteIndex = Array.IndexOf(PaletteIds, palette);
            if (paletteIndex >= 0) s.ColorMode = (CodeVisualShot.Palette)paletteIndex;
            else
            {
                s.ColorMode = CodeVisualShot.Palette.Custom;
                if (ReadColors(d, "paletteStops", s.CustomColors)) s.CustomBackground = Hex(Text(d, "paletteBg", "#030408"), s.CustomBackground);
                else report.AppendLine("  ! Shot " + number + ": the colour mode '" + palette + "' is new and the file does not hold its colours. Custom colours are used: check them.");
            }

            s.Columns = Mathf.Clamp(Mathf.RoundToInt(F("cols", 160f)), 40, 240);
            s.Saturation = Mathf.Clamp(F("saturation", 1.25f), 0.2f, 2.5f);
            s.Contrast = Mathf.Clamp(F("contrast", 1.2f), 0.4f, 2.5f);
            s.Brightness = Mathf.Clamp(F("brightness", 0f), -1f, 1f);
            s.Gamma = Mathf.Clamp(F("gamma", 1f), 0.2f, 3f);
            s.Bloom = Mathf.Clamp(F("bloom", 0.45f), 0f, 1.2f);
            s.Scanlines = Mathf.Clamp01(F("scanlines", 0.2f));
            s.BeatReactivity = Mathf.Clamp(F("beatReact", 0.75f), 0f, 1.5f);
            s.GlitchTear = Mathf.Clamp01(F("glitch", 0.06f));
            s.WaveDistortion = Mathf.Clamp01(F("wave", 0f));

            s.Text = T("textOverlay", "");
            s.TextSize = Mathf.Clamp(F("textSize", 1f), 0.5f, 2f);
            string place = T("textPos", "bottom").ToLowerInvariant(), motion = T("textAnim", "typewriter").ToLowerInvariant();
            s.TextPosition = place.Contains("top") ? CodeVisualShot.TextPlace.TopBar
                           : place.Contains("cent") || place.Contains("mid") ? CodeVisualShot.TextPlace.Center : CodeVisualShot.TextPlace.BottomBar;
            s.TextAnimation = motion.Contains("type") ? CodeVisualShot.TextMotion.Typewriter
                            : motion.Contains("fade") ? CodeVisualShot.TextMotion.FadeIn
                            : motion.Contains("decode") || motion.Contains("glitch") || motion.Contains("scramble") ? CodeVisualShot.TextMotion.Decode
                            : CodeVisualShot.TextMotion.Instant;

            // detail that changes during the shot: [{ "t": 0, "v": 48 }, { "t": 1, "v": 240 }], t = 0 to 1
            used.Add("colsKeys");
            if (Get(d, "colsKeys") is List<object> keys && keys.Count > 0)
            {
                var curve = new AnimationCurve();
                foreach (object k in keys)
                    if (k is Dictionary<string, object> key) curve.AddKey(Number(key, "t", 0f), Number(key, "v", 160f));
                s.ColumnsOverTime = curve;
                s.AnimateColumns = curve.length > 1;
            }
            else if (old != null)
            {
                s.AnimateColumns = old.AnimateColumns;
                s.ColumnsOverTime = old.ColumnsOverTime;
            }

            if (old != null)
            {
                s.VideoStart = old.VideoStart;
                s.Frames = old.Frames;
                s.BakedFrom = old.BakedFrom;
                if (old.JsCode == s.JsCode) s.JsShader = old.JsShader;
            }

            foreach (string key in d.Keys)
                if (!used.Contains(key) && !Skipped.Contains(key)) unknown.Add(key);

            string source = s.SourceMode == CodeVisualShot.Source.Code ? s.CodeScene.ToString() : s.NeedsFrames ? (s.FileName == "" ? "NO FILE NAME" : s.FileName) : "your JS code";
            report.AppendLine("  " + number + ". " + s.Name + "   " + s.Duration.ToString("0.0", CultureInfo.InvariantCulture) + " s   " + s.SourceMode + ": " + source
                              + "   " + s.ColorMode + "   " + s.Columns + " columns");
            return s;
        }

        // what a new import changes in the film that is already in the project
        public static string Compare(CodeVisualAsset old, CodeVisualAsset now)
        {
            var text = new StringBuilder();
            if (old == null) return "";
            foreach (CodeVisualShot shot in now.Shots)
            {
                CodeVisualShot before = Array.Find(old.Shots, x => x.Id == shot.Id) ?? Array.Find(old.Shots, x => x.Name == shot.Name);
                if (before == null) { text.AppendLine("+ new shot: " + shot.Name); continue; }
                foreach (System.Reflection.FieldInfo field in typeof(CodeVisualShot).GetFields())
                {
                    if (!(field.FieldType.IsPrimitive || field.FieldType.IsEnum || field.FieldType == typeof(string))) continue;
                    object a = field.GetValue(before), b = field.GetValue(shot);
                    if (Equals(a, b) || (a is float x && b is float y && Mathf.Abs(x - y) < 0.0005f)) continue;
                    bool longText = field.Name == "JsCode" || field.Name == "Text";
                    text.AppendLine("~ " + shot.Name + "   " + field.Name + (longText ? " changed" : ": " + a + " -> " + b));
                }
                for (int i = 0; i < 4; i++)
                    if (CodeVisualLook.ColorOf(before, i) != CodeVisualLook.ColorOf(shot, i)) { text.AppendLine("~ " + shot.Name + "   colours"); break; }
            }
            foreach (CodeVisualShot before in old.Shots)
                if (Array.Find(now.Shots, x => x.Id == before.Id || x.Name == before.Name) == null) text.AppendLine("- removed shot: " + before.Name);
            return text.Length == 0 ? "No difference.\n" : text.ToString();
        }

        // ------------------------------------------------------------------
        private static bool ReadColors(Dictionary<string, object> d, string key, Color[] into)
        {
            if (!(Get(d, key) is List<object> list) || list.Count < 4) return false;
            for (int i = 0; i < 4; i++) into[i] = Hex(list[i] as string, into[i]);
            return true;
        }

        private static Color Hex(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            hex = hex.TrimStart('#');
            if (hex.Length == 3) hex = "" + hex[0] + hex[0] + hex[1] + hex[1] + hex[2] + hex[2];
            if (hex.Length < 6 || !uint.TryParse(hex.Substring(0, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint n)) return fallback;
            return new Color32((byte)(n >> 16), (byte)(n >> 8), (byte)n, 255);
        }

        private static object Get(Dictionary<string, object> d, string key) => d.TryGetValue(key, out object v) ? v : null;
        private static string Text(Dictionary<string, object> d, string key, string value) => Get(d, key) is string s ? s : value;
        private static float Number(Dictionary<string, object> d, string key, float value) => Get(d, key) is double n ? (float)n : value;

        // a small JSON reader (JsonUtility cannot say which fields are missing or new)
        private class Parser
        {
            private readonly string _s;
            private int _i;
            public Parser(string s) { _s = s ?? ""; }

            public Dictionary<string, object> ParseRoot()
            {
                if (_s.Length > 0 && _s[0] == '\uFEFF') _i = 1;
                object value = Value();
                return value as Dictionary<string, object> ?? throw new FormatException("The file must start with {");
            }

            private void Space() { while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++; }
            private char Peek() { Space(); return _i < _s.Length ? _s[_i] : throw new FormatException("The file ends too early (copied only a part?)."); }
            private void Expect(char c) { if (Peek() != c) throw new FormatException("Expected '" + c + "' at character " + _i + "."); _i++; }

            private object Value()
            {
                char c = Peek();
                if (c == '{')
                {
                    var map = new Dictionary<string, object>();
                    _i++;
                    if (Peek() == '}') { _i++; return map; }
                    while (true)
                    {
                        Space();
                        string key = String();
                        Expect(':');
                        map[key] = Value();
                        if (Peek() == ',') { _i++; continue; }
                        Expect('}');
                        return map;
                    }
                }
                if (c == '[')
                {
                    var list = new List<object>();
                    _i++;
                    if (Peek() == ']') { _i++; return list; }
                    while (true)
                    {
                        list.Add(Value());
                        if (Peek() == ',') { _i++; continue; }
                        Expect(']');
                        return list;
                    }
                }
                if (c == '"') return String();
                if (Word("true")) return true;
                if (Word("false")) return false;
                if (Word("null")) return null;

                int start = _i;
                while (_i < _s.Length && "+-0123456789.eE".IndexOf(_s[_i]) >= 0) _i++;
                if (_i > start && double.TryParse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double n)) return n;
                throw new FormatException("Unexpected '" + c + "' at character " + start + ".");
            }

            private bool Word(string word)
            {
                if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0) return false;
                _i += word.Length;
                return true;
            }

            private string String()
            {
                Expect('"');
                var text = new StringBuilder();
                while (_i < _s.Length)
                {
                    char c = _s[_i++];
                    if (c == '"') return text.ToString();
                    if (c != '\\') { text.Append(c); continue; }
                    if (_i >= _s.Length) break;
                    c = _s[_i++];
                    switch (c)
                    {
                        case 'n': text.Append('\n'); break;
                        case 't': text.Append('\t'); break;
                        case 'r': text.Append('\r'); break;
                        case 'b': text.Append('\b'); break;
                        case 'f': text.Append('\f'); break;
                        case 'u':
                            if (_i + 4 > _s.Length || !ushort.TryParse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort code))
                                throw new FormatException("Bad letter code at character " + _i + ".");
                            text.Append((char)code);
                            _i += 4;
                            break;
                        default: text.Append(c); break;
                    }
                }
                throw new FormatException("A text is not closed.");
            }
        }
    }
}
#endif
