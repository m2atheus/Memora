using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Memora.UI
{
    /// <summary>
    /// A discreet light on a button while it is hovered or focused: one graphic (e.g. its top gloss) eases from its
    /// resting alpha to a slightly higher one, in unscaled time. Optionally it also owns the button's scale (a small
    /// lift on hover, a small dip while pressed, back smoothly), for buttons that do not use MenuButtonFeedback.
    /// Nothing loops: it only reacts to the pointer and the selection.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ButtonHoverGlow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        private Graphic target;
        private Selectable owner;
        private float rest, lit;
        private bool scales;
        private float hoverScale = 1f, pressScale = 1f, rate = 16f;
        private bool hovered, selected, pressed;

        /// <summary>Light only (the scale stays with another component).</summary>
        public void Configure(Graphic graphic, float restAlpha, float hoverAlpha)
        {
            target = graphic;
            rest = restAlpha;
            lit = hoverAlpha;
            owner = GetComponent<Selectable>();
            Apply(rest);
        }

        /// <summary>
        /// Light and scale: <paramref name="hover"/> while hovered/focused, <paramref name="press"/> while pressed,
        /// each change reaching about 95% of its way in <paramref name="seconds"/>.
        /// </summary>
        public void Configure(Graphic graphic, float restAlpha, float hoverAlpha, float hover, float press, float seconds)
        {
            Configure(graphic, restAlpha, hoverAlpha);
            scales = true;
            hoverScale = hover;
            pressScale = press;
            rate = 3f / Mathf.Max(.02f, seconds);
        }

        private void OnDisable()
        {
            hovered = selected = pressed = false;
            Apply(rest);
            if (scales) transform.localScale = Vector3.one;
        }

        private void Update()
        {
            bool active = owner == null || owner.interactable;
            bool on = (hovered || selected) && active;
            float k = 1f - Mathf.Exp(-rate * Time.unscaledDeltaTime);
            if (target != null) Apply(Mathf.Lerp(target.color.a, on ? lit : rest, k));
            if (!scales) return;
            float goal = !active ? 1f : pressed ? pressScale : on ? hoverScale : 1f;
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * goal, k);
        }

        private void Apply(float alpha)
        {
            if (target == null) return;
            Color color = target.color;
            color.a = alpha;
            target.color = color;
        }

        public void OnPointerEnter(PointerEventData data) => hovered = true;
        public void OnPointerExit(PointerEventData data) { hovered = false; pressed = false; }
        public void OnSelect(BaseEventData data) => selected = true;
        public void OnDeselect(BaseEventData data) { selected = false; pressed = false; }
        public void OnPointerDown(PointerEventData data) => pressed = data.button == PointerEventData.InputButton.Left;
        public void OnPointerUp(PointerEventData data) => pressed = false;
    }
}
