using System;

namespace Memora.Core
{
    /// <summary>Collective runtime score; no individual ranking or asset mutation.</summary>
    public sealed class ScoreManager
    {
        public int Score { get; private set; }
        public event Action<int> ScoreChanged;

        public void AddPoints(int points)
        {
            if (points < 0)
                throw new ArgumentOutOfRangeException(nameof(points));
            if (points == 0)
                return;

            Score = checked(Score + points);
            ScoreChanged?.Invoke(Score);
        }

        public void Reset()
        {
            if (Score == 0)
                return;
            Score = 0;
            ScoreChanged?.Invoke(Score);
        }
    }
}
