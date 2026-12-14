#nullable enable

namespace Scripts.Core
{
    /// <summary>
    /// Pure C# deterministic layout and visibility helpers for centering the <c>32x32</c> HUD crosshair on screen.
    /// </summary>
    public static class CrosshairLayout
    {
        #region Properties

        /// <summary>
        /// Canonical width in pixels of <c>IcnCrosshair.png</c>.
        /// </summary>
        public const float DefaultIconWidth = 32.0f;

        /// <summary>
        /// Canonical height in pixels of <c>IcnCrosshair.png</c>.
        /// </summary>
        public const float DefaultIconHeight = 32.0f;

        #endregion Properties

        #region Methods

        #region ComputeCenteredBounds
        /// <summary>
        /// Computes exact centered pixel bounds placing an icon of <paramref name="iconWidth"/> by
        /// <paramref name="iconHeight"/> at the geometric midpoint of a viewport of
        /// <paramref name="viewportWidth"/> by <paramref name="viewportHeight"/>.
        /// Non-finite or non-positive inputs safely fall back to finite defaults.
        /// </summary>
        /// <param name="viewportWidth">Active viewport width in pixels.</param>
        /// <param name="viewportHeight">Active viewport height in pixels.</param>
        /// <param name="iconWidth">Crosshair icon width in pixels (defaults to <c>32.0f</c>).</param>
        /// <param name="iconHeight">Crosshair icon height in pixels (defaults to <c>32.0f</c>).</param>
        /// <returns>The computed <see cref="CrosshairBounds"/>.</returns>
        public static CrosshairBounds ComputeCenteredBounds(
            float viewportWidth,
            float viewportHeight,
            float iconWidth = CrosshairLayout.DefaultIconWidth,
            float iconHeight = CrosshairLayout.DefaultIconHeight)
        {
            CrosshairBounds result = default;

            float safeViewportWidth = float.IsFinite(viewportWidth) && viewportWidth > 0.0f
                ? viewportWidth
                : 0.0f;
            float safeViewportHeight = float.IsFinite(viewportHeight) && viewportHeight > 0.0f
                ? viewportHeight
                : 0.0f;
            float safeIconWidth = float.IsFinite(iconWidth) && iconWidth > 0.0f
                ? iconWidth
                : CrosshairLayout.DefaultIconWidth;
            float safeIconHeight = float.IsFinite(iconHeight) && iconHeight > 0.0f
                ? iconHeight
                : CrosshairLayout.DefaultIconHeight;

            float centerX = safeViewportWidth * 0.5f;
            float centerY = safeViewportHeight * 0.5f;
            float offsetLeft = centerX - (safeIconWidth * 0.5f);
            float offsetTop = centerY - (safeIconHeight * 0.5f);

            result = new CrosshairBounds(
                centerX,
                centerY,
                offsetLeft,
                offsetTop,
                safeIconWidth,
                safeIconHeight);

            return result;
        }
        #endregion ComputeCenteredBounds

        #region ShouldBeVisible
        /// <summary>
        /// Determines whether the HUD crosshair should be visible given the active feature toggle
        /// and mouse cursor capture state.
        /// </summary>
        /// <param name="isFeatureEnabled">Whether <c>ShowCrosshair</c> is enabled in <c>IFeatureService</c>.</param>
        /// <param name="isMouseCaptured">Whether <c>Input.MouseMode</c> is currently <c>Captured</c>.</param>
        /// <param name="hideWhenMouseVisible">Whether the crosshair should hide when the OS cursor is released.</param>
        /// <returns><c>true</c> if the crosshair widget should be rendered; otherwise, <c>false</c>.</returns>
        public static bool ShouldBeVisible(
            bool isFeatureEnabled,
            bool isMouseCaptured,
            bool hideWhenMouseVisible)
        {
            bool result = false;

            if (isFeatureEnabled)
            {
                if (!hideWhenMouseVisible || isMouseCaptured)
                {
                    result = true;
                }
                else
                {
                    //Do nothing
                }
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion ShouldBeVisible

        #region ShouldBeVisibleDuringGameplay
        /// <summary>
        /// Determines whether the HUD crosshair should be visible given the active feature toggle,
        /// mouse cursor capture state, and modal system pause state.
        /// </summary>
        /// <param name="isFeatureEnabled">Whether <c>ShowCrosshair</c> is enabled in <c>IFeatureService</c>.</param>
        /// <param name="isMouseCaptured">Whether <c>Input.MouseMode</c> is currently <c>Captured</c>.</param>
        /// <param name="hideWhenMouseVisible">Whether the crosshair should hide when the OS cursor is released.</param>
        /// <param name="isSystemPaused">Whether modal system pause (e.g., <c>ScrPauseMenu</c>) is active.</param>
        /// <returns><c>true</c> if the crosshair widget should be rendered; otherwise, <c>false</c>.</returns>
        public static bool ShouldBeVisibleDuringGameplay(
            bool isFeatureEnabled,
            bool isMouseCaptured,
            bool hideWhenMouseVisible,
            bool isSystemPaused)
        {
            bool result = false;

            if (!isSystemPaused)
            {
                result = CrosshairLayout.ShouldBeVisible(
                    isFeatureEnabled,
                    isMouseCaptured,
                    hideWhenMouseVisible);
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion ShouldBeVisibleDuringGameplay

        #endregion Methods
    }
}
