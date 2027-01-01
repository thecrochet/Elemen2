#if UNITY_EDITOR || UNITY_WEBGL
// This whole file only exists in the Editor and in Web builds.
// Windows / Mac / Linux builds do not contain it at all.

using UnityEngine;

namespace Elemento.Audio
{
    /// <summary>
    /// Web builds: the browser cannot run OnAudioFilterRead, so the music is computed here, on the main thread,
    /// in small pieces ("chunks"), by the SAME ElementoSynthDsp as on PC.
    /// Each piece goes into a small AudioClip, and the pieces are scheduled one after the other (PlayScheduled).
    ///
    /// Three things keep it clean:
    ///  - SEAMS: each piece also carries the first 5 ms of the next one, fading out, while the next one fades in.
    ///    If the browser starts a piece a few samples early or late, the two overlap softly instead of clicking.
    ///  - NO BIG BURST: at most a few milliseconds of computing per frame (unless the music is about to run dry),
    ///    so a level that just loaded does not get the whole buffer computed in one long frame.
    ///  - SOFT RESTART: if the game froze longer than the music in advance (scene load, hidden tab), the music
    ///    starts again a little later with a fade-in, never with a click.
    ///
    /// Owned and driven by ElementoMusicEngine. It creates, once:
    ///  - a child object "Music_WebVoices" with a few AudioSources (one per piece in the ring),
    ///  - one small AudioClip per AudioSource.
    /// Zero GC allocation per frame.
    /// </summary>
    internal sealed class WebMusicStreamer
    {
        // What a piece contains, for the lights: read when the piece STARTS PLAYING, not when it is computed.
        private struct ChunkInfo
        {
            public double Start;   // dspTime where the piece starts
            public int Bar;
            public int Beat;
            public float Bpm;
            public int Kicks;
            public float Sub;
            public float Mid;
            public float High;
        }

        private const double StartLead = 0.2;    // seconds between "computed" and "plays" when (re)starting
        private const double LateMargin = 0.03;  // a piece that would start closer than this to "now" is too late
        private const double BudgetMs = 4.0;     // computing time allowed per frame while the buffer is comfortable
        private const int OverlapFrames = 256;   // the soft seam: about 5 ms

        private readonly ElementoSynthDsp _dsp;
        private readonly GameObject _voicesObject;
        private readonly AudioSource[] _voices;
        private readonly AudioClip[] _clips;
        private readonly ChunkInfo[] _info;
        private readonly int _ring;
        private readonly int _chunkFrames;
        private readonly int _overlap;
        private readonly double _chunkSeconds;
        private readonly double _aheadSeconds;

        // stereo, interleaved
        private float[] _pending;                 // computed, waiting for the start of the next piece (its soft tail)
        private float[] _fresh;                   // the piece just computed
        private readonly float[] _clipData;       // pending piece + soft tail, as sent to the clip

        private bool _running;
        private bool _hasPending;
        private ChunkInfo _pendingInfo;
        private int _scheduled;                   // pieces handed to the browser since Start
        private int _heard;                       // pieces already read by ReadHeard
        private double _nextStart;                // dspTime where the next computed piece will start

        /// <summary>How many times the music ran dry (a gap was heard). Should stay at 0 while playing.</summary>
        public int Gaps { get; private set; }

        /// <summary>Average milliseconds per frame spent computing the music.</summary>
        public float AverageMs { get; private set; }

        public bool Running => _running;

        public WebMusicStreamer(ElementoSynthDsp dsp, Transform parent, int sampleRate, float chunkMs, int chunksAhead)
        {
            _dsp = dsp;

            _chunkFrames = Mathf.Clamp(Mathf.RoundToInt(sampleRate * chunkMs * 0.001f), 1024, 16384);
            _overlap = Mathf.Min(OverlapFrames, _chunkFrames / 4);
            _chunkSeconds = (double)_chunkFrames / sampleRate;
            chunksAhead = Mathf.Clamp(chunksAhead, 2, 8);
            _aheadSeconds = chunksAhead * _chunkSeconds;

            // +3: the piece that plays, the one about to play, and a spare. A slot is only rewritten once its piece has finished.
            _ring = chunksAhead + 3;

            _pending = new float[_chunkFrames * 2];
            _fresh = new float[_chunkFrames * 2];
            _clipData = new float[(_chunkFrames + _overlap) * 2];
            _info = new ChunkInfo[_ring];
            _voices = new AudioSource[_ring];
            _clips = new AudioClip[_ring];

            _voicesObject = new GameObject("Music_WebVoices");
            _voicesObject.transform.SetParent(parent, false);   // a child: travels with the engine (CarryIntoNextScene)

            for (int i = 0; i < _ring; i++)
            {
                _clips[i] = AudioClip.Create("Elemento_WebMusicChunk_" + i, _chunkFrames + _overlap, 2, sampleRate, false);

                AudioSource s = _voicesObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.loop = false;
                s.spatialBlend = 0f;
                s.volume = 1f;                  // the synth already applies the music volume
                s.ignoreListenerPause = true;   // keeps playing (muffled) behind the pause menu, like on PC
                s.clip = _clips[i];
                _voices[i] = s;
            }
        }

