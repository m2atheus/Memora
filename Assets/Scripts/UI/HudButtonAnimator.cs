using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Memora.UI
{
    /// <summary>
    /// Discreet hover/press response of an image button (the HUD "Pausa"): uniform scale only (never width/height, so
    /// the sprite never deforms) and a light overlay that brightens it. Every change is a short EaseOutQuad tween from
    /// the current value in unscaled time, so it also runs while the match is paused and never jumps:
    ///   normal  1.00, light 0      (the original artwork)
    ///   hover   1.04, light 0.14   (0.18 s)
    ///   pressed 0.97, light 0.06   (0.08 s, then back to hover or normal)
    /// The Button's own click is untouched (no delay). A disabled button rests in the normal state; disabling or
    /// destroying the object mid-tween restores it.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    public sealed class HudButtonAnimator : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public const float NormalScale = 1f, HoverScale = 1.04f, PressedScale = .97f;
        public const float HoverLight = .14f, PressedLight = .06f;
        public const float HoverSeconds = .18f, PressSeconds = .08f;

        private Button button;
        private Graphic hoverLight;
        private bool hovered, pressed, wasInteractable = true;
        private float scale = NormalScale, light;
        private float fromScale = NormalScale, toScale = NormalScale, fromLight, toLight;
        private float elapsed, duration;

        /// <summary>Current uniform scale (for checks).</summary>
        public float CurrentScale => scale;
        /// <summary>Opacity of the hover light (for checks).</summary>
        public float CurrentLight => light;

        /// <summary>The overlay that brightens the button on hover (a white silhouette of the same artwork).</summary>
        public void Configure(Graphic light)
        {
            hoverLight = light;
            Apply();
        }

        private void Awake() => button = GetComponent<Button>();

        private void OnEnable() => ResetState();
        private void OnDisable() => ResetState();
        private void OnDestroy() { if (transform != null) transform.localScale = Vector3.one; }

        public void OnPointerEnter(PointerEventData data) { hovered = true; Retarget(); }
        public void OnPointerExit(PointerEventData data) { hovered = false; pressed = false; Retarget(); }
        public void OnPointerDown(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left) return;
            pressed = true; Retarget();
        }
        public void OnPointerUp(PointerEventData data) { pressed = false; Retarget(); }

        private void Update()
        {
            bool interactable = button == null || button.IsInteractable();
            if (interactable != wasInteractable) { wasInteractable = interactable; Retarget(); }
            if (elapsed >= duration) return;
            elapsed += Time.unscaledDeltaTime;
            float t = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
            float eased = 1f - (1f - t) * (1f - t); // EaseOutQuad
            scale = Mathf.LerpUnclamped(fromScale, toScale, eased);
            light = Mathf.LerpUnclamped(fromLight, toLight, eased);
            Apply();
        }

        /// <summary>Starts a tween from the current values to the state's targets (no-op when already there).</summary>
        private void Retarget()
        {
            bool interactable = button == null || button.IsInteractable();
            float targetScale = !interactable ? NormalScale : pressed ? PressedScale : hovered ? HoverScale : NormalScale;
            float targetLight = !interactable ? 0f : pressed ? PressedLight : hovered ? HoverLight : 0f;
            if (Mathf.Approximately(targetScale, toScale) && Mathf.Approximately(targetLight, toLight)) return;
            fromScale = scale; toScale = targetScale;
            fromLight = light; toLight = targetLight;
            duration = pressed ? PressSeconds : HoverSeconds;
            elapsed = 0f;
        }

        private void ResetState()
        {
            hovered = pressed = false;
            scale = fromScale = toScale = NormalScale;
            light = fromLight = toLight = 0f;
            elapsed = duration = 0f;
            Apply();
        }

        private void Apply()
        {
            transform.localScale = new Vector3(scale, scale, 1f);
            if (hoverLight != null)
            {
                Color color = hoverLight.color;
                color.a = light;
                hoverLight.color = color;
                // Fully off when idle: nothing extra is drawn over the artwork.
                hoverLight.enabled = light > .001f;
            }
        }
    }
}
