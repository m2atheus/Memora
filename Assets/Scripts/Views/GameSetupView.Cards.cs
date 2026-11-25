using System.Collections;
using System.Collections.Generic;
using Memora.Gameplay;
using Memora.Multiplayer;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Views
{
    /// <summary>
    /// "Nomes e personagens": one card per player that plays, and only those. Each card is the player's existing row
    /// (PlayerRowN, with its name field and piece button, so names, focus and the piece picker keep working), dressed
    /// as the approved card: a title pill ("Jogador N"), the original 2.5D piece on a soft light, a few strokes in the
    /// piece colour, the rounded name field and the blue "trocar personagem" button. Fill, border, pill and strokes
    /// follow the colour of the chosen piece (<see cref="PlayerCharacters.Color"/>), so every piece of the project
    /// has its tint without extra artwork.
    ///
    /// Layout (no fixed coordinates per count): 1 to 3 players share one centred row, 4 to 6 use two rows of
    /// ceil(n/2) and the rest (an incomplete second row is centred). The cards keep the reference proportions and
    /// take the largest scale that fits the area, capped so few cards are never blown up (1 player: 1.42, 2: 1.22,
    /// otherwise 1). Count changes glide the remaining cards to their new place and pop the new ones in.
    /// </summary>
    public sealed partial class GameSetupView
    {
        private static readonly Vector2 CardSize = new Vector2(293f, 255f);
        private const float CardRadius = 24f, CardBorder = 3.5f, CardPillOverhang = 21f, CardGapX = 22f, CardGapY = 36f;
        private static readonly Vector2 CardPillSize = new Vector2(176f, 42f);
        private static readonly Vector2 NameFieldSize = new Vector2(265f, 50f), SwapButtonSize = new Vector2(50f, 42f);
        private const float NameFieldBottom = 14f;
        private static readonly Color FieldEdge = new Color32(200, 214, 234, 255);
        private static readonly Color SwapEdge = new Color32(18, 80, 186, 255);
        private static readonly Color SwapFill = new Color32(58, 152, 255, 255);

        private sealed class PlayerCard
        {
            public int index;
            public RectTransform root;
            public CanvasGroup group;
            public Image shadow, border, fill, strokeLeft, strokeRight, pillEdge, pillBody, portrait;
            public TMP_Text title;
            public Button swap;
            public string character;
            public Color color;
            public bool shown;
            public Coroutine colorMotion, popMotion;
        }

        private readonly List<PlayerCard> playerCards = new List<PlayerCard>();
        private RectTransform cardArea;
        private Coroutine cardsMotion;

        /// <summary>The cards on screen (one per player that plays), for tests and previews.</summary>
        public int VisiblePlayerCards
        {
            get
            {
                int visible = 0;
                foreach (PlayerCard card in playerCards) if (card.root.gameObject.activeInHierarchy) visible++;
                return visible;
            }
        }

        /// <summary>Colour the card of <paramref name="index"/> is showing (its piece's colour), for tests.</summary>
        public Color PlayerCardColor(int index) => index >= 0 && index < playerCards.Count ? playerCards[index].color : Color.clear;

        private void BuildPlayerCards(RectTransform members)
        {
            cardArea = UISkin.NewRect("PlayerCards", members, Vector2.zero, Vector2.zero);
            PlaceTopLeft(cardArea, members, 18f, SectionHeaderHeight + 12f, RightWidth - 36f, SectionsBottom - SectionsTop - SectionHeaderHeight - 26f);
            for (int i = 0; i < nameInputs.Length; i++) playerCards.Add(BuildCard(i));
        }

        private PlayerCard BuildCard(int index)
        {
            TMP_InputField input = nameInputs[index];
            var row = (RectTransform)input.transform.parent;
            var card = new PlayerCard { index = index, root = row };
            row.SetParent(cardArea, false);
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(.5f, .5f);
            row.sizeDelta = CardSize;
            row.anchoredPosition = Vector2.zero;
            foreach (Graphic graphic in row.GetComponents<Graphic>()) graphic.enabled = false;
            card.group = row.GetComponent<CanvasGroup>();
            if (card.group == null) card.group = row.gameObject.AddComponent<CanvasGroup>();
            Transform number = row.Find("Number");
            if (number != null) number.gameObject.SetActive(false);

            // ---- Card body: soft shadow, coloured border, pale tinted fill, a light behind the piece, strokes. ----
            RectTransform art = UISkin.NewRect("CardArt", row, Vector2.zero, Vector2.zero);
            Stretch(art);
            card.shadow = Layer("Shadow", art, CelebrationSprites.RoundedShadow, Color.clear, CardRadius, -CelebrationSprites.ShadowMargin(CardRadius), new Vector2(0f, -6f));
            card.border = Layer("Border", art, CelebrationSprites.Rounded, Color.white, CardRadius, 0f, Vector2.zero);
            card.fill = Layer("Fill", art, CelebrationSprites.Rounded, Color.white, CardRadius - CardBorder, CardBorder, Vector2.zero);
            Layer("Gloss", art, CelebrationSprites.RoundedGloss, new Color(1f, 1f, 1f, .55f), CardRadius - CardBorder, CardBorder, Vector2.zero);
            float pieceCenter = PieceCenterY();
            Image light = UISkin.Picture("Light", art, ProceduralSprites.Glow, new Vector2(0f, pieceCenter + 2f), new Vector2(230f, 230f));
            light.color = new Color(1f, 1f, 1f, .95f);
            card.strokeLeft = UISkin.Picture("StrokesLeft", art, SetupSprites.Strokes, new Vector2(-102f, pieceCenter + 4f), new Vector2(42f, 42f));
            card.strokeRight = UISkin.Picture("StrokesRight", art, SetupSprites.Strokes, new Vector2(102f, pieceCenter + 4f), new Vector2(42f, 42f));
            card.strokeRight.rectTransform.localScale = new Vector3(-1f, 1f, 1f);

            // ---- The piece (the player's existing portrait image, now large, proportions kept). ----
            Button choose = null;
            foreach (Button candidate in row.GetComponentsInChildren<Button>(true)) if (candidate.name.StartsWith("ChoosePiece")) choose = candidate;
            Transform portrait = choose != null ? choose.transform.Find("Portrait") : null;
            if (portrait != null && portrait.TryGetComponent(out Image portraitImage))
            {
                card.portrait = portraitImage;
                UISkin.Place(portraitImage.rectTransform, row, new Vector2(0f, pieceCenter), new Vector2(142f, 160f));
                portraitImage.preserveAspect = true;
                portraitImage.raycastTarget = false;
                portraitImage.color = Color.white;
            }

            // ---- Title pill on the top edge: "Jogador N" in white with a fine outline in a deep tone of the piece. ----
            RectTransform pill = UISkin.NewRect("TitlePill", row, new Vector2(0f, CardSize.y * .5f), CardPillSize);
            float pillRadius = CardPillSize.y * .5f;
            Layer("Shadow", pill, CelebrationSprites.RoundedShadow, new Color(0f, 0f, 0f, .14f), pillRadius, -CelebrationSprites.ShadowMargin(pillRadius), new Vector2(0f, -3f));
            card.pillEdge = Layer("Edge", pill, CelebrationSprites.Rounded, Color.white, pillRadius, 0f, Vector2.zero);
            card.pillBody = Layer("Body", pill, CelebrationSprites.RoundedGradient, Color.white, pillRadius - 2.5f, 2.5f, Vector2.zero);
            Layer("Gloss", pill, CelebrationSprites.RoundedGloss, new Color(1f, 1f, 1f, .6f), pillRadius - 2.5f, 2.5f, Vector2.zero);
            card.title = UISkin.Label("Title", pill, new Vector2(0f, 2f), CardPillSize - new Vector2(20f, 4f), 26f, setupTitleFont, Color.white, TextAlignmentOptions.Center);
            card.title.text = "Jogador " + (index + 1);

            // ---- Name field: white rounded pill, soft edge, navy centred text kept clear of the swap button. ----
            var field = (RectTransform)input.transform;
            float fieldY = -CardSize.y * .5f + NameFieldBottom + NameFieldSize.y * .5f;
            UISkin.Place(field, row, new Vector2(0f, fieldY), NameFieldSize);
            float fieldRadius = NameFieldSize.y * .5f;
            if (input.TryGetComponent(out Image fieldImage))
            {
                fieldImage.sprite = CelebrationSprites.Rounded; fieldImage.type = Image.Type.Sliced;
                fieldImage.pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(fieldRadius);
                fieldImage.color = Color.white; fieldImage.raycastTarget = true;
            }
            foreach (BaseMeshEffect effect in input.GetComponents<BaseMeshEffect>()) effect.enabled = false;
            RectTransform edgeRect = UISkin.NewRect("Edge", field, Vector2.zero, Vector2.zero);
            Stretch(edgeRect);
            Image edge = edgeRect.gameObject.AddComponent<Image>();
            edge.sprite = CelebrationSprites.RoundedRing(fieldRadius, 2f); edge.type = Image.Type.Sliced;
            edge.pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(fieldRadius);
            edge.color = FieldEdge; edge.raycastTarget = false;
            edgeRect.SetAsFirstSibling();
            ColorBlock colors = input.colors;
            colors.normalColor = Color.white; colors.highlightedColor = new Color(.97f, .985f, 1f);
            colors.selectedColor = colors.pressedColor = MemoraPanelStyle.FieldFocus;
            colors.disabledColor = new Color(.86f, .88f, .92f);
            colors.fadeDuration = .12f;
            input.colors = colors;
            input.customCaretColor = true; input.caretColor = SetupInk; input.caretWidth = 2;
            if (input.textViewport != null)
            {
                input.textViewport.anchorMin = Vector2.zero; input.textViewport.anchorMax = Vector2.one;
                input.textViewport.offsetMin = new Vector2(18f, 4f);
                input.textViewport.offsetMax = new Vector2(-(SwapButtonSize.x + 14f), -4f);
            }
            foreach (TMP_Text text in new[] { input.textComponent, input.placeholder as TMP_Text })
            {
                if (text == null) continue;
                bool placeholder = text != input.textComponent;
                Color ink = placeholder ? new Color(SetupSoftInk.r, SetupSoftInk.g, SetupSoftInk.b, .6f) : SetupInk;
                CleanTextMaterial.Apply(text, setupBodyFont, 23f, ink, ink, 0f, Color.clear, 0f, .04f);
                text.alignment = TextAlignmentOptions.Center;
                text.overflowMode = TextOverflowModes.Ellipsis;
                text.enableAutoSizing = true; text.fontSizeMin = 17f; text.fontSizeMax = 23f;
            }
            if (input.placeholder is TMP_Text hint) hint.text = "Nome do jogador";

            // ---- "Trocar personagem": blue rounded button with crossing arrows, inside the right end of the field. ----
            if (choose != null)
            {
                card.swap = choose;
                var swap = (RectTransform)choose.transform;
                UISkin.Place(swap, row, new Vector2(NameFieldSize.x * .5f - 4f - SwapButtonSize.x * .5f, fieldY), SwapButtonSize);
                foreach (Transform child in swap)
                    if (child.name == "ChangeHint" || child.name == "PlusBadge") child.gameObject.SetActive(false);
                foreach (BaseMeshEffect effect in choose.GetComponents<BaseMeshEffect>()) effect.enabled = false;
                const float swapRadius = 14f;
                Image swapImage = choose.GetComponent<Image>();
                swapImage.sprite = CelebrationSprites.Rounded; swapImage.type = Image.Type.Sliced;
                swapImage.pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(swapRadius);
                swapImage.color = SwapEdge; swapImage.raycastTarget = true;
                Layer("Body", swap, CelebrationSprites.RoundedGradient, SwapFill, swapRadius - 2f, 2f, Vector2.zero);
                Layer("Gloss", swap, CelebrationSprites.RoundedGloss, new Color(1f, 1f, 1f, .7f), swapRadius - 2f, 2f, Vector2.zero);
                UISkin.Picture("Icon", swap, SetupSprites.Shuffle, new Vector2(0f, 0f), new Vector2(28f, 28f)).color = Color.white;
                choose.targetGraphic = swapImage;
                choose.transition = Selectable.Transition.ColorTint;
                ColorBlock swapColors = choose.colors;
                swapColors.normalColor = swapColors.highlightedColor = swapColors.selectedColor = Color.white;
                swapColors.pressedColor = new Color(.85f, .9f, .97f);
                swapColors.disabledColor = new Color(.7f, .74f, .8f, 1f);
                swapColors.fadeDuration = .1f;
                choose.colors = swapColors;
                if (choose.GetComponent<MenuButtonFeedback>() == null) choose.gameObject.AddComponent<MenuButtonFeedback>();
            }

            // Draw order: body art, piece, title pill, name field, swap button.
            art.SetAsFirstSibling();
            if (card.portrait != null) card.portrait.transform.SetSiblingIndex(1);
            pill.SetAsLastSibling();
            field.SetAsLastSibling();
            if (choose != null) choose.transform.SetAsLastSibling();

            ApplyCardColor(card, PlayerCharacters.Color(PlayerCharacters.Ids[index % PlayerCharacters.Ids.Count]), false);
            card.character = null;
            return card;
        }

        /// <summary>Centre of the piece between the title pill and the name field (card units, y up).</summary>
        private static float PieceCenterY()
        {
            float top = CardSize.y * .5f - CardPillSize.y * .5f;
            float bottom = -CardSize.y * .5f + NameFieldBottom + NameFieldSize.y;
            return (top + bottom) * .5f;
        }

        // =====================================================================================================
        // Piece colour
        // =====================================================================================================

        /// <summary>
        /// The piece of player <paramref name="index"/> is now <paramref name="characterId"/> (called by the piece
        /// selection): the card takes its colours, with a short colour fade and a pop of the piece when it changes.
        /// </summary>
        public void SetPlayerCharacter(int index, string characterId)
        {
            if (index < 0 || index >= playerCards.Count || !PlayerCharacters.IsValid(characterId)) return;
            PlayerCard card = playerCards[index];
            bool changed = card.character != null && card.character != characterId;
            card.character = characterId;
            bool animate = changed && isActiveAndEnabled && card.root.gameObject.activeInHierarchy;
            ApplyCardColor(card, PlayerCharacters.Color(characterId), animate);
            if (!animate || card.portrait == null) return;
            if (card.popMotion != null) StopCoroutine(card.popMotion);
            card.popMotion = StartCoroutine(PopPiece(card));
        }

        private struct CardPalette
        {
            public Color border, fill, shadow, stroke, pillEdge, pillBody, titleOutline;
        }

        private static CardPalette PaletteFor(Color piece) => new CardPalette
        {
            border = Color.Lerp(piece, Color.white, .08f),
            fill = Color.Lerp(Color.white, piece, .13f),
            shadow = new Color(piece.r * .45f, piece.g * .45f, piece.b * .45f, .22f),
            stroke = piece,
            pillEdge = Color.Lerp(piece, Color.black, .28f),
            pillBody = Color.Lerp(piece, Color.white, .06f),
            titleOutline = Color.Lerp(piece, Color.black, .5f)
        };

        private void ApplyCardColor(PlayerCard card, Color piece, bool animate)
        {
            card.color = piece;
            CardPalette to = PaletteFor(piece);
            // The title's outline is a material: it switches at once (white lettering keeps it readable meanwhile).
            CleanTextMaterial.Apply(card.title, setupTitleFont, 26f, Color.white, to.titleOutline, .2f, new Color(to.titleOutline.r, to.titleOutline.g, to.titleOutline.b, .8f), .45f);
            card.title.alignment = TextAlignmentOptions.Center;
            card.title.enableAutoSizing = true; card.title.fontSizeMin = 18f; card.title.fontSizeMax = 26f;
            if (card.colorMotion != null) { StopCoroutine(card.colorMotion); card.colorMotion = null; }
            if (!animate) { SetCardColors(card, to); return; }
            CardPalette from = new CardPalette
            {
                border = card.border.color, fill = card.fill.color, shadow = card.shadow.color, stroke = card.strokeLeft.color,
                pillEdge = card.pillEdge.color, pillBody = card.pillBody.color
            };
            card.colorMotion = StartCoroutine(UIMotion.Tween(.3f, t =>
            {
                float e = UIMotion.EaseOutCubic(t);
                SetCardColors(card, new CardPalette
                {
                    border = Color.Lerp(from.border, to.border, e), fill = Color.Lerp(from.fill, to.fill, e),
                    shadow = Color.Lerp(from.shadow, to.shadow, e), stroke = Color.Lerp(from.stroke, to.stroke, e),
                    pillEdge = Color.Lerp(from.pillEdge, to.pillEdge, e), pillBody = Color.Lerp(from.pillBody, to.pillBody, e)
                });
            }));
        }

        private static void SetCardColors(PlayerCard card, CardPalette palette)
        {
            card.border.color = palette.border;
            card.fill.color = palette.fill;
            card.shadow.color = palette.shadow;
            card.strokeLeft.color = card.strokeRight.color = palette.stroke;
            card.pillEdge.color = palette.pillEdge;
            card.pillBody.color = palette.pillBody;
        }

        private IEnumerator PopPiece(PlayerCard card)
        {
            Transform piece = card.portrait.transform;
            yield return UIMotion.Tween(.32f, t => piece.localScale = Vector3.one * Mathf.LerpUnclamped(.82f, 1f, UIMotion.EaseOutBack(t, 1.6f)));
            piece.localScale = Vector3.one;
            card.popMotion = null;
        }

        private void SetCardButtonsBusy(bool value)
        {
            foreach (PlayerCard card in playerCards) if (card.swap != null) card.swap.interactable = !value;
        }

        // =====================================================================================================
        // Dynamic layout
        // =====================================================================================================

        /// <summary>Where each of the first <paramref name="count"/> cards goes (centre, area units) and their common scale.</summary>
        public static void CardLayout(int count, Vector2 area, List<Vector2> positions, out float scale)
        {
            positions.Clear();
            scale = 1f;
            if (count <= 0) return;
            int rows = count <= 3 ? 1 : 2;
            int firstRow = rows == 1 ? count : (count + 1) / 2;
            int columns = firstRow;
            float cap = count == 1 ? 1.42f : count == 2 ? 1.22f : 1f;
            float fullHeight = CardSize.y + CardPillOverhang;
            float fitWidth = (area.x - (columns - 1) * CardGapX) / (columns * CardSize.x);
            float fitHeight = (area.y - (rows - 1) * CardGapY) / (rows * fullHeight);
            scale = Mathf.Max(.4f, Mathf.Min(cap, Mathf.Min(fitWidth, fitHeight)));
            // Larger cards breathe a little more, but a row never grows wider than the area.
            float gapX = columns > 1 ? Mathf.Min(CardGapX * Mathf.Max(1f, scale * 1.6f), (area.x - columns * CardSize.x * scale) / (columns - 1)) : 0f;
            gapX = Mathf.Max(gapX, 0f);
            float pitchX = CardSize.x * scale + gapX;
            float pitchY = fullHeight * scale + CardGapY;
            float total = rows * fullHeight * scale + (rows - 1) * CardGapY;
            float top = total * .5f;
            for (int i = 0; i < count; i++)
            {
                int row = i < firstRow ? 0 : 1;
                int inRow = row == 0 ? firstRow : count - firstRow;
                int column = row == 0 ? i : i - firstRow;
                float x = (column - (inRow - 1) * .5f) * pitchX;
                float y = top - row * pitchY - CardPillOverhang * scale - CardSize.y * scale * .5f;
                positions.Add(new Vector2(x, y));
            }
        }

        private readonly List<Vector2> cardTargets = new List<Vector2>();

        /// <summary>Places the visible cards; with <paramref name="animate"/>, remaining cards glide and new ones pop in.</summary>
        private void LayoutPlayerCards(bool animate)
        {
            if (playerCards.Count == 0 || cardArea == null) return;
            Vector2 area = cardArea.rect.size;
            if (area.x < 10f || area.y < 10f) area = cardArea.sizeDelta;
            CardLayout(playerCount, area, cardTargets, out float scale);
            if (cardsMotion != null) { StopCoroutine(cardsMotion); cardsMotion = null; }
            bool run = animate && isActiveAndEnabled;
            var moves = new List<(PlayerCard card, Vector2 from, float fromScale, float fromAlpha, bool entering)>();
            for (int i = 0; i < playerCards.Count; i++)
            {
                PlayerCard card = playerCards[i];
                bool visible = i < playerCount;
                if (!visible) { card.shown = false; continue; }
                bool entering = !card.shown;
                card.shown = true;
                if (!run)
                {
                    card.root.anchoredPosition = cardTargets[i];
                    card.root.localScale = Vector3.one * scale;
                    card.group.alpha = 1f;
                    continue;
                }
                if (entering)
                {
                    card.root.anchoredPosition = cardTargets[i];
                    card.root.localScale = Vector3.one * scale * .86f;
                    card.group.alpha = 0f;
                }
                moves.Add((card, card.root.anchoredPosition, card.root.localScale.x, card.group.alpha, entering));
            }
            if (run) cardsMotion = StartCoroutine(AnimateCards(moves, scale));
        }

        private IEnumerator AnimateCards(List<(PlayerCard card, Vector2 from, float fromScale, float fromAlpha, bool entering)> moves, float scale)
        {
            const float glide = .34f, pop = .32f, stagger = .055f;
            int entering = 0;
            foreach (var move in moves) if (move.entering) entering++;
            float duration = Mathf.Max(glide, pop + Mathf.Max(0, entering - 1) * stagger);
            var delays = new Dictionary<PlayerCard, float>();
            int order = 0;
            foreach (var move in moves) if (move.entering) delays[move.card] = order++ * stagger;
            yield return UIMotion.Tween(duration, t =>
            {
                float time = t * duration;
                foreach (var move in moves)
                {
                    Vector2 target = cardTargets[move.card.index];
                    if (move.entering)
                    {
                        float k = Mathf.Clamp01((time - delays[move.card]) / pop);
                        move.card.group.alpha = Mathf.Lerp(move.fromAlpha, 1f, UIMotion.EaseOutCubic(k));
                        move.card.root.localScale = Vector3.one * Mathf.LerpUnclamped(move.fromScale, scale, UIMotion.EaseOutBack(k, 1.3f));
                        move.card.root.anchoredPosition = target;
                    }
                    else
                    {
                        float k = UIMotion.EaseOutCubic(Mathf.Clamp01(time / glide));
                        move.card.root.anchoredPosition = Vector2.LerpUnclamped(move.from, target, k);
                        move.card.root.localScale = Vector3.one * Mathf.Lerp(move.fromScale, scale, k);
                        move.card.group.alpha = Mathf.Lerp(move.fromAlpha, 1f, k);
                    }
                }
            });
            foreach (var move in moves)
            {
                move.card.root.anchoredPosition = cardTargets[move.card.index];
                move.card.root.localScale = Vector3.one * scale;
                move.card.group.alpha = 1f;
            }
            cardsMotion = null;
        }
    }
}
