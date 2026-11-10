using System;
using Memora.Levels.Memory;
using Memora.Models;
using NUnit.Framework;

namespace Memora.Tests
{
    public sealed class MemorySessionTests : TestAssets
    {
        [Test]
        public void ValidatorMatchesDistinctIdsWithTheSameAssociation()
        {
            var validator = new MatchValidator();
            CardData apple = CreateCard("apple", "fruit");
            CardData banana = CreateCard("banana", "fruit");
            Assert.That(validator.IsMatch(apple, banana), Is.True);
            Assert.That(validator.IsMatch(apple, apple), Is.False);
            Assert.That(validator.IsMatch(apple, CreateCard("apple", "fruit")), Is.False);
            Assert.That(validator.IsMatch(apple, CreateCard("car", "vehicle")), Is.False);
            Assert.That(validator.IsMatch(apple, CreateCard("invalid", "")), Is.False);
            Assert.That(validator.IsMatch(null, banana), Is.False);
        }

        [Test]
        public void CompletedPairCannotBeSelectedOrScoredTwice()
        {
            CardData a = CreateCard("a", "pair");
            CardData b = CreateCard("b", "pair");
            var session = new MemorySession(new[] { a, b }, new MatchValidator());
            int matches = 0;
            session.PairResolved += result => { Assert.That(result.IsMatch, Is.True); matches++; };
            Assert.That(session.TrySelect(-1), Is.False);
            Assert.That(session.TrySelect(2), Is.False);
            Assert.That(session.TrySelect(0), Is.True);
            Assert.That(session.TrySelect(0), Is.False);
            Assert.That(session.TrySelect(1), Is.True);
            Assert.That(session.IsCompleted, Is.True);
            Assert.That(session.Cards[0].IsMatched, Is.True);
            Assert.That(session.TrySelect(0), Is.False);
            Assert.That(session.TryHideMismatch(), Is.False);
            Assert.That(matches, Is.EqualTo(1));
            var nextSession = new MemorySession(new[] { a, b }, new MatchValidator());
            Assert.That(nextSession.Cards[0].IsMatched, Is.False, "Runtime state must not leak into CardData.");
        }

        [Test]
        public void MismatchBlocksThirdCardUntilExplicitlyHidden()
        {
            var session = new MemorySession(new[]
            {
                CreateCard("a", "one"), CreateCard("b", "two"),
                CreateCard("c", "one"), CreateCard("d", "two")
            }, new MatchValidator());
            session.TrySelect(0);
            session.TrySelect(1);
            Assert.That(session.HasPendingMismatch, Is.True);
            Assert.That(session.TrySelect(2), Is.False);
            Assert.That(session.Cards[0].IsFaceUp, Is.True);
            Assert.That(session.TryHideMismatch(), Is.True);
            Assert.That(session.Cards[0].IsFaceUp, Is.False);
            Assert.That(session.Cards[1].IsFaceUp, Is.False);
            Assert.That(session.TrySelect(2), Is.True);
        }

        [Test]
        public void AWaitingCardCanBeTurnedBackWithoutAnAttempt()
        {
            var session = new MemorySession(new[]
            {
                CreateCard("a", "one"), CreateCard("b", "two"),
                CreateCard("c", "one"), CreateCard("d", "two")
            }, new MatchValidator());
            int attempts = 0;
            session.PairResolved += _ => attempts++;
            Assert.That(session.TryCancelSelection(), Is.False, "Nothing to cancel.");
            session.TrySelect(0);
            Assert.That(session.HasPendingSelection, Is.True);
            Assert.That(session.TryCancelSelection(), Is.True);
            Assert.That(session.Cards[0].IsFaceUp, Is.False);
            Assert.That(session.HasPendingSelection, Is.False);
            Assert.That(attempts, Is.Zero, "Cancelling is not a wrong pair.");
            Assert.That(session.TrySelect(1) && session.TrySelect(3), Is.True, "A fresh pair can be picked right away.");
            Assert.That(session.Cards[1].IsMatched, Is.True);
            session.TrySelect(0); session.TrySelect(2);
            Assert.That(session.Cards[0].IsMatched && session.IsCompleted, Is.True);
            Assert.That(session.TryCancelSelection(), Is.False, "Matched cards are never waiting.");
        }

        [Test]
        public void RejectsReentrantSelectionFromPresentationEvents()
        {
            var session = new MemorySession(new[] { CreateCard("a", "x"), CreateCard("b", "x") }, new MatchValidator());
            session.Cards[0].Changed += () => Assert.That(session.TrySelect(1), Is.False);
            Assert.That(session.TrySelect(0), Is.True);
            Assert.That(session.Cards[1].IsFaceUp, Is.False);
        }

        [Test]
        public void RejectsInvalidOrDuplicateCardConfiguration()
        {
            CardData card = CreateCard("a", "x");
            Assert.Throws<ArgumentException>(() => new MemorySession(new[] { card, card }, new MatchValidator()));
            Assert.Throws<ArgumentException>(() => new MemorySession(new[] { card }, new MatchValidator()));
            Assert.Throws<ArgumentNullException>(() => new MemorySession(new[] { card, CreateCard("b", "x") }, null));
        }
    }
}
