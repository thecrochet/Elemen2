using UnityEngine;

// A solid panel that carries the ball. One object for floor, ceiling and walls:
//   Direction Right / Left = floor or ceiling (the ceiling needs flipped gravity)
//   Direction Up / Down    = wall: jump against it while pushing into it and the ball STICKS to it and is carried.
//                            It lets go when you jump (wall jump), push away, land, or reach the end of the wall.
//
// The belt ADDS its speed to yours: you can walk against it, but it is hard when Speed is close to your walk speed (11).
// Change Size, never the scale, and do not rotate the object.
[DisallowMultipleComponent]
[RequireComponent(typeof(NeonBlock))]
public class ConveyorPanel : MonoBehaviour
{
    public enum BeltDirection
    {
        Right,
        Left,
        Up,
        Down
    }

    public BeltDirection Direction = BeltDirection.Right;

    // units per second
    public float Speed = 7f;

    // width and height in world units (rounded to half units)
    public Vector2 Size = new Vector2(6f, 1f);

    // how fast the belt brings you to its speed
    public float Grip = 60f;

    // seconds you keep the belt speed in the air after leaving it
    public float KeepTime = 0.4f;

    // WALLS (Up / Down) ONLY -------------------------------------------------

    // units per second: the small push into the wall that keeps the ball touching it while it is carried
    public float WallPress = 2f;

    // units per second: at the top of an UP wall the ball hops over the edge so it lands on top (0 = no hop)
    public float LedgeHop = 6f;

    // On = pushing away from the wall lets go. Off = only jumping, landing or the end of the wall lets go.
    public bool PushAwayLetsGo = true;

    // the arrows on the front face (filled by the menu)
    public Transform Arrows;

    public Vector3 Velocity => DirectionVector * Speed;

    private Vector3 DirectionVector
    {
        get
        {
            switch (Direction)
            {
                case BeltDirection.Left: return Vector3.left;
                case BeltDirection.Up: return Vector3.up;
                case BeltDirection.Down: return Vector3.down;
                default: return Vector3.right;
            }
        }
    }

    private void Awake()
    {
        Apply();
    }

    private void OnValidate()
    {
        Apply();
    }

    public void Apply()
    {
        Size = new Vector2(Mathf.Max(0.5f, Mathf.Round(Size.x * 2f) / 2f),
                           Mathf.Max(0.5f, Mathf.Round(Size.y * 2f) / 2f));

        if (TryGetComponent(out NeonBlock block))
        {
            block.Anchor = NeonBlock.AnchorType.Center;
            block.CellSize = 0.5f;
            block.Size = new Vector3Int(Mathf.RoundToInt(Size.x * 2f), Mathf.RoundToInt(Size.y * 2f), 4);
            block.Apply();
        }

        if (Arrows == null) return;

        Vector3 d = DirectionVector;
        bool vertical = Mathf.Abs(d.y) > 0.5f;

        Arrows.localPosition = new Vector3(0f, 0f, -1.02f);   // just in front of the block
        Arrows.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        Arrows.localScale = vertical ? new Vector3(Size.y, Size.x, 1f) : new Vector3(Size.x, Size.y, 1f);
    }
}
