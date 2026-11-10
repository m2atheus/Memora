using System;
using System.Collections.Generic;
using Memora.Core;
using NUnit.Framework;

namespace Memora.Tests
{
    public sealed class ScoreManagerTests
    {
        [Test]
        public void AccumulatesAndResetsCollectiveScoreWithEvents()
        {
            var scores = new ScoreManager();
            var notifications = new List<int>();
            scores.ScoreChanged += notifications.Add;
            scores.Reset();
            scores.AddPoints(0);
            scores.AddPoints(10);
            scores.AddPoints(20);
            Assert.That(scores.Score, Is.EqualTo(30));
            scores.Reset();
            scores.Reset();
            Assert.That(scores.Score, Is.Zero);
            Assert.That(notifications, Is.EqualTo(new[] { 10, 30, 0 }));
        }

        [Test]
        public void RejectsNegativeAndOverflowWithoutChangingScore()
        {
            var scores = new ScoreManager();
            scores.AddPoints(int.MaxValue);
            Assert.Throws<ArgumentOutOfRangeException>(() => scores.AddPoints(-1));
            Assert.Throws<OverflowException>(() => scores.AddPoints(1));
            Assert.That(scores.Score, Is.EqualTo(int.MaxValue));
        }
    }
}
