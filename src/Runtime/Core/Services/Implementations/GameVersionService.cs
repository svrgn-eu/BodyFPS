#nullable enable
using Core.Services.Contracts;
#if GODOT
using Godot;
#endif

namespace Core.Services.Implementations
{
    /// <summary>
    /// Provides application semantic version and build number metadata from Godot project settings
    /// with deterministic fallback defaults for headless unit test environments.
    /// </summary>
    public class GameVersionService : IGameVersionService
    {
        #region Properties

        /// <summary>
        /// Default semantic version used when project settings are unavailable.
        /// </summary>
        private const string DefaultVersion = "1.0.0";

        /// <summary>
        /// Default build number used when project settings are unavailable.
        /// </summary>
        private const string DefaultBuildNumber = "1000";

        /// <inheritdoc />
        public string Version { get; }

        /// <inheritdoc />
        public string BuildNumber { get; }

        /// <inheritdoc />
        public string FullVersion { get; }

        #endregion Properties

        #region Construction

        #region GameVersionService
        /// <summary>
        /// Initializes a new instance of the <see cref="GameVersionService"/> class.
        /// </summary>
        /// <param name="versionOverride">Optional explicit version string override.</param>
        /// <param name="buildNumberOverride">Optional explicit build number override.</param>
        public GameVersionService(string? versionOverride = null, string? buildNumberOverride = null)
        {
            string resolvedVersion = this.ResolveSetting(
                versionOverride,
                "application/config/version",
                GameVersionService.DefaultVersion);

            string resolvedBuildNumber = this.ResolveSetting(
                buildNumberOverride,
                "application/config/build_number",
                GameVersionService.DefaultBuildNumber);

            this.Version = resolvedVersion;
            this.BuildNumber = resolvedBuildNumber;
            this.FullVersion = $"v{resolvedVersion}+{resolvedBuildNumber}";
        }
        #endregion GameVersionService

        #endregion Construction

        #region Methods

        #region ResolveSetting
        /// <summary>
        /// Resolves a metadata value from an explicit override, Godot <c>ProjectSettings</c>, or a fallback default.
        /// </summary>
        /// <param name="overrideValue">Optional explicit override string.</param>
        /// <param name="settingKey">Godot project setting path.</param>
        /// <param name="fallbackValue">Fallback default value when no setting is available.</param>
        /// <returns>The resolved non-empty metadata string.</returns>
        private string ResolveSetting(string? overrideValue, string settingKey, string fallbackValue)
        {
            string result = fallbackValue;

            if (!string.IsNullOrWhiteSpace(overrideValue))
            {
                result = overrideValue.Trim();
            }
            else if (GodotEngineHelper.IsEngineInitialized())
            {
#if GODOT
                try
                {
                    Variant settingValue = ProjectSettings.GetSetting(settingKey, fallbackValue);
                    string configured = settingValue.AsString();
                    if (!string.IsNullOrWhiteSpace(configured))
                    {
                        result = configured.Trim();
                    }
                    else
                    {
                        //Do nothing
                    }
                }
                catch
                {
                    //Do nothing
                }
#else
                //Do nothing
#endif
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion ResolveSetting

        #endregion Methods
    }
}
