using System;
using System.Linq;
using Memora.Core;
using Memora.Gameplay;
using Memora.Models;
using Memora.Multiplayer;
using NUnit.Framework;
using UnityEngine;

namespace Memora.Tests
{
    public sealed class BoardGameplayRulesTests
    {
        [TestCase(2)] [TestCase(4)] [TestCase(6)]
        public void SelectionAlwaysAssignsDistinctValidPieces(int count)
        {
            var selection = new PieceSelection(); selection.SetPlayerCount(count);
            Assert.That(selection.Selected.Count, Is.EqualTo(count));
            Assert.That(selection.Selected.Distinct().Count(), Is.EqualTo(count));
            Assert.That(selection.Selected.All(PlayerCharacters.IsValid), Is.True);
            Assert.That(selection.TrySelect(0, selection.Selected[1]), Is.False);
        }
        [Test]
        public void ReducingRosterReleasesOnlyRemovedPlayersCharacters()
        {
            var selection = new PieceSelection(); selection.SetPlayerCount(2);
            Assert.That(selection.TrySelect(0, "purple"), Is.True);
            Assert.That(selection.TrySelect(1, "orange"), Is.True);
            selection.SetPlayerCount(6);
            Assert.That(selection.Selected.Take(2), Is.EqualTo(new[] { "purple", "orange" }));
            string released = selection.Selected[5];
            selection.SetPlayerCount(2);
            Assert.That(selection.OwnerOf(released), Is.EqualTo(-1));
            selection.SetPlayerCount(4);
            Assert.That(selection.Selected.Distinct().Count(), Is.EqualTo(4));
            Assert.That(selection.Selected.Take(2), Is.EqualTo(new[] { "purple", "orange" }));
        }
        [Test]
        public void SetupRejectsDuplicatedOrMissingCharactersBeforeCreatingRoster()
        {
            Assert.That(PlayerSetup.TryCreate(2, null, new[] { "blue", "blue" }, out _, out _), Is.False);
            Assert.That(PlayerSetup.TryCreate(2, null, new[] { "blue", "unknown" }, out _, out _), Is.False);
            Assert.That(PlayerSetup.TryCreate(2, null, new[] { "blue" }, out _, out _), Is.False);
            Assert.That(PlayerSetup.TryCreate(2, new[] { " Ana ", "" }, new[] { "orange", "purple" }, out var roster, out _), Is.True);
            Assert.That(roster[0].CharacterId, Is.EqualTo("orange"));
            Assert.That(roster[0].DisplayName, Is.EqualTo("Ana"));
            Assert.That(roster[1].DisplayName, Is.EqualTo("Jogador 2"));
            Assert.That(roster[0].Id, Is.Not.EqualTo(roster[1].Id));
        }
        [Test]
        public void JourneyUsesThreeDifficultiesAndCompletesOnlyAfterLastChallenge()
        {
            var journey = new BoardJourney();
            for (int house = 1; house <= 15; house++)
            {
                Assert.That(journey.CurrentHouse, Is.EqualTo(house));
                Assert.That(journey.PairCount, Is.EqualTo(house <= 5 ? 2 : house <= 10 ? 3 : 4));
                Assert.That(journey.IsFinished, Is.False);
                Assert.That(journey.TryCompleteChallenge(), Is.True);
            }
            Assert.That(journey.IsFinished, Is.True);
            Assert.That(journey.CurrentHouse, Is.EqualTo(15));
            Assert.That(journey.Progress, Is.EqualTo(1f));
            Assert.That(journey.TryCompleteChallenge(), Is.False);
        }
        [Test]
        public void BoardCheckpointRoundTripsCharactersTurnAndProgress()
        {
            PlayerSetup.TryCreate(4, null, out var roster, out _);
            SaveData data = SaveData.CreateBoardCheckpoint("memory", 0, 80, roster, 7, 6, 2);
            Assert.That(SaveManager.TryValidate(data, out string error), Is.True, error);
            SaveData copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.That(copy.players.Select(p => p.characterId), Is.EqualTo(roster.Select(p => p.CharacterId)));
            Assert.That(copy.players.Select(p => p.id), Is.EqualTo(roster.Select(p => p.Id)));
            Assert.That(copy.levelProgress, Is.EqualTo(6));
            Assert.That(copy.activePlayerIndex, Is.EqualTo(2));
            copy.players[1].characterId = copy.players[0].characterId;
            Assert.That(SaveManager.TryValidate(copy, out _), Is.False);
            data.levelProgress = 15;
            Assert.That(SaveManager.TryValidate(data, out _), Is.False);
        }
        [Test]
        public void LegacyLevelStartWithoutCharacterIdsRemainsReadable()
        {
            var roster = new[] { new PlayerData("a", "Ana", Color.blue), new PlayerData("b", "Bia", Color.red) };
            Assert.That(SaveManager.TryValidate(SaveData.CreateLevelStart("memory", 0, 0, roster), out _), Is.True);
        }
    }
}
