#nullable enable
using System;
using System.Collections.Generic;
using Core.Services.Contracts;
using Scripts.Core;
#if GODOT
using Godot;
#endif

namespace Core.Services.Implementations
{
    /// <summary>
    /// Coordinates system pause (<c>SceneTree.Paused</c> and OS cursor visibility), tactical pause
    /// gated by <see cref="IFeatureService.IsCombatPauseEnabled"/>, and modal pause coordinator ownership
    /// while remaining fully testable outside the Godot runtime under <c>dotnet test</c>.
    /// </summary>
    public class PauseService : IPauseService
    {
        #region Events

        /// <inheritdoc />
        public event Action<bool, bool>? PauseStateChanged;

        #endregion Events

        #region Properties

#if GODOT
        /// <summary>
        /// Optional Godot <see cref="SceneTree"/> synchronized when system pause changes.
        /// </summary>
        private readonly SceneTree? _sceneTree;
#endif

        /// <summary>
        /// Optional structured log service for recording pause transitions.
        /// </summary>
        private readonly ILogService? _logService;

        /// <summary>
        /// Optional feature toggle service governing tactical pause availability.
        /// </summary>
        private readonly IFeatureService? _featureService;

        /// <summary>
        /// Registered host modal pause coordinators currently owning <c>ui_pause_menu_toggle</c>.
        /// </summary>
        private readonly List<object> _modalCoordinators;

        /// <inheritdoc />
        public bool IsSystemPaused { get; private set; }

        /// <inheritdoc />
        public bool IsTacticalPaused { get; private set; }

        /// <inheritdoc />
        public float GameplayTimeScale
        {
            get
            {
                float result = 1.0f;

                if (this.IsSystemPaused || this.IsTacticalPaused)
                {
                    result = 0.0f;
                }
                else
                {
                    //Do nothing
                }

                return result;
            }
        }

        /// <inheritdoc />
        public bool HasModalCoordinator
        {
            get
            {
                bool result = this._modalCoordinators.Count > 0;
                return result;
            }
        }

        #endregion Properties

        #region Construction

#if GODOT
        #region PauseService
        /// <summary>
        /// Initializes a new instance of the <see cref="PauseService"/> class with default headless state.
        /// </summary>
        public PauseService()
            : this(null, null, null)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="PauseService"/> class with an optional logger.
        /// </summary>
        /// <param name="logService">Optional structured logging service.</param>
        public PauseService(ILogService? logService)
            : this(null, logService, null)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="PauseService"/> class bound to an active <see cref="SceneTree"/>.
        /// </summary>
        /// <param name="sceneTree">Optional active Godot <see cref="SceneTree"/> instance.</param>
        /// <param name="logService">Optional structured logging service.</param>
        /// <param name="featureService">Optional feature toggle service.</param>
        public PauseService(
            SceneTree? sceneTree,
            ILogService? logService = null,
            IFeatureService? featureService = null)
        {
            this._sceneTree = sceneTree;
            this._logService = logService;
            this._featureService = featureService;
            this._modalCoordinators = new List<object>();
            this.IsSystemPaused = false;
            this.IsTacticalPaused = false;
        }
        #endregion PauseService
#else
        #region PauseService
        /// <summary>
        /// Initializes a new instance of the <see cref="PauseService"/> class for headless unit testing.
        /// </summary>
        /// <param name="logService">Optional structured logging service.</param>
        /// <param name="featureService">Optional feature toggle service.</param>
        public PauseService(ILogService? logService = null, IFeatureService? featureService = null)
        {
            this._logService = logService;
            this._featureService = featureService;
            this._modalCoordinators = new List<object>();
            this.IsSystemPaused = false;
            this.IsTacticalPaused = false;
        }
        #endregion PauseService
#endif

        #endregion Construction

        #region Methods

