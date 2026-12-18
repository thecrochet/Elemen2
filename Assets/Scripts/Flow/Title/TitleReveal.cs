using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// TitleReveal: the end of the tutorial (CINE3). The title frame is drawn out of the world, then the game is in the HUB.
//   0) Play() (from TitleCard.Show, at the start of the ceremony's title move): the HUB starts loading in the background.
//   1) the camera pulls far back (the ceremony moves it, PullBackTime seconds).
//   2) the last picture is frozen (a screenshot shown full screen). The level does not move any more.
//   3) the OUTER frame is drawn on: from the 2 anchors on the level (StartAnchor, EndAnchor) straight neon lines grow at
//      a constant speed, horizontal first to the side of the frame, then up and down, turn 90 degrees at the corners and
//      meet at the middle of the top and bottom edges.
//   4) End Mode = Fade To Black (default): everything fades to black, the HUB is switched on behind the black (its hitch
//      is hidden there), its title fades in from black, then PRESS START appears. The end.
// End Mode = Cross Fade (the older ending):
//   4) the frame is closed: the HUB is switched on UNDER the frozen picture (its hitch is hidden there, the lines wait).
//      Once the HUB's TitleScreen is ready the frozen picture fades to it, with the lead-in lines from the level.
//   5) StepDelay later the INNER frame draws on the same way, then the crosshairs, corner overshoots and ruler ticks.
//   6) the HUB's own frame (same material, same lines) takes over, the title appears, this object is deleted.
// Only straight horizontal / vertical lines, in screen space, with the width and colours of M_Title_Frame.
// This object is a root object with a Screen Space Overlay canvas (above everything) holding Frozen and Trace.
// It keeps itself alive through the scene change (DontDestroyOnLoad) and deletes itself at the end.
public class TitleReveal : MonoBehaviour
{
    public enum RevealEnd { FadeToBlack, CrossFade }

    [Header("Scene")]
    [Tooltip("The scene of the title (must be in the Build Settings).")]
    public string HubSceneName = "HUB";

    [Header("Links")]
    [Tooltip("The drawn lines (full screen, material M_Title_Trace).")]
    public TitleTrace Trace;
    [Tooltip("Full-screen RawImage that shows the frozen last picture of the tutorial.")]
    public RawImage Frozen;
    [Tooltip("M_Title_Frame: where the frame is and how its lines look (the same material as the HUB's title).")]
    public Material FrameLayout;

    [Header("Anchors (on the lit outline of the level)")]
    [Tooltip("Left end of the start platform. The left lines leave from here (keep it inside the frame's height in the aerial view).")]
    public Transform StartAnchor;
    [Tooltip("Right end of the last platform. The right lines leave from here.")]
    public Transform EndAnchor;

    [Header("Draw-on")]
    [Tooltip("How fast every line grows, in canvas units per second (1 unit = 1 pixel at 1080p).")]
    [Min(50f)] public float Speed = 1500f;
    [Tooltip("Pause between the steps: outer frame, inner frame, crosshairs and ticks, title.")]
    [Min(0f)] public float StepDelay = 0.15f;
    [Tooltip("Brightness of the head at the tip of a growing line (0 = no head).")]
    [Range(0f, 4f)] public float HeadGlow = 1.5f;
    [Tooltip("How far the head's light reaches (canvas units).")]
    [Min(0.5f)] public float HeadSize = 10f;

    [Header("End of the reveal")]
    [Tooltip("Fade To Black = picture and lines go to black, then the HUB title fades in. Cross Fade = the frozen picture melts into the HUB.")]
    public RevealEnd EndMode = RevealEnd.FadeToBlack;
    [Tooltip("Fade To Black: seconds for the frozen picture and the lines to go to black.")]
    [Min(0.01f)] public float FadeOut = 0.6f;
    [Tooltip("Fade To Black: shortest time in full black. It stays black longer if the HUB is not ready.")]
    [Min(0f)] public float BlackHold = 0.3f;
    [Tooltip("Fade To Black: seconds for the HUB title to come out of the black.")]
    [Min(0.01f)] public float FadeIn = 0.8f;

