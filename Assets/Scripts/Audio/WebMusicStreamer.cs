#if UNITY_EDITOR || UNITY_WEBGL
// This whole file only exists in the Editor and in Web builds.
// Windows / Mac / Linux builds do not contain it at all.

using UnityEngine;

namespace Elemento.Audio
{
    /// <summary>
    /// Web builds: the browser cannot run OnAudioFilterRead, so the music is computed here, on the main thread,
    /// in small pieces ("chunks"), by the SAME ElementoSynthDsp as on PC.
    /// Each piece goes into a small AudioClip, and the pieces are scheduled one right after the other (PlayScheduled).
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

        private const double StartLead = 0.1;   // seconds between "computed" and "plays" when (re)starting

        private readonly ElementoSynthDsp _dsp;
        private readonly GameObject _voicesObject;
        private readonly AudioSource[] _voices;
        private readonly AudioClip[] _clips;
        private readonly ChunkInfo[] _info;
        private readonly float[] _buffer;          // stereo, interleaved
        private readonly int _ring;
        private readonly double _chunkSeconds;
        private readonly double _aheadSeconds;

        private bool _running;
        private int _rendered;                     // pieces computed since Start
        private int _heard;                        // pieces already read by ReadHeard
        private double _nextStart;                 // dspTime where the next piece will start

        /// <summary>How many times the music ran dry (a gap was heard). Should stay at 0 while playing.</summary>
        public int Gaps { get; private set; }

        /// <summary>Average milliseconds per frame spent computing the music.</summary>
        public float AverageMs { get; private set; }

        public bool Running => _running;

        public WebMusicStreamer(ElementoSynthDsp dsp, Transform parent, int sampleRate, float chunkMs, int chunksAhead)
        {
            _dsp = dsp;

            int chunkFrames = Mathf.Clamp(Mathf.RoundToInt(sampleRate * chunkMs * 0.001f), 512, 16384);
            _chunkSeconds = (double)chunkFrames / sampleRate;
            chunksAhead = Mathf.Clamp(chunksAhead, 2, 8);
            _aheadSeconds = chunksAhead * _chunkSeconds;

            // +3: the piece that plays, the one about to play, and a spare. A slot is only rewritten once its piece has finished.
            _ring = chunksAhead + 3;

            _buffer = new float[chunkFrames * 2];
            _info = new ChunkInfo[_ring];
            _voices = new AudioSource[_ring];
            _clips = new AudioClip[_ring];

            _voicesObject = new GameObject("Music_WebVoices");
            _voicesObject.transform.SetParent(parent, false);   // a child: travels with the engine (CarryIntoNextScene)

            for (int i = 0; i < _ring; i++)
            {
                _clips[i] = AudioClip.Create("Elemento_WebMusicChunk_" + i, chunkFrames, 2, sampleRate, false);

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
            _rendered = 0;
            _heard = 0;
            _nextStart = now + StartLead;
        }

        public void Stop()
        {
            _running = false;
            for (int i = 0; i < _ring; i++)
            {
                if (_voices[i] != null) _voices[i].Stop();
            }
            _heard = _rendered;
        }

        /// <summary>Call once per frame: computes the pieces needed to stay WebChunksAhead pieces in advance.</summary>
        public void Pump(double now)
        {
            if (!_running) return;

            // The game froze longer than the music in advance (scene load, hidden tab): a gap was heard. Start again from now.
            if (now > _nextStart)
            {
                Gaps++;
                _nextStart = now + StartLead;
            }

            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();

            int guard = 0;
            while (_nextStart - now < _aheadSeconds && guard < _ring)
            {
                guard++;
                int slot = _rendered % _ring;

                // bar and beat at the START of the piece
                ChunkInfo info;
                info.Start = _nextStart;
                info.Bar = _dsp.CurrentBarIndex;
                info.Beat = _dsp.CurrentBeatInBar;
                info.Bpm = _dsp.EffectiveBpm;

                _dsp.ProcessBlock(_buffer, 2, _nextStart);   // the hits are dated with the time the piece will play

                info.Kicks = _dsp.ConsumeKickPulses();
                info.Sub = _dsp.AudioSubEnergy;
                info.Mid = _dsp.AudioMidEnergy;
                info.High = _dsp.AudioHighEnergy;
                _info[slot] = info;

                _clips[slot].SetData(_buffer, 0);
                _voices[slot].PlayScheduled(_nextStart);

                _nextStart += _chunkSeconds;
                _rendered++;
            }

            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            AverageMs += ((float)ms - AverageMs) * 0.05f;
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
            if (_rendered - _heard > _ring) _heard = _rendered - _ring;

            while (_heard < _rendered)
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
