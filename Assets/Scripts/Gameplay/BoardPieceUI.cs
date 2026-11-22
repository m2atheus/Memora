using Memora.Models;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>
    /// Original sprite on a bottom-centred UI pivot. Identity is independent of its visual slot.
    /// Presentation only: a subtle idle "breath" (feet stay on the board), a livelier pulse and a marker for the
    /// active player, and squash/stretch driven by BoardPathView while hopping between houses.
    /// </summary>
    public sealed class BoardPieceUI : MonoBehaviour
    {
        [SerializeField] private Image portrait;
        private RectTransform board;
        private Vector2 normalizedPosition;
        private float normalizedBaseWidth = .05f;
        private float baseWidthRatio = 1f;
        private Vector2 lastBoardSize;
        private RectTransform indicator;
        private Vector2 motionScale = Vector2.one;
        private bool inMotion;
        private float idlePhase;
        public PlayerData Player { get; private set; }
        public RectTransform Rect => (RectTransform)transform;
        public Vector2 NormalizedPosition => normalizedPosition;
        public float NormalizedBaseWidth => normalizedBaseWidth;
        public bool IsHighlighted => indicator != null && indicator.gameObject.activeSelf;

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
            // Different phases keep a group from breathing in unison.
            idlePhase = (player.Id.GetHashCode() & 1023) / 1023f * Mathf.PI * 2f;
        }
        /// <summary>Ground height used for depth sorting; differs from the drawn position only while hopping.</summary>
        public float DepthY { get; private set; }
        public void Place(Vector2 normalized, float baseWidth) => Place(normalized, baseWidth, normalized.y);
        public void Place(Vector2 normalized, float baseWidth, float groundY)
        {
            normalizedPosition = normalized;
            normalizedBaseWidth = baseWidth;
            DepthY = groundY;
            RefreshPlacement();
        }

        /// <summary>Squash/stretch while hopping. <paramref name="moving"/> false returns to the idle animation.</summary>
        public void SetMotion(Vector2 scale, bool moving)
        {
            motionScale = scale;
            inMotion = moving;
        }

        /// <summary>A player who withdrew: the piece stays on its house, faded and greyed, so it reads as "out".</summary>
        public void SetWithdrawn(bool withdrawn)
        {
            IsWithdrawn = withdrawn;
            portrait.color = withdrawn ? new Color(.7f, .72f, .78f, .45f) : Color.white;
            if (withdrawn) SetHighlighted(false);
        }
        public bool IsWithdrawn { get; private set; }

        /// <summary>Shows a small marker above the head. The character sprite itself is never altered.</summary>
        public void SetHighlighted(bool highlighted)
        {
            if (!highlighted && indicator == null) return;
            if (indicator == null) CreateIndicator();
            indicator.gameObject.SetActive(highlighted);
            RefreshIndicator();
        }
        private void LateUpdate()
        {
            // Placement only changes with the board rectangle; the per-frame work is a tiny scale tweak.
            if (board != null && lastBoardSize != board.rect.size) RefreshPlacement();
            Vector2 scale = motionScale;
            if (!inMotion)
            {
                bool active = IsHighlighted;
                float wave = Mathf.Sin(Time.unscaledTime * (active ? 3.1f : 2.1f) + idlePhase);
                float amount = active ? .028f : .012f;
                scale = new Vector2(1f - wave * amount * .5f, 1f + wave * amount);
            }
            Rect.localScale = new Vector3(scale.x, scale.y, 1f);
            if (IsHighlighted) RefreshIndicator();
        }
        private void CreateIndicator()
        {
            var marker = new GameObject("ActiveIndicator", typeof(RectTransform), typeof(Image));
            indicator = (RectTransform)marker.transform;
            indicator.SetParent(transform, false);
            indicator.anchorMin = indicator.anchorMax = new Vector2(.5f, 1f);
            indicator.pivot = new Vector2(.5f, 0f);
            Image image = marker.GetComponent<Image>();
            image.sprite = ProceduralSprites.Arrow;
            image.raycastTarget = false;
            image.preserveAspect = true;
        }
        private void RefreshIndicator()
        {
            if (indicator == null) return;
            float width = Mathf.Max(18f, Rect.rect.width * .3f);
            indicator.sizeDelta = new Vector2(width, width * .8f);
            // Gentle bob, a few pixels only.
            indicator.anchoredPosition = new Vector2(0f, width * .12f + Mathf.Sin(Time.unscaledTime * 3.2f) * width * .1f);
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
