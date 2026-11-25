using System;
using System.Collections;
using System.Collections.Generic;
using Memora.Models;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>
    /// "Fim de partida!" screen, built once at startup from Unity components and the individual sprites of
    /// <see cref="CelebrationSprites"/> (no screenshot, no text or data baked into images):
    ///
    ///   CompletionOverlay (dim)
    ///   └ Panel ─ soft shadow, two-tone gold frame, cream body
    ///     ├ TrophyDecoration ─ light rays, clouds, laurels, trophy
    ///     ├ Header ─ gold rim, blue ribbon (gradient + gloss), CompletionTitle (TMP), sparkles beside the title
    ///     ├ WinnerMessage ─ light-blue pill with celebration strokes, CompletionMessage (TMP, dynamic)
    ///     ├ RankingSection ─ gold-edged box; tabs on its top edge: "Classificação final" and, when the match has
    ///     │   times, "Ranking de tempo" (see GameplayUI.EndGameTimes.cs)
    ///     │ ├ WinnerCard ─ gold card: avatar halo (player colour), character, medal, name, placement caption, the
    ///     │ │   "Tempo de conclusão" capsule (stopwatch) and, when earned, the "Novo recorde!" badge
    ///     │ └ OtherPlayers ─ one row per other participant: medal or "desistiu" badge, character, name, status pill
    ///     │     (their own time with a stopwatch, gold for the best time; "Desistiu")
    ///     └ ActionButtons ─ FinishReturnButton "Voltar ao menu" (light blue, house), PlayAgainButton "Jogar
    ///       novamente" (green, play)
    ///
    /// The layout adapts to 1-6 players: one column of rows for 2-3 players, two columns for 4-6, with slightly
    /// tighter spacing so the whole screen (trophy included) stays inside 16:9 without scrolling.
    /// </summary>
    public sealed partial class GameplayUI
    {
        /// <summary>"Jogar novamente" on the final panel: prepare a new match (the existing flow: GameSetup).</summary>
        public event Action PlayAgainRequested;

        private readonly List<string> shownRanking = new List<string>();
        private readonly List<int> shownPlacements = new List<int>();
        /// <summary>Names on the final panel, first place first, then who withdrew.</summary>
        public IReadOnlyList<string> CompletionRanking => shownRanking;
        /// <summary>Placement next to each name of <see cref="CompletionRanking"/> (0 = "Desistiu").</summary>
        public IReadOnlyList<int> CompletionPlacements => shownPlacements;
        public string CompletionTitleText => completionTitle != null ? completionTitle.text : string.Empty;
        public string CompletionMessageText => completionMessage != null ? completionMessage.text : string.Empty;
        /// <summary>Caption of the winner card ("1º lugar • Primeiro a chegar!", "Desafio concluído!", ...).</summary>
        public string CompletionCaptionText => cardCaption != null ? cardCaption.text : string.Empty;

        /// <summary>Why the match ended, decided once from the real result (see <see cref="DescribeEnd"/>).</summary>
        public enum EndKind
        {
            /// <summary>Nobody was placed (a solo match that was given up).</summary>
            GivenUp,
            /// <summary>One player, who completed the path.</summary>
            Solo,
            /// <summary>Every other player withdrew before anyone arrived: the one left wins (1st place).</summary>
            WonByWithdrawal,
            /// <summary>Every player arrived.</summary>
            AllArrived,
            /// <summary>Some players withdrew; everyone else arrived.</summary>
            ArrivedWithWithdrawals,
            /// <summary>Someone arrived first; later the others withdrew and the one left took the next placement.</summary>
            FirstArrivedOthersWithdrew
        }

        /// <summary>The texts of the final screen for one result: the sentence under the title and the winner card's caption.</summary>
        public readonly struct EndOutcome
        {
            public readonly EndKind Kind;
            public readonly string Message, WinnerCaption;
            public EndOutcome(EndKind kind, string message, string winnerCaption) { Kind = kind; Message = message; WinnerCaption = winnerCaption; }
        }

        // ---------- measures (1760 x 960 content units) ----------
        private const float EndWidth = 1100f, EndFrame = 12f, HeaderWidth = 760f, HeaderHeight = 108f;
        private const float MessageWidth = 940f, MessageHeight = 58f, BoxWidth = 940f, CardWidth = 880f;
        private const float ButtonWidth = 456f, ButtonGap = 28f;
        /// <summary>How far the trophy rises above the panel's top edge.</summary>
        private const float TrophyOverhang = 136f;
        /// <summary>Room around each end button for its soft shadow (the button's own rect includes it).</summary>
        private const float ButtonShadowMargin = 14f;

        // ---------- palette ----------
        private static readonly Color EndNavy = new Color32(22, 52, 120, 255);
        private static readonly Color EndCream = new Color32(255, 250, 238, 255);
        private static readonly Color EndGold = new Color32(247, 197, 66, 255);
        private static readonly Color EndGoldLight = new Color32(255, 230, 146, 255);
        private static readonly Color EndBlue = new Color32(66, 146, 255, 255);
        private static readonly Color EndBlueEdge = new Color32(25, 78, 178, 255);

        private RectTransform endPanel, trophyGroup, trophyRays, headerRect, messageRect, boxRect, labelRect, cardRect, cardShine, buttonsRect;
        private Image cardAvatarRing, cardAvatarGlow, cardPortrait, cardMedal, cardMedalIcon, cardSparkle;
        private TMP_Text cardName, cardCaption, cardMedalLabel, sectionLabel;
        private readonly List<Image> titleSparkles = new List<Image>();
        private readonly List<EndRow> endRows = new List<EndRow>();
        private CanvasGroup headerGroup, messageGroup, boxGroup, cardGroup, buttonsGroup, trophyCanvas;
        private Button playAgainButton;
        private Coroutine endMotion;

        private sealed class EndRow
        {
            public RectTransform root;
            public CanvasGroup group;
            public Image badge, portrait, divider, statusPill, statusIcon;
            public TMP_Text badgeLabel, name, status;
            public Vector2 rest;
        }

        // =====================================================================================================
        // Build
        // =====================================================================================================

        private void BuildCompletion(RectTransform content)
        {
            if (completionOverlay.TryGetComponent(out Image dim)) dim.color = Pick(t => t.dim, new Color32(16, 43, 73, 165));
            endPanel = (RectTransform)completionOverlay.transform.Find("Panel");
            completionPanel = endPanel;
            if (endPanel.TryGetComponent(out Image own)) own.enabled = false;
            foreach (Shadow effect in endPanel.GetComponents<Shadow>()) effect.enabled = false;
            // The authored team rows are replaced by the ranking built here (kept in the scene, never shown).
            foreach (Image portrait in completionPortraits)
                if (portrait != null) portrait.transform.parent.gameObject.SetActive(false);

            // Panel: soft shadow, darker gold edge, lighter gold rim, cream body (all stretch with the panel).
            Layer("Shadow", endPanel, CelebrationSprites.SoftShadow, new Color(.05f, .1f, .22f, .3f), -22f, new Vector2(0f, -10f), 1f);
            Layer("Frame", endPanel, CelebrationSprites.Rounded, EndGold, 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(52f));
            Layer("FrameLight", endPanel, CelebrationSprites.Rounded, EndGoldLight, 4f, Vector2.zero, CelebrationSprites.CornerMultiplier(48f));
            Layer("Body", endPanel, CelebrationSprites.Rounded, EndCream, EndFrame, Vector2.zero, CelebrationSprites.CornerMultiplier(42f));
            // Behind everything the scene authored inside the panel.
            foreach (string layer in new[] { "Body", "FrameLight", "Frame", "Shadow" }) endPanel.Find(layer).SetAsFirstSibling();

            BuildTrophy();
            BuildHeader();
            BuildMessage();
            BuildRanking();
            BuildButtons();
            completionModal = Modal(completionOverlay, endPanel, content, new Vector2(0f, -TrophyOverhang * .5f));
            LayoutEnd(2, false);
        }

        /// <summary>Trophy above the header: light rays and two little clouds behind, a laurel on each side.</summary>
        private void BuildTrophy()
        {
            trophyGroup = NewRect("TrophyDecoration", endPanel, Vector2.zero, new Vector2(360f, 200f));
            trophyCanvas = trophyGroup.gameObject.AddComponent<CanvasGroup>();
            trophyCanvas.blocksRaycasts = false;
            Image rays = Picture("Rays", trophyGroup, CelebrationSprites.Rays, new Vector2(0f, 28f), new Vector2(340f, 340f));
            trophyRays = rays.rectTransform;
            // Clouds peek from behind the header; the trophy's base tucks a few units behind its top edge.
            for (int side = -1; side <= 1; side += 2)
            {
                Image cloud = Picture(side < 0 ? "CloudLeft" : "CloudRight", trophyGroup, ProceduralSprites.Cloud, new Vector2(side * 112f, -40f), new Vector2(176f, 88f));
                cloud.color = new Color(1f, 1f, 1f, .96f);
                if (side > 0) cloud.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Image laurel = Picture(side < 0 ? "LaurelLeft" : "LaurelRight", trophyGroup, CelebrationSprites.Laurel, new Vector2(side * 78f, -2f), new Vector2(62f, 93f));
                laurel.rectTransform.localScale = new Vector3(side, 1f, 1f);
            }
            Picture("Trophy", trophyGroup, CelebrationSprites.Trophy, Vector2.zero, new Vector2(124f, 124f));
        }

        /// <summary>Blue ribbon with a gold rim, a soft gradient and gloss; the title is a TMP label inside it.</summary>
        private void BuildHeader()
        {
            headerRect = NewRect("Header", endPanel, Vector2.zero, new Vector2(HeaderWidth, HeaderHeight));
            headerGroup = headerRect.gameObject.AddComponent<CanvasGroup>();
            float radius = HeaderHeight * .5f;
            // A short, blue-tinted shadow (never a grey band around the ribbon).
            Layer("Shadow", headerRect, CelebrationSprites.SoftShadow, new Color(.08f, .25f, .6f, .22f), -12f, new Vector2(0f, -6f), 1f);
            Layer("GoldRim", headerRect, CelebrationSprites.Rounded, EndGold, -6f, Vector2.zero, CelebrationSprites.CornerMultiplier(radius + 6f));
            Layer("Edge", headerRect, CelebrationSprites.Rounded, EndBlueEdge, 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(radius));
            Layer("Fill", headerRect, CelebrationSprites.RoundedGradient, EndBlue, 5f, Vector2.zero, CelebrationSprites.CornerMultiplier(radius - 5f));
            Image gloss = Layer("Gloss", headerRect, CelebrationSprites.RoundedGloss, Color.white, 5f, Vector2.zero, CelebrationSprites.CornerMultiplier(radius - 5f));
            gloss.color = new Color(1f, 1f, 1f, .9f);
            if (completionTitle != null)
            {
                Place(completionTitle.rectTransform, headerRect, new Vector2(0f, 3f), new Vector2(HeaderWidth - 160f, 84f));
                Style(completionTitle, titleFont, 62f, Color.white, TextAlignmentOptions.Center);
                completionTitle.fontSizeMin = 44f;
                completionTitle.textWrappingMode = TextWrappingModes.NoWrap;
                Outline(completionTitle, new Color32(14, 46, 120, 255), .24f);
                MemoraPanelStyle.Underlay(completionTitle, new Color32(8, 30, 95, 200));
            }
            // A big and a small four-pointed star on each side of the title, as in the reference.
            for (int i = 0; i < 4; i++)
            {
                Image star = Picture("Sparkle" + i, headerRect, CelebrationSprites.Sparkle, Vector2.zero, Vector2.one * (i < 2 ? 40f : 22f));
                titleSparkles.Add(star);
            }
        }

        private void BuildMessage()
        {
            messageRect = NewRect("WinnerMessage", endPanel, Vector2.zero, new Vector2(MessageWidth, MessageHeight));
            messageGroup = messageRect.gameObject.AddComponent<CanvasGroup>();
            float radius = MessageHeight * .5f;
            Layer("Edge", messageRect, CelebrationSprites.Rounded, new Color32(178, 206, 240, 255), 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(radius));
            Layer("Fill", messageRect, CelebrationSprites.Rounded, new Color32(228, 239, 252, 255), 2.5f, Vector2.zero, CelebrationSprites.CornerMultiplier(radius - 2.5f));
            for (int side = -1; side <= 1; side += 2)
            {
                Image burst = Picture(side < 0 ? "BurstLeft" : "BurstRight", messageRect, CelebrationSprites.Burst,
                    new Vector2(side * (MessageWidth * .5f + 30f), 0f), new Vector2(52f, 52f));
                burst.rectTransform.localScale = new Vector3(side < 0 ? 1f : -1f, 1f, 1f);
            }
            if (completionMessage != null)
            {
                // 30 units of padding on each side inside the pill; one line at 28, and a long name may shrink it and
                // wrap it onto a second line (both fit the pill) instead of running past its ends.
                Place(completionMessage.rectTransform, messageRect, new Vector2(0f, 1f), new Vector2(MessageWidth - 60f, MessageHeight - 8f));
                Style(completionMessage, bodyFont, 28f, EndNavy, TextAlignmentOptions.Center);
                completionMessage.fontSizeMin = 20f;
                completionMessage.textWrappingMode = TextWrappingModes.Normal;
                completionMessage.lineSpacing = -14f;
                completionMessage.overflowMode = TextOverflowModes.Ellipsis;
                completionMessage.richText = true;
            }
        }

        private void BuildRanking()
        {
            boxRect = NewRect("RankingSection", endPanel, Vector2.zero, new Vector2(BoxWidth, 400f));
            boxGroup = boxRect.gameObject.AddComponent<CanvasGroup>();
            Layer("Edge", boxRect, CelebrationSprites.Rounded, new Color32(240, 208, 120, 255), 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(36f));
            Layer("Fill", boxRect, CelebrationSprites.Rounded, new Color32(255, 247, 222, 255), 3f, Vector2.zero, CelebrationSprites.CornerMultiplier(33f));

            // "Classificação final" (and "Ranking de tempo" when the match has times): gold pills on the box's top edge,
            // with a thin gold line on each side. The selected tab is gold, the other one cream.
            labelRect = NewRect("RankingTitle", endPanel, Vector2.zero, new Vector2(BoxWidth, 60f));
            for (int side = -1; side <= 1; side += 2)
            {
                Image rule = Panel(side < 0 ? "LineLeft" : "LineRight", labelRect, new Vector2(side * 300f, 0f), new Vector2(160f, 4f), new Color32(233, 185, 73, 255));
                rule.sprite = null; rule.type = Image.Type.Simple;
            }
            tabFinal = BuildTab("TabFinal", "Classificação final", EndView.Final, out sectionLabel);
            tabTime = BuildTab("TabTime", "Ranking de tempo", EndView.Times, out tabTimeLabel);
            tabTime.gameObject.SetActive(false);

            BuildWinnerCard();
            BuildTimePieces();
            for (int i = 0; i < 5; i++) endRows.Add(BuildEndRow(i));
        }

        /// <summary>
        /// Winner card: gold card with gloss and laurels; the character in a halo of their colour over a sunburst;
        /// a medal with the placement; a gold divider; the name and the caption. A shine sweeps across it now and then.
        /// </summary>
        private void BuildWinnerCard()
        {
            cardRect = NewRect("WinnerCard", boxRect, Vector2.zero, new Vector2(CardWidth, 170f));
            cardGroup = cardRect.gameObject.AddComponent<CanvasGroup>();
            // Warm, short shadow under the card (gold-brown, not grey).
            Layer("Shadow", cardRect, CelebrationSprites.SoftShadow, new Color(.62f, .4f, .05f, .22f), -12f, new Vector2(0f, -6f), 1f);
            Layer("Edge", cardRect, CelebrationSprites.Rounded, new Color32(234, 170, 34, 255), 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(40f));
            Image fill = Layer("Fill", cardRect, CelebrationSprites.Rounded, new Color32(255, 228, 128, 255), 3.5f, Vector2.zero, CelebrationSprites.CornerMultiplier(36.5f));
            Image cardGloss = Layer("Gloss", cardRect, CelebrationSprites.RoundedGloss, Color.white, 3.5f, Vector2.zero, CelebrationSprites.CornerMultiplier(36.5f));
            cardGloss.color = new Color(1f, 1f, 1f, .75f);
            // The shine sweep is clipped to the card.
            fill.gameObject.AddComponent<RectMask2D>();
            Image shine = Panel("Shine", fill.rectTransform, Vector2.zero, new Vector2(90f, 320f), new Color(1f, 1f, 1f, .35f));
            shine.sprite = null; shine.type = Image.Type.Simple;
            cardShine = shine.rectTransform;
            cardShine.localEulerAngles = new Vector3(0f, 0f, -20f);
            cardShine.anchoredPosition = new Vector2(-CardWidth, 0f);
            for (int side = -1; side <= 1; side += 2)
            {
                Image laurel = Picture(side < 0 ? "LaurelLeft" : "LaurelRight", cardRect, CelebrationSprites.Laurel, Vector2.zero, new Vector2(50f, 75f));
                laurel.rectTransform.localScale = new Vector3(side, 1f, 1f);
                laurel.color = new Color(1f, 1f, 1f, .9f);
            }
            cardAvatarGlow = Picture("Glow", cardRect, ProceduralSprites.Glow, Vector2.zero, new Vector2(230f, 230f));
            cardAvatarGlow.color = new Color(1f, .93f, .55f, .55f);
            cardAvatarRing = Picture("AvatarRing", cardRect, ProceduralSprites.Circle, Vector2.zero, new Vector2(150f, 150f));
            Picture("AvatarRim", cardRect, ProceduralSprites.Circle, Vector2.zero, new Vector2(138f, 138f)).color = Color.white;
            Picture("AvatarSun", cardRect, CelebrationSprites.Sunburst, Vector2.zero, new Vector2(128f, 128f));
            cardPortrait = Picture("Avatar", cardRect, null, Vector2.zero, new Vector2(96f, 132f));
            cardMedal = Picture("Medal", cardRect, CelebrationSprites.Medal(1), Vector2.zero, new Vector2(64f, 83f));
            cardMedalLabel = Label("Placement", cardMedal.rectTransform, new Vector2(0f, 11f), new Vector2(54f, 40f), 28f, titleFont, Color.white, TextAlignmentOptions.Center);
            cardMedalLabel.richText = true;
            cardMedalLabel.textWrappingMode = TextWrappingModes.NoWrap;
            Outline(cardMedalLabel, new Color32(150, 88, 6, 255), .28f);
            cardMedalIcon = Picture("Star", cardMedal.rectTransform, CelebrationSprites.Sparkle, new Vector2(0f, 11f), new Vector2(34f, 34f));
            cardSparkle = Picture("Sparkle", cardRect, CelebrationSprites.Sparkle, Vector2.zero, new Vector2(32f, 32f));
            Panel("Divider", cardRect, new Vector2(-145f, 0f), new Vector2(4f, 92f), new Color32(224, 160, 32, 255)).sprite = null;
            cardName = Label("Name", cardRect, Vector2.zero, new Vector2(470f, 64f), 52f, titleFont, EndNavy, TextAlignmentOptions.MidlineLeft);
            cardName.textWrappingMode = TextWrappingModes.NoWrap;
            cardName.fontSizeMin = 32f;
            cardName.overflowMode = TextOverflowModes.Ellipsis;
            cardCaption = Label("Caption", cardRect, Vector2.zero, new Vector2(470f, 40f), 28f, bodyFont, new Color32(48, 70, 128, 255), TextAlignmentOptions.MidlineLeft);
            cardCaption.richText = true;
            cardCaption.textWrappingMode = TextWrappingModes.NoWrap;
            cardCaption.fontSizeMin = 21f;
        }

        private EndRow BuildEndRow(int index)
        {
            var row = new EndRow();
            row.root = NewRect("PlayerRow" + (index + 2), boxRect, Vector2.zero, new Vector2(800f, 74f));
            row.group = row.root.gameObject.AddComponent<CanvasGroup>();
            // Same edge weight as the message pill (2.5 units), a clean light fill and a very light gloss.
            Layer("Edge", row.root, CelebrationSprites.Rounded, new Color32(196, 210, 232, 255), 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(28f));
            Layer("Fill", row.root, CelebrationSprites.Rounded, new Color32(237, 242, 250, 255), 2.5f, Vector2.zero, CelebrationSprites.CornerMultiplier(25.5f));
            Image gloss = Layer("Gloss", row.root, CelebrationSprites.RoundedGloss, Color.white, 2.5f, Vector2.zero, CelebrationSprites.CornerMultiplier(25.5f));
            gloss.color = new Color(1f, 1f, 1f, .45f);
            row.badge = Picture("Badge", row.root, CelebrationSprites.WithdrawnBadge, Vector2.zero, new Vector2(46f, 46f));
            row.badgeLabel = Label("Placement", row.badge.rectTransform, new Vector2(0f, 8f), new Vector2(40f, 30f), 20f, titleFont, Color.white, TextAlignmentOptions.Center);
            row.badgeLabel.richText = true;
            row.badgeLabel.textWrappingMode = TextWrappingModes.NoWrap;
            row.portrait = Picture("Avatar", row.root, null, Vector2.zero, new Vector2(44f, 62f));
            row.divider = Panel("Divider", row.root, Vector2.zero, new Vector2(3f, 44f), new Color32(178, 194, 218, 255));
            row.divider.sprite = null; row.divider.type = Image.Type.Simple;
            row.name = Label("Name", row.root, Vector2.zero, new Vector2(400f, 46f), 30f, titleFont, EndNavy, TextAlignmentOptions.MidlineLeft);
            row.name.textWrappingMode = TextWrappingModes.NoWrap;
            row.name.fontSizeMin = 20f;
            row.name.overflowMode = TextOverflowModes.Ellipsis;
            row.statusPill = Panel("Status", row.root, Vector2.zero, new Vector2(150f, 42f), new Color32(215, 223, 234, 255));
            row.statusPill.sprite = CelebrationSprites.Rounded;
            row.statusPill.type = Image.Type.Sliced;
            row.statusPill.pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(21f);
            row.statusIcon = Picture("Icon", row.statusPill.rectTransform, CelebrationSprites.Stopwatch, Vector2.zero, new Vector2(24f, 24f));
            row.statusIcon.gameObject.SetActive(false);
            row.status = Label("Text", row.statusPill.rectTransform, new Vector2(0f, 1f), new Vector2(136f, 34f), 23f, bodyFont, new Color32(100, 116, 140, 255), TextAlignmentOptions.Center);
            row.status.richText = true;
            row.status.textWrappingMode = TextWrappingModes.NoWrap;
            row.root.gameObject.SetActive(false);
            return row;
        }

        /// <summary>
        /// Both buttons share one construction (same height and proportions): coloured edge, fill with a soft
        /// gradient and gloss, an icon, a thin divider and the label. Their behaviour is untouched: "Voltar ao menu"
        /// keeps its listener, "Jogar novamente" raises <see cref="PlayAgainRequested"/>.
        /// </summary>
        private void BuildButtons()
        {
            buttonsRect = NewRect("ActionButtons", endPanel, Vector2.zero, new Vector2(ButtonWidth * 2f + ButtonGap, 96f));
            buttonsGroup = buttonsRect.gameObject.AddComponent<CanvasGroup>();
            playAgainButton = Instantiate(finishExitButton, buttonsRect);
            playAgainButton.name = "PlayAgainButton";
            playAgainButton.onClick.AddListener(() => PlayAgainRequested?.Invoke());
            StyleEndButton(finishExitButton, "Voltar ao menu", CelebrationSprites.House, new Color32(52, 120, 222, 255), new Color32(230, 241, 255, 255),
                false, EndNavy, null, new Color32(31, 63, 143, 255), new Color32(157, 185, 232, 255));
            StyleEndButton(playAgainButton, "Jogar novamente", CelebrationSprites.Play, new Color32(28, 128, 40, 255), new Color32(96, 210, 84, 255),
                true, Color.white, new Color32(22, 95, 18, 255), Color.white, new Color(1f, 1f, 1f, .55f));
        }

        private void StyleEndButton(Button button, string text, Sprite icon, Color edge, Color fill, bool gradient, Color ink, Color? inkOutline, Color iconColor, Color dividerColor)
        {
            var rect = (RectTransform)button.transform;
            rect.SetParent(buttonsRect, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(ButtonWidth, 96f) + Vector2.one * ButtonShadowMargin * 2f;
            rect.localScale = Vector3.one;
            if (button.TryGetComponent(out LayoutElement element)) element.ignoreLayout = true;
            // uGUI Shadow/Outline copy the whole button mesh in a flat dark colour (the grey ghost behind the pill):
            // removed; the depth comes from a real soft shadow sprite in the edge colour instead.
            foreach (Shadow effect in button.GetComponents<Shadow>()) Destroy(effect);
            // The button's own image is that soft shadow (it also keeps the click area); the visible pill is inset.
            Image image = button.GetComponent<Image>();
            image.sprite = CelebrationSprites.SoftShadow; image.type = Image.Type.Sliced; image.preserveAspect = false;
            image.pixelsPerUnitMultiplier = 1.6f;
            image.color = new Color(edge.r * .55f, edge.g * .55f, edge.b * .55f, .3f);
            image.raycastTarget = true;
            float m = ButtonShadowMargin;
            Image edgeImage = Layer("Edge", rect, CelebrationSprites.Rounded, edge, m, new Vector2(0f, 3f), CelebrationSprites.CornerMultiplier(48f));
            Image fillImage = Layer("Fill", rect, gradient ? CelebrationSprites.RoundedGradient : CelebrationSprites.Rounded, fill, m + 3.5f, new Vector2(0f, 3f), CelebrationSprites.CornerMultiplier(44.5f));
            Image gloss = Layer("Gloss", rect, CelebrationSprites.RoundedGloss, Color.white, m + 3.5f, new Vector2(0f, 3f), CelebrationSprites.CornerMultiplier(44.5f));
            gloss.color = new Color(1f, 1f, 1f, gradient ? .7f : .85f);
            edgeImage.transform.SetSiblingIndex(0);
            fillImage.transform.SetSiblingIndex(1);
            gloss.transform.SetSiblingIndex(2);
            float left = -ButtonWidth * .5f;
            Image iconImage = Picture("Icon", rect, icon, new Vector2(left + 62f, 4f), new Vector2(50f, 50f));
            iconImage.color = iconColor;
            Image divider = Panel("Divider", rect, new Vector2(left + 108f, 3f), new Vector2(3f, 50f), dividerColor);
            divider.sprite = null; divider.type = Image.Type.Simple;
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = text;
                // Text between the divider (+22 of air) and the right end (-30), centred in that space.
                float textLeft = left + 108f + 22f, textRight = ButtonWidth * .5f - 30f;
                Place(label.rectTransform, rect, new Vector2((textLeft + textRight) * .5f, 5f), new Vector2(textRight - textLeft, 64f));
                Style(label, titleFont, 38f, ink, TextAlignmentOptions.Center);
                label.fontSizeMin = 28f;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                foreach (Shadow legacy in label.GetComponents<Shadow>()) legacy.enabled = false;
                if (inkOutline.HasValue) { Outline(label, inkOutline.Value, .24f); MemoraPanelStyle.Underlay(label, Color.Lerp(inkOutline.Value, Color.black, .3f)); }
                else Outline(label, Color.clear, 0f);
                label.transform.SetAsLastSibling();
            }
            ColorBlock colors = button.colors;
            colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.88f, .91f, .95f);
            colors.disabledColor = new Color(.78f, .8f, .85f, 1f);
            colors.fadeDuration = .08f;
            button.colors = colors;
            // Pressed/disabled tints act on the pill itself, not on its shadow.
            button.targetGraphic = fillImage;
            if (button.GetComponent<MenuButtonFeedback>() == null) button.gameObject.AddComponent<MenuButtonFeedback>();
        }

        // =====================================================================================================
        // Data
        // =====================================================================================================

        public void ShowCompletion(IReadOnlyList<PlayerData> ranking) => ShowCompletion(ranking, null, null);

        public void ShowCompletion(IReadOnlyList<PlayerData> ranking, IReadOnlyList<PlayerData> withdrawn, PlayerData lastStanding)
            => ShowCompletion(ranking, withdrawn, lastStanding, null);

        /// <summary>
        /// Fills the screen with the real result: placed players in arrival order (the last one standing included),
        /// then the players who withdrew ("Desistiu", never a placement). The message follows how the match ended.
        /// <paramref name="times"/> (by player id): each participant's time; without it (older saves) the screen shows
        /// the placements only, as before.
        /// </summary>
        public void ShowCompletion(IReadOnlyList<PlayerData> ranking, IReadOnlyList<PlayerData> withdrawn, PlayerData lastStanding,
            IReadOnlyDictionary<string, EndTime> times)
        {
            HideChallenge();
            ShowPaused(false);
            HideTurnBanner();
            HideArrival();
            HideWithdrawConfirm();
            withdrawn = withdrawn ?? Array.Empty<PlayerData>();
            var entries = new List<PlayerData>(ranking);
            entries.AddRange(withdrawn);
            if (entries.Count == 0) return;
            shownRanking.Clear();
            shownPlacements.Clear();
            for (int i = 0; i < entries.Count; i++) { shownRanking.Add(entries[i].DisplayName); shownPlacements.Add(i < ranking.Count ? i + 1 : 0); }

            EndOutcome outcome = DescribeEnd(ranking, withdrawn, lastStanding);
            bool solo = outcome.Kind == EndKind.Solo || (outcome.Kind == EndKind.GivenUp && entries.Count == 1);
            bool nobodyPlaced = outcome.Kind == EndKind.GivenUp;
            if (completionTitle != null) completionTitle.text = "Fim de partida!";
            if (completionMessage != null) completionMessage.text = outcome.Message;
            if (endPanel == null || cardRect == null) { ShowLegacyCompletion(entries, ranking.Count); return; }

            // Winner card (or, in a solo match that was given up, the player with the "desistiu" badge) and the rows of
            // the main view ("Classificação final"); "Ranking de tempo" is filled from the same data when chosen.
            PrepareEndViews(entries, ranking.Count, outcome, solo, nobodyPlaced, times);
            LayoutEnd(entries.Count, solo);
            if (completionModal != null) completionModal.Show();
            else completionOverlay.SetActive(true);
            // The fanfare, then the celebration song; a match given up before anyone arrived ends on the calm menu song.
            if (nobodyPlaced) Memora.Audio.MemoraAudio.PlayMusic(Memora.Audio.MusicTrack.Menu);
            else Memora.Audio.MemoraAudio.PlaySting(Memora.Audio.Sfx.Victory, Memora.Audio.MusicTrack.Celebration);
            if (endMotion != null) StopCoroutine(endMotion);
            if (isActiveAndEnabled) endMotion = StartCoroutine(AnimateEnd());
            else endIntroDone = true;
        }

        /// <summary>The sentence under the title for a result (placed players first, then who withdrew).</summary>
        public static string EndMessageFor(IReadOnlyList<PlayerData> ranking, IReadOnlyList<PlayerData> withdrawn, PlayerData lastStanding)
            => DescribeEnd(ranking, withdrawn, lastStanding).Message;

        /// <summary>The winner card's caption for a result.</summary>
        public static string EndCaptionFor(IReadOnlyList<PlayerData> ranking, IReadOnlyList<PlayerData> withdrawn, PlayerData lastStanding)
            => DescribeEnd(ranking, withdrawn, lastStanding).WinnerCaption;

        /// <summary>
        /// THE single place that decides the final screen's texts, from the real result the rules produced (no ranking
        /// of its own): <paramref name="ranking"/> = placed players in placement order (arrivals, and the last-standing
        /// player at the placement the rules gave them), <paramref name="withdrawn"/> = who withdrew (never placed),
        /// <paramref name="lastStanding"/> = the player classified because everyone else still racing withdrew.
        ///   nobody placed                         → "Partida encerrada..."              / "Desistiu da partida"
        ///   one player, path completed            → "Parabéns, X! Você completou..."    / "Desafio concluído!"
        ///   last standing in 1st place            → "Parabéns, X! Você venceu a partida!" / "1º lugar • Vitória por desistência"
        ///   someone arrived first, the rest quit  → "Parabéns, X! Você chegou em primeiro lugar!" / "1º lugar • Primeiro a chegar!"
        ///   arrivals + withdrawals                → "Parabéns! Quem continuou concluiu a aventura!" / "1º lugar • Primeiro a chegar!"
        ///   everyone arrived                      → "Parabéns! Todos concluíram a aventura!" / "1º lugar • Primeiro a chegar!"
        /// Never "último" for a winner: a last-standing player only "wins by withdrawal" when nobody had arrived before.
        /// </summary>
        public static EndOutcome DescribeEnd(IReadOnlyList<PlayerData> ranking, IReadOnlyList<PlayerData> withdrawn, PlayerData lastStanding)
        {
            ranking = ranking ?? Array.Empty<PlayerData>();
            withdrawn = withdrawn ?? Array.Empty<PlayerData>();
            if (ranking.Count == 0)
                return withdrawn.Count == 0 ? new EndOutcome(EndKind.GivenUp, string.Empty, string.Empty)
                    : new EndOutcome(EndKind.GivenUp, "Partida encerrada. Que tal tentar de novo?", "Desistiu da partida");
            PlayerData first = ranking[0];
            if (ranking.Count + withdrawn.Count == 1)
                return new EndOutcome(EndKind.Solo, $"Parabéns, <b>{first.DisplayName}</b>! Você completou o percurso!", "Desafio concluído!");
            int lastPlacement = lastStanding != null ? IndexOf(ranking, lastStanding) + 1 : 0;
            if (lastPlacement == 1)
                return new EndOutcome(EndKind.WonByWithdrawal, $"Parabéns, <b>{first.DisplayName}</b>! Você venceu a partida!",
                    $"<b>{PlacementText(1)}</b> • Vitória por desistência");
            string firstArrival = $"<b>{PlacementText(1)}</b> • Primeiro a chegar!";
            if (lastPlacement > 1)
                return new EndOutcome(EndKind.FirstArrivedOthersWithdrew, $"Parabéns, <b>{first.DisplayName}</b>! Você chegou em primeiro lugar!", firstArrival);
            if (withdrawn.Count > 0)
                return new EndOutcome(EndKind.ArrivedWithWithdrawals, "Parabéns! Quem continuou concluiu a aventura!", firstArrival);
            return new EndOutcome(EndKind.AllArrived, "Parabéns! Todos concluíram a aventura!", firstArrival);
        }

        // =====================================================================================================
        // Layout
        // =====================================================================================================

        /// <summary>
        /// Stacks everything from the panel's top edge. Rows: one column for 2-3 players, two columns (read top to
        /// bottom, left then right) for 4-6, where the spacing tightens a little so the trophy, the panel and the
        /// buttons always fit the 960-unit content (16:9) without scrolling. Panel height: about 600-770 units.
        /// </summary>
        private void LayoutEnd(int count, bool solo)
        {
            int rest = Mathf.Clamp(count - 1, 0, endRows.Count);
            bool twoColumns = rest > 2;
            int perColumn = twoColumns ? (rest + 1) / 2 : rest;
            bool compact = count >= 4;
            // Vertical rhythm (from the panel's top edge): header (its gold rim ends at 106), 16 units of air, the
            // message pill (122..180), 16 units of air, the "Classificação final" pill (60 tall, centred on the box's
            // top edge, so it starts at 196), then the box. The message used to start at 103, inside the header's rim
            // and shadow; everything below moved down with it, and 6 players still fit 16:9 with the trophy (938/960).
            const float headerCenter = 46f, headerBottom = headerCenter + HeaderHeight * .5f + 6f, sectionGap = 16f;
            const float messageCenter = headerBottom + sectionGap + MessageHeight * .5f;
            const float boxTop = messageCenter + MessageHeight * .5f + sectionGap + 30f;
            // The winner card grows with what it shows (name, caption, time, "Novo recorde!"); the whole screen must
            // still fit the 960-unit content with the trophy above it. When it would not, the card first uses its
            // compact sizes, then the rows' gaps and heights and the air between sections tighten a little (never the
            // card's texts or the buttons).
            bool compactCard = compact;
            float cardHeight = CardHeightFor(compactCard);
            float cardAir = compact ? 40f : 50f, rowsAir = compact ? 22f : 20f, boxAir = compact ? 22f : 26f, buttonsAir = compact ? 24f : 28f;
            // Two columns use almost the whole box (2 x 445 + 16 inside 940) so names keep a readable size.
            float rowWidth = twoColumns ? 445f : 800f, rowHeight = compact ? 62f : 74f, rowGap = compact ? 10f : 16f, columnGap = 16f;
            float buttonHeight = compact ? 88f : 96f;
            float RowsHeight() => perColumn > 0 ? rowsAir + perColumn * rowHeight + (perColumn - 1) * rowGap : 0f;
            float Total() => boxTop + cardAir + cardHeight + RowsHeight() + boxAir + buttonsAir + buttonHeight + 34f;
            const float maxHeight = 960f - TrophyOverhang;
            if (Total() > maxHeight && !compactCard) { compactCard = true; cardHeight = CardHeightFor(true); }
            float excess = Total() - maxHeight;
            if (excess > 0f && perColumn > 1)
            {
                float cut = Mathf.Min(excess, (perColumn - 1) * (rowGap - 6f));
                rowGap -= cut / (perColumn - 1); excess -= cut;
            }
            if (excess > 0f && perColumn > 0)
            {
                float cut = Mathf.Min(excess, perColumn * (rowHeight - 54f));
                rowHeight -= cut / perColumn; excess -= cut;
            }
            if (excess > 0f)
            {
                float cut = Mathf.Min(excess, (cardAir - 34f) + (rowsAir - 14f) + (boxAir - 16f) + (buttonsAir - 18f));
                float k = cut / Mathf.Max(1f, (cardAir - 34f) + (rowsAir - 14f) + (boxAir - 16f) + (buttonsAir - 18f));
                cardAir -= (cardAir - 34f) * k; rowsAir -= (rowsAir - 14f) * k; boxAir -= (boxAir - 16f) * k; buttonsAir -= (buttonsAir - 18f) * k;
            }
            float cardTop = boxTop + cardAir;
            float rowsTop = cardTop + cardHeight + rowsAir;
            float rowsBottom = perColumn > 0 ? rowsTop + perColumn * rowHeight + (perColumn - 1) * rowGap : cardTop + cardHeight;
            float boxBottom = rowsBottom + boxAir;
            float buttonsTop = boxBottom + buttonsAir;
            float height = buttonsTop + buttonHeight + 34f;
            float top = height * .5f;

            endPanel.sizeDelta = new Vector2(EndWidth, height);
            headerRect.anchoredPosition = new Vector2(0f, top - headerCenter);
            float headerTop = top - headerCenter + HeaderHeight * .5f;
            // The cup's base sits 6 units behind the header's top edge (no gap, no overlap with the title).
            trophyGroup.anchoredPosition = new Vector2(0f, headerTop + 56f);
            trophyGroup.SetSiblingIndex(headerRect.GetSiblingIndex());
            messageRect.anchoredPosition = new Vector2(0f, top - messageCenter);

            boxRect.sizeDelta = new Vector2(BoxWidth, boxBottom - boxTop);
            boxRect.anchoredPosition = new Vector2(0f, top - (boxTop + boxBottom) * .5f);
            labelRect.anchoredPosition = new Vector2(0f, top - boxTop);
            labelRect.gameObject.SetActive(!solo);
            LayoutTabs();
            float boxCenter = top - (boxTop + boxBottom) * .5f;

            // Winner card (positions relative to the box centre).
            cardRect.sizeDelta = new Vector2(CardWidth, cardHeight);
            cardRect.anchoredPosition = new Vector2(0f, top - cardTop - cardHeight * .5f - boxCenter);
            // The portrait keeps its own size (it does not grow with a taller card) and stays centred vertically.
            float avatarX = -CardWidth * .5f + 165f, scale = compactCard ? 140f / 170f : 1f;
            SetChild(cardRect, "Glow", new Vector2(avatarX, 0f), new Vector2(230f, 230f) * scale);
            SetChild(cardRect, "AvatarRing", new Vector2(avatarX, 0f), new Vector2(150f, 150f) * scale);
            SetChild(cardRect, "AvatarRim", new Vector2(avatarX, 0f), new Vector2(138f, 138f) * scale);
            SetChild(cardRect, "AvatarSun", new Vector2(avatarX, 0f), new Vector2(128f, 128f) * scale);
            SetChild(cardRect, "Avatar", new Vector2(avatarX, 4f * scale), new Vector2(96f, 132f) * scale);
            SetChild(cardRect, "Medal", new Vector2(avatarX + 58f * scale, -40f * scale), new Vector2(64f, 83f) * scale);
            cardMedal.rectTransform.localScale = Vector3.one;
            SetChild(cardRect, "Sparkle", new Vector2(avatarX + 56f * scale, 66f * scale), new Vector2(32f, 32f) * scale);
            SetChild(cardRect, "Divider", new Vector2(avatarX + 112f, 0f), new Vector2(4f, cardHeight - 70f));
            SetChild(cardRect, "LaurelLeft", new Vector2(-CardWidth * .5f + 34f, -4f), new Vector2(50f, 75f) * scale);
            SetChild(cardRect, "LaurelRight", new Vector2(CardWidth * .5f - 34f, -4f), new Vector2(50f, 75f) * scale);
            // Text column: from 24 units after the divider to just before the right laurel.
            float columnLeft = avatarX + 136f, columnRight = CardWidth * .5f - 62f;
            // Name, caption, the "Tempo de conclusão" capsule and "Novo recorde!", stacked in the text column.
            LayoutCardTexts((columnLeft + columnRight) * .5f, columnRight - columnLeft, cardHeight, compactCard);
            cardMedalLabel.fontSize = cardMedalLabel.fontSizeMax = 28f * scale;

            // Other participants.
            for (int i = 0; i < rest; i++)
            {
                EndRow row = endRows[i];
                int column = twoColumns ? i / perColumn : 0;
                int line = twoColumns ? i % perColumn : i;
                float x = twoColumns ? (column == 0 ? -1f : 1f) * (rowWidth + columnGap) * .5f : 0f;
                float y = top - rowsTop - rowHeight * .5f - line * (rowHeight + rowGap) - boxCenter;
                LayoutRow(row, rowWidth, rowHeight, twoColumns);
                row.rest = new Vector2(x, y);
                row.root.anchoredPosition = row.rest;
            }

            // Buttons.
            buttonsRect.anchoredPosition = new Vector2(0f, top - buttonsTop - buttonHeight * .5f);
            foreach (Button button in new[] { finishExitButton, playAgainButton })
            {
                var rect = (RectTransform)button.transform;
                // The rect includes the shadow margin; the pill keeps ButtonWidth x buttonHeight.
                rect.sizeDelta = new Vector2(ButtonWidth, buttonHeight) + Vector2.one * ButtonShadowMargin * 2f;
                rect.anchoredPosition = new Vector2((button == finishExitButton ? -1f : 1f) * (ButtonWidth + ButtonGap) * .5f, 0f);
            }
            PlaceTitleSparkles();
            LayoutRecordBadge();
            if (completionModal != null) completionModal.SetBasePosition(new Vector2(0f, -TrophyOverhang * .5f));
        }

        private void LayoutRow(EndRow row, float width, float height, bool narrow)
        {
            row.root.sizeDelta = new Vector2(width, height);
            float left = -width * .5f;
            float badge = narrow ? 40f : 46f;
            bool medal = row.badge.sprite != CelebrationSprites.WithdrawnBadge;
            row.badge.rectTransform.sizeDelta = medal ? new Vector2(badge, badge * 1.3f) : new Vector2(badge, badge);
            row.badge.rectTransform.anchoredPosition = new Vector2(left + (narrow ? 34f : 48f), medal ? -4f : 0f);
            row.badgeLabel.rectTransform.anchoredPosition = new Vector2(0f, badge * .17f);
            row.badgeLabel.fontSize = row.badgeLabel.fontSizeMax = narrow ? 17f : 20f;
            float avatarX = left + (narrow ? 84f : 112f);
            row.portrait.rectTransform.anchoredPosition = new Vector2(avatarX, 1f);
            row.portrait.rectTransform.sizeDelta = narrow ? new Vector2(38f, 54f) : new Vector2(44f, 62f);
            float dividerX = avatarX + (narrow ? 30f : 40f);
            row.divider.rectTransform.anchoredPosition = new Vector2(dividerX, 0f);
            row.divider.rectTransform.sizeDelta = new Vector2(3f, height - 30f);
            // Wider when it carries a time ("12min 35s" with its stopwatch); "Desistiu" and placements keep the old size.
            bool timed = row.statusIcon.gameObject.activeSelf;
            float pillWidth = timed ? (narrow ? 138f : 200f) : narrow ? 108f : 150f, pillHeight = narrow ? 36f : 42f;
            float pillX = width * .5f - (narrow ? 14f : 24f) - pillWidth * .5f;
            row.statusPill.rectTransform.anchoredPosition = new Vector2(pillX, 0f);
            row.statusPill.rectTransform.sizeDelta = new Vector2(pillWidth, pillHeight);
            row.statusPill.pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(pillHeight * .5f);
            row.status.rectTransform.sizeDelta = new Vector2(pillWidth - 12f, pillHeight - 8f);
            row.status.fontSize = row.status.fontSizeMax = narrow ? 19f : 23f;
            LayoutStatus(row, pillWidth, pillHeight, narrow);
            float nameLeft = dividerX + 18f, nameRight = pillX - pillWidth * .5f - 14f;
            row.name.rectTransform.anchoredPosition = new Vector2((nameLeft + nameRight) * .5f, 1f);
            row.name.rectTransform.sizeDelta = new Vector2(nameRight - nameLeft, height - 16f);
            row.name.fontSize = row.name.fontSizeMax = narrow ? 26f : 30f;
            row.name.fontSizeMin = narrow ? 18f : 20f;
        }

        /// <summary>Two sparkles on each side of the title, measured from its real width so they never cover a letter.</summary>
        private void PlaceTitleSparkles()
        {
            if (completionTitle == null || titleSparkles.Count < 4) return;
            float width = completionTitle.GetPreferredValues(completionTitle.text).x;
            width = Mathf.Min(width, completionTitle.rectTransform.sizeDelta.x);
            // Big star just outside the lettering (outline included), the small one a little further out and lower;
            // both stay inside the ribbon's straight part.
            float half = Mathf.Min(width * .5f + 34f, HeaderWidth * .5f - 84f);
            titleSparkles[0].rectTransform.anchoredPosition = new Vector2(-half, 10f);
            titleSparkles[1].rectTransform.anchoredPosition = new Vector2(half, 10f);
            titleSparkles[2].rectTransform.anchoredPosition = new Vector2(-half - 30f, -16f);
            titleSparkles[3].rectTransform.anchoredPosition = new Vector2(half + 30f, -16f);
        }

        // =====================================================================================================
        // Motion
        // =====================================================================================================

        /// <summary>
        /// A short ceremony, all in unscaled time: the trophy drops in with a small bounce, the header pops, the
        /// message and the ranking fade in, the winner card rises, the other rows slide in one after another, then
        /// the buttons. Afterwards only gentle loops: slowly turning rays, twinkling sparkles, a soft glow on the
        /// winner and a shine sweeping across their card every few seconds.
        /// </summary>
        private IEnumerator AnimateEnd()
        {
            var rows = new List<EndRow>();
            foreach (EndRow row in endRows) if (row.root.gameObject.activeSelf) { row.group.alpha = 0f; rows.Add(row); }
            Vector2 trophyRest = trophyGroup.anchoredPosition;
            trophyCanvas.alpha = 0f; headerGroup.alpha = 0f; messageGroup.alpha = 0f; boxGroup.alpha = 0f; cardGroup.alpha = 0f; buttonsGroup.alpha = 0f;
            if (NewRecordVisible) recordGroup.alpha = 0f;
            yield return new WaitForSecondsRealtime(.1f);
            // The panel is live now: measure the time capsule and the badge again (still invisible, alpha 0).
            RefreshCardTexts();

            StartCoroutine(UIMotion.Tween(.3f, t =>
            {
                headerGroup.alpha = UIMotion.EaseOutCubic(t);
                headerRect.localScale = Vector3.one * Mathf.LerpUnclamped(.85f, 1f, UIMotion.EaseOutBack(t, 1.5f));
            }));
            yield return UIMotion.Tween(.5f, t =>
            {
                trophyCanvas.alpha = Mathf.Clamp01(t * 2f);
                trophyGroup.anchoredPosition = trophyRest + Vector2.up * (1f - UIMotion.EaseOutBack(t, 1.9f)) * 46f;
                trophyGroup.localScale = Vector3.one * Mathf.LerpUnclamped(.6f, 1f, UIMotion.EaseOutBack(t, 1.6f));
            });
            Sprite star = theme != null ? theme.starYellow : null;
            UIEffects.Sparkles(endPanel, trophyRest + new Vector2(0f, 20f), star, 7, 30f, 150f);
            StartCoroutine(UIMotion.Tween(.3f, t => messageGroup.alpha = UIMotion.EaseOutCubic(t)));
            yield return UIMotion.Tween(.25f, t => boxGroup.alpha = UIMotion.EaseOutCubic(t));
            yield return UIMotion.Tween(.4f, t =>
            {
                cardGroup.alpha = UIMotion.EaseOutCubic(t);
                cardRect.localScale = Vector3.one * Mathf.LerpUnclamped(.9f, 1f, UIMotion.EaseOutBack(t, 1.4f));
            });
            StartCoroutine(UIMotion.Pop(cardMedal.rectTransform, .2f, .4f));
            foreach (EndRow row in rows)
            {
                EndRow current = row;
                StartCoroutine(UIMotion.Tween(.3f, t =>
                {
                    current.group.alpha = UIMotion.EaseOutCubic(t);
                    current.root.anchoredPosition = current.rest + Vector2.left * (1f - UIMotion.EaseOutCubic(t)) * 28f;
                }));
                yield return new WaitForSecondsRealtime(.09f);
            }
            // "Novo recorde!" pops in with a few stars once its card or row is in place.
            if (NewRecordVisible) StartCoroutine(RevealRecord());
            Vector2 buttonsRest = buttonsRect.anchoredPosition;
            yield return UIMotion.Tween(.3f, t =>
            {
                buttonsGroup.alpha = UIMotion.EaseOutCubic(t);
                buttonsRect.anchoredPosition = buttonsRest + Vector2.down * (1f - UIMotion.EaseOutCubic(t)) * 16f;
            });
            // From here the tabs switch between "Classificação final" and "Ranking de tempo".
            endIntroDone = true;

            float sweep = 0f;
            for (float time = 0f; CompletionVisible; time += Time.unscaledDeltaTime)
            {
                trophyRays.localEulerAngles = new Vector3(0f, 0f, time * 8f);
                trophyRays.GetComponent<Image>().color = new Color(1f, 1f, 1f, .75f + .2f * Mathf.Sin(time * 1.6f));
                for (int i = 0; i < titleSparkles.Count; i++)
                {
                    float pulse = 1f + .12f * Mathf.Sin(time * 3f + i * 1.7f);
                    titleSparkles[i].rectTransform.localScale = new Vector3((i % 2 == 1 ? -1f : 1f) * pulse, pulse, 1f);
                }
                cardAvatarGlow.color = new Color(1f, .93f, .55f, .42f + .16f * Mathf.Sin(time * 2.4f));
                cardSparkle.rectTransform.localScale = Vector3.one * (1f + .15f * Mathf.Sin(time * 3.4f));
                PulseRecord(time);
                // A shine crosses the winner card every four seconds.
                sweep += Time.unscaledDeltaTime;
                float phase = Mathf.Repeat(sweep, 4f) / 1.1f;
                cardShine.gameObject.SetActive(phase < 1f);
                if (phase < 1f) cardShine.anchoredPosition = new Vector2(Mathf.Lerp(-CardWidth * .6f, CardWidth * .6f, UIMotion.EaseInOutSine(phase)), 0f);
                yield return null;
            }
            endMotion = null;
        }

        // =====================================================================================================
        // Helpers
        // =====================================================================================================

        /// <summary>A full-size layer of <paramref name="parent"/> (stretched, inset by <paramref name="inset"/>; negative grows).</summary>
        private Image Layer(string name, RectTransform parent, Sprite sprite, Color color, float inset, Vector2 offset, float multiplier)
        {
            RectTransform rect = NewRect(name, parent, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset) + offset;
            rect.offsetMax = new Vector2(-inset, -inset) + offset;
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite; image.type = Image.Type.Sliced; image.pixelsPerUnitMultiplier = multiplier;
            image.color = color; image.raycastTarget = false;
            return image;
        }

        private static void SetChild(RectTransform parent, string name, Vector2 position, Vector2 size)
        {
            Transform child = parent.Find(name);
            if (child == null) return;
            var rect = (RectTransform)child;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static int IndexOf(IReadOnlyList<PlayerData> list, PlayerData player)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == player) return i;
            return -1;
        }

        /// <summary>Without the skin (no canvas at startup): the authored rows, placed players first.</summary>
        private void ShowLegacyCompletion(IReadOnlyList<PlayerData> entries, int placed)
        {
            for (int i = 0; i < completionPortraits.Length; i++)
            {
                completionPortraits[i].transform.parent.gameObject.SetActive(i < entries.Count);
                if (i >= entries.Count) continue;
                completionPortraits[i].sprite = catalog.GetSprite(entries[i].CharacterId);
                completionNames[i].richText = true;
                completionNames[i].text = entries.Count == 1 ? entries[i].DisplayName
                    : i < placed ? $"{PlacementText(i + 1)} - {entries[i].DisplayName}" : $"{entries[i].DisplayName} (desistiu)";
            }
            if (completionModal != null) completionModal.Show();
            else completionOverlay.SetActive(true);
        }
    }
}
