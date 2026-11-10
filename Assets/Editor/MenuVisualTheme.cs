using UnityEditor;

namespace Memora.Editor
{
    /// <summary>Applies the supplied visual package to the existing menu scenes.</summary>
    public static class MenuVisualTheme
    {
        [MenuItem("Memora/Aplicar identidade visual ilustrada")]
        public static void ApplyAll() => MenuAssetPackageApplier.ApplyAll();
    }
}
