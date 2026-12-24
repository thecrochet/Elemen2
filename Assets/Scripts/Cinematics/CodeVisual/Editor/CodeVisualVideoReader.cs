#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Video;

namespace Elemento.Cinematics
{
    // Reads a video of your computer and turns it into small colour grids. The video itself never enters the project.
    //
    // Unity mode:  plays the video in a hidden VideoPlayer and photographs each picture (as long as the video lasts).
    // ffmpeg mode: used when you gave the path of ffmpeg.exe in the window. Faster, and reads more kinds of videos.
    public class CodeVisualVideoReader
    {
        public class Request
        {
            public string Path;
            public float Start, Length;      // seconds
            public float Fps = 24f;
            public int Columns = 240, Rows = 81;
            public bool MaxPool = true;
            public string Ffmpeg = "";
        }

        public bool Running { get; private set; }
        public float Progress { get; private set; }
        public string Error { get; private set; } = "";
        public string Note { get; private set; } = "";
        public List<byte[]> Frames { get; private set; }     // filled when finished
        public float VideoSeconds { get; private set; }

        private const float Patience = 15f;    // seconds without a new picture before giving up

        private Request _request;
        private GameObject _object;
        private VideoPlayer _video;
        private byte[][] _slots;
        private float[] _slotError;
        private Texture2D _readback;
        private byte[] _rgb;
        private long _lastFrame = -1;
        private double _lastNews;
        private bool _started;
        private bool _passDone;          // set inside the video events, handled in Tick (a player must not be destroyed by its own event)
        private string _videoError = "";
        private float _speed = 1f;
        private bool _stepping;          // the video does not run by itself in this Editor: ask for each picture, one by one

        public void Begin(Request request)
        {
            _request = request;
            Error = "";
            Note = "";
            Frames = null;
            Progress = 0f;

            if (!File.Exists(request.Path)) { Error = "The file is not in the sources folder:\n" + request.Path; return; }
            if (!string.IsNullOrEmpty(request.Ffmpeg)) { ReadWithFfmpeg(); return; }

            Running = true;
            StartPlayer();
            EditorApplication.update += Tick;
        }

        public void Cancel()
        {
            if (Running) Finish("Cancelled.");
        }

        // ------------------------------------------------------------------
        // UNITY MODE
        // ------------------------------------------------------------------
        private void StartPlayer()
        {
            _object = EditorUtility.CreateGameObjectWithHideFlags("CodeVisual_VideoReader", HideFlags.HideAndDontSave, typeof(VideoPlayer));
            _video = _object.GetComponent<VideoPlayer>();
            _video.playOnAwake = false;
            _video.source = VideoSource.Url;
            _video.url = _request.Path;
            _video.renderMode = VideoRenderMode.APIOnly;
            _video.audioOutputMode = VideoAudioOutputMode.None;
            _video.isLooping = false;
            _video.skipOnDrop = false;
            _video.sendFrameReadyEvents = true;
            _video.frameReady += (source, frame) => Photograph(frame);
            _video.errorReceived += (source, message) => _videoError = message;
            _started = false;
            _passDone = false;
            _videoError = "";
            _lastFrame = -1;
            _lastNews = EditorApplication.timeSinceStartup;
            _video.Prepare();
        }

