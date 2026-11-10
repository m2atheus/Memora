using Memora.Core;
using Memora.Events;
using Memora.Models;
using Memora.Views;
using UnityEngine;

namespace Memora.Board
{
    [DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
    public sealed class PlayerPiece : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;
        [SerializeField] private BoardView boardView;
        [SerializeField] private string playerId;
        [SerializeField] private SpriteRenderer spriteRenderer;

        private void Awake()
        {
            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();
        }

        private void OnEnable()
        {
            if (gameManager == null || boardView == null)
            {
                Debug.LogError("PlayerPiece requer GameManager e BoardView.", this);
                return;
            }
            gameManager.Board.PieceMoved += OnPieceMoved;
            gameManager.Board.BoardChanged += Refresh;
            gameManager.Players.PlayersChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (gameManager == null)
                return;
            gameManager.Board.PieceMoved -= OnPieceMoved;
            gameManager.Board.BoardChanged -= Refresh;
            gameManager.Players.PlayersChanged -= Refresh;
        }

        private void OnPieceMoved(PieceMovedEvent movement)
        {
            if (movement.PlayerId == playerId)
                Refresh();
        }

        private void Refresh()
        {
            if (gameManager == null || boardView == null || spriteRenderer == null)
                return;
            bool hasPosition = gameManager.Board.TryGetPiecePosition(playerId, out BoardPosition position);
            spriteRenderer.enabled = hasPosition;
            if (!hasPosition)
                return;
            transform.position = boardView.LogicalToWorld(position);
            boardView.ApplySorting(spriteRenderer, position, 1);
            foreach (PlayerData player in gameManager.Players.Players)
            {
                if (player.Id == playerId)
                {
                    spriteRenderer.color = player.Color;
                    break;
                }
            }
        }
    }
}
