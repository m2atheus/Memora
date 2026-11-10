using UnityEngine;
using UnityEngine.UI;

namespace Memora.UI
{
    /// <summary>Native UI geometry for the illustrative memory cards; no downloaded artwork.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MenuSymbol : MaskableGraphic
    {
        public enum SymbolKind { Star, Heart, Circle }
        [SerializeField] private SymbolKind kind;

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            Rect rect = GetPixelAdjustedRect();
            Vector2 center = rect.center;
            helper.AddVert(center, color, Vector2.zero);
            int count = kind == SymbolKind.Star ? 10 : 64;
            float radius = Mathf.Min(rect.width, rect.height) * 0.48f;
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count;
                Vector2 point;
                if (kind == SymbolKind.Heart)
                {
                    float x = 16f * Mathf.Pow(Mathf.Sin(angle), 3f);
                    float y = 13f * Mathf.Cos(angle) - 5f * Mathf.Cos(2f * angle)
                        - 2f * Mathf.Cos(3f * angle) - Mathf.Cos(4f * angle);
                    point = center + new Vector2(x, y + 2f) * radius / 17f;
                }
                else
                {
                    float r = kind == SymbolKind.Star && i % 2 == 1 ? radius * 0.46f : radius;
                    point = center + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * r;
                }
                helper.AddVert(point, color, Vector2.zero);
            }
            for (int i = 0; i < count; i++) helper.AddTriangle(0, i + 1, (i + 1) % count + 1);
        }
    }
}
