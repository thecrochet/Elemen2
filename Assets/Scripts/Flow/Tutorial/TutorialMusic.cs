using System.Collections;
using Elemento.Audio;
using UnityEngine;

// TutorialMusic: plays the tutorial track like a story. It only gives orders to the ElementoMusicEngine (its own object, "Music").
//   the cube is real   -> StartMusic (the hum fades in)                 IntroSequence > On Logo Gone
//   walking right      -> the sound opens little by little (flow), and a new layer enters at each "Layer At X"
//   base gate          -> the gold swell                                ElementGate > On Power Given > engine.UnlockNextLayer
//   ceremony           -> CeremonyStart (swell), then Climax (everything) PowerUnlockCeremony > On Ceremony Start / On Climax
//   white screen       -> fade out, the hub track starts, and the engine travels into the next scene (by itself)
[DisallowMultipleComponent]
public class TutorialMusic : MonoBehaviour
{
    [Tooltip("The engine, on its own root object. Turn its Play On Start OFF: the music waits for the end of the logo.")]
    public ElementoMusicEngine Engine;
    [Tooltip("The ball. Found by itself if empty.")]
    public CC_ELEMENTO Player;

    [Header("Along the route")]
    [Tooltip("Seconds for the hum to come in.")]
    [Min(0f)] public float StartFade = 3f;
    [Tooltip("The next layer of the track enters when the ball passes each of these X (on the next bar of music).")]
    public float[] LayerAtX = { 44f, 110f };

    [Header("Flow: how open the sound is (0 = muffled, 1 = open)")]
    public float FlowFromX = 14f;
    public float FlowToX = 346f;
    [Range(0f, 1f)] public float FlowAtStart = 0.15f;
    [Range(0f, 1f)] public float FlowAtEnd = 1f;
    [Tooltip("The flow never changes faster than this (per second).")]
    [Min(0.01f)] public float FlowSpeed = 0.4f;

    [Header("Ceremony")]
    [Tooltip("Volume at the break, compared to the walk.")]
    [Range(1f, 1.5f)] public float SwellVolume = 1.25f;
    [Tooltip("Seconds from the start of the ceremony to the break.")]
    [Min(0.1f)] public float SwellTime = 4.8f;

    [Header("Into the hub")]
    [Tooltip("Starts behind the white screen and goes on in the next scene. Empty = the tutorial track just fades out.")]
    public MusicTrackAsset NextTrack;
    [Min(0f)] public float FadeOutTime = 0.45f;
    [Min(0f)] public float FadeInTime = 2.5f;

    // how far the ball went along the route, 0 to 1 (never goes back)
    public float Progress { get; private set; }

    private Transform _ball;
    private float _farthestX = float.MinValue;
    private int _nextLayer;
    private bool _started;
    private bool _climax;
    private bool _leaving;
    private bool _nextLoaded;

    private void Awake()
    {
        if (Player == null) Player = FindFirstObjectByType<CC_ELEMENTO>();

        if (Engine == null || Player == null)
        {
            Debug.LogWarning("TutorialMusic: the Engine or the Player is missing, no music.", this);
            enabled = false;
            return;
        }

        _ball = Player.transform;
        Engine.PlayOnStart = false;
        Engine.OverrideFlowManually = true;
        Engine.ManualFlowSlider = FlowAtStart;
    }

    private void OnEnable()
    {
        HubFadeIn.WhiteOutStarted += Leave;
    }

    private void OnDisable()
    {
        HubFadeIn.WhiteOutStarted -= Leave;

        // the scene closed before the end of the fade: the next track must start anyway
        if (_leaving && !_nextLoaded) StartNextTrack();
    }

    // ------------------------------------------------------------------
    // STEPS (call them from a UnityEvent)
    // ------------------------------------------------------------------
    public void StartMusic()
    {
        if (!enabled || _started) return;

        _started = true;
        Engine.FadeTo(0f, 0f);
        Engine.LoadTrack(Engine.Track, true);
        Engine.FadeTo(1f, StartFade);
    }

    public void CeremonyStart()
    {
        if (enabled) Engine.FadeTo(SwellVolume, SwellTime);
    }

    public void Climax()
    {
        if (!enabled) return;

        _climax = true;
        Engine.UnlockAllLayersImmediate();
        Engine.ManualFlowSlider = 1f;
    }

    private void Leave()
    {
        if (!enabled || _leaving) return;

        _leaving = true;
        if (NextTrack != null) Engine.CarryIntoNextScene();
        StartCoroutine(LeaveRoutine());
    }

    private IEnumerator LeaveRoutine()
    {
        Engine.FadeTo(0f, FadeOutTime);
        while (!Engine.FadeDone) yield return null;

        StartNextTrack();   // this makes a bit of garbage, but the screen is white
    }

    private void StartNextTrack()
    {
        _nextLoaded = true;
        if (NextTrack == null || Engine == null) return;

        Engine.OverrideFlowManually = false;   // in the hub, the speed of the ball opens the sound
        Engine.FadeTo(0f, 0f);
        Engine.LoadTrack(NextTrack, true);
        Engine.FadeTo(1f, FadeInTime);
    }

    // ------------------------------------------------------------------
    // EVERY FRAME
    // ------------------------------------------------------------------
    private void Update()
    {
        if (!_started || _leaving) return;

        _farthestX = Mathf.Max(_farthestX, _ball.position.x);
        Progress = Mathf.InverseLerp(FlowFromX, FlowToX, _farthestX);

        while (_nextLayer < LayerAtX.Length && _farthestX >= LayerAtX[_nextLayer])
        {
            _nextLayer++;
            Engine.UnlockNextLayer();
        }

        float flow = _climax ? 1f : Mathf.Lerp(FlowAtStart, FlowAtEnd, Progress);
        Engine.ManualFlowSlider = Mathf.MoveTowards(Engine.ManualFlowSlider, flow, FlowSpeed * Time.deltaTime);
    }
}
