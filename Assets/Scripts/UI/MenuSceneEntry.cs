using Memora.Core;
using UnityEngine;

namespace Memora.UI
{
    /// <summary>Explicit handoff from the persistent session, before the new screen's Start.</summary>
    [DisallowMultipleComponent]
    public sealed class MenuSceneEntry : MonoBehaviour
    {
        [SerializeField] private MenuSession sessionPrefab;
        [SerializeField] private MonoBehaviour screen;
        private MenuSession session;

        public IMenuScreen Screen => screen as IMenuScreen;

        private void Start()
        {
            if (session != null) return;
            if (sessionPrefab == null || Screen == null)
            {
                Debug.LogError("A tela requer seu controlador e o prefab de sessão.", this);
                return;
            }
            MenuSession created = Instantiate(sessionPrefab);
            // Opening a secondary scene directly in the Editor starts safely at the menu.
            if (gameObject.scene.name != MenuSession.MainMenuScene)
                created.Loader.TryLoad(MenuSession.MainMenuScene, out _);
            else
                created.BindScreen(this);
        }

        public void Bind(MenuSession source)
        {
            session = source;
            Screen?.Initialize(source);
        }
    }
}