        #region RegisterModalCoordinator
        /// <inheritdoc />
        public void RegisterModalCoordinator(object coordinator)
        {
            if (coordinator != null)
            {
                bool alreadyRegistered = false;
                int index = 0;
                while (index < this._modalCoordinators.Count && !alreadyRegistered)
                {
                    if (object.ReferenceEquals(this._modalCoordinators[index], coordinator))
                    {
                        alreadyRegistered = true;
                    }
                    else
                    {
                        //Do nothing
                    }

                    index++;
                }

                if (!alreadyRegistered)
                {
                    this._modalCoordinators.Add(coordinator);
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
        }
        #endregion RegisterModalCoordinator

        #region UnregisterModalCoordinator
        /// <inheritdoc />
        public void UnregisterModalCoordinator(object coordinator)
        {
            if (coordinator != null)
            {
                int index = this._modalCoordinators.Count - 1;
                while (index >= 0)
                {
                    if (object.ReferenceEquals(this._modalCoordinators[index], coordinator))
                    {
                        this._modalCoordinators.RemoveAt(index);
                    }
                    else
                    {
                        //Do nothing
                    }

                    index--;
                }
            }
            else
            {
                //Do nothing
            }
        }
        #endregion UnregisterModalCoordinator

        #region SetSystemPause
        /// <inheritdoc />
        public void SetSystemPause(bool paused)
        {
            if (this.IsSystemPaused != paused)
            {
                this.IsSystemPaused = paused;
                this.ApplyEnginePauseState(true);
                this._logService?.Info<PauseService>($"System pause state changed: IsSystemPaused={this.IsSystemPaused}.");
                this.PauseStateChanged?.Invoke(this.IsSystemPaused, this.IsTacticalPaused);
            }
            else
            {
                this.ApplyEnginePauseState(true);
            }
        }
        #endregion SetSystemPause

        #region ToggleSystemPause
        /// <inheritdoc />
        public void ToggleSystemPause()
        {
            this.SetSystemPause(!this.IsSystemPaused);
        }
        #endregion ToggleSystemPause

        #region SetTacticalPause
        /// <inheritdoc />
        public void SetTacticalPause(bool paused)
        {
            bool isAllowed = !paused || this._featureService == null || this._featureService.IsCombatPauseEnabled;

            if (isAllowed && this.IsTacticalPaused != paused)
            {
                this.IsTacticalPaused = paused;
                this.ApplyEnginePauseState(false);
                this._logService?.Info<PauseService>($"Tactical pause state changed: IsTacticalPaused={this.IsTacticalPaused}.");
                this.PauseStateChanged?.Invoke(this.IsSystemPaused, this.IsTacticalPaused);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion SetTacticalPause

        #region ToggleTacticalPause
        /// <inheritdoc />
        public void ToggleTacticalPause()
        {
            this.SetTacticalPause(!this.IsTacticalPaused);
        }
        #endregion ToggleTacticalPause

        #region ResetAll
        /// <inheritdoc />
        public void ResetAll()
        {
            bool changed = this.IsSystemPaused || this.IsTacticalPaused;
            this.IsSystemPaused = false;
            this.IsTacticalPaused = false;
            this.ApplyEnginePauseState(false);

            if (changed)
            {
                this._logService?.Info<PauseService>("All pause states reset.");
                this.PauseStateChanged?.Invoke(false, false);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion ResetAll

        #region ApplyEnginePauseState
        /// <summary>
        /// Synchronizes Godot <c>SceneTree.Paused</c> and optionally OS mouse capture mode
        /// when running inside an initialized Godot engine runtime.
        /// </summary>
        /// <param name="syncMouseMode">Whether to update <c>Input.MouseMode</c> based on <see cref="IsSystemPaused"/>.</param>
        private void ApplyEnginePauseState(bool syncMouseMode)
        {
            if (GodotEngineHelper.IsEngineInitialized())
            {
#if GODOT
                if (this._sceneTree != null && GodotObject.IsInstanceValid(this._sceneTree))
                {
                    this._sceneTree.Paused = this.IsSystemPaused;
                }
                else
                {
                    //Do nothing
                }

                if (syncMouseMode)
                {
                    bool shouldCapture = PauseMenuState.ShouldCaptureMouse(this.IsSystemPaused);
                    Input.MouseMode = shouldCapture
                        ? Input.MouseModeEnum.Captured
                        : Input.MouseModeEnum.Visible;
                }
                else
                {
                    //Do nothing
                }
#else
                if (syncMouseMode)
                {
                    //Do nothing
                }
                else
                {
                    //Do nothing
                }
#endif
            }
            else
            {
                //Do nothing
            }
        }
        #endregion ApplyEnginePauseState

        #endregion Methods
    }
}