    [Header("Timing (seconds)")]
    [Tooltip("Time from Play() to the first line: the camera pull-back of the ceremony (its Title Move Time).")]
    [Min(0f)] public float PullBackTime = 4f;
    [Tooltip("Cross Fade only: once the HUB is ready, the frozen picture (and the lead-in lines) fade to it in this time.")]
    [Min(0.05f)] public float FrozenFadeTime = 0.5f;
    [Tooltip("Cross Fade only: at the end the drawn lines cross-fade into the HUB's own frame.")]
    [Min(0.01f)] public float HandOverTime = 0.15f;
    [Tooltip("Safety: give up waiting for the HUB after this long.")]
    [Min(1f)] public float ReadyTimeout = 8f;

    private bool _playing;
    private AsyncOperation _load;
    private RenderTexture _shot;
    private readonly WaitForEndOfFrame _endOfFrame = new WaitForEndOfFrame();

    private void Awake()
    {
        if (Trace == null || Frozen == null)
            Debug.LogWarning("TitleReveal: Trace or Frozen is not linked, the reveal will only load the HUB.", this);

        if (Frozen != null) Frozen.enabled = false;
        if (Trace != null) Trace.SetTime(0f, 0f, 0f);
    }

    private void OnDestroy()
    {
        if (_shot != null)
        {
            _shot.Release();
            Destroy(_shot);
        }
    }

    [ContextMenu("Test in Play mode: Play")]
    public void Play()
    {
        if (!Application.isPlaying || _playing) return;

        if (!Application.CanStreamedLevelBeLoaded(HubSceneName))
        {
            Debug.LogWarning("TitleReveal: the scene '" + HubSceneName + "' is not in the Build Settings.", this);
            return;
        }

        _playing = true;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        _load = SceneManager.LoadSceneAsync(HubSceneName, LoadSceneMode.Single);
        if (_load != null) _load.allowSceneActivation = false;

        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        // ---- 1) the pull-back (the ceremony moves the camera) ----
        for (float t = 0f; t < PullBackTime; t += Time.deltaTime)
            yield return null;

        // ---- 2) freeze the last picture, plan every line on it ----
        yield return _endOfFrame;
        Camera camera = CameraView.GameCamera();
        Freeze();

        float outerClosed = 0f, end = 0f;
        if (Trace != null) Plan(camera, out outerClosed, out end);

        HubFadeIn.AnnounceLeave();   // the music moves on to the hub track (no white screen)

        if (EndMode == RevealEnd.FadeToBlack)
        {
            yield return EndThroughBlack(outerClosed);
            Destroy(gameObject);
            yield break;
        }

        // ---- 3..5) one clock runs every line ----
        float clock = 0f;
        float fade = 0f;
        float waited = 0f;
        bool switched = false;

        while (clock < end || fade < 1f)
        {
            // the first frames of the new scene are long: slow down instead of jumping
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            clock += dt;

            // 4) the outer frame is closed: switch the scene now, under the frozen picture
            if (!switched && clock >= outerClosed)
            {
                switched = true;
                TitleScreen.RequestTitle(true);
                if (_load != null) _load.allowSceneActivation = true;
            }

            TitleScreen screen = TitleScreen.Current;
            bool ready = screen != null && screen.Ready;
            if (switched && !ready)
            {
                clock = Mathf.Min(clock, outerClosed);   // the lines wait for the HUB (nothing moves, the hitch is hidden)
                waited += dt;
                if (waited > ReadyTimeout) break;
            }
            if (ready) fade = Mathf.Min(1f, fade + dt / FrozenFadeTime);

            if (Frozen != null) Frozen.color = new Color(1f, 1f, 1f, 1f - Smooth(fade));
            if (Trace != null) Trace.SetTime(clock, 1f, 1f - Smooth(fade));
            yield return null;
        }

        // ---- 6) the HUB draws the same frame now: cross-fade into it, then the title ----
        if (Frozen != null) Frozen.enabled = false;
        TitleScreen title = TitleScreen.Current;
        TitleFrame frame = title != null ? title.Frame : null;

        for (float t = 0f; t < HandOverTime; t += Time.unscaledDeltaTime)
        {
            float k = t / HandOverTime;
            if (frame != null) frame.SetLines(1f, 1f, k);
            if (Trace != null) Trace.SetTime(end, 1f - k, 0f);
            yield return null;
        }
        if (frame != null) frame.SetLines(1f, 1f, 1f);
        if (title != null) title.FrameFormed();

        Destroy(gameObject);
    }

