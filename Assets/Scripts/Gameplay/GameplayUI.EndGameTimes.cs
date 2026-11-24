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
    /// Times on the "Fim de partida!" screen (no pressure during the match: time is only shown here).
    ///   • Winner card: a discreet cream capsule with a gold edge, a stopwatch and "Tempo de conclusão: 12min 35s"
    ///     ("Tempo jogado: 08min 42s" for a victory by withdrawal, never a completion time).
    ///   • Rows: each finisher's own time in their status pill; "Desistiu" for who withdrew. The fastest finisher
    ///     (with two or more) gets a gold pill with a star: "Melhor tempo".
    ///   • Two tabs on the box's top edge: "Classificação final" (placements by arrival order, the main view) and
    ///     "Ranking de tempo" (finishers by time, shortest first; an exact tie keeps the arrival order; players who
    ///     did not finish come after them).
    ///   • "Novo recorde!": a gold badge with a trophy, a soft glow and a few stars on the player whose time is now
    ///     the best of their leaderboard. Nobody else gets any message about records.
    /// Every text is a TMP label; the sprites (stopwatch, medals, trophy, sparkles) carry no text.
    /// </summary>
    public sealed partial class GameplayUI
    {
        /// <summary>One participant's time for the final screen.</summary>
        public readonly struct EndTime
        {
            /// <summary>Seconds played (full precision): the completion time when <see cref="Completed"/>.</summary>
            public readonly double Seconds;
            /// <summary>Reached the arrival.</summary>
            public readonly bool Completed;
            /// <summary>The result is now the best time of its leaderboard.</summary>
            public readonly bool NewRecord;
            public EndTime(double seconds, bool completed, bool newRecord) { Seconds = seconds; Completed = completed; NewRecord = newRecord; }
        }

        private enum EndView { Final, Times }

        private static readonly Color TimeCapsuleEdge = new Color32(214, 150, 30, 255);
        private static readonly Color TimeCapsuleFill = new Color32(255, 248, 228, 255);
        private static readonly Color PillBlue = new Color32(214, 230, 252, 255);
        private static readonly Color PillGrey = new Color32(215, 223, 234, 255);
        private static readonly Color PillGold = new Color32(255, 228, 128, 255);
        private static readonly Color TimeMutedInk = new Color32(100, 116, 140, 255);
        private const float CapsuleHeight = 40f;

        private RectTransform timeCapsule, recordBadge, tabFinal, tabTime;
        private Image capsuleIcon, capsuleStar, recordGlow;
        private TMP_Text capsuleLabel, tabTimeLabel, recordLabel;
        private readonly List<Image> recordStars = new List<Image>();
        private EndView endView;
        private bool endIntroDone;
        private readonly List<PlayerData> endEntries = new List<PlayerData>();
        private int endPlacedCount;
        private EndOutcome endOutcome;
        private bool endSolo, endNobodyPlaced;
        private IReadOnlyDictionary<string, EndTime> endTimes = new Dictionary<string, EndTime>();
        private string bestTimePlayer;
        private readonly List<string> shownTimeRanking = new List<string>();
        private readonly List<string> shownStatuses = new List<string>();
        private Coroutine viewMotion;

        /// <summary>Text of the winner card's time capsule (empty when hidden).</summary>
        public string CompletionTimeText => timeCapsule != null && timeCapsule.gameObject.activeSelf ? capsuleLabel.text : string.Empty;
        /// <summary>Names in the "Ranking de tempo" order (finishers by time, then who did not finish).</summary>
        public IReadOnlyList<string> CompletionTimeRanking => shownTimeRanking;
        /// <summary>Status pill of each row in the view shown (times, "Desistiu"...), first row first.</summary>
        public IReadOnlyList<string> CompletionRowStatuses => shownStatuses;
        /// <summary>The "Ranking de tempo" tab is offered (someone finished with a tracked time, two or more players).</summary>
        public bool TimeRankingAvailable => tabTime != null && tabTime.gameObject.activeSelf;
        public bool TimeRankingShown => endView == EndView.Times;
        public bool NewRecordVisible => recordBadge != null && recordBadge.gameObject.activeSelf;
        /// <summary>Name shown on the card or row that carries "Novo recorde!" (empty when none).</summary>
        public string NewRecordOwner { get; private set; } = string.Empty;
        /// <summary>Name of the fastest finisher highlighted as "Melhor tempo" (empty with fewer than two finishers).</summary>
        public string BestTimeOwner { get; private set; } = string.Empty;

        // =====================================================================================================
        // Build
        // =====================================================================================================

        /// <summary>The time capsule on the winner card and the "Novo recorde!" badge (both hidden until used).</summary>
        private void BuildTimePieces()
        {
            timeCapsule = NewRect("TimeCapsule", cardRect, Vector2.zero, new Vector2(360f, CapsuleHeight));
            Layer("Edge", timeCapsule, CelebrationSprites.Rounded, TimeCapsuleEdge, 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(CapsuleHeight * .5f));
            Layer("Fill", timeCapsule, CelebrationSprites.Rounded, TimeCapsuleFill, 2.5f, Vector2.zero, CelebrationSprites.CornerMultiplier(CapsuleHeight * .5f - 2.5f));
            capsuleIcon = Picture("Stopwatch", timeCapsule, CelebrationSprites.Stopwatch, Vector2.zero, new Vector2(26f, 26f));
            capsuleIcon.color = EndNavy;
            capsuleLabel = Label("Text", timeCapsule, Vector2.zero, new Vector2(300f, CapsuleHeight - 6f), 22f, bodyFont, EndNavy, TextAlignmentOptions.MidlineLeft);
            capsuleLabel.richText = true;
            capsuleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            capsuleLabel.fontSizeMin = 16f;
            capsuleStar = Picture("BestStar", timeCapsule, CelebrationSprites.Sparkle, Vector2.zero, new Vector2(26f, 26f));
            timeCapsule.gameObject.SetActive(false);

            // "Novo recorde!": gold gradient pill with a darker rim, gloss, a trophy and the TMP text; a soft glow behind.
            recordBadge = NewRect("NewRecord", cardRect, Vector2.zero, new Vector2(196f, 46f));
            recordGlow = Picture("Glow", recordBadge, ProceduralSprites.Glow, Vector2.zero, new Vector2(300f, 120f));
            recordGlow.preserveAspect = false;
            recordGlow.color = new Color(1f, .86f, .35f, .5f);
            Layer("Rim", recordBadge, CelebrationSprites.Rounded, new Color32(214, 140, 18, 255), 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(23f));
            Layer("Fill", recordBadge, CelebrationSprites.RoundedGradient, new Color32(255, 222, 92, 255), 3f, Vector2.zero, CelebrationSprites.CornerMultiplier(20f));
            Image gloss = Layer("Gloss", recordBadge, CelebrationSprites.RoundedGloss, Color.white, 3f, Vector2.zero, CelebrationSprites.CornerMultiplier(20f));
            gloss.color = new Color(1f, 1f, 1f, .8f);
            Picture("Trophy", recordBadge, CelebrationSprites.Trophy, new Vector2(-72f, 2f), new Vector2(40f, 40f));
            recordLabel = Label("Text", recordBadge, new Vector2(16f, 2f), new Vector2(138f, 36f), 24f, titleFont, EndNavy, TextAlignmentOptions.Center);
            recordLabel.text = "Novo recorde!";
            recordLabel.textWrappingMode = TextWrappingModes.NoWrap;
            recordLabel.fontSizeMin = 16f;
            for (int i = 0; i < 3; i++)
                recordStars.Add(Picture("Star" + i, recordBadge, CelebrationSprites.Sparkle, Vector2.zero, Vector2.one * (i == 0 ? 24f : 16f)));
            recordStars[0].rectTransform.anchoredPosition = new Vector2(100f, 22f);
            recordStars[1].rectTransform.anchoredPosition = new Vector2(-104f, -16f);
            recordStars[2].rectTransform.anchoredPosition = new Vector2(88f, -25f);
            recordBadge.gameObject.SetActive(false);
        }

        /// <summary>One tab of the ranking box: rim, fill, gloss and TMP label; a click shows its view.</summary>
        private RectTransform BuildTab(string name, string text, EndView view, out TMP_Text label)
        {
            RectTransform tab = NewRect(name, labelRect, Vector2.zero, new Vector2(390f, 60f));
            Layer("Rim", tab, CelebrationSprites.Rounded, new Color32(226, 166, 40, 255), 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(30f));
            Image fill = Layer("Fill", tab, CelebrationSprites.RoundedGradient, new Color32(255, 232, 128, 255), 3f, Vector2.zero, CelebrationSprites.CornerMultiplier(27f));
            Layer("Gloss", tab, CelebrationSprites.RoundedGloss, Color.white, 3f, Vector2.zero, CelebrationSprites.CornerMultiplier(27f));
            label = Label("Label", tab, new Vector2(0f, 2f), new Vector2(350f, 48f), 32f, titleFont, EndNavy, TextAlignmentOptions.Center);
            label.text = text;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            Image hit = tab.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;
            Button button = tab.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            button.transition = Selectable.Transition.None;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            button.onClick.AddListener(() => SelectEndView(view));
            if (tab.GetComponent<MenuButtonFeedback>() == null) tab.gameObject.AddComponent<MenuButtonFeedback>();
            return tab;
        }

        // =====================================================================================================
        // Data
        // =====================================================================================================

        private bool TryTime(PlayerData player, out EndTime time)
        {
            time = default;
            return player != null && endTimes != null && endTimes.TryGetValue(player.Id, out time);
        }

        private bool IsWithdrawnEntry(PlayerData player)
        {
            int index = IndexOf(endEntries, player);
            return index >= endPlacedCount;
        }

        /// <summary>
        /// "Ranking de tempo": finishers by completion time, shortest first (an exact tie keeps the arrival order),
        /// then the players who did not finish (classified without arriving, then who withdrew), as on the main view.
        /// </summary>
        private List<PlayerData> TimeOrder()
        {
            var finishers = new List<PlayerData>();
            var others = new List<PlayerData>();
            foreach (PlayerData player in endEntries)
            {
                if (TryTime(player, out EndTime time) && time.Completed) finishers.Add(player);
                else others.Add(player);
            }
            finishers.Sort((a, b) =>
            {
                TryTime(a, out EndTime ta);
                TryTime(b, out EndTime tb);
                int byTime = ta.Seconds.CompareTo(tb.Seconds);
                return byTime != 0 ? byTime : IndexOf(endEntries, a).CompareTo(IndexOf(endEntries, b));
            });
            finishers.AddRange(others);
            return finishers;
        }

        private int FinisherCount()
        {
            int count = 0;
            foreach (PlayerData player in endEntries) if (TryTime(player, out EndTime time) && time.Completed) count++;
            return count;
        }

        /// <summary>Stores the result and fills the main view (called by ShowCompletion).</summary>
        private void PrepareEndViews(List<PlayerData> entries, int placedCount, EndOutcome outcome, bool solo, bool nobodyPlaced, IReadOnlyDictionary<string, EndTime> times)
        {
            endEntries.Clear();
            endEntries.AddRange(entries);
            endPlacedCount = placedCount;
            endOutcome = outcome;
            endSolo = solo;
            endNobodyPlaced = nobodyPlaced;
            endTimes = times ?? new Dictionary<string, EndTime>();
            endIntroDone = false;
            List<PlayerData> byTime = TimeOrder();
            shownTimeRanking.Clear();
            foreach (PlayerData player in byTime) shownTimeRanking.Add(player.DisplayName);
            bestTimePlayer = FinisherCount() >= 2 ? byTime[0].Id : null;
            BestTimeOwner = bestTimePlayer != null ? byTime[0].DisplayName : string.Empty;
            if (tabTime != null) tabTime.gameObject.SetActive(!solo && entries.Count > 1 && FinisherCount() > 0);
            FillEndView(EndView.Final);
        }

        /// <summary>Fills the winner card and the rows for one view; the layout follows (LayoutEnd).</summary>
        private void FillEndView(EndView view)
        {
            endView = view;
            List<PlayerData> order = view == EndView.Final ? endEntries : TimeOrder();
            PlayerData hero = order[0];
            bool timesView = view == EndView.Times;

            cardName.text = hero.DisplayName;
            cardCaption.text = timesView ? "<b>Melhor tempo</b> da partida!" : endOutcome.WinnerCaption;
            cardPortrait.sprite = catalog.GetSprite(hero.CharacterId);
            cardPortrait.enabled = cardPortrait.sprite != null;
            cardPortrait.color = endNobodyPlaced ? new Color(1f, 1f, 1f, .65f) : Color.white;
            cardAvatarRing.color = hero.Color;
            cardMedal.sprite = endNobodyPlaced ? CelebrationSprites.WithdrawnBadge : CelebrationSprites.Medal(1);
            cardMedalLabel.text = endNobodyPlaced || endSolo ? string.Empty : Ordinal(1);
            cardMedalIcon.gameObject.SetActive(endSolo && !endNobodyPlaced);
            cardAvatarGlow.gameObject.SetActive(!endNobodyPlaced);
            cardSparkle.gameObject.SetActive(!endNobodyPlaced);
            FillCapsule(hero);

            RectTransform recordTarget = null;
            string recordName = string.Empty;
            if (TryTime(hero, out EndTime heroTime) && heroTime.Completed && heroTime.NewRecord) { recordTarget = cardRect; recordName = hero.DisplayName; }

            shownStatuses.Clear();
            int finisherRank = 1;
            for (int i = 0; i < endRows.Count; i++)
            {
                EndRow row = endRows[i];
                int index = i + 1;
                bool used = index < order.Count;
                row.root.gameObject.SetActive(used);
                if (!used) continue;
                PlayerData player = order[index];
                bool withdrawn = IsWithdrawnEntry(player);
                bool hasTime = TryTime(player, out EndTime time);
                bool finished = hasTime && time.Completed;
                int placement = IndexOf(endEntries, player) + 1;
                bool placed = !withdrawn;
                row.name.text = player.DisplayName;
                row.name.color = placed ? EndNavy : new Color32(84, 100, 128, 255);
                row.portrait.sprite = catalog.GetSprite(player.CharacterId);
                row.portrait.enabled = row.portrait.sprite != null;
                row.portrait.color = placed ? Color.white : new Color(1f, 1f, 1f, .75f);
                if (timesView)
                {
                    if (finished) finisherRank++;
                    int rank = finished ? finisherRank : 0;
                    row.badge.sprite = withdrawn ? CelebrationSprites.WithdrawnBadge : CelebrationSprites.Medal(finished ? rank : 4);
                    row.badgeLabel.text = withdrawn ? string.Empty : finished ? Ordinal(rank) : "-";
                    Outline(row.badgeLabel, new Color32(40, 52, 76, 255), .26f);
                }
                else
                {
                    row.badge.sprite = placed ? CelebrationSprites.Medal(placement) : CelebrationSprites.WithdrawnBadge;
                    row.badgeLabel.text = placed ? Ordinal(placement) : string.Empty;
                    Outline(row.badgeLabel, placement == 1 ? new Color32(150, 88, 6, 255) : new Color32(40, 52, 76, 255), .26f);
                }
                FillStatus(row, player, withdrawn, hasTime, time, placement);
                shownStatuses.Add(row.status.text);
                if (recordTarget == null && finished && time.NewRecord) { recordTarget = row.root; recordName = player.DisplayName; }
            }
            ShowRecordBadge(recordTarget, recordName);
        }

        /// <summary>
        /// The status pill of a row: "Desistiu" (grey) for who withdrew; the completion time with a stopwatch (blue,
        /// gold with a star for the best time); "Jogou ..." for a player classified without arriving; without tracked
        /// times (older saves), the placement as before.
        /// </summary>
        private void FillStatus(EndRow row, PlayerData player, bool withdrawn, bool hasTime, EndTime time, int placement)
        {
            bool best = hasTime && time.Completed && player.Id == bestTimePlayer;
            Color pill = PillBlue, ink = EndNavy;
            Sprite icon = null;
            if (withdrawn) { row.status.text = "Desistiu"; pill = PillGrey; ink = TimeMutedInk; }
            else if (hasTime && time.Completed)
            {
                row.status.text = PlayerTimeTracker.Format(time.Seconds);
                icon = best ? CelebrationSprites.Sparkle : CelebrationSprites.Stopwatch;
                if (best) pill = PillGold;
            }
            else if (hasTime) { row.status.text = "Jogou " + PlayerTimeTracker.Format(time.Seconds); pill = PillGrey; ink = TimeMutedInk; icon = CelebrationSprites.Stopwatch; }
            else row.status.text = PlacementText(placement);
            row.status.color = ink;
            row.statusPill.color = pill;
            row.statusIcon.gameObject.SetActive(icon != null);
            row.statusIcon.sprite = icon;
            row.statusIcon.color = icon == CelebrationSprites.Sparkle ? Color.white : ink;
        }

        /// <summary>"Tempo de conclusão: 12min 35s" (arrived) or "Tempo jogado: 08min 42s" (did not arrive).</summary>
        private void FillCapsule(PlayerData hero)
        {
            bool show = TryTime(hero, out EndTime time);
            timeCapsule.gameObject.SetActive(show);
            if (!show) return;
            capsuleLabel.text = (time.Completed ? "Tempo de conclusão: " : "Tempo jogado: ") + "<b>" + PlayerTimeTracker.Format(time.Seconds) + "</b>";
            capsuleStar.gameObject.SetActive(time.Completed && hero.Id == bestTimePlayer);
        }

        private void ShowRecordBadge(RectTransform target, string owner)
        {
            NewRecordOwner = target != null ? owner : string.Empty;
            recordBadge.gameObject.SetActive(target != null);
            if (target == null) return;
            recordBadge.SetParent(target, false);
            recordBadge.SetAsLastSibling();
            recordBadge.pivot = new Vector2(.5f, .5f);
            LayoutRecordBadge();
        }

        /// <summary>
        /// Winner card: a sticker on the card's right edge, over the laurel (clear of the name, the caption, the time
        /// capsule and the tabs above). A row: smaller, on the row's top edge above its time pill.
        /// </summary>
        private void LayoutRecordBadge()
        {
            if (recordBadge == null || !recordBadge.gameObject.activeSelf) return;
            var target = (RectTransform)recordBadge.parent;
            if (target == cardRect)
            {
                recordBadge.anchorMin = recordBadge.anchorMax = new Vector2(1f, .5f);
                recordBadge.localScale = Vector3.one * (cardRect.sizeDelta.y < 160f ? .9f : 1f);
                recordBadge.anchoredPosition = new Vector2(-38f, 4f);
                recordBadge.localEulerAngles = new Vector3(0f, 0f, 6f);
                return;
            }
            bool narrow = target.sizeDelta.x < 600f;
            float pillWidth = narrow ? 138f : 200f, pillMargin = narrow ? 14f : 24f;
            recordBadge.anchorMin = recordBadge.anchorMax = new Vector2(1f, 1f);
            recordBadge.localScale = Vector3.one * (narrow ? .6f : .68f);
            recordBadge.anchoredPosition = new Vector2(-(pillMargin + pillWidth * .5f), narrow ? -4f : -2f);
            recordBadge.localEulerAngles = Vector3.zero;
        }

        // =====================================================================================================
        // Layout and motion
        // =====================================================================================================

        /// <summary>Tabs: one centred pill without times, two side by side (the selected one gold) with times.</summary>
        private void LayoutTabs()
        {
            bool two = tabTime != null && tabTime.gameObject.activeSelf;
            float width = two ? 340f : 390f;
            tabFinal.sizeDelta = new Vector2(width, 60f);
            tabFinal.anchoredPosition = new Vector2(two ? -(width * .5f + 8f) : 0f, 0f);
            if (two)
            {
                tabTime.sizeDelta = new Vector2(width, 60f);
                tabTime.anchoredPosition = new Vector2(width * .5f + 8f, 0f);
            }
            float tabsHalf = two ? width + 8f : width * .5f;
            float lineWidth = Mathf.Max(20f, BoxWidth * .5f - tabsHalf - 24f);
            SetChild(labelRect, "LineLeft", new Vector2(-(tabsHalf + 12f + lineWidth * .5f), 0f), new Vector2(lineWidth, 4f));
            SetChild(labelRect, "LineRight", new Vector2(tabsHalf + 12f + lineWidth * .5f, 0f), new Vector2(lineWidth, 4f));
            StyleTab(tabFinal, sectionLabel, endView == EndView.Final, two);
            if (two) StyleTab(tabTime, tabTimeLabel, endView == EndView.Times, true);
        }

        private static void StyleTab(RectTransform tab, TMP_Text label, bool selected, bool two)
        {
            tab.Find("Rim").GetComponent<Image>().color = selected ? new Color32(226, 166, 40, 255) : new Color32(236, 204, 128, 255);
            Image fill = tab.Find("Fill").GetComponent<Image>();
            fill.sprite = selected ? CelebrationSprites.RoundedGradient : CelebrationSprites.Rounded;
            fill.color = selected ? new Color32(255, 232, 128, 255) : new Color32(255, 249, 232, 255);
            tab.Find("Gloss").GetComponent<Image>().color = new Color(1f, 1f, 1f, selected ? 1f : .5f);
            label.color = selected ? EndNavy : new Color32(96, 112, 140, 255);
            label.fontSize = label.fontSizeMax = two ? 28f : 32f;
            label.rectTransform.sizeDelta = new Vector2(tab.sizeDelta.x - 40f, 48f);
            tab.localScale = Vector3.one;
        }

        /// <summary>Name, caption and time capsule on the winner card (scaled with the card's height).</summary>
        private void LayoutCardTexts(float textX, float scale)
        {
            bool capsule = timeCapsule.gameObject.activeSelf;
            // The "Novo recorde!" sticker takes the right end of the card: the name and caption keep their left edge
            // and end before it.
            bool sticker = recordBadge.gameObject.activeSelf && recordBadge.parent == cardRect;
            float textWidth0 = sticker ? 330f : 470f, textCenter = textX - (470f - textWidth0) * .5f;
            cardName.rectTransform.sizeDelta = new Vector2(textWidth0, cardName.rectTransform.sizeDelta.y);
            cardCaption.rectTransform.sizeDelta = new Vector2(textWidth0, cardCaption.rectTransform.sizeDelta.y);
            cardName.rectTransform.anchoredPosition = new Vector2(textCenter, (capsule ? 40f : 22f) * scale);
            cardCaption.rectTransform.anchoredPosition = new Vector2(textCenter, (capsule ? -4f : -34f) * scale);
            if (!capsule) return;
            float height = CapsuleHeight * Mathf.Max(.85f, scale);
            capsuleLabel.fontSize = capsuleLabel.fontSizeMax = 22f * Mathf.Max(.88f, scale);
            capsuleLabel.ForceMeshUpdate();
            float textWidth = Mathf.Min(capsuleLabel.GetPreferredValues(capsuleLabel.text).x, 330f);
            bool star = capsuleStar.gameObject.activeSelf;
            float icon = height - 14f, width = 14f + icon + 8f + textWidth + (star ? 8f + icon : 0f) + 16f;
            timeCapsule.sizeDelta = new Vector2(width, height);
            float left = textX - 235f;
            timeCapsule.anchoredPosition = new Vector2(left + width * .5f, -48f * scale);
            capsuleIcon.rectTransform.sizeDelta = Vector2.one * icon;
            capsuleIcon.rectTransform.anchoredPosition = new Vector2(-width * .5f + 14f + icon * .5f, 0f);
            capsuleLabel.rectTransform.sizeDelta = new Vector2(textWidth + 4f, height - 6f);
            capsuleLabel.rectTransform.anchoredPosition = new Vector2(-width * .5f + 14f + icon + 8f + textWidth * .5f, 1f);
            capsuleStar.rectTransform.sizeDelta = Vector2.one * icon;
            capsuleStar.rectTransform.anchoredPosition = new Vector2(width * .5f - 16f - icon * .5f, 0f);
            foreach (string layer in new[] { "Edge", "Fill" })
                timeCapsule.Find(layer).GetComponent<Image>().pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(height * .5f - (layer == "Fill" ? 2.5f : 0f));
        }

        /// <summary>The status pill with an optional icon on its left (the text centred in the space that is left).</summary>
        private static void LayoutStatus(EndRow row, float pillWidth, float pillHeight, bool narrow)
        {
            bool icon = row.statusIcon.gameObject.activeSelf;
            float size = pillHeight - (narrow ? 14f : 16f);
            row.statusIcon.rectTransform.sizeDelta = Vector2.one * size;
            row.statusIcon.rectTransform.anchoredPosition = new Vector2(-pillWidth * .5f + 10f + size * .5f, 0f);
            float textLeft = icon ? -pillWidth * .5f + 10f + size + 4f : -pillWidth * .5f + 6f, textRight = pillWidth * .5f - 8f;
            row.status.rectTransform.anchoredPosition = new Vector2((textLeft + textRight) * .5f, 1f);
            row.status.rectTransform.sizeDelta = new Vector2(textRight - textLeft, pillHeight - 8f);
            row.status.fontSizeMin = narrow ? 12f : 15f;
        }

        /// <summary>A tab was clicked: the box shows that view (only after the opening ceremony).</summary>
        private void SelectEndView(EndView view)
        {
            if (!endIntroDone || view == endView || !CompletionVisible) return;
            if (view == EndView.Times && !TimeRankingAvailable) return;
            FillEndView(view);
            LayoutEnd(endEntries.Count, endSolo);
            if (viewMotion != null) StopCoroutine(viewMotion);
            if (isActiveAndEnabled) viewMotion = StartCoroutine(AnimateViewChange());
        }

        /// <summary>Test and keyboard entry point: shows the time ranking (true) or the final classification (false).</summary>
        public bool ShowTimeRanking(bool times)
        {
            if (!CompletionVisible || (times && !TimeRankingAvailable)) return false;
            endIntroDone = true;
            SelectEndView(times ? EndView.Times : EndView.Final);
            return endView == (times ? EndView.Times : EndView.Final);
        }

        /// <summary>The new view fades in (card first, then the rows), in unscaled time.</summary>
        private IEnumerator AnimateViewChange()
        {
            var rows = new List<EndRow>();
            foreach (EndRow row in endRows) if (row.root.gameObject.activeSelf) rows.Add(row);
            yield return UIMotion.Tween(.22f, t =>
            {
                float e = UIMotion.EaseOutCubic(t);
                cardGroup.alpha = Mathf.Lerp(.35f, 1f, e);
                cardRect.localScale = Vector3.one * Mathf.LerpUnclamped(.97f, 1f, UIMotion.EaseOutBack(t, 1.3f));
                for (int i = 0; i < rows.Count; i++)
                {
                    float k = Mathf.Clamp01(e * 1.4f - i * .08f);
                    rows[i].group.alpha = Mathf.Lerp(.2f, 1f, k);
                    rows[i].root.anchoredPosition = rows[i].rest + Vector2.left * (1f - k) * 14f;
                }
            });
            cardGroup.alpha = 1f;
            cardRect.localScale = Vector3.one;
            foreach (EndRow row in rows) { row.group.alpha = 1f; row.root.anchoredPosition = row.rest; }
            if (NewRecordVisible) StartCoroutine(UIMotion.Pop(recordBadge, .18f, .3f));
            viewMotion = null;
        }

        /// <summary>The "Novo recorde!" badge pops in with stars once its card or row is shown.</summary>
        private IEnumerator RevealRecord()
        {
            if (!NewRecordVisible) yield break;
            LayoutRecordBadge();
            Vector3 rest = recordBadge.localScale;
            recordBadge.localScale = Vector3.zero;
            yield return UIMotion.Tween(.35f, t => recordBadge.localScale = rest * Mathf.LerpUnclamped(0f, 1f, UIMotion.EaseOutBack(t, 1.8f)));
            recordBadge.localScale = rest;
            Sprite star = theme != null ? theme.starYellow : null;
            UIEffects.Sparkles(endPanel, endPanel.InverseTransformPoint(recordBadge.position), star, 6, 20f, 110f);
        }

        /// <summary>Gentle loop of the badge: a slow glow pulse and twinkling stars (called by the end loop).</summary>
        private void PulseRecord(float time)
        {
            if (!NewRecordVisible) return;
            recordGlow.color = new Color(1f, .86f, .35f, .32f + .2f * Mathf.Sin(time * 2.2f));
            for (int i = 0; i < recordStars.Count; i++)
                recordStars[i].rectTransform.localScale = Vector3.one * (1f + .18f * Mathf.Sin(time * 3.1f + i * 2.1f));
        }
    }
}
