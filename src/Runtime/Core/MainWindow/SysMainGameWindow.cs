#nullable enable
using System;
using Core.Services;
using Core.Services.Contracts;
using Entities.Player;
using Godot;
using Microsoft.Extensions.DependencyInjection;
using Scripts.Core;
using UI.Menus.CharacterSelect;
using UI.Menus.PauseMenu;
using UI.ShowcaseOverlay;

namespace Core.MainWindow
{
    /// <summary>
    /// Root showcase host scene coordinator mounting the untextured showcase room, HUD crosshair,
    /// <see cref="UiShowcaseOverlay"/> (<c>F1</c>/<c>F3</c>), and the two-level modal pause stack
    /// (<see cref="ScrPauseMenuController"/> &lt;-&gt; <see cref="ScrCharacterSelectController"/>).
    /// </summary>
    public partial class SysMainGameWindow : Node3D
    {
        #region Properties

        /// <summary>
        /// Fallback relative node path to the instanced <see cref="UiShowcaseOverlay"/> under <c>UILayer</c>.
        /// </summary>
        private const string ShowcaseOverlayNodePath = "UILayer/UiShowcaseOverlay";

        /// <summary>
        /// Fallback relative node path to the instanced modal Pause Menu inside <c>UILayer</c>.
        /// </summary>
        private const string PauseMenuNodePath = "UILayer/ScrPauseMenu";

        /// <summary>
        /// Fallback relative node path to the instanced Character Selection modal inside <c>UILayer</c>.
        /// </summary>
        private const string CharacterSelectNodePath = "UILayer/ScrCharacterSelect";

        /// <summary>
        /// Fallback relative node path to the showcase <see cref="EntPlayerController"/> inside <c>Lvl01Showcase</c>.
        /// </summary>
        private const string PlayerControllerNodePath = "Lvl01Showcase/EntPlayer";

        /// <summary>
        /// Default windowed resolution restored when toggling back from fullscreen mode.
        /// </summary>
        private static readonly Vector2I DefaultWindowedSize = new Vector2I(1280, 720);

        /// <summary>
        /// Pure C# state tracker governing two-level modal transitions (<c>Hidden -&gt; PauseRoot -&gt; CharacterSelect</c>).
        /// </summary>
        private readonly PauseMenuState _pauseMenuState;

        /// <summary>
        /// Exported reference to the <see cref="UiShowcaseOverlay"/> mounted under <c>UILayer</c>.
        /// </summary>
        [Export]
        private UiShowcaseOverlay? _uiShowcaseOverlay;

        /// <summary>
        /// Exported reference to the modal <see cref="ScrPauseMenuController"/> mounted under <c>UILayer</c>.
        /// </summary>
        [Export]
        private ScrPauseMenuController? _scrPauseMenu;

        /// <summary>
        /// Exported reference to the modal <see cref="ScrCharacterSelectController"/> mounted under <c>UILayer</c>.
        /// </summary>
        [Export]
        private ScrCharacterSelectController? _scrCharacterSelect;

        /// <summary>
        /// Cached player controller inside <c>Lvl01Showcase</c> for spawn resets and live telemetry snapshots.
        /// </summary>
        private EntPlayerController? _playerController;

        /// <summary>
        /// System pause service synchronizing <c>SceneTree.Paused</c>, modal coordinator ownership, and OS cursor visibility.
        /// </summary>
        private IPauseService? _pauseService;

        /// <summary>
        /// Centralized settings service managing display mode and showcase preferences.
        /// </summary>
        private ISettingsService? _settingsService;

        /// <summary>
        /// Feature toggle service governing character selection availability.
        /// </summary>
        private IFeatureService? _featureService;

        /// <summary>
        /// Character selection service synchronizing active player rig state across gameplay and UI.
        /// </summary>
        private ICharacterSelectionService? _characterSelectionService;

        /// <summary>
        /// Application semantic version service supplying telemetry version text.
        /// </summary>
        private IGameVersionService? _gameVersionService;

