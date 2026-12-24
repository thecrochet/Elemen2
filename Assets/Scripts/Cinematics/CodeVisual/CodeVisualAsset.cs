using System;
using UnityEngine;

namespace Elemento.Cinematics
{
    // A film made of characters: the Unity version of one .ascii.json from the HTML Code-Visual Studio.
    // It works like a MusicTrackAsset: made in the HTML, imported by a window, played by a component.
    //
    // CREATE / EDIT: Elemento > Cinematics > Code-Visual Studio
    // PLAY:          the CodeVisualPlayer component, or a note of the NoteLibrary (Film slot), or CutsceneVideo (Film slot)
    //
    // There is no video inside. A video shot keeps small colour grids (Frames), a code shot keeps only numbers.
    public class CodeVisualAsset : ScriptableObject
    {
        public enum SkipKind { AnyKey, HoldToSkip, None }
        public enum ReactSource { Auto, Music, Voice, FilmBpm, Nothing }

        [Header("Film (from the HTML)")]
        public string CinematicId = "CINE_NEW";
        [Tooltip("Beats per minute used for the pulse when there is no music and no voice.")]
        [Range(40f, 220f)] public float Bpm = 104f;
        [Tooltip("Kept from the HTML for your information. In a cutscene, the CutsceneVideo component decides how to skip.")]
        public SkipKind SkipMode = SkipKind.AnyKey;

        public CodeVisualShot[] Shots = new CodeVisualShot[0];

        [Header("Only in Unity (a new import never changes these)")]
        [Tooltip("The voice recorded for this film. An archive note can use another one (its own Voice slot).")]
        public AudioClip VoiceOver;

        [Tooltip("One long sound under the whole film: wind, rain, a room, or the sound exported from your video.\nIt starts again with the film. Shorter than the film = it repeats to fill it.")]
        public AudioClip Ambience;
        [Range(0f, 1f)] public float AmbienceVolume = 0.7f;
        [Tooltip("The ambience goes down to this part of its volume while the voice speaks. 1 = no change.")]
        [Range(0f, 1f)] public float AmbienceUnderVoice = 0.45f;

        [Tooltip("Short sounds at an exact moment of the picture (an explosion). They play again each time the film starts again.")]
        public CodeVisualCue[] Cues = new CodeVisualCue[0];

        [Tooltip("What makes the picture pulse (Beat Reactivity of each shot = how much).\nAuto = the voice when there is one, else the music of the scene, else the BPM of the film.")]
        public ReactSource ReactTo = ReactSource.Auto;

        [Header("Filled by the window")]
        public Shader DrawShader;
        public Texture2D GlyphAtlas;

        public float Duration
        {
            get
            {
                float sum = 0f;
                if (Shots != null)
                    for (int i = 0; i < Shots.Length; i++) sum += Shots[i].SafeDuration;
                return sum;
            }
        }

        // which shot is on screen at this time, and how far we are inside it
        public int ShotAt(float time, out float localTime)
        {
            localTime = 0f;
            if (Shots == null || Shots.Length == 0) return -1;

            float start = 0f;
            for (int i = 0; i < Shots.Length; i++)
            {
                float d = Shots[i].SafeDuration;
                if (time < start + d || i == Shots.Length - 1)
                {
                    localTime = Mathf.Clamp(time - start, 0f, d);
                    return i;
                }
                start += d;
            }
            return -1;
        }

        public float StartOf(int shot)
        {
            float start = 0f;
            for (int i = 0; i < shot && i < Shots.Length; i++) start += Shots[i].SafeDuration;
            return start;
        }
    }

    // one short sound at one moment of the film
    [Serializable]
    public class CodeVisualCue
    {
        public AudioClip Sound;
        [Tooltip("Seconds from the start of the FILM (not of the shot).")]
        [Min(0f)] public float Time = 0f;
        [Range(0f, 1f)] public float Volume = 1f;
    }

