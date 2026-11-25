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
    ///   • Winner card: name, caption, then a cream capsule with a thin golden rim, the navy-outlined stopwatch and
    ///     "Tempo de conclusão:" followed by the larger, heavier value ("Tempo jogado:" for a victory by withdrawal,
    ///     never a completion time), then "Novo recorde!" on its own line. The card grows to fit them (see
    ///     CardHeightFor); every piece is measured, so no text is cut or ends in an ellipsis.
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

        // Time capsule: the "Recordes" button's finish (cream body, thin golden rim, soft gloss), navy lettering.
        private static readonly Color TimeCapsuleEdge = new Color32(229, 155, 0, 255);
        private static readonly Color TimeCapsuleFill = new Color32(255, 250, 234, 255);
        private static readonly Color TimeInk = new Color32(16, 43, 96, 255);
        private static readonly Color PillBlue = new Color32(214, 230, 252, 255);
        private static readonly Color PillGrey = new Color32(215, 223, 234, 255);
        private static readonly Color PillGold = new Color32(255, 228, 128, 255);
        private static readonly Color TimeMutedInk = new Color32(100, 116, 140, 255);

        private RectTransform timeCapsule, recordBadge, tabFinal, tabTime;
        private Image capsuleIcon, capsuleStar, recordTrophy;
        private TMP_Text capsuleTitle, capsuleValue, tabTimeLabel, recordLabel;
        private CanvasGroup recordGroup;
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
        public string CompletionTimeText => timeCapsule != null && timeCapsule.gameObject.activeSelf ? capsuleTitle.text + " " + capsuleValue.text : string.Empty;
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

        /// <summary>
        /// The time capsule on the winner card and the "Novo recorde!" badge, both hidden until used. Every text is a
        /// TMP label on a clean material of its own (regular weight, no blur, no shadow, no ellipsis: the layout
        /// measures each text and sizes the piece to it).
        /// </summary>
        private void BuildTimePieces()
        {
            // [stopwatch] Tempo de conclusão: 08min 42s — title and value are separate labels (the value is larger and heavier).
            timeCapsule = NewRect("TimeCapsule", cardRect, Vector2.zero, new Vector2(400f, 50f));
            Layer("Shadow", timeCapsule, CelebrationSprites.SoftShadow, new Color(.62f, .4f, .05f, .16f), -8f, new Vector2(0f, -3f), 1f);
            Layer("Edge", timeCapsule, CelebrationSprites.Rounded, TimeCapsuleEdge, 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(25f));
            Layer("Fill", timeCapsule, CelebrationSprites.Rounded, TimeCapsuleFill, 2.5f, Vector2.zero, CelebrationSprites.CornerMultiplier(22.5f));
            Image gloss = Layer("Gloss", timeCapsule, CelebrationSprites.RoundedGloss, Color.white, 2.5f, Vector2.zero, CelebrationSprites.CornerMultiplier(22.5f));
            gloss.color = new Color(1f, 1f, 1f, .5f);
            capsuleIcon = Picture("Stopwatch", timeCapsule, CelebrationSprites.StopwatchNavy, Vector2.zero, new Vector2(38f, 38f));
            capsuleTitle = TimeLabel("Title", timeCapsule, 22f, 0f);
            capsuleValue = TimeLabel("Value", timeCapsule, 30f, .15f);
            capsuleStar = Picture("BestStar", timeCapsule, CelebrationSprites.Sparkle, Vector2.zero, new Vector2(26f, 26f));
            timeCapsule.gameObject.SetActive(false);

            // "Novo recorde!": a gold pill (rim, gradient, gloss), a small trophy and the TMP text, upright.
            recordBadge = NewRect("NewRecord", cardRect, Vector2.zero, new Vector2(220f, 38f));
            recordGroup = recordBadge.gameObject.AddComponent<CanvasGroup>();
            recordGroup.blocksRaycasts = false;
            Layer("Rim", recordBadge, CelebrationSprites.Rounded, new Color32(214, 140, 18, 255), 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(19f));
            Layer("Fill", recordBadge, CelebrationSprites.RoundedGradient, new Color32(255, 222, 92, 255), 2.5f, Vector2.zero, CelebrationSprites.CornerMultiplier(16.5f));
            Image recordGloss = Layer("Gloss", recordBadge, CelebrationSprites.RoundedGloss, Color.white, 2.5f, Vector2.zero, CelebrationSprites.CornerMultiplier(16.5f));
            recordGloss.color = new Color(1f, 1f, 1f, .7f);
            recordTrophy = Picture("Trophy", recordBadge, CelebrationSprites.Trophy, Vector2.zero, new Vector2(30f, 30f));
            recordLabel = TimeLabel("Text", recordBadge, 22f, .12f);
            recordLabel.text = "Novo recorde!";
            recordBadge.gameObject.SetActive(false);
        }

        /// <summary>
        /// Width the label really draws for its current text and font size. The end panel is laid out while it is
        /// still hidden, where TMP's preferred values can come back as (almost) zero: the capsule then collapsed to a
        /// stub and the time was drawn over it. So: the generated mesh first (works on inactive objects), then the
        /// preferred width, then a generous estimate from the character count; a result far below that estimate is
        /// never trusted.
        /// </summary>
        private static float TextWidth(TMP_Text label)
        {
            string text = label.text;
            if (string.IsNullOrEmpty(text)) return 0f;
            float estimate = text.Length * label.fontSize * .56f;
            bool Plausible(float w) => !float.IsNaN(w) && !float.IsInfinity(w) && w > estimate * .5f && w < estimate * 2f;
            label.ForceMeshUpdate(true, true);
            float width = label.textInfo != null && label.textInfo.characterCount > 0 ? label.textBounds.size.x : 0f;
            if (!Plausible(width)) width = label.GetPreferredValues(text, 4000f, 400f).x;
            if (!Plausible(width)) width = estimate;
            return width;
        }

        /// <summary>A navy TMP label on a clean material (Memora Rounded, optional face dilate for weight).</summary>
        private TMP_Text TimeLabel(string name, RectTransform parent, float size, float dilate)
        {
            TMP_Text label = Label(name, parent, Vector2.zero, new Vector2(200f, 40f), size, bodyFont, TimeInk, TextAlignmentOptions.MidlineLeft);
            CleanTextMaterial.Apply(label, bodyFont, size, TimeInk, TimeInk, 0f, Color.clear, 0f, dilate);
            label.overflowMode = TextOverflowModes.Overflow;
            label.richText = false;
            return label;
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
            capsuleTitle.text = time.Completed ? "Tempo de conclusão:" : "Tempo jogado:";
            capsuleValue.text = PlayerTimeTracker.Format(time.Seconds);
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
            recordBadge.localEulerAngles = Vector3.zero;
            LayoutRecordBadge();
        }

        /// <summary>
        /// Winner card: the badge is placed by <see cref="LayoutCardTexts"/> (its own line under the time, inside the
        /// card). A row: smaller, on the row's top edge above its time pill, inside the box.
        /// </summary>
        private void LayoutRecordBadge()
        {
            if (recordBadge == null || !recordBadge.gameObject.activeSelf) return;
            var target = (RectTransform)recordBadge.parent;
            if (target == cardRect) return;
            SizeRecordBadge(false);
            bool narrow = target.sizeDelta.x < 600f;
            float pillWidth = narrow ? 138f : 200f, pillMargin = narrow ? 14f : 24f;
            recordBadge.anchorMin = recordBadge.anchorMax = new Vector2(1f, 1f);
            recordBadge.localScale = Vector3.one * (narrow ? .66f : .74f);
            recordBadge.anchoredPosition = new Vector2(-(pillMargin + pillWidth * .5f), narrow ? -2f : 0f);
        }

        /// <summary>Badge size from its text: [12 | trophy | 8 | Novo recorde! | 16].</summary>
        private float SizeRecordBadge(bool compact)
        {
            float height = compact ? 34f : 38f, trophy = height - 8f;
            recordLabel.fontSize = recordLabel.fontSizeMax = compact ? 20f : 22f;
            float text = TextWidth(recordLabel);
            float width = 12f + trophy + 8f + text + 16f;
            recordBadge.sizeDelta = new Vector2(width, height);
            recordTrophy.rectTransform.sizeDelta = Vector2.one * trophy;
            recordTrophy.rectTransform.anchoredPosition = new Vector2(-width * .5f + 12f + trophy * .5f, 1f);
            recordLabel.rectTransform.sizeDelta = new Vector2(text + 6f, height);
            recordLabel.rectTransform.anchoredPosition = new Vector2(-width * .5f + 12f + trophy + 8f + text * .5f + 3f, 1f);
            foreach (string layer in new[] { "Rim", "Fill", "Gloss" })
                recordBadge.Find(layer).GetComponent<Image>().pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(height * .5f - (layer == "Rim" ? 0f : 2.5f));
            return width;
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


        private readonly struct CardMetrics
        {
            public readonly float NameHeight, NameSize, CaptionHeight, CaptionSize, TimeHeight, TitleSize, ValueSize, Icon, RecordHeight, Gap, Padding, Base;
            public CardMetrics(bool compact)
            {
                NameHeight = compact ? 50f : 58f; NameSize = compact ? 46f : 52f;
                CaptionHeight = compact ? 30f : 34f; CaptionSize = compact ? 24f : 28f;
                TimeHeight = compact ? 44f : 50f; TitleSize = compact ? 19f : 21f; ValueSize = compact ? 26f : 30f; Icon = compact ? 33f : 38f;
                RecordHeight = compact ? 34f : 38f; Gap = compact ? 6f : 9f; Padding = compact ? 12f : 16f; Base = compact ? 140f : 170f;
            }
        }

        /// <summary>Last arguments of <see cref="LayoutCardTexts"/>, to measure again once the panel is shown.</summary>
        private (float x, float width, float height, bool compact)? cardTexts;

        /// <summary>
        /// Lays the card's texts out again now that the panel is active (its first layout ran while it was hidden,
        /// when the texts could not all be measured).
        /// </summary>
        private void RefreshCardTexts()
        {
            if (cardTexts is { } c) LayoutCardTexts(c.x, c.width, c.height, c.compact);
        }

        private bool RecordOnCard => recordBadge != null && recordBadge.gameObject.activeSelf && recordBadge.parent == cardRect;

        /// <summary>
        /// Height of the winner card for what it shows: never less than before (170, compact 140); with the time and
        /// "Novo recorde!" lines it grows just enough for the stack name / caption / time / record plus padding.
        /// </summary>
        private float CardHeightFor(bool compact)
        {
            var m = new CardMetrics(compact);
            float content = m.NameHeight + m.CaptionHeight;
            if (timeCapsule != null && timeCapsule.gameObject.activeSelf) content += m.Gap + m.TimeHeight;
            if (RecordOnCard) content += m.Gap + m.RecordHeight;
            return Mathf.Max(m.Base, content + m.Padding * 2f);
        }

        /// <summary>
        /// The winner card's text column, top to bottom and left-aligned: name, placement/completion caption, the time
        /// capsule ([stopwatch] Tempo de conclusão: 08min 42s) and "Novo recorde!" on its own line. Every element is
        /// measured: the capsule and the badge take the width their texts need (no ellipsis, no cut); only a value
        /// that could not fit the column (e.g. "1h 05min 12s" at the compact size) scales its fonts down together.
        /// </summary>
        private void LayoutCardTexts(float textX, float columnWidth, float cardHeight, bool compact)
        {
            cardTexts = (textX, columnWidth, cardHeight, compact);
            var m = new CardMetrics(compact);
            bool capsule = timeCapsule.gameObject.activeSelf, record = RecordOnCard;
            float left = textX - columnWidth * .5f + 2f;
            float content = m.NameHeight + m.CaptionHeight + (capsule ? m.Gap + m.TimeHeight : 0f) + (record ? m.Gap + m.RecordHeight : 0f);
            float y = content * .5f;

            cardName.fontSize = cardName.fontSizeMax = m.NameSize;
            cardName.fontSizeMin = 24f;
            cardName.rectTransform.sizeDelta = new Vector2(columnWidth, m.NameHeight + 6f);
            cardName.rectTransform.anchoredPosition = new Vector2(textX, y - m.NameHeight * .5f);
            y -= m.NameHeight;
            cardCaption.fontSize = cardCaption.fontSizeMax = m.CaptionSize;
            cardCaption.fontSizeMin = 18f;
            cardCaption.rectTransform.sizeDelta = new Vector2(columnWidth, m.CaptionHeight);
            cardCaption.rectTransform.anchoredPosition = new Vector2(textX, y - m.CaptionHeight * .5f);
            y -= m.CaptionHeight;

            if (capsule)
            {
                y -= m.Gap;
                float height = m.TimeHeight, fit = 1f;
                float width = 0f, title = 0f, value = 0f, icon = m.Icon;
                bool star = capsuleStar.gameObject.activeSelf;
                for (int pass = 0; pass < 2; pass++)
                {
                    capsuleTitle.fontSize = capsuleTitle.fontSizeMax = m.TitleSize * fit;
                    capsuleValue.fontSize = capsuleValue.fontSizeMax = m.ValueSize * fit;
                    title = TextWidth(capsuleTitle);
                    value = TextWidth(capsuleValue);
                    width = 14f + icon + 10f + title + 8f + value + (star ? 8f + icon * .7f : 0f) + 20f;
                    if (width <= columnWidth) break;
                    fit *= (columnWidth - (14f + icon + 10f + 8f + 20f)) / (width - (14f + icon + 10f + 8f + 20f));
                }
                timeCapsule.sizeDelta = new Vector2(width, height);
                timeCapsule.anchoredPosition = new Vector2(left + width * .5f, y - height * .5f);
                float x = -width * .5f + 14f;
                capsuleIcon.rectTransform.sizeDelta = Vector2.one * icon;
                capsuleIcon.rectTransform.anchoredPosition = new Vector2(x + icon * .5f, 0f);
                x += icon + 10f;
                capsuleTitle.rectTransform.sizeDelta = new Vector2(title + 4f, height);
                capsuleTitle.rectTransform.anchoredPosition = new Vector2(x + title * .5f + 2f, 0f);
                x += title + 8f;
                capsuleValue.rectTransform.sizeDelta = new Vector2(value + 4f, height);
                capsuleValue.rectTransform.anchoredPosition = new Vector2(x + value * .5f + 2f, 1f);
                x += value + 8f;
                capsuleStar.rectTransform.sizeDelta = Vector2.one * icon * .7f;
                capsuleStar.rectTransform.anchoredPosition = new Vector2(x + icon * .35f, 0f);
                foreach (string layer in new[] { "Edge", "Fill", "Gloss" })
                    timeCapsule.Find(layer).GetComponent<Image>().pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(height * .5f - (layer == "Edge" ? 0f : 2.5f));
                y -= height;
            }

            if (record)
            {
                y -= m.Gap;
                float width = SizeRecordBadge(compact);
                recordBadge.anchorMin = recordBadge.anchorMax = new Vector2(.5f, .5f);
                recordBadge.localScale = Vector3.one;
                recordBadge.anchoredPosition = new Vector2(left + width * .5f, y - m.RecordHeight * .5f);
            }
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

        /// <summary>
        /// "Novo recorde!" enters once its card or row is shown: a short fade and a gentle scale-up (no strong bounce),
        /// then a few stars around it. It stays still afterwards (no loop).
        /// </summary>
        private IEnumerator RevealRecord()
        {
            if (!NewRecordVisible) yield break;
            LayoutRecordBadge();
            Memora.Audio.MemoraAudio.Play(Memora.Audio.Sfx.NewRecord);
            Vector3 rest = recordBadge.localScale;
            recordGroup.alpha = 0f;
            yield return UIMotion.Tween(.32f, t =>
            {
                recordGroup.alpha = UIMotion.EaseOutCubic(t);
                recordBadge.localScale = rest * Mathf.LerpUnclamped(.8f, 1f, UIMotion.EaseOutBack(t, 1.2f));
            });
            recordGroup.alpha = 1f;
            recordBadge.localScale = rest;
            Sprite star = theme != null ? theme.starYellow : null;
            UIEffects.Sparkles(endPanel, endPanel.InverseTransformPoint(recordBadge.position), star, 4, 16f, 80f);
        }

        /// <summary>Kept for the end loop: the badge no longer pulses (it stays still after its entrance).</summary>
        private void PulseRecord(float time) { }
    }
}
