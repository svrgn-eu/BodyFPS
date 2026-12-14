#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Core.Services;
using Core.Services.Contracts;
using Godot;
using Microsoft.Extensions.DependencyInjection;
using Scripts.Core;

namespace UI.Menus.CharacterSelect
{
    /// <summary>
    /// Two-column modal character selection and live <c>OwnWorld3D</c> 360-degree full-body 3D preview controller
    /// (<c>res://UI/Menus/CharacterSelect/ScrCharacterSelect.tscn</c>).
    /// </summary>
    public partial class ScrCharacterSelectController : Control
    {
        #region Events

        /// <summary>
        /// Raised after the player confirms a valid candidate via <c>ApplyButton</c>.
        /// </summary>
        public event Action<CharacterRigProfile>? CharacterApplied;

        /// <summary>
        /// Raised when the player cancels character selection via <c>BackButton</c>.
        /// </summary>
        public event Action? BackRequested;

        #endregion Events

        #region Properties

        /// <summary>
        /// Pre-allocated <see cref="StringName"/> for the preview <c>Idle</c> skeletal animation clip.
        /// </summary>
        private static readonly StringName IdleClipStringName = new StringName(CharacterSelectionState.PreviewAnimationClipName);

        /// <summary>
        /// Theme variation applied to the currently previewed roster button.
        /// </summary>
        private static readonly StringName RosterSelectedVariation = new StringName("CharacterRosterSelectedButton");

        /// <summary>
        /// Theme variation applied to <c>ClearanceStatusLabel</c> when clearance passes.
        /// </summary>
        private static readonly StringName ClearanceOkVariation = new StringName("CharacterMetaDetailLabel");

        /// <summary>
        /// Theme variation applied to <c>ClearanceStatusLabel</c> when clearance is insufficient.
        /// </summary>
        private static readonly StringName ClearanceWarningVariation = new StringName("CharacterStatusWarningLabel");

        /// <summary>
        /// Minimum horizontal/vertical size for dynamically spawned roster entry buttons.
        /// </summary>
        private static readonly Vector2 RosterButtonMinSize = new Vector2(240.0f, 40.0f);

        /// <summary>
        /// Gets or sets the idle turntable auto-rotation velocity in degrees per second.
        /// </summary>
        [Export]
        public float IdleAutoRotateDegreesPerSecond { get; set; } = CharacterSelectionState.DefaultAutoRotateDegreesPerSecond;

        /// <summary>
        /// Gets or sets horizontal mouse-drag orbit sensitivity in radians per pixel.
        /// </summary>
        [Export]
        public float DragOrbitRadiansPerPixel { get; set; } = 0.01f;

        /// <summary>
        /// Exported reference to the header roster counter <see cref="Label"/>.
        /// </summary>
        [Export]
        private Label? _rosterCounterLabel;

        /// <summary>
        /// Exported reference to the previous-character pager <see cref="Button"/>.
        /// </summary>
        [Export]
        private Button? _prevButton;

        /// <summary>
        /// Exported reference to the pager index <see cref="Label"/>.
        /// </summary>
        [Export]
        private Label? _pageLabel;

        /// <summary>
        /// Exported reference to the next-character pager <see cref="Button"/>.
        /// </summary>
        [Export]
        private Button? _nextButton;

        /// <summary>
        /// Exported reference to the scrollable roster <see cref="VBoxContainer"/>.
        /// </summary>
        [Export]
        private VBoxContainer? _rosterList;

        /// <summary>
        /// Exported reference to the interactive <see cref="SubViewportContainer"/> capturing drag orbit input.
        /// </summary>
        [Export]
        private SubViewportContainer? _previewViewportContainer;

        /// <summary>
        /// Exported reference to the isolated <c>OwnWorld3D</c> <see cref="SubViewport"/>.
        /// </summary>
        [Export]
        private SubViewport? _previewViewport;

        /// <summary>
        /// Exported reference to the 3D <see cref="Node3D"/> turntable pivot hosting the preview rig.
        /// </summary>
        [Export]
        private Node3D? _turntablePivot;

        /// <summary>
        /// Exported reference to the fixed-scale stage <see cref="Camera3D"/>.
        /// </summary>
        [Export]
        private Camera3D? _previewCamera;

        /// <summary>
        /// Exported reference to the counter-clockwise rotate <see cref="Button"/>.
        /// </summary>
        [Export]
        private Button? _rotateLeftButton;

        /// <summary>
        /// Exported reference to the view reset <see cref="Button"/>.
        /// </summary>
        [Export]
        private Button? _resetYawButton;

        /// <summary>
        /// Exported reference to the clockwise rotate <see cref="Button"/>.
        /// </summary>
        [Export]
        private Button? _rotateRightButton;

