using System.Collections;
using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>
    /// Fades a modal's dimmed background and pops its panel in/out. Input is blocked as soon as a hide starts,
    /// so a closing modal can never receive clicks. The panel follows the content scale of the layout fitter,
    /// keeping proportions on every aspect ratio.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(CanvasGroup))]
    public sealed class ModalAnimator : MonoBehaviour
    {
        [SerializeField] private RectTransform panel;
        [SerializeField] private Transform scaleSource;
        [SerializeField, Range(.1f, .5f)] private float seconds = .24f;
        private CanvasGroup group;
        private Coroutine running;
        private Vector2 basePosition;
        private float popScale = 1f;
        private bool configured;
        public bool IsShown { get; private set; }

        public void Configure(RectTransform modalPanel, Transform contentScale, float duration)
        {
            panel = modalPanel;
            scaleSource = contentScale;
            seconds = duration;
            basePosition = panel != null ? panel.anchoredPosition : Vector2.zero;
            configured = true;
            Group.alpha = gameObject.activeSelf ? 1f : 0f;
        }

        /// <summary>The panel's resting position (before content scaling).</summary>
        public void SetBasePosition(Vector2 position) { basePosition = position; ApplyPanel(); }

        private CanvasGroup Group => group != null ? group : group = GetComponent<CanvasGroup>();

        public void Show()
        {
            EnsureConfigured();
            IsShown = true;
            gameObject.SetActive(true);
            Group.interactable = Group.blocksRaycasts = true;
            Run(Animate(true));
        }

        public void Hide()
        {
            EnsureConfigured();
            IsShown = false;
            Group.interactable = Group.blocksRaycasts = false;
            if (!gameObject.activeInHierarchy) { gameObject.SetActive(false); return; }
            Run(Animate(false));
        }

        /// <summary>
        /// Takes a shown modal out of focus while another modal (pause) is on top: it fades away without losing its
        /// state and comes back on resume. No effect on hidden modals.
        /// </summary>
        public void SetSuspended(bool suspended)
        {
            EnsureConfigured();
            if (!IsShown || !gameObject.activeInHierarchy) return;
            Group.interactable = Group.blocksRaycasts = !suspended;
            Run(Fade(suspended ? 0f : 1f, suspended ? .97f : 1f));
        }

        private IEnumerator Fade(float alpha, float scale)
        {
            float startAlpha = Group.alpha, startScale = popScale, duration = seconds * .8f;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float t = UIMotion.EaseOutCubic(elapsed / duration);
                Group.alpha = Mathf.Lerp(startAlpha, alpha, t);
                popScale = Mathf.Lerp(startScale, scale, t);
                ApplyPanel();
                yield return null;
            }
            Group.alpha = alpha; popScale = scale; ApplyPanel();
            running = null;
        }

        private void EnsureConfigured()
        {
            if (configured) return;
            Configure(panel, scaleSource, seconds);
        }

        private void Run(IEnumerator routine)
        {
            if (running != null) StopCoroutine(running);
            running = isActiveAndEnabled ? StartCoroutine(routine) : null;
        }

        private IEnumerator Animate(bool showing)
        {
            float startAlpha = Group.alpha;
            float startScale = popScale;
            float targetScale = showing ? 1f : .94f;
            float duration = showing ? seconds : seconds * .7f;
            if (showing && startAlpha <= .01f) startScale = .88f;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float t = elapsed / duration;
                Group.alpha = Mathf.Lerp(startAlpha, showing ? 1f : 0f, showing ? UIMotion.EaseOutCubic(t) : UIMotion.EaseInCubic(t));
                popScale = Mathf.LerpUnclamped(startScale, targetScale, showing ? UIMotion.EaseOutBack(t) : UIMotion.EaseInCubic(t));
                ApplyPanel();
                yield return null;
            }
            Group.alpha = showing ? 1f : 0f;
            popScale = showing ? 1f : targetScale;
            ApplyPanel();
            running = null;
            if (!showing) gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (running == null) ApplyPanel();
        }

        private void ApplyPanel()
        {
            if (panel == null) return;
            float content = scaleSource != null ? scaleSource.localScale.x : 1f;
            panel.localScale = Vector3.one * (content * popScale);
            panel.anchoredPosition = basePosition * content;
        }
    }
}
