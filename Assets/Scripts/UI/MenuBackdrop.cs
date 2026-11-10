using UnityEngine;
using UnityEngine.UI;

namespace Memora.UI
{
    /// <summary>Resolution independent navy vignette behind the illustrated menu.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MenuBackdrop : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            const int columns = 24, rows = 16;
            Color edge = new Color32(18, 30, 45, 255);
            Color center = new Color32(40, 64, 82, 255);
            for (int y = 0; y <= rows; y++)
                for (int x = 0; x <= columns; x++)
                {
                    float u = (float)x / columns, v = (float)y / rows;
                    float distance = new Vector2((u - .5f) * 1.55f, (v - .48f) * 1.15f).magnitude;
                    Color shade = Color.Lerp(center, edge, Mathf.SmoothStep(0f, 1f, distance));
                    mesh.AddVert(new Vector3(rect.xMin + u * rect.width, rect.yMin + v * rect.height), shade * color, new Vector2(u, v));
                }
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < columns; x++)
                {
                    int i = y * (columns + 1) + x;
                    mesh.AddTriangle(i, i + columns + 1, i + 1);
                    mesh.AddTriangle(i + 1, i + columns + 1, i + columns + 2);
                }
        }
    }
}
