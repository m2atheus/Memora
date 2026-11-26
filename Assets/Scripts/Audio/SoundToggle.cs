using Memora.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Audio
{
    /// <summary>
    /// Round "Som" button (main menu and pause menu): a white disc with a blue rim and a loudspeaker that shows waves
    /// with the sound on and a small cross with it off.
    /// ALTERADO: um clique abre (ou fecha) o painel de som (<see cref="SoundPanel"/>) com o volume e o mute da Música e
    /// dos Efeitos; o ícone mostra "sem som" quando nenhum dos dois canais se ouve. Every speaker button on screen
    /// follows it. Hover and press as the other round buttons.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SoundToggle : MonoBehaviour
    {
        public const string ObjectName = "SoundToggleButton";
        // ALTERADO: private → internal, para o painel de som usar as mesmas cores.
        internal static readonly Color Rim = new Color32(52, 120, 222, 255);
        internal static readonly Color Face = new Color32(250, 252, 255, 255);
        internal static readonly Color Ink = new Color32(31, 78, 170, 255);
        internal static readonly Color MutedInk = new Color32(120, 134, 160, 255);
        internal static readonly Color Shade = new Color32(16, 43, 100, 255);

        private Button button;
        private Image icon;
        private SoundPanel panel;   // NOVO

        public Button Button => button;
        public bool ShowsMuted => icon != null && icon.sprite == SetupSprites.SpeakerOff;
        // NOVO: o painel de som aberto por este botão (null se fechado).
        public SoundPanel Panel => panel != null ? panel : null;
        public bool PanelOpen => panel != null;

        /// <summary>Builds the button under <paramref name="parent"/> (size in the parent's units); the caller places it.</summary>
        public static SoundToggle Create(Transform parent, float size)
        {
            var root = new GameObject(ObjectName, typeof(RectTransform));
            var rect = (RectTransform)root.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(size, size);

            Image shadow = Layer("Shadow", rect, SetupSprites.Disc, new Color(Shade.r, Shade.g, Shade.b, .28f), 0f);
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -size * .06f);
            Layer("Rim", rect, SetupSprites.Disc, Rim, 0f);
            Image face = Layer("Face", rect, SetupSprites.Disc, Face, size * .085f);
            face.raycastTarget = true;
            Image light = Layer("HoverLight", rect, SetupSprites.Disc, new Color(.55f, .78f, 1f, 0f), size * .085f);

            var toggle = root.AddComponent<SoundToggle>();
            toggle.icon = Layer("Icon", rect, SetupSprites.Speaker, Ink, size * .24f);
            toggle.button = root.AddComponent<Button>();
            toggle.button.targetGraphic = face;
            toggle.button.transition = Selectable.Transition.None;
            toggle.button.onClick.AddListener(toggle.TogglePanel);   // ALTERADO: antes "toggle.Switch" (mute geral)
            root.AddComponent<ButtonHoverGlow>().Configure(light, 0f, .22f, 1.06f, .94f, .18f);
            toggle.Refresh(MemoraAudio.Muted);
            return toggle;
        }

        // ALTERADO: private → internal (o painel de som desenha os botões de mute do mesmo jeito).
        internal static Image Layer(string name, RectTransform parent, Sprite sprite, Color color, float inset)
        {
            var child = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)child.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            Image image = child.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private void OnEnable()
        {
            MemoraAudio.MutedChanged += Refresh;
            Refresh(MemoraAudio.Muted);
        }

        private void OnDisable()
        {
            MemoraAudio.MutedChanged -= Refresh;
            ClosePanel();   // NOVO: o menu de pausa fechou (ou a cena saiu): o painel vai junto.
        }

        // NOVO: abre o painel de som perto do botão; outro clique (ou um clique fora dele) fecha.
        public void TogglePanel()
        {
            if (panel != null) ClosePanel();
            else
            {
                panel = SoundPanel.Open(this);
                if (panel != null) MemoraAudio.Play(Sfx.UiClick);
            }
            if (isActiveAndEnabled) StartCoroutine(Memora.Gameplay.UIMotion.Pop(icon.transform, .14f, .25f));
        }

        // NOVO
        public void ClosePanel()
        {
            if (panel != null) panel.Close();
            panel = null;
        }

        /// <summary>Sound on/off. Turning it on answers with a click, so the change is heard.</summary>
        // Mantido: muta/desmuta os dois canais de uma vez (os volumes ficam guardados). O botão agora abre o painel.
        public void Switch()
        {
            bool mute = !MemoraAudio.Muted;
            MemoraAudio.Muted = mute;
            if (!mute) MemoraAudio.Play(Sfx.UiClick);
            if (isActiveAndEnabled) StartCoroutine(Memora.Gameplay.UIMotion.Pop(icon.transform, .14f, .25f));
        }

        private void Refresh(bool muted)
        {
            if (icon == null) return;
            icon.sprite = muted ? SetupSprites.SpeakerOff : SetupSprites.Speaker;
            icon.color = muted ? MutedInk : Ink;
        }
    }
}
