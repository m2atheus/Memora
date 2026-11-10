using System;
using System.Collections;
using System.Collections.Generic;
using Memora.Core;
using Memora.Models;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>
    /// Gameplay HUD and modals. This file holds the behaviour (what is shown and when);
    /// GameplayUI.Skin.cs restyles the existing scene hierarchy once at startup using <see cref="GameplayTheme"/>.
    /// </summary>
    public sealed partial class GameplayUI : MonoBehaviour
    {
        public enum FeedbackMood { Neutral, Success, Retry }

        [SerializeField] private CharacterCatalog catalog;
        [SerializeField] private GameplayTheme theme;
        [SerializeField] private TMP_Text activePlayerLabel, houseLabel, progressLabel, boardHint;
        [SerializeField] private Image activePortrait, progressFill;
        [SerializeField] private GameObject challengeOverlay, pauseOverlay, completionOverlay;
        [SerializeField] private TMP_Text challengeTitle, challengeInstructions, challengeFeedback, pauseFeedback;
        [SerializeField] private Button pauseButton, challengePauseButton, resumeButton, saveExitButton, finishExitButton;
        [SerializeField] private Image[] completionPortraits;
        [SerializeField] private TMP_Text[] completionNames;
        [Header("Turnos (opcional: criados em runtime se vazios)")]
        [SerializeField] private TMP_Text activeHeading, completionTitle, completionMessage;
        [SerializeField] private CanvasGroup turnBanner;
        [SerializeField] private Image turnBannerPortrait;
        [SerializeField] private TMP_Text turnBannerTitle, turnBannerMessage;
        private bool solo;
        private string activeId;
        private int shownHouse;
        private int shownArrived = -1;
        private string houseText = string.Empty;
        private string pauseStatus = string.Empty;
        private FeedbackMood pendingMood;
        private Coroutine bannerFade, hintFade, progressTween;
        public event Action PauseRequested, ResumeRequested, ReturnRequested;
        public GameplayTheme Theme => theme;
        public bool ChallengeVisible => challengeModal != null ? challengeModal.IsShown : challengeOverlay.activeSelf;
        public bool PauseVisible => pauseModal != null ? pauseModal.IsShown : pauseOverlay.activeSelf;
        public bool CompletionVisible => completionModal != null ? completionModal.IsShown : completionOverlay.activeSelf;
        public bool TurnBannerVisible => turnBanner != null && turnBanner.gameObject.activeSelf;
        public string TurnBannerText => TurnBannerVisible ? turnBannerTitle.text + " " + turnBannerMessage.text : string.Empty;
        public string HouseText => houseText;
        public string ActivePlayerText => activePlayerLabel.text;
        public string RoundStatusText => statusLabel != null ? statusLabel.text : string.Empty;
        public string ChallengeFeedbackText => challengeFeedback != null ? challengeFeedback.text : string.Empty;

        private void Awake()
        {
            pauseButton.onClick.AddListener(() => PauseRequested?.Invoke());
            challengePauseButton.onClick.AddListener(() => PauseRequested?.Invoke());
            resumeButton.onClick.AddListener(() => ResumeRequested?.Invoke());
            saveExitButton.onClick.AddListener(() => ReturnRequested?.Invoke());
            finishExitButton.onClick.AddListener(() => ReturnRequested?.Invoke());
            if (activeHeading == null) activeHeading = FindLabel(activePlayerLabel.transform.parent, "ActiveHeading");
            if (completionTitle == null) completionTitle = FindLabel(completionOverlay.transform, "CompletionTitle");
            if (completionMessage == null) completionMessage = FindLabel(completionOverlay.transform, "CompletionMessage");
            ApplySkin();
            if (turnBanner == null) CreateTurnBanner();
            else bannerBasePosition = ((RectTransform)turnBanner.transform).anchoredPosition;
            turnBanner.alpha = 0f;
            turnBanner.gameObject.SetActive(false);
        }

        /// <summary>
        /// HUD for the active player: who plays (strongest), their own house and progress to the arrival, and,
        /// with less weight, how many teammates arrived (solo: how many houses are left).
        /// </summary>
        public void Refresh(GameManager game)
        {
            TurnController turns = game.Turns;
            PlayerData active = turns.ActivePlayer;
            solo = turns.IsSolo;
            if (activeHeading != null) activeHeading.text = "Sua vez";
            activePlayerLabel.text = active.DisplayName;
            activePortrait.sprite = catalog.GetSprite(active.CharacterId);
            int house = turns.ActiveHouse;
            houseText = $"Casa atual: {house} de {BoardJourney.HouseCount}";
            int remaining = BoardJourney.HouseCount - house;
            string remainingText = remaining == 0 ? "Chegada!" : remaining == 1 ? "Falta 1 casa" : $"Faltam {remaining} casas";
            int arrived = game.Journey.FinishedCount;
            // "Casa 3 / 15": the house number is the readable part, the total is quieter.
            houseLabel.text = hudInfo != null
                ? $"Casa {house} <color=#{ColorUtility.ToHtmlStringRGB(MutedInk)}>/ {BoardJourney.HouseCount}</color>"
                : houseText;
            progressLabel.text = solo ? remainingText : $"Equipe: {arrived}/{game.Journey.PlayerCount} chegaram";
            // The name is the key information: bold, in the character's colour darkened for contrast on the light chip.
            string name = $"<b><color=#{ColorUtility.ToHtmlStringRGB(ReadableTone(active.Color))}>{active.DisplayName}</color></b>";
            pauseStatus = solo ? $"{name} • Casa {house} de {BoardJourney.HouseCount}"
                : $"Vez de {name} • Casa {house} de {BoardJourney.HouseCount}";
            RefreshTeam(game);
            // Individual progress: from house 1 (empty) to the arrival star (full).
            SetProgress((house - 1) / (float)(BoardJourney.HouseCount - 1));
            if (playerAccent != null) playerAccent.color = active.Color;
            if (playerSegment != null) playerSegment.color = Color.Lerp(active.Color, Color.white, .8f);
            if (turnPill != null) turnPill.color = ReadableTone(active.Color);
            // Short highlights when the turn changes, the house changes or someone arrives.
            if (activeId != null && activeId != active.Id && playerChip != null) StartCoroutine(UIMotion.Pop(playerChip, .06f, .4f));
            if (shownHouse != 0 && shownHouse != house && houseBadge != null) StartCoroutine(UIMotion.Pop(houseBadge, .14f, .36f));
            if (shownArrived >= 0 && arrived > shownArrived && teamChip != null) StartCoroutine(UIMotion.Pop(teamChip, .06f, .4f));
            activeId = active.Id;
            shownHouse = house;
            shownArrived = arrived;
        }

        /// <summary>Short description of the round, shown under the active player's name.</summary>
        public void SetRoundStatus(string text)
        {
            if (statusLabel != null) statusLabel.text = text;
        }

        /// <summary>Challenge of the active player only, sized by that player's own house.</summary>
        public void ShowChallenge(GameManager game)
        {
            TurnController turns = game.Turns;
            solo = turns.IsSolo;
            PlayerData active = turns.ActivePlayer;
            // The challenge's own house and pairs (a resumed challenge keeps them even if a card moved the piece).
            challengeTitle.text = "Desafio da casa " + turns.ChallengeHouse;
            // Short instruction; the name appears once (the HUD steps back while the challenge is open).
            string pairs = turns.ChallengePairCount == 1 ? "o par" : $"os {turns.ChallengePairCount} pares";
            challengeInstructions.text = solo
                ? $"Encontre {pairs} para avançar!"
                : $"{active.DisplayName}, encontre {pairs} para avançar!";
            if (challengeFrame != null) challengeFrame.color = active.Color;
            if (ribbon != null) ribbon.color = active.Color;
            if (ribbonPortrait != null) ribbonPortrait.sprite = catalog.GetSprite(active.CharacterId);
            shownPairs = -1;
            SetPairProgress(0, turns.ChallengePairCount, null);
            pendingMood = FeedbackMood.Neutral;
            if (challengeModal != null) challengeModal.Show();
            else challengeOverlay.SetActive(true);
            SetHudFocus(true);
        }
        public void HideChallenge()
        {
            if (challengeModal != null) challengeModal.Hide();
            else challengeOverlay.SetActive(false);
            SetHudFocus(false);
        }

        /// <summary>
        /// Brings back a challenge that stepped aside while a special card moved the piece: same cards, same pairs
        /// found, nothing is reset.
        /// </summary>
        public void ReturnToChallenge()
        {
            if (challengeModal != null) challengeModal.Show();
            else challengeOverlay.SetActive(true);
            SetHudFocus(true);
        }

        /// <summary>Special card message in the feedback pill, tinted with the effect's colour.</summary>
        public void ShowSpecialFeedback(SpecialCardType type, string text)
        {
            pendingMood = FeedbackMood.Neutral;
            challengeFeedback.text = text;
            if (feedbackPill == null) return;
            feedbackPill.color = SpecialCardPresentation.Soft(type);
            if (isActiveAndEnabled) StartCoroutine(UIMotion.Pop(feedbackPill.transform, .08f, .4f));
        }

        /// <summary>Pair dots in the challenge header. <paramref name="match"/> also tints the next feedback message.</summary>
        public void SetPairProgress(int found, int total, bool? match)
        {
            if (match.HasValue) pendingMood = match.Value ? FeedbackMood.Success : FeedbackMood.Retry;
            if (pairDots == null) return;
            EnsurePairDots(total);
            pairTotal = total;
            if (pairLabel != null)
            {
                pairLabel.text = $"Pares {found}/{total}";
                if (found > shownPairs && shownPairs >= 0 && isActiveAndEnabled) StartCoroutine(UIMotion.Pop(pairLabel.transform, .12f, .3f));
            }
            shownPairs = found;
            LayoutPairRow();
            for (int i = 0; i < pairDots.Length; i++)
            {
                Image dot = pairDots[i];
                dot.gameObject.SetActive(i < total);
                if (i >= total) continue;
                bool filled = i < found;
                bool wasFilled = dot.color == Gold;
                dot.color = filled ? Gold : new Color(.82f, .87f, .93f, 1f);
                if (filled && !wasFilled && isActiveAndEnabled) StartCoroutine(UIMotion.Pop(dot.transform, .45f, .35f));
            }
        }

        public void ShowPaused(bool paused)
        {
            if (paused)
            {
                pauseFeedback.text = solo ? "Hora de respirar fundo! Quando quiser, é só continuar."
                    : "Hora de respirar fundo! Quando a equipe quiser, é só continuar.";
                if (pauseStatusLabel != null) pauseStatusLabel.text = pauseStatus;
                if (pausePortrait != null) { pausePortrait.sprite = activePortrait.sprite; pausePortrait.enabled = pausePortrait.sprite != null; }
            }
            if (pauseModal != null) { if (paused) pauseModal.Show(); else pauseModal.Hide(); }
            else pauseOverlay.SetActive(paused);
            // A real pause: the challenge behind steps out of focus (state kept) instead of stacking under the card.
            if (challengeModal != null) challengeModal.SetSuspended(paused);
            if (ambience != null) ambience.enabled = !paused;
        }

        public void SetChallengeFeedback(string text)
        {
            challengeFeedback.text = text;
            FeedbackMood mood = pendingMood;
            pendingMood = FeedbackMood.Neutral;
            if (feedbackPill == null) return;
            feedbackPill.color = mood == FeedbackMood.Success ? Pick(t => t.softSuccess, new Color(.87f, .96f, .89f))
                : mood == FeedbackMood.Retry ? Pick(t => t.softWarm, new Color(1f, .95f, .85f))
                : Pick(t => t.softBlue, new Color(.9f, .95f, 1f));
            if (isActiveAndEnabled && mood != FeedbackMood.Neutral) StartCoroutine(UIMotion.Pop(feedbackPill.transform, .05f, .3f));
        }

        public void SetBoardHint(string text)
        {
            if (boardHint.text == text) return;
            if (hintPill == null || !isActiveAndEnabled) { boardHint.text = text; FitHint(); return; }
            if (hintFade != null) StopCoroutine(hintFade);
            hintFade = StartCoroutine(SwapHint(text));
        }
        public void ShowError(string text)
        {
            pauseFeedback.text = text;
            boardHint.text = text;
            FitHint();
            if (ChallengeVisible) challengeFeedback.text = text;
        }

        /// <summary>Short, non-blocking panel between turns.</summary>
        public void ShowTurnBanner(string title, string message, PlayerData next)
        {
            turnBannerTitle.text = title;
            turnBannerMessage.text = message;
            if (turnBannerPortrait != null)
            {
                turnBannerPortrait.sprite = next != null ? catalog.GetSprite(next.CharacterId) : null;
                turnBannerPortrait.gameObject.SetActive(turnBannerPortrait.sprite != null);
            }
            if (bannerFrame != null && next != null) bannerFrame.color = next.Color;
            turnBanner.transform.SetAsLastSibling();
            turnBanner.gameObject.SetActive(true);
            FadeBanner(true);
        }
        public void HideTurnBanner()
        {
            if (TurnBannerVisible) FadeBanner(false);
        }

        public void ShowCompletion(IReadOnlyList<PlayerData> players)
        {
            HideChallenge();
            ShowPaused(false);
            HideTurnBanner();
            bool alone = players.Count == 1;
            if (completionTitle != null) completionTitle.text = alone ? $"Parabéns, {players[0].DisplayName}!" : "Parabéns, equipe!";
            if (completionMessage != null) completionMessage.text = alone
                ? "Você chegou ao fim do percurso! Cada lembrança fez a diferença."
                : "Todos chegaram! Cada lembrança e cada ajuda fizeram a diferença.";
            for (int i = 0; i < completionPortraits.Length; i++)
            {
                completionPortraits[i].transform.parent.gameObject.SetActive(i < players.Count);
                if (i >= players.Count) continue;
                completionPortraits[i].sprite = catalog.GetSprite(players[i].CharacterId);
                completionNames[i].text = players[i].DisplayName;
            }
            LayoutCompletionRows(players.Count);
            if (completionModal != null) completionModal.Show();
            else completionOverlay.SetActive(true);
            if (isActiveAndEnabled) StartCoroutine(Celebrate());
        }

        private void SetProgress(float value)
        {
            if (progressFillRect == null) { progressFill.fillAmount = value; return; }
            if (progressTween != null) StopCoroutine(progressTween);
            float start = progressFillRect.anchorMax.x;
            if (!isActiveAndEnabled) { ApplyProgress(value); return; }
            progressTween = StartCoroutine(UIMotion.Tween(.5f, t => ApplyProgress(Mathf.Lerp(start, value, UIMotion.EaseOutCubic(t)))));
        }
        private void ApplyProgress(float value)
        {
            // A visible sliver keeps the rounded fill readable at 0%.
            progressFillRect.anchorMax = new Vector2(Mathf.Clamp(value, .04f, 1f), 1f);
            progressFillRect.gameObject.SetActive(true);
        }

        private IEnumerator SwapHint(string text)
        {
            yield return UIMotion.Tween(.12f, t => boardHint.alpha = 1f - t);
            boardHint.text = text;
            FitHint();
            yield return UIMotion.Tween(.2f, t =>
            {
                boardHint.alpha = t;
                boardHint.rectTransform.anchoredPosition = hintBasePosition + Vector2.down * (1f - UIMotion.EaseOutCubic(t)) * 8f;
            });
            hintFade = null;
        }

        private void FadeBanner(bool showing)
        {
            if (bannerFade != null) StopCoroutine(bannerFade);
            if (!isActiveAndEnabled)
            {
                turnBanner.alpha = showing ? 1f : 0f;
                turnBanner.gameObject.SetActive(showing);
                return;
            }
            bannerFade = StartCoroutine(AnimateBanner(showing));
        }
        private IEnumerator AnimateBanner(bool showing)
        {
            float seconds = showing ? .32f : .2f;
            float start = turnBanner.alpha;
            var rect = (RectTransform)turnBanner.transform;
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                float t = elapsed / seconds;
                turnBanner.alpha = Mathf.Lerp(start, showing ? 1f : 0f, t);
                float eased = showing ? UIMotion.EaseOutBack(t) : 1f - UIMotion.EaseInCubic(t) * .06f;
                rect.localScale = Vector3.one * Mathf.LerpUnclamped(.9f, 1f, eased);
                rect.anchoredPosition = bannerBasePosition + Vector2.up * (showing ? (1f - UIMotion.EaseOutCubic(t)) * 24f : t * 12f);
                yield return null;
            }
            turnBanner.alpha = showing ? 1f : 0f;
            rect.localScale = Vector3.one;
            rect.anchoredPosition = bannerBasePosition;
            if (!showing) turnBanner.gameObject.SetActive(false);
            bannerFade = null;
        }

        private IEnumerator Celebrate()
        {
            yield return new WaitForSecondsRealtime(.2f);
            if (completionPanel == null) yield break;
            Sprite star = theme != null ? theme.starYellow : null;
            UIEffects.Sparkles(completionPanel, new Vector2(-380f, 300f), star, 7, 40f, 170f);
            UIEffects.Sparkles(completionPanel, new Vector2(380f, 300f), star, 7, 40f, 170f);
            yield return new WaitForSecondsRealtime(.35f);
            UIEffects.Sparkles(completionPanel, new Vector2(0f, 330f), theme != null ? theme.starSmall : null, 10, 32f, 220f);
        }

        /// <summary>Darkens a character colour until it reads well as text on light backgrounds (yellow included).</summary>
        private static Color ReadableTone(Color color)
        {
            float luminance = .2126f * color.r + .7152f * color.g + .0722f * color.b;
            return Color.Lerp(color, Color.black, Mathf.Clamp(luminance - .28f, .15f, .55f));
        }

        private Color Gold => Pick(t => t.gold, new Color(1f, .79f, .24f));
        private Color Pick(Func<GameplayTheme, Color> pick, Color fallback) => theme != null ? pick(theme) : fallback;

        private static TMP_Text FindLabel(Transform root, string name)
        {
            foreach (TMP_Text label in root.GetComponentsInChildren<TMP_Text>(true))
                if (label.name == name) return label;
            return null;
        }
    }
}
