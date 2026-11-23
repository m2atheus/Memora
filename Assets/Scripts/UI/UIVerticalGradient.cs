using UnityEngine;
using UnityEngine.UI;

namespace Memora.UI
{
    /// <summary>
    /// Vertical colour gradient on any UI Graphic: each vertex gets the colour of its height between
    /// <see cref="Bottom"/> and <see cref="Top"/> (multiplied by the vertex's own colour). With a white sprite it gives
    /// an exact two-colour gradient that keeps the hue (unlike tinting a grey-shaded sprite, which muddies yellow and
    /// orange). The Graphic's colour and a Button's colour tint still apply on top.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Graphic))]
    public sealed class UIVerticalGradient : BaseMeshEffect
    {
        [SerializeField] private Color top = Color.white;
        [SerializeField] private Color bottom = Color.white;

        public Color Top => top;
        public Color Bottom => bottom;

        public void SetColors(Color topColor, Color bottomColor)
        {
            top = topColor; bottom = bottomColor;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount == 0) return;
            var vertex = new UIVertex();
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                min = Mathf.Min(min, vertex.position.y);
                max = Mathf.Max(max, vertex.position.y);
            }
            float height = Mathf.Max(.0001f, max - min);
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                Color shade = Color.Lerp(bottom, top, (vertex.position.y - min) / height);
                vertex.color = shade * (Color)vertex.color;
                mesh.SetUIVertex(vertex, i);
            }
        }
    }
}
