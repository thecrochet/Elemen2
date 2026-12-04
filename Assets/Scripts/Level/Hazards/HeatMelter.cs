using System.Collections.Generic;
using UnityEngine;

// Makes the scenery melt (shrink and sink) as the heat wave passes over it.
//
// ONE component for the whole level: put it on any object and drag your geometry folders into "Roots".
// It only changes the PICTURE of each Neon Block (its Visual child). Colliders are not touched,
// and nothing needs saving: when the wave goes back after a death, the pictures come back by themselves.
//
// Breakable and crumbling blocks are skipped on purpose: they manage their own picture.
public class HeatMelter : MonoBehaviour
{
    // the parents of the blocks that can melt
    public Transform[] Roots;

    // the wave travels this many units from "starts melting" to "gone"
    [Min(0.1f)] public float MeltDistance = 6f;

    // how far the picture drops while it melts
    public float SinkDepth = 2f;

    private struct Piece
    {
        public Transform Visual;
        public Vector3 Position;
        public Vector3 Scale;
        public float RightX;
        public float Melt;
    }

    private readonly List<Piece> _pieces = new List<Piece>();

    private void Start()
    {
        foreach (Transform root in Roots)
        {
            if (root == null) continue;

            foreach (NeonBlock block in root.GetComponentsInChildren<NeonBlock>())
            {
                if (block.Visual == null) continue;
                if (block.GetComponent<DestructibleObject>() != null) continue;
                if (block.GetComponent<CrumblingBlock>() != null) continue;

                _pieces.Add(new Piece
                {
                    Visual = block.Visual,
                    Position = block.Visual.localPosition,
                    Scale = block.Visual.localScale,
                    RightX = block.GetComponent<BoxCollider>().bounds.max.x
                });
            }
        }
    }

    private void LateUpdate()
    {
        HeatWave wave = HeatWave.Instance;
        if (wave == null) return;

        for (int i = 0; i < _pieces.Count; i++)
        {
            Piece piece = _pieces[i];

            // 0 = solid, 1 = gone. It starts when the front passes the block's right edge.
            float melt = Mathf.Clamp01((wave.FrontX - piece.RightX) / MeltDistance);
            if (Mathf.Approximately(melt, piece.Melt)) continue;

            piece.Visual.localScale = new Vector3(piece.Scale.x, piece.Scale.y * (1f - melt), piece.Scale.z);
            piece.Visual.localPosition = piece.Position + Vector3.down * (SinkDepth * melt);

            piece.Melt = melt;
            _pieces[i] = piece;
        }
    }
}
