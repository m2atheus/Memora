using System;
using System.Collections;
using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>Small easing toolkit for UI micro-interactions. All timings use unscaled time.</summary>
    public static class UIMotion
    {
        public static float EaseOutCubic(float t) { t = Mathf.Clamp01(t); return 1f - Mathf.Pow(1f - t, 3f); }
        public static float EaseInCubic(float t) { t = Mathf.Clamp01(t); return t * t * t; }
        public static float EaseInOutSine(float t) => -(Mathf.Cos(Mathf.PI * Mathf.Clamp01(t)) - 1f) * .5f;
        /// <summary>Overshoots slightly before settling; <paramref name="overshoot"/> 1.2 is gentle.</summary>
        public static float EaseOutBack(float t, float overshoot = 1.2f)
        {
            t = Mathf.Clamp01(t) - 1f;
            return 1f + (overshoot + 1f) * t * t * t + overshoot * t * t;
        }
        /// <summary>0 → 1 → 0 bump, handy for pulses and hops.</summary>
        public static float Bump(float t) => Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);

        /// <summary>Runs <paramref name="step"/> with a 0..1 progress for <paramref name="seconds"/>.</summary>
        public static IEnumerator Tween(float seconds, Action<float> step, Func<bool> canAdvance = null)
        {
            float elapsed = 0f;
            step(0f);
            while (elapsed < seconds)
            {
                if (canAdvance == null || canAdvance()) elapsed += Time.unscaledDeltaTime;
                step(Mathf.Clamp01(elapsed / seconds));
                yield return null;
            }
            step(1f);
        }

        /// <summary>Brief scale pop used to draw attention to a changed element.</summary>
        public static IEnumerator Pop(Transform target, float amount = .08f, float seconds = .32f)
        {
            if (target == null) yield break;
            yield return Tween(seconds, t => { if (target != null) target.localScale = Vector3.one * (1f + Bump(t) * amount); });
        }
    }
}
