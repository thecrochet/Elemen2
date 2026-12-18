using TMPro;
using UnityEngine;

// The boot-up of the Power Card: things appear one after the other, like an old computer starting.
// Put it on an object that is switched on when the show starts (the Card, a diagram rig): it plays by itself.
// Each line of "Steps" says WHAT appears, WHEN and HOW. Unscaled time (works while the game is frozen).
public class PowerCardBoot : MonoBehaviour
{
    // Fade         = fades in (a Canvas Group, or a text)
    // Type         = a text typed letter by letter
    // Stretch      = a line that stretches from its pivot
    // ChildrenFade = every child fades in, one after the other (each child needs a Canvas Group)
    public enum Style { Fade, Type, Stretch, ChildrenFade }

    [System.Serializable]
    public struct Step
    {
        public GameObject Target;

        [Tooltip("Seconds after the card opens")]
        [Min(0f)] public float Delay;

        [Min(0.01f)] public float Duration;

        [Tooltip("Fade = Canvas Group or text. Type = letter by letter. Stretch = a line grows from its pivot. "
            + "Children Fade = every child, one after the other")]
        public Style How;
    }

    public Step[] Steps;

    [Tooltip("How much things blink while they fade in (0 = a clean fade)")]
    [Range(0f, 1f)] public float Blink = 0.4f;

    [Tooltip("Children Fade: seconds between one child and the next")]
    [Min(0f)] public float ChildDelay = 0.12f;

    private CanvasGroup[] _groups;
    private CanvasGroup[][] _children;
    private TMP_Text[] _texts;
    private int[] _letters;
    private bool[] _done;
    private float _time;
    private int _left;

    private void OnEnable()
    {
        int count = Steps != null ? Steps.Length : 0;

        if (_groups == null || _groups.Length != count)
        {
            _groups = new CanvasGroup[count];
            _children = new CanvasGroup[count][];
            _texts = new TMP_Text[count];
            _letters = new int[count];
            _done = new bool[count];
        }

        _time = 0f;
        _left = count;

        for (int i = 0; i < count; i++)
        {
            GameObject target = Steps[i].Target;
            _done[i] = target == null;
            if (target == null)
            {
                _left--;
                continue;
            }

            _groups[i] = target.GetComponent<CanvasGroup>();
            _texts[i] = target.GetComponent<TMP_Text>();
            _letters[i] = _texts[i] != null && _texts[i].text != null ? _texts[i].text.Length : 0;

            // the children change from one card to the next (status rows), so they are found again at each opening
            if (Steps[i].How == Style.ChildrenFade)
            {
                _children[i] = new CanvasGroup[target.transform.childCount];
                for (int c = 0; c < _children[i].Length; c++)
                    _children[i][c] = target.transform.GetChild(c).GetComponent<CanvasGroup>();
            }

            Apply(i, 0f);
        }
    }

    // never leave something half hidden
    private void OnDisable()
    {
        if (_done == null) return;

        for (int i = 0; i < _done.Length; i++)
            if (!_done[i]) Apply(i, 1000f);
    }

    private void Update()
    {
        if (_left <= 0) return;

        _time += Time.unscaledDeltaTime;

        for (int i = 0; i < Steps.Length; i++)
        {
            if (_done[i]) continue;

            float since = _time - Steps[i].Delay;
            if (since < 0f) continue;

            Apply(i, since);

            float length = Steps[i].Duration;
            if (Steps[i].How == Style.ChildrenFade) length += _children[i].Length * ChildDelay;
            if (since < length) continue;

            _done[i] = true;
            _left--;
        }
    }

    // "since" = seconds since this step started
    private void Apply(int i, float since)
    {
        float duration = Mathf.Max(0.01f, Steps[i].Duration);
        float t = Mathf.Clamp01(since / duration);

        switch (Steps[i].How)
        {
            case Style.Type:
                if (_texts[i] != null)
                    _texts[i].maxVisibleCharacters = t >= 1f ? 99999 : (int)(_letters[i] * t);
                break;

            case Style.Stretch:
                Transform line = Steps[i].Target.transform;
                Vector3 scale = line.localScale;
                scale.x = 1f - (1f - t) * (1f - t);
                line.localScale = scale;
                break;

            case Style.ChildrenFade:
                for (int c = 0; c < _children[i].Length; c++)
                    if (_children[i][c] != null)
                        _children[i][c].alpha = Fade(Mathf.Clamp01((since - c * ChildDelay) / duration));
                break;

            default:
                if (_groups[i] != null) _groups[i].alpha = Fade(t);
                else if (_texts[i] != null) _texts[i].alpha = Fade(t);
                break;
        }
    }

    // a fade that blinks a little, like a tube warming up
    private float Fade(float t)
    {
        if (t <= 0f || t >= 1f) return t;
        return t * (1f - Blink * Mathf.PingPong(t * 7f, 1f));
    }
}
