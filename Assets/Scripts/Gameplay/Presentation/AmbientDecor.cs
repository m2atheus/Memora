using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>
    /// Very subtle life behind the menus and the board: whole clouds drifting slowly in two depth layers and a few
    /// twinkling stars. Clouds always enter and leave completely off-screen (with a margin), never popping in or
    /// showing a cut edge. Purely decorative, never interactive.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AmbientDecor : MonoBehaviour
    {
        private const float EdgeMargin = 80f;
        private struct Drifter { public RectTransform rect; public float speed, baseY, phase, start; }
        private bool placed;
        private struct Twinkle { public Image image; public float phase, speed; }
        private readonly List<Drifter> clouds = new List<Drifter>();
        private readonly List<Twinkle> stars = new List<Twinkle>();
        private System.Func<bool> isRunning;

        public void Build(GameplayTheme theme, System.Func<bool> running)
        {
            isRunning = running;
            // Far layer: smaller, slightly blue and slower (parallax). Near layer: white and a little faster.
            // x is the starting fraction of the screen width, y the fraction from the top.
            // Lanes avoid the band around 55-70% of the height, where the menu tagline sits (white text on a
            // passing white cloud was hard to read).
            AddCloud(new Vector2(.12f, .16f), 300f, 10f, new Color(1f, 1f, 1f, .92f));
            AddCloud(new Vector2(.70f, .29f), 210f, 13f, new Color(1f, 1f, 1f, .85f));
            AddCloud(new Vector2(.42f, .44f), 170f, 6f, new Color(.86f, .92f, 1f, .7f));
            AddCloud(new Vector2(.93f, .76f), 140f, 7f, new Color(.86f, .92f, 1f, .65f));
            if (theme == null) return;
            AddStar(theme.starWhite, new Vector2(.12f, .16f), 22f);
            AddStar(theme.starWhite, new Vector2(.90f, .12f), 18f);
            AddStar(theme.starSmall, new Vector2(.94f, .44f), 26f);
            AddStar(theme.starWhite, new Vector2(.05f, .40f), 16f);
        }

        private RectTransform Rect => (RectTransform)transform;

        private void AddCloud(Vector2 start, float width, float speed, Color color)
        {
            Sprite sprite = ProceduralSprites.Cloud;
            Image image = CreateImage("Cloud", sprite, new Vector2(0f, 1f - start.y), new Vector2(width, width * sprite.rect.height / sprite.rect.width));
            image.color = color;
            image.rectTransform.anchoredPosition = new Vector2(-10000f, 0f); // hidden until placed
            // Anchored to the left edge; x (pixels from it) is placed on the first frame, once the canvas has its size.
            clouds.Add(new Drifter { rect = image.rectTransform, speed = speed, baseY = 0f, phase = Random.value * 6f, start = start.x });
        }

        private void AddStar(Sprite sprite, Vector2 anchor, float size)
        {
            if (sprite == null) return;
            Image image = CreateImage("Twinkle", sprite, new Vector2(anchor.x, 1f - anchor.y), new Vector2(size, size * sprite.rect.height / sprite.rect.width));
            stars.Add(new Twinkle { image = image, phase = Random.value * 6f, speed = Random.Range(1.1f, 1.8f) });
        }

        private Image CreateImage(string name, Sprite sprite, Vector2 anchor, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.sizeDelta = size;
            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private void Update()
        {
            if (isRunning != null && !isRunning()) return;
            float dt = Time.unscaledDeltaTime, time = Time.unscaledTime;
            float width = Rect.rect.width;
            if (!placed && width > 1f)
            {
                foreach (Drifter cloud in clouds) cloud.rect.anchoredPosition = new Vector2(cloud.start * width, 0f);
                placed = true;
            }
            for (int i = 0; i < clouds.Count; i++)
            {
                Drifter cloud = clouds[i];
                Vector2 position = cloud.rect.anchoredPosition;
                position.x -= cloud.speed * dt;
                float half = cloud.rect.rect.width * .5f;
                // Fully off the left edge (plus a margin) → re-enter fully off the right edge.
                if (position.x < -half - EdgeMargin) position.x = width + half + EdgeMargin;
                position.y = cloud.baseY + Mathf.Sin(time * .35f + cloud.phase) * 4f;
                cloud.rect.anchoredPosition = position;
            }
            for (int i = 0; i < stars.Count; i++)
            {
                Twinkle star = stars[i];
                float pulse = .55f + .45f * Mathf.Sin(time * star.speed + star.phase);
                star.image.color = new Color(1f, 1f, 1f, pulse);
                star.image.rectTransform.localScale = Vector3.one * (.85f + .15f * pulse);
            }
        }
    }
}