        /// <summary>
        /// Exported reference to the selected character title <see cref="Label"/>.
        /// </summary>
        [Export]
        private Label? _characterNameLabel;

        /// <summary>
        /// Exported reference to the selected character specifications <see cref="Label"/>.
        /// </summary>
        [Export]
        private Label? _characterSpecsLabel;

        /// <summary>
        /// Exported reference to the overhead clearance status <see cref="Label"/>.
        /// </summary>
        [Export]
        private Label? _clearanceStatusLabel;

        /// <summary>
        /// Exported reference to the modal <c>Back</c> <see cref="Button"/>.
        /// </summary>
        [Export]
        private Button? _backButton;

        /// <summary>
        /// Exported reference to the modal <c>Apply Character</c> <see cref="Button"/>.
        /// </summary>
        [Export]
        private Button? _applyButton;

        /// <summary>
        /// Cached packed scenes keyed by <see cref="CharacterRigProfile.ModelResourcePath"/>.
        /// </summary>
        private readonly Dictionary<string, PackedScene> _previewSceneCache;

        /// <summary>
        /// Dynamically created roster buttons paired with their bound handlers for clean teardown.
        /// </summary>
        private readonly List<(Button Button, Action PressedHandler, Action FocusHandler)> _rosterButtonEntries;

        /// <summary>
        /// Pure C# preview vs. committed character selection state machine.
        /// </summary>
        private CharacterSelectionState _selectionState;

        /// <summary>
        /// Optional character selection service managing the committed active rig and validators.
        /// </summary>
        private ICharacterSelectionService? _characterSelectionService;

        /// <summary>
        /// Optional structured log service resolved from <see cref="ServiceLocator"/>.
        /// </summary>
        private ILogService? _logService;

        /// <summary>
        /// Currently instanced preview <c>Mdl*</c> node attached beneath <see cref="_turntablePivot"/>.
        /// </summary>
        private Node? _activePreviewRig;

        /// <summary>
        /// Resource path of the currently spawned preview model to avoid redundant re-instancing.
        /// </summary>
        private string _activePreviewModelPath;

        /// <summary>
        /// Tracks whether primary mouse button drag is currently orbiting the 3D preview stage.
        /// </summary>
        private bool _isDraggingPreview;

        /// <summary>
        /// Gets the currently highlighted preview <see cref="CharacterRigProfile"/>.
        /// </summary>
        public CharacterRigProfile PreviewProfile
        {
            get
            {
                CharacterRigProfile result = this._selectionState.PreviewProfile;
                return result;
            }
        }

        #endregion Properties

        #region Construction

        #region ScrCharacterSelectController
        /// <summary>
        /// Initializes a new instance of the <see cref="ScrCharacterSelectController"/> class.
        /// </summary>
        public ScrCharacterSelectController()
        {
            this._previewSceneCache = new Dictionary<string, PackedScene>(StringComparer.OrdinalIgnoreCase);
            this._rosterButtonEntries = new List<(Button, Action, Action)>();
            this._selectionState = new CharacterSelectionState();
            this._activePreviewModelPath = string.Empty;
            this._isDraggingPreview = false;
        }
        #endregion ScrCharacterSelectController

        #endregion Construction

        #region Methods

        #region _Ready
        /// <summary>
        /// Enforces <see cref="Node.ProcessModeEnum.Always"/>, resolves DI services, validates <c>[Export]</c>
        /// node bindings, applies fixed-scale stage camera framing, and binds interaction signals.
        /// </summary>
        public override void _Ready()
        {
            this.ProcessMode = Node.ProcessModeEnum.Always;

            if (!Engine.IsEditorHint())
            {
                this._logService = ServiceLocator.Provider?.GetService<ILogService>();
                this._characterSelectionService = ServiceLocator.Provider?.GetService<ICharacterSelectionService>();

                this.ValidateExportedNodes();
                this.ApplyFixedCameraFraming();
                this.SubscribeSignals();
                this._logService?.Info<ScrCharacterSelectController>("ScrCharacterSelectController initialized.");
            }
            else
            {
                this.ApplyFixedCameraFraming();
            }
        }
        #endregion _Ready

        #region _ExitTree
        /// <summary>
        /// Releases preview model resources and disconnects all UI signal subscriptions cleanly.
        /// </summary>
        public override void _ExitTree()
        {
            if (!Engine.IsEditorHint())
            {
                this.UnsubscribeSignals();
                this.ClearRosterButtons();
                this.DestroyPreviewRig();
            }
            else
            {
                //Do nothing
            }

            base._ExitTree();
        }
        #endregion _ExitTree