        /// <summary>
        /// Optional structured logging service resolved from <see cref="ServiceLocator"/>.
        /// </summary>
        private ILogService? _logService;

        #endregion Properties

        #region Construction

        #region SysMainGameWindow
        /// <summary>
        /// Initializes a new instance of the <see cref="SysMainGameWindow"/> class.
        /// </summary>
        public SysMainGameWindow()
        {
            this._pauseMenuState = new PauseMenuState();
        }
        #endregion SysMainGameWindow

        #endregion Construction

        #region Methods

        #region _EnterTree
        /// <summary>
        /// Ensures a shared fallback DI provider exists before child sub-scenes execute <c>_Ready</c>
        /// when running under standalone or custom <see cref="SceneTree"/> launches without autoloads.
        /// </summary>
        public override void _EnterTree()
        {
            base._EnterTree();

            if (!Engine.IsEditorHint())
            {
                ServiceLocator.EnsureFallbackProvider(this, this.GetTree());
            }
            else
            {
                //Do nothing
            }
        }
        #endregion _EnterTree

        #region _Ready
        /// <summary>
        /// Registers input actions, resolves DI services, registers as the active modal coordinator,
        /// applies initial window mode, binds UI controller events, and synchronizes initial modal state.
        /// </summary>
        public override void _Ready()
        {
            this.ProcessMode = Node.ProcessModeEnum.Always;

            if (!Engine.IsEditorHint())
            {
                InputActions.EnsureRegistered();

                this._logService = ServiceLocator.Provider?.GetService<ILogService>();
                this._pauseService = ServiceLocator.Provider?.GetService<IPauseService>();
                this._settingsService = ServiceLocator.Provider?.GetService<ISettingsService>();
                this._featureService = ServiceLocator.Provider?.GetService<IFeatureService>();
                this._characterSelectionService = ServiceLocator.Provider?.GetService<ICharacterSelectionService>();
                this._gameVersionService = ServiceLocator.Provider?.GetService<IGameVersionService>();

                if (this._pauseService != null)
                {
                    this._pauseService.RegisterModalCoordinator(this);
                }
                else
                {
                    this._logService?.Warn<SysMainGameWindow>("IPauseService was not resolved from ServiceLocator.");
                }

                if (this._settingsService != null && this._settingsService.IsFullscreen)
                {
                    this.ApplyWindowMode(true);
                }
                else
                {
                    //Do nothing
                }

                if (this._characterSelectionService != null)
                {
                    this._pauseMenuState.SetSelectedProfileId(
                        this._characterSelectionService.CurrentProfile.ProfileId,
                        this._characterSelectionService.AvailableProfiles);
                    this._characterSelectionService.ProfileChanged += this.OnCharacterProfileChanged;
                }
                else
                {
                    //Do nothing
                }

                this.ResolveSceneNodes();
                this.SubscribeModalControllers();
                this.ApplyPauseViewState(false);

                if (this._logService != null)
                {
                    string versionText = this._gameVersionService != null
                        ? this._gameVersionService.FullVersion
                        : "unknown";
                    this._logService.Info<SysMainGameWindow>($"SysMainGameWindow ready ({versionText}).");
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
        #endregion _Ready

        #region _ExitTree
        /// <summary>
        /// Disconnects modal UI and service subscriptions, unregisters modal coordinator ownership,
        /// and clears pause state on shutdown.
        /// </summary>
        public override void _ExitTree()
        {
            if (!Engine.IsEditorHint())
            {
                this.UnsubscribeModalControllers();

                if (this._characterSelectionService != null)
                {
                    this._characterSelectionService.ProfileChanged -= this.OnCharacterProfileChanged;
                }
                else
                {
                    //Do nothing
                }

                if (this._pauseService != null)
                {
                    this._pauseService.ResetAll();
                    this._pauseService.UnregisterModalCoordinator(this);
                }
                else
                {
                    //Do nothing
                }

                ServiceLocator.ReleaseFallbackProvider(this);
            }
            else
            {
                //Do nothing
            }

            base._ExitTree();
        }
        #endregion _ExitTree

        #region _Notification
        /// <summary>
        /// Automatically opens the root Pause Menu when the application window loses OS focus
        /// outside the editor, preserving any already open modal screen (such as <c>ScrCharacterSelect</c>).
        /// </summary>
        /// <param name="what">The Godot notification identifier.</param>
        public override void _Notification(int what)
        {
            base._Notification(what);

            if (!Engine.IsEditorHint() &&
                what == (int)Node.NotificationApplicationFocusOut &&
                !this._pauseMenuState.IsOpen &&
                !this._pauseMenuState.IsQuitRequested)
            {
                this._pauseMenuState.Open();
                this.ApplyPauseViewState(false);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion _Notification

        #region _Process
        /// <summary>
        /// Feeds live <see cref="ShowcaseTelemetrySnapshot"/> updates to <see cref="UiShowcaseOverlay"/>
        /// whenever the <c>F3</c> telemetry panel is visible during unpaused gameplay.
        /// </summary>
        /// <param name="delta">Elapsed frame duration in seconds.</param>
        public override void _Process(double delta)
        {
            if (!Engine.IsEditorHint() &&
                !this._pauseMenuState.IsOpen &&
                this._uiShowcaseOverlay != null &&
                GodotObject.IsInstanceValid(this._uiShowcaseOverlay) &&
                this._uiShowcaseOverlay.IsTelemetryVisible)
            {
                this.UpdateShowcaseTelemetry();
            }
            else
            {
                //Do nothing
            }
        }
        #endregion _Process

        #region _UnhandledInput
        /// <summary>
        /// Handles <see cref="InputActions.UiPauseMenuToggle"/> (<c>Escape</c>),
        /// <see cref="InputActions.UiShowcaseHelpToggle"/> (<c>F1</c>),
        /// <see cref="InputActions.UiShowcaseTelemetryToggle"/> (<c>F3</c>), and
        /// <see cref="InputActions.UiFullscreenToggle"/> (<c>F11</c> / <c>Alt+Enter</c>)
        /// even while <c>SceneTree.Paused</c> is active.
        /// </summary>
        /// <param name="event">The incoming unhandled Godot input event.</param>
        public override void _UnhandledInput(InputEvent @event)
        {
            if (!Engine.IsEditorHint() && @event != null)
            {
                if (@event.IsActionPressed(InputActions.UiPauseMenuToggle) && !@event.IsEcho())
                {
                    this.HandleEscapeToggle();
                    this.GetViewport()?.SetInputAsHandled();
                }
                else if (@event.IsActionPressed(InputActions.UiShowcaseHelpToggle) && !@event.IsEcho())
                {
                    if (this._uiShowcaseOverlay != null && GodotObject.IsInstanceValid(this._uiShowcaseOverlay))
                    {
                        this._uiShowcaseOverlay.ToggleHelp();
                    }
                    else
                    {
                        //Do nothing
                    }

                    this.GetViewport()?.SetInputAsHandled();
                }
                else if (@event.IsActionPressed(InputActions.UiShowcaseTelemetryToggle) && !@event.IsEcho())
                {
                    if (this._uiShowcaseOverlay != null && GodotObject.IsInstanceValid(this._uiShowcaseOverlay))
                    {
                        this._uiShowcaseOverlay.ToggleTelemetry();
                        if (this._uiShowcaseOverlay.IsTelemetryVisible)
                        {
                            this.UpdateShowcaseTelemetry();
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

                    this.GetViewport()?.SetInputAsHandled();
                }
                else if (@event.IsActionPressed(InputActions.UiFullscreenToggle) && !@event.IsEcho())
                {
                    this.ToggleWindowMode();
                    this.GetViewport()?.SetInputAsHandled();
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
        #endregion _UnhandledInput

        #region ResolveSceneNodes
        /// <summary>
        /// Resolves child overlay, modal menu, and player controller references from exported bindings
        /// with canonical path fallbacks.
        /// </summary>
        private void ResolveSceneNodes()
        {
            this._uiShowcaseOverlay ??= this.GetNodeOrNull<UiShowcaseOverlay>(SysMainGameWindow.ShowcaseOverlayNodePath);
            this._scrPauseMenu ??= this.GetNodeOrNull<ScrPauseMenuController>(SysMainGameWindow.PauseMenuNodePath);
            this._scrCharacterSelect ??= this.GetNodeOrNull<ScrCharacterSelectController>(SysMainGameWindow.CharacterSelectNodePath);
            this._playerController = this.GetNodeOrNull<EntPlayerController>(SysMainGameWindow.PlayerControllerNodePath)
                ?? this.FindFirstChildOfType<EntPlayerController>(this);

            if (this._uiShowcaseOverlay == null)
            {
                this._logService?.Warn<SysMainGameWindow>("UiShowcaseOverlay node was not found under UILayer.");
            }
            else
            {
                //Do nothing
            }

            if (this._scrPauseMenu == null)
            {
                this._logService?.Warn<SysMainGameWindow>("ScrPauseMenu node was not found under UILayer.");
            }
            else
            {
                //Do nothing
            }

            if (this._scrCharacterSelect == null)
            {
                this._logService?.Warn<SysMainGameWindow>("ScrCharacterSelect node was not found under UILayer.");
            }
            else
            {
                //Do nothing
            }

            if (this._playerController == null)
            {
                this._logService?.Warn<SysMainGameWindow>("EntPlayerController node was not found under Lvl01Showcase.");
            }
            else
            {
                //Do nothing
            }
        }
        #endregion ResolveSceneNodes

        #region SubscribeModalControllers
        /// <summary>
        /// Subscribes to <see cref="ScrPauseMenuController"/> and <see cref="ScrCharacterSelectController"/>
        /// modal navigation and action events.
        /// </summary>
        private void SubscribeModalControllers()
        {
            if (this._scrPauseMenu != null)
            {
                this._scrPauseMenu.CloseMenu();
                this._scrPauseMenu.ResumeRequested += this.OnPauseMenuResumeRequested;
                this._scrPauseMenu.CharacterSelectRequested += this.OnPauseMenuCharacterSelectRequested;
                this._scrPauseMenu.WindowModeToggleRequested += this.OnPauseMenuWindowModeToggleRequested;
                this._scrPauseMenu.ResetPositionRequested += this.OnPauseMenuResetPositionRequested;
                this._scrPauseMenu.QuitRequested += this.OnPauseMenuQuitRequested;
            }
            else
            {
                //Do nothing
            }

            if (this._scrCharacterSelect != null)
            {
                this._scrCharacterSelect.CloseMenu();
                this._scrCharacterSelect.BackRequested += this.OnCharacterSelectBackRequested;
                this._scrCharacterSelect.CharacterApplied += this.OnCharacterSelectApplied;
            }
            else
            {
                //Do nothing
            }
        }
        #endregion SubscribeModalControllers

        #region UnsubscribeModalControllers
        /// <summary>
        /// Detaches modal Pause Menu and Character Select event handlers cleanly.
        /// </summary>
        private void UnsubscribeModalControllers()
        {
            if (this._scrPauseMenu != null && GodotObject.IsInstanceValid(this._scrPauseMenu))
            {
                this._scrPauseMenu.ResumeRequested -= this.OnPauseMenuResumeRequested;
                this._scrPauseMenu.CharacterSelectRequested -= this.OnPauseMenuCharacterSelectRequested;
                this._scrPauseMenu.WindowModeToggleRequested -= this.OnPauseMenuWindowModeToggleRequested;
                this._scrPauseMenu.ResetPositionRequested -= this.OnPauseMenuResetPositionRequested;
                this._scrPauseMenu.QuitRequested -= this.OnPauseMenuQuitRequested;
            }
            else
            {
                //Do nothing
            }

            if (this._scrCharacterSelect != null && GodotObject.IsInstanceValid(this._scrCharacterSelect))
            {
                this._scrCharacterSelect.BackRequested -= this.OnCharacterSelectBackRequested;
                this._scrCharacterSelect.CharacterApplied -= this.OnCharacterSelectApplied;
            }
            else
            {
                //Do nothing
            }
        }
        #endregion UnsubscribeModalControllers

        #region HandleEscapeToggle
        /// <summary>
        /// Advances <see cref="_pauseMenuState"/> along the two-level modal stack on <c>Escape</c>
        /// and applies the resulting modal visibility, focus, and system pause state.
        /// </summary>
        private void HandleEscapeToggle()
        {
            PauseModalView previousView = this._pauseMenuState.CurrentView;
            this._pauseMenuState.ToggleEscape();
            bool returningFromCharacterSelect =
                previousView == PauseModalView.CharacterSelect &&
                this._pauseMenuState.CurrentView == PauseModalView.PauseRoot;
            this.ApplyPauseViewState(returningFromCharacterSelect);
        }
        #endregion HandleEscapeToggle

        #region OnCharacterProfileChanged
        /// <summary>
        /// Synchronizes <see cref="PauseMenuState.SelectedProfileId"/> when the active character profile changes.
        /// </summary>
        /// <param name="profile">The newly active character rig profile.</param>
        private void OnCharacterProfileChanged(CharacterRigProfile profile)
        {
            this._pauseMenuState.SetSelectedProfileId(
                profile.ProfileId,
                this._characterSelectionService?.AvailableProfiles);
        }
        #endregion OnCharacterProfileChanged

        #region OnPauseMenuResumeRequested
        /// <summary>
        /// Closes all Pause Menu modals and resumes first-person gameplay when <c>Resume</c> is activated.
        /// </summary>
        private void OnPauseMenuResumeRequested()
        {
            this._pauseMenuState.Resume();
            this.ApplyPauseViewState(false);
        }
        #endregion OnPauseMenuResumeRequested

        #region OnPauseMenuCharacterSelectRequested
        /// <summary>
        /// Transitions from <see cref="PauseModalView.PauseRoot"/> to <see cref="PauseModalView.CharacterSelect"/>
        /// when character selection is enabled by <see cref="IFeatureService"/>.
        /// </summary>
        private void OnPauseMenuCharacterSelectRequested()
        {
            if (this._featureService == null || this._featureService.IsCharacterSelectionEnabled)
            {
                this._pauseMenuState.OpenCharacterSelect();
                this.ApplyPauseViewState(false);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion OnPauseMenuCharacterSelectRequested

        #region OnPauseMenuWindowModeToggleRequested
        /// <summary>
        /// Toggles fullscreen vs. windowed display mode when activated from the Pause Menu.
        /// </summary>
        private void OnPauseMenuWindowModeToggleRequested()
        {
            this.ToggleWindowMode();
        }
        #endregion OnPauseMenuWindowModeToggleRequested

        #region OnPauseMenuResetPositionRequested
        /// <summary>
        /// Resets <see cref="_playerController"/> to its initial spawn pose and resumes gameplay immediately.
        /// </summary>
        private void OnPauseMenuResetPositionRequested()
        {
            if (this._playerController != null && GodotObject.IsInstanceValid(this._playerController))
            {
                this._playerController.ResetToSpawnPose();
            }
            else
            {
                //Do nothing
            }

            this._pauseMenuState.Resume();
            this.ApplyPauseViewState(false);
        }
        #endregion OnPauseMenuResetPositionRequested

        #region OnPauseMenuQuitRequested
        /// <summary>
        /// Resets pause state and terminates the Godot application cleanly when <c>Quit</c> is activated.
        /// </summary>
        private void OnPauseMenuQuitRequested()
        {
            this._pauseMenuState.RequestQuit();
            this._logService?.Info<SysMainGameWindow>("Quit requested from pause menu.");

            if (this._scrCharacterSelect != null && GodotObject.IsInstanceValid(this._scrCharacterSelect))
            {
                this._scrCharacterSelect.CloseMenu();
            }
            else
            {
                //Do nothing
            }

            if (this._scrPauseMenu != null && GodotObject.IsInstanceValid(this._scrPauseMenu))
            {
                this._scrPauseMenu.CloseMenu();
            }
            else
            {
                //Do nothing
            }

            this._pauseService?.ResetAll();
            this.GetTree()?.Quit(0);
        }
        #endregion OnPauseMenuQuitRequested

        #region OnCharacterSelectBackRequested
        /// <summary>
        /// Pops <see cref="PauseModalView.CharacterSelect"/> back to <see cref="PauseModalView.PauseRoot"/>
        /// and restores focus to <c>CharacterButton</c> while keeping gameplay paused.
        /// </summary>
        private void OnCharacterSelectBackRequested()
        {
            this._pauseMenuState.CloseCharacterSelect();
            this.ApplyPauseViewState(true);
        }
        #endregion OnCharacterSelectBackRequested

        #region OnCharacterSelectApplied
        /// <summary>
        /// Synchronizes the newly applied <see cref="CharacterRigProfile"/>, closes <c>ScrCharacterSelect</c>,
        /// returns to <see cref="PauseModalView.PauseRoot"/> with <c>CharacterButton</c> focused, and stays paused.
        /// </summary>
        /// <param name="appliedProfile">The character rig profile committed by the player.</param>
        private void OnCharacterSelectApplied(CharacterRigProfile appliedProfile)
        {
            this._pauseMenuState.SetSelectedProfileId(
                appliedProfile.ProfileId,
                this._characterSelectionService?.AvailableProfiles);
            this._pauseMenuState.CloseCharacterSelect();
            this.ApplyPauseViewState(true);
        }
        #endregion OnCharacterSelectApplied

        #region ApplyPauseViewState
        /// <summary>
        /// Synchronizes <see cref="IPauseService"/>, <see cref="UiShowcaseOverlay"/>,
        /// <see cref="ScrPauseMenuController"/>, and <see cref="ScrCharacterSelectController"/>
        /// with the current <see cref="PauseMenuState.CurrentView"/>.
        /// </summary>
        /// <param name="focusCharacterButtonOnPauseRoot">
        /// Whether focus should be assigned to <c>CharacterButton</c> when displaying <see cref="PauseModalView.PauseRoot"/>.
        /// </param>
        private void ApplyPauseViewState(bool focusCharacterButtonOnPauseRoot)
        {
            PauseModalView currentView = this._pauseMenuState.CurrentView;
            bool isPaused = this._pauseMenuState.IsOpen;

            this._pauseService?.SetSystemPause(isPaused);

            if (this._uiShowcaseOverlay != null && GodotObject.IsInstanceValid(this._uiShowcaseOverlay))
            {
                this._uiShowcaseOverlay.SetPaused(isPaused);
            }
            else
            {
                //Do nothing
            }

            if (currentView == PauseModalView.Hidden)
            {
                if (this._scrCharacterSelect != null &&
                    GodotObject.IsInstanceValid(this._scrCharacterSelect) &&
                    this._scrCharacterSelect.Visible)
                {
                    this._scrCharacterSelect.CloseMenu();
                }
                else
                {
                    //Do nothing
                }

                if (this._scrPauseMenu != null &&
                    GodotObject.IsInstanceValid(this._scrPauseMenu) &&
                    this._scrPauseMenu.Visible)
                {
                    this._scrPauseMenu.CloseMenu();
                }
                else
                {
                    //Do nothing
                }
            }
            else if (currentView == PauseModalView.PauseRoot)
            {
                if (this._scrCharacterSelect != null &&
                    GodotObject.IsInstanceValid(this._scrCharacterSelect) &&
                    this._scrCharacterSelect.Visible)
                {
                    this._scrCharacterSelect.CloseMenu();
                }
                else
                {
                    //Do nothing
                }

                if (this._scrPauseMenu != null && GodotObject.IsInstanceValid(this._scrPauseMenu))
                {
                    this._scrPauseMenu.OpenMenu();
                    if (focusCharacterButtonOnPauseRoot)
                    {
                        this._scrPauseMenu.FocusCharacterButton();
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
            else
            {
                if (this._scrPauseMenu != null &&
                    GodotObject.IsInstanceValid(this._scrPauseMenu) &&
                    this._scrPauseMenu.Visible)
                {
                    this._scrPauseMenu.CloseMenu();
                }
                else
                {
                    //Do nothing
                }

                if (this._scrCharacterSelect != null && GodotObject.IsInstanceValid(this._scrCharacterSelect))
                {
                    this._scrCharacterSelect.OpenMenu();
                }
                else
                {
                    //Do nothing
                }
            }
        }
        #endregion ApplyPauseViewState

        #region ToggleWindowMode
        /// <summary>
        /// Toggles between windowed (<c>1280x720</c>) and fullscreen desktop window modes
        /// and persists the selection through <see cref="ISettingsService"/>.
        /// </summary>
        private void ToggleWindowMode()
        {
            bool currentFullscreen = this._settingsService != null
                ? this._settingsService.IsFullscreen
                : (!string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase) &&
                   DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen);
            bool nextFullscreen = !currentFullscreen;

            this.ApplyWindowMode(nextFullscreen);
            this._settingsService?.SetIsFullscreen(nextFullscreen, true);
        }
        #endregion ToggleWindowMode

        #region ApplyWindowMode
        /// <summary>
        /// Applies the requested windowed or fullscreen display mode via <see cref="DisplayServer"/>
        /// outside headless runs.
        /// </summary>
        /// <param name="isFullscreen"><c>true</c> for fullscreen mode; <c>false</c> for windowed mode.</param>
        private void ApplyWindowMode(bool isFullscreen)
        {
            if (!string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
            {
                DisplayServer.WindowMode previousMode = DisplayServer.WindowGetMode();
                DisplayServer.WindowMode targetMode = isFullscreen
                    ? DisplayServer.WindowMode.Fullscreen
                    : DisplayServer.WindowMode.Windowed;

                if (previousMode != targetMode)
                {
                    DisplayServer.WindowSetMode(targetMode);
                }
                else
                {
                    //Do nothing
                }

                if (!isFullscreen && previousMode == DisplayServer.WindowMode.Fullscreen)
                {
                    DisplayServer.WindowSetSize(SysMainGameWindow.DefaultWindowedSize);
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
        #endregion ApplyWindowMode

        #region UpdateShowcaseTelemetry
        /// <summary>
        /// Captures a live telemetry snapshot from <see cref="_playerController"/> and forwards it
        /// to <see cref="_uiShowcaseOverlay"/>.
        /// </summary>
        private void UpdateShowcaseTelemetry()
        {
            if (this._uiShowcaseOverlay != null &&
                GodotObject.IsInstanceValid(this._uiShowcaseOverlay) &&
                this._playerController != null &&
                GodotObject.IsInstanceValid(this._playerController))
            {
                string fullVersion = this._gameVersionService != null
                    ? this._gameVersionService.FullVersion
                    : "v1.0.0+1000";
                float framesPerSecond = (float)Engine.GetFramesPerSecond();
                ShowcaseTelemetrySnapshot snapshot = this._playerController.CaptureTelemetrySnapshot(
                    fullVersion,
                    framesPerSecond);
                this._uiShowcaseOverlay.UpdateTelemetry(in snapshot);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion UpdateShowcaseTelemetry

        #region FindFirstChildOfType
        /// <summary>
        /// Recursively searches for the first descendant node of type <typeparamref name="T"/>.
        /// </summary>
        /// <typeparam name="T">Target node type.</typeparam>
        /// <param name="rootNode">Root subtree node.</param>
        /// <returns>The first matching node instance, or <c>null</c> if none is found.</returns>
        private T? FindFirstChildOfType<T>(Node rootNode) where T : Node
        {
            T? result = null;
            int childCount = rootNode.GetChildCount();
            int index = 0;

            while (index < childCount && result == null)
            {
                Node child = rootNode.GetChild(index);
                if (child is T typedChild)
                {
                    result = typedChild;
                }
                else
                {
                    result = this.FindFirstChildOfType<T>(child);
                }

                index++;
            }

            return result;
        }
        #endregion FindFirstChildOfType

        #endregion Methods
    }
}
