using UnityEngine;
using UnityEngine.UI;

// Colours a UI image from left to right (the charge bar: orange to yellow). The colour at a place of the bar
// never changes while it fills up. Power Card sets both colours from the power's data.
[RequireComponent(typeof(Graphic))]
public class PowerCardBarGradient : BaseMeshEffect
{
    public Color Left = Color.white;
    public Color Right = Color.white;

    public void Set(Color left, Color right)
    {
        Left = left;
        Right = right;
        if (graphic != null) graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper helper)
    {
        if (!IsActive()) return;

        Rect rect = graphic.rectTransform.rect;
        UIVertex vertex = default;

        for (int i = 0; i < helper.currentVertCount; i++)
        {
            helper.PopulateUIVertex(ref vertex, i);
            float t = Mathf.InverseLerp(rect.xMin, rect.xMax, vertex.position.x);
            Color colour = Color.Lerp(Left, Right, t);
            colour.a *= graphic.color.a;
            vertex.color = colour;
            helper.SetUIVertex(vertex, i);
        }
    }
}