        #region _Process
        /// <summary>
        /// Advances idle turntable auto-rotation at <see cref="IdleAutoRotateDegreesPerSecond"/>
        /// while the modal is visible and manual orbit is not pinned.
        /// </summary>
        /// <param name="delta">Elapsed frame duration in seconds.</param>
        public override void _Process(double delta)
        {
            if (!Engine.IsEditorHint() && this.Visible)
            {
                float deltaSeconds = (float)delta;
                float autoRotateRadiansPerSecond = this.IdleAutoRotateDegreesPerSecond * (MathF.PI / 180.0f);
                this._selectionState.StepAutoTurntable(deltaSeconds, autoRotateRadiansPerSecond);
                this.ApplyTurntableYaw();
            }
            else
            {
                //Do nothing
            }
        }
        #endregion _Process

        #region OpenMenu
        /// <summary>
        /// Initializes preview state from the committed <see cref="ICharacterSelectionService"/> selection,
        /// populates the scrollable N-model roster, spawns the live 3D <c>Idle</c> preview rig, and shows the modal.
        /// </summary>
        public void OpenMenu()
        {
            IReadOnlyList<CharacterRigProfile> catalog = this._characterSelectionService != null
                ? this._characterSelectionService.AvailableProfiles
                : CharacterCatalog.DefaultProfiles;
            string committedId = this._characterSelectionService != null
                ? this._characterSelectionService.CurrentProfile.ProfileId
                : CharacterCatalog.DefaultProfile.ProfileId;

            this._isDraggingPreview = false;
            this._selectionState = new CharacterSelectionState(catalog, committedId);

            this.ApplyFixedCameraFraming();
            this.ApplyTurntableYaw();
            this.RebuildRosterButtons();
            this.RefreshPreviewPresentation(true);

            this.Visible = true;
            this.FocusActiveRosterButton();
        }
        #endregion OpenMenu

        #region CloseMenu
        /// <summary>
        /// Detaches and frees the preview 3D rig (<c>0.00 ms</c> active-gameplay cost), releases UI focus,
        /// and hides the Character Selection modal.
        /// </summary>
        public void CloseMenu()
        {
            this._isDraggingPreview = false;
            this.DestroyPreviewRig();
            this.ReleaseAllFocus();
            this.Visible = false;
        }
        #endregion CloseMenu

        #region ValidateExportedNodes
        /// <summary>
        /// Logs structured warnings when any required <c>[Export]</c> child node reference is unbound.
        /// </summary>
        private void ValidateExportedNodes()
        {
            this.WarnIfMissing(this._rosterCounterLabel, nameof(this._rosterCounterLabel));
            this.WarnIfMissing(this._prevButton, nameof(this._prevButton));
            this.WarnIfMissing(this._pageLabel, nameof(this._pageLabel));
            this.WarnIfMissing(this._nextButton, nameof(this._nextButton));
            this.WarnIfMissing(this._rosterList, nameof(this._rosterList));
            this.WarnIfMissing(this._previewViewportContainer, nameof(this._previewViewportContainer));
            this.WarnIfMissing(this._previewViewport, nameof(this._previewViewport));
            this.WarnIfMissing(this._turntablePivot, nameof(this._turntablePivot));
            this.WarnIfMissing(this._previewCamera, nameof(this._previewCamera));
            this.WarnIfMissing(this._rotateLeftButton, nameof(this._rotateLeftButton));
            this.WarnIfMissing(this._resetYawButton, nameof(this._resetYawButton));
            this.WarnIfMissing(this._rotateRightButton, nameof(this._rotateRightButton));
            this.WarnIfMissing(this._characterNameLabel, nameof(this._characterNameLabel));
            this.WarnIfMissing(this._characterSpecsLabel, nameof(this._characterSpecsLabel));
            this.WarnIfMissing(this._clearanceStatusLabel, nameof(this._clearanceStatusLabel));
            this.WarnIfMissing(this._backButton, nameof(this._backButton));
            this.WarnIfMissing(this._applyButton, nameof(this._applyButton));
        }
        #endregion ValidateExportedNodes

        #region WarnIfMissing
        /// <summary>
        /// Emits an <see cref="ILogService.Warn{T}(string)"/> diagnostic if <paramref name="node"/> is null.
        /// </summary>
        /// <param name="node">The exported node reference to verify.</param>
        /// <param name="fieldName">The exporting field name for diagnostics.</param>
        private void WarnIfMissing(Node? node, string fieldName)
        {
            if (node == null)
            {
                this._logService?.Warn<ScrCharacterSelectController>(
                    $"ScrCharacterSelectController is missing exported node reference '{fieldName}'.");
            }
            else
            {
                //Do nothing
            }
        }
        #endregion WarnIfMissing

