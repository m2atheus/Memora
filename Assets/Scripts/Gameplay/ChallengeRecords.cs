using System;
using System.Collections.Generic;
using Memora.Models;

namespace Memora.Gameplay
{
    /// <summary>
    /// Rules for a player's saved, unfinished challenge (<see cref="SavedChallenge"/>). Pure logic: the record must
    /// describe a grid the game could have dealt at that house in its difficulty (same pairs and extra cards as
    /// <see cref="ChallengeComposition"/>), with unique cards and found pairs that come in twos. A record never
    /// adapts to another difficulty: one that does not match is rejected, not resized.
    /// </summary>
    public static class ChallengeRecords
    {
        /// <summary>Validates the record against its own difficulty (the default one when it names none).</summary>
        public static bool IsValid(SavedChallenge record)
            => record != null && TryGetDifficulty(record, ChallengePhases.DefaultDifficulty, out GameDifficulty own) && IsValid(record, own);

        /// <summary>
        /// Validates the record as part of a match played in <paramref name="matchDifficulty"/>. A record without a
        /// difficulty (written before difficulties existed) belongs to the match's difficulty; a record that names a
        /// different one is invalid.
        /// </summary>
        public static bool IsValid(SavedChallenge record, GameDifficulty matchDifficulty)
        {
            if (record == null || record.slots == null || string.IsNullOrEmpty(record.player) || record.player.Length > 128) return false;
            if (!TryGetDifficulty(record, matchDifficulty, out GameDifficulty difficulty) || difficulty != matchDifficulty) return false;
            if (record.house < 1 || record.house >= BoardJourney.HouseCount) return false;
            if (record.pairs != BoardJourney.PairCountFor(record.house, difficulty)) return false;
            int normals = 0, matched = 0;
            SpecialCardType special = SpecialCardType.None;
            var cards = new HashSet<string>(StringComparer.Ordinal);
            foreach (SavedChallengeSlot slot in record.slots)
            {
                if (slot == null || !TryParseKind(slot.kind, out MemoryCardKind kind)) return false;
                switch (kind)
                {
                    case MemoryCardKind.Normal:
                        if (string.IsNullOrEmpty(slot.card) || slot.card.Length > 128 || !cards.Add(slot.card)) return false;
                        normals++;
                        if (slot.done) matched++;
                        break;
                    case MemoryCardKind.Special:
                        if (special != SpecialCardType.None || !TryParseSpecial(slot.special, out special)) return false;
                        break;
                }
            }
            if (normals != record.pairs * 2 || matched % 2 != 0) return false;
            // A finished challenge is never kept: the player advanced and gets the next house's challenge.
            if (matched == normals) return false;
            return record.slots.Count == ChallengeComposition.ForHouse(record.house, record.pairs, special, difficulty).TotalCards;
        }

        /// <summary>
        /// Difficulty a record was dealt in: its own saved name, or <paramref name="fallback"/> when it has none.
        /// False for an unknown name.
        /// </summary>
        public static bool TryGetDifficulty(SavedChallenge record, GameDifficulty fallback, out GameDifficulty difficulty)
        {
            difficulty = fallback;
            if (record == null) return false;
            if (string.IsNullOrEmpty(record.difficulty)) return GameDifficulties.IsKnown(fallback);
            return GameDifficulties.TryParse(record.difficulty, out difficulty);
        }

        public static int MatchedPairs(SavedChallenge record)
        {
            int matched = 0;
            if (record?.slots != null)
                foreach (SavedChallengeSlot slot in record.slots)
                    if (slot != null && slot.done && slot.kind == nameof(MemoryCardKind.Normal)) matched++;
            return matched / 2;
        }

        public static bool TryParseKind(string value, out MemoryCardKind kind)
        {
            kind = MemoryCardKind.Normal;
            return !string.IsNullOrEmpty(value) && value.Length <= 16 && Enum.TryParse(value, false, out kind)
                && Enum.IsDefined(typeof(MemoryCardKind), kind);
        }

        public static bool TryParseSpecial(string value, out SpecialCardType type)
        {
            type = SpecialCardType.None;
            return !string.IsNullOrEmpty(value) && value.Length <= 32 && Enum.TryParse(value, false, out type)
                && Array.IndexOf(SpecialCardSettings.AllTypes, type) >= 0;
        }
    }
}
