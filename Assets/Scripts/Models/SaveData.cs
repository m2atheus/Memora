using System;
using System.Collections.Generic;
using UnityEngine;

namespace Memora.Models
{
    /// <summary>Compatible checkpoints: legacy level starts and board challenge starts, never revealed cards.</summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 1;
        public int version;
        public string currentLevelId;
        public int completedLevels;
        public int levelProgress;
        public string checkpoint;
        public int cooperativeScore;
        public int boardCompletedChallenges;
        public int activePlayerIndex;
        public List<SavedPlayerData> players = new List<SavedPlayerData>();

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
            IReadOnlyList<PlayerData> roster, int house, int completedChallenges, int activePlayer)
        {
            SaveData data = CreateLevelStart(levelId, levelIndex, score, roster);
            data.checkpoint = completedChallenges == 15 ? "board-finished" : "board-round";
            data.levelProgress = house - 1;
            data.boardCompletedChallenges = completedChallenges;
            data.activePlayerIndex = activePlayer;
            return data;
        }
    }

    [Serializable]
    public sealed class SavedPlayerData
    {
        public string id;
        public string name;
        public Color color;
        public string characterId;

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
