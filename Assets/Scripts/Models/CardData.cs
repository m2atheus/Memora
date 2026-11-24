using UnityEngine;

namespace Memora.Models
{
    /// <summary>Role of a card in "Perguntas e Respostas" (third phase); None for every other card.</summary>
    public enum CardRole
    {
        None = 0,
        Question = 1,
        Answer = 2
    }

    [CreateAssetMenu(fileName = "Card", menuName = "Memora/Card")]
    public sealed class CardData : ScriptableObject
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private Sprite image;
        [SerializeField] private string associationId;
        [Tooltip("Carta educativa: a ilustração ocupa a face inteira, com moldura azul e legenda própria.")]
        [SerializeField] private bool illustratedFace;
        [Tooltip("A imagem já é a face inteira da carta (moldura, ilustração e nome): nada é desenhado por cima.")]
        [SerializeField] private bool fullCardArt;
        [Tooltip("Perguntas e Respostas: a carta é a pergunta ou a resposta de um par (o texto é a legenda).")]
        [SerializeField] private CardRole role;

        public string Id => id;
        /// <summary>
        /// "Perguntas e Respostas" (third phase): the card is a question or an answer; its text is
        /// <see cref="DisplayName"/> and <see cref="Image"/> is its illustration. None for the other phases.
        /// </summary>
        public CardRole Role => role;
        public string DisplayName => displayName;
        public Sprite Image => image;
        public string AssociationId => associationId;
        /// <summary>Educational card (first phase): large illustration in a blue frame, name in the pill below.</summary>
        public bool IllustratedFace => illustratedFace;
        /// <summary>
        /// Connection card (second phase): the image is the complete face, with its own blue frame, illustration and
        /// name, so the card adds no frame, sheet or caption of its own (the name is never drawn twice).
        /// </summary>
        public bool FullCardArt => fullCardArt;
        public bool IsValid => !string.IsNullOrWhiteSpace(id)
            && !string.IsNullOrWhiteSpace(associationId);

        /// <summary>
        /// A card built at runtime (not saved as an asset), e.g. one of the two copies of an educational image.
        /// The caller owns it and destroys it when the challenge that uses it ends.
        /// </summary>
        public static CardData CreateRuntime(string id, string displayName, Sprite image, string associationId, bool illustratedFace)
            => CreateRuntime(id, displayName, image, associationId, illustratedFace, false);

        /// <summary>Same as above; <paramref name="fullCardArt"/> marks an image that already is the whole face.</summary>
        public static CardData CreateRuntime(string id, string displayName, Sprite image, string associationId, bool illustratedFace, bool fullCardArt)
            => CreateRuntime(id, displayName, image, associationId, illustratedFace, fullCardArt, CardRole.None);

        /// <summary>Same; <paramref name="role"/> marks a question or an answer card of the third phase.</summary>
        public static CardData CreateRuntime(string id, string displayName, Sprite image, string associationId, bool illustratedFace, bool fullCardArt, CardRole role)
        {
            CardData card = CreateInstance<CardData>();
            card.id = id;
            card.displayName = displayName;
            card.image = image;
            card.associationId = associationId;
            card.illustratedFace = illustratedFace;
            card.fullCardArt = fullCardArt;
            card.role = role;
            card.name = id;
            card.hideFlags = HideFlags.DontSave;
            return card;
        }
    }
}