        #region SubscribeSignals
        /// <summary>
        /// Attaches pager, turntable orbit, viewport drag, and modal footer signal handlers.
        /// </summary>
        private void SubscribeSignals()
        {
            if (this._prevButton != null)
            {
                this._prevButton.Pressed += this.OnPrevButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._nextButton != null)
            {
                this._nextButton.Pressed += this.OnNextButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._rotateLeftButton != null)
            {
                this._rotateLeftButton.Pressed += this.OnRotateLeftButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._resetYawButton != null)
            {
                this._resetYawButton.Pressed += this.OnResetYawButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._rotateRightButton != null)
            {
                this._rotateRightButton.Pressed += this.OnRotateRightButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._backButton != null)
            {
                this._backButton.Pressed += this.OnBackButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._applyButton != null)
            {
                this._applyButton.Pressed += this.OnApplyButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._previewViewportContainer != null)
            {
                this._previewViewportContainer.GuiInput += this.OnPreviewViewportGuiInput;
            }
            else
            {
                //Do nothing
            }
        }
        #endregion SubscribeSignals

        #region UnsubscribeSignals
        /// <summary>
        /// Detaches pager, turntable orbit, viewport drag, and modal footer signal handlers cleanly.
        /// </summary>
        private void UnsubscribeSignals()
        {
            if (this._prevButton != null && GodotObject.IsInstanceValid(this._prevButton))
            {
                this._prevButton.Pressed -= this.OnPrevButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._nextButton != null && GodotObject.IsInstanceValid(this._nextButton))
            {
                this._nextButton.Pressed -= this.OnNextButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._rotateLeftButton != null && GodotObject.IsInstanceValid(this._rotateLeftButton))
            {
                this._rotateLeftButton.Pressed -= this.OnRotateLeftButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._resetYawButton != null && GodotObject.IsInstanceValid(this._resetYawButton))
            {
                this._resetYawButton.Pressed -= this.OnResetYawButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._rotateRightButton != null && GodotObject.IsInstanceValid(this._rotateRightButton))
            {
                this._rotateRightButton.Pressed -= this.OnRotateRightButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._backButton != null && GodotObject.IsInstanceValid(this._backButton))
            {
                this._backButton.Pressed -= this.OnBackButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._applyButton != null && GodotObject.IsInstanceValid(this._applyButton))
            {
                this._applyButton.Pressed -= this.OnApplyButtonPressed;
            }
            else
            {
                //Do nothing
            }

            if (this._previewViewportContainer != null && GodotObject.IsInstanceValid(this._previewViewportContainer))
            {
                this._previewViewportContainer.GuiInput -= this.OnPreviewViewportGuiInput;
            }
            else
            {
                //Do nothing
            }
        }
        #endregion UnsubscribeSignals

        #region ApplyFixedCameraFraming
        /// <summary>
        /// Anchors <see cref="_previewCamera"/> to the fixed <c>[-0.05 m, 2.05 m]</c> stage window so
        /// relative height differences across character models remain visually true to scale.
        /// </summary>
        private void ApplyFixedCameraFraming()
        {
            if (this._previewCamera != null && GodotObject.IsInstanceValid(this._previewCamera))
            {
                StageCameraFraming framing = CharacterSelectionState.ComputeFixedStageCameraFraming();
                this._previewCamera.Position = new Vector3(0.0f, framing.CenterY, framing.DistanceZ);
                this._previewCamera.Fov = framing.FovDegrees;
                this._previewCamera.Current = true;
            }
            else
            {
                //Do nothing
            }
        }
        #endregion ApplyFixedCameraFraming

