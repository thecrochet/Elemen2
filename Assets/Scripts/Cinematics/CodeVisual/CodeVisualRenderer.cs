using System;
using UnityEngine;

namespace Elemento.Cinematics
{
    // Draws one moment of a CodeVisualAsset into a RenderTexture. No component: the player AND the Unity window use it,
    // so what you see in the window is exactly what the game shows.
    public class CodeVisualRenderer : IDisposable
    {
        public const int CellsWidth = 320, CellsHeight = 180;
        private const int TextColumns = 80, TextRows = 8;

        private static readonly int FrameId = Shader.PropertyToID("_CvFrame");
        private static readonly int FrameSizeId = Shader.PropertyToID("_CvFrameSize");
        private static readonly int CellsId = Shader.PropertyToID("_CvCells");
        private static readonly int AtlasId = Shader.PropertyToID("_CvAtlas");
        private static readonly int TextId = Shader.PropertyToID("_CvText");
        private static readonly int SourceId = Shader.PropertyToID("_CvSource");
        private static readonly int SceneId = Shader.PropertyToID("_CvScene");
        private static readonly int GridId = Shader.PropertyToID("_CvGrid");
        private static readonly int TimeId = Shader.PropertyToID("_CvTime");
        private static readonly int LookId = Shader.PropertyToID("_CvLook");
        private static readonly int Look2Id = Shader.PropertyToID("_CvLook2");
        private static readonly int FxId = Shader.PropertyToID("_CvFx");
        private static readonly int Fx2Id = Shader.PropertyToID("_CvFx2");
        private static readonly int OutId = Shader.PropertyToID("_CvOut");
        private static readonly int StopsId = Shader.PropertyToID("_CvStops");
        private static readonly int BackId = Shader.PropertyToID("_CvBack");
        private static readonly int RampId = Shader.PropertyToID("_CvRamp");
        private static readonly int ExtraId = Shader.PropertyToID("_CvExtraChars");
        private static readonly int BinaryId = Shader.PropertyToID("_CvBinary");
        private static readonly int TextBoxId = Shader.PropertyToID("_CvTextBox");
        private static readonly int TextCellId = Shader.PropertyToID("_CvTextCell");
        private static readonly int TextInfoId = Shader.PropertyToID("_CvTextInfo");

        // extra light when the pulse is high. 0 = exactly like the HTML. The player uses it for the voice.
        public float PulseLight = 0f;

        // 0 = the film decides its number of columns. Above 0 = this number, now (a script that plays with the detail).
        public float LiveColumns = 0f;

        private Material _material;
        private Shader _materialShader;
        private RenderTexture _cells;
        private Texture2D _frameTexture;
        private Texture2D _textTexture;
        private byte[] _rgba;
        private readonly byte[] _textCells = new byte[TextColumns * TextRows];
        private readonly byte[] _textShown = new byte[TextColumns * TextRows];
        private readonly float[] _ramp = new float[80];
        private readonly Vector4[] _stops = new Vector4[4];

        private TextAsset _framesAsset;
        private CodeVisualFrames _frames;
        private int _frameShown = -1;

        private string _textSource;
        private int _textLines, _textLetters, _textWidest;
        private int _lettersShown = -1;
        private int _cursorColumn, _cursorLine;

        // draws the film at this time. pulse = 0 (calm) to 1 (on the beat, or a loud voice)
        // flashes = the Flashes option of the menu: off = a quarter of the pulse and no glitch
        public bool Draw(CodeVisualAsset film, float time, float pulse, bool flashes, RenderTexture target)
        {
            if (film == null || target == null) return false;
            int index = film.ShotAt(time, out float local);
            return index >= 0 && DrawShot(film, index, local, pulse, flashes, target);
        }

