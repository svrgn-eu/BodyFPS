#nullable enable

namespace Core.Services.Contracts
{
    /// <summary>
    /// Contract for a service that manages feature toggles and configuration flags.
    /// </summary>
    public interface IFeatureService
    {
        #region Properties

        /// <summary>
        /// Gets a value indicating whether the combat pause mechanic is enabled.
        /// </summary>
        bool IsCombatPauseEnabled { get; }

        /// <summary>
        /// Gets a value indicating whether grounded vertical jumping is enabled.
        /// </summary>
        bool IsJumpingEnabled { get; }

        /// <summary>
        /// Gets a value indicating whether crouching locomotion and dynamic collider lowering are enabled.
        /// </summary>
        bool IsCrouchingEnabled { get; }

        /// <summary>
        /// Gets a value indicating whether pure-forward sprinting locomotion is enabled.
        /// </summary>
        bool IsSprintingEnabled { get; }

        /// <summary>
        /// Gets a value indicating whether the chromatic aberration post-processing effect is enabled.
        /// </summary>
        bool IsChromaticAberrationEnabled { get; }

        /// <summary>
        /// Gets a value indicating whether the glitch post-processing effect is enabled.
        /// </summary>
        bool IsGlitchEffectEnabled { get; }

        /// <summary>
        /// Gets a value indicating whether debugging tools are globally enabled.
        /// </summary>
        bool IsDebugToolsEnabled { get; }

        /// <summary>
        /// Gets a value indicating whether background music is enabled in menus and gameplay.
        /// </summary>
        bool IsMusicEnabled { get; }

        /// <summary>
        /// Gets a value indicating whether the center-screen HUD crosshair is enabled.
        /// </summary>
        bool IsCrosshairEnabled { get; }

        /// <summary>
        /// Gets a value indicating whether runtime Pause Menu character model selection is enabled.
        /// </summary>
        bool IsCharacterSelectionEnabled { get; }

        /// <summary>
        /// Gets a value indicating whether the <c>F1</c>/<c>F3</c> showcase onboarding and telemetry overlay is enabled.
        /// </summary>
        bool IsShowcaseOverlayEnabled { get; }

        #endregion Properties

        #region Methods

        /// <summary>
        /// Checks if a generic feature flag is enabled by its string key.
        /// </summary>
        /// <param name="featureName">The name of the feature flag to inspect.</param>
        /// <returns><c>true</c> if enabled; otherwise, <c>false</c>.</returns>
        bool IsFeatureEnabled(string featureName);

        #endregion Methods
    }
}
