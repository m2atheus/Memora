using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>Animates and destroys a single decorative image.</summary>
    public sealed class TransientEffect : MonoBehaviour
    {
        private enum Kind { Burst, Ring }
        private Kind kind;
        private Vector2 velocity;
        private float spin, lifetime, age;
        private Image image;
        private Color baseColor;
        private Vector3 baseScale;

        public void Burst(Vector2 initialVelocity, float spinDegrees, float seconds)
        {
            kind = Kind.Burst; velocity = initialVelocity; spin = spinDegrees; lifetime = seconds; Init();
        }
        public void Ring(float seconds) { kind = Kind.Ring; lifetime = seconds; Init(); }

        private void Init()
        {
            image = GetComponent<Image>();
            baseColor = image.color;
            baseScale = transform.localScale;
        }

        private void Update()
        {
            age += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(age / lifetime);
            var rect = (RectTransform)transform;
            if (kind == Kind.Burst)
            {
                velocity += Vector2.down * 260f * Time.unscaledDeltaTime;
                rect.anchoredPosition += velocity * Time.unscaledDeltaTime;
                rect.localRotation = Quaternion.Euler(0f, 0f, spin * age);
                transform.localScale = baseScale * (t < .2f ? UIMotion.EaseOutBack(t / .2f) : 1f - .4f * t);
                image.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * (1f - UIMotion.EaseInCubic(t)));
            }
            else
            {
                transform.localScale = baseScale * Mathf.Lerp(.55f, 1.35f, UIMotion.EaseOutCubic(t));
                image.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * (1f - t));
            }
            if (age >= lifetime) Destroy(gameObject);
        }
    }
}
