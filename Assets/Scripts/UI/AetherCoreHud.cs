using UnityEngine;
using UnityEngine.UI;

// The Aether power in the CENTRE of the power diamond (NeonPowerCross): a dot in a ring, drawn by code.
//
//   never found yet -> nothing at all (it is a surprise)
//                      (and nothing in the levels where the power does not exist)
//   found           -> purple = a charge is ready, grey dashes = no charge
//   during a rewind -> white, with the 5 colours around it
//
// It fades with the diamond, because it is a child of it. Built by Elemento > UI > Build Aether Rewind.
[RequireComponent(typeof(CanvasRenderer))]
public class AetherCoreHud : MaskableGraphic
{
    [Header("Look")]
    public float RingRadius = 12f;
    public float RingWidth = 1.8f;
    public float DotRadius = 5f;
    public Color SpentColor = new Color(0.35f, 0.4f, 0.52f, 0.9f);

    [Header("During a rewind")]
    public Color LiveColor = Color.white;
    public float LiveRadius = 16.5f;
    public Color[] LiveColors =
    {
        new Color(1f, 0.77f, 0.24f), new Color(1f, 0.35f, 0.16f), new Color(0.31f, 0.82f, 0.35f),
        new Color(0.89f, 0.97f, 1f), new Color(0.23f, 0.63f, 1f)
    };

    [Header("Pop when the charge comes")]
    public float PopSize = 0.35f;
    public float PopTime = 0.18f;

    private const int Hidden = 0, Spent = 1, Ready = 2, Live = 3;
    private int _state = Hidden;
    private float _pop;
    private bool _seen;      // it held a charge in this level: keep showing its place

    private void Update()
    {
        if (!Application.isPlaying) return;

        int state = ReadState();

        if (state != _state)
        {
            if (state == Ready) _pop = 1f;
            _state = state;
            SetVerticesDirty();   // drawn again only when something changed
        }

        if (_pop <= 0f) return;

        _pop = Mathf.MoveTowards(_pop, 0f, Time.unscaledDeltaTime / Mathf.Max(PopTime, 0.01f));
        rectTransform.localScale = Vector3.one * (1f + PopSize * _pop);
    }

    private int ReadState()
    {
        AetherRewind rewind = AetherRewind.Instance;
        if (rewind == null) return Hidden;

        if (rewind.Current == AetherRewind.Phase.Rewinding) return Live;

        if (rewind.Player.AetherCharges > 0)
        {
            _seen = true;
            return Ready;
        }

        return _seen || (rewind.WorksHere && AetherRewind.Found) ? Spent : Hidden;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();

        // in the Editor it shows its "ready" look, so you can place it
        int state = Application.isPlaying ? _state : Ready;
        if (state == Hidden) return;

        Vector2 center = rectTransform.rect.center;

        if (state == Spent)
        {
            for (int i = 0; i < 10; i++)
                AetherPathGraphic.Arc(mesh, center, RingRadius, RingWidth, i * 36f, i * 36f + 14f, SpentColor);

            AetherPathGraphic.Disc(mesh, center, DotRadius * 0.5f, SpentColor, SpentColor.a);
            return;
        }

        Color main = state == Live ? LiveColor : color;
        Color glow = main;
        glow.a *= 0.35f;

        AetherPathGraphic.Disc(mesh, center, RingRadius * 1.5f, glow, 0f);
        AetherPathGraphic.Arc(mesh, center, RingRadius, RingWidth, 0f, 360f, main);
        AetherPathGraphic.Disc(mesh, center, DotRadius, main, main.a);

        if (state != Live) return;

        float step = 360f / Mathf.Max(LiveColors.Length, 1);
        for (int i = 0; i < LiveColors.Length; i++)
            AetherPathGraphic.Arc(mesh, center, LiveRadius, 2.6f, 90f + i * step - step * 0.38f, 90f + i * step + step * 0.38f, LiveColors[i]);
    }
}
