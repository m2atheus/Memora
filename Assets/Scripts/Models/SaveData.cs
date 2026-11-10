using System;
using System.Collections.Generic;
using UnityEngine;

namespace Memora.Models
{
    /// <summary>
    /// Compatible checkpoints: legacy level starts and board turn starts, never revealed cards.
    /// Version 2 stores each player's own house; version 1 (shared house) is migrated on load.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 2;
        public const int LegacyVersion = 1;
        public const int ArrivalHouse = 15;
        public int version;
        public string currentLevelId;
        public int completedLevels;
        /// <summary>Board: active player's house - 1 (v2) or the shared house - 1 (v1).</summary>
        public int levelProgress;
        public string checkpoint;
        public int cooperativeScore;
        /// <summary>Board: houses walked by the whole team (v2) or shared completed challenges (v1).</summary>
        public int boardCompletedChallenges;
        public int activePlayerIndex;
        public List<SavedPlayerData> players = new List<SavedPlayerData>();

        public bool IsBoard => checkpoint == "board-round" || checkpoint == "board-finished";
        public static bool IsSupportedVersion(int value) => value == CurrentVersion || value == LegacyVersion;

        public static SaveData CreateLevelStart(string levelId, int completedLevels, int score, IReadOnlyList<PlayerData> roster)
        {
            var data = new SaveData
            {
                version = CurrentVersion,
                checkpoint = "level-start",
                currentLevelId = levelId,
                completedLevels = completedLevels,
                cooperativeScore = score
            };
            foreach (PlayerData player in roster)
                data.players.Add(new SavedPlayerData(player));
            return data;
        }

        public static SaveData CreateBoardCheckpoint(string levelId, int levelIndex, int score,
            IReadOnlyList<PlayerData> roster, IReadOnlyList<int> houses, int activePlayer)
        {
            SaveData data = CreateLevelStart(levelId, levelIndex, score, roster);
            data.activePlayerIndex = activePlayer;
            for (int i = 0; i < data.players.Count; i++) data.players[i].house = houses[i];
            data.RefreshBoardSummary();
            return data;
        }

        /// <summary>Recomputes the derived board fields from the individual houses.</summary>
        public void RefreshBoardSummary()
        {
            bool finished = true;
            int steps = 0;
            foreach (SavedPlayerData player in players)
            {
                steps += player.house - 1;
                finished &= player.house == ArrivalHouse;
            }
            checkpoint = finished ? "board-finished" : "board-round";
            boardCompletedChallenges = steps;
            levelProgress = activePlayerIndex >= 0 && activePlayerIndex < players.Count ? players[activePlayerIndex].house - 1 : 0;
        }

        /// <summary>
        /// Converts a validated version-1 save in memory. All players moved together in v1, so each one starts
        /// at the shared house; the file is only rewritten by the next normal save.
        /// </summary>
        public void MigrateLegacy()
        {
            if (version != LegacyVersion) return;
            version = CurrentVersion;
            if (!IsBoard) return;
            int shared = Math.Min(levelProgress + 1, ArrivalHouse);
            foreach (SavedPlayerData player in players) player.house = shared;
            RefreshBoardSummary();
        }
    }

    [Serializable]
    public sealed class SavedPlayerData
    {
        public string id;
        public string name;
        public Color color;
        public string characterId;
        /// <summary>Individual board house (1-15). Zero outside board checkpoints and in version-1 saves.</summary>
        public int house;

        public SavedPlayerData(PlayerData player)
        {
            id = player.Id;
            name = player.DisplayName;
            color = player.Color;
            characterId = player.CharacterId;
        }

        public PlayerData ToPlayer() => new PlayerData(id, name, color, characterId);
    }
}
