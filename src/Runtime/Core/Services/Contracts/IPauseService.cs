#nullable enable
using System;

namespace Core.Services.Contracts
{
    /// <summary>
    /// Defines centralized system and tactical pause management contracts for coordinating
    /// <c>SceneTree.Paused</c>, cursor capture mode, and pause state notifications.
    /// </summary>
    public interface IPauseService
    {
        #region Events

        /// <summary>
        /// Raised whenever either <see cref="IsSystemPaused"/> or <see cref="IsTacticalPaused"/> changes.
        /// Parameters are <c>(isSystemPaused, isTacticalPaused)</c>.
        /// </summary>
        event Action<bool, bool>? PauseStateChanged;

        #endregion Events

        #region Properties

        /// <summary>
        /// Gets a value indicating whether modal system pause (e.g., Escape Pause Menu) is active.
        /// </summary>
        bool IsSystemPaused { get; }

        /// <summary>
        /// Gets a value indicating whether tactical gameplay pause is active.
        /// </summary>
        bool IsTacticalPaused { get; }

        /// <summary>
        /// Gets the effective gameplay time scale (<c>0.0f</c> while paused; otherwise, <c>1.0f</c>).
        /// </summary>
        float GameplayTimeScale { get; }

        /// <summary>
        /// Gets a value indicating whether a host modal pause coordinator (e.g., <c>SysMainGameWindow</c>)
        /// is currently registered and owns <c>ui_pause_menu_toggle</c>.
        /// </summary>
        bool HasModalCoordinator { get; }

        #endregion Properties

        #region Methods

        /// <summary>
        /// Registers a host modal pause coordinator instance.
        /// </summary>
        /// <param name="coordinator">The modal pause coordinator object to register.</param>
        void RegisterModalCoordinator(object coordinator);

        /// <summary>
        /// Unregisters a previously registered modal pause coordinator instance.
        /// </summary>
        /// <param name="coordinator">The modal pause coordinator object to remove.</param>
        void UnregisterModalCoordinator(object coordinator);

        /// <summary>
        /// Sets the modal system pause state, synchronizing <c>SceneTree.Paused</c> and OS mouse cursor mode.
        /// </summary>
        /// <param name="paused"><c>true</c> to pause gameplay and reveal the cursor; <c>false</c> to resume and capture.</param>
        void SetSystemPause(bool paused);

        /// <summary>
        /// Toggles the modal system pause state between paused and active gameplay.
        /// </summary>
        void ToggleSystemPause();

        /// <summary>
        /// Sets the tactical pause state without opening a modal system menu.
        /// </summary>
        /// <param name="paused"><c>true</c> to enable tactical pause; otherwise, <c>false</c>.</param>
        void SetTacticalPause(bool paused);

        /// <summary>
        /// Toggles the tactical pause state.
        /// </summary>
        void ToggleTacticalPause();

        /// <summary>
        /// Resets both system and tactical pause flags to unpaused defaults.
        /// </summary>
        void ResetAll();

        #endregion Methods
    }
}
