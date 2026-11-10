using Memora.Models;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>Original sprite on a bottom-centred UI pivot. Identity is independent of its visual slot.</summary>
    public sealed class BoardPieceUI : MonoBehaviour
    {
        [SerializeField] private Image portrait;
        private RectTransform board;
        private Vector2 normalizedPosition;
        private float normalizedBaseWidth = .05f;
        private float baseWidthRatio = 1f;
        private Vector2 lastBoardSize;
        public PlayerData Player { get; private set; }
        public RectTransform Rect => (RectTransform)transform;
        public Vector2 NormalizedPosition => normalizedPosition;
        public float NormalizedBaseWidth => normalizedBaseWidth;

        public void Bind(PlayerData player, Sprite sprite, RectTransform boardRect, float baseRatio = 1f)
        {
            Player = player;
            board = boardRect;
            baseWidthRatio = Mathf.Clamp(baseRatio, .5f, 1f);
            portrait.sprite = sprite;
            portrait.color = Color.white;
            portrait.preserveAspect = true;
            Rect.anchorMin = Rect.anchorMax = new Vector2(.5f, .5f);
            Rect.pivot = new Vector2(.5f, 0f);
            gameObject.name = "Piece_" + player.Id;
        }
        public void Place(Vector2 normalized, float baseWidth)
        {
            normalizedPosition = normalized;
            normalizedBaseWidth = baseWidth;
            RefreshPlacement();
        }
        private void LateUpdate()
        {
            // Idle pieces only need to update after a change to the board rectangle.
            if (board != null && lastBoardSize != board.rect.size) RefreshPlacement();
        }
        private void RefreshPlacement()
        {
            if (board == null || portrait.sprite == null) return;
            lastBoardSize = board.rect.size;
            float width = board.rect.width * normalizedBaseWidth / baseWidthRatio;
            Rect.sizeDelta = new Vector2(width, width * portrait.sprite.rect.height / portrait.sprite.rect.width);
            Rect.anchoredPosition = new Vector2((normalizedPosition.x - .5f) * board.rect.width,
                (normalizedPosition.y - .5f) * board.rect.height);
        }
    }
}