        public bool DrawShot(CodeVisualAsset film, int index, float local, float pulse, bool flashes, RenderTexture target)
        {
            CodeVisualShot shot = film.Shots[index];
            Shader shader = shot.SourceMode == CodeVisualShot.Source.JS ? shot.JsShader : film.DrawShader;
            if (shader == null || film.GlyphAtlas == null) return false;

            Prepare(shader);
            bool picture = LoadPicture(shot, local);

            // the same grid as the HTML, in a 1280 x 720 screen
            float columns = LiveColumns > 0f ? Mathf.Clamp(Mathf.Round(LiveColumns), 40f, 240f) : shot.ColumnsAt(local);
            float cellW = 1280f / columns, cellH = cellW * 1.66f;
            float rows = Mathf.Max(12f, Mathf.Floor(720f / cellH));

            float duration = shot.SafeDuration;
            float fade = 1f;
            if (shot.FadeIn > 0f && local < shot.FadeIn) fade *= Mathf.Clamp01(local / shot.FadeIn);
            if (shot.FadeOut > 0f && local > duration - shot.FadeOut) fade *= Mathf.Clamp01((duration - local) / shot.FadeOut);
            float black = shot.CutToBlackEnd ? Mathf.Clamp01((local - (duration - 0.9f)) / 0.9f) : 0f;
            float beat = Mathf.Clamp01(pulse) * shot.BeatReactivity * (flashes ? 1f : 0.25f);

            string ramp = CodeVisualLook.RampOf(shot);
            int count = Mathf.Min(ramp.Length, _ramp.Length);
            for (int i = 0; i < count; i++) _ramp[i] = CodeVisualLook.GlyphIndex(ramp[i]);
            for (int i = 0; i < 4; i++) _stops[i] = CodeVisualLook.ColorOf(shot, i);

            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear && target.sRGB;

            _material.SetTexture(FrameId, _frameTexture != null ? (Texture)_frameTexture : Texture2D.blackTexture);
            _material.SetVector(FrameSizeId, picture ? new Vector4(_frames.Columns, _frames.Rows, 1f, PulseLight) : new Vector4(1f, 1f, 0f, PulseLight));
            _material.SetTexture(AtlasId, film.GlyphAtlas);
            _material.SetFloat(SourceId, (float)shot.SourceMode);
            _material.SetFloat(SceneId, (float)shot.CodeScene);
            _material.SetVector(GridId, new Vector4(columns, rows, cellW, cellH));
            _material.SetVector(TimeId, new Vector4(local * shot.Speed, local, beat, fade));
            _material.SetVector(LookId, new Vector4(shot.Brightness, shot.Contrast, shot.Gamma, shot.Saturation));
            _material.SetVector(Look2Id, new Vector4(shot.Bloom, shot.Scanlines, shot.EdgeBoost, shot.Invert ? 1f : 0f));
            _material.SetVector(FxId, new Vector4(flashes ? shot.GlitchTear : 0f, shot.WaveDistortion, shot.MaxPool ? 1f : 0f, shot.DirectionGlyphs ? 1f : 0f));
            _material.SetVector(Fx2Id, new Vector4(shot.ColorMode == CodeVisualShot.Palette.TrueSourceRGB ? 1f : 0f, count,
                                                   shot.DensityRamp == CodeVisualShot.Ramp.Glitch && flashes ? 1f : 0f, black));
            _material.SetVector(OutId, new Vector4(target.width, linear ? 1f : 0f, 0f, 0f));
            _material.SetVectorArray(StopsId, _stops);
            _material.SetVector(BackId, CodeVisualLook.ColorOf(shot, 4));
            _material.SetFloatArray(RampId, _ramp);
            _material.SetVector(ExtraId, new Vector4('|' - 32, '-' - 32, '/' - 32, '\\' - 32));
            _material.SetVector(BinaryId, new Vector4('0' - 32, '1' - 32, 0f, 0f));
            PrepareText(shot, local, fade);

            Graphics.Blit(null, _cells, _material, 0);
            _material.SetTexture(CellsId, _cells);
            Graphics.Blit(null, target, _material, 1);
            return true;
        }