    // Outer frame -> black -> the HUB's title out of the black. Only fades: the same with Flashes OFF.
    private IEnumerator EndThroughBlack(float outerClosed)
    {
        // ---- the outer frame draws on and closes ----
        for (float clock = 0f; clock < outerClosed; clock += Step())
        {
            if (Trace != null) Trace.SetTime(clock, 1f, 1f);
            yield return null;
        }

        // ---- the picture (with its grid) and every line go to black ----
        for (float t = 0f; t < FadeOut; t += Step())
        {
            float light = 1f - Smooth(t / FadeOut);
            if (Frozen != null) Frozen.color = new Color(light, light, light, 1f);
            if (Trace != null) Trace.SetTime(outerClosed, light, light);
            yield return null;
        }
        if (Trace != null) Trace.SetTime(outerClosed, 0f, 0f);
        if (Frozen != null)
        {
            Frozen.texture = null;   // a plain black image now
            Frozen.color = Color.black;
            Frozen.enabled = true;
        }
        yield return null;           // one black frame on screen before the hitch of the new scene

        // ---- black: the HUB is switched on behind it ----
        TitleScreen.RequestTitle(true);
        if (_load != null) _load.allowSceneActivation = true;

        float held = 0f;
        while (held < BlackHold || !HubReady())
        {
            held += Step();
            if (held > ReadyTimeout) break;
            yield return null;
        }

        // ---- the title, complete, comes out of the black ----
        TitleScreen title = TitleScreen.Current;
        if (title != null) title.ShowComplete();
        yield return null;

        for (float t = 0f; t < FadeIn; t += Step())
        {
            if (Frozen != null) Frozen.color = new Color(0f, 0f, 0f, 1f - Smooth(t / FadeIn));
            yield return null;
        }
        if (Frozen != null) Frozen.enabled = false;
        if (title != null) title.FrameFormed();   // PRESS START comes next
    }

    private static bool HubReady()
    {
        return TitleScreen.Current != null && TitleScreen.Current.Ready;
    }

    // the first frames of a new scene are long: slow down instead of jumping
    private static float Step()
    {
        return Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
    }

