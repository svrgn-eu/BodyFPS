#nullable enable

namespace Scripts.Core
{
    /// <summary>
    /// Represents computed viewport-centered bounding coordinates for the 2D HUD crosshair widget.
    /// </summary>
    public readonly struct CrosshairBounds
    {
        #region Properties

        /// <summary>
        /// Gets the horizontal viewport midpoint coordinate in pixels.
        /// </summary>
        public float CenterX { get; }

        /// <summary>
        /// Gets the vertical viewport midpoint coordinate in pixels.
        /// </summary>
        public float CenterY { get; }

        /// <summary>
        /// Gets the top-left X coordinate in pixels placing the icon midpoint at <see cref="CenterX"/>.
        /// </summary>
        public float OffsetLeft { get; }

        /// <summary>
        /// Gets the top-left Y coordinate in pixels placing the icon midpoint at <see cref="CenterY"/>.
        /// </summary>
        public float OffsetTop { get; }

        /// <summary>
        /// Gets the sanitized icon width in pixels.
        /// </summary>
        public float Width { get; }

        /// <summary>
        /// Gets the sanitized icon height in pixels.
        /// </summary>
        public float Height { get; }

        #endregion Properties

        #region Construction

        #region CrosshairBounds
        /// <summary>
        /// Initializes a new instance of the <see cref="CrosshairBounds"/> struct.
        /// </summary>
        /// <param name="centerX">Horizontal viewport midpoint in pixels.</param>
        /// <param name="centerY">Vertical viewport midpoint in pixels.</param>
        /// <param name="offsetLeft">Top-left X coordinate in pixels.</param>
        /// <param name="offsetTop">Top-left Y coordinate in pixels.</param>
        /// <param name="width">Sanitized icon width in pixels.</param>
        /// <param name="height">Sanitized icon height in pixels.</param>
        public CrosshairBounds(
            float centerX,
            float centerY,
            float offsetLeft,
            float offsetTop,
            float width,
            float height)
        {
            this.CenterX = centerX;
            this.CenterY = centerY;
            this.OffsetLeft = offsetLeft;
            this.OffsetTop = offsetTop;
            this.Width = width;
            this.Height = height;
        }
        #endregion CrosshairBounds

        #endregion Construction
    }
}
