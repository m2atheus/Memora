using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Memora.UI
{
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    public sealed class MenuButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        private Button button;
        private bool hovered, selected, pressed;
        private void Awake() => button = GetComponent<Button>();
        private void OnDisable() { hovered = selected = pressed = false; transform.localScale = Vector3.one; }
        private void Update()
        {
            // Gentle lift on hover/focus and a soft press; disabled buttons stay still.
            float target = button != null && button.interactable ? (pressed ? 0.96f : hovered || selected ? 1.04f : 1f) : 1f;
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * target, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
        }
        public void OnPointerEnter(PointerEventData data) => hovered = true;
        public void OnPointerExit(PointerEventData data) { hovered = false; pressed = false; }
        public void OnPointerDown(PointerEventData data) => pressed = data.button == PointerEventData.InputButton.Left;
        public void OnPointerUp(PointerEventData data) => pressed = false;
        public void OnSelect(BaseEventData data) => selected = true;
        public void OnDeselect(BaseEventData data) { selected = false; pressed = false; }
    }
}