    // ------------------------------------------------------------------
    // THE DRAWING: every line, with the time it starts. Straight, horizontal or vertical, at one speed.
    // ------------------------------------------------------------------
    private void Plan(Camera camera, out float outerClosed, out float end)
    {
        Rect rect = Trace.rectTransform.rect;
        TitleLayout.Frame f = TitleLayout.Read(FrameLayout, rect.height);
        Vector2 c = f.Center;
        Vector2 hs = f.Half;
        Vector2 inner = f.InnerHalf;

        Trace.Begin(FrameLayout);
        Trace.SetHead(HeadGlow, HeadSize);

        // the 2 anchors on screen (canvas units), kept between the top and bottom of the frame
        Vector2 left = OnScreen(camera, StartAnchor, rect, new Vector2(c.x - hs.x - 0.1f * rect.height, c.y));
        Vector2 right = OnScreen(camera, EndAnchor, rect, new Vector2(c.x + hs.x + 0.1f * rect.height, c.y));
        left.y = Mathf.Clamp(left.y, c.y - inner.y + 1f, c.y + inner.y - 1f);
        right.y = Mathf.Clamp(right.y, c.y - inner.y + 1f, c.y + inner.y - 1f);

        // 3) outer frame: from each anchor, horizontal to its side, then up and down around the corners to the middle
        float a = Path(left, c.x - hs.x, c, hs, 0f, TitleTrace.Style.Outer, true);
        float b = Path(right, c.x + hs.x, c, hs, 0f, TitleTrace.Style.Outer, true);
        outerClosed = Mathf.Max(a, b);

        // 5a) inner frame, the same way, from the same heights on its sides
        float start = outerClosed + StepDelay;
        a = Path(new Vector2(c.x - inner.x, left.y), c.x - inner.x, c, inner, start, TitleTrace.Style.Inner, false);
        b = Path(new Vector2(c.x + inner.x, right.y), c.x + inner.x, c, inner, start, TitleTrace.Style.Inner, false);
        float innerClosed = Mathf.Max(a, b);

        // 5b) crosshairs, corner overshoots and their faint extensions, glow dots, ruler ticks: all together
        start = innerClosed + StepDelay;
        end = Details(f, start);
        end = Mathf.Max(end, innerClosed);

        Trace.Build();
        Trace.SetTime(0f, 1f, 1f);
    }

