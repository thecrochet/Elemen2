using UnityEngine;

// The missing pieces of ONE big ball of the skin shop, while its skin is not bought: the dark holes, and the squares that came loose.
// They are children of the ball, so they roll and spin with it. ShopStage has one for each of its two balls and drives it.
//   holes = one dark mesh a hair above the ball (ShopPieces.shader). The slow blinking is in the shader.
//   loose squares = 4 small meshes in the material of the skin, a little bigger than the ball.
//   The skins are computed in the space of the ball, so their pattern stays right.
public class ShopFlaws
{
    private const int HolesOrder = 1;    // after the ball...
    private const int LooseOrder = 2;    // ...then the squares above the holes

    private static readonly int ClockId = Shader.PropertyToID("_Clock");
    private static readonly int BlinkId = Shader.PropertyToID("_Blink");
    private static readonly int BlinkSpeedId = Shader.PropertyToID("_BlinkSpeed");

    private readonly Transform _holes;
    private readonly MeshFilter _holesMesh;
    private readonly MeshRenderer _holesLook;
    private readonly Transform[] _loose = new Transform[ShopCells.LooseGroups];
    private readonly MeshFilter[] _looseMesh = new MeshFilter[ShopCells.LooseGroups];
    private readonly MeshRenderer[] _looseLook = new MeshRenderer[ShopCells.LooseGroups];

    public ShopCells Cells { get; private set; }   // null = the ball is whole
    // how far each group floats now: 1 = on the ball
    public Vector4 Float { get; private set; } = Vector4.one;

    public ShopFlaws(Transform ball, Material pieces)
    {
        _holes = Make("Holes", ball, out _holesMesh, out _holesLook);
        _holesLook.sharedMaterial = pieces;
        for (int i = 0; i < _loose.Length; i++) _loose[i] = Make("Loose_" + (i + 1), ball, out _looseMesh[i], out _looseLook[i]);
        Dress(null, null);
    }

    private static Transform Make(string name, Transform ball, out MeshFilter mesh, out MeshRenderer look)
    {
        GameObject part = new GameObject(name) { layer = ball.gameObject.layer };
        part.transform.SetParent(ball, false);
        mesh = part.AddComponent<MeshFilter>();
        look = part.AddComponent<MeshRenderer>();
        look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        look.receiveShadows = false;
        look.enabled = false;
        return part.transform;
    }

    // cells = null: a whole ball
    public void Dress(ShopCells cells, Material look)
    {
        Cells = cells;
        bool on = cells != null && look != null;
        _holesLook.enabled = on;
        _holesLook.sortingOrder = HolesOrder;
        if (on) _holesMesh.sharedMesh = cells.Holes;

        for (int i = 0; i < _loose.Length; i++)
        {
            _looseLook[i].enabled = on;
            _looseLook[i].sortingOrder = LooseOrder;
            if (!on) continue;
            _looseMesh[i].sharedMesh = cells.Loose[i];
            _looseLook[i].sharedMaterial = look;
        }
    }

    // a purchase: the pieces take the place of the ball. The holes stay a little longer, above the dark room
    public void Hide(bool loose, bool holes, int holesOrder)
    {
        _holesLook.forceRenderingOff = holes;
        _holesLook.sortingOrder = holesOrder > 0 ? holesOrder : HolesOrder;
        foreach (MeshRenderer look in _looseLook) look.forceRenderingOff = loose;
    }

    // glitch = degrees, 0 = calm. beat = another number at each jump
    public void Move(float clock, float near, float far, float wave, float glitch, int beat)
    {
        if (Cells == null) return;

        Float = new Vector4(
            1f + near * (1f + wave * Mathf.Sin(clock * 1.3f)),
            1f + near * 1.5f * (1f + wave * Mathf.Sin(clock * 1.7f + 2f)),
            1f + far * (1f + wave * 0.5f * Mathf.Sin(clock * 0.9f + 4f)),
            1f + far * 1.45f * (1f + wave * 0.5f * Mathf.Sin(clock * 1.1f + 1f)));

        for (int i = 0; i < _loose.Length; i++)
        {
            _loose[i].localScale = Vector3.one * Float[i];
            _loose[i].localRotation = glitch > 0f ? Jump(beat * 7 + i, glitch) : Quaternion.identity;
        }
        _holes.localRotation = glitch > 0f ? Jump(beat * 7 + 5, glitch) : Quaternion.identity;
    }

    private static Quaternion Jump(int number, float degrees)
    {
        return Quaternion.Euler(
            Mathf.Sin(number * 12.9f) * degrees * 0.5f,
            (Mathf.Sin(number * 78.2f) > 0f ? 1f : -1f) * degrees,
            Mathf.Sin(number * 37.7f) * degrees * 0.5f);
    }

    // skin = the block of the ball itself (its clock)
    public void SendClock(MaterialPropertyBlock skin, MaterialPropertyBlock holes, float clock, float blink, float blinkSpeed)
    {
        if (Cells == null) return;
        foreach (MeshRenderer look in _looseLook) look.SetPropertyBlock(skin);
        holes.Clear();
        holes.SetFloat(ClockId, clock);
        holes.SetFloat(BlinkId, blink);
        holes.SetFloat(BlinkSpeedId, blinkSpeed);
        _holesLook.SetPropertyBlock(holes);
    }
}
