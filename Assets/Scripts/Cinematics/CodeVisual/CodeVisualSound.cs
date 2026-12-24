using UnityEngine;

namespace Elemento.Cinematics
{
    // Plays the sounds that belong to the picture: the Ambience and the Cues of a film.
    // They follow the FILM time, not the voice: when the film starts again, they start again at exactly the same spots.
    // The player AND the Unity window use it, so the window sounds like the game.
    public class CodeVisualSound
    {
        // the ambience is moved back in place only when it is this far from the picture (moving it makes a tiny cut)
        private const float MaxDrift = 0.12f;
        private const float FadeOutTime = 0.4f;

        private AudioSource _ambience;
        private AudioSource _cues;
        private float _last;        // film time of the last call: the cues between it and now must play
        private float _duck = 1f;
        private float _speaking;

        // host = the object that gets the two AudioSources (only once)
        public void Begin(GameObject host, CodeVisualAsset film, float at, float volume, bool ignorePause)
        {
            if (_ambience == null)
            {
                _ambience = NewSource(host);
                _cues = NewSource(host);
            }
            _ambience.ignoreListenerPause = ignorePause;
            _cues.ignoreListenerPause = ignorePause;
            _cues.Stop();
            _cues.volume = 1f;

            _duck = 1f;
            _speaking = 0f;
            _last = at - 0.0001f;   // so a cue at 0.0 plays

            _ambience.Stop();
            _ambience.clip = film.Ambience;
            if (film.Ambience == null) return;
            _ambience.loop = true;  // a short wind sound fills a long film
            _ambience.volume = film.AmbienceVolume * volume;
            _ambience.time = Place(film.Ambience, at);
            _ambience.Play();
        }

        // Call every frame. from / to = the part that loops (normally 0 and the length of the film).
        // held = the film waits on its last picture: the ambience goes on, no cue.
        public void Follow(CodeVisualAsset film, float at, float from, float to, bool held, float voiceLevel, float volume, float dt)
        {
            if (_ambience == null) return;

            if (!held)
            {
                bool startedAgain = _last - at > (to - from) * 0.5f;
                if (startedAgain)
                {
                    PlayCues(film, _last, to, volume);
                    PlayCues(film, from - 0.0001f, at, volume);
                    _last = at;
                }
                else if (at > _last)
                {
                    PlayCues(film, _last, at, volume);
                    _last = at;
                }
            }

            if (film.Ambience == null) return;

            // quieter while somebody speaks, and it waits a little so it does not jump between two words
            _speaking = voiceLevel > 0.01f ? 0.6f : _speaking - dt;
            _duck = Mathf.MoveTowards(_duck, _speaking > 0f ? film.AmbienceUnderVoice : 1f, dt * 2.5f);
            _ambience.volume = film.AmbienceVolume * volume * _duck;

            if (held || !_ambience.isPlaying) return;
            float length = film.Ambience.length;
            float drift = Mathf.Abs(_ambience.time - Place(film.Ambience, at));
            drift = Mathf.Min(drift, length - drift);
            if (drift > MaxDrift) _ambience.time = Place(film.Ambience, at);
        }

        // the film is finished: the ambience fades, the last cue rings until its end
        public void FadeOut(float dt)
        {
            if (_ambience == null || !_ambience.isPlaying) return;
            _ambience.volume -= dt / FadeOutTime;
            if (_ambience.volume <= 0.001f) _ambience.Stop();
        }

        public void Stop()
        {
            if (_ambience != null) _ambience.Stop();
            if (_cues != null) _cues.Stop();
        }

        private void PlayCues(CodeVisualAsset film, float after, float until, float volume)
        {
            if (film.Cues == null) return;
            for (int i = 0; i < film.Cues.Length; i++)
            {
                CodeVisualCue cue = film.Cues[i];
                if (cue.Sound != null && cue.Time > after && cue.Time <= until) _cues.PlayOneShot(cue.Sound, cue.Volume * volume);
            }
        }

        private static float Place(AudioClip clip, float at)
        {
            return clip.length > 0.05f ? Mathf.Min(Mathf.Repeat(at, clip.length), clip.length - 0.01f) : 0f;
        }

        private static AudioSource NewSource(GameObject host)
        {
            AudioSource source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }
    }
}
