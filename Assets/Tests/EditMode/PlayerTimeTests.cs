using System.Collections.Generic;
using System.IO;
using System.Linq;
using Memora.Core;
using Memora.Gameplay;
using Memora.Models;
using NUnit.Framework;
using UnityEngine;

namespace Memora.Tests
{
    /// <summary>
    /// Individual time, records and the time ranking: pure rules (PlayerTimeTracker, RankingService, the save) with no
    /// scene. The board scene's own conditions (pause, banners, animations, focus) are covered by
    /// BoardGameplayIntegrationTests.
    /// </summary>
    public sealed class PlayerTimeTests
    {
        private string directory;

        [SetUp]
        public void CreateDirectory()
        {
            directory = Path.Combine(Path.GetTempPath(), "memora-records-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
        }

        [TearDown]
        public void DeleteDirectory()
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        private static PlayerTimeTracker Tracker(params string[] ids)
        {
            var tracker = new PlayerTimeTracker();
            tracker.Configure(ids, "match1");
            return tracker;
        }

        [Test]
        public void EachPlayerHasTheirOwnTimeAndOnlyActiveStepsCount()
        {
            PlayerTimeTracker tracker = Tracker("a", "b");
            tracker.Accumulate("a", .1);
            tracker.Accumulate("a", .2);
            tracker.Accumulate("b", .05);
            Assert.That(tracker.SecondsOf("a"), Is.EqualTo(.3).Within(1e-9), "Full precision, never rounded internally.");
            Assert.That(tracker.SecondsOf("b"), Is.EqualTo(.05).Within(1e-9), "One timer per player.");
            Assert.That(tracker.Accumulate("a", 5.0), Is.EqualTo(PlayerTimeTracker.MaxStepSeconds).Within(1e-9), "A hitch or a resumed app never adds a long jump.");
            Assert.That(tracker.Accumulate("a", -1.0), Is.Zero);
            Assert.That(tracker.Accumulate("a", double.NaN), Is.Zero);
            Assert.That(tracker.Accumulate("nobody", 1.0), Is.Zero);
        }

        [Test]
        public void ArrivalFreezesTheCompletionTimeWithAUniqueResultId()
        {
            PlayerTimeTracker tracker = Tracker("a", "b");
            tracker.Accumulate("a", .2);
            Assert.That(tracker.Finish("a"), Is.True);
            Assert.That(tracker.Finish("a"), Is.False, "Only once.");
            Assert.That(tracker.Accumulate("a", .2), Is.Zero, "Frozen after the arrival.");
            PlayerTimeTracker.PlayerTime time = tracker.Find("a");
            Assert.That(time.Completed && time.CountsForRecords, Is.True);
            Assert.That(time.ResultId, Is.EqualTo("match1:a"));
            Assert.That(tracker.Stop("b"), Is.True, "Withdrawal: stopped, never completed.");
            Assert.That(tracker.Find("b").CountsForRecords, Is.False);
            Assert.That(tracker.PendingRecords().Select(t => t.PlayerId), Is.EqualTo(new[] { "a" }));
            tracker.MarkRecorded("a", true);
            Assert.That(tracker.PendingRecords(), Is.Empty, "A recorded result is never recorded again.");
        }

        [Test]
        public void SaveAndContinueKeepEveryTimeAndOldSavesNeverCount()
        {
            PlayerTimeTracker tracker = Tracker("a", "b");
            tracker.Accumulate("a", .2);
            tracker.Accumulate("b", .1);
            tracker.Finish("a");
            tracker.MarkRecorded("a", true);
            var data = new SaveData { matchId = tracker.MatchId, playerTimes = tracker.ToSaved() };
            SaveData loaded = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));

