using UnityEngine;

namespace Memora.UI
{
    /// <summary>Very gentle idle float (a few pixels) with an optional tiny "breath" scale.</summary>
    [DisallowMultipleComponent]
    public sealed class IdleFloat : MonoBehaviour
    {
        [SerializeField] private float amplitude = 6f;
        [SerializeField] private float period = 4.2f;
        [SerializeField] private float breath = .01f;
        private Vector2 basePosition;
        private bool hasBase;

        public void Configure(float pixels, float seconds, float scale)
        {
            amplitude = pixels; period = seconds; breath = scale;
            ResetBase();
        }

        /// <summary>Call after moving the element so it floats around its new resting position.</summary>
        public void ResetBase()
        {
            basePosition = ((RectTransform)transform).anchoredPosition;
            hasBase = true;
        }

        private void OnEnable() { if (!hasBase) ResetBase(); }

        private void Update()
        {
            float wave = Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / period);
            ((RectTransform)transform).anchoredPosition = basePosition + Vector2.up * wave * amplitude;
            if (breath > 0f) transform.localScale = Vector3.one * (1f + breath * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / (period * 1.3f)));
        }
    }
}