    [Serializable]
    public class CodeVisualShot
    {
        // append only: these values are saved in the assets
        public enum Source { Code, Video, Image, JS }
        public enum Scene
        {
            LabBlast, SparkIgnition, EnergySeed, CrimsonEye, Jellyfish, Spiderlings, MotherboardTunnel, PlasmaWall, HumanSilhouette
        }
        public enum Ramp { Classic, Detailed, Binary, Blocks, Glitch, Custom }
        public enum Palette
        {
            TrueSourceRGB, ElementalSpectrum, BaseSparkGold, TutorialVoid, W1Fire, W2Earth, W3Air, W4Water, W5Aether, CrimsonAlert, Custom
        }
        public enum TextPlace { BottomBar, Center, TopBar }
        public enum TextMotion { Typewriter, Instant, FadeIn, Decode }

        public string Id = "";

        // ---- Timing
        public string Name = "Shot";
        [Tooltip("Seconds.")]
        [Min(0.2f)] public float Duration = 6f;
        [Min(0f)] public float FadeIn = 0.4f;
        [Min(0f)] public float FadeOut = 0.4f;
        [Tooltip("On = the last 0.9 seconds go to black.")]
        public bool CutToBlackEnd = false;

        // ---- Source
        public Source SourceMode = Source.Code;
        public Scene CodeScene = Scene.LabBlast;
        [Tooltip("Speed of Code and JS shots. A video always plays at its own speed.")]
        [Range(0f, 4f)] public float Speed = 1f;
        [Tooltip("The file name in your sources folder.")]
        public string FileName = "";
        [Tooltip("Seconds skipped at the start of the video (Unity only). Bake again after a change.")]
        [Min(0f)] public float VideoStart = 0f;
        [Tooltip("When the shot is longer than the video: On = start again, Off = stay on the last picture.")]
        public bool LoopVideo = true;
        [Tooltip("On = each cell keeps its brightest point, so thin neon lines survive. Off = average. Bake again after a change.")]
        public bool MaxPool = true;
        [Tooltip("Edges use | - / \\ instead of the ramp.")]
        public bool DirectionGlyphs = false;
        [Range(0f, 2f)] public float EdgeBoost = 0.35f;
        public bool Invert = false;
        [TextArea(5, 16)] public string JsCode = "";

        // ---- Resolution, ramp and colours
        public Ramp DensityRamp = Ramp.Classic;
        [Tooltip("From dark to bright. The first one is usually a space.")]
        public string CustomRamp = " .:-=+*#%@";
        public Palette ColorMode = Palette.ElementalSpectrum;
        [Tooltip("The 4 colours of the Custom palette, from dark to bright.")]
        public Color[] CustomColors = { new Color32(30, 58, 138, 255), new Color32(6, 182, 212, 255), new Color32(245, 158, 11, 255), Color.white };
        public Color CustomBackground = new Color32(3, 4, 8, 255);
        [Tooltip("Characters on one line. 48 = big and rough, 240 = super detailed.")]
        [Range(40, 240)] public int Columns = 160;
        [Tooltip("On = the number of columns changes during the shot, following the curve.")]
        public bool AnimateColumns = false;
        [Tooltip("Left = start of the shot, right = end. Height = number of columns (40 to 240).")]
        public AnimationCurve ColumnsOverTime = AnimationCurve.EaseInOut(0f, 48f, 1f, 240f);
        [Range(0.2f, 2.5f)] public float Saturation = 1.25f;
        [Range(0.4f, 2.5f)] public float Contrast = 1.2f;
        [Range(-1f, 1f)] public float Brightness = 0f;
        [Range(0.2f, 3f)] public float Gamma = 1f;
        [Tooltip("Makes the source colours stronger (True Source RGB only), like in the HTML.")]
        [Range(0f, 1.2f)] public float Bloom = 0.45f;
        [Range(0f, 1f)] public float Scanlines = 0.2f;

        // ---- Reactive FX
        [Range(0f, 1.5f)] public float BeatReactivity = 0.75f;
        [Range(0f, 1f)] public float GlitchTear = 0.06f;
        [Range(0f, 1f)] public float WaveDistortion = 0f;

        // ---- Text
        [TextArea(2, 5)] public string Text = "";
        public TextMotion TextAnimation = TextMotion.Typewriter;
        public TextPlace TextPosition = TextPlace.BottomBar;
        [Range(0.5f, 2f)] public float TextSize = 1f;

