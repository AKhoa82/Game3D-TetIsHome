using UnityEngine;
using UnityEngine.UI;

/// <summary>Smooth loading-screen shade using UI vertex colours, without a texture asset.</summary>
[DisallowMultipleComponent]
public sealed class LoadingScreenGradient : BaseMeshEffect
{
    [SerializeField] private Color bottom = new Color(0.055f, 0.019f, 0.014f, 0.94f);
    [SerializeField] private Color top = new Color(0.055f, 0.019f, 0.014f, 0f);

    public void Configure(Color bottomColor, Color topColor)
    {
        bottom = bottomColor; top = topColor;
        if (graphic != null) graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper vertices)
    {
        if (!IsActive() || vertices.currentVertCount == 0) return;
        var vertex = new UIVertex();
        float min = float.PositiveInfinity, max = float.NegativeInfinity;
        for (int i = 0; i < vertices.currentVertCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            min = Mathf.Min(min, vertex.position.y); max = Mathf.Max(max, vertex.position.y);
        }
        for (int i = 0; i < vertices.currentVertCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            vertex.color = (Color)vertex.color * Color.Lerp(bottom, top, Mathf.InverseLerp(min, max, vertex.position.y));
            vertices.SetUIVertex(vertex, i);
        }
    }
}
