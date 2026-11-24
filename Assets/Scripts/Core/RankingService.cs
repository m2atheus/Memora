using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security;
using System.Text;
using Memora.Gameplay;
using Memora.Models;
using UnityEngine;

namespace Memora.Core
{
    /// <summary>Result of writing one completion time to the records.</summary>
    public enum RecordResult
    {
        /// <summary>Stored now.</summary>
        Added,
        /// <summary>This result id was already stored (never stored twice).</summary>
        AlreadyRecorded,
        /// <summary>Not an official result (unknown difficulty, bad time, missing data...).</summary>
        Rejected,
        /// <summary>The file could not be written; nothing changed (try again with the next save).</summary>
        Failed
    }

    /// <summary>
    /// Local, persistent records ("Melhores tempos"), in memora-records.json next to the save (JSON, atomic replace,
    /// no external dependency, no scene or UI). Separate leaderboards: Solo and Multiplayer, each with Fácil, Médio and
    /// Difícil. Order: shortest time first (full precision); an exact tie goes to whoever set it first (earlier
    /// date), then by result id, so the order is always the same. Only records of the current timing rules
    /// (<see cref="PlayerTimeTracker.RulesVersion"/>) are compared and shown.
    /// </summary>
    public sealed class RankingService
    {
        public const string FileName = "memora-records.json";
        /// <summary>Entries shown per leaderboard.</summary>
        public const int TopCount = 10;
        /// <summary>Best entries kept per leaderboard (the file stays small; the 10 shown are always kept).</summary>
        public const int KeptPerBoard = 100;
        private const long MaximumFileBytes = 1024 * 1024;

        private readonly List<RankingEntry> entries = new List<RankingEntry>();
        private bool loaded;
        /// <summary>The file existed but could not be read: it is kept aside (".corrupt") before the next write.</summary>
        private bool unreadable;

        public string FilePath { get; }
        /// <summary>Raised after a record was written.</summary>
        public event Action RecordsChanged;

