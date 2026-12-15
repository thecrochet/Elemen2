using UnityEngine;

// HubFadeIn: the hub appears out of the white flash that ended the tutorial.
// Use the prefab HubFadeIn_White (a full-screen white image over everything). Drop it in HUB.unity, nothing to wire.
// It only plays when the player comes from the tutorial's title card. Any other time the hub opens as before.
[RequireComponent(typeof(CanvasGroup))]
public class HubFadeIn : MonoBehaviour
{
    [Tooltip("Seconds it stays fully white first (it hides the last hitch of the loading).")]
    [Min(0f)] public float HoldTime = 0.15f;
    [Tooltip("Seconds to fade from white to the hub.")]
    [Min(0.05f)] public float FadeTime = 1.4f;
    [Tooltip("On = fade every time the scene opens (to test it without playing the tutorial).")]
    public bool AlwaysPlay = false;

    // written by the ceremony just before the hub loads
    private static bool s_ComingFromWhite;

    private CanvasGroup _group;
    private float _time;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_ComingFromWhite = false;
        WhiteOutStarted = null;
    }

    // Called when the screen starts to turn white (the music changes its track behind it)
    public static event System.Action WhiteOutStarted;

    // The next scene that has a HubFadeIn will start white
    public static void PlayInNextScene()
    {
        s_ComingFromWhite = true;
        WhiteOutStarted?.Invoke();
    }

    // The tutorial is leaving WITHOUT the white screen (the world reveal of the title, TitleReveal):
    // the music changes its track all the same, the hub does not start white.
    public static void AnnounceLeave()
    {
        WhiteOutStarted?.Invoke();
    }

    private void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        _group.blocksRaycasts = false;
        _group.interactable = false;

        bool play = s_ComingFromWhite || AlwaysPlay;
        s_ComingFromWhite = false;

        _group.alpha = play ? 1f : 0f;
        if (!play) gameObject.SetActive(false);
    }

    private void Update()
    {
        // the first frames after a load can be very long: never skip the fade because of them
        _time += Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        float k = Mathf.Clamp01((_time - HoldTime) / FadeTime);
        _group.alpha = 1f - k * k * (3f - 2f * k);

        if (k >= 1f) gameObject.SetActive(false);
    }
}