    // One side's lines: anchor -> side (horizontal), then side -> corner -> middle of the edge, up and down.
    private float Path(Vector2 from, float sideX, Vector2 c, Vector2 hs, float start, TitleTrace.Style style, bool lead)
    {
        float speed = Speed;
        Vector2 onSide = new Vector2(sideX, from.y);
        float t = start;
        if (Mathf.Abs(from.x - sideX) > 0.5f) t = Trace.Line(from, onSide, start, speed, style, lead);

        float end = t;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 corner = new Vector2(sideX, c.y + sign * hs.y);
            Vector2 middle = new Vector2(c.x, c.y + sign * hs.y);
            float u = Trace.Line(onSide, corner, t, speed, style);
            end = Mathf.Max(end, Trace.Line(corner, middle, u, speed, style));
        }
        return end;
    }

    // The details of the frame, exactly where the TitleFrame shader draws them
    private float Details(TitleLayout.Frame f, float start)
    {
        float speed = Speed;
        Vector2 c = f.Center;
        Vector2 hs = f.Half;
        Vector2 inner = f.InnerHalf;
        float over = f.Overshoot;
        float ext = f.AxisExtend;
        float end = start;

        // glow dots where the crosshairs cross the frame
        Trace.Dot(c + new Vector2(0f, hs.y), start);
        Trace.Dot(c - new Vector2(0f, hs.y), start);
        Trace.Dot(c + new Vector2(hs.x, 0f), start);
        Trace.Dot(c - new Vector2(hs.x, 0f), start);

        // crosshairs: from the middle of each edge, inward to the centre and outward past the frame
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 top = c + new Vector2(0f, sign * hs.y);
            end = Mathf.Max(end, Trace.Line(top, c, start, speed, TitleTrace.Style.Faint));
            end = Mathf.Max(end, Trace.Line(top, c + new Vector2(0f, sign * (hs.y + ext)), start, speed, TitleTrace.Style.Faint));

            Vector2 side = c + new Vector2(sign * hs.x, 0f);
            end = Mathf.Max(end, Trace.Line(side, c, start, speed, TitleTrace.Style.Faint));
            end = Mathf.Max(end, Trace.Line(side, c + new Vector2(sign * (hs.x + ext), 0f), start, speed, TitleTrace.Style.Faint));
        }

        // every corner: the lines run on past it (overshoot), the outer ones then fade on as faint extensions
        float far = ext * 1.4f;
        for (int sx = -1; sx <= 1; sx += 2)
        for (int sy = -1; sy <= 1; sy += 2)
        {
            Vector2 s = new Vector2(sx, sy);
            Vector2 corner = c + Vector2.Scale(s, hs);
            float h = Trace.Line(corner, corner + new Vector2(sx * over, 0f), start, speed, TitleTrace.Style.Outer);
            float v = Trace.Line(corner, corner + new Vector2(0f, sy * over), start, speed, TitleTrace.Style.Outer);
            end = Mathf.Max(end, Trace.Line(corner + new Vector2(sx * over, 0f), corner + new Vector2(sx * far, 0f), h, speed, TitleTrace.Style.Faint));
            end = Mathf.Max(end, Trace.Line(corner + new Vector2(0f, sy * over), corner + new Vector2(0f, sy * far), v, speed, TitleTrace.Style.Faint));

            Vector2 innerCorner = c + Vector2.Scale(s, inner);
            end = Mathf.Max(end, Trace.Line(innerCorner, innerCorner + new Vector2(sx * over * 0.6f, 0f), start, speed, TitleTrace.Style.Inner));
            end = Mathf.Max(end, Trace.Line(innerCorner, innerCorner + new Vector2(0f, sy * over * 0.6f), start, speed, TitleTrace.Style.Inner));
        }

        // ruler ticks: they appear from the middle of each rail outward, at the same speed
        float rail = inner.y - f.TickGap;
        float railSide = inner.x - f.TickGap;
        end = Mathf.Max(end, Ticks(c + new Vector2(0f, rail), Vector2.right, Vector2.down, 0.75f * inner.x, f, start));
        end = Mathf.Max(end, Ticks(c - new Vector2(0f, rail), Vector2.right, Vector2.up, 0.75f * inner.x, f, start));
        end = Mathf.Max(end, Ticks(c - new Vector2(railSide, 0f), Vector2.up, Vector2.right, inner.y / 3f, f, start));
        end = Mathf.Max(end, Ticks(c + new Vector2(railSide, 0f), Vector2.up, Vector2.left, inner.y / 3f, f, start));
        return end;
    }

    // One ruler: ticks every TickStep along "along" (both ways from "middle"), hanging into the frame along "into"
    private float Ticks(Vector2 middle, Vector2 along, Vector2 into, float halfLength, TitleLayout.Frame f, float start)
    {
        int count = Mathf.FloorToInt(halfLength / f.TickStep);
        float end = start;
        for (int k = -count; k <= count; k++)
        {
            float length = f.TickLength * (k % 5 == 0 ? 1.9f : 1f);
            Vector2 foot = middle + along * (k * f.TickStep);
            float begin = start + Mathf.Abs(k * f.TickStep) / Speed;
            end = Mathf.Max(end, Trace.Line(foot, foot + into * length, begin, Speed, TitleTrace.Style.Tick));
        }
        return end;
    }

    // A world point on the frozen picture, in canvas units from the middle of the screen
    private static Vector2 OnScreen(Camera camera, Transform anchor, Rect rect, Vector2 fallback)
    {
        if (camera == null || anchor == null) return fallback;

        Vector3 viewport = camera.WorldToViewportPoint(anchor.position);
        if (viewport.z <= 0f) return fallback;

        Vector2 p = new Vector2((viewport.x - 0.5f) * rect.width, (viewport.y - 0.5f) * rect.height);
        p.x = Mathf.Clamp(p.x, rect.xMin, rect.xMax);
        return p;
    }

    // The picture on screen right now, shown full screen
    private void Freeze()
    {
        if (Frozen == null) return;

        _shot = new RenderTexture(Mathf.Max(Screen.width, 1), Mathf.Max(Screen.height, 1), 0, RenderTextureFormat.ARGB32);
        ScreenCapture.CaptureScreenshotIntoRenderTexture(_shot);

        Frozen.texture = _shot;
        // on DirectX / Vulkan / Metal the captured picture is upside down
        Frozen.uvRect = SystemInfo.graphicsUVStartsAtTop ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f);
        Frozen.color = Color.white;
        Frozen.enabled = true;
    }

    private static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }
}
