using System;
using System.Collections.Generic;
using System.IO;
using Memora.Core;
using Memora.Models;
using NUnit.Framework;
using UnityEngine;

namespace Memora.Tests
{
    public sealed class SaveManagerTests
    {
        private string directory;
        private SaveManager manager;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "MemoraSaveTests-" + Guid.NewGuid().ToString("N"));
            manager = new SaveManager(directory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        [Test]
        public void MissingFileDoesNotCreateDataOrThrow()
        {
            Assert.That(manager.Load().Status, Is.EqualTo(SaveStatus.Missing));
            Assert.That(Directory.Exists(directory), Is.False);
        }

        [Test]
        public void RoundTripsLevelScoreProgressAndParticipants()
        {
            int events = 0;
            manager.SaveChanged += () => events++;
            SaveData source = ValidSave();
            Assert.That(manager.TrySave(source, false, out string error), Is.True, error);
            SaveLoadResult result = manager.Load();
            Assert.That(result.Status, Is.EqualTo(SaveStatus.Valid));
            Assert.That(result.Data.version, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(result.Data.currentLevelId, Is.EqualTo("logic"));
            Assert.That(result.Data.completedLevels, Is.EqualTo(1));
            Assert.That(result.Data.cooperativeScore, Is.EqualTo(120));
            Assert.That(result.Data.players[0].name, Is.EqualTo("João"));
            Assert.That(result.Data.players[0].ToPlayer().Color, Is.EqualTo(Color.blue));
            Assert.That(events, Is.EqualTo(1));
        }

        [TestCase("")]
        [TestCase("not-json")]
        [TestCase("{broken")]
        [TestCase("{}")]
        [TestCase("null")]
        public void InvalidFileIsRejectedWithoutDeletingIt(string contents)
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(manager.FilePath, contents);
            Assert.That(manager.Load().IsValid, Is.False);
            Assert.That(File.ReadAllText(manager.FilePath), Is.EqualTo(contents));
        }

        [Test]
        public void RejectsUnknownSaveVersions()
        {
            SaveData data = ValidSave();
            data.version++;
            WriteRaw(data);
            Assert.That(manager.Load().Status, Is.EqualTo(SaveStatus.Incompatible));
        }

        [TestCase(0)]
        [TestCase(7)]
        public void RejectsInvalidRosterSize(int count)
        {
            SaveData data = ValidSave();
            data.players.Clear();
            for (int i = 0; i < count; i++)
                data.players.Add(new SavedPlayerData(new PlayerData(i.ToString(), "Pessoa", Color.white)));
            Assert.That(manager.TrySave(data, true, out _), Is.False);
        }

        [Test]
        public void RejectsDuplicateIdsMissingNamesAndInvalidColors()
        {
            SaveData data = ValidSave();
            data.players[1].id = data.players[0].id;
            Assert.That(SaveManager.TryValidate(data, out _), Is.False);
            data = ValidSave();
            data.players[0].name = " ";
            Assert.That(SaveManager.TryValidate(data, out _), Is.False);
            data = ValidSave();
            data.players[0].color = new Color(float.NaN, 0f, 0f);
            Assert.That(SaveManager.TryValidate(data, out _), Is.False);
            data.players = null;
            Assert.That(SaveManager.TryValidate(data, out _), Is.False);
        }

        [Test]
        public void RejectsNegativeScoreAndUnsupportedCheckpoint()
        {
            SaveData data = ValidSave();
            data.cooperativeScore = -1;
            Assert.That(SaveManager.TryValidate(data, out _), Is.False);
            data = ValidSave();
            data.levelProgress = 1;
            Assert.That(SaveManager.TryValidate(data, out _), Is.False);
            data = ValidSave();
            data.currentLevelId = null;
            Assert.That(SaveManager.TryValidate(data, out _), Is.False);
        }

        [Test]
        public void RequiresExplicitOverwriteAuthorization()
        {
            SaveData data = ValidSave();
            Assert.That(manager.TrySave(data, false, out _), Is.True);
            string original = File.ReadAllText(manager.FilePath);
            data.cooperativeScore = 999;
            Assert.That(manager.TrySave(data, false, out _), Is.False);
            Assert.That(File.ReadAllText(manager.FilePath), Is.EqualTo(original));
            Assert.That(manager.TrySave(data, true, out _), Is.True);
            Assert.That(manager.Load().Data.cooperativeScore, Is.EqualTo(999));
        }

        [Test]
        public void LockedDestinationPreservesPreviousSaveAndCleansTemporaryFile()
        {
            SaveData data = ValidSave();
            manager.TrySave(data, false, out _);
            data.cooperativeScore = 999;
            using (var locked = new FileStream(manager.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.That(manager.TrySave(data, true, out _), Is.False);
            Assert.That(manager.Load().Data.cooperativeScore, Is.EqualTo(120));
            Assert.That(Directory.GetFiles(directory, "*.tmp"), Is.Empty);
        }

        [Test]
        public void InvalidDirectoryReportsFailureWithoutAnUnhandledException()
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "not-a-directory");
            File.WriteAllText(path, "existing file");
            var unavailable = new SaveManager(path);
            Assert.That(unavailable.TrySave(ValidSave(), false, out string error), Is.False);
            Assert.That(error, Is.Not.Empty);
        }

        [Test]
        public void OversizedFileIsRejected()
        {
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(manager.FilePath, new byte[1024 * 1024 + 1]);
            Assert.That(manager.Load().Status, Is.EqualTo(SaveStatus.Corrupt));
        }

        [Test]
        public void SoloRosterIsAValidSave()
        {
            SaveData data = SaveData.CreateLevelStart("logic", 0, 0, new List<PlayerData> { new PlayerData("solo", "Ana", Color.blue) });
            Assert.That(manager.TrySave(data, false, out string error), Is.True, error);
            Assert.That(manager.Load().IsValid, Is.True);
        }

        [Test]
        public void LegacySharedBoardProgressIsMigratedToIndividualHouses()
        {
            // Version 1 stored one shared house: levelProgress = house - 1.
            SaveData legacy = SaveData.CreateLevelStart("memory", 0, 60, new List<PlayerData>
            {
                new PlayerData("a", "Ana", Color.blue, "blue"), new PlayerData("b", "Bia", Color.red, "red"), new PlayerData("c", "Caio", Color.green, "green")
            });
            legacy.version = SaveData.LegacyVersion;
            legacy.checkpoint = "board-round";
            legacy.levelProgress = 6; legacy.boardCompletedChallenges = 6; legacy.activePlayerIndex = 2;
            WriteRaw(legacy);
            SaveLoadResult result = manager.Load();
            Assert.That(result.Status, Is.EqualTo(SaveStatus.Valid), result.Message);
            Assert.That(result.Data.version, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(result.Data.players.ConvertAll(player => player.house), Is.EqualTo(new[] { 7, 7, 7 }));
            Assert.That(result.Data.activePlayerIndex, Is.EqualTo(2));
            Assert.That(result.Data.cooperativeScore, Is.EqualTo(60));
            Assert.That(result.Data.checkpoint, Is.EqualTo("board-round"));
            Assert.That(manager.TrySave(result.Data, true, out string error), Is.True, error);
        }

        [Test]
        public void IndividualBoardCheckpointRequiresConsistentHousesAndAnUnfinishedActivePlayer()
        {
            var roster = new List<PlayerData> { new PlayerData("a", "Ana", Color.blue, "blue"), new PlayerData("b", "Bia", Color.red, "red") };
            SaveData data = SaveData.CreateBoardCheckpoint("memory", 0, 40, roster, new[] { 15, 4 }, 1);
            Assert.That(SaveManager.TryValidate(data, out string error), Is.True, error);
            Assert.That(data.checkpoint, Is.EqualTo("board-round"));
            Assert.That(data.boardCompletedChallenges, Is.EqualTo(17));
            data.activePlayerIndex = 0; data.levelProgress = 14;
            Assert.That(SaveManager.TryValidate(data, out _), Is.False, "A player who arrived cannot hold the turn.");
            data = SaveData.CreateBoardCheckpoint("memory", 0, 40, roster, new[] { 15, 15 }, 0);
            Assert.That(data.checkpoint, Is.EqualTo("board-finished"));
            Assert.That(SaveManager.TryValidate(data, out error), Is.True, error);
            data.players[1].house = 16;
            Assert.That(SaveManager.TryValidate(data, out _), Is.False);
            data.players[1].house = 0;
            Assert.That(SaveManager.TryValidate(data, out _), Is.False);
        }

        private void WriteRaw(SaveData data)
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(manager.FilePath, JsonUtility.ToJson(data));
        }

        private static SaveData ValidSave() => SaveData.CreateLevelStart("logic", 1, 120,
            new List<PlayerData> { new PlayerData("p1", "João", Color.blue), new PlayerData("p2", "Lia", Color.green) });
    }
}
