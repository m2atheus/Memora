using UnityEngine;

namespace Memora.Models
{
    [CreateAssetMenu(fileName = "Card", menuName = "Memora/Card")]
    public sealed class CardData : ScriptableObject
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private Sprite image;
        [SerializeField] private string associationId;
        [Tooltip("Carta educativa: a ilustração ocupa a face inteira, com moldura azul e legenda própria.")]
        [SerializeField] private bool illustratedFace;

        public string Id => id;
        public string DisplayName => displayName;
        public Sprite Image => image;
        public string AssociationId => associationId;
        /// <summary>Educational card (first phase): large illustration in a blue frame, name in the pill below.</summary>
        public bool IllustratedFace => illustratedFace;
        public bool IsValid => !string.IsNullOrWhiteSpace(id)
            && !string.IsNullOrWhiteSpace(associationId);

        /// <summary>
        /// A card built at runtime (not saved as an asset), e.g. one of the two copies of an educational image.
        /// The caller owns it and destroys it when the challenge that uses it ends.
        /// </summary>
        public static CardData CreateRuntime(string id, string displayName, Sprite image, string associationId, bool illustratedFace)
        {
            CardData card = CreateInstance<CardData>();
            card.id = id;
            card.displayName = displayName;
            card.image = image;
            card.associationId = associationId;
            card.illustratedFace = illustratedFace;
            card.name = id;
            card.hideFlags = HideFlags.DontSave;
            return card;
        }
    }
}
