#nullable enable
using System.Collections.Generic;
using Core.Services.Contracts;
#if GODOT
using Godot;
#endif

namespace Core.Services.Implementations
{
    /// <summary>
    /// Implementation of the feature toggle service to enable or disable application features at runtime.
    /// Caches typed boolean flags at construction for zero-allocation per-frame reads and reads
    /// release debug overrides from <see cref="ISettingsService"/>.
    /// </summary>
    public class FeatureService : IFeatureService
    {
        #region Properties

        /// <summary>
        /// Gets the resolved dictionary of feature flag values for string-keyed lookups.
        /// </summary>
        private Dictionary<string, bool> FeatureFlags { get; }

        /// <inheritdoc />
        public bool IsCombatPauseEnabled { get; }

        /// <inheritdoc />
        public bool IsJumpingEnabled { get; }

        /// <inheritdoc />
        public bool IsCrouchingEnabled { get; }

        /// <inheritdoc />
        public bool IsSprintingEnabled { get; }

        /// <inheritdoc />
        public bool IsChromaticAberrationEnabled { get; }

        /// <inheritdoc />
        public bool IsGlitchEffectEnabled { get; }

        /// <inheritdoc />
        public bool IsDebugToolsEnabled { get; }

        /// <inheritdoc />
        public bool IsMusicEnabled { get; }

        /// <inheritdoc />
        public bool IsCrosshairEnabled { get; }

        /// <inheritdoc />
        public bool IsCharacterSelectionEnabled { get; }

        /// <inheritdoc />
        public bool IsShowcaseOverlayEnabled { get; }

        #endregion Properties

        #region Construction

        #region FeatureService
        /// <summary>
        /// Initializes a new instance of the <see cref="FeatureService"/> class with default headless settings.
        /// </summary>
        public FeatureService()
            : this(null)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="FeatureService"/> class, loading configuration
        /// from <c>res://FeatureConfig.tres</c> and resolving release debug overrides via <paramref name="settingsService"/>.
        /// </summary>
        /// <param name="settingsService">Optional centralized settings service.</param>
        public FeatureService(ISettingsService? settingsService)
        {
            this.FeatureFlags = new Dictionary<string, bool>();

            bool hiddenDebugOverride = settingsService != null && settingsService.IsDebugToolsOverrideEnabled;
#if GODOT
            FeatureConfig? config = null;

            if (GodotEngineHelper.IsEngineInitialized())
            {
                config = ResourceLoader.Load<FeatureConfig>("res://FeatureConfig.tres");
            }
            else
            {
                //Do nothing
            }

            if (config != null)
            {
                this.FeatureFlags["CombatPause"] = config.CombatPause;
                this.FeatureFlags["EnableJumping"] = config.EnableJumping;
                this.FeatureFlags["EnableCrouching"] = config.EnableCrouching;
                this.FeatureFlags["EnableSprinting"] = config.EnableSprinting;
                this.FeatureFlags["ChromaticAberration"] = config.ChromaticAberration;
                this.FeatureFlags["GlitchEffect"] = config.GlitchEffect;
                this.FeatureFlags["EnableDebugTools"] = this.ResolveDebugToolsEnabled(
                    config.EnableDebugTools,
                    config.AllowDebugToolsInRelease,
                    hiddenDebugOverride);
                this.FeatureFlags["EnableMusic"] = config.EnableMusic;
                this.FeatureFlags["ShowCrosshair"] = config.ShowCrosshair;
                this.FeatureFlags["EnableCharacterSelection"] = config.EnableCharacterSelection;
                this.FeatureFlags["EnableShowcaseOverlay"] = config.EnableShowcaseOverlay;
            }
            else
            {
                this.PopulateDefaultFlags(hiddenDebugOverride);
            }
#else
            this.PopulateDefaultFlags(hiddenDebugOverride);
#endif
            this.IsCombatPauseEnabled = this.IsFeatureEnabled("CombatPause");
            this.IsJumpingEnabled = this.IsFeatureEnabled("EnableJumping");
            this.IsCrouchingEnabled = this.IsFeatureEnabled("EnableCrouching");
            this.IsSprintingEnabled = this.IsFeatureEnabled("EnableSprinting");
            this.IsChromaticAberrationEnabled = this.IsFeatureEnabled("ChromaticAberration");
            this.IsGlitchEffectEnabled = this.IsFeatureEnabled("GlitchEffect");
            this.IsDebugToolsEnabled = this.IsFeatureEnabled("EnableDebugTools");
            this.IsMusicEnabled = this.IsFeatureEnabled("EnableMusic");
            this.IsCrosshairEnabled = this.IsFeatureEnabled("ShowCrosshair");
            this.IsCharacterSelectionEnabled = this.IsFeatureEnabled("EnableCharacterSelection");
            this.IsShowcaseOverlayEnabled = this.IsFeatureEnabled("EnableShowcaseOverlay");
        }
        #endregion FeatureService

