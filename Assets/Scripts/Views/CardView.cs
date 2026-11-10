using System;
using Memora.Models;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Memora.Views
{
    [DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
    public sealed class CardView : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Sprite backSprite;
        private CardModel model;

        public event Action<CardView> Clicked;

        private void Awake()
        {
            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();
        }

        private void OnEnable()
        {
            if (model != null)
                model.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (model != null)
                model.Changed -= Refresh;
        }

        public void Bind(CardModel card)
        {
            if (model != null)
                model.Changed -= Refresh;
            model = card;
            if (isActiveAndEnabled && model != null)
                model.Changed += Refresh;
            Refresh();
        }

        private void Refresh()
        {
            if (spriteRenderer != null)
                spriteRenderer.sprite = model != null && model.IsFaceUp ? model.Data.Image : backSprite;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (isActiveAndEnabled && eventData.button == PointerEventData.InputButton.Left)
                Clicked?.Invoke(this);
        }
    }
}