        private void Tick()
        {
            if (!Running) return;
            if (_video == null) { Finish("The reader was closed (scripts reloaded or Play pressed). Bake again."); return; }

            if (_videoError != "") { Finish("Unity cannot read this video: " + _videoError + "\nExport it as H.264 .mp4, or fill the ffmpeg slot."); return; }
            if (_passDone) { EndOfPass(); return; }

            // the Editor only updates videos when something asks for it
            EditorApplication.QueuePlayerLoopUpdate();

            if (!_started && _video.isPrepared)
            {
                _started = true;
                _lastNews = EditorApplication.timeSinceStartup;
                VideoSeconds = (float)_video.length;
                if (_slots == null && !MakeSlots()) return;
                if (_request.Start > 0.05f && _video.canSetTime) _video.time = Mathf.Max(0f, _request.Start - 0.2f);
                _video.playbackSpeed = _speed;
                _video.Play();
            }

            if (_started && _video.frame >= 0 && _video.frame != _lastFrame) Photograph(_video.frame);
            if (!Running) return;

            if (_started && !_stepping && _video.isPlaying && EditorApplication.timeSinceStartup - _lastNews > 3.0)
            {
                _stepping = true;
                Note = "Reading picture by picture...";
                _video.Pause();
            }
            if (_stepping)
            {
                bool last = _video.frameCount > 0 && _lastFrame >= (long)_video.frameCount - 2;
                if (last || (_lastFrame >= 0 && EditorApplication.timeSinceStartup - _lastNews > 6.0)) { EndOfPass(); return; }
                _video.StepForward();
            }

            bool ended = !_stepping && _started && _lastFrame >= 0 && !_video.isPlaying && EditorApplication.timeSinceStartup - _lastNews > 0.7;
            if (ended || _passDone) { EndOfPass(); return; }

            if (EditorApplication.timeSinceStartup - _lastNews > Patience)
                Finish(_lastFrame < 0
                    ? "Unity did not give any picture of this video. Export it as H.264 .mp4, or fill the ffmpeg slot (see the guide)."
                    : "The video stopped before the end. Bake again, or fill the ffmpeg slot.");
        }

        private bool MakeSlots()
        {
            float length = Mathf.Min(_request.Length, VideoSeconds - _request.Start);
            if (length <= 0.02f) { Finish("Video Start (" + _request.Start + " s) is after the end of the video (" + VideoSeconds.ToString("0.0") + " s)."); return false; }
            int count = Mathf.Max(1, Mathf.RoundToInt(length * _request.Fps));
            _slots = new byte[count][];
            _slotError = new float[count];
            return true;
        }

        private void Photograph(long frame)
        {
            if (!Running || !_started || _passDone || _slots == null || _video.texture == null || frame == _lastFrame) return;
            _lastFrame = frame;
            _lastNews = EditorApplication.timeSinceStartup;

            float rate = _video.frameRate > 0f ? _video.frameRate : 30f;
            float at = frame / rate - _request.Start;
            float exact = at * _request.Fps;
            int slot = Mathf.RoundToInt(exact);
            Progress = Mathf.Clamp01(at / (_slots.Length / _request.Fps));
            if (slot >= _slots.Length) { _passDone = true; return; }
            if (slot < 0) return;

            float error = Mathf.Abs(exact - slot);
            if (_slots[slot] != null && _slotError[slot] <= error) return;
            _slots[slot] = Grid(_video.texture);
            _slotError[slot] = error;
        }

