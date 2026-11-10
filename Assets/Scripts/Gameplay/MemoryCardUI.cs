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
    /// A card can also be bound to a special card: same back (indistinguishable while face down), and a coloured
    /// face with an icon and the effect's name once revealed. All motion freezes while the game is paused.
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
        private SpecialCardType special;
        private bool specialFaceUp, specialCelebrated;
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
        private bool Illustrated => !IsSpecial && model != null && model.Data.IllustratedFace;
        public int Index { get; private set; }
        /// <summary>Flipping or still being dealt: clicks wait, so a card is never picked while it is tiny.</summary>
        public bool IsAnimating => flipTime > 0f || entranceTime > 0f;
        public bool IsSpecial => special != SpecialCardType.None;
        public SpecialCardType Special => special;
        /// <summary>Face currently requested (normal card: MemorySession state; special card: revealed).</summary>
        public bool IsFaceUp => IsSpecial ? specialFaceUp : model != null && model.IsFaceUp;
        private bool IsMatched => !IsSpecial && model != null && model.IsMatched;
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
            if (inner != null && (model != null || IsSpecial)) Paint();
        }

        public float FlipSeconds => flipDuration;

        public void Bind(CardModel source, int index, GameManager owner)
        {
            Unbind();
            model = source;
            model.Changed += Changed;
            ResetState(index, owner, model.IsFaceUp);
        }

        /// <summary>Binds a special card. It starts face down and is never part of a pair.</summary>
        public void BindSpecial(SpecialCardType type, int index, GameManager owner)
        {
            if (type == SpecialCardType.None) throw new ArgumentException("A special card needs an effect.", nameof(type));
            Unbind();
            special = type;
            specialFaceUp = false;
            ResetState(index, owner, false);
        }

        /// <summary>Flips a special card face up once; returns false if it was already revealed.</summary>
        public bool RevealSpecial()
        {
            if (!IsSpecial || specialFaceUp) return false;
            specialFaceUp = true;
            flipTime = flipDuration;
            button.interactable = false;
            return true;
        }

        private void Unbind()
        {
            if (model != null) model.Changed -= Changed;
            model = null;
            special = SpecialCardType.None;
            specialFaceUp = specialCelebrated = false;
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
            if (game == null || !game.IsPlaying || (model == null && !IsSpecial)) return;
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
                if (flipTime <= 0f && IsSpecial && specialFaceUp && !specialCelebrated) CelebrateSpecial();
            }
            visual.localScale = new Vector3(x * scale, scale, 1f);

            Vector2 offset = Vector2.zero;
            if (shakeDelay > 0f) shakeDelay -= dt;
            else if (shakeTime > 0f)
            {
                shakeTime = Mathf.Max(0f, shakeTime - dt);
                float decay = shakeTime / .38f;
                offset.x = Mathf.Sin((1f - decay) * Mathf.PI * 6f) * 7f * decay;
                if (!IsMatched) surface.color = Color.Lerp(restRim, MismatchTint, Mathf.Clamp01(decay * 1.6f));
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
            else if (specialCelebrated)
            {
                // Soft highlight in the effect's colour, breathing gently while the message is read.
                Color glowColor = SpecialCardPresentation.Accent(special);
                glowColor.a = Mathf.MoveTowards(glow.color.a, .62f + .14f * Mathf.Sin(Time.unscaledTime * 3.2f), dt * 2.5f);
                glow.color = glowColor;
                if (specialIcon != null)
                {
                    float nudge = special == SpecialCardType.SkipTurn ? 0f : Mathf.Sin(Time.unscaledTime * 5f) * 5f;
                    specialIcon.rectTransform.anchoredPosition = new Vector2(special == SpecialCardType.BackOneHouse ? -nudge : nudge, 0f);
                    specialIcon.rectTransform.localEulerAngles = special == SpecialCardType.SkipTurn
                        ? new Vector3(0f, 0f, -Mathf.Repeat(Time.unscaledTime * 120f, 360f)) : Vector3.zero;
                }
            }
        }

        private void Celebrate()
        {
            badge.gameObject.SetActive(true);
            badge.transform.localScale = Vector3.zero;
            // Educational pairs glow green ("pair found"); the other phases keep their golden glow.
            if (Illustrated) glow.color = MatchGlowGreen;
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
            if (special == SpecialCardType.ForwardOneHouse)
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
            // Special face: an icon disc in the effect's colour (hidden on normal cards and on every back).
            specialDisc = Child("SpecialDisc", visual, ProceduralSprites.Circle, new Vector2(0f, 22f), new Vector2(112f, 112f), false);
            specialDisc.transform.SetSiblingIndex(2);
            specialIcon = Child("SpecialIcon", specialDisc.rectTransform, ProceduralSprites.ForwardArrow, Vector2.zero, new Vector2(78f, 78f), false);
            namePill = Child("NamePill", visual, rounded, NamePillPosition, new Vector2(156f, NamePillHeight), true);
            namePill.transform.SetSiblingIndex(caption.transform.GetSiblingIndex());
            BuildNameLabel();
            badge = Child("MatchBadge", visual, ProceduralSprites.Check, new Vector2(66f, 78f), new Vector2(46f, 46f), false);
            badge.transform.SetAsLastSibling();
            symbol.preserveAspect = true;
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
            bool illustrated = Illustrated;
            symbol.gameObject.SetActive(face && !IsSpecial);
            if (!IsSpecial) symbol.sprite = model.Data.Image;
            // Illustration on top, ending 9 units above the name pill (pill spans y -93..-51; sheet top is 96).
            symbol.rectTransform.anchoredPosition = new Vector2(0f, 25f);
            symbol.rectTransform.sizeDelta = illustrated ? new Vector2(158f, 134f) : new Vector2(130f, 134f);
            specialDisc.gameObject.SetActive(specialFace);
            backArt.SetActive(!face);
            bool emblemBack = backEmblem != null && backEmblem.sprite != null;
            namePill.gameObject.SetActive(face);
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
                string association = IsSpecial ? string.Empty : model.Data.AssociationId;
                Color character = PlayerCharacters.IsValid(association) ? PlayerCharacters.Color(association) : back;
                namePill.color = Color.Lerp(character, Color.white, .72f);
            }
            if (!IsMatched) restRim = surface.color;
            namePill.rectTransform.anchoredPosition = NamePillPosition;
            namePill.rectTransform.sizeDelta = new Vector2(specialFace ? 172f : 164f, NamePillHeight);

            // Card name: its own label inside the pill (dark, bold, one line), above the pill and below nothing.
            bool showName = face && !IsSpecial;
            nameLabel.gameObject.SetActive(showName);
            if (showName)
            {
                ApplyNameFont();
                nameLabel.text = model.Data.DisplayName;
                nameLabel.color = illustrated ? EducationalInk : ink;
            }

            // The shared caption only ever uses the title font: the back's "?" (when there is no emblem) and the
            // special card's title. It never switches fonts, so its material always matches its glyph atlas.
            bool showCaption = specialFace || (!face && !emblemBack);
            caption.gameObject.SetActive(showCaption);
            if (!showCaption) { button.interactable = IsSpecial ? !specialFaceUp : !model.IsMatched; return; }
            caption.text = face ? SpecialCardPresentation.Title(special) : "?";
            TMP_FontAsset font = titleFont ?? bodyFont;
            if (font != null && caption.font != font) { caption.font = font; caption.fontSharedMaterial = font.material; }
            caption.enableAutoSizing = true;
            caption.fontStyle = FontStyles.Normal;
            caption.fontSize = caption.fontSizeMax = face ? 22f : 84f;
            caption.fontSizeMin = face ? 15f : 70f;
            caption.rectTransform.anchoredPosition = face ? NamePillPosition : new Vector2(0f, 2f);
            caption.rectTransform.sizeDelta = face ? new Vector2(156f, 38f) : new Vector2(150f, 120f);
            caption.color = face ? (Color)Color.Lerp(SpecialCardPresentation.Accent(special), Color.black, .35f) : Color.white;
            caption.outlineWidth = face ? 0f : .22f;
            caption.outlineColor = new Color32(20, 45, 110, 255);
            button.interactable = IsSpecial ? !specialFaceUp : !model.IsMatched;
        }

        private void OnDestroy() { if (model != null) model.Changed -= Changed; }
    }
}
