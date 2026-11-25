using System.Collections;
using System.Collections.Generic;
using Memora.Gameplay;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Views
{
    /// <summary>
    /// Illustrated "Preparar partida" (the approved reference): one large panel in the shared frame, the title on a
    /// blue ribbon over the header, the subtitle, and three section cards with blue headers and round icon badges.
    ///   • Left: "Quantos vão jogar?" (six buttons, 1 to 6, and a line about who plays) and "Dificuldade" (three
    ///     illustrated cards, see GameSetupView.Difficulty.cs).
    ///   • Right: "Nomes e personagens", one card per player that plays (GameSetupView.Cards.cs).
    ///   • Bottom: "Voltar" (blue) and "Iniciar partida" (green, the main action, with sparkles).
    /// The existing objects are reused and only placed and dressed here: the panel, headings, name fields, piece
    /// buttons, "Voltar"/"Iniciar" and the feedback line keep their names, references and listeners, so the controller,
    /// the piece selection and the data sent to the match are unchanged. Every sprite is drawn by code
    /// (<see cref="SetupSprites"/>, <see cref="CelebrationSprites"/>) or comes from the approved menu art; every text
    /// is a TMP label on a clean material of its own (no shared font material is modified).
    /// Positions are in panel units measured from the panel's top-left corner (y down).
    /// </summary>
    public sealed partial class GameSetupView
    {
        // ---- Panel (inside the 1760 x 960 content, which MenuLayoutFitter fits to any window). ----
        private static readonly Vector2 SetupPanelSize = new Vector2(1680f, 940f);
        private const float SetupPanelY = -10f;
        /// <summary>The shared frame at 55%: an 80-unit blue header, 48-unit corners, a thin white rim.</summary>
        private const float SetupFrameScale = .55f;

        // ---- Columns and sections. ----
        private const float LeftX = 40f, LeftWidth = 600f, RightX = 664f, RightWidth = 976f;
        private const float SectionsTop = 132f, CountSectionHeight = 262f, DifficultyTop = 418f, SectionsBottom = 796f;
        private const float SectionRadius = 22f, SectionHeaderHeight = 52f;
        private const float ActionsCenter = 856f;
        private static readonly Vector2 BackSize = new Vector2(310f, 82f), StartSize = new Vector2(540f, 100f);

        // ---- Count buttons. ----
        private static readonly Vector2 CountButtonSize = new Vector2(84f, 98f);
        private const float CountButtonGap = 12f, CountButtonsTop = 70f, CountButtonRadius = 18f;

        // ---- Palette (navy text, blue headers, cream body). ----
        private static readonly Color SetupInk = new Color32(22, 56, 128, 255);
        private static readonly Color SetupSoftInk = new Color32(48, 74, 122, 255);
        private static readonly Color SectionEdge = new Color32(212, 225, 242, 255);
        private static readonly Color SectionFill = new Color32(255, 254, 250, 255);
        private static readonly Color HeaderBlue = new Color32(50, 145, 250, 255);
        private static readonly Color HeaderDeep = new Color32(20, 84, 188, 255);
        private static readonly Color HeaderInk = new Color32(12, 48, 124, 255);
        private static readonly Color BadgeFill = new Color32(230, 241, 255, 255);
        private static readonly Color InfoFill = new Color32(231, 241, 253, 255);
        private static readonly Color IdleEdge = new Color32(166, 199, 240, 255);
        private static readonly Color IdleFill = new Color32(234, 243, 254, 255);
        private static readonly Color IdleInk = new Color32(28, 80, 170, 255);
        private static readonly Color SelectedEdge = new Color32(14, 74, 178, 255);
        private static readonly Color SelectedFill = new Color32(64, 156, 255, 255);
        private static readonly Color SelectedGlow = new Color32(118, 212, 255, 150);
        private static readonly Color RibbonRim = new Color32(112, 192, 255, 255);
        private static readonly Color RibbonBody = new Color32(26, 104, 222, 255);
        private static readonly Color TitleInk = new Color32(10, 44, 120, 255);

        private TMP_FontAsset setupTitleFont, setupBodyFont;
        private RectTransform setupPanel;
        private CanvasGroup setupPanelGroup;
        private Vector2 setupPanelRest;
        private bool illustrated, introPlayed;

        private sealed class CountButton
        {
            public int count;
            public Button button;
            public RectTransform visual;
            public CanvasGroup selected;
            public bool shownSelected;
            public Coroutine motion;
        }
        private readonly List<CountButton> countButtons = new List<CountButton>();

        /// <summary>Count buttons (1 to 6), for tests and previews.</summary>
        public int PlayerCountOptionCount => countButtons.Count;

        private void ApplyIllustratedSkin(RectTransform panel, MenuPanelArt art)
        {
            setupBodyFont = theme.bodyFont != null ? theme.bodyFont : countLabel.font;
            setupTitleFont = theme.titleFont != null ? theme.titleFont : setupBodyFont;
            setupPanel = panel;

            // The panel is now placed by hand: its old layout groups and fitters would fight the new arrangement.
            foreach (LayoutGroup group in panel.GetComponentsInChildren<LayoutGroup>(true)) group.enabled = false;
            foreach (ContentSizeFitter fitter in panel.GetComponentsInChildren<ContentSizeFitter>(true)) fitter.enabled = false;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
            panel.sizeDelta = SetupPanelSize;
            panel.anchoredPosition = new Vector2(0f, SetupPanelY);
            setupPanelRest = panel.anchoredPosition;
            setupPanelGroup = panel.GetComponent<CanvasGroup>();
            if (setupPanelGroup == null) setupPanelGroup = panel.gameObject.AddComponent<CanvasGroup>();

            MemoraPanelStyle.Frame(panel, art, SetupFrameScale);
            BuildTitle(panel, art);
            BuildSubtitle(panel);

            RectTransform quantity = Section(Find("QuantityColumn"), "QuantityColumn", panel, LeftX, SectionsTop, LeftWidth, CountSectionHeight,
                FindText("TeamHeading"), "Quantos vão jogar?", SetupSprites.Group);
            BuildCountSelector(quantity);
            RectTransform difficultyCard = Section(null, "DifficultyColumn", panel, LeftX, DifficultyTop, LeftWidth, SectionsBottom - DifficultyTop,
                null, "Dificuldade", SetupSprites.Gamepad);
            BuildIllustratedDifficulty(difficultyCard);
            RectTransform members = Section(Find("MembersColumn"), "MembersColumn", panel, RightX, SectionsTop, RightWidth, SectionsBottom - SectionsTop,
                FindText("NamesHeading"), "Nomes e personagens", SetupSprites.Person);
            BuildPlayerCards(members);

            BuildActions(panel, art);
            // Between "Voltar" and the left sparkle of "Iniciar partida" (empty unless there is something to say).
            PlaceTopLeft(feedbackLabel.rectTransform, panel, 420f, ActionsCenter - 34f, 510f, 68f);
            CleanTextMaterial.Apply(feedbackLabel, setupBodyFont, 21f, SetupSoftInk, SetupSoftInk, 0f, Color.clear, 0f);
            feedbackLabel.alignment = TextAlignmentOptions.Center;
            feedbackLabel.textWrappingMode = TextWrappingModes.Normal;
            feedbackLabel.enableAutoSizing = true; feedbackLabel.fontSizeMin = 17f; feedbackLabel.fontSizeMax = 21f;
            feedbackLabel.text = string.Empty;

            // Containers emptied by the new arrangement.
            foreach (string name in new[] { "SetupHeader", "SetupContentRow", "SetupActions", "PlayerNames", "PlayerCountControls", "TeamHint" })
            {
                RectTransform leftover = Find(name);
                if (leftover != null) leftover.gameObject.SetActive(false);
            }
            illustrated = true;
        }

        // =====================================================================================================
        // Title and subtitle
        // =====================================================================================================

        /// <summary>"Preparar partida" in white with a fine navy outline on a blue ribbon over the header, a sparkle on each side.</summary>
        private void BuildTitle(RectTransform panel, MenuPanelArt art)
        {
            TMP_Text heading = FindText("Heading");
            if (heading == null) return;
            heading.text = "Preparar partida";
            CleanTextMaterial.Apply(heading, setupTitleFont, 62f, Color.white, TitleInk, .2f, new Color32(8, 34, 100, 220), .55f);
            heading.alignment = TextAlignmentOptions.Center;
            heading.overflowMode = TextOverflowModes.Overflow;
            float text = Mathf.Min(MeasureWidth(heading), 760f);
            float sparkle = art.headerSparkle != null ? art.headerSparkle.rect.width : 48f;
            float width = Mathf.Clamp(text + 2f * (sparkle + 70f), 640f, 960f);
            const float height = 92f;

            RectTransform ribbon = UISkin.NewRect("TitleRibbon", panel, Vector2.zero, Vector2.zero);
            PlaceTopLeft(ribbon, panel, (SetupPanelSize.x - width) * .5f, -30f, width, height);
            float radius = height * .5f;
            Layer("Shadow", ribbon, CelebrationSprites.RoundedShadow, new Color(.04f, .16f, .42f, .32f), radius, -CelebrationSprites.ShadowMargin(radius), new Vector2(0f, -5f));
            Layer("Rim", ribbon, CelebrationSprites.Rounded, RibbonRim, radius, 0f, Vector2.zero);
            Layer("Body", ribbon, CelebrationSprites.RoundedGradient, RibbonBody, radius - 3.5f, 3.5f, Vector2.zero);
            Layer("Gloss", ribbon, CelebrationSprites.RoundedGloss, new Color(1f, 1f, 1f, .55f), radius - 3.5f, 3.5f, Vector2.zero);
            UISkin.Place(heading.rectTransform, ribbon, new Vector2(0f, 3f), new Vector2(width - 2f * (sparkle + 20f), height));
            heading.transform.SetAsLastSibling();
            if (art.headerSparkle == null) return;
            for (int side = -1; side <= 1; side += 2)
            {
                Image spark = UISkin.Picture(side < 0 ? "SparkleLeft" : "SparkleRight", ribbon, art.headerSparkle,
                    new Vector2(side * (text * .5f + 22f + sparkle * .5f), 4f), art.headerSparkle.rect.size);
                // The artwork is the left sparkle; the right one is its mirror.
                spark.rectTransform.localScale = new Vector3(side < 0 ? 1f : -1f, 1f, 1f);
            }
        }

        private void BuildSubtitle(RectTransform panel)
        {
            TMP_Text description = FindText("Description");
            if (description == null) return;
            description.text = "Configure a partida e escolha os personagens.";
            PlaceTopLeft(description.rectTransform, panel, 240f, 84f, SetupPanelSize.x - 480f, 40f);
            CleanTextMaterial.Apply(description, setupBodyFont, 28f, SetupInk, SetupInk, 0f, Color.clear, 0f, .08f);
            description.alignment = TextAlignmentOptions.Center;
            description.enableAutoSizing = true; description.fontSizeMin = 22f; description.fontSizeMax = 28f;
        }

        // =====================================================================================================
        // Sections
        // =====================================================================================================

        /// <summary>
        /// A section card: soft shadow, light edge, near-white body and a blue header (rounded top corners, darker lip)
        /// with a round icon badge and the heading in white with a fine navy outline. Reuses <paramref name="existing"/>
        /// (its old background and effects are switched off) or creates the card.
        /// </summary>
        private RectTransform Section(RectTransform existing, string name, RectTransform panel, float x, float y, float width, float height,
            TMP_Text heading, string title, Sprite icon)
        {
            RectTransform section = existing != null ? existing : UISkin.NewRect(name, panel, Vector2.zero, Vector2.zero);
            PlaceTopLeft(section, panel, x, y, width, height);
            foreach (Graphic graphic in section.GetComponents<Graphic>()) graphic.enabled = false;
            foreach (BaseMeshEffect effect in section.GetComponents<BaseMeshEffect>()) effect.enabled = false;

            RectTransform art = UISkin.NewRect("SectionArt", section, Vector2.zero, Vector2.zero);
            Stretch(art);
            art.SetAsFirstSibling();
            Layer("Shadow", art, CelebrationSprites.RoundedShadow, new Color(.1f, .24f, .48f, .16f), SectionRadius, -CelebrationSprites.ShadowMargin(SectionRadius), new Vector2(0f, -5f));
            Layer("Edge", art, CelebrationSprites.Rounded, SectionEdge, SectionRadius, 0f, Vector2.zero);
            Layer("Body", art, CelebrationSprites.Rounded, SectionFill, SectionRadius - 2.5f, 2.5f, Vector2.zero);
            Image lip = Top("HeaderLip", art, SetupSprites.RoundedTop, HeaderDeep, SectionRadius, SectionHeaderHeight);
            Image band = Top("HeaderBand", art, SetupSprites.RoundedTopGradient, HeaderBlue, SectionRadius, SectionHeaderHeight - 3.5f);
            Image gloss = Top("HeaderGloss", art, CelebrationSprites.RoundedGloss, new Color(1f, 1f, 1f, .5f), SectionRadius, SectionHeaderHeight - 3.5f);
            lip.raycastTarget = band.raycastTarget = gloss.raycastTarget = false;

            // Icon badge: navy ring, white rim, pale blue face, blue icon; it rises a little above the header.
            const float badge = 66f;
            RectTransform badgeRect = UISkin.NewRect("IconBadge", section, Vector2.zero, Vector2.zero);
            PlaceTopLeft(badgeRect, section, 14f, SectionHeaderHeight * .5f - badge * .5f - 2f, badge, badge);
            UISkin.Picture("Ring", badgeRect, SetupSprites.Disc, Vector2.zero, Vector2.one * badge).color = HeaderDeep;
            UISkin.Picture("Rim", badgeRect, SetupSprites.Disc, Vector2.zero, Vector2.one * (badge - 6f)).color = Color.white;
            UISkin.Picture("Face", badgeRect, SetupSprites.Disc, Vector2.zero, Vector2.one * (badge - 12f)).color = BadgeFill;
            Vector2 iconSize = icon.rect.size * (34f / icon.rect.height);
            UISkin.Picture("Icon", badgeRect, icon, new Vector2(0f, -1f), iconSize).color = new Color32(34, 104, 222, 255);

            if (heading == null) heading = UISkin.Label(name.Replace("Column", "Heading"), section, Vector2.zero, Vector2.zero, 30f, setupTitleFont, Color.white, TextAlignmentOptions.MidlineLeft);
            heading.text = title;
            PlaceTopLeft(heading.rectTransform, section, 96f, 0f, width - 116f, SectionHeaderHeight);
            CleanTextMaterial.Apply(heading, setupTitleFont, 30f, Color.white, HeaderInk, .2f, new Color32(10, 40, 110, 200), .45f);
            heading.alignment = TextAlignmentOptions.MidlineLeft;
            heading.margin = new Vector4(0f, 2f, 0f, 0f);
            heading.enableAutoSizing = true; heading.fontSizeMin = 24f; heading.fontSizeMax = 30f;
            heading.gameObject.SetActive(true);
            badgeRect.SetAsLastSibling();
            heading.transform.SetAsLastSibling();
            return section;
        }

        // =====================================================================================================
        // "Quantos vão jogar?": six buttons and the line about who plays
        // =====================================================================================================

        private void BuildCountSelector(RectTransform section)
        {
            float total = CountButtonSize.x * 6f + CountButtonGap * 5f;
            float left = (LeftWidth - total) * .5f;
            for (int i = 0; i < 6; i++)
            {
                int count = i + 1;
                RectTransform root = UISkin.NewRect("PlayerCountOption_" + count, section, Vector2.zero, Vector2.zero);
                PlaceTopLeft(root, section, left + i * (CountButtonSize.x + CountButtonGap), CountButtonsTop, CountButtonSize.x, CountButtonSize.y);
                Image hit = root.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                Button button = root.gameObject.AddComponent<Button>();
                button.targetGraphic = hit;
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => SetPlayerCount(count));

                RectTransform visual = UISkin.NewRect("Visual", root, Vector2.zero, CountButtonSize);
                const float r = CountButtonRadius;
                Layer("Shadow", visual, CelebrationSprites.RoundedShadow, new Color(.1f, .3f, .6f, .2f), r, -CelebrationSprites.ShadowMargin(r), new Vector2(0f, -4f));
                // Idle: pale blue face with a soft blue edge, blue icon and number.
                Layer("IdleEdge", visual, CelebrationSprites.Rounded, IdleEdge, r, 0f, Vector2.zero);
                Layer("IdleFill", visual, CelebrationSprites.Rounded, IdleFill, r - 2.5f, 2.5f, Vector2.zero);
                Layer("IdleGloss", visual, CelebrationSprites.RoundedGloss, new Color(1f, 1f, 1f, .95f), r - 2.5f, 2.5f, Vector2.zero);
                CountFace(visual, "Idle", count, IdleInk, false);
                // Selected (cross-faded): a light halo, a deep blue gradient, white icon and number.
                RectTransform selectedRect = UISkin.NewRect("Selected", visual, Vector2.zero, CountButtonSize);
                CanvasGroup selected = selectedRect.gameObject.AddComponent<CanvasGroup>();
                selected.alpha = 0f;
                selected.blocksRaycasts = selected.interactable = false;
                Layer("Glow", selectedRect, CelebrationSprites.Rounded, SelectedGlow, r + 5f, -5f, Vector2.zero);
                Layer("Edge", selectedRect, CelebrationSprites.Rounded, SelectedEdge, r, 0f, Vector2.zero);
                Layer("Fill", selectedRect, CelebrationSprites.RoundedGradient, SelectedFill, r - 3f, 3f, Vector2.zero);
                Layer("Gloss", selectedRect, CelebrationSprites.RoundedGloss, new Color(1f, 1f, 1f, .75f), r - 3f, 3f, Vector2.zero);
                CountFace(selectedRect, "Face", count, Color.white, true);
                Image light = Layer("HoverLight", visual, CelebrationSprites.Rounded, new Color(1f, 1f, 1f, 0f), r, 0f, Vector2.zero);
                light.transform.SetSiblingIndex(selectedRect.GetSiblingIndex());
                root.gameObject.AddComponent<ButtonHoverGlow>().Configure(light, 0f, .22f, 1.04f, .96f, .18f);

                countButtons.Add(new CountButton { count = count, button = button, visual = visual, selected = selected });
            }

            // The line about who plays, on a pale pill under the buttons (the existing count label, now a sentence).
            RectTransform pill = UISkin.NewRect("CountInfo", section, Vector2.zero, Vector2.zero);
            PlaceTopLeft(pill, section, 46f, CountButtonsTop + CountButtonSize.y + 22f, LeftWidth - 92f, 48f);
            Layer("Fill", pill, CelebrationSprites.Rounded, InfoFill, 24f, 0f, Vector2.zero);
            UISkin.Place(countLabel.rectTransform, pill, new Vector2(0f, 1f), new Vector2(LeftWidth - 132f, 44f));
            CleanTextMaterial.Apply(countLabel, setupBodyFont, 23f, SetupSoftInk, SetupSoftInk, 0f, Color.clear, 0f, .05f);
            countLabel.alignment = TextAlignmentOptions.Center;
            countLabel.margin = Vector4.zero;
            countLabel.enableAutoSizing = true; countLabel.fontSizeMin = 18f; countLabel.fontSizeMax = 23f;
            countLabel.gameObject.SetActive(true);
        }

        /// <summary>The people icon (one, two or a group) over the number.</summary>
        private void CountFace(RectTransform parent, string name, int count, Color ink, bool outlined)
        {
            Sprite icon = count == 1 ? SetupSprites.Person : count == 2 ? SetupSprites.Pair : SetupSprites.Group;
            float iconHeight = 30f;
            Vector2 size = icon.rect.size * (iconHeight / icon.rect.height);
            UISkin.Picture(name + "Icon", parent, icon, new Vector2(0f, 24f), size).color = ink;
            TMP_Text number = UISkin.Label(name + "Number", parent, new Vector2(0f, -15f), new Vector2(CountButtonSize.x, 52f), 44f, setupTitleFont, ink, TextAlignmentOptions.Center);
            number.text = count.ToString();
            if (outlined) CleanTextMaterial.Apply(number, setupTitleFont, 44f, ink, SelectedEdge, .18f, new Color32(8, 50, 140, 200), .45f);
            else CleanTextMaterial.Apply(number, setupTitleFont, 44f, ink, ink, 0f, Color.clear, 0f);
            number.alignment = TextAlignmentOptions.Center;
        }

        /// <summary>The chosen count is highlighted (cross-fade, a short pop); the others are idle.</summary>
        private void RefreshCountButtons()
        {
            foreach (CountButton option in countButtons)
            {
                bool selected = option.count == playerCount;
                if (selected == option.shownSelected && option.motion == null) { option.selected.alpha = selected ? 1f : 0f; continue; }
                option.shownSelected = selected;
                if (option.motion != null) StopCoroutine(option.motion);
                option.motion = null;
                if (!isActiveAndEnabled || !introPlayed)
                {
                    option.selected.alpha = selected ? 1f : 0f;
                    option.visual.localScale = Vector3.one;
                    continue;
                }
                option.motion = StartCoroutine(AnimateCountButton(option, selected));
            }
        }

        private IEnumerator AnimateCountButton(CountButton option, bool selected)
        {
            float from = option.selected.alpha, to = selected ? 1f : 0f;
            yield return UIMotion.Tween(.2f, t =>
            {
                option.selected.alpha = Mathf.Lerp(from, to, UIMotion.EaseOutCubic(t));
                option.visual.localScale = Vector3.one * (selected ? 1f + UIMotion.Bump(t) * .08f : 1f);
            });
            option.selected.alpha = to;
            option.visual.localScale = Vector3.one;
            option.motion = null;
        }

        private void SetCountButtonsBusy(bool value)
        {
            foreach (CountButton option in countButtons) option.button.interactable = !value;
        }

        // =====================================================================================================
        // "Voltar" and "Iniciar partida"
        // =====================================================================================================

        private void BuildActions(RectTransform panel, MenuPanelArt art)
        {
            float backLeft = 74f, startLeft = 1032f;
            ActionButton(backButton, panel, art.continueButton, CelebrationSprites.ArrowBack, new Vector2(46f, 46f),
                backLeft, ActionsCenter - BackSize.y * .5f, BackSize, 40f, MemoraPanelStyle.BlueOutline, "Voltar");
            ActionButton(startButton, panel, art.newGameButton, art.playIcon, new Vector2(62f, 62f),
                startLeft, ActionsCenter - StartSize.y * .5f, StartSize, 46f, MemoraPanelStyle.GreenOutline, "Iniciar partida");
            if (art.headerSparkle == null) return;
            Vector2 size = art.headerSparkle.rect.size * 1.15f;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side < 0 ? startLeft - 22f - size.x * .5f : startLeft + StartSize.x + 22f + size.x * .5f;
                RectTransform spark = UISkin.Picture(side < 0 ? "StartSparkleLeft" : "StartSparkleRight", panel, art.headerSparkle, Vector2.zero, size).rectTransform;
                PlaceTopLeft(spark, panel, x - size.x * .5f, ActionsCenter - size.y * .5f - 6f, size.x, size.y);
                spark.localScale = new Vector3(side < 0 ? 1f : -1f, 1f, 1f);
            }
        }

        /// <summary>
        /// One of the approved capsules (9-sliced, so the rounded ends keep their shape) with a white icon and a white
        /// Titan One label with a fine outline in the capsule's own dark tone. Hover: +3% and a soft light; press: −3%.
        /// </summary>
        private void ActionButton(Button button, RectTransform panel, Sprite capsule, Sprite icon, Vector2 iconSize, float left, float top,
            Vector2 size, float fontSize, Color outline, string text)
        {
            var rect = (RectTransform)button.transform;
            PlaceTopLeft(rect, panel, left, top, size.x, size.y);
            float multiplier = capsule.rect.height / size.y;
            Image image = button.GetComponent<Image>();
            image.sprite = capsule; image.type = Image.Type.Sliced; image.preserveAspect = false;
            image.pixelsPerUnitMultiplier = multiplier;
            image.color = Color.white; image.raycastTarget = true;
            foreach (BaseMeshEffect effect in button.GetComponents<BaseMeshEffect>()) effect.enabled = false;
            MenuButtonFeedback feedback = button.GetComponent<MenuButtonFeedback>();
            if (feedback != null) Destroy(feedback);
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.9f, .93f, .96f);
            colors.disabledColor = new Color(.78f, .8f, .85f, 1f);
            colors.colorMultiplier = 1f; colors.fadeDuration = .1f;
            button.colors = colors;

            RectTransform lightRect = UISkin.NewRect("HoverLight", rect, Vector2.zero, Vector2.zero);
            Stretch(lightRect);
            Image light = lightRect.gameObject.AddComponent<Image>();
            light.sprite = capsule; light.type = Image.Type.Sliced; light.pixelsPerUnitMultiplier = multiplier;
            light.color = new Color(1f, 1f, 1f, 0f); light.raycastTarget = false;
            lightRect.SetAsFirstSibling();
            if (button.GetComponent<ButtonHoverGlow>() == null) button.gameObject.AddComponent<ButtonHoverGlow>().Configure(light, 0f, .14f, 1.03f, .97f, .18f);

            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label == null) return;
            label.text = text;
            CleanTextMaterial.Apply(label, setupTitleFont, fontSize, Color.white, outline, .2f, Color.Lerp(outline, Color.black, .2f), .5f);
            label.alignment = TextAlignmentOptions.Center;
            foreach (BaseMeshEffect effect in label.GetComponents<BaseMeshEffect>()) effect.enabled = false;
            // Measured at its full size (auto-size off), then allowed to shrink a little only if the capsule is too short.
            float textWidth = Mathf.Min(MeasureWidth(label), size.x - iconSize.x - 70f);
            label.enableAutoSizing = true; label.fontSizeMin = fontSize - 10f; label.fontSizeMax = fontSize;
            float group = iconSize.x + 14f + textWidth;
            float start = -group * .5f;
            Image iconImage = UISkin.Picture("Icon", rect, icon, new Vector2(start + iconSize.x * .5f, 2f), iconSize);
            iconImage.color = Color.white;
            UISkin.Place(label.rectTransform, rect, new Vector2(start + iconSize.x + 14f + textWidth * .5f, 3f), new Vector2(textWidth + 12f, size.y * .8f));
            label.transform.SetAsLastSibling();
        }

        // =====================================================================================================
        // Opening
        // =====================================================================================================

        /// <summary>The panel fades in and rises a little; the player cards appear one after another (Cards).</summary>
        private void BeginIntro()
        {
            if (!illustrated || introPlayed || !isActiveAndEnabled) { introPlayed = true; return; }
            introPlayed = true;
            StartCoroutine(Intro());
        }

        private IEnumerator Intro()
        {
            setupPanelGroup.alpha = 0f;
            yield return UIMotion.Tween(.45f, t =>
            {
                float e = UIMotion.EaseOutCubic(t);
                setupPanelGroup.alpha = Mathf.Clamp01(t * 1.6f);
                setupPanel.anchoredPosition = setupPanelRest + Vector2.down * (1f - e) * 26f;
            });
            setupPanelGroup.alpha = 1f;
            setupPanel.anchoredPosition = setupPanelRest;
        }

        // =====================================================================================================
        // Helpers
        // =====================================================================================================

        /// <summary>Places a rect by its top-left corner in the parent's top-left frame (y down), centre pivot.</summary>
        private static void PlaceTopLeft(RectTransform rect, RectTransform parent, float left, float top, float width, float height)
        {
            if (rect.parent != parent) rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(left + width * .5f, -(top + height * .5f));
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(.5f, .5f);
        }

        /// <summary>
        /// A stretched 9-sliced layer inset by <paramref name="inset"/> (negative grows it) and shifted by
        /// <paramref name="offset"/>, its corner radius <paramref name="radius"/> UI units.
        /// </summary>
        private static Image Layer(string name, RectTransform parent, Sprite sprite, Color color, float radius, float inset, Vector2 offset)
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

        /// <summary>A band along the top of <paramref name="parent"/>, <paramref name="height"/> tall, top corners rounded.</summary>
        private static Image Top(string name, RectTransform parent, Sprite sprite, Color color, float radius, float height)
        {
            RectTransform rect = UISkin.NewRect(name, parent, Vector2.zero, Vector2.zero);
            rect.anchorMin = new Vector2(0f, 1f); rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, 1f);
            rect.offsetMin = new Vector2(0f, -height);
            rect.offsetMax = Vector2.zero;
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite; image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(radius);
            image.color = color; image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// Width the label draws for its text: the generated mesh first (works before the first layout), then the
        /// preferred width, then an estimate from the character count; a value far from that estimate is not trusted.
        /// </summary>
        private static float MeasureWidth(TMP_Text label)
        {
            string text = label.text;
            if (string.IsNullOrEmpty(text)) return 0f;
            float estimate = text.Length * label.fontSize * .56f;
            bool Plausible(float w) => !float.IsNaN(w) && !float.IsInfinity(w) && w > estimate * .4f && w < estimate * 2f;
            label.ForceMeshUpdate(true, true);
            float width = label.textInfo != null && label.textInfo.characterCount > 0 ? label.textBounds.size.x : 0f;
            if (!Plausible(width)) width = label.GetPreferredValues(text, 4000f, 400f).x;
            if (!Plausible(width)) width = estimate;
            return width;
        }
    }
}