        private byte[] Grid(Texture source)
        {
            float shrink = Mathf.Min(1f, 1280f / source.width);
            int width = Mathf.Max(2, Mathf.RoundToInt(source.width * shrink)), height = Mathf.Max(2, Mathf.RoundToInt(source.height * shrink));
            RenderTexture copy = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture before = RenderTexture.active;
            Graphics.Blit(source, copy);
            RenderTexture.active = copy;
            if (_readback == null || _readback.width != width || _readback.height != height)
            {
                if (_readback != null) UnityEngine.Object.DestroyImmediate(_readback);
                _readback = new Texture2D(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            }
            _readback.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(copy);
            return CodeVisualFrames.Shrink(TopDown(_readback.GetPixels32(), width, height, ref _rgb), width, height, _request.Columns, _request.Rows, _request.MaxPool);
        }

        // Unity pictures start at the bottom, ours at the top
        public static byte[] TopDown(Color32[] pixels, int width, int height, ref byte[] rgb)
        {
            if (rgb == null || rgb.Length != width * height * 3) rgb = new byte[width * height * 3];
            int o = 0;
            for (int y = height - 1; y >= 0; y--)
                for (int x = 0; x < width; x++)
                {
                    Color32 c = pixels[y * width + x];
                    rgb[o++] = c.r; rgb[o++] = c.g; rgb[o++] = c.b;
                }
            return rgb;
        }

        // a slow computer can miss pictures: play it again slower to fill the holes (2 times at most)
        private void EndOfPass()
        {
            float rate = _video != null && _video.frameRate > 0f ? _video.frameRate : 30f;
            int found = 0;
            foreach (byte[] s in _slots) if (s != null) found++;
            float expected = Mathf.Min(1f, rate / _request.Fps);
            if (found < _slots.Length * expected * 0.95f && _speed > 0.3f && !_stepping)
            {
                _speed *= 0.5f;
                Note = "Some pictures were missed, reading again slower...";
                KillPlayer();
                StartPlayer();
                return;
            }
            if (found == 0) { Finish("No picture was read."); return; }
            Collect(found);
            Finish("");
        }

        private void Collect(int found)
        {
            Frames = new List<byte[]>(_slots.Length);
            byte[] last = Array.Find(_slots, s => s != null);
            foreach (byte[] s in _slots)
            {
                if (s != null) last = s;
                Frames.Add(last);
            }
            Note = found + " of " + _slots.Length + " pictures read";
        }

        private void Finish(string error)
        {
            Error = error;
            Running = false;
            Progress = 1f;
            EditorApplication.update -= Tick;
            KillPlayer();
            if (_readback != null) UnityEngine.Object.DestroyImmediate(_readback);
            _slots = null;
        }

        private void KillPlayer()
        {
            if (_object != null) UnityEngine.Object.DestroyImmediate(_object);
            _object = null;
            _video = null;
        }

        // ------------------------------------------------------------------
        // FFMPEG MODE
        // ------------------------------------------------------------------
        public static string FfmpegArguments(Request r)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            int w = r.Columns * 2, h = r.Rows * 2;
            return "-v error -ss " + r.Start.ToString("0.###", c) + " -t " + r.Length.ToString("0.###", c) + " -i \"" + r.Path + "\" -an -vf fps="
                   + r.Fps.ToString("0.###", c) + ",scale=" + w + ":" + h + ":flags=area -f rawvideo -pix_fmt rgb24 -";
        }

        private void ReadWithFfmpeg()
        {
            Request r = _request;
            int w = r.Columns * 2, h = r.Rows * 2, size = w * h * 3;
            int expected = Mathf.Max(1, Mathf.RoundToInt(r.Length * r.Fps));
            var frames = new List<byte[]>();
            try
            {
                var info = new ProcessStartInfo(r.Ffmpeg, FfmpegArguments(r))
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
                };
                using (Process process = Process.Start(info))
                {
                    var errors = process.StandardError.ReadToEndAsync();
                    Stream stream = process.StandardOutput.BaseStream;
                    var buffer = new byte[size];
                    bool cancelled = false;
                    while (true)
                    {
                        int read = 0;
                        while (read < size)
                        {
                            int n = stream.Read(buffer, read, size - read);
                            if (n <= 0) break;
                            read += n;
                        }
                        if (read < size) break;
                        frames.Add(CodeVisualFrames.Shrink(buffer, w, h, r.Columns, r.Rows, r.MaxPool));
                        if (EditorUtility.DisplayCancelableProgressBar("Code-Visual bake", Path.GetFileName(r.Path), Mathf.Clamp01(frames.Count / (float)expected)))
                        {
                            cancelled = true;
                            process.Kill();
                            break;
                        }
                    }
                    process.WaitForExit();
                    if (cancelled) Error = "Cancelled.";
                    else if (frames.Count == 0) Error = "ffmpeg could not read this video.\n" + errors.Result;
                }
            }
            catch (Exception e) { Error = "ffmpeg did not start. Check its path in the window.\n" + e.Message; }
            finally { EditorUtility.ClearProgressBar(); }

            Progress = 1f;
            if (Error != "") return;
            Frames = frames;
            VideoSeconds = r.Start + frames.Count / r.Fps;
            Note = frames.Count + " pictures read with ffmpeg";
        }
    }
}
#endif