            var restored = new PlayerTimeTracker();
            Assert.That(restored.Restore(new[] { "a", "b" }, loaded.matchId, loaded.playerTimes), Is.EqualTo(2));
            Assert.That(restored.MatchId, Is.EqualTo("match1"));
            Assert.That(restored.SecondsOf("a"), Is.EqualTo(.2).Within(1e-9), "Never reset on load.");
            Assert.That(restored.SecondsOf("b"), Is.EqualTo(.1).Within(1e-9));
            Assert.That(restored.Find("a").Completed && restored.Find("a").Recorded && restored.Find("a").NewRecord, Is.True);
            Assert.That(restored.Find("a").ResultId, Is.EqualTo("match1:a"), "Same result id: no duplicate record after continue.");
            Assert.That(restored.Find("b").TrackedFromStart && !restored.Find("b").IsStopped, Is.True, "The timer goes on.");

            // A save from before time tracking: the match continues, but nobody can make an official record.
            var old = new PlayerTimeTracker();
            old.Restore(new[] { "a", "b" }, null, null);
            Assert.That(old.Times.All(t => !t.TrackedFromStart && t.Seconds == 0d), Is.True);
            old.Accumulate("a", .2);
            old.Finish("a");
            Assert.That(old.PendingRecords(), Is.Empty, "Old saves never produce official records.");

            // Damaged values are not trusted either.
            var bad = new PlayerTimeTracker();
            bad.Restore(new[] { "a" }, "m", new[] { new SavedPlayerTime { player = "a", seconds = -5, trackedFromStart = true } });
            Assert.That(bad.Find("a").TrackedFromStart, Is.False);
        }

        [Test]
        public void TimesAreFormattedOnlyForDisplay()
        {
            Assert.That(PlayerTimeTracker.Format(755.9), Is.EqualTo("12min 35s"), "Truncated, never rounded up.");
            Assert.That(PlayerTimeTracker.Format(522), Is.EqualTo("08min 42s"));
            Assert.That(PlayerTimeTracker.Format(45.2), Is.EqualTo("00min 45s"));
            Assert.That(PlayerTimeTracker.Format(3912), Is.EqualTo("1h 05min 12s"));
            Assert.That(PlayerTimeTracker.Format(-3), Is.EqualTo("00min 00s"));
        }

        private static RankingEntry Entry(string id, double seconds, string mode = "Solo", string difficulty = "Easy", int participants = 1, string date = "2026-11-01T10:00:00.0000000Z")
            => new RankingEntry { id = id, playerName = "P" + id, characterId = "orange", seconds = seconds, difficulty = difficulty, mode = mode, participants = participants, date = date, timingVersion = PlayerTimeTracker.RulesVersion };

        [Test]
        public void RecordsAreLocalPersistentAndNeverDuplicated()
        {
            var records = new RankingService(directory);
            Assert.That(records.TryRecord(Entry("m1:a", 600), out bool first), Is.EqualTo(RecordResult.Added));
            Assert.That(first, Is.True, "The first time of a leaderboard opens it.");
            Assert.That(records.TryRecord(Entry("m1:a", 600), out _), Is.EqualTo(RecordResult.AlreadyRecorded), "Same result id: never twice.");
            Assert.That(records.TryRecord(Entry("m2:a", 700), out bool slower), Is.EqualTo(RecordResult.Added));
            Assert.That(slower, Is.False, "Slower than the best: no record message.");
            Assert.That(records.TryRecord(Entry("m3:a", 500), out bool faster), Is.EqualTo(RecordResult.Added));
            Assert.That(faster, Is.True, "Beat the best time of the category.");
            Assert.That(records.TryRecord(Entry("m4:a", 500, date: "2026-11-02T10:00:00.0000000Z"), out bool tie), Is.EqualTo(RecordResult.Added));
            Assert.That(tie, Is.False, "An exact tie does not beat the record: whoever set it first stays ahead.");

            var reopened = new RankingService(directory);
            Assert.That(reopened.Top(RankingMode.Solo, GameDifficulty.Easy).Select(e => e.id), Is.EqualTo(new[] { "m3:a", "m4:a", "m1:a", "m2:a" }),
                "Persistent across sessions, shortest first, ties by date.");
            Assert.That(reopened.IsBest("m3:a"), Is.True);
        }

