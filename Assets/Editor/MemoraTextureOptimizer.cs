using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Memora.Editor
{
    /// <summary>
    /// Android memory of the big illustrated sets. Every card of the three banks is loaded with the board scene (the
    /// banks are ScriptableObjects referenced by it), and the project imports them uncompressed (RGBA32, 32 bits per
    /// pixel). On Android this adds an ASTC 4x4 override (8 bits per pixel, the highest-quality ASTC block) to the cards,
    /// characters, board and backgrounds only. The default (PC/Editor) settings stay "Uncompressed", as the card banks
    /// require; buttons, labels and logos are not touched. <see cref="VerifyAstc"/> measures the loss on every file.
    /// </summary>
    public static class MemoraTextureOptimizer
    {
        public static readonly string[] AndroidAstcFolders =
        {
            "Assets/Art/Gameplay/Cards/Conexoes/Cartas",
            "Assets/Art/Gameplay/Cards/Educativas/Cartas",
            "Assets/Art/Gameplay/Cards/Educativas/Ilustracoes",
            "Assets/Art/Gameplay/Cards/Perguntas/Ilustracoes",
            "Assets/Art/Gameplay/Characters",
            "Assets/Art/Gameplay/Board",
            "Assets/Art/UI/MenuPrincipal/06_fundo"
        };

        public const TextureImporterFormat AndroidFormat = TextureImporterFormat.ASTC_4x4;

        /// <summary>Texture files of the folders above (PNG, not recursive into "Originais").</summary>
        public static List<string> Targets()
        {
            var paths = new List<string>();
            foreach (string folder in AndroidAstcFolders)
                if (Directory.Exists(folder))
                    paths.AddRange(Directory.GetFiles(folder, "*.png", SearchOption.TopDirectoryOnly).Select(path => path.Replace('\\', '/')));
            paths.Sort(StringComparer.Ordinal);
            return paths;
        }

        [MenuItem("Memora/Otimizar texturas para Android (ASTC 4x4)")]
        public static void ApplyFromMenu() => Debug.Log("MEMORA: " + ApplyAndroidCompression() + " texturas configuradas para Android.");

        /// <summary>Adds the Android override where it is missing; returns how many importers changed.</summary>
        public static int ApplyAndroidCompression()
        {
            int changed = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string path in Targets())
                {
                    if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
                    TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
                    if (android.overridden && android.format == AndroidFormat && android.maxTextureSize == importer.maxTextureSize) continue;
                    android.overridden = true;
                    android.format = AndroidFormat;
                    android.maxTextureSize = importer.maxTextureSize;
                    android.compressionQuality = 100;
                    importer.SetPlatformTextureSettings(android);
                    importer.SaveAndReimport();
                    changed++;
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            return changed;
        }

        /// <summary>
        /// Compresses every target to ASTC 4x4 in memory, decodes it back and compares it with the original PNG:
        /// PSNR (dB) of the colour, weighted by opacity, for every file, plus side-by-side previews (original | ASTC)
        /// of the worst files and of a few cards with written names. Nothing in the project is changed.
        /// </summary>
        public static string VerifyAstc(string folder)
        {
            Directory.CreateDirectory(folder);
            var results = new List<(string path, double psnr, double maxError)>();
            foreach (string path in Targets())
            {
                var original = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                original.LoadImage(File.ReadAllBytes(path));
                var compressed = new Texture2D(original.width, original.height, TextureFormat.RGBA32, false);
                compressed.SetPixels32(original.GetPixels32());
                EditorUtility.CompressTexture(compressed, TextureFormat.ASTC_4x4, TextureCompressionQuality.Best);
                Color32[] a = original.GetPixels32(), b = compressed.GetPixels32();
                double squared = 0, weight = 0, worst = 0;
                for (int i = 0; i < a.Length; i++)
                {
                    double alpha = a[i].a / 255.0;
                    double dr = a[i].r - b[i].r, dg = a[i].g - b[i].g, db = a[i].b - b[i].b, da = a[i].a - b[i].a;
                    squared += alpha * (dr * dr + dg * dg + db * db) / 3.0 + da * da / 3.0;
                    weight += alpha + 1.0 / 3.0;
                    worst = Math.Max(worst, Math.Max(Math.Abs(da), Math.Max(Math.Abs(dr), Math.Max(Math.Abs(dg), Math.Abs(db)))) * (a[i].a > 8 ? 1 : 0));
                }
                double mse = squared / Math.Max(1e-9, weight);
                double psnr = mse <= 1e-9 ? 99 : 10 * Math.Log10(255.0 * 255.0 / mse);
                results.Add((path, psnr, worst));
                Object.DestroyImmediate(original);
                Object.DestroyImmediate(compressed);
            }
            var previews = results.OrderBy(r => r.psnr).Take(4).Select(r => r.path)
                .Concat(results.Where(r => r.path.Contains("/Conexoes/Cartas/") || r.path.Contains("/Educativas/Cartas/")).Take(3).Select(r => r.path))
                .Distinct().ToList();
            foreach (string path in previews) SideBySide(path, Path.Combine(folder, "astc-" + Path.GetFileNameWithoutExtension(path) + ".png"));

            var report = new StringBuilder("{\n  \"format\": \"ASTC_4x4\",\n  \"files\": " + results.Count + ",\n");
            report.AppendFormat(CultureInfo.InvariantCulture, "  \"psnrMin\": {0:0.00},\n  \"psnrMedian\": {1:0.00},\n  \"psnrMean\": {2:0.00},\n",
                results.Min(r => r.psnr), results.Select(r => r.psnr).OrderBy(v => v).ElementAt(results.Count / 2), results.Average(r => r.psnr));
            report.AppendFormat(CultureInfo.InvariantCulture, "  \"below40dB\": {0},\n  \"below35dB\": {1},\n", results.Count(r => r.psnr < 40), results.Count(r => r.psnr < 35));
            report.Append("  \"worst\": [\n");
            report.Append(string.Join(",\n", results.OrderBy(r => r.psnr).Take(10).Select(r =>
                string.Format(CultureInfo.InvariantCulture, "    {{ \"file\": \"{0}\", \"psnr\": {1:0.00}, \"maxChannelError\": {2:0} }}", r.path, r.psnr, r.maxError))));
            report.Append("\n  ],\n  \"previews\": [" + string.Join(", ", previews.Select(p => "\"" + p + "\"")) + "]\n}\n");
            File.WriteAllText(Path.Combine(folder, "astc-quality.json"), report.ToString());
            return report.ToString();
        }

        /// <summary>Original and ASTC 4x4 side by side, on a light card-like background, at 2x for inspection.</summary>
        private static void SideBySide(string path, string output)
        {
            var original = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            original.LoadImage(File.ReadAllBytes(path));
            var compressed = new Texture2D(original.width, original.height, TextureFormat.RGBA32, false);
            compressed.SetPixels32(original.GetPixels32());
            EditorUtility.CompressTexture(compressed, TextureFormat.ASTC_4x4, TextureCompressionQuality.Best);
            int w = original.width, h = original.height, scale = w > 700 ? 1 : 2;
            var sheet = new Texture2D(w * 2 * scale + 8, h * scale, TextureFormat.RGBA32, false);
            var background = new Color32(250, 246, 236, 255);
            var pixels = Enumerable.Repeat(background, sheet.width * sheet.height).ToArray();
            Color32[] left = original.GetPixels32(), right = compressed.GetPixels32();
            for (int y = 0; y < h * scale; y++)
                for (int x = 0; x < w * scale; x++)
                {
                    int source = (y / scale) * w + x / scale;
                    pixels[y * sheet.width + x] = Over(background, left[source]);
                    pixels[y * sheet.width + x + w * scale + 8] = Over(background, right[source]);
                }
            sheet.SetPixels32(pixels);
            sheet.Apply();
            File.WriteAllBytes(output, sheet.EncodeToPNG());
            Object.DestroyImmediate(original);
            Object.DestroyImmediate(compressed);
            Object.DestroyImmediate(sheet);
        }

        private static Color32 Over(Color32 back, Color32 front)
        {
            float a = front.a / 255f;
            return new Color32((byte)(front.r * a + back.r * (1 - a)), (byte)(front.g * a + back.g * (1 - a)), (byte)(front.b * a + back.b * (1 - a)), 255);
        }
    }
}
