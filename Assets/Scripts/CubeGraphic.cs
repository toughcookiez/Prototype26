using UnityEngine;
using UnityEngine.UI;

/// A UI graphic that draws whatever mesh its owner builds (UI normally only draws rectangles; the Qubit splash needs a rolling cube).
/// Its own file, so Unity can find the script when it is added at runtime.
[RequireComponent(typeof(CanvasRenderer))]
public class CubeGraphic : MaskableGraphic
{
    public System.Action<VertexHelper> populate;
    public Texture texture;

    public override Texture mainTexture => texture != null ? texture : base.mainTexture;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        populate?.Invoke(vh);

        // Apply this graphic's own colour (the fade) on top of the colours the owner chose
        Color32 tint = color;
        if (tint.r == 255 && tint.g == 255 && tint.b == 255 && tint.a == 255) return;
        var v = new UIVertex();
        for (int i = 0; i < vh.currentVertCount; i++)
        {
            vh.PopulateUIVertex(ref v, i);
            v.color = new Color32((byte)(v.color.r * tint.r / 255), (byte)(v.color.g * tint.g / 255), (byte)(v.color.b * tint.b / 255), (byte)(v.color.a * tint.a / 255));
            vh.SetUIVertex(v, i);
        }
    }
}
