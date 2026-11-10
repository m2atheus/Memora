using System;
using Memora.Core;
using Memora.Levels;
using NUnit.Framework;

namespace Memora.Tests
{
    public sealed class LevelManagerTests : TestAssets
    {
        [Test]
        public void ProgressesThroughConfiguredSequenceWithoutWrapping()
        {
            var manager = new LevelManager();
            Assert.That(manager.CurrentLevel, Is.Null);
            Assert.That(manager.TryAdvance(), Is.False);
            var first = CreateLevel("logic", LevelKind.Logic);
            var second = CreateLevel("reconstruction", LevelKind.Reconstruction);
            int events = 0;
            manager.LevelChanged += (_, __) => events++;
            manager.Configure(new[] { first, second });
            Assert.That(manager.CurrentLevel, Is.SameAs(first));
            Assert.That(manager.TryAdvance(), Is.True);
            Assert.That(manager.CurrentLevel, Is.SameAs(second));
            Assert.That(manager.IsLastLevel, Is.True);
            Assert.That(manager.TryAdvance(), Is.False);
            Assert.That(events, Is.EqualTo(2));
        }

        [Test]
        public void ValidatesMemoryDeckAndKeepsCurrentSequenceOnFailure()
        {
            var manager = new LevelManager();
            var valid = CreateLevel("memory", LevelKind.Memory, CreateCard("a", "x"), CreateCard("b", "x"));
            var unpaired = CreateLevel("unpaired", LevelKind.Memory, CreateCard("c", "x"), CreateCard("d", "y"));
            manager.Configure(new[] { valid });
            Assert.Throws<ArgumentException>(() => manager.Configure(new[] { unpaired }));
            Assert.Throws<ArgumentException>(() => manager.Configure(new[] { valid, valid }));
            Assert.That(manager.CurrentLevel, Is.SameAs(valid));
        }
    }
}
