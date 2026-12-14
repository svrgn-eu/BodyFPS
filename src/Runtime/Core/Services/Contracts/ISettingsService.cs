#nullable enable
using System;

namespace Core.Services.Contracts
{
    /// <summary>
    /// Centralized contract owning <c>user://settings.cfg</c> synchronization for character selection,
    /// desktop mouse/display ergonomics, onboarding guide dismissal, and hidden debug overrides.
    /// </summary>
    public interface ISettingsService
    {
        #region Events

        /// <summary>
        /// Raised whenever any persisted player setting mutates.
        /// </summary>
        event Action? SettingsChanged;

        #endregion Events

        #region Properties

        /// <summary>
        /// Gets the persisted active character profile identifier.
        /// </summary>
        string ActiveCharacterProfileId { get; }

        /// <summary>
        /// Gets the clamped mouse look sensitivity multiplier in <c>[0.20, 3.00]</c>.
        /// </summary>
        float MouseSensitivityMultiplier { get; }

        /// <summary>
        /// Gets a value indicating whether vertical mouse look pitch is inverted.
        /// </summary>
        bool InvertYAxis { get; }

        /// <summary>
        /// Gets a value indicating whether fullscreen display mode is active.
        /// </summary>
        bool IsFullscreen { get; }

        /// <summary>
        /// Gets a value indicating whether the <c>F1</c> controls guide starts expanded on startup.
        /// </summary>
        bool ShowControlsHintOnStartup { get; }

        /// <summary>
        /// Gets a value indicating whether <c>[debug] enable_debug_tools</c> is enabled in settings.
        /// </summary>
        bool IsDebugToolsOverrideEnabled { get; }

        /// <summary>
        /// Gets a value indicating whether interactive disk persistence to <c>user://settings.cfg</c> is active.
        /// </summary>
        bool IsInteractivePersistenceEnabled { get; }

        /// <summary>
        /// Gets a value indicating whether the current process was launched with the <c>--e2e</c> probe flag.
        /// </summary>
        bool IsE2EInvocation { get; }

        #endregion Properties

        #region Methods

        /// <summary>
        /// Updates <see cref="ActiveCharacterProfileId"/> and optionally persists it to <c>user://settings.cfg</c>.
        /// </summary>
        /// <param name="profileId">The character profile identifier to store.</param>
        /// <param name="persist">Whether to write the change during interactive sessions.</param>
        void SetActiveCharacterProfileId(string profileId, bool persist = true);

        /// <summary>
        /// Updates <see cref="MouseSensitivityMultiplier"/> (clamped to <c>[0.20, 3.00]</c>)
        /// and optionally persists it to <c>user://settings.cfg</c>.
        /// </summary>
        /// <param name="multiplier">Candidate sensitivity multiplier.</param>
        /// <param name="persist">Whether to write the change during interactive sessions.</param>
        void SetMouseSensitivityMultiplier(float multiplier, bool persist = true);

        /// <summary>
        /// Updates <see cref="InvertYAxis"/> and optionally persists it to <c>user://settings.cfg</c>.
        /// </summary>
        /// <param name="invertY">Whether vertical look pitch should be inverted.</param>
        /// <param name="persist">Whether to write the change during interactive sessions.</param>
        void SetInvertYAxis(bool invertY, bool persist = true);

        /// <summary>
        /// Updates <see cref="IsFullscreen"/> and optionally persists it to <c>user://settings.cfg</c>.
        /// </summary>
        /// <param name="isFullscreen">Whether fullscreen window mode is active.</param>
        /// <param name="persist">Whether to write the change during interactive sessions.</param>
        void SetIsFullscreen(bool isFullscreen, bool persist = true);

        /// <summary>
        /// Updates <see cref="ShowControlsHintOnStartup"/> and optionally persists it to <c>user://settings.cfg</c>.
        /// </summary>
        /// <param name="showOnStartup">Whether the <c>F1</c> controls card starts expanded.</param>
        /// <param name="persist">Whether to write the change during interactive sessions.</param>
        void SetShowControlsHintOnStartup(bool showOnStartup, bool persist = true);

        /// <summary>
        /// Reloads all configuration sections from <c>user://settings.cfg</c> (or injected test config source).
        /// </summary>
        void Reload();

        #endregion Methods
    }
}
