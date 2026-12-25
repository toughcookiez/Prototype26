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
    }
}
