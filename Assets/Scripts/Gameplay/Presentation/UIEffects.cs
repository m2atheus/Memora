using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>Short-lived, self-destroying UI effects: celebration sparkles and landing rings.</summary>
    public static class UIEffects
    {
        /// <summary>Stars that burst gently from <paramref name="local"/> (in <paramref name="parent"/> space) and fade out.</summary>
        public static void Sparkles(RectTransform parent, Vector2 local, Sprite sprite, int count = 8, float size = 34f, float spread = 150f)
        {
            if (parent == null) return;
            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f + Random.Range(-.25f, .25f);
                var velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * .8f + .45f) * spread * Random.Range(.75f, 1.15f);
                Image image = Create(parent, "Sparkle", sprite != null ? sprite : ProceduralSprites.Circle, local, Vector2.one * size * Random.Range(.7f, 1.1f));
                if (sprite == null) image.color = new Color(1f, .86f, .3f, 1f);
                image.gameObject.AddComponent<TransientEffect>().Burst(velocity, Random.Range(-180f, 180f), Random.Range(.7f, .95f));
            }
        }

        /// <summary>Soft ring that expands from a piece's base when it lands.</summary>
        public static void LandingRing(RectTransform parent, Vector2 local, float width, Color color)
        {
            if (parent == null) return;
            Image image = Create(parent, "LandingRing", ProceduralSprites.Ring, local, new Vector2(width, width * .42f));
            image.color = color;
            image.gameObject.AddComponent<TransientEffect>().Ring(.45f);
        }

        private static Image Create(RectTransform parent, string name, Sprite sprite, Vector2 local, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.anchoredPosition = local;
            rect.sizeDelta = size;
            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }
    }
}