        private void Prepare(Shader shader)
        {
            if (_material == null || _materialShader != shader)
            {
                Kill(_material);
                _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                _materialShader = shader;
            }
            if (_cells == null)
            {
                _cells = new RenderTexture(CellsWidth, CellsHeight, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                {
                    name = "CodeVisualCells", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
                };
            }
            if (!_cells.IsCreated()) _cells.Create();
            if (_textTexture == null)
            {
                _textTexture = NewTexture(TextColumns, TextRows, TextureFormat.R8);
                _textTexture.LoadRawTextureData(_textShown);
                _textTexture.Apply(false);
            }
        }

        // ------------------------------------------------------------------
        // the baked picture of this moment
        // ------------------------------------------------------------------
        private bool LoadPicture(CodeVisualShot shot, float local)
        {
            if (!shot.NeedsFrames || shot.Frames == null) return false;

            if (_framesAsset != shot.Frames)
            {
                _framesAsset = shot.Frames;
                _frames = CodeVisualFrames.Open(shot.Frames.bytes);
                _frameShown = -1;

                if (_frames != null && (_frameTexture == null || _frameTexture.width != _frames.Columns || _frameTexture.height != _frames.Rows))
                {
                    Kill(_frameTexture);
                    _frameTexture = NewTexture(_frames.Columns, _frames.Rows, TextureFormat.RGBA32);
                    _rgba = new byte[_frames.Columns * _frames.Rows * 4];
                }
            }
            if (_frames == null) return false;

            int frame = Mathf.FloorToInt(local * _frames.Fps + 0.001f);
            frame = shot.LoopVideo ? frame % _frames.Count : Mathf.Min(frame, _frames.Count - 1);

            if (frame != _frameShown)
            {
                _frames.Read(frame, _rgba);
                _frameTexture.LoadRawTextureData(_rgba);
                _frameTexture.Apply(false);
                _frameShown = frame;
            }
            return true;
        }

        // the window calls this after a new bake
        public void ForgetPictures()
        {
            _framesAsset = null;
            _frames = null;
            _frameShown = -1;
        }

        // ------------------------------------------------------------------
        // the text box
        // ------------------------------------------------------------------
        private void PrepareText(CodeVisualShot shot, float local, float fade)
        {
            if (string.IsNullOrWhiteSpace(shot.Text) || fade <= 0.05f)
            {
                _material.SetVector(TextBoxId, Vector4.zero);
                return;
            }

            if (_textSource != shot.Text) LayoutText(shot.Text);

            float progress = Mathf.Clamp01(local / Mathf.Max(0.6f, shot.SafeDuration * 0.45f));
            bool typing = shot.TextAnimation == CodeVisualShot.TextMotion.Typewriter;
            bool decode = shot.TextAnimation == CodeVisualShot.TextMotion.Decode;
            int letters = typing || decode ? Mathf.FloorToInt(_textLetters * progress) : _textLetters;
            int step = decode && letters < _textLetters ? 1000 + Mathf.FloorToInt(local * 20f) * 1000 + letters : letters;
            if (step != _lettersShown)
            {
                ShowLetters(letters, decode, step);
                _lettersShown = step;
            }

            float alpha = shot.TextAnimation == CodeVisualShot.TextMotion.FadeIn ? fade * progress : fade;
            float size = Mathf.Clamp(shot.TextSize, 0.5f, 2f);
            // long lines shrink so they always fit in the box
            float letterW = Mathf.Min(14.4f * size, 1040f / Mathf.Max(1, _textWidest));
            float letterH = letterW * 1.66f;
            float lineH = letterH * 1.45f;
            float height = 22f + lineH * _textLines;
            float top = shot.TextPosition == CodeVisualShot.TextPlace.TopBar ? 28f
                      : shot.TextPosition == CodeVisualShot.TextPlace.Center ? (720f - height) * 0.5f
                      : 720f - 28f - height;

            bool cursor = typing && (letters < _textLetters || Mathf.Repeat(local, 1f) < 0.5f);
            _material.SetTexture(TextId, _textTexture);
            _material.SetVector(TextBoxId, new Vector4(102.4f, top, 1075.2f, height));
            _material.SetVector(TextCellId, new Vector4(letterW, lineH, _textWidest, alpha));
            _material.SetVector(TextInfoId, new Vector4(_cursorColumn, _cursorLine, cursor ? 1f : 0f, letterH));
        }

        // puts every letter in the 80 x 8 table: centred, long lines cut between words
        private void LayoutText(string text)
        {
            _textSource = text;
            _lettersShown = -1;
            Array.Clear(_textCells, 0, _textCells.Length);
            _textLines = 0;
            _textWidest = 0;
            _textLetters = 0;

            string[] lines = text.Replace("\r", "").TrimEnd('\n').Split('\n');
            const int room = 72;
            for (int pass = 0; pass < 2; pass++)
            {
                int line = 0;
                foreach (string whole in lines)
                {
                    string rest = whole.TrimEnd();
                    do
                    {
                        int cut = rest.Length;
                        if (cut > room)
                        {
                            cut = rest.LastIndexOf(' ', room);
                            if (cut < 1) cut = room;
                        }
                        if (line < TextRows)
                        {
                            if (pass == 0) _textWidest = Mathf.Max(_textWidest, cut);
                            else
                            {
                                int start = (_textWidest - cut) / 2;
                                for (int i = 0; i < cut; i++)
                                    _textCells[line * TextColumns + start + i] = (byte)(CodeVisualLook.GlyphIndex(rest[i]) + 1);
                                _textLetters += cut;
                            }
                            line++;
                        }
                        rest = rest.Substring(cut).TrimStart();
                    }
                    while (rest.Length > 0);
                }
                _textLines = line;
            }
        }

        private void ShowLetters(int letters, bool decode, int seed)
        {
            int seen = 0;
            _cursorColumn = -1;
            _cursorLine = 0;
            for (int i = 0; i < _textCells.Length; i++)
            {
                byte cell = _textCells[i];
                if (cell == 0) { _textShown[i] = 0; continue; }
                seen++;
                if (seen <= letters)
                {
                    _textShown[i] = cell;
                    _cursorColumn = i % TextColumns + 1;
                    _cursorLine = i / TextColumns;
                }
                else
                {
                    if (_cursorColumn < 0) { _cursorColumn = i % TextColumns; _cursorLine = i / TextColumns; }
                    // decode: the letters to come are random signs
                    _textShown[i] = decode && cell != 1 ? (byte)(4 + (i * 31 + seed * 17) % 60) : (byte)0;
                }
            }
            _textTexture.LoadRawTextureData(_textShown);
            _textTexture.Apply(false);
        }

        // ------------------------------------------------------------------
        private static Texture2D NewTexture(int width, int height, TextureFormat format)
        {
            return new Texture2D(width, height, format, false, true)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
            };
        }

        private static void Kill(UnityEngine.Object thing)
        {
            if (thing == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(thing);
            else UnityEngine.Object.DestroyImmediate(thing);
        }

        public void Dispose()
        {
            if (_cells != null) _cells.Release();
            Kill(_cells);
            Kill(_material);
            Kill(_frameTexture);
            Kill(_textTexture);
            _cells = null; _material = null; _materialShader = null; _frameTexture = null; _textTexture = null;
            _textSource = null;
            _lettersShown = -1;
            ForgetPictures();
        }
    }
}
