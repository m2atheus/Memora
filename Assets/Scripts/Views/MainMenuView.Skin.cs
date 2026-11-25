using System.Collections;
using Memora.Gameplay;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Views
{
    /// <summary>
    /// One-time restyle of the existing MainMenu objects (no new scene structure): the "Vamos jogar?" panel rebuilt
    /// from the approved reference artwork (MenuPanelArt), the logo with a tagline and a gentle float, and a
    /// slide-in. Every object, name and reference used by the flow (buttons, OnClick, feedback) is preserved.
    /// </summary>
    public sealed partial class MainMenuView
    {
        // ---- "Vamos jogar?" panel, measured on the reference (1672x941 = the menu canvas: 1 px = 1 unit). ----
        /// <summary>
        /// Centre of the panel artwork: (1210.5, 438.5) in the reference, i.e. (x - 836, 470.5 - y) in content space.
        /// Every offset below is "reference position - panel centre" (y up).
        /// </summary>
        private static readonly Vector2 PanelPosition = new Vector2(374.5f, 32f);
        /// <summary>
        /// Blue 3D edge: the body silhouette (its centre is 51 units below the panel centre, the cards are not part
        /// of it) pushed 8 right and 25 down, as measured on the reference.
        /// </summary>
        private static readonly Vector2 DepthOffset = new Vector2(8f, -76f);
        // Shared palette (MemoraPanelStyle): the confirmation and "Preparar partida" use the same values.
        private static Color DepthBlue => MemoraPanelStyle.DepthBlue;
        private static Color TitleOutline => MemoraPanelStyle.TitleOutline;
        private static Color TitleShadow => MemoraPanelStyle.TitleShadow;
        private static Color Navy => MemoraPanelStyle.Navy;
        private static Color FeedbackInk => MemoraPanelStyle.SoftInk;

        private readonly struct MenuButtonLayout
        {
            public readonly Vector2 Position, LabelOffset, LabelSize, IconOffset;
            public readonly Color Text, Outline;
            public MenuButtonLayout(Vector2 position, Vector2 labelOffset, Vector2 labelSize, Vector2 iconOffset, Color text, Color outline)
            { Position = position; LabelOffset = labelOffset; LabelSize = labelSize; IconOffset = iconOffset; Text = text; Outline = outline; }
        }

        // Positions relative to the panel centre; icon and label offsets relative to each button's centre.
        private static readonly MenuButtonLayout NewGameLayout = new MenuButtonLayout(new Vector2(0f, 29.5f),
            new Vector2(46.5f, 4f), new Vector2(330f, 64f), new Vector2(-175f, 1.5f), Color.white, new Color32(22, 95, 18, 255));
        private static readonly MenuButtonLayout ContinueLayout = new MenuButtonLayout(new Vector2(1f, -108.5f),
            new Vector2(45.5f, 11f), new Vector2(330f, 60f), new Vector2(-169.5f, 4.5f), Color.white, new Color32(10, 60, 150, 255));
        private static readonly MenuButtonLayout ExitLayout = new MenuButtonLayout(new Vector2(.5f, -236.5f),
            new Vector2(18f, 6.5f), new Vector2(220f, 60f), new Vector2(-158.5f, 4f), new Color32(16, 45, 120, 255), Color.clear);
        private static readonly Vector2 SparkleOffset = new Vector2(-136f, 59.5f);
        /// <summary>
        /// The three cards above the header (art.topOrnament, drawn at 2x): 360 x 140 units, centred on the title column
        /// (4.5 right of the panel centre), its top 6 units above the panel's top edge. The cards rest on the header's
        /// white rim, in front of it, so the blue band never covers them.
        /// </summary>
        private static readonly Vector2 OrnamentPosition = new Vector2(4.5f, 336.5f), OrnamentSize = new Vector2(360f, 140f);
        private const float ButtonFontSize = 54f;

        private static readonly Vector2 ConfirmSize = new Vector2(760f, 470f);
        private const float ConfirmHeader = 108f;
        /// <summary>"Começar de novo?": the approved frame at 80%, compact; buttons side by side.</summary>
        private static readonly Vector2 ConfirmFrameSize = new Vector2(720f, 450f);
        private const float ConfirmScale = .8f;
        private static readonly Vector2 ConfirmButtonSize = new Vector2(300f, 86f);
        /// <summary>"Recordes": centred under the tagline, in the left column (LeftContent units).</summary>
        private static readonly Vector2 RecordsButtonPosition = new Vector2(0f, -205f);
        private static readonly Vector2 RecordsButtonSize = new Vector2(340f, 84f);
        /// <summary>"Som" button: top-left corner of the content (content units), clear of the logo and the clouds' text.</summary>
        private static readonly Vector2 SoundButtonPosition = new Vector2(72f, -68f);
        private const float SoundButtonSize = 88f;
        private RectTransform recordsRect;
        private Vector2 recordsPosition;

        private ModalAnimator confirmationModal;
        private RectTransform menuCard, logo, tagline;
        private Vector2 menuCardPosition, logoPosition;

        private void ApplySkin()
        {
            var card = feedbackLabel.transform.parent as RectTransform;
            Canvas canvas = feedbackLabel.canvas != null ? feedbackLabel.canvas.rootCanvas : null;
            if (card == null || canvas == null) return;
            var content = (RectTransform)card.parent;
            Sprite rounded = theme != null && theme.roundedPanel != null ? theme.roundedPanel
                : card.TryGetComponent(out Image cardImage) ? cardImage.sprite : null;
            TMP_FontAsset title = theme != null && theme.titleFont != null ? theme.titleFont : feedbackLabel.font;
            TMP_FontAsset body = theme != null && theme.bodyFont != null ? theme.bodyFont : feedbackLabel.font;
            Color ink = Pick(t => t.ink, new Color32(36, 70, 108, 255));
            Color greenOutline = Pick(t => t.greenOutline, new Color32(25, 110, 30, 255));
            Color navy = Pick(t => t.navyOutline, new Color32(20, 48, 120, 255));

            // Light ambience behind the content: a few slow clouds and twinkles.
            var ambience = UISkin.NewRect("Ambience", canvas.transform, Vector2.zero, Vector2.zero);
            ambience.anchorMin = Vector2.zero; ambience.anchorMax = Vector2.one;
            ambience.SetSiblingIndex(content.GetSiblingIndex());
            ambience.gameObject.AddComponent<AmbientDecor>().Build(theme, null);

            Color skyOutline = Pick(t => t.skyTitleOutline, new Color32(16, 46, 112, 255));
            MenuPanelArt art = theme != null ? theme.menuPanelArt : null;
            if (art != null && art.IsComplete) BuildMenuPanel(card, art, body);
            else Debug.LogWarning("MenuPanelArt ausente ou incompleto no GameplayTheme: o painel \"Vamos jogar?\" mantém o visual da cena.", this);

            // ---- Logo + tagline on the left. ----
            Transform left = content.Find("LeftContent");
            Transform logoTransform = left != null ? left.Find("PackageMemoraLogo") : null;
            if (logoTransform != null)
            {
                logo = (RectTransform)logoTransform;
                logo.anchoredPosition = new Vector2(0f, 92f);
                logoPosition = logo.anchoredPosition;
                TMP_Text hint = FindLabel(card, "MenuHint");
                if (hint != null)
                {
                    hint.gameObject.SetActive(true);
                    hint.text = "Uma equipe. Muitas descobertas.";
                    UISkin.Place(hint.rectTransform, left, new Vector2(0f, -100f), new Vector2(760f, 60f));
                    UISkin.Style(hint, title, 34f, Color.white, TextAlignmentOptions.Center);
                    UISkin.SetOutline(hint, navy, .22f);
                    tagline = hint.rectTransform;
                }
            }

            // ---- "Recordes" under the tagline, and the "Melhores tempos" screen it opens (above everything). ----
            recordsButton = BuildRecordsButton(left != null ? left : content, left != null ? RecordsButtonPosition : new Vector2(-375f, -300f), body);
            records = RankingUI.Create(canvas.transform, content, theme, catalog, body);

            // ---- "Som": round speaker button in the free sky of the top-left corner. ----
            Memora.Audio.SoundToggle sound = Memora.Audio.SoundToggle.Create(content, SoundButtonSize);
            var soundRect = (RectTransform)sound.transform;
            soundRect.anchorMin = soundRect.anchorMax = new Vector2(0f, 1f);
            soundRect.anchoredPosition = SoundButtonPosition;
            // Behind the rest of the content: dialogs opened over the menu also cover it.
            soundRect.SetAsFirstSibling();

            // ---- Confirmation: the approved frame and buttons ("Novo jogo" green, "Cancelar" blue). ----
            if (confirmationPanel.TryGetComponent(out Image dim)) dim.color = Pick(t => t.pauseDim, new Color32(16, 43, 73, 150));
            var confirmCard = (RectTransform)confirmationTitle.transform.parent;
            if (art != null && art.HasFrame) BuildConfirmation(confirmCard, art, body);
            else BuildLegacyConfirmation(confirmCard, rounded, title, body, ink, greenOutline, skyOutline);
            confirmationModal = confirmationPanel.GetComponent<ModalAnimator>();
            if (confirmationModal == null) confirmationModal = confirmationPanel.AddComponent<ModalAnimator>();
            // The card is already scaled by the panel's own layout fitter, so the modal only fades.
            confirmationModal.Configure(null, null, theme != null ? theme.modalSeconds * .8f : .2f);
        }

        /// <summary>
        /// "Começar de novo?" in the approved language: frame with blue header and sparkles, the message centred on
        /// the cream body, then "Cancelar" (secondary, blue) and "Novo jogo" (primary, green with the play icon).
        /// </summary>
        private void BuildConfirmation(RectTransform card, MenuPanelArt art, TMP_FontAsset font)
        {
            card.sizeDelta = ConfirmFrameSize;
            MemoraPanelStyle.Frame(card, art, ConfirmScale);
            MemoraPanelStyle.HeaderTitle(confirmationTitle, card, art, ConfirmScale, font, 50f, 480f);
            float top = ConfirmFrameSize.y * .5f;
            float bodyTop = top - MemoraPanelStyle.HeaderHeight(art, ConfirmScale);
            float buttonsY = -top + 40f + ConfirmButtonSize.y * .5f;
            float buttonsTop = buttonsY + ConfirmButtonSize.y * .5f;
            UISkin.Place(confirmationMessage.rectTransform, card, new Vector2(0f, (bodyTop + buttonsTop) * .5f), new Vector2(600f, bodyTop - buttonsTop - 20f));
            UISkin.Style(confirmationMessage, font, 28f, Navy, TextAlignmentOptions.Center);
            confirmationMessage.fontSizeMin = 22f;
            var actions = (RectTransform)cancelButton.transform.parent;
            if (actions.TryGetComponent(out LayoutGroup actionLayout)) actionLayout.enabled = false;
            UISkin.Place(actions, card, Vector2.zero, ConfirmFrameSize);
            float x = ConfirmButtonSize.x * .5f + 12f;
            UISkin.Place((RectTransform)cancelButton.transform, actions, new Vector2(-x, buttonsY), ConfirmButtonSize);
            UISkin.Place((RectTransform)confirmButton.transform, actions, new Vector2(x, buttonsY), ConfirmButtonSize);
            MemoraPanelStyle.CapsuleButton(cancelButton, art.continueButton, null, ConfirmButtonSize, font, 38f, Color.white, MemoraPanelStyle.BlueOutline);
            MemoraPanelStyle.CapsuleButton(confirmButton, art.newGameButton, art.playIcon, ConfirmButtonSize, font, 38f, Color.white, MemoraPanelStyle.GreenOutline);
        }

        /// <summary>Previous confirmation look, kept only for a theme without the panel artwork.</summary>
        private void BuildLegacyConfirmation(RectTransform confirmCard, Sprite rounded, TMP_FontAsset title, TMP_FontAsset body, Color ink, Color greenOutline, Color skyOutline)
        {
            // Same deep-blue palette as the menu card it opens over.
            UISkin.HeaderCard(confirmCard, rounded, ConfirmSize, ConfirmHeader, Pick(t => t.skyFrame, new Color32(36, 99, 196, 255)),
                Pick(t => t.skyBody, new Color32(251, 249, 244, 255)), Pick(t => t.skyRim, new Color32(236, 244, 255, 255)));
            UISkin.Place(confirmationTitle.rectTransform, confirmCard, new Vector2(0f, UISkin.HeaderCenter(ConfirmSize, ConfirmHeader) + 2f), new Vector2(680f, 70f));
            UISkin.Style(confirmationTitle, title, 44f, Color.white, TextAlignmentOptions.Center);
            UISkin.SetOutline(confirmationTitle, skyOutline, .2f);
            UISkin.Place(confirmationMessage.rectTransform, confirmCard, new Vector2(0f, 18f), new Vector2(640f, 110f));
            UISkin.Style(confirmationMessage, body, 27f, ink, TextAlignmentOptions.Center);
            var actions = (RectTransform)cancelButton.transform.parent;
            if (actions.TryGetComponent(out LayoutGroup actionLayout)) actionLayout.enabled = false;
            UISkin.Place(actions, confirmCard, Vector2.zero, ConfirmSize);
            UISkin.PillButton(cancelButton, theme != null ? theme.menuSilver : null, actions, new Vector2(-170f, -142f), 300f, null, title, 32f, ink, null);
            UISkin.PillButton(confirmButton, theme != null ? theme.menuGreen : null, actions, new Vector2(170f, -142f), 300f, null, title, 34f, Color.white, greenOutline);
        }

        /// <summary>
        /// "Vamos jogar?" panel as in the reference: the blue 3D edge behind, the panel artwork (blue header with a clean
        /// top and sparkles, cream body, bushes), the three cards as a separate ornament resting on the header, the
        /// title in white with a navy outline, the three capsule
        /// buttons with their icons, and the feedback line between the bushes. The player-count line is not shown.
        /// </summary>
        private void BuildMenuPanel(RectTransform card, MenuPanelArt art, TMP_FontAsset font)
        {
            menuCard = card;
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, .5f);
            card.sizeDelta = art.panel.rect.size;
            card.anchoredPosition = PanelPosition;
            menuCardPosition = card.anchoredPosition;
            // The old card graphics give way to the artwork (the root keeps its RectTransform and children).
            if (card.TryGetComponent(out Image root)) root.enabled = false;
            foreach (Shadow effect in card.GetComponents<Shadow>()) effect.enabled = false;

            Image panel = UISkin.Picture("PanelArt", card, art.panel, Vector2.zero, art.panel.rect.size);
            panel.transform.SetAsFirstSibling();
            // The cards are their own layer, in front of the panel (the header no longer hides their lower half).
            if (art.topOrnament != null)
            {
                Image ornament = UISkin.Picture("TopOrnament", card, art.topOrnament, OrnamentPosition, OrnamentSize);
                ornament.transform.SetSiblingIndex(panel.transform.GetSiblingIndex() + 1);
            }
            Image depth = UISkin.Picture("PanelDepth", card, art.panelDepth, DepthOffset, art.panelDepth.rect.size);
            depth.color = DepthBlue;
            UISkin.AddShadow(depth, new Vector2(0f, -8f), .28f);
            depth.transform.SetAsFirstSibling();

            TMP_Text heading = FindLabel(card, "MenuHeading");
            if (heading != null)
            {
                heading.gameObject.SetActive(true);
                heading.text = "Vamos jogar?";
                // Same footprint as the reference title (about 444 x 85 with its outline), between the two sparkles.
                UISkin.Place(heading.rectTransform, card, new Vector2(4.5f, 225f), new Vector2(440f, 90f));
                MemoraPanelStyle.ArtLabel(heading, font, 66f, 54f, Color.white, TitleOutline, .3f);
                MemoraPanelStyle.Underlay(heading, TitleShadow);
            }

            var buttons = (RectTransform)newGameButton.transform.parent;
            if (buttons.TryGetComponent(out LayoutGroup layout)) layout.enabled = false;
            UISkin.Place(buttons, card, Vector2.zero, card.sizeDelta);
            StyleArtButton(newGameButton, buttons, art.newGameButton, art.playIcon, NewGameLayout, font);
            StyleArtButton(continueButton, buttons, art.continueButton, art.folderIcon, ContinueLayout, font);
            StyleArtButton(exitButton, buttons, art.exitButton, art.exitIcon, ExitLayout, font);
            if (art.newGameSparkle != null)
            {
                Image sparkle = UISkin.Picture("Sparkle", newGameButton.transform, art.newGameSparkle, SparkleOffset, art.newGameSparkle.rect.size);
                sparkle.transform.SetAsLastSibling();
            }
            RefreshLabels();

            // Status messages (save found, errors) stay available, quietly, between the bushes.
            UISkin.Place(feedbackLabel.rectTransform, card, new Vector2(0f, -336f), new Vector2(300f, 44f));
            UISkin.Style(feedbackLabel, font, 20f, FeedbackInk, TextAlignmentOptions.Center);
            feedbackLabel.fontSizeMin = 16f;
            feedbackLabel.transform.SetAsLastSibling();

            // Removed from this design on purpose.
            Transform players = card.Find("LocalPlayers");
            if (players != null) players.gameObject.SetActive(false);
        }

        /// <summary>
        /// A scene button dressed with its capsule artwork (text-free), an icon on the left and a TMP label. OnClick,
        /// navigation and the button object are untouched; hover/press stay small (MenuButtonFeedback scale and a
        /// light press tint), and a disabled button greys out.
        /// </summary>
        private static void StyleArtButton(Button button, Transform parent, Sprite capsule, Sprite icon, MenuButtonLayout look, TMP_FontAsset font)
        {
            var rect = (RectTransform)button.transform;
            UISkin.Place(rect, parent, look.Position, capsule.rect.size);
            Image image = button.GetComponent<Image>();
            image.sprite = capsule; image.type = Image.Type.Simple; image.preserveAspect = false;
            image.color = Color.white; image.raycastTarget = true;
            MemoraPanelStyle.Interaction(button, image);

            Image iconImage = UISkin.Picture("Icon", rect, icon, look.IconOffset, icon.rect.size);
            iconImage.transform.SetAsFirstSibling();

            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                UISkin.Place(label.rectTransform, rect, look.LabelOffset, look.LabelSize);
                MemoraPanelStyle.ArtLabel(label, font, ButtonFontSize, 44f, look.Text, look.Outline, look.Outline.a > 0f ? .26f : 0f);
                // White labels get the same soft 3D drop as the title, in their own outline colour.
                if (look.Outline.a > 0f) MemoraPanelStyle.Underlay(label, Color.Lerp(look.Outline, Color.black, .25f));
                foreach (Shadow legacy in label.GetComponents<Shadow>()) legacy.enabled = false;
                label.transform.SetAsLastSibling();
            }
        }

        // ---- "Recordes", measured on the approved reference (1748 x 435 px → 340 x 84 units, 0.195 unit per px). ----
        private static readonly Color RecordsFrame = Color.white;                          // outer frame #FFFFFF
        private static readonly Color RecordsRim = new Color32(229, 155, 0, 255);         // inner golden rim #E59B00
        private static readonly Color RecordsShadow = new Color32(14, 70, 150, 56);       // discreet shadow under the frame
        private static readonly Color RecordsInk = new Color32(16, 43, 96, 255);          // lettering #102B60
        private const float RecordsFrameWidth = 4f, RecordsRimWidth = 2.5f;
        private const float RecordsFontSize = 42f, RecordsFontDilate = .2f, RecordsTextMaxWidth = 196f;
        private const float RecordsGlossRest = .45f, RecordsGlossHover = .65f;
        // Positions from the button centre (y up), as in the reference.
        private static readonly Vector2 RecordsIconPosition = new Vector2(-96f, -1f), RecordsIconSize = new Vector2(65f, 65f);
        private static readonly Vector2 RecordsStrokesPosition = new Vector2(-66f, 15f), RecordsStrokesSize = new Vector2(24f, 24f);
        private static readonly Vector2 RecordsReflectionPosition = new Vector2(-135.7f, 20.6f), RecordsReflectionSize = new Vector2(45f, 28f);
        private static readonly Vector2 RecordsBandPosition = new Vector2(103f, 0f), RecordsBandSize = new Vector2(26f, 120f);
        private const float RecordsBandAngle = -22f, RecordsBandAlpha = .35f, RecordsTextCenter = 42f;

        /// <summary>
        /// "Recordes", reproducing the approved reference with independent pieces (procedural sprites with real
        /// transparency; the reference image is not used, the blue sky is not part of any asset):
        ///   • a discreet soft shadow, the white outer frame, the thin golden inner rim (#E59B00);
        ///   • the body: butter-gold gradient (#FFF6D5 → #FFE68B → #FFD43B), masked to its own capsule, with the soft
        ///     top gloss and a diagonal light band on the right; white reflections (stroke + dot) at the top-left;
        ///   • the stopwatch (golden case outlined in navy, cream face, navy hand) and three golden strokes beside it;
        ///   • "Recordes" in navy #102B60, rounded font of the menu buttons made heavier with a small face dilate on a
        ///     material of its own (no faux bold, no outline, no shadow: crisp at the real size);
        ///   • hover +3% and a slightly brighter gloss, press −3%, ~0.15 s each way; nothing loops.
        /// Same place (under the tagline, centred on the logo) and the same click.
        /// </summary>
        private Button BuildRecordsButton(Transform parent, Vector2 position, TMP_FontAsset font)
        {
            RectTransform rect = UISkin.NewRect("RecordsButton", parent, position, RecordsButtonSize);
            recordsRect = rect;
            recordsPosition = position;
            float radius = RecordsButtonSize.y * .5f, bodyInset = RecordsFrameWidth + RecordsRimWidth;
            RecordsLayer("Shadow", rect, CelebrationSprites.RoundedShadow, RecordsShadow, -CelebrationSprites.ShadowMargin(radius), new Vector2(0f, -4f), radius);
            Image frame = RecordsLayer("Frame", rect, CelebrationSprites.Rounded, RecordsFrame, 0f, Vector2.zero, radius);
            RecordsLayer("GoldRim", rect, CelebrationSprites.Rounded, RecordsRim, RecordsFrameWidth, Vector2.zero, radius - RecordsFrameWidth);
            Image body = RecordsLayer("Body", rect, CelebrationSprites.RoundedButter, Color.white, bodyInset, Vector2.zero, radius - bodyInset);
            // The gloss and the light band stay inside the body's own rounded shape.
            body.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var bodyRect = (RectTransform)body.transform;
            Image gloss = RecordsLayer("Gloss", bodyRect, CelebrationSprites.RoundedGloss, Color.white, 0f, Vector2.zero, radius - bodyInset);
            gloss.color = new Color(1f, 1f, 1f, RecordsGlossRest);
            Image band = UISkin.Picture("LightBand", bodyRect, CelebrationSprites.ShineBand, RecordsBandPosition, RecordsBandSize);
            band.preserveAspect = false;
            band.color = new Color(1f, 1f, 1f, RecordsBandAlpha);
            band.rectTransform.localEulerAngles = new Vector3(0f, 0f, RecordsBandAngle);
            Image reflections = UISkin.Picture("Reflections", rect, CelebrationSprites.ShineMarks, RecordsReflectionPosition, RecordsReflectionSize);
            reflections.preserveAspect = false;
            Image hit = rect.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;

            Image icon = UISkin.Picture("Icon", rect, CelebrationSprites.StopwatchNavy, RecordsIconPosition, RecordsIconSize);
            Image strokes = UISkin.Picture("Strokes", rect, CelebrationSprites.RecordStrokes, RecordsStrokesPosition, RecordsStrokesSize);
            TMP_Text label = UISkin.Label("Label", rect, Vector2.zero, new Vector2(RecordsTextMaxWidth + 10f, 60f), RecordsFontSize, font, RecordsInk, TextAlignmentOptions.Center);
            label.text = "Recordes";
            CleanTextMaterial.Apply(label, font, RecordsFontSize, RecordsInk, RecordsInk, 0f, Color.clear, 0f, RecordsFontDilate);
            // The reference's text block is about 180 units wide; a wider font never runs into the stopwatch.
            float width = label.GetPreferredValues(label.text).x;
            if (width > RecordsTextMaxWidth) label.fontSize = label.fontSizeMax = RecordsFontSize * RecordsTextMaxWidth / width;
            label.rectTransform.anchoredPosition = new Vector2(RecordsTextCenter, 1f);
            label.transform.SetAsLastSibling();

            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = body;
            ColorBlock colors = button.colors;
            colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.96f, .94f, .88f);
            colors.disabledColor = new Color(.82f, .82f, .84f, 1f);
            colors.fadeDuration = .15f;
            button.colors = colors;
            // Its own soft motion: +3% on hover, −3% while pressed, ~0.15 s (no MenuButtonFeedback here).
            rect.gameObject.AddComponent<ButtonHoverGlow>().Configure(gloss, RecordsGlossRest, RecordsGlossHover, 1.03f, .97f, .15f);
            frame.raycastTarget = icon.raycastTarget = strokes.raycastTarget = reflections.raycastTarget = band.raycastTarget = false;
            return button;
        }

        private static Image RecordsLayer(string name, RectTransform parent, Sprite sprite, Color color, float inset, Vector2 offset, float radius)
        {
            RectTransform rect = UISkin.NewRect(name, parent, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset) + offset;
            rect.offsetMax = new Vector2(-inset, -inset) + offset;
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite; image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(Mathf.Max(1f, radius));
            image.color = color; image.raycastTarget = false;
            return image;
        }

        private IEnumerator Start()
        {
            if (menuCard == null) yield break;
            // The whole content already fades in (MenuEntrance); the card slides in and the logo pops gently.
            float seconds = .55f;
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                float t = elapsed / seconds;
                menuCard.anchoredPosition = menuCardPosition + Vector2.right * (1f - UIMotion.EaseOutCubic(t)) * 70f;
                if (logo != null) logo.localScale = Vector3.one * Mathf.LerpUnclamped(.9f, 1f, UIMotion.EaseOutBack(Mathf.Clamp01(t * 1.2f)));
                if (tagline != null) tagline.anchoredPosition = new Vector2(0f, -100f - (1f - UIMotion.EaseOutCubic(Mathf.Clamp01((t - .25f) / .75f))) * 18f);
                if (recordsRect != null) recordsRect.anchoredPosition = recordsPosition + Vector2.down * (1f - UIMotion.EaseOutCubic(Mathf.Clamp01((t - .35f) / .65f))) * 18f;
                yield return null;
            }
            if (recordsRect != null) recordsRect.anchoredPosition = recordsPosition;
            menuCard.anchoredPosition = menuCardPosition;
            if (logo != null)
            {
                logo.localScale = Vector3.one;
                logo.anchoredPosition = logoPosition;
                logo.gameObject.AddComponent<IdleFloat>().Configure(6f, 4.2f, .008f);
            }
            if (tagline != null) tagline.anchoredPosition = new Vector2(0f, -100f);
        }

        private Color Pick(System.Func<GameplayTheme, Color> pick, Color fallback) => theme != null ? pick(theme) : fallback;

        private static TMP_Text FindLabel(Transform root, string name)
        {
            foreach (TMP_Text label in root.GetComponentsInChildren<TMP_Text>(true))
                if (label.name == name) return label;
            return null;
        }
    }
}