        #region ApplyTurntableYaw
        /// <summary>
        /// Synchronizes <see cref="_turntablePivot"/> Y-axis rotation with <see cref="CharacterSelectionState.PreviewYawRadians"/>.
        /// </summary>
        private void ApplyTurntableYaw()
        {
            if (this._turntablePivot != null && GodotObject.IsInstanceValid(this._turntablePivot))
            {
                this._turntablePivot.Rotation = new Vector3(0.0f, this._selectionState.PreviewYawRadians, 0.0f);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion ApplyTurntableYaw

        #region RebuildRosterButtons
        /// <summary>
        /// Populates <see cref="_rosterList"/> dynamically with one button per catalog profile.
        /// </summary>
        private void RebuildRosterButtons()
        {
            this.ClearRosterButtons();

            if (this._rosterList != null && GodotObject.IsInstanceValid(this._rosterList))
            {
                IReadOnlyList<CharacterRigProfile> catalog = this._selectionState.Catalog;
                int index = 0;

                while (index < catalog.Count)
                {
                    int capturedIndex = index;
                    CharacterRigProfile profile = catalog[index];
                    bool isCommitted = index == this._selectionState.CommittedIndex;
                    string activeSuffix = isCommitted ? " [ACTIVE]" : string.Empty;

                    Button rosterButton = new Button
                    {
                        Name = $"RosterButton_{profile.ProfileId}",
                        CustomMinimumSize = ScrCharacterSelectController.RosterButtonMinSize,
                        FocusMode = Control.FocusModeEnum.All,
                        Alignment = HorizontalAlignment.Left,
                        Text = string.Format(
                            CultureInfo.InvariantCulture,
                            "{0} ({1:F2} m){2}",
                            profile.DisplayName,
                            profile.CrownHeightMeters,
                            activeSuffix)
                    };

                    Action pressedHandler = () => this.SelectPreviewByIndex(capturedIndex);
                    Action focusHandler = () => this.SelectPreviewByIndex(capturedIndex);

                    rosterButton.Pressed += pressedHandler;
                    rosterButton.FocusEntered += focusHandler;

                    this._rosterList.AddChild(rosterButton);
                    this._rosterButtonEntries.Add((rosterButton, pressedHandler, focusHandler));

                    index++;
                }
            }
            else
            {
                //Do nothing
            }
        }
        #endregion RebuildRosterButtons

        #region ClearRosterButtons
        /// <summary>
        /// Unsubscribes and frees all dynamically generated roster buttons inside <see cref="_rosterList"/>.
        /// </summary>
        private void ClearRosterButtons()
        {
            int index = 0;
            while (index < this._rosterButtonEntries.Count)
            {
                (Button button, Action pressedHandler, Action focusHandler) = this._rosterButtonEntries[index];
                if (GodotObject.IsInstanceValid(button))
                {
                    button.Pressed -= pressedHandler;
                    button.FocusEntered -= focusHandler;

                    if (button.GetParent() != null)
                    {
                        button.GetParent().RemoveChild(button);
                    }
                    else
                    {
                        //Do nothing
                    }

                    button.QueueFree();
                }
                else
                {
                    //Do nothing
                }

                index++;
            }

            this._rosterButtonEntries.Clear();
        }
        #endregion ClearRosterButtons

        #region SelectPreviewByIndex
        /// <summary>
        /// Highlights the roster entry at <paramref name="index"/> for live 3D preview without modifying <c>EntPlayerController</c>.
        /// </summary>
        /// <param name="index">Zero-based catalog index to preview.</param>
        private void SelectPreviewByIndex(int index)
        {
            if (index != this._selectionState.PreviewIndex && this._selectionState.SelectPreviewIndex(index))
            {
                this.RefreshPreviewPresentation(false);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion SelectPreviewByIndex

        #region RefreshPreviewPresentation
        /// <summary>
        /// Updates roster button selection styles, pager counters, metadata labels, clearance eligibility,
        /// and spawns the active preview <c>Mdl*.glb</c> rig when required.
        /// </summary>
        /// <param name="forceRespawnRig">Whether to unconditionally re-instantiate the 3D preview model.</param>
        private void RefreshPreviewPresentation(bool forceRespawnRig)
        {
            CharacterRigProfile profile = this._selectionState.PreviewProfile;
            int totalCount = this._selectionState.Catalog.Count;
            int currentSlot = this._selectionState.PreviewIndex + 1;
            string counterText = string.Format(CultureInfo.InvariantCulture, "{0} / {1}", currentSlot, totalCount);

            if (this._rosterCounterLabel != null && GodotObject.IsInstanceValid(this._rosterCounterLabel))
            {
                this._rosterCounterLabel.Text = counterText;
            }
            else
            {
                //Do nothing
            }

            if (this._pageLabel != null && GodotObject.IsInstanceValid(this._pageLabel))
            {
                this._pageLabel.Text = counterText;
            }
            else
            {
                //Do nothing
            }

            int buttonIndex = 0;
            while (buttonIndex < this._rosterButtonEntries.Count)
            {
                Button button = this._rosterButtonEntries[buttonIndex].Button;
                if (GodotObject.IsInstanceValid(button))
                {
                    button.ThemeTypeVariation = buttonIndex == this._selectionState.PreviewIndex
                        ? ScrCharacterSelectController.RosterSelectedVariation
                        : new StringName();
                }
                else
                {
                    //Do nothing
                }

                buttonIndex++;
            }

            if (this._characterNameLabel != null && GodotObject.IsInstanceValid(this._characterNameLabel))
            {
                this._characterNameLabel.Text = profile.DisplayName;
            }
            else
            {
                //Do nothing
            }

            if (this._characterSpecsLabel != null && GodotObject.IsInstanceValid(this._characterSpecsLabel))
            {
                this._characterSpecsLabel.Text = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0:F2} m Crown • {1:F2} m Eye • {2} quads",
                    profile.CrownHeightMeters,
                    profile.EyeHeightMeters,
                    profile.QuadCount);
            }
            else
            {
                //Do nothing
            }

            CharacterTransitionValidation validation = this._characterSelectionService != null
                ? this._characterSelectionService.CanSelectProfile(profile.ProfileId)
                : CharacterTransitionValidation.Allowed();

            if (this._clearanceStatusLabel != null && GodotObject.IsInstanceValid(this._clearanceStatusLabel))
            {
                if (validation.IsAllowed)
                {
                    float requiredHeadroom = profile.StandingCapsuleHeightMeters + FirstPersonKinematics.OverheadClearanceMarginMeters;
                    this._clearanceStatusLabel.ThemeTypeVariation = ScrCharacterSelectController.ClearanceOkVariation;
                    this._clearanceStatusLabel.Text = string.Format(
                        CultureInfo.InvariantCulture,
                        "Clearance: OK (>= {0:F2} m)",
                        requiredHeadroom);
                }
                else
                {
                    this._clearanceStatusLabel.ThemeTypeVariation = ScrCharacterSelectController.ClearanceWarningVariation;
                    this._clearanceStatusLabel.Text = !string.IsNullOrWhiteSpace(validation.RejectionReason)
                        ? validation.RejectionReason
                        : CharacterCatalog.FormatClearanceWarning(profile);
                }
            }
            else
            {
                //Do nothing
            }

            if (this._applyButton != null && GodotObject.IsInstanceValid(this._applyButton))
            {
                this._applyButton.Disabled = !validation.IsAllowed;
            }
            else
            {
                //Do nothing
            }

            if (forceRespawnRig ||
                !string.Equals(this._activePreviewModelPath, profile.ModelResourcePath, StringComparison.OrdinalIgnoreCase) ||
                this._activePreviewRig == null ||
                !GodotObject.IsInstanceValid(this._activePreviewRig))
            {
                this.SpawnPreviewRig(profile);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion RefreshPreviewPresentation

        #region SpawnPreviewRig
        /// <summary>
        /// Instantiates the visual-only <c>Mdl*.glb</c> rig for <paramref name="profile"/> under
        /// <see cref="_turntablePivot"/> with both <c>HeadMesh</c> and <c>BodyMesh</c> visible and
        /// starts continuous linear <c>Idle</c> playback.
        /// </summary>
        /// <param name="profile">The target preview character profile.</param>
        private void SpawnPreviewRig(CharacterRigProfile profile)
        {
            this.DestroyPreviewRig();

            if (this._turntablePivot != null &&
                GodotObject.IsInstanceValid(this._turntablePivot) &&
                !string.IsNullOrWhiteSpace(profile.ModelResourcePath))
            {
                PackedScene? packedScene = this.ResolvePreviewScene(profile.ModelResourcePath);
                if (packedScene != null)
                {
                    Node? instance = packedScene.Instantiate();
                    if (instance != null)
                    {
                        instance.Name = string.IsNullOrWhiteSpace(profile.NodeName)
                            ? "PreviewRig"
                            : profile.NodeName;
                        this._turntablePivot.AddChild(instance);
                        this._activePreviewRig = instance;
                        this._activePreviewModelPath = profile.ModelResourcePath;

                        this.ConfigurePreviewMeshVisibility(instance);
                        this.StartPreviewIdleAnimation(instance);
                    }
                    else
                    {
                        //Do nothing
                    }
                }
                else
                {
                    this._logService?.Warn<ScrCharacterSelectController>(
                        $"Unable to load preview character model '{profile.ModelResourcePath}'.");
                }
            }
            else
            {
                //Do nothing
            }
        }
        #endregion SpawnPreviewRig

        #region DestroyPreviewRig
        /// <summary>
        /// Detaches and queues freeing of the active preview character rig instance.
        /// </summary>
        private void DestroyPreviewRig()
        {
            if (this._activePreviewRig != null && GodotObject.IsInstanceValid(this._activePreviewRig))
            {
                Node? parent = this._activePreviewRig.GetParent();
                if (parent != null)
                {
                    parent.RemoveChild(this._activePreviewRig);
                }
                else
                {
                    //Do nothing
                }

                this._activePreviewRig.QueueFree();
            }
            else
            {
                //Do nothing
            }

            this._activePreviewRig = null;
            this._activePreviewModelPath = string.Empty;
        }
        #endregion DestroyPreviewRig

        #region ResolvePreviewScene
        /// <summary>
        /// Resolves and caches a <see cref="PackedScene"/> for <paramref name="resourcePath"/>.
        /// </summary>
        /// <param name="resourcePath">Godot <c>res://</c> path to the <c>Mdl*.glb</c> scene.</param>
        /// <returns>The loaded <see cref="PackedScene"/>, or <c>null</c> if unavailable.</returns>
        private PackedScene? ResolvePreviewScene(string resourcePath)
        {
            PackedScene? result = null;

            if (!this._previewSceneCache.TryGetValue(resourcePath, out PackedScene? cached) &&
                ResourceLoader.Exists(resourcePath))
            {
                cached = ResourceLoader.Load<PackedScene>(resourcePath);
                if (cached != null)
                {
                    this._previewSceneCache[resourcePath] = cached;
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

            result = cached;
            return result;
        }
        #endregion ResolvePreviewScene

        #region ConfigurePreviewMeshVisibility
        /// <summary>
        /// Ensures every <see cref="MeshInstance3D"/> in the preview rig (including <c>HeadMesh</c> and <c>BodyMesh</c>)
        /// is visible and casts normal studio shadows onto the preview pedestal.
        /// </summary>
        /// <param name="rootNode">The root node of the instanced preview rig.</param>
        private void ConfigurePreviewMeshVisibility(Node rootNode)
        {
            if (rootNode is MeshInstance3D meshInstance)
            {
                meshInstance.Visible = true;
                meshInstance.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
            }
            else
            {
                //Do nothing
            }

            int childCount = rootNode.GetChildCount();
            int index = 0;
            while (index < childCount)
            {
                this.ConfigurePreviewMeshVisibility(rootNode.GetChild(index));
                index++;
            }
        }
        #endregion ConfigurePreviewMeshVisibility

        #region StartPreviewIdleAnimation
        /// <summary>
        /// Locates the preview rig's <see cref="AnimationPlayer"/>, configures linear looping on <c>Idle</c>,
        /// and starts playback immediately.
        /// </summary>
        /// <param name="rootNode">The root node of the instanced preview rig.</param>
        private void StartPreviewIdleAnimation(Node rootNode)
        {
            AnimationPlayer? animationPlayer = this.FindFirstChildOfType<AnimationPlayer>(rootNode);
            if (animationPlayer != null &&
                GodotObject.IsInstanceValid(animationPlayer) &&
                animationPlayer.HasAnimation(ScrCharacterSelectController.IdleClipStringName))
            {
                Animation? idleAnimation = animationPlayer.GetAnimation(ScrCharacterSelectController.IdleClipStringName);
                if (idleAnimation != null)
                {
                    idleAnimation.LoopMode = Animation.LoopModeEnum.Linear;
                }
                else
                {
                    //Do nothing
                }

                animationPlayer.SpeedScale = FirstPersonKinematics.DefaultAnimationSpeedScale;
                animationPlayer.Play(ScrCharacterSelectController.IdleClipStringName);
                animationPlayer.Advance(0.0);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion StartPreviewIdleAnimation

        #region FindFirstChildOfType
        /// <summary>
        /// Recursively locates the first child node of type <typeparamref name="T"/> beneath <paramref name="rootNode"/>.
        /// </summary>
        /// <typeparam name="T">Target node type.</typeparam>
        /// <param name="rootNode">Root subtree node.</param>
        /// <returns>The first matching child node, or <c>null</c> if none exists.</returns>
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

        #region FocusActiveRosterButton
        /// <summary>
        /// Assigns keyboard/gamepad focus to the roster button matching <see cref="CharacterSelectionState.PreviewIndex"/>.
        /// </summary>
        private void FocusActiveRosterButton()
        {
            int targetIndex = this._selectionState.PreviewIndex;
            if (this.IsInsideTree() &&
                targetIndex >= 0 &&
                targetIndex < this._rosterButtonEntries.Count)
            {
                Button targetButton = this._rosterButtonEntries[targetIndex].Button;
                if (GodotObject.IsInstanceValid(targetButton))
                {
                    targetButton.GrabFocus();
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
        #endregion FocusActiveRosterButton

        #region ReleaseAllFocus
        /// <summary>
        /// Releases focus from all interactive controls within the Character Selection modal.
        /// </summary>
        private void ReleaseAllFocus()
        {
            this.ReleaseControlFocus(this._prevButton);
            this.ReleaseControlFocus(this._nextButton);
            this.ReleaseControlFocus(this._rotateLeftButton);
            this.ReleaseControlFocus(this._resetYawButton);
            this.ReleaseControlFocus(this._rotateRightButton);
            this.ReleaseControlFocus(this._backButton);
            this.ReleaseControlFocus(this._applyButton);

            int index = 0;
            while (index < this._rosterButtonEntries.Count)
            {
                this.ReleaseControlFocus(this._rosterButtonEntries[index].Button);
                index++;
            }
        }
        #endregion ReleaseAllFocus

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

        #region OnPrevButtonPressed
        /// <summary>
        /// Steps backward across the character catalog with wrap-around.
        /// </summary>
        private void OnPrevButtonPressed()
        {
            this._selectionState.StepPreview(-1);
            this.RefreshPreviewPresentation(false);
        }
        #endregion OnPrevButtonPressed

        #region OnNextButtonPressed
        /// <summary>
        /// Steps forward across the character catalog with wrap-around.
        /// </summary>
        private void OnNextButtonPressed()
        {
            this._selectionState.StepPreview(1);
            this.RefreshPreviewPresentation(false);
        }
        #endregion OnNextButtonPressed

        #region OnRotateLeftButtonPressed
        /// <summary>
        /// Rotates the 3D preview turntable counter-clockwise by <c>22.5</c> degrees and pauses auto-orbit.
        /// </summary>
        private void OnRotateLeftButtonPressed()
        {
            this._selectionState.AddManualYawDelta(-CharacterSelectionState.ManualRotateStepRadians);
            this.ApplyTurntableYaw();
        }
        #endregion OnRotateLeftButtonPressed

        #region OnRotateRightButtonPressed
        /// <summary>
        /// Rotates the 3D preview turntable clockwise by <c>22.5</c> degrees and pauses auto-orbit.
        /// </summary>
        private void OnRotateRightButtonPressed()
        {
            this._selectionState.AddManualYawDelta(CharacterSelectionState.ManualRotateStepRadians);
            this.ApplyTurntableYaw();
        }
        #endregion OnRotateRightButtonPressed

        #region OnResetYawButtonPressed
        /// <summary>
        /// Resets turntable yaw to <c>+22</c> degrees and resumes idle auto-orbit.
        /// </summary>
        private void OnResetYawButtonPressed()
        {
            this._selectionState.ResetPreviewYaw();
            this.ApplyTurntableYaw();
        }
        #endregion OnResetYawButtonPressed

        #region OnPreviewViewportGuiInput
        /// <summary>
        /// Handles horizontal left-mouse drag gestures across <see cref="_previewViewportContainer"/>
        /// for 360-degree manual turntable inspection.
        /// </summary>
        /// <param name="event">The incoming GUI input event.</param>
        private void OnPreviewViewportGuiInput(InputEvent @event)
        {
            if (@event is InputEventMouseButton mouseButton &&
                mouseButton.ButtonIndex == MouseButton.Left)
            {
                this._isDraggingPreview = mouseButton.Pressed;
                this._previewViewportContainer?.AcceptEvent();
            }
            else if (@event is InputEventMouseMotion mouseMotion &&
                     (this._isDraggingPreview || (mouseMotion.ButtonMask & MouseButtonMask.Left) != 0))
            {
                float deltaRadians = mouseMotion.Relative.X * this.DragOrbitRadiansPerPixel;
                this._selectionState.AddManualYawDelta(deltaRadians);
                this.ApplyTurntableYaw();
                this._previewViewportContainer?.AcceptEvent();
            }
            else
            {
                //Do nothing
            }
        }
        #endregion OnPreviewViewportGuiInput

        #region OnBackButtonPressed
        /// <summary>
        /// Cancels uncommitted preview browsing and emits <see cref="BackRequested"/>.
        /// </summary>
        private void OnBackButtonPressed()
        {
            this._selectionState.CancelPreview();
            this._logService?.Info<ScrCharacterSelectController>("Character selection cancelled via Back.");
            this.BackRequested?.Invoke();
        }
        #endregion OnBackButtonPressed

        #region OnApplyButtonPressed
        /// <summary>
        /// Validates and commits the currently previewed character profile, persisting the selection
        /// and emitting <see cref="CharacterApplied"/>.
        /// </summary>
        private void OnApplyButtonPressed()
        {
            CharacterRigProfile candidate = this._selectionState.PreviewProfile;
            bool canApply = true;

            if (this._characterSelectionService != null)
            {
                canApply = this._characterSelectionService.SetProfile(candidate.ProfileId, true);
            }
            else
            {
                //Do nothing
            }

            if (canApply)
            {
                CharacterRigProfile committed = this._selectionState.CommitPreview();
                this._logService?.Info<ScrCharacterSelectController>(
                    $"Character selection applied: ProfileId={committed.ProfileId}.");
                this.CloseMenu();
                this.CharacterApplied?.Invoke(committed);
            }
            else
            {
                this.RefreshPreviewPresentation(false);
            }
        }
        #endregion OnApplyButtonPressed

        #endregion Methods
    }
}
