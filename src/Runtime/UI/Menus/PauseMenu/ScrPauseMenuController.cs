#nullable enable
using System;
using System.Globalization;
using Core.Services;
using Core.Services.Contracts;
using Godot;
using Microsoft.Extensions.DependencyInjection;
using Scripts.Core;

namespace UI.Menus.PauseMenu
{
    /// <summary>
    /// Modal Pause Menu screen controller (<c>res://UI/Menus/PauseMenu/ScrPauseMenu.tscn</c>)
    /// presenting <c>Resume</c>, <c>Character: &lt;Name&gt;...</c>, desktop sensitivity/invert-Y/display settings,
    /// <c>Reset Position</c>, <c>Quit</c>, and engine version footer while <c>SceneTree.Paused</c> is active.
    /// </summary>
    public partial class ScrPauseMenuController : Control
    {
        #region Events

        /// <summary>
        /// Raised when the player activates the <c>Resume</c> option.
        /// </summary>
        public event Action? ResumeRequested;

        /// <summary>
        /// Raised when the player activates <c>CharacterButton</c> to open the 3D character selection modal.
        /// </summary>
        public event Action? CharacterSelectRequested;

        /// <summary>
        /// Raised when the player activates <c>WindowModeButton</c> to toggle windowed vs. fullscreen mode.
        /// </summary>
        public event Action? WindowModeToggleRequested;

        /// <summary>
        /// Raised when the player activates <c>ResetPositionButton</c> to return to spawn pose.
        /// </summary>
        public event Action? ResetPositionRequested;

        /// <summary>
        /// Raised when the player activates the <c>Quit</c> option.
        /// </summary>
        public event Action? QuitRequested;

        #endregion Events

        #region Properties

        /// <summary>
        /// Windowed display mode button label.
        /// </summary>
        private const string WindowedModeLabel = "Display: Windowed (1280x720)";

        /// <summary>
        /// Fullscreen display mode button label.
        /// </summary>
        private const string FullscreenModeLabel = "Display: Fullscreen";

        /// <summary>
        /// Reset spawn position button label.
        /// </summary>
        private const string ResetPositionLabel = "Reset Position";

        /// <summary>
        /// Exported reference to the modal header title <see cref="Label"/>.
        /// </summary>
        [Export]
        private Label? _titleLabel;

        /// <summary>
        /// Exported reference to the <c>Resume</c> <see cref="Button"/>.
        /// </summary>
        [Export]
        private Button? _resumeButton;

        /// <summary>
        /// Exported reference to the <c>Character</c> selection entry <see cref="Button"/>.
        /// </summary>
        [Export]
        private Button? _characterButton;

        /// <summary>
        /// Exported reference to the mouse sensitivity <see cref="HSlider"/>.
        /// </summary>
        [Export]
        private HSlider? _sensitivitySlider;

        /// <summary>
        /// Exported reference to the formatted sensitivity multiplier readout <see cref="Label"/>.
        /// </summary>
        [Export]
        private Label? _sensitivityValueLabel;

        /// <summary>
        /// Exported reference to the <c>Invert Y-Axis</c> <see cref="CheckButton"/>.
        /// </summary>
        [Export]
        private CheckButton? _invertYCheckButton;

        /// <summary>
        /// Exported reference to the <c>Display</c> window mode toggle <see cref="Button"/>.
        /// </summary>
        [Export]
        private Button? _windowModeButton;

        /// <summary>
        /// Exported reference to the <c>Reset Position</c> <see cref="Button"/>.
        /// </summary>
        [Export]
        private Button? _resetPositionButton;

        /// <summary>
        /// Exported reference to the <c>Quit</c> <see cref="Button"/>.
        /// </summary>
        [Export]
        private Button? _quitButton;

        /// <summary>
        /// Exported reference to the version and engine footer <see cref="Label"/>.
        /// </summary>
        [Export]
        private Label? _versionFooterLabel;

        /// <summary>
        /// Optional structured log service resolved from <see cref="ServiceLocator"/>.
        /// </summary>
        private ILogService? _logService;

