using System.Collections;
using UnityEngine;

namespace Memora.UI
{
    [DisallowMultipleComponent, RequireComponent(typeof(CanvasGroup))]
    public sealed class MenuEntrance : MonoBehaviour
    {
        private IEnumerator Start()
        {
            CanvasGroup group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
            float elapsed = 0f;
            while (elapsed < 0.35f)
            {
                elapsed += Time.unscaledDeltaTime;
                group.alpha = Mathf.SmoothStep(0f, 1f, elapsed / 0.35f);
                yield return null;
            }
            group.alpha = 1f;
        }
    }
}