        [Test]
        public void LeaderboardsAreSeparateByModeAndDifficultyAndKeepTheTopTen()
        {
            var records = new RankingService(directory);
            records.TryRecord(Entry("s:e", 100, "Solo", "Easy"), out _);
            records.TryRecord(Entry("s:m", 100, "Solo", "Medium"), out _);
            records.TryRecord(Entry("t:e", 90, "Multiplayer", "Easy", 3), out _);
            for (int i = 0; i < 12; i++) records.TryRecord(Entry("h" + i, 200 + i, "Solo", "Hard"), out _);
            Assert.That(records.Top(RankingMode.Solo, GameDifficulty.Easy).Select(e => e.id), Is.EqualTo(new[] { "s:e" }));
            Assert.That(records.Top(RankingMode.Solo, GameDifficulty.Medium).Select(e => e.id), Is.EqualTo(new[] { "s:m" }));
            Assert.That(records.Top(RankingMode.Multiplayer, GameDifficulty.Easy).Single().participants, Is.EqualTo(3));
            Assert.That(records.Top(RankingMode.Multiplayer, GameDifficulty.Hard), Is.Empty);
            Assert.That(records.Top(RankingMode.Solo, GameDifficulty.Hard).Count, Is.EqualTo(RankingService.TopCount));
            Assert.That(records.Top(RankingMode.Solo, GameDifficulty.Hard).First().id, Is.EqualTo("h0"));
        }

        [Test]
        public void OnlyOfficialResultsEnterTheRecords()
        {
            var records = new RankingService(directory);
            Assert.That(records.TryRecord(Entry("x", 100, difficulty: "Classic"), out _), Is.EqualTo(RecordResult.Rejected), "Only Fácil, Médio, Difícil.");
            Assert.That(records.TryRecord(Entry("y", 0), out _), Is.EqualTo(RecordResult.Rejected));
            Assert.That(records.TryRecord(Entry("z", 100, "Solo", "Easy", 2), out _), Is.EqualTo(RecordResult.Rejected), "Solo has one participant.");

            PlayerTimeTracker tracker = Tracker("a");
            tracker.Accumulate("a", .2);
            var player = new PlayerData("a", "Ana", Color.red, "orange");
            Assert.That(RankingService.CreateEntry(tracker.Find("a"), player, GameDifficulty.Easy, 1, System.DateTime.UtcNow), Is.Null, "Not completed.");
            tracker.Finish("a");
            RankingEntry entry = RankingService.CreateEntry(tracker.Find("a"), player, GameDifficulty.Medium, 1, System.DateTime.UtcNow);
            Assert.That(entry.id, Is.EqualTo("match1:a"));
            Assert.That(entry.mode, Is.EqualTo("Solo"));
            Assert.That(entry.difficulty, Is.EqualTo("Medium"));
            Assert.That(entry.timingVersion, Is.EqualTo(PlayerTimeTracker.RulesVersion));
            Assert.That(RankingService.CreateEntry(tracker.Find("a"), player, GameDifficulty.Classic, 1, System.DateTime.UtcNow), Is.Null);
        }

        [Test]
        public void ADamagedRecordsFileIsKeptAsideNotLost()
        {
            string path = Path.Combine(directory, RankingService.FileName);
            File.WriteAllText(path, "{ not json");
            var records = new RankingService(directory);
            Assert.That(records.Entries, Is.Empty);
            Assert.That(records.TryRecord(Entry("a", 100), out _), Is.EqualTo(RecordResult.Added));
            Assert.That(File.Exists(path + ".corrupt"), Is.True);
            Assert.That(new RankingService(directory).Entries.Count, Is.EqualTo(1));
        }
    }
}
