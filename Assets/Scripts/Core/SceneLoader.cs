using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Memora.Core
{
    [DisallowMultipleComponent]
    public sealed class SceneLoader : MonoBehaviour
    {
        [SerializeField] private CanvasGroup transitionOverlay;
        [SerializeField, Min(0f)] private float fadeSeconds = 0.22f;
        public bool IsLoading { get; private set; }
        public event Action<Scene> SceneOpened;
        public event Action<string> LoadFailed;

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => SceneOpened?.Invoke(scene);

        public bool CanLoad(string sceneName) => !string.IsNullOrWhiteSpace(sceneName)
            && Application.CanStreamedLevelBeLoaded(sceneName);

        public bool TryLoad(string sceneName, out string error)
        {
            error = string.Empty;
            if (IsLoading) { error = "Aguarde um instante."; return false; }
            if (!CanLoad(sceneName)) { error = "Esta tela ainda não está disponível."; return false; }
            IsLoading = true;
            StartCoroutine(Load(sceneName));
            return true;
        }

        private IEnumerator Load(string sceneName)
        {
            try
            {
                if (transitionOverlay != null) transitionOverlay.blocksRaycasts = true;
                yield return Fade(1f);
                AsyncOperation operation = null;
                try { operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single); }
                catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException)
                { LoadFailed?.Invoke("Não foi possível abrir a próxima tela. Tente novamente."); }
                if (operation != null)
                    while (!operation.isDone) yield return null;
                yield return Fade(0f);
            }
            finally
            {
                IsLoading = false;
                if (transitionOverlay != null)
                {
                    transitionOverlay.alpha = 0f;
                    transitionOverlay.blocksRaycasts = false;
                }
            }
        }

        private IEnumerator Fade(float target)
        {
            if (transitionOverlay == null) yield break;
            float start = transitionOverlay.alpha;
            float elapsed = 0f;
            while (elapsed < fadeSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = fadeSeconds > 0f ? Mathf.Clamp01(elapsed / fadeSeconds) : 1f;
                transitionOverlay.alpha = Mathf.Lerp(start, target, t * t * (3f - 2f * t));
                yield return null;
            }
            transitionOverlay.alpha = target;
        }
    }
}