        /// <summary>Starts filling pieces. Does nothing if already running (a new track simply continues in the next piece).</summary>
        public void Start(double now)
        {
            if (_running) return;
            _running = true;
            _hasPending = false;
            _scheduled = 0;
            _heard = 0;
            _nextStart = now + StartLead;
        }

        public void Stop()
        {
            _running = false;
            _hasPending = false;
            for (int i = 0; i < _ring; i++)
            {
                if (_voices[i] != null) _voices[i].Stop();
            }
            _heard = _scheduled;
        }

        /// <summary>Call once per frame: computes what is needed to stay WebChunksAhead pieces in advance.</summary>
        public void Pump(double now)
        {
            if (!_running) return;

            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            int done = 0;

            while (done <= _ring)
            {
                double elapsed = Seconds(t0);
                double nowEst = now + elapsed;

                // the next piece would start too late: the music ran dry, or is about to. Start again a little later.
                double nextPlay = _hasPending ? _pendingInfo.Start : _nextStart;
                if (nextPlay < nowEst + LateMargin)
                {
                    if (_scheduled > 0) Gaps++;
                    double shift = nowEst + StartLead - nextPlay;
                    if (_hasPending) _pendingInfo.Start += shift;
                    _nextStart += shift;
                    nextPlay += shift;
                }

                double buffered = nextPlay - nowEst;
                if (buffered >= _aheadSeconds) break;

                // comfortable: never more than the budget per frame, so one frame never gets long
                if (done > 0 && elapsed * 1000.0 > BudgetMs && buffered > 2.0 * _chunkSeconds) break;

                ComputeNext();
                done++;
            }

            double ms = Seconds(t0) * 1000.0;
            AverageMs += ((float)ms - AverageMs) * 0.05f;
        }

        // computes one piece; the piece before it (now complete with its soft tail) goes to the browser
        private void ComputeNext()
        {
            ChunkInfo info;
            info.Start = _nextStart;
            info.Bar = _dsp.CurrentBarIndex;       // bar and beat at the START of the piece
            info.Beat = _dsp.CurrentBeatInBar;
            info.Bpm = _dsp.EffectiveBpm;

            _dsp.ProcessBlock(_fresh, 2, _nextStart);   // the hits are dated with the time the piece will play

            info.Kicks = _dsp.ConsumeKickPulses();
            info.Sub = _dsp.AudioSubEnergy;
            info.Mid = _dsp.AudioMidEnergy;
            info.High = _dsp.AudioHighEnergy;

            if (_hasPending) SchedulePending();

            // the fresh piece waits for the next one (its soft tail)
            float[] swap = _pending;
            _pending = _fresh;
            _fresh = swap;
            _pendingInfo = info;
            _hasPending = true;

            _nextStart += _chunkSeconds;
        }

        // pending piece, fading in over its first 5 ms, followed by the first 5 ms of the fresh piece fading out
        private void SchedulePending()
        {
            int body = _chunkFrames * 2;
            System.Array.Copy(_pending, 0, _clipData, 0, body);

            float step = 1f / _overlap;
            for (int f = 0; f < _overlap; f++)
            {
                float up = (f + 0.5f) * step;
                float down = 1f - up;
                int i = f * 2;

                _clipData[i] *= up;
                _clipData[i + 1] *= up;
                _clipData[body + i] = _fresh[i] * down;
                _clipData[body + i + 1] = _fresh[i + 1] * down;
            }

            int slot = _scheduled % _ring;
            _info[slot] = _pendingInfo;
            _clips[slot].SetData(_clipData, 0);
            _voices[slot].PlayScheduled(_pendingInfo.Start);
            _scheduled++;
        }

        private static double Seconds(long since)
        {
            return (System.Diagnostics.Stopwatch.GetTimestamp() - since) / (double)System.Diagnostics.Stopwatch.Frequency;
        }

        /// <summary>
        /// The music values of the pieces that started playing since the last call.
        /// bar / beat / bpm are left unchanged when no new piece started. Bands and kicks are 0 then.
        /// </summary>
        public void ReadHeard(double now, ref int bar, ref int beat, ref float bpm, out int kicks, out float sub, out float mid, out float high)
        {
            kicks = 0;
            sub = 0f;
            mid = 0f;
            high = 0f;

            // never read a slot that was already rewritten
            if (_scheduled - _heard > _ring) _heard = _scheduled - _ring;

            while (_heard < _scheduled)
            {
                ChunkInfo c = _info[_heard % _ring];
                if (c.Start > now) break;

                bar = c.Bar;
                beat = c.Beat;
                bpm = c.Bpm;
                kicks += c.Kicks;
                if (c.Sub > sub) sub = c.Sub;
                if (c.Mid > mid) mid = c.Mid;
                if (c.High > high) high = c.High;
                _heard++;
            }
        }

        /// <summary>Removes the child object and the clips (called by the engine's OnDestroy).</summary>
        public void Dispose()
        {
            Stop();
            for (int i = 0; i < _ring; i++)
            {
                if (_clips[i] != null) Object.Destroy(_clips[i]);
            }
            if (_voicesObject != null) Object.Destroy(_voicesObject);
        }
    }
}
#endif