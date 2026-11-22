using Memora.Core;
using Memora.Models;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>
    /// One-time restyle of the existing BoardGameplay hierarchy: a single integrated HUD bar (player | house | team)
    /// plus one pause button, illustrated modal panels, a large challenge panel sized around its card grid, a
    /// compact player-coloured header and a feedback strip. Existing objects, names and serialized references are
    /// kept; only presentation changes. All sizes live in the 1760x960 content space (see ChallengePanelLayout).
    /// </summary>
    public sealed partial class GameplayUI
    {
        private static readonly Vector2 ChallengePanelPosition = new Vector2(0f, ChallengePanelLayout.RestingY);
        // HUD row: one bar with three segments and the pause button, all the same height.
        private const float HudBarWidth = 1440f, HudPauseWidth = 172f, HudSpacing = 14f, HudPadding = 6f;
        private const float PlayerSegmentWidth = 520f, HouseSegmentWidth = 450f, DividerWidth = 2f;
        private const float TeamSegmentWidth = HudBarWidth - 2f * HudPadding - PlayerSegmentWidth - HouseSegmentWidth - 2f * DividerWidth;
        /// <summary>Opacity of the HUD info bar while a challenge has the focus (the pause button stays opaque).</summary>
        private const float HudDimmedAlpha = .6f;
        private RectTransform challengePanel, challengeBody, challengeGrid;
        private float pairRowY, pairRight;
        private CanvasGroup hudInfo;
        private Image playerSegment, turnPill, houseStar;
        private Coroutine hudFade;
        private int shownPairs = -1, pairTotal = 1;
        private static readonly Vector2 PauseCardSize = new Vector2(680f, 540f);
        private const float PauseHeader = 112f;
        private Image pausePortrait;
        // The pause card follows the same deep-blue palette as the main menu and the setup screen.
        private Color CardHeader => Pick(t => t.skyFrame, new Color32(36, 99, 196, 255));
        private Color CardHeaderDeep => Pick(t => t.skyTitleOutline, new Color32(16, 46, 112, 255));

        private ModalAnimator challengeModal, pauseModal, completionModal;
        private AmbientDecor ambience;
        private RectTransform playerChip, houseBadge, teamChip, progressFillRect, completionPanel;
        private Image playerAccent, challengeFrame, ribbon, ribbonPortrait, feedbackPill, hintPill, bannerFrame;
        private Image[] pairDots, teamPortraits, teamStars;
        private TMP_Text statusLabel, pairLabel, pauseStatusLabel;
        private Vector2 hintBasePosition, bannerBasePosition;
        private Sprite rounded;
        private TMP_FontAsset titleFont, bodyFont;

        private Color Ink => Pick(t => t.ink, new Color32(36, 70, 108, 255));
        private Color MutedInk => Pick(t => t.mutedInk, new Color32(91, 123, 160, 255));

        private void ApplySkin()
        {
            var hud = (RectTransform)activePlayerLabel.transform.parent;
            var content = (RectTransform)boardHint.transform.parent;
            Canvas canvas = activePlayerLabel.canvas != null ? activePlayerLabel.canvas.rootCanvas : null;
            if (canvas == null) return;
            var canvasRect = (RectTransform)canvas.transform;
            Image hudImage = hud.GetComponent<Image>();
            rounded = theme != null && theme.roundedPanel != null ? theme.roundedPanel : hudImage != null ? hudImage.sprite : null;
            titleFont = theme != null && theme.titleFont != null ? theme.titleFont : boardHint.font;
            bodyFont = theme != null && theme.bodyFont != null ? theme.bodyFont : boardHint.font;

            BuildAmbience(canvasRect, content);
            Transform board = content.Find("BoardArtwork");
            if (board != null && board.TryGetComponent(out Image boardImage)) AddShadow(boardImage, new Vector2(0f, -12f), .28f);
            BuildHud(hud, hudImage, content, canvasRect);
            BuildHint();
            BuildChallenge(content);
            BuildPause(content);
            BuildCompletion(content);
            BuildArrival(content);
            BuildWithdrawConfirm(content);
        }

        private void BuildAmbience(RectTransform canvas, RectTransform content)
        {
            var layer = NewRect("Ambience", canvas, Vector2.zero, Vector2.zero);
            layer.anchorMin = Vector2.zero; layer.anchorMax = Vector2.one;
            layer.SetSiblingIndex(content.GetSiblingIndex());
            ambience = layer.gameObject.AddComponent<AmbientDecor>();
            ambience.Build(theme, null);
        }

        private void BuildHud(RectTransform hud, Image hudImage, RectTransform content, RectTransform canvas)
        {
            // The HUD lives in its own layer above the challenge dim, so whose turn it is stays readable and the
            // single pause button is always reachable; pause and completion modals still cover it.
            var layer = NewRect("HudLayer", canvas, Vector2.zero, content.sizeDelta);
            layer.gameObject.AddComponent<FollowRect>().Follow(content);
            layer.SetSiblingIndex(challengeOverlay.transform.GetSiblingIndex() + 1);
            hud.SetParent(layer, false);
            // The row is glued to the top edge of the content and stretches across it; a layout group centres
            // the bar and the pause button, so nothing depends on hand-placed x coordinates.
            hud.anchorMin = new Vector2(0f, 1f); hud.anchorMax = new Vector2(1f, 1f); hud.pivot = new Vector2(.5f, 1f);
            hud.anchoredPosition = new Vector2(0f, -ChallengePanelLayout.HudTop);
            hud.sizeDelta = new Vector2(0f, ChallengePanelLayout.HudHeight);
            if (hudImage != null) { hudImage.color = Color.clear; hudImage.raycastTarget = false; }

            // One bar, three segments: the player (strongest, tinted in their colour), the house, the team.
            Image bar = Panel("InfoBar", hud, Vector2.zero, new Vector2(HudBarWidth, ChallengePanelLayout.HudHeight), Pick(t => t.chipBody, new Color(1f, 1f, 1f, .95f)));
            AddShadow(bar, new Vector2(0f, -5f), .22f);
            Fixed(bar.gameObject, HudBarWidth, ChallengePanelLayout.HudHeight);
            hudInfo = bar.gameObject.AddComponent<CanvasGroup>();
            hudInfo.interactable = hudInfo.blocksRaycasts = false;
            var row = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset((int)HudPadding, (int)HudPadding, (int)HudPadding, (int)HudPadding);
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            float inner = ChallengePanelLayout.HudHeight - 2f * HudPadding;

            // Player: portrait in a colour badge, a "Sua vez" tag and the name, the largest text of the HUD.
            playerSegment = Panel("PlayerSegment", bar.transform, Vector2.zero, new Vector2(PlayerSegmentWidth, inner), new Color(.9f, .95f, 1f));
            Fixed(playerSegment.gameObject, PlayerSegmentWidth, inner);
            playerChip = playerSegment.rectTransform;
            float left = -PlayerSegmentWidth * .5f;
            playerAccent = Picture("PortraitBadge", playerChip, ProceduralSprites.Circle, new Vector2(left + 46f, 0f), new Vector2(62f, 62f));
            playerAccent.color = new Color(.08f, .44f, .92f);
            Place(activePortrait.rectTransform, playerChip, new Vector2(left + 46f, 3f), new Vector2(46f, 68f));
            activePortrait.preserveAspect = true;
            turnPill = Panel("TurnPill", playerChip, new Vector2(left + 146f, 16f), new Vector2(112f, 26f), new Color(.08f, .44f, .92f));
            if (activeHeading != null)
            {
                Place(activeHeading.rectTransform, turnPill.rectTransform, new Vector2(0f, 1f), new Vector2(104f, 24f));
                Style(activeHeading, titleFont, 18f, Color.white, TextAlignmentOptions.Center);
                activeHeading.fontSizeMin = 14f;
            }
            Place(activePlayerLabel.rectTransform, playerChip, new Vector2(left + 90f + 200f, -12f), new Vector2(400f, 42f));
            Style(activePlayerLabel, titleFont, 36f, Ink, TextAlignmentOptions.MidlineLeft);
            activePlayerLabel.fontSizeMin = 26f;
            // The round status keeps its API (RoundStatusText) but no longer crowds the HUD: the board hint tells it.
            statusLabel = Label("RoundStatus", playerChip, Vector2.zero, new Vector2(10f, 10f), 18f, bodyFont, Ink, TextAlignmentOptions.Center);
            statusLabel.text = string.Empty;
            statusLabel.gameObject.SetActive(false);
            Divider(bar.transform, inner);

            // House: "Casa 3 / 15" and the player's own progress towards the arrival star.
            Image house = Panel("HouseSegment", bar.transform, Vector2.zero, new Vector2(HouseSegmentWidth, inner), Color.clear);
            Fixed(house.gameObject, HouseSegmentWidth, inner);
            Place(houseLabel.rectTransform, house.rectTransform, new Vector2(0f, 12f), new Vector2(HouseSegmentWidth - 40f, 38f));
            Style(houseLabel, titleFont, 32f, Ink, TextAlignmentOptions.Center);
            houseLabel.richText = true;
            houseBadge = houseLabel.rectTransform;
            RectTransform track = (RectTransform)progressFill.transform.parent;
            Place(track, house.rectTransform, new Vector2(-16f, -20f), new Vector2(330f, 14f));
            if (track.TryGetComponent(out Image trackImage)) { trackImage.sprite = rounded; trackImage.type = Image.Type.Sliced; trackImage.color = new Color32(214, 230, 245, 255); trackImage.pixelsPerUnitMultiplier = 3f; }
            progressFillRect = progressFill.rectTransform;
            progressFillRect.anchorMin = Vector2.zero; progressFillRect.anchorMax = new Vector2(.04f, 1f);
            progressFillRect.offsetMin = progressFillRect.offsetMax = Vector2.zero;
            progressFill.sprite = rounded; progressFill.type = Image.Type.Sliced; progressFill.pixelsPerUnitMultiplier = 3f;
            progressFill.color = Gold;
            houseStar = Picture("ArrivalStar", house.rectTransform, theme != null ? theme.starYellow : ProceduralSprites.Circle, new Vector2(170f, -20f), new Vector2(30f, 30f));
            if (theme == null || theme.starYellow == null) houseStar.color = Gold;
            Divider(bar.transform, inner);

            // Team: compact "Equipe: 0/2 chegaram" (secondary) and the team's mini portraits.
            Image team = Panel("TeamSegment", bar.transform, Vector2.zero, new Vector2(TeamSegmentWidth, inner), Color.clear);
            Fixed(team.gameObject, TeamSegmentWidth, inner);
            teamChip = team.rectTransform;
            Place(progressLabel.rectTransform, teamChip, new Vector2(-TeamSegmentWidth * .5f + 20f + 130f, 0f), new Vector2(260f, 40f));
            Style(progressLabel, bodyFont, 25f, Pick(t => t.frameDeep, new Color32(29, 78, 158, 255)), TextAlignmentOptions.MidlineLeft);
            progressLabel.fontSizeMin = 20f;
            teamPortraits = new Image[6]; teamStars = new Image[6];
            for (int i = 0; i < teamPortraits.Length; i++)
            {
                teamPortraits[i] = Picture("TeamPortrait" + i, teamChip, null, new Vector2(120f + i * 28f, -2f), new Vector2(38f, 56f));
                teamStars[i] = Picture("Arrived", teamPortraits[i].rectTransform, theme != null ? theme.starYellow : ProceduralSprites.Circle, new Vector2(13f, 22f), new Vector2(20f, 20f));
            }

            // Single pause button, same height as the bar: blue, rounded, a clear pause glyph and its word.
            var pauseRect = (RectTransform)pauseButton.transform;
            pauseRect.SetParent(hud, false);
            pauseRect.SetAsLastSibling();
            Fixed(pauseButton.gameObject, HudPauseWidth, ChallengePanelLayout.HudHeight);
            Image pauseImage = pauseButton.GetComponent<Image>();
            pauseImage.sprite = rounded; pauseImage.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple; pauseImage.preserveAspect = false;
            pauseImage.color = Pick(t => t.frame, new Color32(47, 123, 224, 255));
            AddShadow(pauseImage, new Vector2(0f, -5f), .3f);
            ColorBlock colors = pauseButton.colors;
            colors.normalColor = colors.selectedColor = Color.white; colors.highlightedColor = new Color(.9f, .95f, 1f);
            colors.pressedColor = new Color(.78f, .86f, .97f); colors.fadeDuration = .08f;
            pauseButton.colors = colors;
            TMP_Text pauseLabel = pauseButton.GetComponentInChildren<TMP_Text>(true);
            if (pauseLabel != null)
            {
                pauseLabel.text = "Pausa";
                Place(pauseLabel.rectTransform, pauseRect, new Vector2(18f, 1f), new Vector2(100f, 40f));
                Style(pauseLabel, titleFont, 28f, Color.white, TextAlignmentOptions.Center);
                Outline(pauseLabel, Pick(t => t.navyOutline, new Color32(20, 48, 120, 255)), .2f);
            }
            for (int i = 0; i < 2; i++)
                Panel("PauseGlyph" + i, pauseRect, new Vector2(-50f + i * 14f, 1f), new Vector2(9f, 26f), Color.white).pixelsPerUnitMultiplier = 8f;

            var hudRow = hud.gameObject.AddComponent<HorizontalLayoutGroup>();
            hudRow.spacing = HudSpacing;
            hudRow.childAlignment = TextAnchor.MiddleCenter;
            hudRow.childControlWidth = hudRow.childControlHeight = true;
            hudRow.childForceExpandWidth = hudRow.childForceExpandHeight = false;
            // The challenge keeps its old button object (hidden) so nothing else breaks, but only the HUD one is shown.
            challengePauseButton.gameObject.SetActive(false);
        }

        /// <summary>Fixed size for a child of a layout group (the group never stretches or squeezes it).</summary>
        private static void Fixed(GameObject target, float width, float height)
        {
            LayoutElement element = target.GetComponent<LayoutElement>();
            if (element == null) element = target.AddComponent<LayoutElement>();
            element.minWidth = element.preferredWidth = width;
            element.minHeight = element.preferredHeight = height;
            element.flexibleWidth = element.flexibleHeight = 0f;
        }

        private void Divider(Transform bar, float height)
        {
            Image line = Panel("Divider", bar, Vector2.zero, new Vector2(DividerWidth, height * .6f), new Color32(205, 222, 242, 255));
            line.sprite = null; line.type = Image.Type.Simple;
            Fixed(line.gameObject, DividerWidth, height * .6f);
        }

        /// <summary>
        /// While a challenge is open the HUD info steps back (the cards are the focus) but stays readable; the
        /// pause button keeps full strength. Restored when the board has the focus again.
        /// </summary>
        private void SetHudFocus(bool challengeOpen)
        {
            if (hudInfo == null) return;
            float target = challengeOpen ? HudDimmedAlpha : 1f;
            if (hudFade != null) StopCoroutine(hudFade);
            if (!isActiveAndEnabled) { hudInfo.alpha = target; return; }
            float start = hudInfo.alpha;
            hudFade = StartCoroutine(UIMotion.Tween(.25f, t => hudInfo.alpha = Mathf.Lerp(start, target, UIMotion.EaseOutCubic(t))));
        }

        private void BuildHint()
        {
            var hint = boardHint.rectTransform;
            hintBasePosition = hint.anchoredPosition;
            hintPill = Panel("HintPill", hint.parent, hintBasePosition, new Vector2(900f, 52f), new Color(1f, 1f, 1f, .9f));
            hintPill.transform.SetSiblingIndex(hint.GetSiblingIndex());
            AddShadow(hintPill, new Vector2(0f, -4f), .2f);
            Style(boardHint, bodyFont, 23f, Ink, TextAlignmentOptions.Center);
            hint.sizeDelta = new Vector2(1300f, 46f);
            FitHint();
        }

        private void FitHint()
        {
            if (hintPill == null) return;
            float width = Mathf.Clamp(boardHint.GetPreferredValues(boardHint.text, 1300f, 46f).x + 70f, 320f, 1360f);
            hintPill.rectTransform.sizeDelta = new Vector2(width, 52f);
            hintPill.gameObject.SetActive(!string.IsNullOrEmpty(boardHint.text));
        }

        private void BuildChallenge(RectTransform content)
        {
            RectTransform panel = PreparePanel(challengeOverlay, ChallengePanelLayout.MinSize, out challengeFrame);
            challengePanel = panel;
            challengeBody = (RectTransform)panel.Find("Body");
            challengeModal = Modal(challengeOverlay, panel, content, ChallengePanelPosition);

            // Compact header, row 1: title ribbon in the player's colour with their portrait.
            ribbon = Panel("TitleRibbon", panel, Vector2.zero, new Vector2(560f, 72f), new Color(.08f, .44f, .92f));
            AddShadow(ribbon, new Vector2(0f, -4f), .25f);
            Panel("Gloss", ribbon.rectTransform, new Vector2(0f, 15f), new Vector2(532f, 30f), new Color(1f, 1f, 1f, .16f));
            ribbonPortrait = Picture("Portrait", ribbon.rectTransform, null, new Vector2(-236f, 10f), new Vector2(60f, 88f));
            Place(challengeTitle.rectTransform, ribbon.rectTransform, new Vector2(32f, 1f), new Vector2(450f, 60f));
            Style(challengeTitle, titleFont, 36f, Color.white, TextAlignmentOptions.Center);
            Outline(challengeTitle, new Color32(20, 45, 80, 255), .24f);

            // Row 2: a short instruction on the left, the pair counter on the right.
            Style(challengeInstructions, bodyFont, 25f, Ink, TextAlignmentOptions.MidlineLeft);
            pairLabel = Label("PairsLabel", panel, Vector2.zero, new Vector2(150f, 34f), 24f, titleFont, Ink, TextAlignmentOptions.MidlineRight);
            pairLabel.text = "Pares";
            pairDots = new Image[0];
            EnsurePairDots(BoardJourney.MaxPairCount);

            Transform grid = panel.Find("MemoryCards");
            if (grid != null) challengeGrid = (RectTransform)grid;

            // Compact feedback strip at the bottom.
            feedbackPill = Panel("FeedbackPill", panel, Vector2.zero, new Vector2(900f, 52f), Pick(t => t.softBlue, new Color(.9f, .95f, 1f)));
            Style(challengeFeedback, bodyFont, 23f, Ink, TextAlignmentOptions.Center);
            FitChallenge(new Vector2(994f, 538f));
        }

        /// <summary>Right-aligned pair counter of the header row: "Pares 2/4" followed by one dot per pair.</summary>
        private void LayoutPairRow()
        {
            if (pairDots == null) return;
            const float spacing = 32f;
            float start = pairRight - (pairTotal - 1) * spacing;
            for (int i = 0; i < pairDots.Length; i++)
                pairDots[i].rectTransform.anchoredPosition = new Vector2(start + i * spacing, pairRowY);
            if (pairLabel != null) pairLabel.rectTransform.anchoredPosition = new Vector2(start - 28f - 75f, pairRowY);
        }

        private void EnsurePairDots(int count)
        {
            if (pairDots == null || pairDots.Length >= count || challengePanel == null) return;
            int start = pairDots.Length;
            System.Array.Resize(ref pairDots, count);
            for (int i = start; i < count; i++)
            {
                pairDots[i] = Picture("PairDot" + i, challengePanel, ProceduralSprites.Circle, new Vector2(0f, pairRowY), new Vector2(24f, 24f));
                pairDots[i].color = new Color(.82f, .87f, .93f, 1f);
                pairDots[i].gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Sizes the challenge panel around its card grid (ChallengePanelLayout): 1320-1600 wide and 700-840 tall,
        /// always under the HUD row and inside the content. Header and feedback keep fixed distances from the
        /// panel edges; the grid gets everything in between.
        /// </summary>
        public void FitChallenge(Vector2 gridSize)
        {
            if (challengePanel == null) return;
            ChallengePanelLayout layout = ChallengePanelLayout.For(gridSize);
            float width = layout.Size.x, top = layout.Top;
            challengePanel.sizeDelta = layout.Size;
            if (challengeBody != null) challengeBody.sizeDelta = layout.Size - new Vector2(20f, 20f);
            float side = ChallengePanelLayout.SideMargin;
            ribbon.rectTransform.anchoredPosition = new Vector2(0f, top - 52f);
            pairRowY = top - 112f;
            float half = width * .5f - side;
            Place(challengeInstructions.rectTransform, challengePanel, new Vector2(-width * .5f + side + half * .5f, pairRowY), new Vector2(half, 36f));
            pairRight = width * .5f - side - 12f;
            LayoutPairRow();
            if (challengeGrid != null) challengeGrid.anchoredPosition = layout.GridCenter;
            float feedbackWidth = Mathf.Min(900f, width - 2f * side - 120f);
            feedbackPill.rectTransform.anchoredPosition = new Vector2(0f, -top + 38f);
            feedbackPill.rectTransform.sizeDelta = new Vector2(feedbackWidth, 52f);
            Place(challengeFeedback.rectTransform, feedbackPill.rectTransform, Vector2.zero, new Vector2(feedbackWidth - 40f, 48f));
            if (challengeModal != null) challengeModal.SetBasePosition(layout.Center);
        }

        /// <summary>
        /// Pause card in the same language as the main menu: white rim, blue title band with an integrated pause icon,
        /// light body, a discreet "whose turn" chip, a primary green "Continuar" and a secondary silver button.
        /// </summary>
        /// <summary>
        /// Pause card: the frame (outline and title band) takes the colour of the piece whose turn it is when the menu
        /// opens (<see cref="SetPausePlayer"/>); the light body, the "Pausa" title and the buttons stay as they were.
        /// Buttons, top to bottom: "Continuar" (primary), "Salvar e voltar ao menu" (secondary) and "Desistir" (a
        /// smaller, soft coral pill: clearly an exit, never louder than "Continuar"). The card height follows its
        /// content, so the three buttons keep even gaps.
        /// </summary>
        private void BuildPause(RectTransform content)
        {
            if (pauseOverlay.TryGetComponent(out Image dim)) dim.color = Pick(t => t.pauseDim, new Color32(16, 43, 73, 150));
            var panel = (RectTransform)pauseOverlay.transform.Find("Panel");
            Sprite green = theme != null ? theme.menuGreen != null ? theme.menuGreen : theme.buttonGreen : null;
            Sprite silver = theme != null ? theme.menuSilver != null ? theme.menuSilver : theme.buttonSilver : null;
            float resumeHeight = PillHeight(green, 400f), saveHeight = PillHeight(silver, 380f), quitHeight = PillHeight(silver, QuitButtonWidth);
            const float pad = 26f, feedbackHeight = 84f, chipHeight = 52f, gap = 16f, bottom = 32f;
            var size = new Vector2(PauseCardSize.x, PauseHeader + pad + feedbackHeight + 8f + chipHeight + 22f
                + resumeHeight + gap + saveHeight + gap + quitHeight + bottom);
            UISkin.HeaderCard(panel, rounded, size, PauseHeader, CardHeader, Pick(t => t.skyBody, new Color32(251, 249, 244, 255)),
                Pick(t => t.skyRim, new Color32(236, 244, 255, 255)));
            Transform frame = panel.Find("Frame");
            if (frame != null) pauseFrame = frame.GetComponent<Image>();
            pauseModal = Modal(pauseOverlay, panel, content, Vector2.zero);
            float header = UISkin.HeaderCenter(size, PauseHeader);

            Image icon = Picture("PauseIcon", panel, ProceduralSprites.Circle, new Vector2(-112f, header + 2f), new Vector2(54f, 54f));
            icon.color = Color.white;
            pauseIconBars = new Image[2];
            for (int i = 0; i < 2; i++)
            {
                pauseIconBars[i] = Panel("Bar" + i, icon.rectTransform, new Vector2(-7f + i * 14f, 0f), new Vector2(9f, 24f), CardHeader);
                pauseIconBars[i].pixelsPerUnitMultiplier = 8f;
            }
            pauseTitle = FindLabel(panel, "PauseTitle");
            if (pauseTitle != null)
            {
                pauseTitle.text = "Pausa";
                Place(pauseTitle.rectTransform, panel, new Vector2(30f, header + 2f), new Vector2(240f, 72f));
                Style(pauseTitle, titleFont, 54f, Color.white, TextAlignmentOptions.Center);
                Outline(pauseTitle, CardHeaderDeep, .2f);
            }

            // Stacked from the top of the body: message, whose-turn chip, then the three buttons.
            float y = size.y * .5f - PauseHeader - pad;
            Place(pauseFeedback.rectTransform, panel, new Vector2(0f, y - feedbackHeight * .5f), new Vector2(580f, feedbackHeight));
            Style(pauseFeedback, bodyFont, 27f, Ink, TextAlignmentOptions.Center);
            y -= feedbackHeight + 8f;
            pauseChip = Panel("ContextChip", panel, new Vector2(0f, y - chipHeight * .5f), new Vector2(460f, chipHeight), Pick(t => t.skyChip, new Color32(222, 234, 251, 255)));
            pausePortrait = Picture("Portrait", pauseChip.rectTransform, null, new Vector2(-196f, 4f), new Vector2(38f, 52f));
            pauseStatusLabel = Label("PauseStatus", pauseChip.rectTransform, new Vector2(18f, 0f), new Vector2(390f, 44f), 23f, bodyFont, Ink, TextAlignmentOptions.Center);
            pauseStatusLabel.richText = true;
            y -= chipHeight + 22f;

            // The new button is a copy of "Salvar e voltar" (same pill and feedback), restyled; its own listener.
            withdrawButton = Instantiate(saveExitButton, panel);
            withdrawButton.name = "WithdrawButton";
            withdrawButton.onClick.AddListener(() => WithdrawRequested?.Invoke());
            UISkin.PillButton(resumeButton, green, panel, new Vector2(0f, y - resumeHeight * .5f), 400f, "Continuar", titleFont, 44f, Color.white, Pick(t => t.greenOutline, new Color32(25, 110, 30, 255)));
            y -= resumeHeight + gap;
            UISkin.PillButton(saveExitButton, silver, panel, new Vector2(0f, y - saveHeight * .5f), 380f, "Salvar e voltar ao menu", titleFont, 25f, Ink, null);
            y -= saveHeight + gap;
            UISkin.PillButton(withdrawButton, silver, panel, new Vector2(0f, y - quitHeight * .5f), QuitButtonWidth, "Desistir", titleFont, 28f, QuitInk, null);
            withdrawButton.GetComponent<Image>().color = QuitTint;
        }

        private const float QuitButtonWidth = 290f;
        /// <summary>Soft coral: reads as "leave", stays friendly (a tint over the silver pill).</summary>
        private static readonly Color QuitTint = new Color32(255, 205, 196, 255);
        private static readonly Color QuitInk = new Color32(168, 58, 48, 255);
        private Image pauseFrame, pauseChip;
        private Image[] pauseIconBars;
        private TMP_Text pauseTitle;
        private Button withdrawButton;

        /// <summary>Height a pill button gets at <paramref name="width"/> (it keeps the sprite's proportions).</summary>
        private static float PillHeight(Sprite sprite, float width) => width / (sprite != null ? sprite.rect.width / sprite.rect.height : 4f);

        /// <summary>
        /// Colours the pause card after the piece of the player whose turn it is: the frame and title band in the
        /// piece colour (very light colours such as yellow are deepened a little so the white title stays readable),
        /// the title outline and the pause glyph in a darker tone of it, the whose-turn chip in a pale tint. Null
        /// (no player) restores the default blue.
        /// </summary>
        public void SetPausePlayer(PlayerData player)
        {
            Color band = player != null ? FrameTone(player.Color) : CardHeader;
            Color deep = player != null ? Color.Lerp(band, Color.black, .5f) : CardHeaderDeep;
            if (pauseFrame != null) pauseFrame.color = band;
            if (pauseIconBars != null) foreach (Image bar in pauseIconBars) bar.color = band;
            if (pauseTitle != null) Outline(pauseTitle, deep, .22f);
            if (pauseChip != null) pauseChip.color = player != null ? Color.Lerp(player.Color, Color.white, .84f) : Pick(t => t.skyChip, new Color32(222, 234, 251, 255));
        }

        /// <summary>Current colour of the pause card's frame (for checks and previews).</summary>
        public Color PauseFrameColor => pauseFrame != null ? pauseFrame.color : Color.clear;
        /// <summary>Frame colour used for a piece colour (light colours slightly deepened).</summary>
        public static Color PauseFrameTone(Color color) => FrameTone(color);

        private static Color FrameTone(Color color)
        {
            float luminance = .2126f * color.r + .7152f * color.g + .0722f * color.b;
            return luminance > .6f ? Color.Lerp(color, Color.black, .16f) : color;
        }

        /// <summary>"Desistir" is enabled only when the active player can leave right now (e.g. not while a piece walks).</summary>
        public void SetWithdrawAvailable(bool available)
        {
            if (withdrawButton != null) withdrawButton.interactable = available;
        }

        /// <summary>Turn panel with the HUD's look: player-coloured frame, warm body, portrait and two lines.</summary>
        private void CreateTurnBanner()
        {
            Transform parent = boardHint.transform.parent;
            var root = new GameObject("TurnBanner", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            var rect = (RectTransform)root.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            bannerBasePosition = new Vector2(0f, -10f);
            rect.anchoredPosition = bannerBasePosition;
            rect.sizeDelta = new Vector2(800f, 184f);
            bannerFrame = root.GetComponent<Image>();
            bannerFrame.sprite = rounded; bannerFrame.type = Image.Type.Sliced;
            bannerFrame.color = Pick(t => t.frame, new Color32(47, 123, 224, 255));
            bannerFrame.raycastTarget = false;
            AddShadow(bannerFrame, new Vector2(0f, -8f), .3f);
            Panel("Body", rect, Vector2.zero, new Vector2(784f, 168f), Pick(t => t.panelBody, Color.white));
            turnBanner = root.GetComponent<CanvasGroup>();
            turnBanner.interactable = turnBanner.blocksRaycasts = false;
            turnBannerPortrait = Picture("NextPortrait", rect, null, new Vector2(-300f, 6f), new Vector2(104f, 150f));
            turnBannerTitle = Label("TurnTitle", rect, new Vector2(60f, 34f), new Vector2(600f, 58f), 38f, titleFont, Ink, TextAlignmentOptions.Center);
            turnBannerMessage = Label("TurnMessage", rect, new Vector2(60f, -32f), new Vector2(600f, 52f), 29f, bodyFont, Ink, TextAlignmentOptions.Center);
        }

        private void RefreshTeam(GameManager game)
        {
            if (teamPortraits == null) return;
            var players = game.Players.Players;
            // Mini portraits in the right part of the team segment (label on the left), never past its edge.
            float spacing = players.Count > 1 ? Mathf.Min(30f, 120f / (players.Count - 1)) : 0f;
            float start = 140f - (players.Count - 1) * spacing * .5f;
            for (int i = 0; i < teamPortraits.Length; i++)
            {
                Image portrait = teamPortraits[i];
                portrait.gameObject.SetActive(i < players.Count);
                if (i >= players.Count) continue;
                bool arrived = game.Journey.IsPlayerFinished(i);
                bool withdrew = game.Journey.IsWithdrawn(i);
                bool active = i == game.Turns.ActiveIndex && !game.Journey.IsFinished && !withdrew;
                portrait.sprite = catalog.GetSprite(players[i].CharacterId);
                // A player who withdrew stays in the team strip, clearly faded and without a star.
                portrait.color = withdrew ? new Color(.62f, .66f, .72f, .4f) : arrived || active ? Color.white : new Color(1f, 1f, 1f, .55f);
                portrait.rectTransform.anchoredPosition = new Vector2(start + i * spacing, active ? 2f : -4f);
                portrait.rectTransform.localScale = Vector3.one * (active ? 1.15f : 1f);
                if (active) portrait.transform.SetAsLastSibling();
                teamStars[i].gameObject.SetActive(arrived);
            }
        }

        // ---------- helpers ----------

        private RectTransform PreparePanel(GameObject overlay, Vector2 size, out Image frame)
        {
            if (overlay.TryGetComponent(out Image dim)) dim.color = Pick(t => t.dim, new Color32(16, 43, 73, 165));
            var panel = (RectTransform)overlay.transform.Find("Panel");
            panel.sizeDelta = size;
            frame = panel.GetComponent<Image>();
            frame.sprite = rounded; frame.type = Image.Type.Sliced;
            frame.color = Pick(t => t.frame, new Color32(47, 123, 224, 255));
            AddShadow(frame, new Vector2(0f, -14f), .3f);
            Image body = Panel("Body", panel, Vector2.zero, size - new Vector2(20f, 20f), Pick(t => t.panelBody, Color.white));
            body.transform.SetAsFirstSibling();
            return panel;
        }

        private ModalAnimator Modal(GameObject overlay, RectTransform panel, RectTransform content, Vector2 position)
        {
            ModalAnimator modal = overlay.GetComponent<ModalAnimator>();
            if (modal == null) modal = overlay.AddComponent<ModalAnimator>();
            panel.anchoredPosition = position;
            modal.Configure(panel, content, theme != null ? theme.modalSeconds : .24f);
            return modal;
        }


        private Image Panel(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            Image image = NewRect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.sprite = rounded; image.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color; image.raycastTarget = false;
            return image;
        }

        private static Image Picture(string name, Transform parent, Sprite sprite, Vector2 position, Vector2 size)
        {
            Image image = NewRect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false;
            return image;
        }

        private TMP_Text Label(string name, Transform parent, Vector2 position, Vector2 size, float fontSize, TMP_FontAsset font, Color color, TextAlignmentOptions alignment)
        {
            var label = NewRect(name, parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            Style(label, font, fontSize, color, alignment);
            label.raycastTarget = false;
            return label;
        }

        private static void Style(TMP_Text label, TMP_FontAsset font, float size, Color color, TextAlignmentOptions alignment)
        {
            if (font != null && label.font != font) { label.font = font; label.fontSharedMaterial = font.material; }
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = Mathf.Max(12f, size - 8f);
            label.enableAutoSizing = true;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }

        private static void Outline(TMP_Text label, Color color, float width)
        {
            label.outlineColor = color;
            label.outlineWidth = width;
        }

        private static void AddShadow(Graphic graphic, Vector2 distance, float alpha)
        {
            Shadow shadow = graphic.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.06f, .17f, .29f, alpha);
            shadow.effectDistance = distance;
        }

        private static void Place(RectTransform rect, Transform parent, Vector2 position, Vector2 size)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
        }

        private static RectTransform NewRect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            Place(rect, parent, position, size);
            return rect;
        }
    }
}
