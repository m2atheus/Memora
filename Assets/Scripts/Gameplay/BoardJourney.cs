using System;

namespace Memora.Gameplay
{
    /// <summary>Cooperative progress only. BoardManager owns each player's logical position.</summary>
    public sealed class BoardJourney
    {
        public const int HouseCount = 15;
        public int CurrentHouse { get; private set; } = 1;
        public int CompletedChallenges { get; private set; }
        public bool IsFinished => CompletedChallenges == HouseCount;
        public int PairCount => CurrentHouse <= 5 ? 2 : CurrentHouse <= 10 ? 3 : 4;
        public float Progress => (float)CompletedChallenges / HouseCount;
        public void Reset() => Restore(1, 0);
        public void Restore(int house, int completed)
        {
            if (house < 1 || house > HouseCount || completed < 0 || completed > HouseCount
                || house != Math.Min(completed + 1, HouseCount)) throw new ArgumentOutOfRangeException(nameof(house));
            CurrentHouse = house;
            CompletedChallenges = completed;
        }
        public bool TryCompleteChallenge()
        {
            if (IsFinished) return false;
            CompletedChallenges++;
            CurrentHouse = Math.Min(CompletedChallenges + 1, HouseCount);
            return true;
        }
    }
}
