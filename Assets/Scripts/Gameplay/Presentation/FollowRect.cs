using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>Keeps a sibling layer aligned with another rect (position, size and fitter scale).</summary>
    [DisallowMultipleComponent]
    public sealed class FollowRect : MonoBehaviour
    {
        [SerializeField] private RectTransform target;
        public void Follow(RectTransform source) { target = source; LateUpdate(); }
        private void LateUpdate()
        {
            if (target == null || !(transform is RectTransform rect)) return;
            if (rect.localScale != target.localScale) rect.localScale = target.localScale;
            if (rect.anchoredPosition != target.anchoredPosition) rect.anchoredPosition = target.anchoredPosition;
            if (rect.sizeDelta != target.sizeDelta) rect.sizeDelta = target.sizeDelta;
        }
    }
}
