using System;
using Memora.Core;
using Memora.Models;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    public sealed class MemoryCardUI : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private RectTransform visual;
        [SerializeField] private Image surface;
        [SerializeField] private Image symbol;
        [SerializeField] private TMP_Text caption;
        private CardModel model;
        private GameManager game;
        private float flipTime;
        private bool displayedFace;
        private float pulseTime;
        private bool wasMatched;
        public int Index { get; private set; }
        public bool IsAnimating => flipTime > 0f;
        public event Action<int> Clicked;

        private void Awake() => button.onClick.AddListener(() => Clicked?.Invoke(Index));
        public void Bind(CardModel source, int index, GameManager owner)
        {
            if (model != null) model.Changed -= Changed;
            model = source;
            game = owner;
            Index = index;
            flipTime = pulseTime = 0f;
            wasMatched = false;
            displayedFace = model.IsFaceUp;
            model.Changed += Changed;
            visual.localScale = Vector3.one;
            Paint();
        }
        private void Changed()
        {
            if (displayedFace != model.IsFaceUp) flipTime = .2f;
            if (model.IsMatched && !wasMatched) { pulseTime = .45f; wasMatched = true; }
            if (displayedFace == model.IsFaceUp) Paint();
            button.interactable = !model.IsMatched;
        }
        private void Update()
        {
            if (game == null || !game.IsPlaying || model == null) return;
            float scale = 1f;
            if (pulseTime > 0f) { pulseTime -= Time.unscaledDeltaTime; scale += Mathf.Sin(Mathf.Clamp01(pulseTime / .45f) * Mathf.PI) * .055f; }
            float x = 1f;
            if (flipTime > 0f)
            {
                flipTime = Mathf.Max(0f, flipTime - Time.unscaledDeltaTime);
                x = Mathf.Max(.04f, Mathf.Abs(1f - 2f * flipTime / .2f));
                if (flipTime <= .1f) { displayedFace = model.IsFaceUp; Paint(); }
            }
            visual.localScale = new Vector3(x * scale, scale, 1f);
        }
        private void Paint()
        {
            symbol.gameObject.SetActive(displayedFace);
            symbol.sprite = model.Data.Image;
            caption.text = displayedFace ? model.Data.DisplayName : "?";
            caption.fontSize = caption.fontSizeMax = displayedFace ? 23f : 76f;
            caption.fontSizeMin = displayedFace ? 19f : 70f;
            caption.rectTransform.anchoredPosition = new Vector2(0f, displayedFace ? -71f : 0f);
            caption.rectTransform.sizeDelta = new Vector2(172f, displayedFace ? 52f : 120f);
            caption.color = displayedFace ? new Color32(36, 70, 108, 255) : Color.white;
            surface.color = !displayedFace ? new Color32(31, 111, 202, 255)
                : model.IsMatched ? new Color32(210, 242, 209, 255) : Color.white;
            button.interactable = !model.IsMatched;
        }
        private void OnDestroy() { if (model != null) model.Changed -= Changed; }
    }
}