        // ---- Filled by the window (Bake)
        public TextAsset Frames;
        public Shader JsShader;
        public string BakedFrom = "";   // what was baked, to know when it is out of date

        public float SafeDuration => Mathf.Max(0.2f, Duration);
        public bool NeedsFrames => SourceMode == Source.Video || SourceMode == Source.Image;

        public float ColumnsAt(float localTime)
        {
            float n = AnimateColumns && ColumnsOverTime != null && ColumnsOverTime.length > 0
                ? ColumnsOverTime.Evaluate(Mathf.Clamp01(localTime / SafeDuration))
                : Columns;
            return Mathf.Clamp(Mathf.Round(n), 40f, 240f);
        }
    }

    // The ramps and palettes of the HTML, same characters and same colours.
    public static class CodeVisualLook
    {
        // the order of the characters in the glyph atlas (16 x 13)
        public static readonly string AtlasCharacters = MakeAtlasCharacters();

        public const string Blocks = "\u2591\u2592\u2593\u2588";

        private static readonly string[] Ramps =
        {
            " .:-=+*#%@",
            " .'`^\",:;Il!i><~+_-?][}{1)(|\\/tfjrxnuvczXYUJCLQ0OZmwqpdbkhao*#MW&8%B@$",
            " .01",
            " " + Blocks,
            " .:-=+*#%@"
        };

        // 4 colours from dark to bright, then the background
        private static readonly uint[][] Palettes =
        {
            new uint[] { 0x00e5ff, 0x4ade80, 0xf97316, 0xffffff, 0x020305 },
            new uint[] { 0x1d4ed8, 0x06b6d4, 0xf59e0b, 0xfef08a, 0x030408 },
            new uint[] { 0x78350f, 0xd97706, 0xfbbf24, 0xffffff, 0x040406 },
            new uint[] { 0x1e3a8a, 0x0284c7, 0x38bdf8, 0xfef08a, 0x020306 },
            new uint[] { 0x7f1d1d, 0xea580c, 0xfacc15, 0xffffff, 0x070302 },
            new uint[] { 0x14532d, 0x22c55e, 0xa3e635, 0xfde047, 0x030604 },
            new uint[] { 0x334155, 0x64748b, 0xcbd5e1, 0xfef08a, 0x04060a },
            new uint[] { 0x1e3a8a, 0x2563eb, 0x22d3ee, 0xffffff, 0x02050c },
            new uint[] { 0x4c1d95, 0x9333ea, 0xe879f9, 0x38bdf8, 0x06030b },
            new uint[] { 0x881337, 0xe11d48, 0xfb7185, 0xffffff, 0x070204 }
        };

        private static string MakeAtlasCharacters()
        {
            var text = new System.Text.StringBuilder(208);
            for (int c = 32; c < 127; c++) text.Append((char)c);
            for (int c = 160; c < 256; c++) text.Append((char)c);
            text.Append(Blocks);
            text.Append("\u2014\u2019\u201C\u201D\u2026\u2192\u2022\u0153");   // — ’ “ ” … → • œ
            return text.ToString();
        }

        // number of a character in the atlas ("?" when it is not there)
        public static int GlyphIndex(char c)
        {
            if (c >= 32 && c < 127) return c - 32;
            if (c >= 160 && c < 256) return c - 160 + 95;
            int i = AtlasCharacters.IndexOf(c);
            return i >= 0 ? i : '?' - 32;
        }

        public static string RampOf(CodeVisualShot shot)
        {
            string ramp = shot.DensityRamp == CodeVisualShot.Ramp.Custom ? shot.CustomRamp : Ramps[(int)shot.DensityRamp];
            return string.IsNullOrEmpty(ramp) || ramp.Length < 2 ? Ramps[0] : ramp;
        }

        // index 0 to 3 = the 4 colours, 4 = the background
        public static Color ColorOf(CodeVisualShot shot, int index)
        {
            if (shot.ColorMode == CodeVisualShot.Palette.Custom)
            {
                if (index == 4) return shot.CustomBackground;
                return shot.CustomColors != null && index < shot.CustomColors.Length ? shot.CustomColors[index] : Color.white;
            }
            uint hex = Palettes[(int)shot.ColorMode][index];
            return new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
        }
    }
}
