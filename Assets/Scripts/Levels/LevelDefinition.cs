using System;
using System.Collections.Generic;
using Memora.Models;
using UnityEngine;

namespace Memora.Levels
{
    [CreateAssetMenu(fileName = "Level", menuName = "Memora/Level")]
    public sealed class LevelDefinition : ScriptableObject
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private LevelKind kind;
        [SerializeField] private string sceneName = "GameplayPrototype";
        [SerializeField, Min(1)] private int pointsPerMatch = 10;
        [SerializeField] private List<CardData> cards = new List<CardData>();

        public string Id => id;
        public string DisplayName => displayName;
        public LevelKind Kind => kind;
        public string SceneName => sceneName;
        public int PointsPerMatch => pointsPerMatch;
        public IReadOnlyList<CardData> Cards => cards.AsReadOnly();

        public bool TryValidate(out string error)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(displayName)
                || !Enum.IsDefined(typeof(LevelKind), kind) || pointsPerMatch < 1)
            {
                error = "O nível precisa de id, nome, tipo válido e pontuação positiva.";
                return false;
            }

            if (kind == LevelKind.Memory)
            {
                if (cards.Count < 2 || cards.Count % 2 != 0)
                {
                    error = "Memória requer uma quantidade par de cartas, com pelo menos duas.";
                    return false;
                }

                var ids = new HashSet<string>(StringComparer.Ordinal);
                var associations = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (CardData card in cards)
                {
                    if (card == null || !card.IsValid || !ids.Add(card.Id))
                    {
                        error = "As cartas precisam de ids únicos e associações preenchidas.";
                        return false;
                    }
                    associations.TryGetValue(card.AssociationId, out int count);
                    associations[card.AssociationId] = count + 1;
                }
                foreach (int count in associations.Values)
                {
                    if (count % 2 != 0)
                    {
                        error = "Cada associação precisa de uma quantidade par de cartas.";
                        return false;
                    }
                }
            }
            error = string.Empty;
            return true;
        }
    }
}
