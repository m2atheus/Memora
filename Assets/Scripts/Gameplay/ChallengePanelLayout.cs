using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>
    /// Geometry of the gameplay screen in the 1760x960 content space (the CanvasScaler + MenuLayoutFitter map every
    /// 16:9 resolution - 1280x720, 1600x900, 1920x1080 - onto this same space, and shrink it uniformly on other
    /// aspect ratios, so nothing here can be cut off). Pure math: the HUD row, and a challenge panel sized around
    /// its card grid, between 75% and 88% of the content, always below the HUD and inside the content.
    /// </summary>
    public readonly struct ChallengePanelLayout
    {
        public const float ContentWidth = 1760f, ContentHeight = 960f;
        /// <summary>HUD row: distance from the top edge of the content and height (every HUD element shares it).</summary>
        public const float HudTop = 10f, HudHeight = 84f;
        /// <summary>Air between the HUD row and the challenge panel.</summary>
        public const float HudGap = 10f;
        /// <summary>Panel chrome: side margins of the grid, compact header (title + instruction/pairs) and feedback strip.</summary>
        public const float SideMargin = 40f, HeaderHeight = 136f, FooterHeight = 74f;
        /// <summary>Cards may grow up to 120% of their authored 192x214 size when the grid has room.</summary>
        public const float MaxCardScale = 1.2f;
        /// <summary>Preferred resting position of a short panel (slightly below centre, under the HUD).</summary>
        public const float RestingY = -32f;
        public static readonly Vector2 MinSize = new Vector2(1320f, 700f);
        public static readonly Vector2 MaxSize = new Vector2(1540f, 840f);

        /// <summary>Largest grid the panel can host: 1460x630.</summary>
        public static Vector2 MaxGridArea => new Vector2(MaxSize.x - 2f * SideMargin, MaxSize.y - HeaderHeight - FooterHeight);
        /// <summary>Lowest y of the HUD row (content space, centre origin).</summary>
        public static float HudBottom => ContentHeight * .5f - HudTop - HudHeight;
        public static float HudCenterY => ContentHeight * .5f - HudTop - HudHeight * .5f;

        public Vector2 Size { get; }
        /// <summary>Panel centre in content space.</summary>
        public Vector2 Center { get; }
        public float Top => Size.y * .5f;
        /// <summary>Grid centre relative to the panel centre: in the middle of the space between header and footer.</summary>
        public Vector2 GridCenter => new Vector2(0f, ((Top - HeaderHeight) + (-Top + FooterHeight)) * .5f);
        public Vector2 GridArea => new Vector2(Size.x - 2f * SideMargin, Size.y - HeaderHeight - FooterHeight);
        public Rect ContentRect => new Rect(Center - Size * .5f, Size);

        private ChallengePanelLayout(Vector2 size, Vector2 center) { Size = size; Center = center; }

        public static ChallengePanelLayout For(Vector2 gridSize)
        {
            var size = new Vector2(
                Mathf.Clamp(gridSize.x + 2f * SideMargin, MinSize.x, MaxSize.x),
                Mathf.Clamp(gridSize.y + HeaderHeight + FooterHeight, MinSize.y, MaxSize.y));
            float topLimit = HudBottom - HudGap;
            return new ChallengePanelLayout(size, new Vector2(0f, Mathf.Min(RestingY, topLimit - size.y * .5f)));
        }
    }
}
