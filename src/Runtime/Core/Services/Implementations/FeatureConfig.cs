#nullable enable
using Godot;

namespace Core.Services.Implementations
{
    /// <summary>
    /// Resource containing configuration data for runtime feature toggles.
    /// Saved at <c>res://FeatureConfig.tres</c> and edited via the Godot Inspector.
    /// </summary>
    [Tool]
    [GlobalClass]
    public partial class FeatureConfig : Resource
    {
        #region Properties

        /// <summary>
        /// Gets or sets a value indicating whether combat pause mechanics are enabled.
        /// </summary>
        [ExportGroup("Gameplay Mechanics")]
        [Export]
        public bool CombatPause { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether grounded vertical jumping is enabled.
        /// </summary>
        [ExportGroup("Gameplay Mechanics")]
        [Export]
        public bool EnableJumping { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether crouching locomotion and dynamic collider lowering are enabled.
        /// </summary>
        [ExportGroup("Gameplay Mechanics")]
        [Export]
        public bool EnableCrouching { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether pure-forward sprinting locomotion is enabled.
        /// </summary>
        [ExportGroup("Gameplay Mechanics")]
        [Export]
        public bool EnableSprinting { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the chromatic aberration shader effect is enabled.
        /// </summary>
        [ExportGroup("Post-Processing")]
        [Export]
        public bool ChromaticAberration { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the glitch post-processing effect is enabled.
        /// </summary>
        [ExportGroup("Post-Processing")]
        [Export]
        public bool GlitchEffect { get; set; } = false;

        /// <summary>
        /// Gets or sets a value indicating whether developer tools are enabled in debug builds.
        /// </summary>
        [ExportGroup("Debugging & Bisect")]
        [Export]
        public bool EnableDebugTools { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether developer tools remain active in exported release builds.
        /// Can also be enabled via <c>user://settings.cfg</c> (<c>[debug] enable_debug_tools=true</c>).
        /// </summary>
        [ExportGroup("Debugging & Bisect")]
        [Export]
        public bool AllowDebugToolsInRelease { get; set; } = false;

        /// <summary>
        /// Gets or sets a value indicating whether background music is enabled.
        /// </summary>
        [ExportGroup("Audio & Music")]
        [Export]
        public bool EnableMusic { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the center-screen HUD crosshair is displayed.
        /// </summary>
        [ExportGroup("UI & HUD")]
        [Export]
        public bool ShowCrosshair { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether runtime Pause Menu character model selection is enabled.
        /// </summary>
        [ExportGroup("UI & HUD")]
        [Export]
        public bool EnableCharacterSelection { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the <c>F1</c>/<c>F3</c> showcase onboarding and telemetry overlay is enabled.
        /// </summary>
        [ExportGroup("UI & HUD")]
        [Export]
        public bool EnableShowcaseOverlay { get; set; } = true;

        #endregion Properties
    }
}
