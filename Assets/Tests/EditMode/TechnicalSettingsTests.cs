using System;
using System.IO;
using System.Linq;
using Memora.Core;
using Memora.Editor;
using Memora.Models;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Memora.Tests
{
    /// <summary>
    /// Guards of the technical audit: the safe file replacement used by the save and the records, a saved challenge
    /// that is the same before and after JSON, the Android compression of the illustrated sets (with the PC settings
    /// left as they were) and the render pipeline without an unused HDR buffer.
    /// </summary>
    public sealed class TechnicalSettingsTests
    {
        [Test]
        public void SafeReplaceSwapsTheContentAndLeavesNoTemporaryFile()
        {
            string folder = Path.Combine(Path.GetTempPath(), "MemoraSafeFile-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string target = Path.Combine(folder, "data.json");
                File.WriteAllText(target, "old");
                string temporary = SafeFile.TemporaryPathFor(target);
                SafeFile.WriteNew(temporary, System.Text.Encoding.UTF8.GetBytes("new"));
                Assert.That(() => SafeFile.WriteNew(temporary, new byte[] { 1 }), Throws.InstanceOf<IOException>(), "A temporary file is never reused.");
                SafeFile.Replace(temporary, target);
                Assert.That(File.ReadAllText(target), Is.EqualTo("new"));
                Assert.That(Directory.GetFiles(folder).Select(Path.GetFileName), Is.EqualTo(new[] { "data.json" }), "Nothing is left behind.");
                SafeFile.TryDelete(Path.Combine(folder, "missing.tmp"));
            }
            finally { Directory.Delete(folder, true); }
        }

        [Test]
        public void ASavedChallengeSlotIsTheSameAfterJson()
        {
            var empty = new SavedChallengeSlot { kind = "Empty" };
            Assert.That(empty.card, Is.Empty, "Never null: JsonUtility writes null strings as empty ones.");
            Assert.That(empty.special, Is.Empty);
            SavedChallengeSlot copy = JsonUtility.FromJson<SavedChallengeSlot>(JsonUtility.ToJson(empty));
            Assert.That(copy.card, Is.EqualTo(empty.card));
            Assert.That(copy.special, Is.EqualTo(empty.special));
        }

        [Test]
        public void IllustratedSetsAreCompressedOnAndroidOnly()
        {
            var targets = MemoraTextureOptimizer.Targets();
            Assert.That(targets.Count, Is.GreaterThan(370), "Every card of the three banks, the characters, the board and the backgrounds.");
            Assert.That(targets.Any(path => path.Contains("/Originais/")), Is.False, "The source sheets are not part of the game.");
            foreach (string path in targets)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
                Assert.That(android.overridden && android.format == MemoraTextureOptimizer.AndroidFormat, Is.True, path + ": ASTC 4x4 on Android");
                Assert.That(android.maxTextureSize, Is.EqualTo(importer.maxTextureSize), path + ": same resolution on Android");
                Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), path + ": PC keeps the original quality");
                Assert.That(importer.isReadable, Is.False, path + ": no CPU copy kept in memory");
            }
        }

        [Test]
        public void TheRenderPipelineHasNoUnusedHdrBuffer()
        {
            var asset = AssetDatabase.LoadAssetAtPath<Object>("Assets/Settings/UniversalRP.asset");
            Assert.That(asset, Is.Not.Null);
            Assert.That(new SerializedObject(asset).FindProperty("m_SupportsHDR").boolValue, Is.False,
                "No post-processing or 2D lights use it: HDR only doubled the colour buffer.");
        }
    }
}
