using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Memora.Gameplay
{
    /// <summary>Forwards hover/press from a card's button object so the card owns all of its scale animation.</summary>
    [DisallowMultipleComponent]
    public sealed class CardPointerRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public event Action<bool> HoverChanged;
        public event Action<bool> PressChanged;
        public void OnPointerEnter(PointerEventData data) => HoverChanged?.Invoke(true);
        public void OnPointerExit(PointerEventData data) { HoverChanged?.Invoke(false); PressChanged?.Invoke(false); }
        public void OnPointerDown(PointerEventData data) { if (data.button == PointerEventData.InputButton.Left) PressChanged?.Invoke(true); }
        public void OnPointerUp(PointerEventData data) => PressChanged?.Invoke(false);
        private void OnDisable() { HoverChanged?.Invoke(false); PressChanged?.Invoke(false); }
    }
}
