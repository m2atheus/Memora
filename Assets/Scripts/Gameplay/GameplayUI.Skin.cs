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
        /// <summary>Opacity of the HUD info bar while a challenge has the focus (the pause button stays opaque).</summary>
        private const float HudDimmedAlpha = .6f;
        private RectTransform challengePanel, challengeBody, challengeGrid;
        private float pairRowY, pairRight;
        private CanvasGroup hudInfo;
        private Coroutine hudFade;
        private int shownPairs = -1, pairTotal = 1;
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

        /// <summary>Fixed size for a child of a layout group (the group never stretches or squeezes it).</summary>
        private static void Fixed(GameObject target, float width, float height)
        {
            LayoutElement element = target.GetComponent<LayoutElement>();
            if (element == null) element = target.AddComponent<LayoutElement>();
            element.minWidth = element.preferredWidth = width;
            element.minHeight = element.preferredHeight = height;
            element.flexibleWidth = element.flexibleHeight = 0f;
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
            // "Memória das Conexões": the explanation strip shares the feedback row (GameplayUI.Connections.cs).
            BuildConnectionStrip(panel);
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
        public void FitChallenge(Vector2 gridSize) => FitChallenge(gridSize, false);

        /// <summary>
        /// Same; <paramref name="connections"/> ("Memória das Conexões") gives the footer the extra height of the
        /// educational explanation (see <see cref="ChallengePanelLayout.ForConnections"/>). The cards keep their size.
        /// </summary>
        public void FitChallenge(Vector2 gridSize, bool connections)
        {
            if (challengePanel == null) return;
            ChallengePanelLayout layout = connections ? ChallengePanelLayout.ForConnections(gridSize) : ChallengePanelLayout.For(gridSize);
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
            // The other phases keep the pill exactly where it was; a connections footer centres it in its taller row.
            feedbackPill.rectTransform.anchoredPosition = new Vector2(0f, connections ? layout.FooterCenterY : -top + 38f);
            feedbackPill.rectTransform.sizeDelta = new Vector2(feedbackWidth, 52f);
            Place(challengeFeedback.rectTransform, feedbackPill.rectTransform, Vector2.zero, new Vector2(feedbackWidth - 40f, 48f));
            LayoutConnectionStrip(layout);
            if (challengeModal != null) challengeModal.SetBasePosition(layout.Center);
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
