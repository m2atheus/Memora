using System;
using System.Collections.Generic;
using Memora.Levels;

namespace Memora.Core
{
    public sealed class LevelManager
    {
        private readonly List<LevelDefinition> levels = new List<LevelDefinition>();

        public IReadOnlyList<LevelDefinition> Levels => levels.AsReadOnly();
        public int CurrentIndex { get; private set; } = -1;
        public LevelDefinition CurrentLevel => CurrentIndex >= 0 ? levels[CurrentIndex] : null;
        public bool IsLastLevel => CurrentIndex >= 0 && CurrentIndex == levels.Count - 1;
        public event Action<LevelDefinition, int> LevelChanged;

        public static bool TryValidate(IReadOnlyList<LevelDefinition> sequence, out string error)
        {
            if (sequence == null || sequence.Count == 0)
            {
                error = "Configure pelo menos um nível.";
                return false;
            }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (LevelDefinition level in sequence)
            {
                if (level == null)
                {
                    error = "A sequência contém um nível sem referência.";
                    return false;
                }
                if (!level.TryValidate(out error))
                    return false;
                if (!ids.Add(level.Id))
                {
                    error = "Os ids dos níveis devem ser únicos.";
                    return false;
                }
            }
            error = string.Empty;
            return true;
        }

        public void Configure(IReadOnlyList<LevelDefinition> sequence, int startIndex = 0)
        {
            if (!TryValidate(sequence, out string error))
                throw new ArgumentException(error, nameof(sequence));
            if (startIndex < 0 || startIndex >= sequence.Count)
                throw new ArgumentOutOfRangeException(nameof(startIndex));
            // Copy before clearing: Configure(Levels) is also safe.
            var copy = new List<LevelDefinition>(sequence);
            levels.Clear();
            levels.AddRange(copy);
            CurrentIndex = startIndex;
            LevelChanged?.Invoke(CurrentLevel, CurrentIndex);
        }

        public bool TryAdvance()
        {
            if (CurrentIndex < 0 || IsLastLevel)
                return false;
            CurrentIndex++;
            LevelChanged?.Invoke(CurrentLevel, CurrentIndex);
            return true;
        }
    }
}
