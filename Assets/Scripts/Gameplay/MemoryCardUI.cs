using System;
using Memora.Core;
using Memora.Models;
using Memora.Multiplayer;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>
    /// Presentation of one memory card. Rules stay in MemorySession; this view adds an illustrated back and front,
    /// hover/press feedback, a lifted flip, a celebrated match and a gentle, non-punitive mismatch shake.
    /// All motion freezes while the game is paused.
    /// </summary>
    public sealed class MemoryCardUI : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private RectTransform visual;
        [SerializeField] private Image surface;
        [SerializeField] private Image symbol;
        [SerializeField] private TMP_Text caption;
        private CardModel model;
        private GameManager game;
        private GameplayTheme theme;
        private float flipTime, flipDuration = .3f;
        private bool displayedFace;
        private float pulseTime, shakeTime, shakeDelay, badgeTime;
        private bool wasMatched, hovered, pressed;
        private float pointerScale = 1f;
        private Image inner, gloss, namePill, badge, glow;
        private Image[] backStars;
        private TMP_FontAsset bodyFont, titleFont;
        public int Index { get; private set; }
        public bool IsAnimating => flipTime > 0f;
        public event Action<int> Clicked;

        private void Awake()
        {
            button.onClick.AddListener(() => Clicked?.Invoke(Index));
            CardPointerRelay relay = button.GetComponent<CardPointerRelay>();
            if (relay == null) relay = button.gameObject.AddComponent<CardPointerRelay>();
            relay.HoverChanged += value => hovered = value;
            relay.PressChanged += value => pressed = value;
            // SetTheme may run first while the challenge overlay is still inactive; keep its fonts.
            if (bodyFont == null) bodyFont = caption.font;
        }

        public void SetTheme(GameplayTheme value)
        {
            theme = value;
            if (theme != null) flipDuration = theme.cardFlipSeconds;
            if (theme != null && theme.bodyFont != null) bodyFont = theme.bodyFont;
            titleFont = theme != null && theme.titleFont != null ? theme.titleFont : bodyFont;
            if (inner != null) Paint();
        }

        public void Bind(CardModel source, int index, GameManager owner)
        {
            if (model != null) model.Changed -= Changed;
            model = source;
            game = owner;
            Index = index;
            flipTime = pulseTime = shakeTime = shakeDelay = badgeTime = 0f;
            wasMatched = false;
            displayedFace = model.IsFaceUp;
            model.Changed += Changed;
            EnsureDecor();
            visual.localScale = Vector3.one;
            visual.anchoredPosition = Vector2.zero;
            badge.gameObject.SetActive(false);
            glow.color = new Color(1f, .86f, .32f, 0f);
            Paint();
        }

        /// <summary>Called by the challenge for both cards of a mismatch: a short, soft shake once they are visible.</summary>
        public void PlayMismatch() { shakeDelay = flipDuration * .9f; shakeTime = .38f; }

        private void Changed()
        {
            if (displayedFace != model.IsFaceUp) flipTime = flipDuration;
            if (model.IsMatched && !wasMatched) { pulseTime = .5f; badgeTime = .45f; wasMatched = true; Celebrate(); }
            if (displayedFace == model.IsFaceUp) Paint();
            button.interactable = !model.IsMatched;
        }

        private void Update()
        {
            if (game == null || !game.IsPlaying || model == null) return;
            float dt = Time.unscaledDeltaTime;
            bool canHover = button.interactable && !model.IsFaceUp && !IsAnimating;
            float target = pressed && canHover ? .95f : hovered && canHover ? 1.05f : 1f;
            pointerScale = Mathf.Lerp(pointerScale, target, 1f - Mathf.Exp(-20f * dt));

            float scale = pointerScale;
            if (pulseTime > 0f)
            {
                pulseTime = Mathf.Max(0f, pulseTime - dt);
                scale *= 1f + UIMotion.Bump(1f - pulseTime / .5f) * .08f;
            }
            float x = 1f;
            if (flipTime > 0f)
            {
                flipTime = Mathf.Max(0f, flipTime - dt);
                float progress = 1f - flipTime / flipDuration;
                x = Mathf.Max(.03f, Mathf.Abs(Mathf.Cos(UIMotion.EaseInOutSine(progress) * Mathf.PI)));
                scale *= 1f + UIMotion.Bump(progress) * .07f;
                if (progress >= .5f && displayedFace != model.IsFaceUp) { displayedFace = model.IsFaceUp; Paint(); }
            }
            visual.localScale = new Vector3(x * scale, scale, 1f);

            Vector2 offset = Vector2.zero;
            if (shakeDelay > 0f) shakeDelay -= dt;
            else if (shakeTime > 0f)
            {
                shakeTime = Mathf.Max(0f, shakeTime - dt);
                float decay = shakeTime / .38f;
                offset.x = Mathf.Sin((1f - decay) * Mathf.PI * 6f) * 7f * decay;
            }
            visual.anchoredPosition = offset;

            if (badgeTime > 0f)
            {
                badgeTime = Mathf.Max(0f, badgeTime - dt);
                badge.transform.localScale = Vector3.one * UIMotion.EaseOutBack(1f - badgeTime / .45f, 2.2f);
            }
            if (wasMatched)
            {
                Color glowColor = glow.color;
                glowColor.a = Mathf.MoveTowards(glowColor.a, .55f + .1f * Mathf.Sin(Time.unscaledTime * 2.4f), dt * 2f);
                glow.color = glowColor;
            }
        }

        private void Celebrate()
        {
            badge.gameObject.SetActive(true);
            badge.transform.localScale = Vector3.zero;
            UIEffects.Sparkles((RectTransform)transform, new Vector2(0f, 20f), theme != null ? theme.starSmall : null, 5, 24f, 95f);
        }

        /// <summary>Card decoration created once over the existing Visual/Symbol/Caption objects.</summary>
        private void EnsureDecor()
        {
            if (inner != null) return;
            Sprite rounded = surface.sprite;
            glow = Child("MatchGlow", (RectTransform)transform, ProceduralSprites.Glow, Vector2.zero, visual.sizeDelta * 1.45f, false);
            glow.transform.SetAsFirstSibling();
            inner = Child("Inner", visual, rounded, Vector2.zero, visual.sizeDelta - new Vector2(14f, 14f), true);
            inner.transform.SetAsFirstSibling();
            gloss = Child("Gloss", visual, rounded, new Vector2(0f, 46f), new Vector2(visual.sizeDelta.x - 30f, 74f), true);
            gloss.transform.SetSiblingIndex(1);
            gloss.color = new Color(1f, 1f, 1f, .13f);
            backStars = new Image[2];
            Sprite star = theme != null && theme.starSmall != null ? theme.starSmall : ProceduralSprites.Circle;
            backStars[0] = Child("StarA", visual, star, new Vector2(-54f, 72f), new Vector2(24f, 24f), false);
            backStars[1] = Child("StarB", visual, star, new Vector2(54f, -72f), new Vector2(18f, 18f), false);
            foreach (Image item in backStars) item.transform.SetSiblingIndex(2);
            namePill = Child("NamePill", visual, rounded, new Vector2(0f, -74f), new Vector2(156f, 40f), true);
            namePill.transform.SetSiblingIndex(caption.transform.GetSiblingIndex());
            badge = Child("MatchBadge", visual, ProceduralSprites.Check, new Vector2(66f, 78f), new Vector2(46f, 46f), false);
            badge.transform.SetAsLastSibling();
            symbol.preserveAspect = true;
            symbol.rectTransform.anchoredPosition = new Vector2(0f, 18f);
            symbol.rectTransform.sizeDelta = new Vector2(120f, 138f);
        }

        private static Image Child(string name, RectTransform parent, Sprite sprite, Vector2 position, Vector2 size, bool sliced)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.type = sliced && sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.preserveAspect = !sliced;
            image.raycastTarget = false;
            return image;
        }

        private void Paint()
        {
            bool face = displayedFace;
            symbol.gameObject.SetActive(face);
            symbol.sprite = model.Data.Image;
            gloss.gameObject.SetActive(!face);
            foreach (Image star in backStars) star.gameObject.SetActive(!face);
            namePill.gameObject.SetActive(face);
            Color back = theme != null ? theme.cardBack : (Color)new Color32(43, 95, 217, 255);
            Color front = theme != null ? theme.cardFace : (Color)new Color32(255, 247, 230, 255);
            Color success = theme != null ? theme.success : (Color)new Color32(61, 190, 106, 255);
            Color ink = theme != null ? theme.ink : (Color)new Color32(36, 70, 108, 255);
            surface.color = model.IsMatched ? success : Color.white;
            inner.color = face ? (model.IsMatched ? Color.Lerp(front, success, .12f) : front) : back;
            string association = model.Data.AssociationId;
            Color character = PlayerCharacters.IsValid(association) ? PlayerCharacters.Color(association) : back;
            namePill.color = Color.Lerp(character, Color.white, .72f);

            caption.text = face ? model.Data.DisplayName : "?";
            TMP_FontAsset font = face ? bodyFont : titleFont ?? bodyFont;
            if (font != null && caption.font != font) { caption.font = font; caption.fontSharedMaterial = font.material; }
            caption.fontSize = caption.fontSizeMax = face ? 22f : 84f;
            caption.fontSizeMin = face ? 16f : 70f;
            caption.rectTransform.anchoredPosition = new Vector2(0f, face ? -74f : 2f);
            caption.rectTransform.sizeDelta = new Vector2(face ? 148f : 150f, face ? 38f : 120f);
            caption.color = face ? ink : Color.white;
            caption.outlineWidth = face ? 0f : .22f;
            caption.outlineColor = new Color32(20, 45, 110, 255);
            button.interactable = !model.IsMatched;
        }

        private void OnDestroy() { if (model != null) model.Changed -= Changed; }
    }
}