        #endregion Construction

        #region Methods

        #region IsFeatureEnabled
        /// <inheritdoc />
        public bool IsFeatureEnabled(string featureName)
        {
            bool result = false;

            if (!string.IsNullOrEmpty(featureName) && this.FeatureFlags.TryGetValue(featureName, out bool isEnabled))
            {
                result = isEnabled;
            }
            else
            {
                result = false;
            }

            return result;
        }
        #endregion IsFeatureEnabled

        #region PopulateDefaultFlags
        /// <summary>
        /// Populates canonical fallback feature flags when <c>FeatureConfig.tres</c> is unavailable.
        /// </summary>
        /// <param name="hiddenDebugOverride">Whether debug tools are explicitly enabled in settings.</param>
        private void PopulateDefaultFlags(bool hiddenDebugOverride)
        {
            this.FeatureFlags["CombatPause"] = true;
            this.FeatureFlags["EnableJumping"] = true;
            this.FeatureFlags["EnableCrouching"] = true;
            this.FeatureFlags["EnableSprinting"] = true;
            this.FeatureFlags["ChromaticAberration"] = true;
            this.FeatureFlags["GlitchEffect"] = false;
            this.FeatureFlags["EnableDebugTools"] = this.ResolveDebugToolsEnabled(
                true,
                false,
                hiddenDebugOverride);
            this.FeatureFlags["EnableMusic"] = true;
            this.FeatureFlags["ShowCrosshair"] = true;
            this.FeatureFlags["EnableCharacterSelection"] = true;
            this.FeatureFlags["EnableShowcaseOverlay"] = true;
        }
        #endregion PopulateDefaultFlags

        #region ResolveDebugToolsEnabled
        /// <summary>
        /// Determines whether debug tools should be enabled based on build mode and hidden release overrides.
        /// </summary>
        /// <param name="configuredInResource">Value of <c>FeatureConfig.EnableDebugTools</c>.</param>
        /// <param name="allowInRelease">Value of <c>FeatureConfig.AllowDebugToolsInRelease</c>.</param>
        /// <param name="hiddenConfigOverride">Whether <c>user://settings.cfg</c> explicitly enables debug tools.</param>
        /// <returns><c>true</c> if debug tools should be active.</returns>
        private bool ResolveDebugToolsEnabled(bool configuredInResource, bool allowInRelease, bool hiddenConfigOverride)
        {
            bool result = false;

            bool isDebugBuild = !GodotEngineHelper.IsEngineInitialized();
#if GODOT
            if (GodotEngineHelper.IsEngineInitialized())
            {
                isDebugBuild = OS.IsDebugBuild();
            }
            else
            {
                //Do nothing
            }
#endif
            if (isDebugBuild)
            {
                result = configuredInResource;
            }
            else
            {
                result = configuredInResource && (allowInRelease || hiddenConfigOverride);
            }

            return result;
        }
        #endregion ResolveDebugToolsEnabled

        #endregion Methods
    }
}
