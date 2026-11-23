using System.Collections;
using Memora.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Memora.UI
{
    /// <summary>
    /// Institutional splash shown once when the application starts (scene "InstitutionalSplash", first in the build):
    /// the UFRPE/UAST and LEIA logos side by side on a light cream background, a soft fade in, a short hold and a soft
    /// fade out, then the main menu. The menu scene loads in the background from the first frame and is only
    /// activated once the logos are gone and it is ready, so there is no black frame, no menu behind the logos and no
    /// double load. Every other way to the menu (back from the setup, "Salvar e voltar", the end of a match) loads
    /// "MainMenu" directly and never passes here. All timing uses unscaled time.
    ///
    /// The UI is built by code (Canvas with a CanvasScaler at 1920x1080, CanvasGroup, Images with preserved aspect),
    /// like the rest of the project; sprites, sizes and durations are serialized and editable in the Inspector.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InstitutionalSplash : MonoBehaviour
    {
        [Header("Logos (PNG originais, sem alteração)")]
        [SerializeField] private Sprite ufrpeUastLogo;
        [SerializeField] private Sprite leiaLogo;
        [Tooltip("Altura de cada logo em unidades do Canvas (1920x1080). A largura segue a proporção original.")]
        [SerializeField, Min(1f)] private float ufrpeUastHeight = 420f;
        [SerializeField, Min(1f)] private float leiaHeight = 230f;
        [SerializeField, Min(0f)] private float gap = 150f;
        [Tooltip("Fio vertical discreto entre as duas marcas.")]
        [SerializeField] private bool showDivider = true;

        [Header("Aparência")]
        [SerializeField] private Color background = new Color32(255, 250, 238, 255);
        [SerializeField] private Color dividerColor = new Color32(18, 36, 84, 40);
        [Tooltip("Fração máxima da tela que o conjunto pode ocupar (largura, altura) antes de ser reduzido.")]
        [SerializeField] private Vector2 maxScreenFraction = new Vector2(.86f, .7f);

        [Header("Tempo (segundos, tempo não escalado)")]
        [SerializeField, Min(0f)] private float fadeInSeconds = .6f;
        [SerializeField, Min(0f)] private float holdSeconds = 2f;
        [SerializeField, Min(0f)] private float fadeOutSeconds = .5f;

        [Header("Próxima cena")]
        [SerializeField] private string nextScene = MenuSession.MainMenuScene;

        /// <summary>True once the splash has run in this application session (it never runs twice).</summary>
        public static bool HasShown { get; private set; }

        private CanvasGroup logos;
        private RectTransform canvasRect, group;
        private Vector2 groupSize;

        /// <summary>Opacity of the logos right now (0..1), for checks.</summary>
        public float LogoAlpha => logos != null ? logos.alpha : 0f;

        private void Awake()
        {
            if (HasShown)
            {
                // Never shown twice: if this scene is ever opened again, go straight on.
                LoadNextNow();
                enabled = false;
                return;
            }
            HasShown = true;
            Camera camera = Camera.main;
            if (camera != null) { camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = background; }
            Build();
        }

        private void Start()
        {
            if (enabled) StartCoroutine(Run());
        }

        private void LateUpdate() => Fit();

        // =====================================================================================================
        // Build
        // =====================================================================================================

        private void Build()
        {
            var canvasObject = new GameObject("SplashCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
            canvasRect = (RectTransform)canvasObject.transform;

            // Uniform cream background over the whole screen (the camera clears to the same colour).
            Image back = NewImage("Background", canvasRect, null, background);
            Stretch(back.rectTransform);

            // The two logos, side by side, centred together; each keeps its own proportions.
            group = NewRect("Logos", canvasRect);
            group.anchorMin = group.anchorMax = group.pivot = new Vector2(.5f, .5f);
            logos = group.gameObject.AddComponent<CanvasGroup>();
            logos.alpha = 0f;
            logos.interactable = logos.blocksRaycasts = false;

            Vector2 left = LogoSize(ufrpeUastLogo, ufrpeUastHeight), right = LogoSize(leiaLogo, leiaHeight);
            groupSize = new Vector2(left.x + gap + right.x, Mathf.Max(left.y, right.y));
            group.sizeDelta = groupSize;
            float x0 = -groupSize.x * .5f;
            AddLogo("UfrpeUast", ufrpeUastLogo, left, new Vector2(x0 + left.x * .5f, 0f));
            AddLogo("Leia", leiaLogo, right, new Vector2(x0 + left.x + gap + right.x * .5f, 0f));
            if (showDivider && gap > 0f)
            {
                Image divider = NewImage("Divider", group, null, dividerColor);
                divider.rectTransform.anchorMin = divider.rectTransform.anchorMax = new Vector2(.5f, .5f);
                divider.rectTransform.sizeDelta = new Vector2(2f, Mathf.Min(left.y, right.y * 1.15f));
                divider.rectTransform.anchoredPosition = new Vector2(x0 + left.x + gap * .5f, 0f);
            }
            Fit();
        }

        private static Vector2 LogoSize(Sprite sprite, float height)
            => sprite == null ? Vector2.zero : new Vector2(height * sprite.rect.width / sprite.rect.height, height);

        private void AddLogo(string name, Sprite sprite, Vector2 size, Vector2 position)
        {
            if (sprite == null) { Debug.LogWarning("Splash institucional: logo \"" + name + "\" não atribuída.", this); return; }
            Image image = NewImage(name, group, sprite, Color.white);
            image.preserveAspect = true;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        /// <summary>Keeps the pair inside the safe area on any aspect ratio (only ever shrinks, uniformly).</summary>
        private void Fit()
        {
            if (group == null || canvasRect == null || groupSize.x <= 0f || groupSize.y <= 0f) return;
            Rect area = canvasRect.rect;
            if (area.width <= 0f || area.height <= 0f) return;
            float scale = Mathf.Min(1f, area.width * maxScreenFraction.x / groupSize.x, area.height * maxScreenFraction.y / groupSize.y);
            group.localScale = new Vector3(scale, scale, 1f);
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
        {
            Image image = NewRect(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        // =====================================================================================================
        // Sequence
        // =====================================================================================================

        private IEnumerator Run()
        {
            // The menu loads in the background, held until the splash is over.
            AsyncOperation loading = StartLoading();
            // One frame on the plain background first, so the fade never starts inside the start-up hitch.
            yield return null;
            yield return Fade(0f, 1f, fadeInSeconds);
            for (float elapsed = 0f; elapsed < holdSeconds; elapsed += Time.unscaledDeltaTime) yield return null;
            yield return Fade(1f, 0f, fadeOutSeconds);
            if (loading == null) { LoadNextNow(); yield break; }
            // Activation needs the scene fully loaded (progress stops at 0.9 while activation is held).
            while (loading.progress < .9f) yield return null;
            loading.allowSceneActivation = true;
        }

        private AsyncOperation StartLoading()
        {
            if (!Application.CanStreamedLevelBeLoaded(nextScene))
            {
                Debug.LogError("Splash institucional: a cena \"" + nextScene + "\" não está no build; usando a próxima cena da lista.", this);
                return null;
            }
            AsyncOperation operation = SceneManager.LoadSceneAsync(nextScene, LoadSceneMode.Single);
            if (operation != null) operation.allowSceneActivation = false;
            return operation;
        }

        /// <summary>Fallback (never stuck here): the configured scene, else the next scene in the build order.</summary>
        private void LoadNextNow()
        {
            if (Application.CanStreamedLevelBeLoaded(nextScene)) { SceneManager.LoadScene(nextScene); return; }
            int next = SceneManager.GetActiveScene().buildIndex + 1;
            if (next > 0 && next < SceneManager.sceneCountInBuildSettings) SceneManager.LoadScene(next);
        }

        private IEnumerator Fade(float from, float to, float seconds)
        {
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                float t = Mathf.Clamp01(elapsed / seconds);
                logos.alpha = Mathf.Lerp(from, to, t * t * (3f - 2f * t));
                yield return null;
            }
            logos.alpha = to;
        }
    }
}