        public RankingService(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory)) throw new ArgumentException("A records directory is required.", nameof(directory));
            FilePath = Path.Combine(directory, FileName);
        }

        /// <summary>Every stored entry (any leaderboard), as read from the file.</summary>
        public IReadOnlyList<RankingEntry> Entries { get { EnsureLoaded(); return entries; } }

        /// <summary>Reads the file again (e.g. when the records screen opens).</summary>
        public void Reload() { loaded = false; EnsureLoaded(); }

        private void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            unreadable = false;
            entries.Clear();
            try
            {
                if (!File.Exists(FilePath)) return;
                if (new FileInfo(FilePath).Length > MaximumFileBytes) { unreadable = true; return; }
                string json = File.ReadAllText(FilePath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith("{", StringComparison.Ordinal)) { unreadable = true; return; }
                RankingData data = JsonUtility.FromJson<RankingData>(json);
                if (data == null || data.entries == null) { unreadable = true; return; }
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (RankingEntry entry in data.entries)
                    if (IsValid(entry) && ids.Add(entry.id)) entries.Add(entry);
            }
            catch (ArgumentException) { unreadable = true; }
            catch (Exception exception) when (IsFileError(exception)) { unreadable = true; }
        }

        public bool Contains(string resultId)
        {
            EnsureLoaded();
            return !string.IsNullOrEmpty(resultId) && entries.Exists(entry => entry.id == resultId);
        }

        /// <summary>
        /// Builds the entry of one completed result. Returns null when it is not an official result: not completed,
        /// not tracked from the start, no result id, or a difficulty outside Fácil/Médio/Difícil.
        /// </summary>
        public static RankingEntry CreateEntry(PlayerTimeTracker.PlayerTime time, PlayerData player, GameDifficulty difficulty, int participants, DateTime utcNow)
        {
            if (time == null || player == null || !time.CountsForRecords || string.IsNullOrEmpty(time.ResultId)
                || !GameDifficulties.IsSelectable(difficulty) || participants < 1) return null;
            return new RankingEntry
            {
                id = time.ResultId,
                playerName = player.DisplayName,
                characterId = player.CharacterId,
                seconds = time.Seconds,
                difficulty = GameDifficulties.ToSaved(difficulty),
                mode = RankingEntry.ModeName(RankingEntry.ModeFor(participants)),
                participants = participants,
                date = utcNow.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture),
                timingVersion = PlayerTimeTracker.RulesVersion
            };
        }

        /// <summary>
        /// Stores one result. <paramref name="newRecord"/>: after storing, it is the best of its leaderboard and it
        /// beat the previous best (or the leaderboard was empty). An id already stored is never stored again.
        /// </summary>
        public RecordResult TryRecord(RankingEntry entry, out bool newRecord)
        {
            newRecord = false;
            EnsureLoaded();
            if (!IsValid(entry) || entry.timingVersion != PlayerTimeTracker.RulesVersion) return RecordResult.Rejected;
            if (Contains(entry.id)) return RecordResult.AlreadyRecorded;
            entry.TryGetMode(out RankingMode mode);
            GameDifficulties.TryParse(entry.difficulty, out GameDifficulty difficulty);
            RankingEntry previousBest = Best(mode, difficulty);
            entries.Add(entry);
            Trim(mode, difficulty);
            if (!TryWrite())
            {
                // Back to what the file holds (the trimmed entries included): nothing changed.
                Reload();
                return RecordResult.Failed;
            }
            RankingEntry best = Best(mode, difficulty);
            newRecord = best != null && best.id == entry.id && (previousBest == null || entry.seconds < previousBest.seconds);
            RecordsChanged?.Invoke();
            return RecordResult.Added;
        }

        /// <summary>Leaderboard of one mode and difficulty, best first (<see cref="TopCount"/> by default).</summary>
        public List<RankingEntry> Top(RankingMode mode, GameDifficulty difficulty, int count = TopCount)
        {
            EnsureLoaded();
            var board = entries.FindAll(entry => Belongs(entry, mode, difficulty));
            board.Sort(Compare);
            if (count >= 0 && board.Count > count) board.RemoveRange(count, board.Count - count);
            return board;
        }

        public RankingEntry Best(RankingMode mode, GameDifficulty difficulty)
        {
            List<RankingEntry> top = Top(mode, difficulty, 1);
            return top.Count > 0 ? top[0] : null;
        }

        /// <summary>The entry with this id is the best of its leaderboard right now.</summary>
        public bool IsBest(string resultId)
        {
            EnsureLoaded();
            RankingEntry entry = entries.Find(item => item.id == resultId);
            if (entry == null || !entry.TryGetMode(out RankingMode mode) || !GameDifficulties.TryParse(entry.difficulty, out GameDifficulty difficulty)) return false;
            RankingEntry best = Best(mode, difficulty);
            return best != null && best.id == resultId;
        }

        /// <summary>
        /// Leaderboard order: shorter time first (full precision); an exact tie goes to the earlier record (who set the
        /// time first), then to the result id (ordinal), so two entries are never "equal".
        /// </summary>
        public static int Compare(RankingEntry a, RankingEntry b)
        {
            int byTime = a.seconds.CompareTo(b.seconds);
            if (byTime != 0) return byTime;
            int byDate = a.DateUtc.CompareTo(b.DateUtc);
            if (byDate != 0) return byDate;
            return string.CompareOrdinal(a.id, b.id);
        }

        private static bool Belongs(RankingEntry entry, RankingMode mode, GameDifficulty difficulty)
            => entry.timingVersion == PlayerTimeTracker.RulesVersion && entry.TryGetMode(out RankingMode entryMode) && entryMode == mode
                && GameDifficulties.TryParse(entry.difficulty, out GameDifficulty entryDifficulty) && entryDifficulty == difficulty;

        /// <summary>Keeps the <see cref="KeptPerBoard"/> best entries of one leaderboard.</summary>
        private void Trim(RankingMode mode, GameDifficulty difficulty)
        {
            List<RankingEntry> board = Top(mode, difficulty, -1);
            for (int i = KeptPerBoard; i < board.Count; i++) entries.Remove(board[i]);
        }

        /// <summary>A well-formed official entry (names as the setup allows them, a positive finite time).</summary>
        public static bool IsValid(RankingEntry entry)
            => entry != null && !string.IsNullOrWhiteSpace(entry.id) && entry.id.Length <= 160
                && !string.IsNullOrWhiteSpace(entry.playerName) && entry.playerName.Length <= 24
                && (entry.characterId == null || entry.characterId.Length <= 64)
                && !double.IsNaN(entry.seconds) && !double.IsInfinity(entry.seconds) && entry.seconds > 0d && entry.seconds <= PlayerTimeTracker.MaxSeconds
                && GameDifficulties.TryParse(entry.difficulty, out GameDifficulty difficulty) && GameDifficulties.IsSelectable(difficulty)
                && entry.TryGetMode(out RankingMode mode) && (mode == RankingMode.Solo ? entry.participants == 1 : entry.participants >= 2 && entry.participants <= 6)
                && entry.timingVersion >= 1 && !string.IsNullOrEmpty(entry.date) && entry.date.Length <= 40;

        private bool TryWrite()
        {
            string temporaryPath = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                // A file that could not be read is kept aside, never silently lost.
                if (unreadable && File.Exists(FilePath))
                {
                    string aside = FilePath + ".corrupt";
                    if (File.Exists(aside)) File.Delete(aside);
                    File.Move(FilePath, aside);
                    unreadable = false;
                }
                var data = new RankingData { entries = new List<RankingEntry>(entries) };
                byte[] bytes = new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(data, true));
                using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (File.Exists(FilePath)) File.Replace(temporaryPath, FilePath, null);
                else File.Move(temporaryPath, FilePath);
                return true;
            }
            catch (Exception exception) when (IsFileError(exception))
            {
                return false;
            }
            finally
            {
                try { if (File.Exists(temporaryPath)) File.Delete(temporaryPath); }
                catch (Exception exception) when (IsFileError(exception)) { /* The previous records remain intact. */ }
            }
        }

        // ---------- Display ----------

        /// <summary>Local date of a record, "23/11/2026".</summary>
        public static string FormatDate(RankingEntry entry)
        {
            DateTime utc = entry != null ? entry.DateUtc : DateTime.MinValue;
            return utc == DateTime.MinValue ? "--/--/----" : utc.ToLocalTime().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        }

        private static bool IsFileError(Exception exception) => exception is IOException
            || exception is UnauthorizedAccessException || exception is SecurityException
            || exception is NotSupportedException;
    }
}
