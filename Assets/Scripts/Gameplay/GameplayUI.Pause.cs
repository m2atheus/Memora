using Memora.Models;
using Memora.Multiplayer;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>
    /// Pause menu ("Pausa"), built once at startup from Unity components (Image, Button, TMP) and individual sprites:
    ///
    ///   PauseOverlay (soft dim, the board stays visible)
    ///   └ Panel
    ///     ├ Shadow ─ navy drop shadow in the card's own rounded shape
    ///     ├ Body ─ warm cream
    ///     ├ BushLeft / BushRight ─ the main menu panel's bushes, in the bottom corners, behind the buttons
    ///     ├ Header ─ Band (wavy lower edge, vertical gradient IN THE PIECE COLOUR), Lip (deeper strip along the wave),
    ///     │          Rim (light line under it), corner glints, white pause badge + "Pausa", yellow sparks either side
    ///     ├ PauseFeedback ─ "Hora de respirar fundo! ..."
    ///     ├ PlayerCapsule ─ pale tint of the piece colour: the player's own character, "Vez de Nome", "Casa 4 de 15",
    ///     │                 with a yellow spark on each side
    ///     ├ ResumeButton "Continuar" (green, play), SaveExitButton "Salvar e voltar ao menu" (light blue, save),
    ///     │ WithdrawButton "Desistir" (vivid red, flag) ─ same width, height, radius, edge, shadow and hover
    ///     └ Frame ─ outline "tube" IN THE PIECE COLOUR (dark edges, bright middle), on top of every edge it covers
    ///
    /// The piece colour comes from the piece id chosen in the setup (<see cref="SetPausePlayer"/>, never the player's
    /// number) and every coloured part is derived from it by <see cref="PauseMenuShapes.PaletteFor"/>: one menu, six
    /// colours. The buttons keep their own colours ("Desistir" is always red). The procedural sprites are neutral
    /// (<see cref="PauseMenuSprites"/>) and take the colour through Image.color / <see cref="UIVerticalGradient"/>.
    /// The overlay fades and the panel pops in and out (ModalAnimator) and the buttons respond to hover and press
    /// (HudButtonAnimator), all in unscaled time, so everything animates while the match is paused.
    /// </summary>
    public sealed partial class GameplayUI
    {
        /// <summary>
        /// PauseFrame is the stroke of the card's outline tube; PauseRadius the card's outer corner radius. Body and
        /// header reach to the middle of the stroke (<see cref="PauseUnderlap"/>), so the tube, drawn on top, covers
        /// their edges and the card has a single clean edge on each side.
        /// </summary>
        private const float PauseWidth = 640f, PauseFrame = 9f, PauseRadius = 40f, PauseHeaderHeight = 96f;
        private const float PauseUnderlap = PauseFrame * .5f;
        /// <summary>Header wave: amplitude, deeper lip above it, light rim below it.</summary>
        private const float PauseWave = 3.5f, PauseLip = 5f, PauseRim = 2.5f;
        private const float PauseGlintSize = 64f, PauseGlintInset = 7f, PauseSparkSize = 46f, PauseCapsuleSparkSize = 36f;
        /// <summary>Edge thickness shared by every inner element of the pause menu (buttons, capsule).</summary>
        private const float PauseInnerEdge = 3f;
        private static readonly Color PauseCream = new Color32(253, 246, 233, 255);
        private static readonly Color PauseMessageInk = new Color32(92, 88, 128, 255);
        private static readonly Color PauseNameInk = new Color32(28, 40, 110, 255);
        private static readonly Color PauseHouseInk = new Color32(108, 104, 145, 255);
        private const float PauseButtonWidth = 460f, PauseButtonHeight = 76f, PauseButtonGap = 14f, PauseButtonShadow = 10f;
        private const float PauseMessageHeight = 64f, PauseCapsuleWidth = 440f, PauseCapsuleHeight = 84f;
        /// <summary>
        /// Bushes: the main menu's bush sprites at 90 %. Their own clipped edge (9/11 px from the sprite's side, 8 px
        /// from its bottom, measured on the menu art) is placed ON the card's outer edge, and a mask in the body's
        /// shape cuts them; see <see cref="BuildPauseBushes"/>.
        /// </summary>
        private const float PauseBushScale = .9f, PauseBushLeftInset = 9f, PauseBushRightInset = 11f, PauseBushBottomInset = 8f;
        // The ONE look of every "Desistir" button (pause menu and confirmation): vivid "neon" red gradient fill, deep
        // crimson edge, dark-red text outline, and the button's soft shadow turned into a controlled red glow.
        private static readonly Color WithdrawEdge = new Color32(178, 10, 34, 255);
        private static readonly Color WithdrawFill = new Color32(255, 40, 62, 255);
        private static readonly Color WithdrawInk = new Color32(122, 6, 22, 255);
        private static readonly Color WithdrawGlow = new Color(1f, .12f, .2f, .42f);
        /// <summary>Navy tint of every drop shadow (never grey, so no dirty halo on the blue sky or the cream).</summary>
        private static readonly Color ShadowNavy = new Color(.03f, .09f, .26f, 1f);
        private static readonly Color WithdrawDivider = new Color(1f, 1f, 1f, .6f);
        private const float WithdrawFontSize = 32f;
        /// <summary>
        /// Button colour tint on hover: none (a vertex colour cannot exceed 1, so a tint above white would not brighten).
        /// Layered buttons brighten through their HoverLight layer instead (<see cref="HudButtonAnimator"/>).
        /// </summary>
        private static readonly Color ButtonHoverTint = Color.white;

        private Image pauseFrame, pauseCapsuleEdge, pauseCapsuleFill, pauseCapsuleDivider, pauseHeaderLip, pauseHeaderRim;
        private UIVerticalGradient pauseHeaderGradient;
        private readonly Image[] pauseIconBars = new Image[2];
        private TMP_Text pauseTitle;
        private Color pauseAccent;
        private Button withdrawButton;
        /// <summary>Untouched copy of the scene's plain button, cloned by the other modals (arrival card, confirmation).</summary>
        private Button plainButtonTemplate;
        private TMP_Text pauseNameLabel, pauseHouseLabel;
        private string pauseNameText = string.Empty, pauseHouseText = string.Empty;

        /// <summary>
        /// Accent tone the pause card currently uses (<see cref="PauseFrameTone"/> of the active piece). The header,
        /// the outline tube and the capsule are derived from the same piece colour.
        /// </summary>
        public Color PauseFrameColor => pauseFrame != null ? pauseAccent : Color.clear;
        /// <summary>Accent tone used for a piece colour (light colours slightly deepened for contrast).</summary>
        public static Color PauseFrameTone(Color color) => FrameTone(color);
        /// <summary>The two lines of the player capsule ("Vez de Ana", "Casa 4 de 15").</summary>
        public string PausePlayerText => pauseNameLabel != null ? pauseNameLabel.text + " " + pauseHouseLabel.text : string.Empty;
        /// <summary>Top and bottom colours of the header band right now (for checks and previews).</summary>
        public Color PauseHeaderTop => pauseHeaderGradient != null ? pauseHeaderGradient.Top : Color.clear;
        public Color PauseHeaderBottom => pauseHeaderGradient != null ? pauseHeaderGradient.Bottom : Color.clear;

        /// <summary>Height a pill button gets at <paramref name="width"/> (it keeps the sprite's proportions).</summary>
        private static float PillHeight(Sprite sprite, float width) => width / (sprite != null ? sprite.rect.width / sprite.rect.height : 4f);

        private static Color FrameTone(Color color)
        {
            float luminance = .2126f * color.r + .7152f * color.g + .0722f * color.b;
            return luminance > .6f ? Color.Lerp(color, Color.black, .16f) : color;
        }

        private static Color ToColor(PauseMenuShapes.Rgb rgb, float alpha = 1f) => new Color(rgb.R, rgb.G, rgb.B, alpha);

        /// <summary>
        /// Soft drop shadow in the owner's own rounded shape (<see cref="CelebrationSprites.RoundedShadow"/>): it follows
        /// the corners of radius <paramref name="radius"/> exactly, so no square shadow corner pokes out of a pill.
        /// <paramref name="inset"/> is where the owner's visible shape starts inside <paramref name="parent"/>.
        /// </summary>
        private Image RoundedShadow(string name, RectTransform parent, float inset, float radius, Color color, float alpha, Vector2 offset)
            => Layer(name, parent, CelebrationSprites.RoundedShadow, new Color(color.r, color.g, color.b, alpha),
                inset - CelebrationSprites.ShadowMargin(radius), offset, CelebrationSprites.CornerMultiplier(radius));

        /// <summary>A fresh, plain button for other modals (active, no listeners).</summary>
        private Button ClonePlainButton(Transform parent)
        {
            Button button = Instantiate(plainButtonTemplate != null ? plainButtonTemplate : saveExitButton, parent);
            button.gameObject.SetActive(true);
            button.onClick.RemoveAllListeners();
            return button;
        }

        /// <summary>A stretched, non-sliced decoration filling <paramref name="parent"/> (procedural sprites drawn at size).</summary>
        private static Image Fill(string name, RectTransform parent, Sprite sprite, Color color)
        {
            RectTransform rect = NewRect(name, parent, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite; image.type = Image.Type.Simple; image.preserveAspect = false;
            image.color = color; image.raycastTarget = false;
            return image;
        }

        /// <summary>A small decoration anchored at <paramref name="anchor"/>, centred at <paramref name="position"/>, optionally mirrored.</summary>
        private static Image Decoration(string name, RectTransform parent, Sprite sprite, Vector2 anchor, Vector2 position, float size, bool mirror, Color color)
        {
            Image image = Picture(name, parent, sprite, Vector2.zero, new Vector2(size, size));
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.localScale = new Vector3(mirror ? -1f : 1f, 1f, 1f);
            image.color = color;
            return image;
        }

        // =====================================================================================================
        // Build
        // =====================================================================================================

        private void BuildPause(RectTransform content)
        {
            // A soft dim: the board stays visible behind the menu.
            if (pauseOverlay.TryGetComponent(out Image dim)) dim.color = new Color32(16, 43, 73, 150);
            var panel = (RectTransform)pauseOverlay.transform.Find("Panel");
            plainButtonTemplate = Instantiate(saveExitButton, pauseOverlay.transform);
            plainButtonTemplate.name = "PlainButtonTemplate";
            plainButtonTemplate.gameObject.SetActive(false);

            if (panel.TryGetComponent(out Image own)) own.enabled = false;
            foreach (Shadow effect in panel.GetComponents<Shadow>()) effect.enabled = false;
            // Heights from the top: frame, header, message, capsule, three buttons, bottom margin, frame.
            const float pad = 20f, gapAfterMessage = 12f, gapAfterCapsule = 22f, bottom = 34f;
            float buttons = 3f * PauseButtonHeight + 2f * PauseButtonGap;
            float height = PauseFrame + PauseHeaderHeight + pad + PauseMessageHeight + gapAfterMessage + PauseCapsuleHeight
                + gapAfterCapsule + buttons + bottom + PauseFrame;
            panel.sizeDelta = new Vector2(PauseWidth, height);

            // Back to front: ONE navy drop shadow in the card's own rounded shape, the cream body (reaching under the
            // middle of the tube), the bushes; everything else is added above; the tube goes last.
            RoundedShadow("Shadow", panel, 0f, PauseRadius, ShadowNavy, .32f, new Vector2(0f, -8f));
            Image body = Layer("Body", panel, CelebrationSprites.Rounded, PauseCream, PauseUnderlap, Vector2.zero, CelebrationSprites.CornerMultiplier(PauseRadius - PauseUnderlap));
            body.transform.SetAsFirstSibling();
            panel.Find("Shadow").SetAsFirstSibling();
            BuildPauseBushes(panel, body.transform.GetSiblingIndex() + 1);

            BuildPauseHeader(panel);
            float y = height * .5f - PauseFrame - PauseHeaderHeight - pad;

            Place(pauseFeedback.rectTransform, panel, new Vector2(0f, y - PauseMessageHeight * .5f), new Vector2(540f, PauseMessageHeight));
            Style(pauseFeedback, bodyFont, 25f, PauseMessageInk, TextAlignmentOptions.Center);
            pauseFeedback.fontSizeMin = 20f;
            y -= PauseMessageHeight + gapAfterMessage;

            BuildPlayerCapsule(panel, y - PauseCapsuleHeight * .5f);
            y -= PauseCapsuleHeight + gapAfterCapsule;

            // The scene's old status label is not used any more (the capsule replaces it).
            withdrawButton = ClonePlainButton(panel);
            withdrawButton.name = "WithdrawButton";
            withdrawButton.onClick.AddListener(() => WithdrawRequested?.Invoke());
            Button[] order = { resumeButton, saveExitButton, withdrawButton };
            for (int i = 0; i < order.Length; i++)
            {
                Vector2 position = new Vector2(0f, y - PauseButtonHeight * .5f - i * (PauseButtonHeight + PauseButtonGap));
                switch (i)
                {
                    case 0:
                        StylePauseButton(order[i], panel, position, "Continuar", CelebrationSprites.Play, new Color32(28, 128, 40, 255),
                            new Color32(96, 210, 84, 255), true, Color.white, new Color32(22, 95, 18, 255), Color.white, new Color(1f, 1f, 1f, .55f), 36f);
                        break;
                    case 1:
                        StylePauseButton(order[i], panel, position, "Salvar e voltar ao menu", CelebrationSprites.Save, new Color32(52, 120, 222, 255),
                            Color.white, false, new Color32(22, 52, 120, 255), null, new Color32(31, 63, 143, 255), new Color32(120, 160, 225, 255), 30f);
                        // Light-blue gradient (a white fill + exact vertex colours keeps it clean, never greyish).
                        Transform saveFill = order[i].transform.Find("Fill");
                        if (saveFill != null)
                            saveFill.gameObject.AddComponent<UIVerticalGradient>().SetColors(new Color32(234, 245, 255, 255), new Color32(188, 221, 255, 255));
                        break;
                    default:
                        StyleWithdrawButton(order[i], panel, position, new Vector2(PauseButtonWidth, PauseButtonHeight));
                        break;
                }
            }

            // The tube goes last: it only covers the outer PauseFrame units, where nothing but other edges lie.
            pauseFrame = Layer("Frame", panel, PauseMenuSprites.Tube(PauseRadius, PauseFrame), Color.white, 0f, Vector2.zero,
                PauseMenuSprites.TubeMultiplier(PauseRadius));
            pauseFrame.transform.SetAsLastSibling();

            SetPausePlayer(null);
            pauseModal = Modal(pauseOverlay, panel, content, Vector2.zero);
        }

        /// <summary>
        /// The main menu panel's bushes in the bottom corners, behind everything but the body, cut by THIS card's shape.
        /// The bush art comes pre-clipped by the main menu panel's corner, whose radius is larger than this card's inner
        /// corner: aligned with the tube it left a cream crescent in each corner and a light anti-aliased line along the
        /// bottom. Now the art's clipped edge sits on the card's outer edge (so the bushes overfill the corner) and a
        /// stencil mask in the body's own shape (inset to the middle of the tube, same corner as the body) trims them:
        /// they reach the tube everywhere, corners included, and the mask's hard edge lies under the opaque tube.
        /// Skipped when the theme has no bushes.
        /// </summary>
        private void BuildPauseBushes(RectTransform panel, int siblingIndex)
        {
            if (theme == null || (theme.pauseBushLeft == null && theme.pauseBushRight == null)) return;
            RectTransform clip = NewRect("BushClip", panel, Vector2.zero, Vector2.zero);
            clip.anchorMin = Vector2.zero; clip.anchorMax = Vector2.one;
            clip.offsetMin = Vector2.one * PauseUnderlap; clip.offsetMax = -Vector2.one * PauseUnderlap;
            Image shape = clip.gameObject.AddComponent<Image>();
            shape.sprite = CelebrationSprites.Rounded; shape.type = Image.Type.Sliced;
            shape.pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(PauseRadius - PauseUnderlap);
            shape.color = Color.white; shape.raycastTarget = false;
            clip.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            clip.SetSiblingIndex(siblingIndex);

            const float k = PauseBushScale;
            Sprite[] sprites = { theme.pauseBushLeft, theme.pauseBushRight };
            for (int side = 0; side < 2; side++)
            {
                Sprite sprite = sprites[side];
                if (sprite == null) continue;
                Image bush = Picture(side == 0 ? "BushLeft" : "BushRight", clip, sprite, Vector2.zero, sprite.rect.size * k);
                bush.preserveAspect = false;
                RectTransform rect = bush.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(side, 0f);
                // The clip starts PauseUnderlap inside the card: move back out so the art's edge meets the card's edge.
                float inset = -PauseUnderlap - (side == 0 ? PauseBushLeftInset : PauseBushRightInset) * k;
                rect.anchoredPosition = new Vector2(side == 0 ? inset : -inset, -PauseUnderlap - PauseBushBottomInset * k);
            }
        }

        /// <summary>
        /// The coloured header: a band with rounded top corners and a gentle wavy lower edge, coloured by a vertical
        /// gradient of the piece colour; a deeper lip along the wave and a light rim under it; crescent glints in the
        /// top corners; the white pause badge and the white "Pausa" title centred together, with a yellow spark on each
        /// side. Like the body, the band starts under the middle of the tube, so its edge never shows next to it.
        /// </summary>
        private void BuildPauseHeader(RectTransform panel)
        {
            // Hidden part of the header under the tube (from the header's top to the tube's inner edge).
            const float hidden = PauseFrame - PauseUnderlap;
            const float width = PauseWidth - 2f * PauseUnderlap, edge = hidden + PauseHeaderHeight;
            const float height = edge + PauseWave + PauseRim + 1.5f, radius = PauseRadius - PauseUnderlap;
            RectTransform header = NewRect("Header", panel, Vector2.zero, Vector2.zero);
            header.anchorMin = new Vector2(0f, 1f); header.anchorMax = new Vector2(1f, 1f); header.pivot = new Vector2(.5f, 1f);
            header.offsetMin = new Vector2(PauseUnderlap, -PauseUnderlap - height);
            header.offsetMax = new Vector2(-PauseUnderlap, -PauseUnderlap);

            Sprite Part(PauseMenuShapes.HeaderPart part) => PauseMenuSprites.Header(part, width, height, radius, edge, PauseWave, PauseLip, PauseRim);
            Image band = Fill("Band", header, Part(PauseMenuShapes.HeaderPart.Band), Color.white);
            pauseHeaderGradient = band.gameObject.AddComponent<UIVerticalGradient>();
            pauseHeaderLip = Fill("Lip", header, Part(PauseMenuShapes.HeaderPart.Lip), Color.white);
            pauseHeaderRim = Fill("Rim", header, Part(PauseMenuShapes.HeaderPart.Rim), Color.white);
            // Crescent glints hugging the top corners (the right one mirrored).
            Sprite glint = PauseMenuSprites.Glint(PauseGlintSize);
            float glintCentre = PauseGlintInset + PauseGlintSize * .5f;
            Color glintColor = new Color(1f, 1f, 1f, .5f);
            Decoration("GlintLeft", header, glint, new Vector2(0f, 1f), new Vector2(glintCentre, -glintCentre), PauseGlintSize, false, glintColor);
            Decoration("GlintRight", header, glint, new Vector2(1f, 1f), new Vector2(-glintCentre, -glintCentre), PauseGlintSize, true, glintColor);

            TMP_Text title = pauseTitle = FindLabel(panel, "PauseTitle");
            float titleWidth = 150f;
            if (title != null)
            {
                title.text = "Pausa";
                Style(title, titleFont, 54f, Color.white, TextAlignmentOptions.Center);
                title.textWrappingMode = TextWrappingModes.NoWrap;
                titleWidth = Mathf.Min(260f, title.GetPreferredValues("Pausa").x + 8f);
            }
            // Badge + title centred as one group, with 16 units between them; a spark 14 units outside each end.
            const float badge = 52f, gap = 16f, sparkGap = 14f;
            float groupWidth = badge + gap + titleWidth, groupLeft = -groupWidth * .5f;
            float centerY = -hidden - PauseHeaderHeight * .5f + 2f;
            Image icon = Picture("PauseIcon", header, ProceduralSprites.Circle, Vector2.zero, new Vector2(badge, badge));
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(.5f, 1f);
            icon.rectTransform.anchoredPosition = new Vector2(groupLeft + badge * .5f, centerY);
            icon.color = Color.white;
            for (int i = 0; i < 2; i++)
            {
                Image bar = Panel("Bar" + i, icon.rectTransform, new Vector2(-7f + i * 14f, 0f), new Vector2(9f, 24f), Color.white);
                bar.sprite = CelebrationSprites.Rounded; bar.type = Image.Type.Sliced;
                bar.pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(4.5f);
                pauseIconBars[i] = bar;
            }
            if (title != null)
            {
                Place(title.rectTransform, header, Vector2.zero, new Vector2(titleWidth + 20f, 70f));
                title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(.5f, 1f);
                title.rectTransform.anchoredPosition = new Vector2(groupLeft + badge + gap + titleWidth * .5f, centerY + 2f);
                title.transform.SetAsLastSibling();
            }
            Sprite spark = PauseMenuSprites.Spark(PauseSparkSize);
            float sparkX = groupWidth * .5f + sparkGap + PauseSparkSize * .5f;
            Decoration("SparkLeft", header, spark, new Vector2(.5f, 1f), new Vector2(-sparkX, centerY), PauseSparkSize, false, Color.white);
            Decoration("SparkRight", header, spark, new Vector2(.5f, 1f), new Vector2(sparkX, centerY), PauseSparkSize, true, Color.white);

            // "Som" (on/off) on the right of the band, between the spark and the corner glint.
            Memora.Audio.SoundToggle sound = Memora.Audio.SoundToggle.Create(header, PauseSoundSize);
            var soundRect = (RectTransform)sound.transform;
            soundRect.anchorMin = soundRect.anchorMax = new Vector2(.5f, 1f);
            soundRect.anchoredPosition = new Vector2(Mathf.Max(sparkX + PauseSparkSize * .5f + 10f + PauseSoundSize * .5f, PauseSoundX), centerY);
        }

        /// <summary>Speaker button in the pause header (centre x from the header's middle, size).</summary>
        private const float PauseSoundX = 214f, PauseSoundSize = 54f;

        /// <summary>
        /// Player capsule in a pale tint of the piece colour (edge, fill and divider set in <see cref="SetPausePlayer"/>):
        /// the active player's own character (original colours and proportions), the name in navy and the house in a
        /// softer ink; a yellow spark on each side of the capsule.
        /// </summary>
        private void BuildPlayerCapsule(RectTransform panel, float centerY)
        {
            RectTransform capsule = NewRect("PlayerCapsule", panel, new Vector2(0f, centerY), new Vector2(PauseCapsuleWidth, PauseCapsuleHeight));
            float radius = PauseCapsuleHeight * .5f;
            const float e = PauseInnerEdge;
            pauseCapsuleEdge = Layer("Edge", capsule, CelebrationSprites.Rounded, new Color32(178, 206, 240, 255), 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(radius));
            pauseCapsuleFill = Layer("Fill", capsule, CelebrationSprites.Rounded, new Color32(226, 238, 252, 255), e, Vector2.zero, CelebrationSprites.CornerMultiplier(radius - e));
            Image gloss = Layer("Gloss", capsule, CelebrationSprites.RoundedGloss, Color.white, e, Vector2.zero, CelebrationSprites.CornerMultiplier(radius - e));
            gloss.color = new Color(1f, 1f, 1f, .5f);
            float left = -PauseCapsuleWidth * .5f;
            pausePortrait = Picture("Portrait", capsule, null, new Vector2(left + 58f, 2f), new Vector2(50f, 70f));
            pauseCapsuleDivider = Panel("Divider", capsule, new Vector2(left + 102f, 0f), new Vector2(2f, 46f), new Color32(170, 196, 232, 255));
            pauseCapsuleDivider.sprite = null; pauseCapsuleDivider.type = Image.Type.Simple;
            float textLeft = left + 120f, textRight = PauseCapsuleWidth * .5f - 28f;
            float textX = (textLeft + textRight) * .5f, textWidth = textRight - textLeft;
            pauseNameLabel = Label("PlayerName", capsule, new Vector2(textX, 13f), new Vector2(textWidth, 38f), 30f, titleFont, PauseNameInk, TextAlignmentOptions.MidlineLeft);
            pauseNameLabel.textWrappingMode = TextWrappingModes.NoWrap;
            pauseNameLabel.fontSizeMin = 22f;
            pauseHouseLabel = Label("PlayerHouse", capsule, new Vector2(textX, -18f), new Vector2(textWidth, 30f), 22f, bodyFont, PauseHouseInk, TextAlignmentOptions.MidlineLeft);
            pauseHouseLabel.textWrappingMode = TextWrappingModes.NoWrap;

            Sprite spark = PauseMenuSprites.Spark(PauseCapsuleSparkSize);
            float sparkX = PauseCapsuleWidth * .5f + 14f + PauseCapsuleSparkSize * .5f;
            Decoration("CapsuleSparkLeft", panel, spark, new Vector2(.5f, .5f), new Vector2(-sparkX, centerY), PauseCapsuleSparkSize, false, Color.white);
            Decoration("CapsuleSparkRight", panel, spark, new Vector2(.5f, .5f), new Vector2(sparkX, centerY), PauseCapsuleSparkSize, true, Color.white);
        }

        /// <summary>
        /// One construction for the three buttons (same width, height, radius, edge and shadow): a soft rounded shadow in
        /// the edge colour (a child; the button's own image is transparent and only keeps the click area), the coloured
        /// edge (<see cref="PauseInnerEdge"/> thick), the fill (a gentle gradient for the saturated ones), a gloss, the
        /// hover light, the icon, a thin divider and the label. Pressed/disabled tints act on the fill; hover and press
        /// scale/brighten through <see cref="HudButtonAnimator"/>.
        /// </summary>
        private void StylePauseButton(Button button, RectTransform parent, Vector2 position, string text, Sprite icon, Color edge, Color fill,
            bool gradient, Color ink, Color? inkOutline, Color iconColor, Color dividerColor, float fontSize)
            => StyleLayeredButton(button, parent, position, new Vector2(PauseButtonWidth, PauseButtonHeight), text, icon, edge, fill, gradient,
                ink, inkOutline, iconColor, dividerColor, fontSize);

        /// <summary>
        /// A "Desistir" button at any size, with the shared red look (<see cref="WithdrawFill"/> and friends): the
        /// pause menu's and the confirmation's are built here, so they can never drift apart.
        /// </summary>
        private void StyleWithdrawButton(Button button, RectTransform parent, Vector2 position, Vector2 size)
        {
            Image glow = StyleLayeredButton(button, parent, position, size, "Desistir", CelebrationSprites.Flag, WithdrawEdge, WithdrawFill, true,
                Color.white, WithdrawInk, Color.white, WithdrawDivider, WithdrawFontSize);
            // The red glow is the same rounded shadow, centred (no drop offset) so it surrounds the pill evenly.
            glow.color = WithdrawGlow;
            glow.rectTransform.anchoredPosition = new Vector2(0f, 2f);
        }

        /// <summary>
        /// The layered button of the pause menu at any size (<paramref name="size"/> is the visible pill; the button's
        /// rect adds a small margin around it, the click area). Used by the pause menu and the "Desistir" confirmation.
        /// Returns the shadow layer (the "Desistir" style turns it into its red glow).
        /// </summary>
        private Image StyleLayeredButton(Button button, RectTransform parent, Vector2 position, Vector2 size, string text, Sprite icon, Color edge,
            Color fill, bool gradient, Color ink, Color? inkOutline, Color iconColor, Color dividerColor, float fontSize)
        {
            var rect = (RectTransform)button.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            float m = PauseButtonShadow;
            rect.sizeDelta = size + Vector2.one * m * 2f;
            rect.anchoredPosition = position;
            rect.localScale = Vector3.one;
            if (button.TryGetComponent(out LayoutElement element)) element.ignoreLayout = true;
            // Flat uGUI shadows/outlines copy the whole mesh in one dark colour: never used here.
            foreach (Shadow effect in button.GetComponents<Shadow>()) Destroy(effect);
            // The button's own image only keeps the click area: fully transparent, no sprite.
            Image image = button.GetComponent<Image>();
            image.sprite = null; image.type = Image.Type.Simple; image.preserveAspect = false;
            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = true;
            float radius = size.y * .5f;
            const float e = PauseInnerEdge;
            Vector2 lift = new Vector2(0f, 2f);
            Image shadow = RoundedShadow("Shadow", rect, m, radius, Color.Lerp(edge, ShadowNavy, .5f), .26f, new Vector2(0f, -2f));
            Image edgeImage = Layer("Edge", rect, CelebrationSprites.Rounded, edge, m, lift, CelebrationSprites.CornerMultiplier(radius));
            Image fillImage = Layer("Fill", rect, gradient ? CelebrationSprites.RoundedGradient : CelebrationSprites.Rounded, fill, m + e, lift, CelebrationSprites.CornerMultiplier(radius - e));
            Image gloss = Layer("Gloss", rect, CelebrationSprites.RoundedGloss, Color.white, m + e, lift, CelebrationSprites.CornerMultiplier(radius - e));
            gloss.color = new Color(1f, 1f, 1f, gradient ? .7f : .85f);
            // Brightens the fill on hover (white, invisible at rest), under the icon and the label.
            Image light = Layer("HoverLight", rect, CelebrationSprites.Rounded, new Color(1f, 1f, 1f, 0f), m + e, lift, CelebrationSprites.CornerMultiplier(radius - e));
            Image[] layers = { shadow, edgeImage, fillImage, gloss, light };
            for (int i = 0; i < layers.Length; i++) layers[i].transform.SetSiblingIndex(i);
            float left = -size.x * .5f;
            Image iconImage = Picture("Icon", rect, icon, new Vector2(left + 52f, 3f), new Vector2(40f, 40f));
            iconImage.color = iconColor;
            Image divider = Panel("Divider", rect, new Vector2(left + 90f, 2f), new Vector2(3f, 40f), dividerColor);
            divider.sprite = null; divider.type = Image.Type.Simple;
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = text;
                float textLeft = left + 90f + 18f, textRight = size.x * .5f - 26f;
                Place(label.rectTransform, rect, new Vector2((textLeft + textRight) * .5f, 4f), new Vector2(textRight - textLeft, 54f));
                Style(label, titleFont, fontSize, ink, TextAlignmentOptions.Center);
                label.fontSizeMin = 22f;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                foreach (Shadow legacy in label.GetComponents<Shadow>()) legacy.enabled = false;
                if (inkOutline.HasValue)
                {
                    Outline(label, inkOutline.Value, .24f);
                    MemoraPanelStyle.Underlay(label, Color.Lerp(inkOutline.Value, Color.black, .3f));
                }
                else Outline(label, Color.clear, 0f);
                label.transform.SetAsLastSibling();
            }
            ColorBlock colors = button.colors;
            colors.normalColor = colors.selectedColor = colors.highlightedColor = ButtonHoverTint;
            colors.pressedColor = new Color(.86f, .89f, .93f);
            colors.disabledColor = new Color(.74f, .76f, .8f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = .08f;
            button.colors = colors;
            button.transition = Selectable.Transition.ColorTint;
            button.targetGraphic = fillImage;
            // One hover/press animation: the shared animator (scale + light) replaces the generic menu feedback.
            if (button.TryGetComponent(out MenuButtonFeedback feedback)) Destroy(feedback);
            HudButtonAnimator hover = button.GetComponent<HudButtonAnimator>();
            if (hover == null) hover = button.gameObject.AddComponent<HudButtonAnimator>();
            hover.Configure(light);
            return shadow;
        }

        // =====================================================================================================
        // Data
        // =====================================================================================================

        /// <summary>
        /// Colours the card after the piece of the player whose turn it is, read from the piece id chosen in the setup
        /// (never from the player's number). Every coloured part comes from <see cref="PauseMenuShapes.PaletteFor"/>
        /// (hue kept, value/saturation adjusted, so yellow and orange stay golden and readable):
        ///   • header: band gradient (lighter top, deeper bottom), deeper lip along the wave, light rim under it, the
        ///     pause badge's bars, the "Pausa" outline and soft drop;
        ///   • outline tube: the piece colour (the sprite darkens its edges);
        ///   • capsule: pale fill, light edge and divider.
        /// The buttons keep their colours ("Desistir" is always red). Null (no player) uses the default blue.
        /// </summary>
        public void SetPausePlayer(PlayerData player)
        {
            Color piece = player == null ? CardHeader
                : PlayerCharacters.IsValid(player.CharacterId) ? PlayerCharacters.Color(player.CharacterId) : player.Color;
            pauseAccent = FrameTone(piece);
            PauseMenuShapes.Palette palette = PauseMenuShapes.PaletteFor(new PauseMenuShapes.Rgb(piece.r, piece.g, piece.b));
            if (pauseHeaderGradient != null) pauseHeaderGradient.SetColors(ToColor(palette.HeaderTop), ToColor(palette.HeaderBottom));
            if (pauseHeaderLip != null) pauseHeaderLip.color = ToColor(palette.Lip);
            if (pauseHeaderRim != null) pauseHeaderRim.color = ToColor(palette.Rim, .9f);
            foreach (Image bar in pauseIconBars) if (bar != null) bar.color = ToColor(palette.IconBars);
            if (pauseTitle != null)
            {
                Outline(pauseTitle, ToColor(palette.TitleOutline), .24f);
                MemoraPanelStyle.Underlay(pauseTitle, ToColor(palette.TitleShadow, .8f));
            }
            if (pauseFrame != null) pauseFrame.color = ToColor(palette.Frame);
            if (pauseCapsuleEdge != null) pauseCapsuleEdge.color = ToColor(palette.CapsuleEdge);
            if (pauseCapsuleFill != null) pauseCapsuleFill.color = ToColor(palette.CapsuleFill);
            if (pauseCapsuleDivider != null) pauseCapsuleDivider.color = ToColor(palette.Divider);
        }

        /// <summary>"Desistir" is enabled only when the active player can leave right now (e.g. not while a piece walks).</summary>
        public void SetWithdrawAvailable(bool available)
        {
            if (withdrawButton != null) withdrawButton.interactable = available;
        }

        /// <summary>Fills the player capsule with the HUD's active player (portrait, name line and house line).</summary>
        private void RefreshPauseCapsule()
        {
            if (pauseNameLabel != null) pauseNameLabel.text = pauseNameText;
            if (pauseHouseLabel != null) pauseHouseLabel.text = pauseHouseText;
            if (pausePortrait != null) { pausePortrait.sprite = activePortrait.sprite; pausePortrait.enabled = pausePortrait.sprite != null; }
        }
    }
}
