using Memora.Gameplay;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Memora.Audio
{
    /// <summary>
    /// NOVO: painel "Som" aberto pelo botão de alto-falante (<see cref="SoundToggle"/>), no menu principal e na pausa.
    /// Uma linha por canal — Música e Efeitos — com o botão de mute (ícone), o slider de 0 a 1 e a porcentagem. O volume
    /// muda enquanto o jogador arrasta; mexer no slider de Efeitos toca um som curto de teste (da pasta SFX).
    /// Construído por código, como o resto da interface; fica por cima de tudo (Canvas próprio) e fecha com um clique
    /// fora dele, no alto-falante de novo, ou quando o botão some (pausa fechada, troca de cena).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SoundPanel : MonoBehaviour, IPointerClickHandler
    {
        public const string ObjectName = "SoundPanel";
        /// <summary>Som de teste do slider de Efeitos (Assets/Audio/SFX/CardFlip.wav) e o intervalo entre dois testes.</summary>
        public const Sfx PreviewSound = Sfx.CardFlip;
        private const float PreviewGap = .12f;
        private const int SortingOrder = 500;
        private const float Width = 640f, Height = 290f, Radius = 30f, Edge = 5f, Gap = 14f, Margin = 16f;
        private const float RowHeight = 72f, MuteSize = 64f, SliderWidth = 240f, SliderHeight = 40f;
        private static readonly Color Track = new Color32(214, 228, 248, 255);

        private sealed class Row
        {
            public SoundChannel Channel;
            public Button Mute;
            public Image Icon;
            public Slider Slider;
            public Image Fill;
            public TMP_Text Percent;
        }

        private readonly Row[] rows = new Row[2];
        private SoundToggle owner;
        private RectTransform card;
        private float nextPreview;

        // ---- Para os testes e para quem quiser ler o estado da tela ----
        public Slider SliderOf(SoundChannel channel) => rows[(int)channel].Slider;
        public Button MuteButtonOf(SoundChannel channel) => rows[(int)channel].Mute;
        public string PercentOf(SoundChannel channel) => rows[(int)channel].Percent.text;
        /// <summary>O ícone da linha mostra "mutado" (canal mutado ou com o slider em 0).</summary>
        public bool ShowsMuted(SoundChannel channel) => rows[(int)channel].Icon.sprite == SetupSprites.SpeakerOff;

        /// <summary>Abre o painel sobre o Canvas do botão, logo abaixo dele (ou acima, se não couber).</summary>
        public static SoundPanel Open(SoundToggle owner)
        {
            Canvas parentCanvas = owner != null ? owner.GetComponentInParent<Canvas>() : null;
            if (parentCanvas == null) return null;
            Canvas canvas = parentCanvas.rootCanvas;
            TMP_Text sample = canvas.GetComponentInChildren<TMP_Text>(true);
            TMP_FontAsset font = sample != null && sample.font != null ? sample.font : TMP_Settings.defaultFontAsset;

            // Camada cheia, com Canvas próprio por cima de qualquer painel (pausa, diálogos).
            var root = new GameObject(ObjectName, typeof(RectTransform));
            var rootRect = (RectTransform)root.transform;
            rootRect.SetParent(canvas.transform, false);
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = rootRect.offsetMax = Vector2.zero;
            rootRect.SetAsLastSibling();
            var layer = root.AddComponent<Canvas>();
            layer.overrideSorting = true;
            layer.sortingOrder = SortingOrder;
            root.AddComponent<GraphicRaycaster>();
            var panel = root.AddComponent<SoundPanel>();
            panel.owner = owner;

            // Clique fora do cartão: fecha (OnPointerClick; não é um Button, para não ganhar som de clique/hover).
            Image blocker = root.AddComponent<Image>();
            blocker.color = new Color(0f, 0f, 0f, 0f);

            panel.card = panel.BuildCard(rootRect, font);
            panel.Place(rootRect, (RectTransform)owner.transform);
            for (int i = 0; i < panel.rows.Length; i++) panel.rows[i] = panel.BuildRow((SoundChannel)i, font);
            panel.Refresh();
            panel.StartCoroutine(UIMotion.Pop(panel.card, .05f, .22f));
            return panel;
        }

        public void Close()
        {
            if (this != null && gameObject != null) Destroy(gameObject);
        }

        // A tela pode mudar de tamanho com o painel aberto (janela, rotação): ele continua junto do botão e dentro dela.
        private void LateUpdate() => Replace();
        private void OnRectTransformDimensionsChange() => Replace();

        private void Replace()
        {
            if (owner != null && card != null) Place((RectTransform)transform, (RectTransform)owner.transform);
        }

        private void OnEnable() => MemoraAudio.SettingsChanged += Refresh;
        private void OnDisable() => MemoraAudio.SettingsChanged -= Refresh;

        /// <summary>Clique na camada atrás do cartão (não num item do cartão, cujo clique também sobe até aqui): fecha.</summary>
        public void OnPointerClick(PointerEventData data)
        {
            if (data.pointerPressRaycast.gameObject != gameObject) return;
            if (owner != null) owner.ClosePanel();
            else Close();
        }

        // ---------------------------------------------------------------------------------------------------------
        // Interação
        // ---------------------------------------------------------------------------------------------------------

        private void OnSlide(SoundChannel channel, float value)
        {
            // Em tempo real; um canal mutado desmuta ao mexer no slider (regra em ChannelSettings).
            MemoraAudio.SetVolume(channel, value);
            if (channel == SoundChannel.Effects && Time.unscaledTime >= nextPreview)
            {
                nextPreview = Time.unscaledTime + PreviewGap;
                MemoraAudio.Play(PreviewSound);
            }
        }

        private void OnMute(Row row)
        {
            // Desmutar com o slider em 0 volta a 50%; o clique do botão (UISoundHook) vem depois, já com o som de volta.
            MemoraAudio.ToggleMuted(row.Channel);
            if (isActiveAndEnabled) StartCoroutine(UIMotion.Pop(row.Icon.transform, .14f, .25f));
        }

        /// <summary>Mostra o estado de cada canal (sem disparar os sliders de novo).</summary>
        private void Refresh()
        {
            foreach (Row row in rows)
            {
                if (row == null) continue;
                float volume = MemoraAudio.Volume(row.Channel);
                bool silent = MemoraAudio.IsSilent(row.Channel);
                row.Slider.SetValueWithoutNotify(volume);
                row.Percent.text = Mathf.RoundToInt(volume * 100f) + "%";
                row.Icon.sprite = silent ? SetupSprites.SpeakerOff : SetupSprites.Speaker;
                row.Icon.color = silent ? SoundToggle.MutedInk : SoundToggle.Ink;
                row.Fill.color = silent ? SoundToggle.MutedInk : SoundToggle.Rim;
                row.Percent.color = silent ? SoundToggle.MutedInk : SoundToggle.Ink;
            }
        }

        // ---------------------------------------------------------------------------------------------------------
        // Construção
        // ---------------------------------------------------------------------------------------------------------

        private RectTransform BuildCard(RectTransform parent, TMP_FontAsset font)
        {
            RectTransform rect = NewRect("Card", parent, Vector2.zero, new Vector2(Width, Height));
            Image shadow = Rounded("Shadow", rect, new Color(SoundToggle.Shade.r, SoundToggle.Shade.g, SoundToggle.Shade.b, .28f), 0f, Radius);
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -7f);
            Rounded("Rim", rect, SoundToggle.Rim, 0f, Radius);
            Image face = Rounded("Face", rect, SoundToggle.Face, Edge, Radius - Edge);
            face.raycastTarget = true;   // cliques no cartão não chegam à camada que fecha
            TMP_Text title = Label("Title", rect, new Vector2(0f, Height * .5f - 46f), new Vector2(Width - 60f, 52f), "Som", font, 36f, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            return rect;
        }

        private Row BuildRow(SoundChannel channel, TMP_FontAsset font)
        {
            string key = channel == SoundChannel.Music ? "Music" : "Effects";
            float y = channel == SoundChannel.Music ? 20f : 20f - RowHeight - 26f;
            RectTransform line = NewRect(key + "Row", card, new Vector2(0f, y), new Vector2(Width - 40f, RowHeight));
            var row = new Row { Channel = channel };

            // Botão de mute: disco com aro azul e o alto-falante, como o botão principal.
            RectTransform mute = NewRect(key + "MuteButton", line, new Vector2(-Width * .5f + 20f + 20f + MuteSize * .5f, 0f), new Vector2(MuteSize, MuteSize));
            Image shade = SoundToggle.Layer("Shadow", mute, SetupSprites.Disc, new Color(SoundToggle.Shade.r, SoundToggle.Shade.g, SoundToggle.Shade.b, .22f), 0f);
            shade.rectTransform.anchoredPosition = new Vector2(0f, -3f);
            SoundToggle.Layer("Rim", mute, SetupSprites.Disc, SoundToggle.Rim, 0f);
            Image face = SoundToggle.Layer("Face", mute, SetupSprites.Disc, SoundToggle.Face, MuteSize * .085f);
            face.raycastTarget = true;
            Image light = SoundToggle.Layer("HoverLight", mute, SetupSprites.Disc, new Color(.55f, .78f, 1f, 0f), MuteSize * .085f);
            row.Icon = SoundToggle.Layer("Icon", mute, SetupSprites.Speaker, SoundToggle.Ink, MuteSize * .24f);
            row.Mute = mute.gameObject.AddComponent<Button>();
            row.Mute.targetGraphic = face;
            row.Mute.transition = Selectable.Transition.None;
            row.Mute.onClick.AddListener(() => OnMute(row));
            mute.gameObject.AddComponent<ButtonHoverGlow>().Configure(light, 0f, .22f, 1.06f, .94f, .18f);
            // Depois do listener acima: o clique soa já com o novo estado (mudo = sem clique).
            mute.gameObject.AddComponent<UISoundHook>();

            float labelLeft = mute.anchoredPosition.x + MuteSize * .5f + 18f;
            Label(key + "Label", line, new Vector2(labelLeft + 70f, 0f), new Vector2(140f, RowHeight),
                channel == SoundChannel.Music ? "Música" : "Efeitos", font, 28f, TextAlignmentOptions.MidlineLeft);

            float sliderX = labelLeft + 140f + 12f + SliderWidth * .5f;
            row.Slider = BuildSlider(key + "Slider", line, new Vector2(sliderX, 0f), out row.Fill);
            row.Slider.onValueChanged.AddListener(value => OnSlide(channel, value));

            row.Percent = Label(key + "Percent", line, new Vector2(sliderX + SliderWidth * .5f + 14f + 45f, 0f), new Vector2(90f, RowHeight),
                "100%", font, 26f, TextAlignmentOptions.MidlineRight);
            return row;
        }

        /// <summary>Slider de 0 a 1: trilho claro, preenchimento azul (cinza quando mudo) e puxador redondo.</summary>
        private static Slider BuildSlider(string name, RectTransform parent, Vector2 position, out Image fill)
        {
            RectTransform rect = NewRect(name, parent, position, new Vector2(SliderWidth, SliderHeight));
            float handle = SliderHeight * .85f, bar = 14f;

            Image track = Rounded("Background", rect, Track, 0f, bar * .5f);
            Stretch(track.rectTransform, 0f, 0f, bar);
            track.raycastTarget = true;   // clicar no trilho também move o puxador

            RectTransform fillArea = NewRect("Fill Area", rect, Vector2.zero, Vector2.zero);
            Stretch(fillArea, 0f, 0f, bar);
            fill = Rounded("Fill", fillArea, SoundToggle.Rim, 0f, bar * .5f);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;

            RectTransform slideArea = NewRect("Handle Slide Area", rect, Vector2.zero, Vector2.zero);
            Stretch(slideArea, handle * .5f, handle * .5f, SliderHeight);
            RectTransform knob = NewRect("Handle", slideArea, Vector2.zero, new Vector2(handle, 0f));
            knob.anchorMin = new Vector2(0f, 0f);
            knob.anchorMax = new Vector2(0f, 1f);
            Image knobRim = SoundToggle.Layer("Rim", knob, SetupSprites.Disc, SoundToggle.Rim, 0f);
            knobRim.raycastTarget = true;
            SoundToggle.Layer("Face", knob, SetupSprites.Disc, SoundToggle.Face, handle * .16f);

            Slider slider = rect.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = knob;
            slider.targetGraphic = knobRim;
            slider.transition = Selectable.Transition.None;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            return slider;
        }

        /// <summary>Abaixo do botão, centrado nele e dentro da tela; acima, se não couber embaixo.</summary>
        private void Place(RectTransform root, RectTransform button)
        {
            var corners = new Vector3[4];
            button.GetWorldCorners(corners);
            Vector2 bottom = root.InverseTransformPoint((corners[0] + corners[3]) * .5f);
            Vector2 top = root.InverseTransformPoint((corners[1] + corners[2]) * .5f);
            Rect area = root.rect;
            float x = Mathf.Clamp(bottom.x, area.xMin + Margin + Width * .5f, area.xMax - Margin - Width * .5f);
            float y = bottom.y - Gap - Height * .5f;
            if (y - Height * .5f < area.yMin + Margin) y = top.y + Gap + Height * .5f;
            card.anchoredPosition = new Vector2(x, Mathf.Clamp(y, area.yMin + Margin + Height * .5f, area.yMax - Margin - Height * .5f));
        }

        private static RectTransform NewRect(string name, RectTransform parent, Vector2 position, Vector2 size)
        {
            var child = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)child.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>Ocupa a largura do pai, com <paramref name="height"/> de altura no meio.</summary>
        private static void Stretch(RectTransform rect, float left, float right, float height)
        {
            rect.anchorMin = new Vector2(0f, .5f);
            rect.anchorMax = new Vector2(1f, .5f);
            rect.offsetMin = new Vector2(left, -height * .5f);
            rect.offsetMax = new Vector2(-right, height * .5f);
        }

        private static Image Rounded(string name, RectTransform parent, Color color, float inset, float radius)
        {
            Image image = SoundToggle.Layer(name, parent, CelebrationSprites.Rounded, color, inset);
            image.type = Image.Type.Sliced;
            image.preserveAspect = false;
            image.pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(Mathf.Max(1f, radius));
            return image;
        }

        private static TMP_Text Label(string name, RectTransform parent, Vector2 position, Vector2 size, string text, TMP_FontAsset font, float fontSize, TextAlignmentOptions alignment)
        {
            RectTransform rect = NewRect(name, parent, position, size);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.text = text;
            label.fontSize = fontSize;
            label.color = SoundToggle.Ink;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }
    }
}
