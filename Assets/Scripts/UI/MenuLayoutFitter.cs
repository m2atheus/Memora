using UnityEngine;

namespace Memora.UI
{
    /// <summary>Keeps the complete composition inside narrow and ultrawide windows.</summary>
    [DisallowMultipleComponent]
    public sealed class MenuLayoutFitter : MonoBehaviour
    {
        [SerializeField] private RectTransform content;
        [SerializeField] private Vector2 designSize = new Vector2(1640f, 900f);
        [SerializeField] private float margin = 36f;
        private void OnEnable() => Refresh();
        private void OnRectTransformDimensionsChange() => Refresh();
        // CanvasScaler can change the canvas after the dimensions callback during a resize.
        private void LateUpdate() => Refresh();
        public void Refresh()
        {
            if (content == null || !(transform is RectTransform rect)) return;
            float scale = Mathf.Min(1f, Mathf.Min((rect.rect.width - margin * 2f) / designSize.x,
                (rect.rect.height - margin * 2f) / designSize.y));
            float fittedScale = Mathf.Max(0.01f, scale);
            if (!Mathf.Approximately(content.localScale.x, fittedScale))
                content.localScale = Vector3.one * fittedScale;
        }
    }
}
