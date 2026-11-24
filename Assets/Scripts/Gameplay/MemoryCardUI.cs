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
    /// A card can also be bound to a special card (a coloured face with an icon and the effect's name) or to an
    /// empty card (the theme's "Carta Vazia" art, or a calm cream face drawn with a small cloud and "Nada aqui" when the
    /// theme has none). Both share the exact same back as
    /// every other card, so nothing gives them away while face down. All motion freezes while the game is paused.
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
        private Image inner, namePill, badge, glow, specialDisc, specialIcon, backEmblem;
        private GameObject backArt;
        // Back of every card, adapted from the "Memória em Equipe" icon: deep sky blue, light rim, glossy highlight.
        private static readonly Color BackBlue = new Color32(14, 94, 230, 255);
        private static readonly Color BackRim = new Color32(96, 172, 255, 255);
        private static readonly Color BackCloud = new Color32(84, 156, 255, 150);
        private TMP_FontAsset bodyFont, titleFont;
        private MemoryCardKind kind = MemoryCardKind.Normal;
        private SpecialCardType special;
        /// <summary>Face state of an extra (empty or special) card, which has no CardModel.</summary>
        private bool extraFaceUp, specialCelebrated;
        // Empty card face: very light cream sheet, soft sand rim and a small grey-blue cloud (neutral, not an error).
        private static readonly Color EmptyRim = new Color32(222, 212, 192, 255);
        private static readonly Color EmptyFace = new Color32(255, 252, 244, 255);
        private static readonly Color EmptyDisc = new Color32(241, 235, 222, 255);
        private static readonly Color EmptyIcon = new Color32(178, 192, 210, 255);
        private static readonly Color EmptyInk = new Color32(132, 122, 104, 255);
        public const string EmptyCaption = "Nada aqui";
        /// <summary>Text written on the "Carta Vazia" art (what an empty card shows when the theme has that art).</summary>
        public const string EmptyArtCaption = "Carta Vazia";
        /// <summary>Complete face of an empty card (theme), null for the face drawn in code.</summary>
        private Sprite EmptyArt => theme != null ? theme.emptyCardArt : null;
        /// <summary>A face-up empty card showing the "Carta Vazia" art.</summary>
        public bool ShowsEmptyArt => IsEmpty && displayedFace && EmptyArt != null && emptyWindow != null && emptyWindow.gameObject.activeSelf;
        private const float EntranceSeconds = .34f;
        private float entranceDelay, entranceTime;
        /// <summary>Warm, friendly tint of a mismatch (never red): shown on the rim while the card shakes.</summary>
        private static readonly Color MismatchTint = new Color32(255, 176, 84, 255);
        // Educational cards (first phase): the blue frame and cream face of the provided card art.
        private static readonly Color EducationalRim = new Color32(37, 96, 224, 255);
        private static readonly Color EducationalFace = new Color32(255, 248, 232, 255);
        private static readonly Color EducationalInk = new Color32(20, 40, 100, 255);
        private static readonly Color MatchGlowGreen = new Color(.33f, .86f, .45f, 0f);
        /// <summary>Rim colour at rest, so the mismatch tint returns to it (white or the educational blue).</summary>
        private Color restRim = Color.white;
        // Face layout: illustration on top, a breathing gap, then the name in its own pill (inner sheet: y -96..96).
        private static readonly Vector2 NamePillPosition = new Vector2(0f, -72f);
        private const float NamePillHeight = 42f, NameMaxSize = 24f, NameMinSize = 16f;
        private TMP_Text nameLabel;
        private bool Illustrated => !IsExtra && model != null && model.Data.IllustratedFace;
        /// <summary>Connection card: its picture is the whole face (own frame, illustration and name).</summary>
        private bool FullArt => !IsExtra && model != null && model.Data.FullCardArt;
        /// <summary>"Perguntas e Respostas" card: its illustration on top and its question or answer as text below.</summary>
        private bool Quiz => !IsExtra && model != null && model.Data.Role != CardRole.None;
        private Image quizWindow, quizPicture;
        private TMP_Text quizText;
        /// <summary>Question/answer text: bold body font, from a comfortable size down to a still readable minimum.</summary>
        private const float QuizTextMax = 28f, QuizTextMin = 15f;
        /// <summary>
        /// Question/answer face geometry: a thinner frame (5 instead of 7) gives the sheet more room; the found-pair check
        /// sits in the top-left corner, smaller, away from the card's own "?"/check (top-right of its illustration).
        /// </summary>
        private const float QuizRim = 5f, QuizMatchGlow = .26f;
        private static readonly Vector2 DefaultBadgePosition = new Vector2(66f, 78f), DefaultBadgeSize = new Vector2(46f, 46f);
        private static readonly Vector2 QuizBadgePosition = new Vector2(-70f, 82f), QuizBadgeSize = new Vector2(34f, 34f);
        /// <summary>Interior of the "Carta Vazia" art inside its own frame (fractions of the picture, from its top-left).</summary>
        private static readonly Rect EmptyArtInterior = new Rect(20f / 273f, 21f / 324f, 233f / 273f, 277f / 324f);
        private Image emptyWindow, emptyPicture;
        /// <summary>The question or answer text currently drawn on the face (empty when hidden).</summary>
        public string QuizFaceText => quizText != null && quizText.gameObject.activeSelf ? quizText.text : string.Empty;
        public bool ShowsQuizFace => quizWindow != null && quizWindow.gameObject.activeSelf;
        /// <summary>
        /// Box of a full-art face. A little wider than the card's 184x206 body (still inside the 212-unit grid pitch)
        /// so the different proportions of the provided cards (0.89 to 1.01) all show at a similar size: taller cards
        /// fill the height, squarer ones the width. The art keeps its aspect, never stretched, never cropped.
        /// </summary>
        public static readonly Vector2 FullArtBox = new Vector2(198f, 206f);
        private Image artFace;
        /// <summary>True while the face shows a full-art picture (no caption is drawn over it).</summary>
        public bool ShowsFullArt => artFace != null && artFace.gameObject.activeSelf;
        public int Index { get; private set; }
        /// <summary>Flipping or still being dealt: clicks wait, so a card is never picked while it is tiny.</summary>
        public bool IsAnimating => flipTime > 0f || entranceTime > 0f;
        /// <summary>Behaviour of the bound card (set by Bind/BindEmpty/BindSpecial, never inferred from its image).</summary>
        public MemoryCardKind Kind => kind;
        public bool IsSpecial => kind == MemoryCardKind.Special;
        public bool IsEmpty => kind == MemoryCardKind.Empty;
        /// <summary>Empty or special: a card without a pair and without a CardModel.</summary>
        private bool IsExtra => kind != MemoryCardKind.Normal;
        public SpecialCardType Special => special;
        /// <summary>Face currently requested (normal card: MemorySession state; empty/special card: revealed).</summary>
        public bool IsFaceUp => IsExtra ? extraFaceUp : model != null && model.IsFaceUp;
        private bool IsMatched => !IsExtra && model != null && model.IsMatched;
        /// <summary>The current name shown on the face (normal card name, empty caption or effect title).</summary>
        public string FaceText => IsSpecial ? SpecialCardPresentation.Title(special) : IsEmpty ? (EmptyArt != null ? EmptyArtCaption : EmptyCaption)
            : model != null ? model.Data.DisplayName : string.Empty;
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
            ApplyNameFont();
            if (backEmblem != null)
            {
                Sprite emblem = theme != null ? theme.cardBackEmblem : null;
                backEmblem.sprite = emblem;
                backEmblem.gameObject.SetActive(emblem != null);
                if (emblem != null) backEmblem.rectTransform.sizeDelta = new Vector2(backEmblem.rectTransform.sizeDelta.x,
                    backEmblem.rectTransform.sizeDelta.x * emblem.rect.height / emblem.rect.width);
            }
            if (inner != null && (model != null || IsExtra)) Paint();
        }

        public float FlipSeconds => flipDuration;

        public void Bind(CardModel source, int index, GameManager owner)
        {
            Unbind();
            model = source;
            model.Changed += Changed;
            ResetState(index, owner, model.IsFaceUp);
            // A pair found earlier (resumed challenge) is shown found at once: badge and glow, no celebration.
            if (model.IsMatched)
            {
                wasMatched = true;
                badge.gameObject.SetActive(true);
                badge.transform.localScale = Vector3.one;
                if (Illustrated || FullArt || Quiz) glow.color = MatchGlowGreen;
                button.interactable = false;
            }
        }

        /// <summary>
        /// An empty or special card already used in a resumed challenge: face up at once, without a flip, a
        /// celebration or an effect, and not clickable.
        /// </summary>
        public void ShowRevealed()
        {
            if (!IsExtra) return;
            extraFaceUp = true;
            displayedFace = true;
            flipTime = 0f;
            specialCelebrated = false;
            Paint();
        }

        /// <summary>Binds a special card. It starts face down and is never part of a pair.</summary>
        public void BindSpecial(SpecialCardType type, int index, GameManager owner)
        {
            if (type == SpecialCardType.None) throw new ArgumentException("A special card needs an effect.", nameof(type));
            Unbind();
            kind = MemoryCardKind.Special;
            special = type;
            ResetState(index, owner, false);
        }

        /// <summary>Binds an empty card: same back as the others, no pair, no effect.</summary>
        public void BindEmpty(int index, GameManager owner)
        {
            Unbind();
            kind = MemoryCardKind.Empty;
            ResetState(index, owner, false);
        }

        /// <summary>Flips an empty or special card face up once; returns false if it was already revealed.</summary>
        public bool RevealExtra()
        {
            if (!IsExtra || extraFaceUp) return false;
            extraFaceUp = true;
            flipTime = flipDuration;
            button.interactable = false;
            return true;
        }

        private void Unbind()
        {
            if (model != null) model.Changed -= Changed;
            model = null;
            kind = MemoryCardKind.Normal;
            special = SpecialCardType.None;
            extraFaceUp = specialCelebrated = false;
        }

        private void ResetState(int index, GameManager owner, bool faceUp)
        {
            game = owner;
            Index = index;
            flipTime = pulseTime = shakeTime = shakeDelay = badgeTime = entranceDelay = entranceTime = 0f;
            wasMatched = false;
            displayedFace = faceUp;
            EnsureDecor();
            visual.localScale = Vector3.one;
            visual.anchoredPosition = Vector2.zero;
            badge.gameObject.SetActive(false);
            glow.color = new Color(1f, .86f, .32f, 0f);
            Paint();
        }

        /// <summary>
        /// The card now lives at another grid slot (shuffle). Its binding, face and state are untouched; only the
        /// slot it reports on click changes.
        /// </summary>
        public void SetIndex(int index) => Index = index;

        /// <summary>
        /// Soft highlight of a card taking part in a shuffle (0 = off). Matched cards and revealed special cards keep
        /// their own glow, so they never take part.
        /// </summary>
        public void SetShuffleGlow(float strength)
        {
            if (glow == null || wasMatched || specialCelebrated) return;
            Color accent = SpecialCardPresentation.Accent(SpecialCardType.Shuffle);
            glow.color = new Color(accent.r, accent.g, accent.b, Mathf.Clamp01(strength) * .6f);
        }

        /// <summary>Called by the challenge for both cards of a mismatch: a short, soft shake once they are visible.</summary>
        public void PlayMismatch() { shakeDelay = flipDuration * .9f; shakeTime = .38f; }

        /// <summary>Pops the card in after <paramref name="delay"/> seconds (grid deal). Freezes while paused.</summary>
        public void PlayEntrance(float delay)
        {
            entranceDelay = Mathf.Max(0f, delay);
            entranceTime = EntranceSeconds;
            visual.localScale = new Vector3(0f, 0f, 1f);
            if (glow != null && !wasMatched) glow.color = new Color(glow.color.r, glow.color.g, glow.color.b, 0f);
        }

        private void Changed()
        {
            if (displayedFace != model.IsFaceUp) flipTime = flipDuration;
            if (model.IsMatched && !wasMatched) { pulseTime = .5f; badgeTime = .45f; wasMatched = true; Celebrate(); }
            if (displayedFace == model.IsFaceUp) Paint();
            button.interactable = !model.IsMatched;
        }

        private void Update()
        {
            if (game == null || !game.IsPlaying || (model == null && !IsExtra)) return;
            float dt = Time.unscaledDeltaTime;
            bool canHover = button.interactable && !IsFaceUp && !IsAnimating;
            float target = pressed && canHover ? .95f : hovered && canHover ? 1.05f : 1f;
            pointerScale = Mathf.Lerp(pointerScale, target, 1f - Mathf.Exp(-20f * dt));

            float scale = pointerScale;
            if (entranceTime > 0f)
            {
                if (entranceDelay > 0f) { entranceDelay -= dt; scale = 0f; }
                else
                {
                    entranceTime = Mathf.Max(0f, entranceTime - dt);
                    scale *= Mathf.Max(0f, UIMotion.EaseOutBack(1f - entranceTime / EntranceSeconds, 1.6f));
                }
            }
            if (pulseTime > 0f)
            {
                pulseTime = Mathf.Max(0f, pulseTime - dt);
                scale *= 1f + UIMotion.Bump(1f - pulseTime / .5f) * (IsSpecial ? .12f : .08f);
            }
            float x = 1f;
            if (flipTime > 0f)
            {
                flipTime = Mathf.Max(0f, flipTime - dt);
                float progress = 1f - flipTime / flipDuration;
                x = Mathf.Max(.03f, Mathf.Abs(Mathf.Cos(UIMotion.EaseInOutSine(progress) * Mathf.PI)));
                scale *= 1f + UIMotion.Bump(progress) * .07f;
                if (progress >= .5f && displayedFace != IsFaceUp) { displayedFace = IsFaceUp; Paint(); }
                if (flipTime <= 0f && IsSpecial && extraFaceUp && !specialCelebrated) CelebrateSpecial();
            }
            visual.localScale = new Vector3(x * scale, scale, 1f);

            Vector2 offset = Vector2.zero;
            if (shakeDelay > 0f) shakeDelay -= dt;
            else if (shakeTime > 0f)
            {
                shakeTime = Mathf.Max(0f, shakeTime - dt);
                float decay = shakeTime / .38f;
                offset.x = Mathf.Sin((1f - decay) * Mathf.PI * 6f) * 7f * decay;
                // A full-art card has no rim of its own to tint: the same warm colour glows softly around it instead.
                if (!IsMatched && FullArt) glow.color = new Color(MismatchTint.r, MismatchTint.g, MismatchTint.b, .55f * Mathf.Clamp01(decay * 1.6f));
                else if (!IsMatched) surface.color = Color.Lerp(restRim, MismatchTint, Mathf.Clamp01(decay * 1.6f));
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
                // Question/answer cards: a light, steady glow (their thin green frame already tells it), no smoky halo.
                float glowTarget = Quiz ? QuizMatchGlow : .55f + .1f * Mathf.Sin(Time.unscaledTime * 2.4f);
                glowColor.a = Mathf.MoveTowards(glowColor.a, glowTarget, dt * 2f);
                glow.color = glowColor;
            }
            else if (specialCelebrated)
            {
                // Soft highlight in the effect's colour, breathing gently while the message is read.
                Color glowColor = SpecialCardPresentation.Accent(special);
                glowColor.a = Mathf.MoveTowards(glow.color.a, .62f + .14f * Mathf.Sin(Time.unscaledTime * 3.2f), dt * 2.5f);
                glow.color = glowColor;
                if (specialIcon != null)
                {
                    bool slides = special == SpecialCardType.BackOneHouse || special == SpecialCardType.ForwardOneHouse;
                    float nudge = slides ? Mathf.Sin(Time.unscaledTime * 5f) * 5f : 0f;
                    specialIcon.rectTransform.anchoredPosition = new Vector2(special == SpecialCardType.BackOneHouse ? -nudge : nudge, 0f);
                    specialIcon.rectTransform.localEulerAngles = special == SpecialCardType.SkipTurn
                        ? new Vector3(0f, 0f, -Mathf.Repeat(Time.unscaledTime * 120f, 360f))
                        : special == SpecialCardType.Shuffle ? new Vector3(0f, 0f, Mathf.Sin(Time.unscaledTime * 7f) * 12f) : Vector3.zero;
                }
            }
        }

        private void Celebrate()
        {
            badge.gameObject.SetActive(true);
            badge.transform.localScale = Vector3.zero;
            // Educational and connection pairs glow green ("pair found"); the other phases keep their golden glow.
            if (Illustrated || FullArt || Quiz) glow.color = MatchGlowGreen;
            UIEffects.Sparkles((RectTransform)transform, new Vector2(0f, 20f), theme != null ? theme.starSmall : null, 5, 24f, 95f);
        }

        /// <summary>Reveal flourish: a pulse, a coloured ring and, for the positive card, a few stars.</summary>
        private void CelebrateSpecial()
        {
            specialCelebrated = true;
            pulseTime = .5f;
            Color accent = SpecialCardPresentation.Accent(special);
            glow.color = new Color(accent.r, accent.g, accent.b, 0f);
            UIEffects.LandingRing((RectTransform)transform, Vector2.zero, visual.sizeDelta.x * 1.7f, new Color(accent.r, accent.g, accent.b, .9f));
            if (special == SpecialCardType.ForwardOneHouse || special == SpecialCardType.Shuffle)
                UIEffects.Sparkles((RectTransform)transform, new Vector2(0f, 30f), theme != null ? theme.starSmall : null, 6, 26f, 110f);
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
            BuildBack(rounded);
            // Full-art face (connection cards): the provided card picture, above the back, below the found-pair badge.
            artFace = Child("CardArt", visual, null, Vector2.zero, FullArtBox, false);
            artFace.transform.SetSiblingIndex(backArt.transform.GetSiblingIndex() + 1);
            artFace.gameObject.SetActive(false);
            // Special face: an icon disc in the effect's colour (hidden on normal cards and on every back).
            specialDisc = Child("SpecialDisc", visual, ProceduralSprites.Circle, new Vector2(0f, 22f), new Vector2(112f, 112f), false);
            specialDisc.transform.SetSiblingIndex(2);
            specialIcon = Child("SpecialIcon", specialDisc.rectTransform, ProceduralSprites.ForwardArrow, Vector2.zero, new Vector2(78f, 78f), false);
            namePill = Child("NamePill", visual, rounded, NamePillPosition, new Vector2(156f, NamePillHeight), true);
            namePill.transform.SetSiblingIndex(caption.transform.GetSiblingIndex());
            BuildNameLabel();
            BuildQuizFace(rounded);
            // "Carta Vazia": the interior of the approved art in the card's own sheet shape, so the empty card has exactly
            // the frame and the outer size of every other card (its picture keeps its proportions; only its own frame,
            // outside the sheet, is not shown).
            emptyWindow = Child("EmptyWindow", visual, rounded, Vector2.zero, inner.rectTransform.sizeDelta, true);
            emptyWindow.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            emptyWindow.transform.SetSiblingIndex(inner.transform.GetSiblingIndex() + 1);
            emptyPicture = Child("EmptyArt", emptyWindow.rectTransform, null, Vector2.zero, inner.rectTransform.sizeDelta, false);
            emptyPicture.preserveAspect = false;
            emptyWindow.gameObject.SetActive(false);
            badge = Child("MatchBadge", visual, ProceduralSprites.Check, DefaultBadgePosition, DefaultBadgeSize, false);
            badge.transform.SetAsLastSibling();
            symbol.preserveAspect = true;
        }

        /// <summary>
        /// "Perguntas e Respostas" face, over the same blue frame and cream sheet as the educational cards: the card's
        /// illustration in a rounded window at the top (it keeps the original "?" of a question or the check of an
        /// answer) and the question or answer below in its own label (bold, dark, wrapping, never cut).
        /// </summary>
        private void BuildQuizFace(Sprite rounded)
        {
            quizWindow = Child("QuizWindow", visual, rounded, new Vector2(0f, 40f), new Vector2(154f, 90f), true);
            quizWindow.pixelsPerUnitMultiplier = 3f;
            quizWindow.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            quizWindow.transform.SetSiblingIndex(inner.transform.GetSiblingIndex() + 1);
            quizPicture = Child("Picture", quizWindow.rectTransform, null, Vector2.zero, new Vector2(154f, 90f), false);
            quizPicture.preserveAspect = false;
            var go = new GameObject("QuizText", typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = (RectTransform)go.transform;
            rect.SetParent(visual, false);
            rect.SetSiblingIndex(quizWindow.transform.GetSiblingIndex() + 1);
            quizText = go.GetComponent<TextMeshProUGUI>();
            quizText.raycastTarget = false;
            quizText.alignment = TextAlignmentOptions.Center;
            quizText.textWrappingMode = TextWrappingModes.Normal;
            quizText.overflowMode = TextOverflowModes.Overflow;
            quizText.enableAutoSizing = true;
            quizText.fontSizeMin = QuizTextMin;
            quizText.fontSize = quizText.fontSizeMax = QuizTextMax;
            quizText.fontStyle = FontStyles.Bold;
            quizText.lineSpacing = -8f;
            quizText.margin = Vector4.zero;
            quizText.color = EducationalInk;
            if (bodyFont != null) { quizText.font = bodyFont; quizText.fontSharedMaterial = bodyFont.material; }
            quizWindow.gameObject.SetActive(false);
            go.SetActive(false);
        }

        /// <summary>
        /// Lays out a question or answer: the longer the text, the smaller the illustration window, so the text keeps a
        /// comfortable size (a short answer gets a big picture, a long question a smaller one). The frame is 5 wide here,
        /// so the sheet spans y -98..98 and x -87..87; 5 units of air keep the picture and the letters off the frame.
        /// </summary>
        private void LayoutQuizFace(CardData data)
        {
            string text = QuizCardBank.ForDisplay(data.DisplayName);
            int length = data.DisplayName.Length;
            float windowHeight = length <= 20 ? 104f : length <= 48 ? 86f : length <= 64 ? 72f : 62f;
            const float top = 93f, bottom = -93f, maxWidth = 162f, gap = 5f, textWidth = 164f;
            Sprite picture = data.Image;
            Vector2 size = new Vector2(maxWidth, windowHeight);
            if (picture != null)
            {
                float scale = Mathf.Min(maxWidth / picture.rect.width, windowHeight / picture.rect.height);
                size = new Vector2(picture.rect.width * scale, picture.rect.height * scale);
            }
            quizWindow.rectTransform.sizeDelta = size;
            quizWindow.rectTransform.anchoredPosition = new Vector2(0f, top - size.y * .5f);
            quizPicture.sprite = picture;
            quizPicture.rectTransform.sizeDelta = size;
            quizPicture.gameObject.SetActive(picture != null);
            float textTop = top - size.y - gap;
            var rect = quizText.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(textWidth, textTop - bottom);
            rect.anchoredPosition = new Vector2(0f, (textTop + bottom) * .5f);
            if (bodyFont != null && quizText.font != bodyFont) { quizText.font = bodyFont; quizText.fontSharedMaterial = bodyFont.material; }
            quizText.text = text;
        }

        /// <summary>
        /// "Carta Vazia": the art is scaled so that its interior (inside its own frame) covers the card's sheet, keeping
        /// its proportions, and centred on that interior; the sheet-shaped mask leaves the art's own frame out, so the
        /// empty card shows the same frame and outer size as every other card.
        /// </summary>
        private void LayoutEmptyArt()
        {
            Sprite art = EmptyArt;
            Vector2 sheet = inner.rectTransform.sizeDelta;
            emptyWindow.rectTransform.sizeDelta = sheet;
            emptyWindow.rectTransform.anchoredPosition = Vector2.zero;
            emptyPicture.sprite = art;
            float width = art.rect.width, height = art.rect.height;
            float scale = Mathf.Max(sheet.x / (width * EmptyArtInterior.width), sheet.y / (height * EmptyArtInterior.height));
            emptyPicture.rectTransform.sizeDelta = new Vector2(width * scale, height * scale);
            // Offset of the interior's centre from the picture's centre (picture coordinates go down, UI goes up).
            float dx = (EmptyArtInterior.x + EmptyArtInterior.width * .5f - .5f) * width * scale;
            float dy = (EmptyArtInterior.y + EmptyArtInterior.height * .5f - .5f) * height * scale;
            emptyPicture.rectTransform.anchoredPosition = new Vector2(-dx, dy);
        }

        /// <summary>
        /// The card's name lives in its own label inside the name pill, with one font and no outline for its whole
        /// life. (It used to share the back's "?" label: switching that label between Titan One with an outline and
        /// Memora Rounded without one made TMP reuse the Titan One material instance, so the name was drawn from
        /// the wrong glyph atlas and showed up as small smudges.)
        /// </summary>
        private void BuildNameLabel()
        {
            var go = new GameObject("CardName", typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = (RectTransform)go.transform;
            rect.SetParent(namePill.rectTransform, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(8f, 2f); rect.offsetMax = new Vector2(-8f, -2f);
            nameLabel = go.GetComponent<TextMeshProUGUI>();
            nameLabel.raycastTarget = false;
            nameLabel.alignment = TextAlignmentOptions.Center;
            // One line, shrinking a little for long names ("Microscópio") but never below a readable size.
            nameLabel.textWrappingMode = TextWrappingModes.NoWrap;
            nameLabel.overflowMode = TextOverflowModes.Ellipsis;
            nameLabel.enableAutoSizing = true;
            nameLabel.fontSizeMin = NameMinSize;
            nameLabel.fontSize = nameLabel.fontSizeMax = NameMaxSize;
            nameLabel.fontStyle = FontStyles.Bold;
            nameLabel.margin = Vector4.zero;
            ApplyNameFont();
            go.SetActive(false);
        }

        private void ApplyNameFont()
        {
            if (nameLabel == null || bodyFont == null || nameLabel.font == bodyFont) return;
            nameLabel.font = bodyFont;
            nameLabel.fontSharedMaterial = bodyFont.material;
        }

        /// <summary>
        /// Card back, built once and clipped to the card's rounded shape: deep blue with a lighter top, the
        /// "Memória em Equipe" emblem in the centre, a glossy highlight top-left, yellow sparkles in two corners and
        /// a soft cloud bleeding off the bottom-right edge. Identical on every card, special cards included.
        /// </summary>
        private void BuildBack(Sprite rounded)
        {
            Vector2 size = inner.rectTransform.sizeDelta;
            Image clip = Child("BackArt", visual, rounded, Vector2.zero, size, true);
            clip.color = BackBlue;
            clip.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            clip.transform.SetSiblingIndex(1);
            backArt = clip.gameObject;
            var area = clip.rectTransform;
            float halfW = size.x * .5f, halfH = size.y * .5f;

            // Lighter sky at the top, like the icon's gradient.
            Image shade = Child("Shade", area, ProceduralSprites.RoundedShine, Vector2.zero, size, true);
            shade.color = new Color(.55f, .78f, 1f, .45f);
            Image cloud = Child("Cloud", area, ProceduralSprites.Cloud, new Vector2(halfW - 34f, -halfH + 16f), new Vector2(124f, 62f), false);
            cloud.color = BackCloud;

            // Glossy highlight: a short tilted streak and a dot in the top-left corner.
            Image streak = Child("Gloss", area, rounded, new Vector2(-halfW + 40f, halfH - 22f), new Vector2(46f, 11f), true);
            streak.color = new Color(1f, 1f, 1f, .55f);
            streak.pixelsPerUnitMultiplier = 6f;
            streak.rectTransform.localEulerAngles = new Vector3(0f, 0f, 28f);
            Image dot = Child("GlossDot", area, ProceduralSprites.Circle, new Vector2(-halfW + 17f, halfH - 40f), new Vector2(9f, 9f), false);
            dot.color = new Color(1f, 1f, 1f, .45f);

            Sprite star = theme != null && theme.starYellow != null ? theme.starYellow : ProceduralSprites.Circle;
            Color starTint = theme != null && theme.starYellow != null ? Color.white : new Color32(255, 214, 64, 255);
            foreach (var (name, position, side) in new[]
            {
                ("StarA", new Vector2(halfW - 30f, halfH - 26f), 26f), ("StarB", new Vector2(halfW - 14f, halfH - 48f), 14f),
                ("StarC", new Vector2(-halfW + 24f, -halfH + 30f), 22f), ("StarD", new Vector2(-halfW + 42f, -halfH + 15f), 12f)
            })
                Child(name, area, star, position, new Vector2(side, side), false).color = starTint;

            // The emblem (cards + "Memória em Equipe"). Without it, the classic "?" back is used instead.
            Sprite emblem = theme != null ? theme.cardBackEmblem : null;
            float width = size.x - 14f;
            float height = emblem != null ? width * emblem.rect.height / emblem.rect.width : 0f;
            backEmblem = Child("Emblem", area, emblem, new Vector2(0f, 4f), new Vector2(width, height), false);
            backEmblem.gameObject.SetActive(emblem != null);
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
            bool specialFace = face && IsSpecial;
            bool emptyFace = face && IsEmpty;
            bool illustrated = Illustrated;
            // Full-art face: the picture already holds the frame, the illustration and the name, so the card's own
            // sheet, symbol and name pill stay hidden (the name is never drawn twice).
            bool fullArt = face && FullArt;
            // Empty card with the "Carta Vazia" art: the art's interior (text included) fills the card's own sheet, inside
            // the same frame as every other card; the drawn cloud, disc and "Nada aqui" caption stay hidden.
            bool emptyArt = emptyFace && EmptyArt != null;
            // "Perguntas e Respostas": illustration window + question/answer text over the educational frame.
            bool quizFace = face && Quiz;
            quizWindow.gameObject.SetActive(quizFace);
            quizText.gameObject.SetActive(quizFace);
            // The question/answer sheet uses a thinner frame (more room inside); every other face keeps its 7-unit frame.
            float rim = quizFace ? QuizRim : 7f;
            inner.rectTransform.sizeDelta = visual.sizeDelta - new Vector2(2f * rim, 2f * rim);
            if (quizFace) LayoutQuizFace(model.Data);
            emptyWindow.gameObject.SetActive(emptyArt);
            if (emptyArt) LayoutEmptyArt();
            // Found-pair check: top-right as always, except on question/answer cards, whose own "?" or check already sits
            // there (top-right of the illustration): theirs goes to the top-left corner, smaller, never over another icon.
            badge.rectTransform.anchoredPosition = Quiz ? QuizBadgePosition : DefaultBadgePosition;
            badge.rectTransform.sizeDelta = Quiz ? QuizBadgeSize : DefaultBadgeSize;
            artFace.gameObject.SetActive(fullArt);
            if (fullArt) artFace.sprite = model.Data.Image;
            inner.gameObject.SetActive(!fullArt);
            symbol.gameObject.SetActive(face && !IsExtra && !fullArt && !quizFace);
            if (!IsExtra) symbol.sprite = model.Data.Image;
            // Illustration on top, ending 9 units above the name pill (pill spans y -93..-51; sheet top is 96).
            symbol.rectTransform.anchoredPosition = new Vector2(0f, 25f);
            symbol.rectTransform.sizeDelta = illustrated ? new Vector2(158f, 134f) : new Vector2(130f, 134f);
            specialDisc.gameObject.SetActive(specialFace || (emptyFace && !emptyArt));
            // The empty card's disc is a little smaller and quieter than a special card's.
            specialDisc.rectTransform.sizeDelta = emptyFace ? new Vector2(92f, 92f) : new Vector2(112f, 112f);
            // (The cloud is 2:1 and keeps its aspect, so it shows as a small 70x35 puff.)
            specialIcon.rectTransform.sizeDelta = emptyFace ? new Vector2(70f, 70f) : new Vector2(78f, 78f);
            backArt.SetActive(!face);
            bool emblemBack = backEmblem != null && backEmblem.sprite != null;
            namePill.gameObject.SetActive(face && !fullArt && !emptyArt && !quizFace);
            Color back = theme != null ? theme.cardBack : (Color)new Color32(43, 95, 217, 255);
            Color front = theme != null ? theme.cardFace : (Color)new Color32(255, 247, 230, 255);
            Color success = theme != null ? theme.success : (Color)new Color32(61, 190, 106, 255);
            Color ink = theme != null ? theme.ink : (Color)new Color32(36, 70, 108, 255);
            if (specialFace)
            {
                Color accent = SpecialCardPresentation.Accent(special);
                surface.color = accent;
                inner.color = SpecialCardPresentation.Soft(special);
                specialDisc.color = accent;
                specialIcon.sprite = SpecialCardPresentation.Icon(special);
                specialIcon.color = Color.white;
                specialIcon.rectTransform.localScale = new Vector3(SpecialCardPresentation.IconMirrored(special) ? -1f : 1f, 1f, 1f);
                specialIcon.rectTransform.anchoredPosition = Vector2.zero;
                specialIcon.rectTransform.localEulerAngles = Vector3.zero;
                namePill.color = Color.white;
            }
            else if (emptyArt)
            {
                // "Carta Vazia": the game's blue frame around the art's interior, like the educational cards.
                surface.color = EducationalRim;
                inner.color = EducationalFace;
            }
            else if (emptyFace)
            {
                // Fallback without the art (theme not set): the game's frame in a soft sand tone, a very light cream sheet, a small grey-blue cloud
                // and a quiet "Nada aqui". Calm and clearly "nothing here", never transparent or alarming.
                surface.color = EmptyRim;
                inner.color = EmptyFace;
                specialDisc.color = EmptyDisc;
                specialIcon.sprite = ProceduralSprites.Cloud;
                specialIcon.color = EmptyIcon;
                specialIcon.rectTransform.localScale = Vector3.one;
                specialIcon.rectTransform.anchoredPosition = Vector2.zero;
                specialIcon.rectTransform.localEulerAngles = Vector3.zero;
                namePill.color = EmptyDisc;
            }
            else if (fullArt)
            {
                // The card's body stays invisible behind the art; a found pair is shown by the green glow and the badge.
                surface.color = new Color(1f, 1f, 1f, 0f);
            }
            else if (quizFace)
            {
                // Question/answer face: the educational blue frame and cream sheet. Found: the thin frame turns green and
                // the sheet only takes a hint of it, so the picture and the text stay exactly as readable.
                surface.color = IsMatched ? success : EducationalRim;
                inner.color = IsMatched ? Color.Lerp(EducationalFace, success, .05f) : EducationalFace;
            }
            else if (face && illustrated)
            {
                // Educational face: blue frame, cream sheet, white name pill; all turn green once the pair is found.
                surface.color = IsMatched ? success : EducationalRim;
                inner.color = IsMatched ? Color.Lerp(EducationalFace, success, .14f) : EducationalFace;
                namePill.color = IsMatched ? Color.Lerp(Color.white, success, .22f) : Color.white;
            }
            else
            {
                // Back: light-blue rim around the icon-style art; face: white rim (green when matched).
                surface.color = IsMatched ? success : face ? Color.white : emblemBack ? BackRim : Color.white;
                inner.color = face ? (IsMatched ? Color.Lerp(front, success, .12f) : front) : emblemBack ? BackBlue : back;
                string association = IsExtra ? string.Empty : model.Data.AssociationId;
                Color character = PlayerCharacters.IsValid(association) ? PlayerCharacters.Color(association) : back;
                namePill.color = Color.Lerp(character, Color.white, .72f);
            }
            if (!IsMatched) restRim = surface.color;
            namePill.rectTransform.anchoredPosition = NamePillPosition;
            namePill.rectTransform.sizeDelta = new Vector2(specialFace ? 172f : 164f, NamePillHeight);

            // Card name: its own label inside the pill (dark, bold, one line), above the pill and below nothing.
            bool showName = face && !IsExtra && !fullArt && !quizFace;
            nameLabel.gameObject.SetActive(showName);
            if (showName)
            {
                ApplyNameFont();
                nameLabel.text = model.Data.DisplayName;
                nameLabel.color = illustrated ? EducationalInk : ink;
            }

            // The shared caption only ever uses the title font: the back's "?" (when there is no emblem), the
            // special card's title and the empty card's "Nada aqui". It never switches fonts, so its material always
            // matches its glyph atlas.
            // With the "Carta Vazia" art the text is part of the picture: no caption over it.
            bool showCaption = specialFace || (emptyFace && !emptyArt) || (!face && !emblemBack);
            caption.gameObject.SetActive(showCaption);
            if (!showCaption) { button.interactable = IsExtra ? !extraFaceUp : !model.IsMatched; return; }
            caption.text = face ? FaceText : "?";
            TMP_FontAsset font = titleFont ?? bodyFont;
            if (font != null && caption.font != font) { caption.font = font; caption.fontSharedMaterial = font.material; }
            caption.enableAutoSizing = true;
            caption.fontStyle = FontStyles.Normal;
            caption.fontSize = caption.fontSizeMax = face ? 22f : 84f;
            caption.fontSizeMin = face ? 15f : 70f;
            caption.rectTransform.anchoredPosition = face ? NamePillPosition : new Vector2(0f, 2f);
            caption.rectTransform.sizeDelta = face ? new Vector2(156f, 38f) : new Vector2(150f, 120f);
            caption.color = emptyFace ? EmptyInk
                : face ? (Color)Color.Lerp(SpecialCardPresentation.Accent(special), Color.black, .35f) : Color.white;
            caption.outlineWidth = face ? 0f : .22f;
            caption.outlineColor = new Color32(20, 45, 110, 255);
            button.interactable = IsExtra ? !extraFaceUp : !model.IsMatched;
        }

        private void OnDestroy() { if (model != null) model.Changed -= Changed; }
    }
}