        /// <summary>
        /// Optional feature toggle service governing <c>CharacterButton</c> availability.
        /// </summary>
        private IFeatureService? _featureService;

        /// <summary>
        /// Optional character selection service managing the active <see cref="CharacterRigProfile"/>.
        /// </summary>
        private ICharacterSelectionService? _characterSelectionService;

        /// <summary>
        /// Optional centralized settings service storing sensitivity, invert-Y, and display mode.
        /// </summary>
        private ISettingsService? _settingsService;

        /// <summary>
        /// Optional application version service populating <see cref="_versionFooterLabel"/>.
        /// </summary>
        private IGameVersionService? _gameVersionService;

        /// <summary>
        /// Guard flag preventing programmatic UI synchronization from triggering redundant persistence writes.
        /// </summary>
        private bool _isSyncingControls;

        #endregion Properties

        #region Construction

        #region ScrPauseMenuController
        /// <summary>
        /// Initializes a new instance of the <see cref="ScrPauseMenuController"/> class.
        /// </summary>
        public ScrPauseMenuController()
        {
            this._isSyncingControls = false;
        }
        #endregion ScrPauseMenuController

        #endregion Construction

        #region Methods

        #region _Ready
        /// <summary>
        /// Enforces <see cref="Node.ProcessModeEnum.Always"/>, resolves DI services, validates <c>[Export]</c>
        /// control references, binds UI event handlers, and synchronizes initial state.
        /// </summary>
        public override void _Ready()
        {
            this.ProcessMode = Node.ProcessModeEnum.Always;

            if (!Engine.IsEditorHint())
            {
                this._logService = ServiceLocator.Provider?.GetService<ILogService>();
                this._featureService = ServiceLocator.Provider?.GetService<IFeatureService>();
                this._characterSelectionService = ServiceLocator.Provider?.GetService<ICharacterSelectionService>();
                this._settingsService = ServiceLocator.Provider?.GetService<ISettingsService>();
                this._gameVersionService = ServiceLocator.Provider?.GetService<IGameVersionService>();

                this.ValidateExportedNodes();
                this.ApplyStaticLabels();
                this.SubscribeSignals();
                this.RefreshMenuControls();
                this._logService?.Info<ScrPauseMenuController>("ScrPauseMenuController initialized.");
            }
            else
            {
                this.ApplyStaticLabels();
            }
        }
        #endregion _Ready

        #region _ExitTree
        /// <summary>
        /// Disconnects control signal and service event subscriptions cleanly when leaving the scene tree.
        /// </summary>
        public override void _ExitTree()
        {
            if (!Engine.IsEditorHint())
            {
                this.UnsubscribeSignals();
            }
            else
            {
                //Do nothing
            }

            base._ExitTree();
        }
        #endregion _ExitTree

        #region OpenMenu
        /// <summary>
        /// Refreshes character, settings, and focus-neighbor state, displays the modal Pause Menu,
        /// and assigns initial keyboard/gamepad focus to <c>ResumeButton</c>.
        /// </summary>
        public void OpenMenu()
        {
            this.RefreshMenuControls();
            this.Visible = true;

            if (this._resumeButton != null && GodotObject.IsInstanceValid(this._resumeButton) && this.IsInsideTree())
            {
                this._resumeButton.GrabFocus();
            }
            else
            {
                //Do nothing
            }
        }
        #endregion OpenMenu

        #region CloseMenu
        /// <summary>
        /// Releases active focus across all interactive controls and hides the modal Pause Menu.
        /// </summary>
        public void CloseMenu()
        {
            this.ReleaseControlFocus(this._resumeButton);
            this.ReleaseControlFocus(this._characterButton);
            this.ReleaseControlFocus(this._sensitivitySlider);
            this.ReleaseControlFocus(this._invertYCheckButton);
            this.ReleaseControlFocus(this._windowModeButton);
            this.ReleaseControlFocus(this._resetPositionButton);
            this.ReleaseControlFocus(this._quitButton);
            this.Visible = false;
        }
        #endregion CloseMenu

