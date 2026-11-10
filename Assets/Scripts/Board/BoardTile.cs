using Memora.Core;
using Memora.Models;
using Memora.Views;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Memora.Board
{
    [DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
    public sealed class BoardTile : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private GameManager gameManager;
        [SerializeField] private BoardView boardView;
        [SerializeField] private BoardPosition position;
        [SerializeField] private SpriteRenderer spriteRenderer;

        public BoardPosition Position => position;

        private void Start()
        {
            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();
            if (gameManager == null || boardView == null)
            {
                Debug.LogError("BoardTile requer GameManager e BoardView.", this);
                return;
            }
            transform.position = boardView.LogicalToWorld(position);
            boardView.ApplySorting(spriteRenderer, position);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (isActiveAndEnabled && eventData.button == PointerEventData.InputButton.Left
                && gameManager != null && gameManager.IsPlaying)
                gameManager.Board.TrySelectTile(position);
        }
    }
}
