using System.IO;
using System.Linq;
using Memora.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Memora.Editor
{
    public static class BoardGameplayPreview
    {
        /// <summary>Renders the actual running scene without changing its saved hierarchy.</summary>
        public static void CaptureCurrent(string name, int width = 1920, int height = 1080)
        {
            GameObject root = SceneManager.GetActiveScene().GetRootGameObjects().First(item => item.GetComponent<MenuSceneEntry>() != null);
            Canvas canvas = root.GetComponentInChildren<Canvas>(); Camera camera = root.GetComponentInChildren<Camera>();
            var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera; var oldPlane = canvas.planeDistance;
            float oldScale = canvas.scaleFactor, oldAspect = camera.aspect; var oldTarget = camera.targetTexture; bool oldHdr = camera.allowHDR;
            bool asyncShaders = ShaderUtil.allowAsyncCompilation;
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32); texture.Create();
            Texture2D image = null; RenderTexture oldActive = RenderTexture.active;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                camera.targetTexture = texture; camera.aspect = (float)width / height; camera.allowHDR = false;
                if (camera.GetComponent<UniversalAdditionalCameraData>() == null) camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 5f;
                CanvasScaler scaler = canvas.GetComponent<CanvasScaler>(); Vector2 reference = scaler.referenceResolution;
                canvas.scaleFactor = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(width / reference.x, 2f), Mathf.Log(height / reference.y, 2f), scaler.matchWidthOrHeight));
                Canvas.ForceUpdateCanvases();
                foreach (MenuLayoutFitter fitter in root.GetComponentsInChildren<MenuLayoutFitter>()) fitter.Refresh();
                foreach (LayoutGroup layout in root.GetComponentsInChildren<LayoutGroup>()) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)layout.transform);
                foreach (TMP_Text label in root.GetComponentsInChildren<TMP_Text>()) label.ForceMeshUpdate();
                Canvas.ForceUpdateCanvases();
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
                RenderTexture.active = texture;
                image = new Texture2D(width, height, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
                Directory.CreateDirectory("TestResults/Gameplay/Previews");
                File.WriteAllBytes("TestResults/Gameplay/Previews/" + name + "-" + width + "x" + height + ".png", image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = oldTarget; camera.aspect = oldAspect; camera.allowHDR = oldHdr;
                canvas.renderMode = oldMode; canvas.worldCamera = oldCamera; canvas.planeDistance = oldPlane; canvas.scaleFactor = oldScale;
                RenderTexture.active = oldActive; ShaderUtil.allowAsyncCompilation = asyncShaders;
                if (image != null) Object.DestroyImmediate(image); texture.Release(); Object.DestroyImmediate(texture);
                Canvas.ForceUpdateCanvases(); foreach (MenuLayoutFitter fitter in root.GetComponentsInChildren<MenuLayoutFitter>()) fitter.Refresh();
            }
        }
    }
}
