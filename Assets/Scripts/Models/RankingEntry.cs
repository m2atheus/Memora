using System;
using System.Collections.Generic;

namespace Memora.Models
{
    /// <summary>Leaderboard of a result: one player alone, or a match with two or more participants.</summary>
    public enum RankingMode { Solo, Multiplayer }

    /// <summary>
    /// One official completion time in the local records ("Melhores tempos"). Only players who reached the arrival in
    /// a match tracked from its start are ever recorded (see Memora.Gameplay.PlayerTimeTracker).
    /// </summary>
    [Serializable]
    public sealed class RankingEntry
    {
        /// <summary>Unique result id ("matchId:playerId"): the same result is never stored twice.</summary>
        public string id;
        public string playerName;
        public string characterId;
        /// <summary>Completion time in seconds, full precision (formatted only for display).</summary>
        public double seconds;
        /// <summary>"Easy", "Medium" or "Hard" (see GameDifficulties.ToSaved).</summary>
        public string difficulty;
        /// <summary>"Solo" or "Multiplayer".</summary>
        public string mode;
        /// <summary>Players in the match (1 for solo).</summary>
        public int participants;
        /// <summary>When the record was made, ISO 8601 in UTC (only a label: durations never use the clock).</summary>
        public string date;
        /// <summary>Version of the timing rules the time was measured with.</summary>
        public int timingVersion;

        public static string ModeName(RankingMode value) => value == RankingMode.Solo ? "Solo" : "Multiplayer";
        public static RankingMode ModeFor(int participants) => participants <= 1 ? RankingMode.Solo : RankingMode.Multiplayer;

        public bool TryGetMode(out RankingMode value)
        {
            if (mode == "Solo") { value = RankingMode.Solo; return true; }
            if (mode == "Multiplayer") { value = RankingMode.Multiplayer; return true; }
            value = RankingMode.Solo;
            return false;
        }

        public DateTime DateUtc
            => DateTime.TryParse(date, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out DateTime value)
                ? value : DateTime.MinValue;
    }

    /// <summary>File layout of the local records (memora-records.json).</summary>
    [Serializable]
    public sealed class RankingData
    {
        public const int CurrentVersion = 1;
        public int version = CurrentVersion;
        public List<RankingEntry> entries = new List<RankingEntry>();
    }
}
