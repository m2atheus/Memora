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
    /// Arrival celebrations. Two moments, both built once at startup in the gameplay's own visual language (rounded
    /// panels, player-coloured frames, gold for the winner, Titan One titles):
    ///   • Individual arrival (multiplayer, someone still on the way): a short medal card over the board, with the
    ///     player's portrait, their placement ("Você chegou em 1º lugar!") and who plays next. It closes by itself
    ///     after a few seconds (or with "Continuar"), and the match goes on.
    ///   • End of the match (everyone arrived, or the solo player arrived): the final panel with a ribbon title, the
    ///     winner on a gold card and the other placements in arrival order, "Voltar ao menu" and "Jogar novamente".
    /// The fonts' static atlases have no "º", so ordinals are written as 1<sup>o</sup> (same look, existing glyphs).
    /// </summary>
    public sealed partial class GameplayUI
    {
        /// <summary>"Jogar novamente" on the final panel: prepare a new match.</summary>
        public event Action PlayAgainRequested;

        public static string Ordinal(int placement) => placement + "<sup>o</sup>";
        public static string PlacementText(int placement) => Ordinal(placement) + " lugar";

        // ---------- final panel ----------
        private const float FinalWidth = 1180f, HeroWidth = 640f, HeroHeight = 176f, SoloHeroHeight = 196f;
        private const float RowWidth = 500f, RowHeight = 70f, RowStep = 82f, ColumnGap = 40f;
        private const float RibbonWidth = 640f, RibbonHeight = 96f;
        private Image completionFrame, completionBody, finalRibbon, heroCard, heroHalo, heroRing, heroPortrait, heroGlow, heroCrown;
        private RectTransform finalRays, heroRect, sectionRect;
        private TMP_Text sectionLabel, heroName, heroCaption;
        private Medal heroMedal;
        private CanvasGroup heroGroup;
        private readonly List<RankRow> rankRows = new List<RankRow>();
        private readonly List<Image> ribbonStars = new List<Image>();
        private Button playAgainButton;
        private Coroutine celebration;
        private readonly List<string> shownRanking = new List<string>();
        private readonly List<int> shownPlacements = new List<int>();
        /// <summary>Names on the final panel, first place first.</summary>
        public IReadOnlyList<string> CompletionRanking => shownRanking;
        /// <summary>Placement shown next to each name of <see cref="CompletionRanking"/>.</summary>
        public IReadOnlyList<int> CompletionPlacements => shownPlacements;
        public string CompletionTitleText => completionTitle != null ? completionTitle.text : string.Empty;

        // ---------- individual arrival ----------
        private static readonly Vector2 ArrivalSize = new Vector2(800f, 440f);
        private GameObject arrivalOverlay;
        private ModalAnimator arrivalModal;
        private RectTransform arrivalPanel;
        private Image arrivalFrame, arrivalHalo, arrivalRing, arrivalPortrait, arrivalGlow;
        private Medal arrivalMedal;
        private TMP_Text arrivalTitle, arrivalMessage, arrivalNote;
        private Button arrivalContinue;
        private Coroutine arrivalMotion;
        public bool ArrivalVisible => arrivalModal != null ? arrivalModal.IsShown : arrivalOverlay != null && arrivalOverlay.activeSelf;
        /// <summary>Title and message of the arrival card (placements in rich text).</summary>
        public string ArrivalText => ArrivalVisible ? arrivalTitle.text + " " + arrivalMessage.text : string.Empty;
        /// <summary>Placement shown by the arrival card, 0 when it is closed.</summary>
        public int ArrivalPlacement { get; private set; }

        private sealed class Medal
        {
            public RectTransform root;
            public Image rim, disc, shine, icon;
            public TMP_Text label;
        }

        private sealed class RankRow
        {
            public RectTransform root;
            public CanvasGroup group;
            public Image chip, accent, portrait;
            public Medal medal;
            public TMP_Text name, place;
            public Vector2 rest;
        }

        // ---------- palette ----------
        private Color SoftGold => new Color32(255, 244, 212, 255);
        private Color DeepInk => Pick(t => t.frameDeep, new Color32(29, 78, 158, 255));
        private Color RibbonBlue => Pick(t => t.frame, new Color32(47, 123, 224, 255));

        private Color MedalColor(int placement)
        {
            switch (placement)
            {
                case 1: return Gold;
                case 2: return new Color32(196, 208, 224, 255);
                case 3: return new Color32(226, 150, 92, 255);
                case 0: return new Color32(178, 187, 201, 255); // withdrew: a quiet grey medal
                default: return Pick(t => t.skyAccent, new Color32(43, 112, 206, 255));
            }
        }

        // =====================================================================================================
        // Build (once, from ApplySkin)
        // =====================================================================================================

        private void BuildCompletion(RectTransform content)
        {
            completionPanel = PreparePanel(completionOverlay, new Vector2(FinalWidth, 790f), out completionFrame);
            completionFrame.color = Gold;
            Transform body = completionPanel.Find("Body");
            completionBody = body != null ? body.GetComponent<Image>() : null;
            completionModal = Modal(completionOverlay, completionPanel, content, Vector2.zero);
            // The authored team rows are replaced by the ranking below (kept in the scene, never shown).
            foreach (Image portrait in completionPortraits)
                if (portrait != null) portrait.transform.parent.gameObject.SetActive(false);

            // Ribbon title: soft rays behind, blue ribbon with darker folded tails and a star at each end.
            if (theme != null && theme.rays != null)
            {
                finalRays = Picture("Rays", completionPanel, theme.rays, Vector2.zero, new Vector2(420f, 258f)).rectTransform;
                finalRays.GetComponent<Image>().color = new Color(1f, 1f, 1f, .85f);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Image tail = Panel(side < 0 ? "RibbonTailLeft" : "RibbonTailRight", completionPanel, Vector2.zero, new Vector2(150f, 70f), DeepInk);
                tail.rectTransform.localEulerAngles = new Vector3(0f, 0f, side * -6f);
            }
            finalRibbon = Panel("TitleRibbon", completionPanel, Vector2.zero, new Vector2(RibbonWidth, RibbonHeight), RibbonBlue);
            AddShadow(finalRibbon, new Vector2(0f, -6f), .28f);
            Panel("Gloss", finalRibbon.rectTransform, new Vector2(0f, 20f), new Vector2(RibbonWidth - 30f, 36f), new Color(1f, 1f, 1f, .16f));
            if (completionTitle != null)
            {
                Place(completionTitle.rectTransform, finalRibbon.rectTransform, new Vector2(0f, 2f), new Vector2(RibbonWidth - 70f, 76f));
                Style(completionTitle, titleFont, 52f, Color.white, TextAlignmentOptions.Center);
                completionTitle.fontSizeMin = 34f;
                completionTitle.textWrappingMode = TextWrappingModes.NoWrap;
                Outline(completionTitle, Pick(t => t.navyOutline, new Color32(20, 48, 120, 255)), .24f);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Image star = Picture(side < 0 ? "RibbonStarLeft" : "RibbonStarRight", completionPanel,
                    theme != null && theme.starYellow != null ? theme.starYellow : ProceduralSprites.Circle, Vector2.zero, new Vector2(52f, 52f));
                if (theme == null || theme.starYellow == null) star.color = Gold;
                ribbonStars.Add(star);
            }
            if (completionMessage != null)
            {
                Place(completionMessage.rectTransform, completionPanel, Vector2.zero, new Vector2(980f, 44f));
                Style(completionMessage, bodyFont, 28f, Ink, TextAlignmentOptions.Center);
                completionMessage.textWrappingMode = TextWrappingModes.NoWrap;
            }

            // "Classificação final" between two thin rules.
            sectionRect = NewRect("RankingHeading", completionPanel, Vector2.zero, new Vector2(700f, 34f));
            for (int side = -1; side <= 1; side += 2)
            {
                Image rule = Panel("Rule", sectionRect, new Vector2(side * 250f, 0f), new Vector2(170f, 3f), new Color32(214, 186, 112, 255));
                rule.sprite = null; rule.type = Image.Type.Simple;
            }
            sectionLabel = Label("Label", sectionRect, Vector2.zero, new Vector2(300f, 34f), 24f, titleFont, DeepInk, TextAlignmentOptions.Center);
            sectionLabel.text = "Classificação final";

            BuildHero();
            for (int i = 0; i < 5; i++) rankRows.Add(BuildRankRow(i));

            // Actions: "Voltar ao menu" (secondary) and "Jogar novamente" (primary), side by side.
            Sprite green = theme != null ? theme.menuGreen != null ? theme.menuGreen : theme.buttonGreen : null;
            Sprite silver = theme != null ? theme.menuSilver != null ? theme.menuSilver : theme.buttonSilver : null;
            playAgainButton = Instantiate(finishExitButton, completionPanel);
            playAgainButton.name = "PlayAgainButton";
            playAgainButton.onClick.AddListener(() => PlayAgainRequested?.Invoke());
            UISkin.PillButton(finishExitButton, silver, completionPanel, Vector2.zero, 360f, "Voltar ao menu", titleFont, 34f, Ink, null);
            UISkin.PillButton(playAgainButton, green, completionPanel, Vector2.zero, 380f, "Jogar novamente", titleFont, 38f, Color.white,
                Pick(t => t.greenOutline, new Color32(25, 110, 30, 255)));
            LayoutFinal(2, false);
        }

        private void BuildHero()
        {
            heroCard = Panel("WinnerCard", completionPanel, Vector2.zero, new Vector2(HeroWidth, HeroHeight), SoftGold);
            heroRect = heroCard.rectTransform;
            heroGroup = heroCard.gameObject.AddComponent<CanvasGroup>();
            Border(heroCard, new Color32(236, 190, 82, 255), 3f);
            AddShadow(heroCard, new Vector2(0f, -6f), .18f);
            heroGlow = Picture("Glow", heroRect, ProceduralSprites.Glow, Vector2.zero, new Vector2(250f, 250f));
            heroGlow.color = new Color(1f, .86f, .36f, .55f);
            heroRing = Picture("Ring", heroRect, ProceduralSprites.Circle, Vector2.zero, new Vector2(150f, 150f));
            heroHalo = Picture("Halo", heroRect, ProceduralSprites.Circle, Vector2.zero, new Vector2(136f, 136f));
            heroPortrait = Picture("Portrait", heroRect, null, Vector2.zero, new Vector2(98f, 136f));
            heroCrown = Picture("Crown", heroRect, theme != null && theme.starYellow != null ? theme.starYellow : ProceduralSprites.Circle, Vector2.zero, new Vector2(46f, 46f));
            if (theme == null || theme.starYellow == null) heroCrown.color = Gold;
            heroMedal = BuildMedal("Medal", heroRect, 74f);
            heroName = Label("Name", heroRect, Vector2.zero, new Vector2(400f, 60f), 46f, titleFont, Ink, TextAlignmentOptions.MidlineLeft);
            heroName.textWrappingMode = TextWrappingModes.NoWrap;
            heroName.fontSizeMin = 30f;
            heroCaption = Label("Caption", heroRect, Vector2.zero, new Vector2(400f, 40f), 26f, bodyFont, DeepInk, TextAlignmentOptions.MidlineLeft);
            heroCaption.richText = true;
            heroCaption.textWrappingMode = TextWrappingModes.NoWrap;
        }

        private RankRow BuildRankRow(int index)
        {
            var row = new RankRow();
            row.chip = Panel("RankRow" + (index + 2), completionPanel, Vector2.zero, new Vector2(RowWidth, RowHeight), Pick(t => t.softBlue, new Color(.9f, .95f, 1f)));
            row.root = row.chip.rectTransform;
            row.group = row.chip.gameObject.AddComponent<CanvasGroup>();
            Border(row.chip, new Color32(205, 222, 242, 255), 2f);
            float left = -RowWidth * .5f;
            row.accent = Panel("Accent", row.root, new Vector2(left + 8f, 0f), new Vector2(8f, RowHeight - 22f), Color.white);
            row.medal = BuildMedal("Medal", row.root, 52f);
            row.medal.root.anchoredPosition = new Vector2(left + 48f, 0f);
            row.portrait = Picture("Portrait", row.root, null, new Vector2(left + 112f, 2f), new Vector2(44f, 62f));
            // Name and placement never overlap: name -102..118, placement 134..238 (row from -250 to 250).
            row.name = Label("Name", row.root, new Vector2(left + 148f + 110f, 0f), new Vector2(220f, 44f), 29f, titleFont, Ink, TextAlignmentOptions.MidlineLeft);
            row.name.textWrappingMode = TextWrappingModes.NoWrap;
            row.name.fontSizeMin = 20f;
            row.place = Label("Place", row.root, new Vector2(RowWidth * .5f - 64f, 0f), new Vector2(104f, 40f), 23f, bodyFont, MutedInk, TextAlignmentOptions.MidlineRight);
            row.place.richText = true;
            row.place.textWrappingMode = TextWrappingModes.NoWrap;
            row.root.gameObject.SetActive(false);
            return row;
        }

        /// <summary>Round medal: darker rim, coloured disc with a soft shine, and the placement (or an icon).</summary>
        private Medal BuildMedal(string name, Transform parent, float size)
        {
            var medal = new Medal();
            medal.rim = Picture(name, parent, ProceduralSprites.Circle, Vector2.zero, new Vector2(size, size));
            medal.root = medal.rim.rectTransform;
            AddShadow(medal.rim, new Vector2(0f, -3f), .25f);
            medal.disc = Picture("Disc", medal.root, ProceduralSprites.Circle, Vector2.zero, new Vector2(size - 8f, size - 8f));
            medal.shine = Picture("Shine", medal.root, ProceduralSprites.Circle, new Vector2(-size * .16f, size * .17f), new Vector2(size * .34f, size * .22f));
            medal.shine.color = new Color(1f, 1f, 1f, .38f);
            medal.icon = Picture("Icon", medal.root, theme != null ? theme.starWhite != null ? theme.starWhite : theme.starYellow : null, Vector2.zero, new Vector2(size * .58f, size * .58f));
            medal.icon.gameObject.SetActive(false);
            medal.label = Label("Placement", medal.root, new Vector2(0f, 1f), new Vector2(size, size * .7f), size * .44f, titleFont, Color.white, TextAlignmentOptions.Center);
            medal.label.richText = true;
            medal.label.textWrappingMode = TextWrappingModes.NoWrap;
            return medal;
        }

        private void SetMedal(Medal medal, int placement, bool icon)
        {
            Color color = MedalColor(placement);
            medal.disc.color = color;
            medal.rim.color = Color.Lerp(color, Color.black, .22f);
            bool useIcon = icon && medal.icon.sprite != null;
            medal.icon.gameObject.SetActive(useIcon);
            medal.label.gameObject.SetActive(!useIcon);
            medal.label.text = placement > 0 ? Ordinal(placement) : "-";
            Outline(medal.label, Color.Lerp(color, Color.black, .55f), .26f);
        }

        /// <summary>
        /// Arrival card, its own overlay: a light dim (the board stays visible behind), placed just under the pause
        /// overlay so pausing still covers it.
        /// </summary>
        private void BuildArrival(RectTransform content)
        {
            Transform parent = completionOverlay.transform.parent;
            arrivalOverlay = new GameObject("ArrivalOverlay", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            var overlayRect = (RectTransform)arrivalOverlay.transform;
            overlayRect.SetParent(parent, false);
            overlayRect.anchorMin = Vector2.zero; overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = overlayRect.offsetMax = Vector2.zero;
            overlayRect.SetSiblingIndex(pauseOverlay.transform.parent == parent ? pauseOverlay.transform.GetSiblingIndex() : parent.childCount - 1);
            Image dim = arrivalOverlay.GetComponent<Image>();
            Color dimColor = Pick(t => t.dim, new Color32(16, 43, 73, 165));
            dim.color = new Color(dimColor.r, dimColor.g, dimColor.b, .42f);

            arrivalFrame = Panel("Panel", overlayRect, Vector2.zero, ArrivalSize, RibbonBlue);
            arrivalPanel = arrivalFrame.rectTransform;
            AddShadow(arrivalFrame, new Vector2(0f, -14f), .3f);
            Panel("Body", arrivalPanel, Vector2.zero, ArrivalSize - new Vector2(20f, 20f), Pick(t => t.panelBody, Color.white));
            float top = ArrivalSize.y * .5f;
            if (theme != null && theme.rays != null)
                Picture("Rays", arrivalPanel, theme.rays, new Vector2(0f, top + 34f), new Vector2(300f, 184f)).color = new Color(1f, 1f, 1f, .9f);
            arrivalGlow = Picture("Glow", arrivalPanel, ProceduralSprites.Glow, new Vector2(0f, top), new Vector2(230f, 230f));
            arrivalGlow.color = new Color(1f, .86f, .36f, .6f);
            arrivalMedal = BuildMedal("Medal", arrivalPanel, 118f);
            arrivalMedal.root.anchoredPosition = new Vector2(0f, top - 4f);

            // Portrait in a halo of the player's colour on the left, the words on the right.
            arrivalRing = Picture("Ring", arrivalPanel, ProceduralSprites.Circle, new Vector2(-240f, -32f), new Vector2(196f, 196f));
            arrivalHalo = Picture("Halo", arrivalPanel, ProceduralSprites.Circle, new Vector2(-240f, -32f), new Vector2(180f, 180f));
            arrivalPortrait = Picture("Portrait", arrivalPanel, null, new Vector2(-240f, -26f), new Vector2(120f, 166f));
            arrivalTitle = Label("Title", arrivalPanel, new Vector2(92f, 58f), new Vector2(520f, 62f), 44f, titleFont, Ink, TextAlignmentOptions.Center);
            arrivalTitle.textWrappingMode = TextWrappingModes.NoWrap;
            arrivalTitle.fontSizeMin = 30f;
            arrivalMessage = Label("Message", arrivalPanel, new Vector2(92f, -6f), new Vector2(520f, 76f), 31f, bodyFont, DeepInk, TextAlignmentOptions.Center);
            arrivalMessage.richText = true;
            arrivalNote = Label("Note", arrivalPanel, new Vector2(92f, -74f), new Vector2(520f, 40f), 23f, bodyFont, MutedInk, TextAlignmentOptions.Center);
            arrivalNote.richText = true;

            arrivalContinue = Instantiate(finishExitButton, arrivalPanel);
            arrivalContinue.name = "ArrivalContinueButton";
            arrivalContinue.onClick.AddListener(() => HideArrival());
            Sprite green = theme != null ? theme.menuGreen != null ? theme.menuGreen : theme.buttonGreen : null;
            UISkin.PillButton(arrivalContinue, green, arrivalPanel, Vector2.zero, 250f, "Continuar", titleFont, 32f, Color.white,
                Pick(t => t.greenOutline, new Color32(25, 110, 30, 255)));
            float buttonHeight = ((RectTransform)arrivalContinue.transform).sizeDelta.y;
            ((RectTransform)arrivalContinue.transform).anchoredPosition = new Vector2(92f, -top + 30f + buttonHeight * .5f);

            // Inactive before the animator is configured, so the first Show fades and pops in like the other modals.
            arrivalOverlay.SetActive(false);
            arrivalModal = Modal(arrivalOverlay, arrivalPanel, content, new Vector2(0f, -20f));
        }

        // =====================================================================================================
        // Individual arrival
        // =====================================================================================================

        /// <summary>
        /// Short celebration when a player arrives while others are still on the way: placement, portrait and who
        /// plays next. The match state is already committed and saved; this is presentation only.
        /// </summary>
        public void ShowArrival(PlayerData player, int placement, int remaining, PlayerData next)
        {
            if (player == null || placement < 1) return;
            ArrivalPlacement = placement;
            HideTurnBanner();
            string name = player.DisplayName;
            string title = placement == 1 ? $"Parabéns, {name}!" : $"Muito bem, {name}!";
            string message = placement == 1 ? $"Você chegou em <b>{PlacementText(1)}</b>!" : $"Você terminou o percurso em <b>{PlacementText(placement)}</b>!";
            string waiting = remaining == 1 ? "Falta 1 jogador." : $"Faltam {remaining} jogadores.";
            string note = next != null ? $"{waiting} Agora é a vez de <b>{next.DisplayName}</b>!" : waiting;
            if (arrivalOverlay == null)
            {
                // No skin (unexpected layout): the regular turn banner still tells it.
                ShowTurnBanner(title, $"{name} terminou em {PlacementText(placement)}! {(next != null ? "Agora é a vez de " + next.DisplayName + "!" : string.Empty)}", next);
                return;
            }
            arrivalTitle.text = title;
            arrivalMessage.text = message;
            arrivalNote.text = note;
            arrivalFrame.color = player.Color;
            arrivalRing.color = player.Color;
            arrivalHalo.color = Color.Lerp(player.Color, Color.white, .7f);
            arrivalPortrait.sprite = catalog.GetSprite(player.CharacterId);
            arrivalPortrait.enabled = arrivalPortrait.sprite != null;
            SetMedal(arrivalMedal, placement, false);
            arrivalModal.Show();
            if (arrivalMotion != null) StopCoroutine(arrivalMotion);
            if (isActiveAndEnabled) arrivalMotion = StartCoroutine(AnimateArrival(placement));
        }

        public void HideArrival()
        {
            ArrivalPlacement = 0;
            if (arrivalModal != null && arrivalModal.IsShown) arrivalModal.Hide();
            else if (arrivalModal == null && TurnBannerVisible) HideTurnBanner();
        }

        /// <summary>Medal drops in with a little bounce, the portrait hops, the words fade in, then a few stars.</summary>
        private IEnumerator AnimateArrival(int placement)
        {
            RectTransform medal = arrivalMedal.root;
            Vector2 medalRest = new Vector2(0f, ArrivalSize.y * .5f - 4f);
            var portrait = arrivalPortrait.rectTransform;
            Vector2 portraitRest = new Vector2(-240f, -26f);
            TMP_Text[] words = { arrivalTitle, arrivalMessage, arrivalNote };
            foreach (TMP_Text word in words) word.alpha = 0f;
            medal.localScale = Vector3.one * .3f;
            yield return UIMotion.Tween(.45f, t =>
            {
                medal.localScale = Vector3.one * Mathf.LerpUnclamped(.3f, 1f, UIMotion.EaseOutBack(t, 1.7f));
                medal.anchoredPosition = medalRest + Vector2.up * (1f - UIMotion.EaseOutCubic(t)) * 50f;
                arrivalGlow.color = new Color(1f, .86f, .36f, .6f * t);
            });
            UIEffects.Sparkles(arrivalPanel, medalRest, theme != null ? theme.starYellow : null, placement == 1 ? 9 : 6, 34f, 160f);
            for (int i = 0; i < words.Length; i++)
            {
                TMP_Text word = words[i];
                StartCoroutine(UIMotion.Tween(.3f, t => word.alpha = UIMotion.EaseOutCubic(t)));
                if (i == 0) StartCoroutine(UIMotion.Tween(.4f, t => portrait.anchoredPosition = portraitRest + Vector2.up * UIMotion.Bump(t) * 16f));
                yield return new WaitForSecondsRealtime(.12f);
            }
            // A slow, gentle glow pulse while the card is up.
            for (float time = 0f; ArrivalVisible; time += Time.unscaledDeltaTime)
            {
                arrivalGlow.color = new Color(1f, .86f, .36f, .45f + .15f * Mathf.Sin(time * 3f));
                yield return null;
            }
            arrivalMotion = null;
        }

        // =====================================================================================================
        // End of the match
        // =====================================================================================================

        /// <summary>
        /// Final panel. <paramref name="ranking"/> is in arrival order (first place first); a single player is the
        /// solo ending. Shown only when the match is over.
        /// </summary>
        public void ShowCompletion(IReadOnlyList<PlayerData> ranking) => ShowCompletion(ranking, null, null);

        /// <summary>
        /// Final panel with withdrawals: the placed players first (arrival order, the last standing included), then
        /// the players who withdrew, marked "Desistiu". <paramref name="lastStanding"/> is the player classified
        /// because everyone else withdrew (said in the subtitle and on their card).
        /// </summary>
        public void ShowCompletion(IReadOnlyList<PlayerData> ranking, IReadOnlyList<PlayerData> withdrawn, PlayerData lastStanding)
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
            bool solo = entries.Count == 1;
            bool nobodyPlaced = ranking.Count == 0;
            int lastPlacement = lastStanding != null ? IndexOf(ranking, lastStanding) + 1 : 0;
            if (completionTitle != null)
                completionTitle.text = nobodyPlaced ? "Partida encerrada" : solo ? $"Parabéns, {ranking[0].DisplayName}!" : "Fim de partida!";
            if (completionMessage != null)
                completionMessage.text = nobodyPlaced ? "Tudo bem! Que tal tentar de novo? Cada partida é um novo desafio."
                    : solo ? "Você chegou ao fim do percurso! Cada lembrança fez a diferença."
                    : lastPlacement == 1 ? $"{lastStanding.DisplayName} venceu: foi o último jogador restante na partida!"
                    : lastPlacement > 1 ? $"Os outros desistiram: {lastStanding.DisplayName} terminou em {PlacementText(lastPlacement)}."
                    : withdrawn.Count > 0 ? "Quem continuou na partida concluiu o percurso. Parabéns, equipe!"
                    : "Todos concluíram o percurso. Cada lembrança e cada ajuda fizeram a diferença!";
            if (completionPanel == null || heroCard == null) { ShowLegacyCompletion(entries, ranking.Count); return; }

            PlayerData hero = entries[0];
            heroName.text = hero.DisplayName;
            heroCaption.text = nobodyPlaced ? "Desistiu da partida"
                : solo ? "Percurso completo • 15 de 15 casas"
                : lastPlacement == 1 ? $"<b>{PlacementText(1)}</b> • Último na partida!"
                : $"<b>{PlacementText(1)}</b> • Primeiro a chegar!";
            heroPortrait.sprite = catalog.GetSprite(hero.CharacterId);
            heroPortrait.enabled = heroPortrait.sprite != null;
            heroPortrait.color = nobodyPlaced ? new Color(1f, 1f, 1f, .6f) : Color.white;
            heroRing.color = hero.Color;
            heroHalo.color = Color.Lerp(hero.Color, Color.white, .7f);
            heroCard.color = nobodyPlaced ? Pick(t => t.softBlue, new Color(.9f, .95f, 1f)) : SoftGold;
            heroCrown.gameObject.SetActive(!nobodyPlaced);
            heroGlow.gameObject.SetActive(!nobodyPlaced);
            SetMedal(heroMedal, nobodyPlaced ? 0 : 1, solo && !nobodyPlaced);
            for (int i = 0; i < rankRows.Count; i++)
            {
                RankRow row = rankRows[i];
                int index = i + 1;
                bool used = index < entries.Count;
                row.root.gameObject.SetActive(used);
                if (!used) continue;
                PlayerData player = entries[index];
                bool placed = index < ranking.Count;
                int placement = placed ? index + 1 : 0;
                row.name.text = player.DisplayName;
                row.place.text = placed ? PlacementText(placement) : "Desistiu";
                row.portrait.sprite = catalog.GetSprite(player.CharacterId);
                row.portrait.enabled = row.portrait.sprite != null;
                row.portrait.color = placed ? Color.white : new Color(1f, 1f, 1f, .55f);
                row.accent.color = placed ? player.Color : new Color32(196, 204, 216, 255);
                row.chip.color = placed ? Pick(t => t.softBlue, new Color(.9f, .95f, 1f)) : new Color32(240, 242, 246, 255);
                row.name.color = placed ? Ink : MutedInk;
                SetMedal(row.medal, placement, false);
            }
            LayoutFinal(entries.Count, solo);
            if (completionModal != null) completionModal.Show();
            else completionOverlay.SetActive(true);
            if (celebration != null) StopCoroutine(celebration);
            if (isActiveAndEnabled) celebration = StartCoroutine(Celebrate(ranking.Count));
        }

        /// <summary>
        /// Stacks the panel from the top: ribbon, subtitle, "Classificação final" (multiplayer), the winner card, the
        /// other placements (one column up to 3, two columns of up to 3 for 4-5, read top to bottom, left then
        /// right) and the buttons. The panel height follows the content (about 630-800 units, always on screen).
        /// </summary>
        private void LayoutFinal(int count, bool alone)
        {
            int rest = Mathf.Clamp(count - 1, 0, rankRows.Count);
            bool twoColumns = rest > 3;
            int perColumn = twoColumns ? (rest + 1) / 2 : rest;
            float heroHeight = alone ? SoloHeroHeight : HeroHeight;
            var exitRect = (RectTransform)finishExitButton.transform;
            var againRect = (RectTransform)playAgainButton.transform;
            float buttonHeight = Mathf.Max(exitRect.sizeDelta.y, againRect.sizeDelta.y);

            // Offsets measured downwards from the top edge.
            float ribbonY = 76f, subtitleY = 150f, sectionY = 200f;
            float heroTop = alone ? 190f : 226f;
            float heroBottom = heroTop + heroHeight;
            float rowsTop = heroBottom + 24f;
            float rowsBottom = perColumn > 0 ? rowsTop + perColumn * RowHeight + (perColumn - 1) * (RowStep - RowHeight) : heroBottom;
            float buttonsCenter = rowsBottom + 36f + buttonHeight * .5f;
            float height = buttonsCenter + buttonHeight * .5f + 38f;
            float top = height * .5f;

            completionPanel.sizeDelta = new Vector2(FinalWidth, height);
            if (completionBody != null) completionBody.rectTransform.sizeDelta = new Vector2(FinalWidth - 20f, height - 20f);
            finalRibbon.rectTransform.anchoredPosition = new Vector2(0f, top - ribbonY);
            if (finalRays != null) finalRays.anchoredPosition = new Vector2(0f, top - ribbonY + 34f);
            Transform tailLeft = completionPanel.Find("RibbonTailLeft"), tailRight = completionPanel.Find("RibbonTailRight");
            if (tailLeft != null) ((RectTransform)tailLeft).anchoredPosition = new Vector2(-RibbonWidth * .5f + 10f, top - ribbonY - 14f);
            if (tailRight != null) ((RectTransform)tailRight).anchoredPosition = new Vector2(RibbonWidth * .5f - 10f, top - ribbonY - 14f);
            for (int i = 0; i < ribbonStars.Count; i++)
                ribbonStars[i].rectTransform.anchoredPosition = new Vector2((i == 0 ? -1f : 1f) * (RibbonWidth * .5f + 70f), top - ribbonY + 16f);
            if (completionMessage != null) completionMessage.rectTransform.anchoredPosition = new Vector2(0f, top - subtitleY);
            sectionRect.gameObject.SetActive(!alone);
            sectionRect.anchoredPosition = new Vector2(0f, top - sectionY);

            // Winner card: portrait in a halo with the star above, the medal on the halo, the name and caption.
            heroRect.sizeDelta = new Vector2(HeroWidth, heroHeight);
            heroRect.anchoredPosition = new Vector2(0f, top - heroTop - heroHeight * .5f);
            float haloX = -HeroWidth * .5f + 110f;
            heroGlow.rectTransform.anchoredPosition = new Vector2(haloX, 0f);
            heroRing.rectTransform.anchoredPosition = heroHalo.rectTransform.anchoredPosition = new Vector2(haloX, 0f);
            heroPortrait.rectTransform.anchoredPosition = new Vector2(haloX, 6f);
            heroCrown.rectTransform.anchoredPosition = new Vector2(haloX, heroHeight * .5f - 6f);
            heroMedal.root.anchoredPosition = new Vector2(haloX + 62f, -heroHeight * .5f + 42f);
            float textX = haloX + 110f + 205f;
            heroName.rectTransform.anchoredPosition = new Vector2(textX, 26f);
            heroCaption.rectTransform.anchoredPosition = new Vector2(textX, -28f);

            for (int i = 0; i < rest; i++)
            {
                int column = twoColumns ? i / perColumn : 0;
                int line = twoColumns ? i % perColumn : i;
                float x = twoColumns ? (column == 0 ? -1f : 1f) * (RowWidth + ColumnGap) * .5f : 0f;
                RankRow row = rankRows[i];
                row.rest = new Vector2(x, top - rowsTop - RowHeight * .5f - line * RowStep);
                row.root.anchoredPosition = row.rest;
            }

            float buttonsY = top - buttonsCenter;
            exitRect.anchoredPosition = new Vector2(-(exitRect.sizeDelta.x * .5f + 20f), buttonsY);
            againRect.anchoredPosition = new Vector2(againRect.sizeDelta.x * .5f + 20f, buttonsY);
            if (completionModal != null) completionModal.SetBasePosition(Vector2.zero);
        }

        /// <summary>
        /// A small ceremony: the ribbon pops, the winner card rises with a bounce and stars around the medal, the
        /// other placements slide in one after another, then a slow glow keeps the winner warm.
        /// </summary>
        private IEnumerator Celebrate(int count)
        {
            Transform ribbon = finalRibbon.transform;
            ribbon.localScale = Vector3.one * .7f;
            heroGroup.alpha = 0f;
            heroRect.localScale = Vector3.one * .86f;
            var rows = new List<RankRow>();
            foreach (RankRow row in rankRows) if (row.root.gameObject.activeSelf) { row.group.alpha = 0f; rows.Add(row); }
            yield return new WaitForSecondsRealtime(.12f);
            yield return UIMotion.Tween(.34f, t => ribbon.localScale = Vector3.one * Mathf.LerpUnclamped(.7f, 1f, UIMotion.EaseOutBack(t, 1.6f)));
            Sprite star = theme != null ? theme.starYellow : null;
            foreach (Image ribbonStar in ribbonStars) UIEffects.Sparkles(completionPanel, ribbonStar.rectTransform.anchoredPosition, star, 5, 30f, 130f);
            yield return UIMotion.Tween(.42f, t =>
            {
                heroGroup.alpha = UIMotion.EaseOutCubic(t);
                heroRect.localScale = Vector3.one * Mathf.LerpUnclamped(.86f, 1f, UIMotion.EaseOutBack(t, 1.4f));
            });
            Vector2 medalInPanel = heroRect.anchoredPosition + heroMedal.root.anchoredPosition;
            UIEffects.Sparkles(completionPanel, medalInPanel, star, 8, 34f, 170f);
            StartCoroutine(UIMotion.Pop(heroMedal.root, .22f, .4f));
            foreach (RankRow row in rows)
            {
                RankRow current = row;
                StartCoroutine(UIMotion.Tween(.3f, t =>
                {
                    current.group.alpha = UIMotion.EaseOutCubic(t);
                    current.root.anchoredPosition = current.rest + Vector2.left * (1f - UIMotion.EaseOutCubic(t)) * 28f;
                }));
                yield return new WaitForSecondsRealtime(.1f);
            }
            yield return new WaitForSecondsRealtime(.3f);
            if (count > 1) UIEffects.Sparkles(completionPanel, new Vector2(0f, completionPanel.sizeDelta.y * .5f - 40f), theme != null ? theme.starSmall : null, 8, 28f, 200f);
            for (float time = 0f; CompletionVisible; time += Time.unscaledDeltaTime)
            {
                heroGlow.color = new Color(1f, .86f, .36f, .42f + .16f * Mathf.Sin(time * 2.4f));
                if (heroCrown != null) heroCrown.rectTransform.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(time * 1.8f) * 6f);
                yield return null;
            }
            celebration = null;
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

        private static void Border(Graphic graphic, Color color, float width)
        {
            Outline outline = graphic.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(width, -width);
        }
    }
}
