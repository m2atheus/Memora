using System.Collections;
using Memora.Models;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>
    /// "Memória das Conexões": the educational strip of the challenge panel, the reward of a connection found. It takes
    /// the place of the feedback pill at the bottom of the panel (below the cards, never over them):
    ///   line 1 - the pair, bold and dark green, between two small stars ("Carro + Garagem");
    ///   line 2 - why they go together, dark blue on the light green sheet, wrapping to a second line when needed.
    /// The panel of a connections challenge is extended downwards for it (<see cref="ChallengePanelLayout.ForConnections"/>)
    /// and the strip fills that footer with air above, below and on the sides. It has its own palette (never the
    /// player's colour, which stays on the panel's frame and ribbon), a defined green border and only a faint shadow.
    /// It fades in with a short rise (about 0.2 s) and a gentle pop of the pair's name, stays long enough to be read
    /// (frozen while paused), then fades out and the feedback pill comes back. It never blocks input: the player keeps
    /// looking for pairs while it is shown. Any new feedback (a miss, an empty or special card) replaces it at once.
    /// In the tightest footer (3-row grids in "Difícil") a second line would shrink the text, so the pair and the
    /// explanation share one line there, separated by a thin divider.
    /// </summary>
    public sealed partial class GameplayUI
    {
        // ---- motion ----
        private const float InsightInSeconds = .22f, InsightOutSeconds = .35f, InsightRise = 12f;
        // ---- geometry (content units) ----
        /// <summary>Strip height limits; from a 140 footer (2-row grids) the strip gets 100.</summary>
        private const float InsightMinHeight = 60f, InsightMaxHeight = 104f;
        /// <summary>Two lines from this height; below it the pair and the explanation share one line.</summary>
        private const float InsightTwoLineHeight = 80f;
        /// <summary>Air to the panel's bottom edge and to the cards (more above: the cards are busy); tight footer: 6 and 6.</summary>
        private const float InsightGapBelow = 12f, InsightGapAbove = 18f, InsightGapTight = 6f;
        /// <summary>Inner padding on the sides and, in the two-line layout, above and below.</summary>
        private const float InsightPadX = 48f, InsightPadY = 12f, InsightLineGap = 4f;
        private const float InsightMinWidth = 700f, InsightBorder = 4f;
        /// <summary>One-line layout: room between the pair and the explanation, with a thin divider in the middle.</summary>
        private const float InsightSeparator = 34f;
        /// <summary>Stars beside the pair's name (two-line layout).</summary>
        private const float InsightStarSize = 24f, InsightStarGap = 14f;
        // ---- type: the pair a little larger than the explanation; neither goes below a size easy to read ----
        private const float InsightTitleSize = 30f, InsightTitleMin = 22f, InsightTextSize = 27f, InsightTextMin = 21f;
        /// <summary>Line heights used to give each row its room (about 1.2 x the font size).</summary>
        private const float InsightTitleLine = 36f, InsightTextLine = 33f;
        // ---- palette: the strip's own identity, readable whatever the player's colour ----
        private static readonly Color InsightEdge = new Color32(92, 178, 118, 255);
        private static readonly Color InsightFill = new Color32(240, 251, 243, 255);
        /// <summary>Dark green (contrast about 6:1 on the fill).</summary>
        private static readonly Color InsightTitleInk = new Color32(18, 104, 54, 255);
        /// <summary>Dark blue (contrast about 11:1 on the fill).</summary>
        private static readonly Color InsightTextInk = new Color32(24, 50, 94, 255);
        private static readonly Color InsightStarFallback = new Color32(255, 196, 46, 255);
        // ---- reading aid ("Perguntas e Respostas"): a calm blue strip, never the green of a success ----
        private static readonly Color ReadingEdge = new Color32(120, 162, 224, 255);
        private static readonly Color ReadingFill = new Color32(243, 248, 255, 255);
        /// <summary>"Pergunta" in dark amber (the question's yellow "?"), "Resposta" in dark green (the answer's check).</summary>
        private static readonly Color ReadingQuestionInk = new Color32(150, 92, 0, 255);
        private static readonly Color ReadingAnswerInk = new Color32(18, 104, 54, 255);
        /// <summary>The reading strip stays while the card waits for its partner; the next result replaces it anyway.</summary>
        private const float ReadingHoldSeconds = 12f;
        private bool insightReading;

        private RectTransform insightStrip;
        private CanvasGroup insightGroup, feedbackGroup;
        private Image insightEdge, insightFill, insightDivider, insightStarLeft, insightStarRight;
        private TMP_Text insightTitle, insightText;
        private Coroutine insightRoutine;
        private Vector2 insightBase;
        /// <summary>Widest strip (the grid width) and the height the footer offers it (one text line / longest).</summary>
        private float insightMaxWidth = 1100f, insightHeight = 66f, insightRoom = 66f;
        private bool insightPaused;
        /// <summary>The strip's sentence, and its shorter form for the one-line layout (e.g. the answer alone).</summary>
        private string insightFullText = string.Empty, insightCompactText = string.Empty;

        /// <summary>The educational strip is on screen (fading in, held or fading out).</summary>
        public bool ConnectionInsightVisible => insightStrip != null && insightStrip.gameObject.activeSelf;
        public string ConnectionInsightTitle => insightTitle != null ? insightTitle.text : string.Empty;
        public string ConnectionInsightText => insightText != null ? insightText.text : string.Empty;
        /// <summary>The full sentence of the strip (shown whole whenever the strip has two lines).</summary>
        public string ConnectionInsightFullText => insightFullText;
        /// <summary>Size of the strip as laid out for the current explanation (content units).</summary>
        public Vector2 ConnectionInsightSize => insightStrip != null ? insightStrip.sizeDelta : Vector2.zero;

        private void BuildConnectionStrip(RectTransform panel)
        {
            insightStrip = NewRect("ConnectionStrip", panel, Vector2.zero, new Vector2(900f, insightHeight));
            insightStrip.SetSiblingIndex(feedbackPill.transform.GetSiblingIndex() + 1);
            insightGroup = insightStrip.gameObject.AddComponent<CanvasGroup>();
            insightGroup.interactable = insightGroup.blocksRaycasts = false;
            // A defined green border around a light green sheet (two rounded layers, like every panel of the game).
            insightEdge = Panel("Edge", insightStrip, Vector2.zero, new Vector2(900f, insightHeight), InsightEdge);
            AddShadow(insightEdge, new Vector2(0f, -2f), .1f);
            insightFill = Panel("Fill", insightStrip, Vector2.zero, new Vector2(900f - 2f * InsightBorder, insightHeight - 2f * InsightBorder), InsightFill);
            insightDivider = Panel("Divider", insightStrip, Vector2.zero, new Vector2(2f, 30f), InsightEdge);
            insightDivider.sprite = null;
            insightDivider.type = Image.Type.Simple;
            insightDivider.gameObject.SetActive(false);
            Sprite star = theme != null ? (theme.starYellow != null ? theme.starYellow : theme.starSmall) : null;
            insightStarLeft = Picture("StarLeft", insightStrip, star, Vector2.zero, new Vector2(InsightStarSize, InsightStarSize));
            insightStarRight = Picture("StarRight", insightStrip, star, Vector2.zero, new Vector2(InsightStarSize, InsightStarSize));
            foreach (Image image in new[] { insightStarLeft, insightStarRight })
            {
                image.color = star != null ? Color.white : InsightStarFallback;
                if (star == null) image.sprite = ProceduralSprites.Circle;
            }
            insightTitle = Label("PairTitle", insightStrip, Vector2.zero, new Vector2(600f, InsightTitleLine), InsightTitleSize, titleFont, InsightTitleInk, TextAlignmentOptions.Center);
            insightTitle.fontSizeMin = InsightTitleMin;
            insightTitle.textWrappingMode = TextWrappingModes.NoWrap;
            insightText = Label("Explanation", insightStrip, Vector2.zero, new Vector2(600f, InsightTextLine), InsightTextSize, bodyFont, InsightTextInk, TextAlignmentOptions.Center);
            insightText.fontSizeMin = InsightTextMin;
            insightText.lineSpacing = -10f;
            // Never an ellipsis and never a cut word: a long explanation wraps (whole words) instead.
            insightTitle.overflowMode = TextOverflowModes.Overflow;
            insightText.overflowMode = TextOverflowModes.Overflow;
            if (feedbackPill.GetComponent<CanvasGroup>() == null) feedbackGroup = feedbackPill.gameObject.AddComponent<CanvasGroup>();
            else feedbackGroup = feedbackPill.GetComponent<CanvasGroup>();
            feedbackGroup.interactable = feedbackGroup.blocksRaycasts = false;
            insightGroup.alpha = 0f;
            insightStrip.gameObject.SetActive(false);
        }

        /// <summary>
        /// The footer row of the panel (bottom of the panel, under the grid): the strip sits in it with air to the
        /// panel's edge and to the cards, and is at most as wide as the grid area. Called by FitChallenge.
        /// </summary>
        private void LayoutConnectionStrip(ChallengePanelLayout layout)
        {
            if (insightStrip == null) return;
            // The body starts 10 units inside the panel's bottom edge; the grid starts at the footer's top.
            float usable = layout.Footer - 10f;
            bool roomy = usable - InsightGapBelow - InsightGapAbove >= InsightTwoLineHeight;
            float below = roomy ? InsightGapBelow : InsightGapTight, above = roomy ? InsightGapAbove : InsightGapTight;
            insightHeight = Mathf.Min(Mathf.Max(InsightMinHeight, usable - below - above), InsightMaxHeight);
            // A wrapped (two-line) explanation may grow upwards until 6 units from the cards.
            insightRoom = Mathf.Max(insightHeight, usable - below - InsightGapTight);
            // Anchored to the bottom of its row: a taller (two-line) explanation grows upwards, into the gap above.
            insightBase = new Vector2(0f, -layout.Top + 10f + below + insightHeight * .5f);
            insightStrip.anchoredPosition = insightBase;
            insightMaxWidth = Mathf.Max(InsightMinWidth, layout.Size.x - 2f * ChallengePanelLayout.SideMargin);
            if (ConnectionInsightVisible) FitConnectionStrip();
        }

        /// <summary>
        /// Reading aid of "Perguntas e Respostas": the first card of an attempt is face up, so its own text is shown larger
        /// in the strip ("Pergunta" or "Resposta" + the full text). Only that card, already visible on the grid: nothing
        /// hidden is revealed and nothing hints at its partner. It never blocks the second pick, whose result replaces it.
        /// </summary>
        public void ShowQuizReading(CardData card)
        {
            if (insightStrip == null || card == null || card.Role == CardRole.None) return;
            StopInsight();
            bool question = card.Role == CardRole.Question;
            ApplyInsightPalette(true, question ? ReadingQuestionInk : ReadingAnswerInk);
            insightTitle.text = question ? "Pergunta" : "Resposta";
            insightFullText = insightCompactText = QuizCardBank.ForDisplay(card.DisplayName);
            insightText.text = insightFullText;
            FitConnectionStrip();
            insightStrip.gameObject.SetActive(true);
            if (isActiveAndEnabled) insightRoutine = StartCoroutine(PlayInsight(ReadingHoldSeconds));
            else { insightGroup.alpha = 1f; if (feedbackGroup != null) feedbackGroup.alpha = 0f; }
        }

        /// <summary>True while the strip shows the reading aid (not a success).</summary>
        public bool QuizReadingVisible => ConnectionInsightVisible && insightReading;

        private void ApplyInsightPalette(bool reading, Color titleInk)
        {
            insightReading = reading;
            insightEdge.color = reading ? ReadingEdge : InsightEdge;
            insightFill.color = reading ? ReadingFill : InsightFill;
            insightDivider.color = reading ? ReadingEdge : InsightEdge;
            insightTitle.color = titleInk;
        }

        /// <summary>Shows the explanation of a connection just found (see the class summary).</summary>
        public void ShowConnectionInsight(ConnectionInsight insight)
        {
            if (insightStrip == null || string.IsNullOrEmpty(insight.Explanation)) return;
            StopInsight();
            ApplyInsightPalette(false, InsightTitleInk);
            insightTitle.text = insight.Title;
            insightFullText = insight.Explanation;
            insightCompactText = insight.Compact;
            insightText.text = insightFullText;
            FitConnectionStrip();
            insightStrip.gameObject.SetActive(true);
            // The last pair of a challenge: the panel closes once it is read (see ConnectionInsight.FinalReadSeconds).
            if (isActiveAndEnabled) insightRoutine = StartCoroutine(PlayInsight(insight.HoldSeconds));
            else { insightGroup.alpha = 1f; if (feedbackGroup != null) feedbackGroup.alpha = 0f; }
        }

        /// <summary>Puts the feedback pill back; <paramref name="seconds"/> 0 hides the strip at once.</summary>
        public void HideConnectionInsight(float seconds = 0f)
        {
            if (!ConnectionInsightVisible) return;
            StopInsight();
            if (seconds <= 0f || !isActiveAndEnabled) { ResetInsight(); return; }
            insightRoutine = StartCoroutine(FadeInsightOut(seconds));
        }

        private void StopInsight()
        {
            if (insightRoutine != null) StopCoroutine(insightRoutine);
            insightRoutine = null;
        }

        private void ResetInsight()
        {
            insightGroup.alpha = 0f;
            insightStrip.localScale = Vector3.one;
            insightStrip.anchoredPosition = CurrentInsightBase;
            insightTitle.rectTransform.localScale = Vector3.one;
            insightStrip.gameObject.SetActive(false);
            if (feedbackGroup != null) feedbackGroup.alpha = 1f;
        }

        /// <summary>Resting centre of the strip for its current height (it grows upwards from the bottom of its row).</summary>
        private Vector2 CurrentInsightBase => insightBase + Vector2.up * (insightStrip.sizeDelta.y - insightHeight) * .5f;

        /// <summary>
        /// Lays out the current pair and explanation. Two lines (footer tall enough): the pair on top, the explanation
        /// below; an explanation too long for one line (even slightly smaller) wraps to two lines and the strip grows
        /// upwards for it, within its row. One line (tightest footer): pair, divider, explanation, centred as a group.
        /// Widths are measured at the largest sizes; the text only shrinks, down to its minimum, when a line would not
        /// fit otherwise. The strip is as wide as its content (at least <see cref="InsightMinWidth"/>, at most the grid).
        /// </summary>
        private void FitConnectionStrip()
        {
            insightTitle.fontSize = InsightTitleSize;
            insightText.fontSize = InsightTextSize;
            insightTitle.rectTransform.localScale = Vector3.one;
            bool twoLines = insightHeight >= InsightTwoLineHeight;
            // One line has room for a short sentence only: the compact form (the same text for connections).
            insightText.text = twoLines || string.IsNullOrEmpty(insightCompactText) ? insightFullText : insightCompactText;
            float titleWidth = insightTitle.GetPreferredValues(insightTitle.text, 4000f, InsightTitleLine).x + 4f;
            float textWidth = insightText.GetPreferredValues(insightText.text, 4000f, InsightTextLine).x + 4f;
            insightDivider.gameObject.SetActive(!twoLines);
            // Stars only celebrate a success; the reading aid stays plain.
            insightStarLeft.gameObject.SetActive(twoLines && !insightReading);
            insightStarRight.gameObject.SetActive(twoLines && !insightReading);
            float titleBlock = titleWidth + 2f * (InsightStarSize + InsightStarGap);
            float maxContent = insightMaxWidth - 2f * InsightPadX;

            if (!twoLines)
            {
                float width = Mathf.Clamp(titleWidth + InsightSeparator + textWidth + 2f * InsightPadX, InsightMinWidth, insightMaxWidth);
                float content = width - 2f * InsightPadX;
                SizeStrip(width, insightHeight);
                float row = insightHeight - 2f * Mathf.Clamp((insightHeight - 40f) * .5f, 8f, 12f);
                // When both do not fit, both narrow in proportion (and shrink a little, never below their minimum).
                float fit = Mathf.Min(1f, (content - InsightSeparator) / (titleWidth + textWidth));
                float tw = titleWidth * fit, xw = textWidth * fit;
                float left = -(tw + InsightSeparator + xw) * .5f;
                insightText.textWrappingMode = TextWrappingModes.NoWrap;
                Place(insightTitle.rectTransform, insightStrip, new Vector2(left + tw * .5f, 0f), new Vector2(tw, row));
                insightDivider.rectTransform.sizeDelta = new Vector2(2f, row * .7f);
                insightDivider.rectTransform.anchoredPosition = new Vector2(left + tw + InsightSeparator * .5f, 0f);
                Place(insightText.rectTransform, insightStrip, new Vector2(left + tw + InsightSeparator + xw * .5f, 0f), new Vector2(xw, row));
                return;
            }

            // Two lines. A second line for the explanation only when even its minimum size would not fit in one.
            bool wrap = textWidth * InsightTextMin / InsightTextSize > maxContent;
            insightText.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            float textRows = wrap ? 2f : 1f;
            float height = Mathf.Clamp(2f * InsightPadY + InsightTitleLine + InsightLineGap + textRows * InsightTextLine, insightHeight, insightRoom);
            float contentWidth = Mathf.Min(maxContent, Mathf.Max(titleBlock, wrap ? maxContent : textWidth));
            float stripWidth = Mathf.Max(InsightMinWidth, contentWidth + 2f * InsightPadX);
            SizeStrip(stripWidth, height);
            // Rows share the inner height in proportion to their line heights; the whole block is centred vertically.
            float inner = height - 2f * InsightPadY - InsightLineGap;
            float titleRow = inner * InsightTitleLine / (InsightTitleLine + textRows * InsightTextLine), textRow = inner - titleRow;
            float content2 = stripWidth - 2f * InsightPadX;
            float titleY = height * .5f - InsightPadY - titleRow * .5f, textY = -height * .5f + InsightPadY + textRow * .5f;
            Place(insightTitle.rectTransform, insightStrip, new Vector2(0f, titleY), new Vector2(Mathf.Min(titleWidth, content2 - 2f * (InsightStarSize + InsightStarGap)), titleRow));
            Place(insightText.rectTransform, insightStrip, new Vector2(0f, textY), new Vector2(content2, textRow));
            float starX = Mathf.Min(titleWidth, content2 - 2f * (InsightStarSize + InsightStarGap)) * .5f + InsightStarGap + InsightStarSize * .5f;
            insightStarLeft.rectTransform.anchoredPosition = new Vector2(-starX, titleY + 1f);
            insightStarRight.rectTransform.anchoredPosition = new Vector2(starX, titleY + 1f);
        }

        /// <summary>Strip, border and sheet sizes; a taller strip keeps its bottom edge (it grows upwards).</summary>
        private void SizeStrip(float width, float height)
        {
            insightStrip.sizeDelta = new Vector2(width, height);
            insightEdge.rectTransform.sizeDelta = new Vector2(width, height);
            insightFill.rectTransform.sizeDelta = new Vector2(width - 2f * InsightBorder, height - 2f * InsightBorder);
            insightStrip.anchoredPosition = CurrentInsightBase;
        }

        /// <summary>
        /// Entrance (about 0.2 s): fade in with a short rise; the pair's name settles with a gentle pop and the stars
        /// appear. Then the reading time (frozen while paused) and a soft fade out.
        /// </summary>
        private IEnumerator PlayInsight(float hold)
        {
            float startFeedback = feedbackGroup != null ? feedbackGroup.alpha : 1f;
            Vector2 rest = CurrentInsightBase;
            for (float elapsed = 0f; elapsed < InsightInSeconds; elapsed += insightPaused ? 0f : Time.unscaledDeltaTime)
            {
                float t = Mathf.Clamp01(elapsed / InsightInSeconds), eased = UIMotion.EaseOutCubic(t);
                insightGroup.alpha = eased;
                insightStrip.anchoredPosition = rest + Vector2.down * (1f - eased) * InsightRise;
                insightStrip.localScale = Vector3.one * Mathf.Lerp(.985f, 1f, eased);
                insightTitle.rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(.9f, 1f, UIMotion.EaseOutBack(t, 1.8f));
                float star = UIMotion.EaseOutBack(t, 2f);
                insightStarLeft.rectTransform.localScale = insightStarRight.rectTransform.localScale = Vector3.one * Mathf.Max(0f, star);
                if (feedbackGroup != null) feedbackGroup.alpha = Mathf.Lerp(startFeedback, 0f, eased);
                yield return null;
            }
            insightGroup.alpha = 1f;
            insightStrip.anchoredPosition = rest;
            insightStrip.localScale = Vector3.one;
            insightTitle.rectTransform.localScale = Vector3.one;
            insightStarLeft.rectTransform.localScale = insightStarRight.rectTransform.localScale = Vector3.one;
            if (feedbackGroup != null) feedbackGroup.alpha = 0f;
            // Reading time, frozen while the game is paused.
            for (float elapsed = 0f; elapsed < hold; elapsed += insightPaused ? 0f : Time.unscaledDeltaTime) yield return null;
            yield return FadeInsightOut(InsightOutSeconds);
        }

        private IEnumerator FadeInsightOut(float seconds)
        {
            float start = insightGroup.alpha;
            for (float elapsed = 0f; elapsed < seconds; elapsed += insightPaused ? 0f : Time.unscaledDeltaTime)
            {
                float t = elapsed / seconds;
                insightGroup.alpha = Mathf.Lerp(start, 0f, t * t);
                if (feedbackGroup != null) feedbackGroup.alpha = t;
                yield return null;
            }
            insightRoutine = null;
            ResetInsight();
        }
    }
}
