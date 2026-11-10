using System;
using UnityEngine;

namespace Memora.Models
{
    [Serializable]
    public sealed class BoardTileData
    {
        [SerializeField] private BoardPosition position;
        [SerializeField] private bool isWalkable = true;
        [SerializeField] private string challengeId;

        public BoardPosition Position => position;
        public bool IsWalkable => isWalkable;
        public string ChallengeId => challengeId;

        public BoardTileData(BoardPosition position, bool isWalkable = true, string challengeId = "")
        {
            this.position = position;
            this.isWalkable = isWalkable;
            this.challengeId = challengeId ?? string.Empty;
        }
    }
}