        #region FocusCharacterButton
        /// <summary>
        /// Restores keyboard/gamepad focus to <c>CharacterButton</c> when returning from <c>ScrCharacterSelect</c>
        /// (falling back to <c>ResumeButton</c> if <c>CharacterButton</c> is hidden).
        /// </summary>
        public void FocusCharacterButton()
        {
            if (this.IsInsideTree())
            {
                if (this._characterButton != null &&
                    GodotObject.IsInstanceValid(this._characterButton) &&
                    this._characterButton.Visible)
                {
                    this._characterButton.GrabFocus();
                }
                else if (this._resumeButton != null && GodotObject.IsInstanceValid(this._resumeButton))
                {
                    this._resumeButton.GrabFocus();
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
        #endregion FocusCharacterButton

        #region ValidateExportedNodes
        /// <summary>
        /// Logs structured warnings when any required <c>[Export]</c> child control reference is unbound.
        /// </summary>
        private void ValidateExportedNodes()
        {
            this.WarnIfMissing(this._titleLabel, nameof(this._titleLabel));
            this.WarnIfMissing(this._resumeButton, nameof(this._resumeButton));
            this.WarnIfMissing(this._characterButton, nameof(this._characterButton));
            this.WarnIfMissing(this._sensitivitySlider, nameof(this._sensitivitySlider));
            this.WarnIfMissing(this._sensitivityValueLabel, nameof(this._sensitivityValueLabel));
            this.WarnIfMissing(this._invertYCheckButton, nameof(this._invertYCheckButton));
            this.WarnIfMissing(this._windowModeButton, nameof(this._windowModeButton));
            this.WarnIfMissing(this._resetPositionButton, nameof(this._resetPositionButton));
            this.WarnIfMissing(this._quitButton, nameof(this._quitButton));
            this.WarnIfMissing(this._versionFooterLabel, nameof(this._versionFooterLabel));
        }
        #endregion ValidateExportedNodes

        #region WarnIfMissing
        /// <summary>
        /// Emits an <see cref="ILogService.Warn{T}(string)"/> diagnostic if <paramref name="node"/> is null.
        /// </summary>
        /// <param name="node">The exported control reference to verify.</param>
        /// <param name="fieldName">The exporting field name for diagnostics.</param>
        private void WarnIfMissing(Node? node, string fieldName)
        {
            if (node == null)
            {
                this._logService?.Warn<ScrPauseMenuController>(
                    $"ScrPauseMenuController is missing exported node reference '{fieldName}'.");
            }
            else
            {
                //Do nothing
            }
        }
        #endregion WarnIfMissing

        #region ApplyStaticLabels
        /// <summary>
        /// Synchronizes static control labels and the version footer text.
        /// </summary>
        private void ApplyStaticLabels()
        {
            if (this._titleLabel != null && GodotObject.IsInstanceValid(this._titleLabel))
            {
                this._titleLabel.Text = PauseMenuState.MenuTitleText;
            }
            else
            {
                //Do nothing
            }

            if (this._resumeButton != null && GodotObject.IsInstanceValid(this._resumeButton))
            {
                this._resumeButton.Text = PauseMenuState.ResumeOptionLabel;
            }
            else
            {
                //Do nothing
            }

            if (this._resetPositionButton != null && GodotObject.IsInstanceValid(this._resetPositionButton))
            {
                this._resetPositionButton.Text = ScrPauseMenuController.ResetPositionLabel;
            }
            else
            {
                //Do nothing
            }

            if (this._quitButton != null && GodotObject.IsInstanceValid(this._quitButton))
            {
                this._quitButton.Text = PauseMenuState.QuitOptionLabel;
            }
            else
            {
                //Do nothing
            }

            if (this._versionFooterLabel != null && GodotObject.IsInstanceValid(this._versionFooterLabel))
            {
                string fullVersion = this._gameVersionService != null
                    ? this._gameVersionService.FullVersion
                    : "v1.0.0+1000";
                this._versionFooterLabel.Text = $"BodyFPS {fullVersion} • Godot 4.7.2 (.NET 10)";
            }
            else
            {
                //Do nothing
            }
        }
        #endregion ApplyStaticLabels

        #region SubscribeSignals
        /// <summary>
        /// Attaches Godot UI signal and DI service event handlers.
        /// </summary>
        private void SubscribeSignals()
        {
            if (this._resumeButton != null)
            {
                this._resumeButton.Pressed += this.OnResumeButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._characterButton != null)
            {
                this._characterButton.Pressed += this.OnCharacterButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._sensitivitySlider != null)
            {
                this._sensitivitySlider.ValueChanged += this.OnSensitivitySliderValueChanged;
            }
            else
            {
                //Do nothing
            }

            if (this._invertYCheckButton != null)
            {
                this._invertYCheckButton.Toggled += this.OnInvertYCheckButtonToggled;
            }
            else
            {
                //Do nothing
            }

            if (this._windowModeButton != null)
            {
                this._windowModeButton.Pressed += this.OnWindowModeButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._resetPositionButton != null)
            {
                this._resetPositionButton.Pressed += this.OnResetPositionButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._quitButton != null)
            {
                this._quitButton.Pressed += this.OnQuitButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._characterSelectionService != null)
            {
                this._characterSelectionService.ProfileChanged += this.OnCharacterProfileChanged;
            }
            else
            {
                //Do nothing
            }

            if (this._settingsService != null)
            {
                this._settingsService.SettingsChanged += this.OnSettingsChanged;
            }
            else
            {
                //Do nothing
            }
        }
        #endregion SubscribeSignals

        #region UnsubscribeSignals
        /// <summary>
        /// Detaches Godot UI signal and DI service event handlers cleanly.
        /// </summary>
        private void UnsubscribeSignals()
        {
            if (this._resumeButton != null && GodotObject.IsInstanceValid(this._resumeButton))
            {
                this._resumeButton.Pressed -= this.OnResumeButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._characterButton != null && GodotObject.IsInstanceValid(this._characterButton))
            {
                this._characterButton.Pressed -= this.OnCharacterButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._sensitivitySlider != null && GodotObject.IsInstanceValid(this._sensitivitySlider))
            {
                this._sensitivitySlider.ValueChanged -= this.OnSensitivitySliderValueChanged;
            }
            else
            {
                //Do nothing
            }

            if (this._invertYCheckButton != null && GodotObject.IsInstanceValid(this._invertYCheckButton))
            {
                this._invertYCheckButton.Toggled -= this.OnInvertYCheckButtonToggled;
            }
            else
            {
                //Do nothing
            }

            if (this._windowModeButton != null && GodotObject.IsInstanceValid(this._windowModeButton))
            {
                this._windowModeButton.Pressed -= this.OnWindowModeButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._resetPositionButton != null && GodotObject.IsInstanceValid(this._resetPositionButton))
            {
                this._resetPositionButton.Pressed -= this.OnResetPositionButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._quitButton != null && GodotObject.IsInstanceValid(this._quitButton))
            {
                this._quitButton.Pressed -= this.OnQuitButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._characterSelectionService != null)
            {
                this._characterSelectionService.ProfileChanged -= this.OnCharacterProfileChanged;
            }
            else
            {
                //Do nothing
            }

            if (this._settingsService != null)
            {
                this._settingsService.SettingsChanged -= this.OnSettingsChanged;
            }
            else
            {
                //Do nothing
            }
        }
        #endregion UnsubscribeSignals

        #region RefreshMenuControls
        /// <summary>
        /// Synchronizes <c>CharacterButton</c> visibility, cyclic focus neighbors, sensitivity slider,
        /// invert-Y toggle, and display mode button text with active service state.
        /// </summary>
        private void RefreshMenuControls()
        {
            this.RefreshCharacterButtonState();
            this.RefreshSettingsControls();
        }
        #endregion RefreshMenuControls

        #region RefreshCharacterButtonState
        /// <summary>
        /// Synchronizes <c>CharacterButton</c> visibility, cyclic focus neighbors, and active profile label.
        /// </summary>
        private void RefreshCharacterButtonState()
        {
            bool isSelectionEnabled = this._featureService == null || this._featureService.IsCharacterSelectionEnabled;

            if (this._characterButton != null && GodotObject.IsInstanceValid(this._characterButton))
            {
                this._characterButton.Visible = isSelectionEnabled;
            }
            else
            {
                isSelectionEnabled = false;
            }

            this.ConfigureFocusNeighbors(isSelectionEnabled);

            if (isSelectionEnabled)
            {
                CharacterRigProfile activeProfile = this._characterSelectionService != null
                    ? this._characterSelectionService.CurrentProfile
                    : CharacterCatalog.DefaultProfile;
                int activeIndex = this._characterSelectionService != null
                    ? this._characterSelectionService.CurrentIndex
                    : 0;
                int totalAvailable = this._characterSelectionService != null
                    ? this._characterSelectionService.AvailableProfiles.Count
                    : CharacterCatalog.DefaultProfiles.Count;

                this.UpdateCharacterButtonLabel(activeProfile, activeIndex, totalAvailable);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion RefreshCharacterButtonState

        #region RefreshSettingsControls
        /// <summary>
        /// Synchronizes sensitivity, invert-Y, and window mode controls with <see cref="ISettingsService"/>.
        /// </summary>
        private void RefreshSettingsControls()
        {
            this._isSyncingControls = true;

            float sensitivity = this._settingsService != null
                ? PlayerSettingsModel.ClampMouseSensitivity(this._settingsService.MouseSensitivityMultiplier)
                : PlayerSettingsModel.DefaultMouseSensitivity;
            bool invertY = this._settingsService != null && this._settingsService.InvertYAxis;
            bool isFullscreen = this._settingsService != null && this._settingsService.IsFullscreen;

            if (this._sensitivitySlider != null && GodotObject.IsInstanceValid(this._sensitivitySlider))
            {
                this._sensitivitySlider.MinValue = PlayerSettingsModel.MinMouseSensitivity;
                this._sensitivitySlider.MaxValue = PlayerSettingsModel.MaxMouseSensitivity;
                this._sensitivitySlider.Step = PlayerSettingsModel.MouseSensitivityStep;
                this._sensitivitySlider.Value = sensitivity;
            }
            else
            {
                //Do nothing
            }

            this.UpdateSensitivityValueLabel(sensitivity);

            if (this._invertYCheckButton != null && GodotObject.IsInstanceValid(this._invertYCheckButton))
            {
                this._invertYCheckButton.ButtonPressed = invertY;
            }
            else
            {
                //Do nothing
            }

            if (this._windowModeButton != null && GodotObject.IsInstanceValid(this._windowModeButton))
            {
                this._windowModeButton.Text = isFullscreen
                    ? ScrPauseMenuController.FullscreenModeLabel
                    : ScrPauseMenuController.WindowedModeLabel;
            }
            else
            {
                //Do nothing
            }

            this._isSyncingControls = false;
        }
        #endregion RefreshSettingsControls

        #region ConfigureFocusNeighbors
        /// <summary>
        /// Configures closed cyclic vertical keyboard focus navigation across visible Pause Menu controls.
        /// </summary>
        /// <param name="includeCharacterButton">Whether <c>CharacterButton</c> is visible in the focus cycle.</param>
        private void ConfigureFocusNeighbors(bool includeCharacterButton)
        {
            if (this._resumeButton != null &&
                this._sensitivitySlider != null &&
                this._invertYCheckButton != null &&
                this._windowModeButton != null &&
                this._resetPositionButton != null &&
                this._quitButton != null &&
                GodotObject.IsInstanceValid(this._resumeButton) &&
                GodotObject.IsInstanceValid(this._sensitivitySlider) &&
                GodotObject.IsInstanceValid(this._invertYCheckButton) &&
                GodotObject.IsInstanceValid(this._windowModeButton) &&
                GodotObject.IsInstanceValid(this._resetPositionButton) &&
                GodotObject.IsInstanceValid(this._quitButton))
            {
                if (includeCharacterButton &&
                    this._characterButton != null &&
                    GodotObject.IsInstanceValid(this._characterButton))
                {
                    this._resumeButton.FocusNeighborTop = new NodePath("../QuitButton");
                    this._resumeButton.FocusNeighborBottom = new NodePath("../CharacterButton");
                    this._characterButton.FocusNeighborTop = new NodePath("../ResumeButton");
                    this._characterButton.FocusNeighborBottom = new NodePath("../SensitivityRow/SensitivitySlider");
                    this._sensitivitySlider.FocusNeighborTop = new NodePath("../../CharacterButton");
                }
                else
                {
                    this._resumeButton.FocusNeighborTop = new NodePath("../QuitButton");
                    this._resumeButton.FocusNeighborBottom = new NodePath("../SensitivityRow/SensitivitySlider");
                    this._sensitivitySlider.FocusNeighborTop = new NodePath("../../ResumeButton");
                }

                this._sensitivitySlider.FocusNeighborBottom = new NodePath("../../InvertYCheckButton");
                this._invertYCheckButton.FocusNeighborTop = new NodePath("../SensitivityRow/SensitivitySlider");
                this._invertYCheckButton.FocusNeighborBottom = new NodePath("../WindowModeButton");
                this._windowModeButton.FocusNeighborTop = new NodePath("../InvertYCheckButton");
                this._windowModeButton.FocusNeighborBottom = new NodePath("../ResetPositionButton");
                this._resetPositionButton.FocusNeighborTop = new NodePath("../WindowModeButton");
                this._resetPositionButton.FocusNeighborBottom = new NodePath("../QuitButton");
                this._quitButton.FocusNeighborTop = new NodePath("../ResetPositionButton");
                this._quitButton.FocusNeighborBottom = new NodePath("../ResumeButton");
            }
            else
            {
                //Do nothing
            }
        }
        #endregion ConfigureFocusNeighbors

        #region UpdateCharacterButtonLabel
        /// <summary>
        /// Updates <c>CharacterButton.Text</c> to display <paramref name="profile"/> via <see cref="PauseMenuState.FormatCharacterMenuEntryLabel"/>.
        /// </summary>
        /// <param name="profile">The currently active character rig profile.</param>
        /// <param name="activeIndex">Zero-based index in the active roster.</param>
        /// <param name="totalAvailable">Total number of available profiles in the roster.</param>
        private void UpdateCharacterButtonLabel(CharacterRigProfile profile, int activeIndex, int totalAvailable)
        {
            if (this._characterButton != null && GodotObject.IsInstanceValid(this._characterButton))
            {
                this._characterButton.Text = PauseMenuState.FormatCharacterMenuEntryLabel(
                    profile,
                    activeIndex,
                    totalAvailable);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion UpdateCharacterButtonLabel

        #region UpdateSensitivityValueLabel
        /// <summary>
        /// Updates <see cref="_sensitivityValueLabel"/> with the formatted sensitivity multiplier.
        /// </summary>
        /// <param name="sensitivity">Clamped sensitivity multiplier.</param>
        private void UpdateSensitivityValueLabel(float sensitivity)
        {
            if (this._sensitivityValueLabel != null && GodotObject.IsInstanceValid(this._sensitivityValueLabel))
            {
                this._sensitivityValueLabel.Text = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0:F2}x",
                    sensitivity);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion UpdateSensitivityValueLabel

        #region ReleaseControlFocus
        /// <summary>
        /// Releases focus from <paramref name="control"/> if it is valid and currently focused.
        /// </summary>
        /// <param name="control">The control whose focus should be cleared.</param>
        private void ReleaseControlFocus(Control? control)
        {
            if (control != null && GodotObject.IsInstanceValid(control) && control.HasFocus())
            {
                control.ReleaseFocus();
            }
            else
            {
                //Do nothing
            }
        }
        #endregion ReleaseControlFocus

        #region OnCharacterProfileChanged
        /// <summary>
        /// Updates <c>CharacterButton.Text</c> whenever <see cref="ICharacterSelectionService.ProfileChanged"/> fires.
        /// </summary>
        /// <param name="profile">The newly active character rig profile.</param>
        private void OnCharacterProfileChanged(CharacterRigProfile profile)
        {
            int activeIndex = this._characterSelectionService != null
                ? this._characterSelectionService.CurrentIndex
                : 0;
            int totalAvailable = this._characterSelectionService != null
                ? this._characterSelectionService.AvailableProfiles.Count
                : CharacterCatalog.DefaultProfiles.Count;
            this.UpdateCharacterButtonLabel(profile, activeIndex, totalAvailable);
        }
        #endregion OnCharacterProfileChanged

        #region OnSettingsChanged
        /// <summary>
        /// Refreshes sensitivity, invert-Y, and window mode controls whenever <see cref="ISettingsService.SettingsChanged"/> fires.
        /// </summary>
        private void OnSettingsChanged()
        {
            this.RefreshSettingsControls();
        }
        #endregion OnSettingsChanged

        #region OnResumeButtonPressed
        /// <summary>
        /// Handles activations of the <c>Resume</c> button.
        /// </summary>
        private void OnResumeButtonPressed()
        {
            this._logService?.Info<ScrPauseMenuController>("Pause menu option selected: Resume.");
            this.ResumeRequested?.Invoke();
        }
        #endregion OnResumeButtonPressed

        #region OnCharacterButtonPressed
        /// <summary>
        /// Handles activations of <c>CharacterButton</c>, requesting opening of <c>ScrCharacterSelect</c>.
        /// </summary>
        private void OnCharacterButtonPressed()
        {
            this._logService?.Info<ScrPauseMenuController>("Pause menu option selected: Character Select.");
            this.CharacterSelectRequested?.Invoke();
        }
        #endregion OnCharacterButtonPressed

        #region OnSensitivitySliderValueChanged
        /// <summary>
        /// Updates <see cref="ISettingsService.MouseSensitivityMultiplier"/> when the slider moves.
        /// </summary>
        /// <param name="newValue">The updated slider value.</param>
        private void OnSensitivitySliderValueChanged(double newValue)
        {
            if (!this._isSyncingControls)
            {
                float clamped = PlayerSettingsModel.ClampMouseSensitivity((float)newValue);
                this.UpdateSensitivityValueLabel(clamped);
                this._settingsService?.SetMouseSensitivityMultiplier(clamped, true);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion OnSensitivitySliderValueChanged

        #region OnInvertYCheckButtonToggled
        /// <summary>
        /// Updates <see cref="ISettingsService.InvertYAxis"/> when the checkbox toggles.
        /// </summary>
        /// <param name="toggledOn">Whether Y-axis inversion is enabled.</param>
        private void OnInvertYCheckButtonToggled(bool toggledOn)
        {
            if (!this._isSyncingControls)
            {
                this._settingsService?.SetInvertYAxis(toggledOn, true);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion OnInvertYCheckButtonToggled

        #region OnWindowModeButtonPressed
        /// <summary>
        /// Handles activations of <c>WindowModeButton</c>.
        /// </summary>
        private void OnWindowModeButtonPressed()
        {
            this._logService?.Info<ScrPauseMenuController>("Pause menu option selected: Window Mode Toggle.");
            this.WindowModeToggleRequested?.Invoke();
        }
        #endregion OnWindowModeButtonPressed

        #region OnResetPositionButtonPressed
        /// <summary>
        /// Handles activations of <c>ResetPositionButton</c>.
        /// </summary>
        private void OnResetPositionButtonPressed()
        {
            this._logService?.Info<ScrPauseMenuController>("Pause menu option selected: Reset Position.");
            this.ResetPositionRequested?.Invoke();
        }
        #endregion OnResetPositionButtonPressed

        #region OnQuitButtonPressed
        /// <summary>
        /// Handles activations of the <c>Quit</c> button.
        /// </summary>
        private void OnQuitButtonPressed()
        {
            this._logService?.Info<ScrPauseMenuController>("Pause menu option selected: Quit.");
            this.QuitRequested?.Invoke();
        }
        #endregion OnQuitButtonPressed

        #endregion Methods
    }
}
