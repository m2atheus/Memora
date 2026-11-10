using System;
using System.Collections.Generic;

namespace Memora.Gameplay
{
    /// <summary>
    /// Individual progress of every participant, indexed like the roster. Each player walks from house 1 to the
    /// arrival (house 15) on their own turns; the team finishes only when everyone has arrived.
    /// </summary>
    public sealed class BoardJourney
    {
        public const int HouseCount = 15;
        private int[] houses = Array.Empty<int>();

        public int PlayerCount => houses.Length;
        public IReadOnlyList<int> Houses => houses;
        public bool IsFinished => houses.Length > 0 && FinishedCount == houses.Length;
        public int FinishedCount
        {
            get { int count = 0; foreach (int house in houses) if (house == HouseCount) count++; return count; }
        }
        /// <summary>Houses walked by the whole team, from 0 to 14 per player.</summary>
        public int StepsTaken
        {
            get { int steps = 0; foreach (int house in houses) steps += house - 1; return steps; }
        }
        public float Progress => houses.Length == 0 ? 0f : (float)StepsTaken / ((HouseCount - 1) * houses.Length);

        /// <summary>Difficulty depends only on the given player's own house: 1-5 initial, 6-10 intermediate, 11-15 advanced.</summary>
        public static int PairCountFor(int house) => house <= 5 ? 2 : house <= 10 ? 3 : 4;

        public void Configure(int playerCount)
        {
            if (playerCount < 1) throw new ArgumentOutOfRangeException(nameof(playerCount));
            houses = new int[playerCount];
            for (int i = 0; i < houses.Length; i++) houses[i] = 1;
        }

        public void Restore(IReadOnlyList<int> values)
        {
            if (values == null || values.Count != houses.Length) throw new ArgumentException("One house per player is required.", nameof(values));
            foreach (int house in values)
                if (house < 1 || house > HouseCount) throw new ArgumentOutOfRangeException(nameof(values));
            for (int i = 0; i < houses.Length; i++) houses[i] = values[i];
        }

        public int HouseOf(int player)
        {
            if (player < 0 || player >= houses.Length) throw new ArgumentOutOfRangeException(nameof(player));
            return houses[player];
        }

        public bool IsPlayerFinished(int player) => HouseOf(player) == HouseCount;

        /// <summary>Moves one player a single house. Never goes past the arrival.</summary>
        public bool TryAdvance(int player)
        {
            if (player < 0 || player >= houses.Length || houses[player] >= HouseCount) return false;
            houses[player]++;
            return true;
        }
    }
}
