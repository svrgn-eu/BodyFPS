#nullable enable
using System;
using System.Collections.Generic;
using Core;
using Core.Services;
using Core.Services.Contracts;
using Godot;
using Microsoft.Extensions.DependencyInjection;
using Scripts.Core;

namespace Entities.Player
{
    /// <summary>
    /// Full-body first-person player controller handling mouse look, <see cref="InputActions"/> movement,
    /// <see cref="CharacterBody3D"/> collision sliding, head shadow-only rendering, same-frame N-model character
    /// rig switching, overhead clearance validation, spawn pose reset, and directional locomotion animation blending.
    /// </summary>
    public partial class EntPlayerController : CharacterBody3D
    {
        #region Properties

        /// <summary>
        /// Pre-allocated <see cref="StringName"/> for the <c>Idle</c> animation clip.
        /// </summary>
        private static readonly StringName IdleClipStringName = new StringName(FirstPersonKinematics.IdleAnimationName);

        /// <summary>
        /// Pre-allocated <see cref="StringName"/> for the <c>Walk</c> animation clip.
        /// </summary>
        private static readonly StringName WalkClipStringName = new StringName(FirstPersonKinematics.WalkAnimationName);

        /// <summary>
        /// Pre-allocated <see cref="StringName"/> for the <c>WalkBack</c> animation clip.
        /// </summary>
        private static readonly StringName WalkBackClipStringName = new StringName(FirstPersonKinematics.WalkBackAnimationName);

        /// <summary>
        /// Pre-allocated <see cref="StringName"/> for the <c>StrafeLeft</c> animation clip.
        /// </summary>
        private static readonly StringName StrafeLeftClipStringName = new StringName(FirstPersonKinematics.StrafeLeftAnimationName);

        /// <summary>
        /// Pre-allocated <see cref="StringName"/> for the <c>StrafeRight</c> animation clip.
        /// </summary>
        private static readonly StringName StrafeRightClipStringName = new StringName(FirstPersonKinematics.StrafeRightAnimationName);

        /// <summary>
        /// Pre-allocated <see cref="StringName"/> for the <c>Run</c> animation clip.
        /// </summary>
        private static readonly StringName RunClipStringName = new StringName(FirstPersonKinematics.RunAnimationName);

        /// <summary>
        /// Pre-allocated <see cref="StringName"/> for the <c>CrouchIdle</c> animation clip.
        /// </summary>
        private static readonly StringName CrouchIdleClipStringName = new StringName(FirstPersonKinematics.CrouchIdleAnimationName);

        /// <summary>
        /// Pre-allocated <see cref="StringName"/> for the <c>CrouchWalk</c> animation clip.
        /// </summary>
        private static readonly StringName CrouchWalkClipStringName = new StringName(FirstPersonKinematics.CrouchWalkAnimationName);

        /// <summary>
        /// Pre-allocated <see cref="StringName"/> for the <c>Jump</c> animation clip.
        /// </summary>
        private static readonly StringName JumpClipStringName = new StringName(FirstPersonKinematics.JumpAnimationName);

        /// <summary>
        /// Gets or sets the active character model variant (<see cref="CharacterModelVariant.Female"/> by default).
        /// </summary>
        [Export]
        public CharacterModelVariant ActiveCharacterVariant { get; set; } = CharacterModelVariant.Female;

        /// <summary>
        /// Gets or sets the optional female character rig scene override used as a fast-path cache entry.
        /// </summary>
        [Export]
        public PackedScene? FemaleModelScene { get; set; }

        /// <summary>
        /// Gets or sets the optional male character rig scene override used as a fast-path cache entry.
        /// </summary>
        [Export]
        public PackedScene? MaleModelScene { get; set; }

        /// <summary>
        /// Gets or sets the horizontal walking speed in meters per second.
        /// </summary>
        [Export]
        public float WalkSpeed { get; set; } = FirstPersonKinematics.DefaultWalkSpeed;

        /// <summary>
        /// Gets or sets the crouched horizontal walking speed in meters per second.
        /// </summary>
        [Export]
        public float CrouchWalkSpeed { get; set; } = FirstPersonKinematics.DefaultCrouchWalkSpeed;

        /// <summary>
        /// Gets or sets the grounded vertical jump launch velocity in meters per second.
        /// </summary>
        [Export]
        public float JumpVelocity { get; set; } = FirstPersonKinematics.DefaultJumpVelocity;

        /// <summary>
        /// Gets or sets the stance transition interpolation speed in inverse seconds (<c>1/s</c>).
        /// </summary>
        [Export]
        public float CrouchTransitionSpeed { get; set; } = FirstPersonKinematics.DefaultCrouchTransitionSpeed;

        /// <summary>
        /// Gets or sets a value indicating whether <c>game_crouch</c> operates as press-to-toggle rather than hold-to-crouch.
        /// </summary>
        [Export]
        public bool ToggleCrouch { get; set; } = false;

        /// <summary>
        /// Gets or sets the pure-forward sprinting speed in meters per second.
        /// </summary>
        [Export]
        public float SprintSpeed { get; set; } = FirstPersonKinematics.DefaultSprintSpeed;

        /// <summary>
        /// Gets or sets the sprint speed and FOV blend interpolation speed in inverse seconds (<c>1/s</c>).
        /// </summary>
        [Export]
        public float SprintTransitionSpeed { get; set; } = FirstPersonKinematics.DefaultSprintTransitionSpeed;

        /// <summary>
        /// Gets or sets the baseline first-person <c>Camera3D.Fov</c> in degrees while standing or walking.
        /// </summary>
        [Export]
        public float BaseFovDegrees { get; set; } = FirstPersonKinematics.DefaultBaseFovDegrees;

        /// <summary>
        /// Gets or sets the additive first-person <c>Camera3D.Fov</c> widening in degrees at full forward sprint.
        /// </summary>
        [Export]
        public float SprintFovOffsetDegrees { get; set; } = FirstPersonKinematics.DefaultSprintFovOffsetDegrees;

        /// <summary>
        /// Gets or sets a value indicating whether <c>game_sprint</c> operates as press-to-toggle rather than hold-to-sprint.
        /// </summary>
        [Export]
        public bool ToggleSprint { get; set; } = false;

        /// <summary>
        /// Gets or sets the base mouse look sensitivity in radians per pixel.
        /// </summary>
        [Export]
        public float MouseSensitivity { get; set; } = FirstPersonKinematics.DefaultMouseSensitivity;

        /// <summary>
        /// Gets or sets the downward gravitational acceleration in meters per second squared.
        /// </summary>
        [Export]
        public float Gravity { get; set; } = FirstPersonKinematics.DefaultGravity;

        /// <summary>
        /// Gets the active N-model <see cref="CharacterRigProfile"/> currently applied to this controller.
        /// </summary>
        public CharacterRigProfile ActiveCharacterProfile { get; private set; }

        /// <summary>
        /// Gets a value indicating whether the player is currently logically crouched.
        /// </summary>
        public bool IsCrouched
        {
            get
            {
                bool result = this._isCrouched;
                return result;
            }
        }

        /// <summary>
        /// Gets the current normalized crouch interpolation factor in <c>[0.0f, 1.0f]</c>.
        /// </summary>
        public float CrouchBlend
        {
            get
            {
                float result = this._crouchBlend;
                return result;
            }
        }

        /// <summary>
        /// Gets a value indicating whether the player is currently pure-forward sprinting.
        /// </summary>
        public bool IsSprinting
        {
            get
            {
                bool result = this._isSprinting;
                return result;
            }
        }

        /// <summary>
        /// Gets the current normalized sprint interpolation factor in <c>[0.0f, 1.0f]</c>.
        /// </summary>
        public float SprintBlend
        {
            get
            {
                float result = this._sprintBlend;
                return result;
            }
        }

        /// <summary>
        /// Lazy cache of loaded character <see cref="PackedScene"/> assets keyed by <see cref="CharacterRigProfile.ModelResourcePath"/>.
        /// </summary>
        private readonly Dictionary<string, PackedScene> _modelSceneCache;

        /// <summary>
        /// Cached standing/crouching capsule collision shape node updated synchronously during stance and character transitions.
        /// </summary>
        private CollisionShape3D? _collisionShape;

        /// <summary>
        /// Cached duplicated capsule shape resource resized dynamically during crouch transitions and character swaps.
        /// </summary>
        private CapsuleShape3D? _capsuleShape;

        /// <summary>
        /// Cached upward shape-cast node verifying standing overhead headroom before uncrouching or jumping.
        /// </summary>
        private ShapeCast3D? _ceilingShapeCast;

        /// <summary>
        /// Cached eye-level camera pivot node rotated for vertical pitch and snapped to variant eye height.
        /// </summary>
        private Node3D? _cameraPivot;

        /// <summary>
        /// Cached first-person camera node.
        /// </summary>
        private Camera3D? _camera;

        /// <summary>
        /// Cached animation player driving locomotion cycles on the active character rig.
        /// </summary>
        private AnimationPlayer? _animationPlayer;

        /// <summary>
        /// Optional structured log service resolved from <see cref="ServiceLocator"/>.
        /// </summary>
        private ILogService? _logService;

        /// <summary>
        /// Optional pause service resolved from <see cref="ServiceLocator"/>.
        /// </summary>
        private IPauseService? _pauseService;

        /// <summary>
        /// Optional feature toggle service resolved from <see cref="ServiceLocator"/>.
        /// </summary>
        private IFeatureService? _featureService;

        /// <summary>
        /// Optional character selection service resolved from <see cref="ServiceLocator"/>.
        /// </summary>
        private ICharacterSelectionService? _characterSelectionService;

        /// <summary>
        /// Optional settings service providing mouse sensitivity multiplier and Y-axis inversion state.
        /// </summary>
        private ISettingsService? _settingsService;

        /// <summary>
        /// Current horizontal yaw orientation in radians.
        /// </summary>
        private float _yaw;

        /// <summary>
        /// Current vertical camera pitch orientation in radians.
        /// </summary>
        private float _pitch;

        /// <summary>
        /// Recorded initial spawn world position captured in <see cref="_Ready"/>.
        /// </summary>
        private Vector3 _spawnPosition;

        /// <summary>
        /// Recorded initial spawn yaw angle in radians captured in <see cref="_Ready"/>.
        /// </summary>
        private float _spawnYaw;

        /// <summary>
        /// Clamped mouse look sensitivity multiplier read from <see cref="ISettingsService"/>.
        /// </summary>
        private float _mouseSensitivityMultiplier;

        /// <summary>
        /// Indicates whether vertical mouse look pitch is inverted via <see cref="ISettingsService"/>.
        /// </summary>
        private bool _invertYAxis;

        /// <summary>
        /// Tracks whether mouse capture is active for first-person look and movement.
        /// </summary>
        private bool _isMouseCaptured;

        /// <summary>
        /// Caches whether a host modal pause coordinator owns <see cref="InputActions.UiPauseMenuToggle"/>.
        /// </summary>
        private bool _hasHostPauseCoordinator;

        /// <summary>
        /// Tracks whether the character is logically in the crouched stance.
        /// </summary>
        private bool _isCrouched;

        /// <summary>
        /// Tracks the smooth crouch interpolation factor in <c>[0.0f, 1.0f]</c>.
        /// </summary>
        private float _crouchBlend;

        /// <summary>
        /// Tracks whether overhead geometry currently obstructs standing clearance.
        /// </summary>
        private bool _hasCeilingObstruction;

        /// <summary>
        /// Tracks whether head mesh nodes on the active model use <c>ShadowsOnly</c> casting.
        /// </summary>
        private bool _isHeadShadowsOnly;

        /// <summary>
        /// Buffers a non-echo <see cref="InputActions.GameJump"/> press received between physics ticks.
        /// </summary>
        private bool _jumpPressedBuffer;

        /// <summary>
        /// Buffers a non-echo <see cref="InputActions.GameCrouch"/> press received between physics ticks.
        /// </summary>
        private bool _crouchPressedBuffer;

        /// <summary>
        /// Tracks whether <see cref="InputActions.GameJump"/> was held on the previous physics tick for rising-edge detection.
        /// </summary>
        private bool _wasJumpHeldLastTick;

        /// <summary>
        /// Tracks whether <see cref="InputActions.GameCrouch"/> was held on the previous physics tick for rising-edge detection.
        /// </summary>
        private bool _wasCrouchHeldLastTick;

        /// <summary>
        /// Tracks whether pure-forward sprinting is currently active.
        /// </summary>
        private bool _isSprinting;

        /// <summary>
        /// Tracks whether toggle-sprint mode is currently latched on.
        /// </summary>
        private bool _isSprintLatched;

        /// <summary>
        /// Tracks the smooth sprint interpolation factor in <c>[0.0f, 1.0f]</c>.
        /// </summary>
        private float _sprintBlend;

        /// <summary>
        /// Buffers a non-echo <see cref="InputActions.GameSprint"/> press received between physics ticks.
        /// </summary>
        private bool _sprintPressedBuffer;

        /// <summary>
        /// Tracks whether <see cref="InputActions.GameSprint"/> was held on the previous physics tick for rising-edge detection.
        /// </summary>
        private bool _wasSprintHeldLastTick;

        /// <summary>
        /// Tracks whether intentional horizontal movement input was applied on the previous physics tick for wall-stop detection.
        /// </summary>
        private bool _hadMoveInputLastTick;

        /// <summary>
        /// Caches the last locomotion animation clip name requested on <see cref="_animationPlayer"/> to avoid per-tick interop allocations.
        /// </summary>
        private string _lastRequestedAnimation;

        /// <summary>
        /// Caches the last <see cref="AnimationPlayer.SpeedScale"/> applied to <see cref="_animationPlayer"/>.
        /// </summary>
        private float _lastAppliedSpeedScale;

        #endregion Properties

        #region Construction

        #region EntPlayerController
        /// <summary>
        /// Initializes a new instance of the <see cref="EntPlayerController"/> class.
        /// </summary>
        public EntPlayerController()
        {
            this._modelSceneCache = new Dictionary<string, PackedScene>(StringComparer.OrdinalIgnoreCase);
            this.ActiveCharacterProfile = CharacterCatalog.DefaultProfile;
            this._yaw = 0.0f;
            this._pitch = 0.0f;
            this._spawnPosition = Vector3.Zero;
            this._spawnYaw = 0.0f;
            this._mouseSensitivityMultiplier = PlayerSettingsModel.DefaultMouseSensitivity;
            this._invertYAxis = false;
            this._isMouseCaptured = false;
            this._hasHostPauseCoordinator = false;
            this._isCrouched = false;
            this._crouchBlend = 0.0f;
            this._hasCeilingObstruction = false;
            this._isHeadShadowsOnly = true;
            this._jumpPressedBuffer = false;
            this._crouchPressedBuffer = false;
            this._wasJumpHeldLastTick = false;
            this._wasCrouchHeldLastTick = false;
            this._isSprinting = false;
            this._isSprintLatched = false;
            this._sprintBlend = 0.0f;
            this._sprintPressedBuffer = false;
            this._wasSprintHeldLastTick = false;
            this._hadMoveInputLastTick = false;
            this._lastRequestedAnimation = string.Empty;
            this._lastAppliedSpeedScale = FirstPersonKinematics.DefaultAnimationSpeedScale;
        }
        #endregion EntPlayerController

        #endregion Construction

        #region Methods

        #region _Ready
        /// <summary>
        /// Duplicates the capsule collider shape, resolves DI services, applies the initial <see cref="CharacterRigProfile"/>
        /// with deterministic fallback, registers pre-mutation validation, records spawn pose, and captures the cursor.
        /// </summary>
        public override void _Ready()
        {
            if (!Engine.IsEditorHint())
            {
                InputActions.EnsureRegistered();
                this._logService = ServiceLocator.Provider?.GetService<ILogService>();
                this._pauseService = ServiceLocator.Provider?.GetService<IPauseService>();
                this._featureService = ServiceLocator.Provider?.GetService<IFeatureService>();
                this._characterSelectionService = ServiceLocator.Provider?.GetService<ICharacterSelectionService>();
                this._settingsService = ServiceLocator.Provider?.GetService<ISettingsService>();
                this._hasHostPauseCoordinator = this.IsHostedByModalCoordinator();

                if (this._settingsService != null)
                {
                    this.SyncSettingsFromService();
                    this._settingsService.SettingsChanged += this.OnSettingsChanged;
                }
                else
                {
                    //Do nothing
                }

                this._collisionShape = this.GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
                this.EnsureUniqueCapsuleShape();
                this._ceilingShapeCast = this.GetNodeOrNull<ShapeCast3D>("CeilingCheck");
                this._cameraPivot = this.GetNodeOrNull<Node3D>("CameraPivot");
                this._camera = this.GetNodeOrNull<Camera3D>("CameraPivot/Camera3D");

                if (this._ceilingShapeCast != null)
                {
                    this._ceilingShapeCast.Enabled = false;
                    this._ceilingShapeCast.AddException(this);
                }
                else
                {
                    //Do nothing
                }

                if (this._camera != null)
                {
                    this._camera.Current = true;
                }
                else
                {
                    //Do nothing
                }

                CharacterRigProfile initialProfile = FirstPersonKinematics.GetCharacterRigProfile(this.ActiveCharacterVariant);
                if (this._featureService != null && !this._featureService.IsCharacterSelectionEnabled)
                {
                    initialProfile = CharacterCatalog.DefaultProfile;
                }
                else if (this._characterSelectionService != null)
                {
                    initialProfile = this._characterSelectionService.CurrentProfile;
                }
                else
                {
                    //Do nothing
                }

                bool appliedInitial = this.ApplyCharacterProfile(initialProfile);
                if (!appliedInitial)
                {
                    this._logService?.Warn<EntPlayerController>(
                        $"Initial character profile '{initialProfile.ProfileId}' failed to apply; falling back to '{CharacterCatalog.DefaultProfile.ProfileId}'.");
                    this.ApplyCharacterProfile(CharacterCatalog.DefaultProfile);
                    this._characterSelectionService?.SetProfile(CharacterCatalog.DefaultProfile.ProfileId, false);
                }
                else
                {
                    //Do nothing
                }

                if (this._characterSelectionService != null)
                {
                    this._characterSelectionService.RegisterTransitionValidator(this.ValidateCharacterTransition);
                    this._characterSelectionService.ProfileChanged += this.OnCharacterProfileChanged;
                }
                else
                {
                    //Do nothing
                }

                this._yaw = FirstPersonKinematics.WrapAngle(this.Rotation.Y);
                float rawPitch = this._cameraPivot != null ? this._cameraPivot.Rotation.X : 0.0f;
                this._pitch = float.IsFinite(rawPitch)
                    ? Math.Clamp(rawPitch, FirstPersonKinematics.MinPitchRadians, FirstPersonKinematics.MaxPitchRadians)
                    : 0.0f;
                this._spawnPosition = this.GlobalPosition;
                this._spawnYaw = this._yaw;
                this.ApplyLookOrientation();

                this._isMouseCaptured = true;
                Input.MouseMode = Input.MouseModeEnum.Captured;

                this._logService?.Info<EntPlayerController>("EntPlayerController initialized.");
            }
            else
            {
                //Do nothing
            }
        }
        #endregion _Ready

        #region _ExitTree
        /// <summary>
        /// Unsubscribes from character selection and settings events and unregisters transition validation on exit.
        /// </summary>
        public override void _ExitTree()
        {
            if (!Engine.IsEditorHint())
            {
                if (this._characterSelectionService != null)
                {
                    this._characterSelectionService.ProfileChanged -= this.OnCharacterProfileChanged;
                    this._characterSelectionService.UnregisterTransitionValidator(this.ValidateCharacterTransition);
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
            else
            {
                //Do nothing
            }

            base._ExitTree();
        }
        #endregion _ExitTree

        #region _Notification
        /// <summary>
        /// Releases mouse capture cleanly when the application window loses focus outside the editor.
        /// </summary>
        /// <param name="what">The Godot notification identifier.</param>
        public override void _Notification(int what)
        {
            base._Notification(what);

            if (!Engine.IsEditorHint() && what == (int)Node.NotificationApplicationFocusOut)
            {
                this._isMouseCaptured = false;
                this._sprintPressedBuffer = false;
                this._isSprintLatched = false;
                Input.MouseMode = Input.MouseModeEnum.Visible;
            }
            else
            {
                //Do nothing
            }
        }
        #endregion _Notification

        #region _UnhandledInput
        /// <summary>
        /// Processes standalone mouse capture toggle/click recapture, buffered action presses,
        /// and relative mouse look motion events scaled by <see cref="ISettingsService"/> preferences.
        /// </summary>
        /// <param name="event">The incoming Godot input event.</param>
        public override void _UnhandledInput(InputEvent @event)
        {
            if (!Engine.IsEditorHint() && @event != null)
            {
                this._hasHostPauseCoordinator = this.IsHostedByModalCoordinator();
                this.SyncMouseCaptureState();

                if (!this._hasHostPauseCoordinator &&
                    @event.IsActionPressed(InputActions.UiPauseMenuToggle) &&
                    !@event.IsEcho())
                {
                    this.ToggleMouseCapture();
                    this.GetViewport()?.SetInputAsHandled();
                }
                else if (!this._hasHostPauseCoordinator &&
                         Input.MouseMode != Input.MouseModeEnum.Captured &&
                         !this.IsGameplayPaused() &&
                         @event is InputEventMouseButton mouseBtn &&
                         mouseBtn.Pressed &&
                         mouseBtn.ButtonIndex == MouseButton.Left)
                {
                    Input.MouseMode = Input.MouseModeEnum.Captured;
                    this._isMouseCaptured = true;
                    this.GetViewport()?.SetInputAsHandled();
                }
                else if (this._isMouseCaptured &&
                         Input.MouseMode == Input.MouseModeEnum.Captured)
                {
                    if (@event.IsActionPressed(InputActions.GameJump) && !@event.IsEcho())
                    {
                        this._jumpPressedBuffer = true;
                    }
                    else if (@event.IsActionPressed(InputActions.GameCrouch) && !@event.IsEcho())
                    {
                        this._crouchPressedBuffer = true;
                    }
                    else if (@event.IsActionPressed(InputActions.GameSprint) && !@event.IsEcho())
                    {
                        this._sprintPressedBuffer = true;
                    }
                    else if (@event is InputEventMouseMotion mouseMotion)
                    {
                        float effectiveSensitivity = PlayerSettingsModel.ComputeEffectiveRadiansPerPixel(
                            this.MouseSensitivity,
                            this._mouseSensitivityMultiplier);
                        LookAngles updated = FirstPersonKinematics.UpdateLookAngles(
                            this._yaw,
                            this._pitch,
                            mouseMotion.Relative.X,
                            mouseMotion.Relative.Y,
                            effectiveSensitivity,
                            this._invertYAxis,
                            FirstPersonKinematics.MinPitchRadians,
                            FirstPersonKinematics.MaxPitchRadians);

                        this._yaw = updated.YawRadians;
                        this._pitch = updated.PitchRadians;
                        this.ApplyLookOrientation();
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
                //Do nothing
            }
        }
        #endregion _UnhandledInput

        #region _PhysicsProcess
        /// <summary>
        /// Evaluates tactical/system pause gating, overhead headroom, and <see cref="FirstPersonKinematics"/>
        /// stance/vertical/horizontal kinematics, updates collider and camera bounds, executes
        /// <see cref="CharacterBody3D.MoveAndSlide"/>, and drives locomotion animations.
        /// </summary>
        /// <param name="delta">Elapsed physics step duration in seconds.</param>
        public override void _PhysicsProcess(double delta)
        {
            if (!Engine.IsEditorHint())
            {
                if (this._pauseService != null && this._pauseService.GameplayTimeScale <= 0.0f)
                {
                    this._jumpPressedBuffer = false;
                    this._crouchPressedBuffer = false;
                    this._sprintPressedBuffer = false;
                    this._isSprintLatched = false;

                    if (this._animationPlayer != null && GodotObject.IsInstanceValid(this._animationPlayer))
                    {
                        this._animationPlayer.SpeedScale = 0.0f;
                        this._lastAppliedSpeedScale = 0.0f;
                    }
                    else
                    {
                        //Do nothing
                    }
                }
                else
                {
                    this.SyncMouseCaptureState();

                    bool isInputActive = this._isMouseCaptured && (Input.MouseMode == Input.MouseModeEnum.Captured);
                    bool isJumpingEnabled = this._featureService == null || this._featureService.IsJumpingEnabled;
                    bool isCrouchingEnabled = this._featureService == null || this._featureService.IsCrouchingEnabled;
                    bool isSprintingEnabled = this._featureService == null || this._featureService.IsSprintingEnabled;

                    Vector2 moveInput = Vector2.Zero;
                    bool jumpJustPressed = false;
                    bool crouchJustPressed = false;
                    bool crouchHeld = this._isCrouched;
                    bool sprintJustPressed = false;
                    bool sprintHeld = false;

                    if (isInputActive)
                    {
                        moveInput = Input.GetVector(
                            InputActions.GameMoveLeft,
                            InputActions.GameMoveRight,
                            InputActions.GameMoveForward,
                            InputActions.GameMoveBack);

                        bool jumpHeldNow = Input.IsActionPressed(InputActions.GameJump);
                        bool crouchHeldNow = Input.IsActionPressed(InputActions.GameCrouch);
                        bool sprintHeldNow = Input.IsActionPressed(InputActions.GameSprint);

                        jumpJustPressed = this._jumpPressedBuffer || (jumpHeldNow && !this._wasJumpHeldLastTick);
                        crouchJustPressed = this._crouchPressedBuffer || (crouchHeldNow && !this._wasCrouchHeldLastTick);
                        sprintJustPressed = this._sprintPressedBuffer || (sprintHeldNow && !this._wasSprintHeldLastTick);
                        crouchHeld = crouchHeldNow;
                        sprintHeld = sprintHeldNow;

                        this._wasJumpHeldLastTick = jumpHeldNow;
                        this._wasCrouchHeldLastTick = crouchHeldNow;
                        this._wasSprintHeldLastTick = sprintHeldNow;
                        this._jumpPressedBuffer = false;
                        this._crouchPressedBuffer = false;
                        this._sprintPressedBuffer = false;
                    }
                    else
                    {
                        this._jumpPressedBuffer = false;
                        this._crouchPressedBuffer = false;
                        this._sprintPressedBuffer = false;
                        this._isSprintLatched = false;
                        this._wasJumpHeldLastTick = Input.IsActionPressed(InputActions.GameJump);
                        this._wasCrouchHeldLastTick = Input.IsActionPressed(InputActions.GameCrouch);
                        this._wasSprintHeldLastTick = Input.IsActionPressed(InputActions.GameSprint);
                    }

                    float rightInput = moveInput.X;
                    float forwardInput = -moveInput.Y;
                    CharacterRigProfile activeProfile = this.ActiveCharacterProfile;
                    bool hasCeilingObstruction = this.HasStandingOverheadObstruction(activeProfile);
                    this._hasCeilingObstruction = hasCeilingObstruction;
                    float deltaSeconds = (float)delta;

                    if (FirstPersonKinematics.ShouldSprintCancelToggleCrouch(
                            this._isCrouched,
                            this.ToggleCrouch,
                            crouchJustPressed,
                            hasCeilingObstruction,
                            isSprintingEnabled,
                            isInputActive,
                            this.ToggleSprint,
                            sprintHeld,
                            sprintJustPressed,
                            this._isSprintLatched,
                            rightInput,
                            forwardInput))
                    {
                        this._isCrouched = false;
                    }
                    else
                    {
                        //Do nothing
                    }

                    StanceState stance = FirstPersonKinematics.UpdateStance(
                        this._isCrouched,
                        this._crouchBlend,
                        crouchHeld,
                        crouchJustPressed,
                        this.ToggleCrouch,
                        isCrouchingEnabled,
                        hasCeilingObstruction,
                        deltaSeconds,
                        this.WalkSpeed,
                        this.CrouchWalkSpeed,
                        this.CrouchTransitionSpeed,
                        activeProfile.StandingCapsuleHeightMeters,
                        activeProfile.CrouchCapsuleHeightMeters,
                        activeProfile.EyeHeightMeters,
                        activeProfile.CrouchEyeHeightMeters,
                        FirstPersonKinematics.StandingCameraForwardOffset,
                        FirstPersonKinematics.CrouchCameraForwardOffset);

                    this._isCrouched = stance.IsCrouched;
                    this._crouchBlend = stance.CrouchBlend;

                    bool isActuallyMoving = !this._hadMoveInputLastTick ||
                                            FirstPersonKinematics.IsMoving(this.Velocity.X, this.Velocity.Z);
                    float previousPlanarSpeed = MathF.Sqrt((this.Velocity.X * this.Velocity.X) + (this.Velocity.Z * this.Velocity.Z));

                    SprintState sprintState = FirstPersonKinematics.UpdateSprint(
                        this._isSprinting,
                        this._isSprintLatched,
                        this._sprintBlend,
                        sprintHeld,
                        sprintJustPressed,
                        this.ToggleSprint,
                        isSprintingEnabled,
                        isInputActive,
                        this.IsOnFloor(),
                        stance.IsCrouched,
                        stance.CrouchBlend,
                        crouchHeld,
                        crouchJustPressed,
                        this.ToggleCrouch,
                        hasCeilingObstruction,
                        rightInput,
                        forwardInput,
                        deltaSeconds,
                        isActuallyMoving,
                        previousPlanarSpeed,
                        this.WalkSpeed,
                        this.SprintSpeed,
                        this.CrouchWalkSpeed,
                        this.SprintTransitionSpeed,
                        activeProfile.EyeHeightMeters,
                        activeProfile.CrouchEyeHeightMeters,
                        FirstPersonKinematics.DefaultSprintEyeHeightDrop,
                        FirstPersonKinematics.StandingCameraForwardOffset,
                        FirstPersonKinematics.SprintCameraForwardOffset,
                        FirstPersonKinematics.CrouchCameraForwardOffset,
                        this.BaseFovDegrees,
                        this.SprintFovOffsetDegrees,
                        FirstPersonKinematics.DefaultSprintMinForwardInput);

                    this._isSprinting = sprintState.IsSprinting;
                    this._isSprintLatched = sprintState.IsSprintLatched;
                    this._sprintBlend = sprintState.SprintBlend;
                    this._hadMoveInputLastTick = isInputActive &&
                                                 ((MathF.Abs(rightInput) > 1e-4f) || (MathF.Abs(forwardInput) > 1e-4f));

                    this.ApplyKinematicsGeometryAndFov(stance, sprintState);

                    HorizontalVelocity horizontal = FirstPersonKinematics.ComputeHorizontalVelocity(
                        this._yaw,
                        rightInput,
                        forwardInput,
                        sprintState.ActiveMoveSpeed);

                    float verticalVelocity = FirstPersonKinematics.ComputeVerticalVelocity(
                        this.Velocity.Y,
                        this.IsOnFloor(),
                        this.IsOnCeiling(),
                        jumpJustPressed,
                        isJumpingEnabled,
                        hasCeilingObstruction,
                        deltaSeconds,
                        this.JumpVelocity,
                        this.Gravity,
                        FirstPersonKinematics.DefaultMaxFallSpeed);

                    this.Velocity = new Vector3(horizontal.X, verticalVelocity, horizontal.Z);
                    this.MoveAndSlide();

                    if (this.IsOnCeiling() && this.Velocity.Y > 0.0f)
                    {
                        this.Velocity = new Vector3(this.Velocity.X, 0.0f, this.Velocity.Z);
                    }
                    else
                    {
                        //Do nothing
                    }

                    this.UpdateLocomotionAnimation(
                        this.IsOnFloor(),
                        this._isCrouched,
                        this._isSprinting,
                        rightInput,
                        forwardInput,
                        this.Velocity.X,
                        this.Velocity.Z);
                }
            }
            else
            {
                //Do nothing
            }
        }
        #endregion _PhysicsProcess

        #region ResetToSpawnPose
        /// <summary>
        /// Restores the player body to its recorded initial spawn position and yaw orientation,
        /// clears velocity and stance/sprint state, resets look pitch to <c>0</c>, and snaps camera and capsule geometry.
        /// </summary>
        public void ResetToSpawnPose()
        {
            this.GlobalPosition = this._spawnPosition;
            this.Velocity = Vector3.Zero;
            this._yaw = this._spawnYaw;
            this._pitch = 0.0f;
            this._isCrouched = false;
            this._crouchBlend = 0.0f;
            this._isSprinting = false;
            this._isSprintLatched = false;
            this._sprintBlend = 0.0f;
            this._jumpPressedBuffer = false;
            this._crouchPressedBuffer = false;
            this._sprintPressedBuffer = false;
            this._wasJumpHeldLastTick = false;
            this._wasCrouchHeldLastTick = false;
            this._wasSprintHeldLastTick = false;
            this._hadMoveInputLastTick = false;

            this.ApplyLookOrientation();

            CharacterRigProfile activeProfile = this.ActiveCharacterProfile;
            this._hasCeilingObstruction = this.HasStandingOverheadObstruction(activeProfile);
            this.SnapCameraAndCapsuleGeometry(activeProfile);
            this.UpdateLocomotionAnimation(
                true,
                false,
                false,
                0.0f,
                0.0f,
                0.0f,
                0.0f);
        }
        #endregion ResetToSpawnPose

        #region CaptureTelemetrySnapshot
        /// <summary>
        /// Captures an immutable <see cref="ShowcaseTelemetrySnapshot"/> describing active rig specs,
        /// head <c>ShadowsOnly</c> configuration, camera eye/FOV/near clip, capsule dimensions,
        /// floor/ceiling status, velocity, look angles, animation clip/phase, and runtime FPS/version.
        /// </summary>
        /// <param name="fullVersion">Formatted application semantic version string.</param>
        /// <param name="framesPerSecond">Current measured engine frame rate in FPS.</param>
        /// <returns>A populated <see cref="ShowcaseTelemetrySnapshot"/> value.</returns>
        public ShowcaseTelemetrySnapshot CaptureTelemetrySnapshot(string fullVersion, float framesPerSecond)
        {
            CharacterRigProfile profile = this.ActiveCharacterProfile;
            float eyeX = 0.0f;
            float eyeY = profile.EyeHeightMeters;
            float eyeZ = FirstPersonKinematics.StandingCameraForwardOffset;

            if (this._cameraPivot != null && GodotObject.IsInstanceValid(this._cameraPivot))
            {
                Vector3 pivotPosition = this._cameraPivot.Position;
                eyeX = pivotPosition.X;
                eyeY = pivotPosition.Y;
                eyeZ = pivotPosition.Z;
            }
            else
            {
                //Do nothing
            }

            float nearClip = 0.04f;
            float fovDegrees = this.BaseFovDegrees;
            if (this._camera != null && GodotObject.IsInstanceValid(this._camera))
            {
                nearClip = this._camera.Near;
                fovDegrees = this._camera.Fov;
            }
            else
            {
                //Do nothing
            }

            float capsuleRadius = this._capsuleShape != null
                ? this._capsuleShape.Radius
                : profile.CapsuleRadiusMeters;
            float capsuleHeight = this._capsuleShape != null
                ? this._capsuleShape.Height
                : profile.StandingCapsuleHeightMeters;

            bool isOnFloor = this.IsInsideTree() && this.IsOnFloor();
            bool hasCeilingObstruction = this.IsInsideTree()
                ? this.HasStandingOverheadObstruction(profile)
                : this._hasCeilingObstruction;
            this._hasCeilingObstruction = hasCeilingObstruction;

            float planarSpeed = MathF.Sqrt((this.Velocity.X * this.Velocity.X) + (this.Velocity.Z * this.Velocity.Z));
            float verticalSpeed = this.Velocity.Y;
            float yawDegrees = this._yaw * (180.0f / MathF.PI);
            float pitchDegrees = this._pitch * (180.0f / MathF.PI);

            string activeAnimName = string.IsNullOrEmpty(this._lastRequestedAnimation)
                ? FirstPersonKinematics.IdleAnimationName
                : this._lastRequestedAnimation;
            float normalizedPhase = 0.0f;

            if (this._animationPlayer != null && GodotObject.IsInstanceValid(this._animationPlayer))
            {
                string currentAnimation = this._animationPlayer.CurrentAnimation;
                if (!string.IsNullOrEmpty(currentAnimation))
                {
                    activeAnimName = currentAnimation;
                }
                else
                {
                    //Do nothing
                }

                double length = this._animationPlayer.CurrentAnimationLength;
                if (length > 1e-5)
                {
                    double position = this._animationPlayer.CurrentAnimationPosition;
                    normalizedPhase = Math.Clamp((float)(position / length), 0.0f, 1.0f);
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

            ShowcaseTelemetrySnapshot result = new ShowcaseTelemetrySnapshot(
                profile.DisplayName,
                profile.CrownHeightMeters,
                profile.QuadCount,
                this._isHeadShadowsOnly,
                eyeX,
                eyeY,
                eyeZ,
                nearClip,
                fovDegrees,
                capsuleRadius,
                capsuleHeight,
                isOnFloor,
                hasCeilingObstruction,
                planarSpeed,
                verticalSpeed,
                yawDegrees,
                pitchDegrees,
                activeAnimName,
                normalizedPhase,
                framesPerSecond,
                fullVersion);

            return result;
        }
        #endregion CaptureTelemetrySnapshot

        #region ApplyCharacterVariant
        /// <summary>
        /// Applies the <see cref="CharacterRigProfile"/> matching <paramref name="variant"/>, verifying upward headroom,
        /// swapping the instanced <c>Mdl*</c> rig node, preserving normalized animation playback phase, configuring
        /// shadow-only head rendering, and snapping eye height and capsule bounds synchronously on the exact same frame.
        /// </summary>
        /// <param name="variant">The character model variant to activate.</param>
        /// <returns><c>true</c> if <paramref name="variant"/> is active after the call; otherwise, <c>false</c>.</returns>
        public bool ApplyCharacterVariant(CharacterModelVariant variant)
        {
            CharacterRigProfile profile = FirstPersonKinematics.GetCharacterRigProfile(variant);
            bool result = this.ApplyCharacterProfile(profile);
            return result;
        }
        #endregion ApplyCharacterVariant

        #region ApplyCharacterProfile
        /// <summary>
        /// Applies the requested N-model <see cref="CharacterRigProfile"/>, verifying feature flags and upward headroom,
        /// swapping the instanced <c>Mdl*</c> rig node, preserving normalized animation playback phase, configuring
        /// shadow-only head rendering strictly within the active model subtree, and snapping eye height and capsule bounds.
        /// </summary>
        /// <param name="profile">The character rig profile to activate.</param>
        /// <returns><c>true</c> if <paramref name="profile"/> is active after the call; otherwise, <c>false</c>.</returns>
        public bool ApplyCharacterProfile(CharacterRigProfile profile)
        {
            bool result = false;
            CharacterTransitionValidation validation = this.ValidateCharacterTransition(profile);

            if (!validation.IsAllowed)
            {
                this._logService?.Info<EntPlayerController>(
                    $"Rejected character swap to '{profile.ProfileId}': {validation.RejectionReason}");
            }
            else
            {
                Node? existingModel = this.FindActiveModelNode();
                Node? activeModel = null;
                bool didSwapModel = false;

                string previousClip = string.Empty;
                float previousPosition = 0.0f;
                float previousLength = 0.0f;
                bool wasPlaying = false;

                if (this._animationPlayer != null && GodotObject.IsInstanceValid(this._animationPlayer))
                {
                    previousClip = this._animationPlayer.CurrentAnimation;
                    wasPlaying = this._animationPlayer.IsPlaying();

                    if (!string.IsNullOrEmpty(previousClip))
                    {
                        previousPosition = (float)this._animationPlayer.CurrentAnimationPosition;
                        previousLength = (float)this._animationPlayer.CurrentAnimationLength;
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

                if (existingModel != null &&
                    string.Equals(existingModel.Name.ToString(), profile.NodeName, StringComparison.Ordinal) &&
                    string.Equals(this.ActiveCharacterProfile.ModelResourcePath, profile.ModelResourcePath, StringComparison.OrdinalIgnoreCase))
                {
                    activeModel = existingModel;
                    result = true;
                }
                else
                {
                    PackedScene? targetScene = this.ResolveCharacterScene(profile);
                    if (targetScene != null)
                    {
                        Node? instanced = targetScene.Instantiate();
                        if (instanced != null)
                        {
                            if (existingModel != null)
                            {
                                this.RemoveChild(existingModel);
                                existingModel.QueueFree();
                            }
                            else
                            {
                                //Do nothing
                            }

                            instanced.Name = string.IsNullOrWhiteSpace(profile.NodeName)
                                ? $"Mdl{profile.ProfileId}"
                                : profile.NodeName;
                            this.AddChild(instanced);
                            activeModel = instanced;
                            didSwapModel = true;
                            result = true;
                        }
                        else
                        {
                            //Do nothing
                        }
                    }
                    else
                    {
                        this._logService?.Warn<EntPlayerController>(
                            $"Character model scene '{profile.ModelResourcePath}' could not be resolved for profile '{profile.ProfileId}'.");
                    }
                }

                if (result)
                {
                    this.ActiveCharacterProfile = profile;
                    this.ActiveCharacterVariant = profile.Variant;
                    this.SnapCameraAndCapsuleGeometry(profile);

                    this._animationPlayer = activeModel != null
                        ? this.FindFirstChildOfType<AnimationPlayer>(activeModel)
                        : null;

                    this._isHeadShadowsOnly = false;
                    if (activeModel != null)
                    {
                        this.ConfigureMeshShadows(activeModel);
                    }
                    else
                    {
                        //Do nothing
                    }

                    this.ConfigureAndRestoreAnimations(
                        didSwapModel,
                        previousClip,
                        previousPosition,
                        previousLength,
                        wasPlaying);
                }
                else
                {
                    //Do nothing
                }
            }

            return result;
        }
        #endregion ApplyCharacterProfile

        #region ValidateCharacterTransition
        /// <summary>
        /// Pre-mutation transition validator registered with <see cref="ICharacterSelectionService"/>
        /// to reject disallowed or ceiling-obstructed character switches before service state mutates.
        /// </summary>
        /// <param name="targetProfile">The candidate target character rig profile.</param>
        /// <returns>The <see cref="CharacterTransitionValidation"/> outcome.</returns>
        private CharacterTransitionValidation ValidateCharacterTransition(CharacterRigProfile targetProfile)
        {
            CharacterTransitionValidation result = CharacterTransitionValidation.Allowed();

            if (this._featureService != null &&
                !this._featureService.IsCharacterSelectionEnabled &&
                !string.Equals(targetProfile.ProfileId, CharacterCatalog.DefaultProfile.ProfileId, StringComparison.OrdinalIgnoreCase))
            {
                result = CharacterTransitionValidation.Rejected(
                    "Character selection is disabled by feature configuration.");
            }
            else if (!this.HasExpansionHeadroom(targetProfile))
            {
                result = CharacterTransitionValidation.Rejected(
                    CharacterCatalog.FormatClearanceWarning(targetProfile));
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion ValidateCharacterTransition

        #region OnCharacterProfileChanged
        /// <summary>
        /// Applies character profile changes emitted by <see cref="ICharacterSelectionService.ProfileChanged"/>
        /// (including while <c>SceneTree.Paused</c> is active), reverting the service state if overhead clearance fails.
        /// </summary>
        /// <param name="requestedProfile">The requested character rig profile.</param>
        private void OnCharacterProfileChanged(CharacterRigProfile requestedProfile)
        {
            bool applied = this.ApplyCharacterProfile(requestedProfile);

            if (!applied &&
                this._characterSelectionService != null &&
                !string.Equals(
                    this._characterSelectionService.CurrentProfile.ProfileId,
                    this.ActiveCharacterProfile.ProfileId,
                    StringComparison.OrdinalIgnoreCase))
            {
                this._characterSelectionService.SetProfile(this.ActiveCharacterProfile.ProfileId, false);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion OnCharacterProfileChanged

        #region OnSettingsChanged
        /// <summary>
        /// Refreshes cached sensitivity multiplier and Y-axis inversion flags when <see cref="ISettingsService"/> updates.
        /// </summary>
        private void OnSettingsChanged()
        {
            this.SyncSettingsFromService();
        }
        #endregion OnSettingsChanged

        #region SyncSettingsFromService
        /// <summary>
        /// Reads mouse sensitivity multiplier and Y-axis inversion state from <see cref="ISettingsService"/>.
        /// </summary>
        private void SyncSettingsFromService()
        {
            if (this._settingsService != null)
            {
                this._mouseSensitivityMultiplier = PlayerSettingsModel.ClampMouseSensitivity(
                    this._settingsService.MouseSensitivityMultiplier);
                this._invertYAxis = this._settingsService.InvertYAxis;
            }
            else
            {
                //Do nothing
            }
        }
        #endregion SyncSettingsFromService

        #region EnsureUniqueCapsuleShape
        /// <summary>
        /// Duplicates the scene's <see cref="CapsuleShape3D"/> resource in <c>_Ready</c> so runtime height
        /// mutations remain isolated to this player instance rather than mutating shared sub-resources.
        /// </summary>
        private void EnsureUniqueCapsuleShape()
        {
            if (this._collisionShape != null && this._collisionShape.Shape is CapsuleShape3D existingCapsule)
            {
                if (existingCapsule.Duplicate() is CapsuleShape3D duplicatedCapsule)
                {
                    this._collisionShape.Shape = duplicatedCapsule;
                    this._capsuleShape = duplicatedCapsule;
                }
                else
                {
                    this._capsuleShape = existingCapsule;
                }
            }
            else
            {
                //Do nothing
            }
        }
        #endregion EnsureUniqueCapsuleShape

        #region IsHostedByModalCoordinator
        /// <summary>
        /// Queries <see cref="IPauseService.HasModalCoordinator"/> to determine whether a host modal coordinator
        /// owns <see cref="InputActions.UiPauseMenuToggle"/>.
        /// </summary>
        /// <returns><c>true</c> if a modal pause coordinator is registered; otherwise, <c>false</c>.</returns>
        private bool IsHostedByModalCoordinator()
        {
            bool result = this._pauseService != null && this._pauseService.HasModalCoordinator;
            return result;
        }
        #endregion IsHostedByModalCoordinator

        #region IsGameplayPaused
        /// <summary>
        /// Evaluates whether system or tactical gameplay pause is currently active.
        /// </summary>
        /// <returns><c>true</c> if gameplay is paused; otherwise, <c>false</c>.</returns>
        private bool IsGameplayPaused()
        {
            bool result = (this._pauseService != null &&
                           (this._pauseService.IsSystemPaused || this._pauseService.GameplayTimeScale <= 0.0f)) ||
                          (this.GetTree()?.Paused ?? false);
            return result;
        }
        #endregion IsGameplayPaused

        #region ApplyLookOrientation
        /// <summary>
        /// Applies the current yaw to the player body and pitch to the eye-level camera pivot.
        /// </summary>
        private void ApplyLookOrientation()
        {
            this.Rotation = new Vector3(0.0f, this._yaw, 0.0f);

            if (this._cameraPivot != null && GodotObject.IsInstanceValid(this._cameraPivot))
            {
                this._cameraPivot.Rotation = new Vector3(this._pitch, 0.0f, 0.0f);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion ApplyLookOrientation

        #region SyncMouseCaptureState
        /// <summary>
        /// Synchronizes <see cref="_isMouseCaptured"/> with <see cref="Input.MouseMode"/> and <see cref="IPauseService"/>.
        /// </summary>
        private void SyncMouseCaptureState()
        {
            bool isPaused = this.IsGameplayPaused();
            this._isMouseCaptured = !isPaused && (Input.MouseMode == Input.MouseModeEnum.Captured);

            if (!this._isMouseCaptured)
            {
                this._sprintPressedBuffer = false;
                this._isSprintLatched = false;
            }
            else
            {
                //Do nothing
            }
        }
        #endregion SyncMouseCaptureState

        #region ToggleMouseCapture
        /// <summary>
        /// Toggles mouse capture between captured first-person look and visible cursor mode in standalone scenes.
        /// </summary>
        private void ToggleMouseCapture()
        {
            this._isMouseCaptured = !this._isMouseCaptured;
            if (!this._isMouseCaptured)
            {
                this._sprintPressedBuffer = false;
                this._isSprintLatched = false;
            }
            else
            {
                //Do nothing
            }

            Input.MouseMode = this._isMouseCaptured
                ? Input.MouseModeEnum.Captured
                : Input.MouseModeEnum.Visible;
        }
        #endregion ToggleMouseCapture

        #region HasStandingOverheadObstruction
        /// <summary>
        /// Evaluates whether solid overhead geometry blocks full standing headroom (<c>StandingCapsuleHeight + 0.02 m</c>)
        /// using the <c>0.28 m</c> radius <c>CeilingCheck</c> <see cref="ShapeCast3D"/> (or upward <see cref="PhysicsBody3D.TestMove"/> fallback).
        /// </summary>
        /// <param name="profile">The active character rig spatial profile.</param>
        /// <returns><c>true</c> if standing headroom is obstructed; otherwise, <c>false</c>.</returns>
        private bool HasStandingOverheadObstruction(CharacterRigProfile profile)
        {
            bool result = false;

            if (this.IsInsideTree())
            {
                float requiredTopY = profile.StandingCapsuleHeightMeters + FirstPersonKinematics.OverheadClearanceMarginMeters;

                if (this._ceilingShapeCast != null && GodotObject.IsInstanceValid(this._ceilingShapeCast))
                {
                    float startY = this._ceilingShapeCast.Position.Y;
                    float castRadius = FirstPersonKinematics.OverheadClearanceCheckRadius;
                    if (this._ceilingShapeCast.Shape is SphereShape3D sphereShape)
                    {
                        castRadius = sphereShape.Radius;
                    }
                    else
                    {
                        //Do nothing
                    }

                    float sweepY = MathF.Max(0.05f, requiredTopY - castRadius - startY);
                    this._ceilingShapeCast.TargetPosition = new Vector3(0.0f, sweepY, 0.0f);
                    this._ceilingShapeCast.ForceShapecastUpdate();

                    if (this._ceilingShapeCast.IsColliding())
                    {
                        float safeFraction = this._ceilingShapeCast.GetClosestCollisionSafeFraction();
                        if (safeFraction <= 0.001f)
                        {
                            result = true;
                        }
                        else
                        {
                            int collisionCount = this._ceilingShapeCast.GetCollisionCount();
                            int index = 0;
                            while (index < collisionCount && !result)
                            {
                                Vector3 normal = this._ceilingShapeCast.GetCollisionNormal(index);
                                if (normal.Y < -0.1f)
                                {
                                    result = true;
                                }
                                else
                                {
                                    //Do nothing
                                }

                                index++;
                            }
                        }
                    }
                    else
                    {
                        //Do nothing
                    }
                }
                else
                {
                    float currentHeight = this._capsuleShape != null
                        ? this._capsuleShape.Height
                        : profile.StandingCapsuleHeightMeters;
                    float sweepDistance = MathF.Max(FirstPersonKinematics.OverheadClearanceMarginMeters, requiredTopY - currentHeight);
                    KinematicCollision3D collision = new KinematicCollision3D();
                    bool hit = this.TestMove(this.GlobalTransform, new Vector3(0.0f, sweepDistance, 0.0f), collision);

                    if (hit && collision.GetNormal().Y < -0.1f)
                    {
                        result = true;
                    }
                    else
                    {
                        //Do nothing
                    }
                }
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion HasStandingOverheadObstruction

        #region ApplyKinematicsGeometryAndFov
        /// <summary>
        /// Applies bottom-anchored capsule height, center Y offset, eye-level camera pivot height/forward clearance,
        /// and clamped first-person <see cref="Camera3D.Fov"/> from <paramref name="stance"/> and <paramref name="sprintState"/>.
        /// </summary>
        /// <param name="stance">The target interpolated stance state.</param>
        /// <param name="sprintState">The target interpolated sprint state.</param>
        private void ApplyKinematicsGeometryAndFov(StanceState stance, SprintState sprintState)
        {
            if (this._cameraPivot != null && GodotObject.IsInstanceValid(this._cameraPivot))
            {
                Vector3 pivotPos = this._cameraPivot.Position;
                this._cameraPivot.Position = new Vector3(pivotPos.X, sprintState.EyeHeight, sprintState.CameraForwardOffset);
            }
            else
            {
                //Do nothing
            }

            if (this._camera != null && GodotObject.IsInstanceValid(this._camera))
            {
                this._camera.Fov = sprintState.CameraFovDegrees;
            }
            else
            {
                //Do nothing
            }

            if (this._collisionShape == null)
            {
                this._collisionShape = this.GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
            }
            else
            {
                //Do nothing
            }

            if (this._collisionShape != null && GodotObject.IsInstanceValid(this._collisionShape))
            {
                if (this._capsuleShape == null)
                {
                    this.EnsureUniqueCapsuleShape();
                }
                else
                {
                    //Do nothing
                }

                if (this._capsuleShape != null)
                {
                    this._capsuleShape.Height = stance.CapsuleHeight;
                    this._capsuleShape.Radius = this.ActiveCharacterProfile.CapsuleRadiusMeters;
                }
                else
                {
                    //Do nothing
                }

                Vector3 shapePos = this._collisionShape.Position;
                this._collisionShape.Position = new Vector3(shapePos.X, stance.CapsuleCenterY, shapePos.Z);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion ApplyKinematicsGeometryAndFov

        #region HasExpansionHeadroom
        /// <summary>
        /// Verifies via <see cref="PhysicsBody3D.TestMove"/> that sufficient vertical headroom exists above the active
        /// capsule whenever <paramref name="targetProfile"/> has a taller standing capsule height than the active profile.
        /// </summary>
        /// <param name="targetProfile">The target character rig profile.</param>
        /// <returns><c>true</c> if overhead clearance is sufficient; otherwise, <c>false</c>.</returns>
        private bool HasExpansionHeadroom(CharacterRigProfile targetProfile)
        {
            bool result = true;
            float currentStandingHeight = this.ActiveCharacterProfile.StandingCapsuleHeightMeters;

            if (targetProfile.StandingCapsuleHeightMeters > currentStandingHeight + 0.001f &&
                this.IsInsideTree())
            {
                StanceState targetStance = FirstPersonKinematics.UpdateStance(
                    this._isCrouched,
                    this._crouchBlend,
                    this._isCrouched,
                    false,
                    false,
                    true,
                    false,
                    0.0f,
                    this.WalkSpeed,
                    this.CrouchWalkSpeed,
                    this.CrouchTransitionSpeed,
                    targetProfile.StandingCapsuleHeightMeters,
                    targetProfile.CrouchCapsuleHeightMeters,
                    targetProfile.EyeHeightMeters,
                    targetProfile.CrouchEyeHeightMeters);

                float currentHeight = this._capsuleShape != null
                    ? this._capsuleShape.Height
                    : currentStandingHeight;
                float requiredSweep = MathF.Max(
                    FirstPersonKinematics.OverheadClearanceMarginMeters,
                    (targetStance.CapsuleHeight - currentHeight) + FirstPersonKinematics.OverheadClearanceMarginMeters);

                Vector3 upwardSweep = new Vector3(0.0f, requiredSweep, 0.0f);
                KinematicCollision3D collision = new KinematicCollision3D();
                bool hit = this.TestMove(this.GlobalTransform, upwardSweep, collision, 0.001f, false, 4);

                if (hit)
                {
                    int collisionCount = collision.GetCollisionCount();
                    int index = 0;
                    while (index < collisionCount && result)
                    {
                        if (collision.GetNormal(index).Y < -0.1f)
                        {
                            result = false;
                        }
                        else
                        {
                            //Do nothing
                        }

                        index++;
                    }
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

            return result;
        }
        #endregion HasExpansionHeadroom

        #region SnapCameraAndCapsuleGeometry
        /// <summary>
        /// Synchronously snaps <c>CameraPivot.Position</c>, <c>Camera3D.Fov</c>, <c>CapsuleShape3D.Height</c>,
        /// and <c>CollisionShape3D.Position.Y</c> to <paramref name="profile"/> at the current stance and sprint blends on the exact same frame.
        /// </summary>
        /// <param name="profile">The target character rig spatial profile.</param>
        private void SnapCameraAndCapsuleGeometry(CharacterRigProfile profile)
        {
            StanceState snappedStance = FirstPersonKinematics.UpdateStance(
                this._isCrouched,
                this._crouchBlend,
                this._isCrouched,
                false,
                false,
                true,
                false,
                0.0f,
                this.WalkSpeed,
                this.CrouchWalkSpeed,
                this.CrouchTransitionSpeed,
                profile.StandingCapsuleHeightMeters,
                profile.CrouchCapsuleHeightMeters,
                profile.EyeHeightMeters,
                profile.CrouchEyeHeightMeters,
                FirstPersonKinematics.StandingCameraForwardOffset,
                FirstPersonKinematics.CrouchCameraForwardOffset);

            SprintState snappedSprint = FirstPersonKinematics.UpdateSprint(
                this._isSprinting,
                this._isSprintLatched,
                this._sprintBlend,
                this._isSprinting,
                false,
                this.ToggleSprint,
                true,
                true,
                true,
                snappedStance.IsCrouched,
                snappedStance.CrouchBlend,
                snappedStance.IsCrouched,
                false,
                this.ToggleCrouch,
                false,
                0.0f,
                this._isSprinting ? 1.0f : 0.0f,
                0.0f,
                true,
                -1.0f,
                this.WalkSpeed,
                this.SprintSpeed,
                this.CrouchWalkSpeed,
                this.SprintTransitionSpeed,
                profile.EyeHeightMeters,
                profile.CrouchEyeHeightMeters,
                FirstPersonKinematics.DefaultSprintEyeHeightDrop,
                FirstPersonKinematics.StandingCameraForwardOffset,
                FirstPersonKinematics.SprintCameraForwardOffset,
                FirstPersonKinematics.CrouchCameraForwardOffset,
                this.BaseFovDegrees,
                this.SprintFovOffsetDegrees,
                FirstPersonKinematics.DefaultSprintMinForwardInput);

            this.ApplyKinematicsGeometryAndFov(snappedStance, snappedSprint);
        }
        #endregion SnapCameraAndCapsuleGeometry

        #region FindActiveModelNode
        /// <summary>
        /// Locates the direct child node representing the currently instanced <c>Mdl*</c> character rig.
        /// </summary>
        /// <returns>The direct <c>Mdl*</c> child node, or <c>null</c> if none is attached.</returns>
        private Node? FindActiveModelNode()
        {
            Node? result = null;
            int childCount = this.GetChildCount();
            int childIndex = 0;

            while (childIndex < childCount && result == null)
            {
                Node child = this.GetChild(childIndex);
                if (child.Name.ToString().StartsWith("Mdl", StringComparison.Ordinal))
                {
                    result = child;
                }
                else
                {
                    //Do nothing
                }

                childIndex++;
            }

            return result;
        }
        #endregion FindActiveModelNode

        #region ResolveCharacterScene
        /// <summary>
        /// Resolves and caches the <see cref="PackedScene"/> for <paramref name="profile"/>, checking
        /// <see cref="FemaleModelScene"/> / <see cref="MaleModelScene"/> overrides first and then loading
        /// <see cref="CharacterRigProfile.ModelResourcePath"/> lazily into <see cref="_modelSceneCache"/>.
        /// </summary>
        /// <param name="profile">The target character rig profile.</param>
        /// <returns>The resolved <see cref="PackedScene"/>, or <c>null</c> if unavailable.</returns>
        private PackedScene? ResolveCharacterScene(CharacterRigProfile profile)
        {
            PackedScene? result = null;
            string cacheKey = !string.IsNullOrWhiteSpace(profile.ModelResourcePath)
                ? profile.ModelResourcePath.Trim()
                : profile.ProfileId;

            if (!string.IsNullOrWhiteSpace(cacheKey) &&
                this._modelSceneCache.TryGetValue(cacheKey, out PackedScene? cachedScene))
            {
                result = cachedScene;
            }
            else
            {
                if (string.Equals(profile.ProfileId, CharacterCatalog.FemaleProfile.ProfileId, StringComparison.OrdinalIgnoreCase) &&
                    this.FemaleModelScene != null)
                {
                    result = this.FemaleModelScene;
                }
                else if (string.Equals(profile.ProfileId, CharacterCatalog.MaleProfile.ProfileId, StringComparison.OrdinalIgnoreCase) &&
                         this.MaleModelScene != null)
                {
                    result = this.MaleModelScene;
                }
                else if (!string.IsNullOrWhiteSpace(profile.ModelResourcePath) &&
                         ResourceLoader.Exists(profile.ModelResourcePath))
                {
                    result = ResourceLoader.Load<PackedScene>(profile.ModelResourcePath);
                }
                else
                {
                    //Do nothing
                }

                if (result != null && !string.IsNullOrWhiteSpace(cacheKey))
                {
                    this._modelSceneCache[cacheKey] = result;
                }
                else
                {
                    //Do nothing
                }
            }

            return result;
        }
        #endregion ResolveCharacterScene

        #region ConfigureMeshShadows
        /// <summary>
        /// Recursively configures character meshes strictly within the active model subtree so head geometry
        /// casts shadows only while body geometry remains visible.
        /// </summary>
        /// <param name="rootNode">The active model subtree root node to traverse.</param>
        private void ConfigureMeshShadows(Node rootNode)
        {
            if (rootNode is MeshInstance3D meshInstance)
            {
                string nodeName = meshInstance.Name.ToString();
                if (nodeName.Contains("head", StringComparison.OrdinalIgnoreCase))
                {
                    meshInstance.CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
                    this._isHeadShadowsOnly = true;
                }
                else
                {
                    meshInstance.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
                }
            }
            else
            {
                //Do nothing
            }

            int childCount = rootNode.GetChildCount();
            int childIndex = 0;
            while (childIndex < childCount)
            {
                Node child = rootNode.GetChild(childIndex);
                this.ConfigureMeshShadows(child);
                childIndex++;
            }
        }
        #endregion ConfigureMeshShadows

        #region ConfigureAndRestoreAnimations
        /// <summary>
        /// Enables linear looping on locomotion animations and either transfers normalized playback phase
        /// across a runtime rig swap or starts default <c>Idle</c> playback.
        /// </summary>
        /// <param name="didSwapModel">Whether a new character rig instance replaced the previous model.</param>
        /// <param name="previousClip">Animation clip active on the previous rig prior to swap.</param>
        /// <param name="previousPosition">Playback timestamp in seconds on the previous rig.</param>
        /// <param name="previousLength">Duration in seconds of the previous animation clip.</param>
        /// <param name="wasPlaying">Whether the previous animation player was actively playing.</param>
        private void ConfigureAndRestoreAnimations(
            bool didSwapModel,
            string previousClip,
            float previousPosition,
            float previousLength,
            bool wasPlaying)
        {
            this._lastRequestedAnimation = string.Empty;
            this._lastAppliedSpeedScale = FirstPersonKinematics.DefaultAnimationSpeedScale;

            if (this._animationPlayer != null && GodotObject.IsInstanceValid(this._animationPlayer))
            {
                this.SetAnimationLoopMode(this._animationPlayer, EntPlayerController.IdleClipStringName);
                this.SetAnimationLoopMode(this._animationPlayer, EntPlayerController.WalkClipStringName);
                this.SetAnimationLoopMode(this._animationPlayer, EntPlayerController.WalkBackClipStringName);
                this.SetAnimationLoopMode(this._animationPlayer, EntPlayerController.StrafeLeftClipStringName);
                this.SetAnimationLoopMode(this._animationPlayer, EntPlayerController.StrafeRightClipStringName);
                this.SetAnimationLoopMode(this._animationPlayer, EntPlayerController.RunClipStringName);
                this.SetAnimationLoopMode(this._animationPlayer, EntPlayerController.CrouchIdleClipStringName);
                this.SetAnimationLoopMode(this._animationPlayer, EntPlayerController.CrouchWalkClipStringName);
                this.SetAnimationLoopMode(this._animationPlayer, EntPlayerController.JumpClipStringName);

                string targetClip = FirstPersonKinematics.IdleAnimationName;
                StringName targetClipStringName = EntPlayerController.IdleClipStringName;
                bool restorePhase = false;

                if (!string.IsNullOrEmpty(previousClip))
                {
                    StringName previousClipStringName = EntPlayerController.ResolveCachedAnimationStringName(previousClip);
                    if (this._animationPlayer.HasAnimation(previousClipStringName))
                    {
                        targetClip = previousClip;
                        targetClipStringName = previousClipStringName;
                        restorePhase = didSwapModel;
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

                if (this._animationPlayer.HasAnimation(targetClipStringName))
                {
                    float speedScale = FirstPersonKinematics.ComputeAnimationSpeedScale(
                        targetClip,
                        this.Velocity.X,
                        this.Velocity.Z,
                        this.SprintSpeed);
                    this._animationPlayer.SpeedScale = speedScale;
                    this._lastAppliedSpeedScale = speedScale;

                    if (restorePhase)
                    {
                        Animation? targetAnimation = this._animationPlayer.GetAnimation(targetClipStringName);
                        float nextLength = targetAnimation != null ? (float)targetAnimation.Length : 0.0f;
                        float transferredTime = FirstPersonKinematics.ComputeTransferredAnimationTime(
                            previousPosition,
                            previousLength,
                            nextLength);

                        this._animationPlayer.Play(targetClipStringName);
                        this._animationPlayer.Seek(transferredTime, true);
                        this._animationPlayer.Advance(0.0);
                        this._lastRequestedAnimation = targetClip;

                        if (!wasPlaying)
                        {
                            this._animationPlayer.Pause();
                        }
                        else
                        {
                            //Do nothing
                        }
                    }
                    else if (!string.Equals(this._animationPlayer.CurrentAnimation, targetClip, StringComparison.Ordinal) ||
                             !this._animationPlayer.IsPlaying())
                    {
                        this._animationPlayer.Play(targetClipStringName);
                        this._animationPlayer.Advance(0.0);
                        this._lastRequestedAnimation = targetClip;
                    }
                    else
                    {
                        this._lastRequestedAnimation = targetClip;
                    }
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
        #endregion ConfigureAndRestoreAnimations

        #region SetAnimationLoopMode
        /// <summary>
        /// Configures <see cref="Animation.LoopModeEnum.Linear"/> on a named animation if present using a pre-allocated <see cref="StringName"/>.
        /// </summary>
        /// <param name="animationPlayer">The target <see cref="AnimationPlayer"/>.</param>
        /// <param name="animationName">The pre-allocated <see cref="StringName"/> of the animation to update.</param>
        private void SetAnimationLoopMode(AnimationPlayer animationPlayer, StringName animationName)
        {
            if (animationPlayer.HasAnimation(animationName))
            {
                Animation? animation = animationPlayer.GetAnimation(animationName);
                if (animation != null)
                {
                    animation.LoopMode = Animation.LoopModeEnum.Linear;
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
        #endregion SetAnimationLoopMode

        #region ResolveCachedAnimationStringName
        /// <summary>
        /// Resolves a canonical locomotion clip identifier to its pre-allocated static <see cref="StringName"/>
        /// so <c>_PhysicsProcess</c> allocates zero transient interop wrappers.
        /// </summary>
        /// <param name="animationName">The canonical animation clip name.</param>
        /// <returns>The cached <see cref="StringName"/> matching <paramref name="animationName"/>.</returns>
        private static StringName ResolveCachedAnimationStringName(string animationName)
        {
            StringName result = EntPlayerController.IdleClipStringName;

            if (string.Equals(animationName, FirstPersonKinematics.IdleAnimationName, StringComparison.Ordinal))
            {
                result = EntPlayerController.IdleClipStringName;
            }
            else if (string.Equals(animationName, FirstPersonKinematics.WalkAnimationName, StringComparison.Ordinal))
            {
                result = EntPlayerController.WalkClipStringName;
            }
            else if (string.Equals(animationName, FirstPersonKinematics.WalkBackAnimationName, StringComparison.Ordinal))
            {
                result = EntPlayerController.WalkBackClipStringName;
            }
            else if (string.Equals(animationName, FirstPersonKinematics.StrafeLeftAnimationName, StringComparison.Ordinal))
            {
                result = EntPlayerController.StrafeLeftClipStringName;
            }
            else if (string.Equals(animationName, FirstPersonKinematics.StrafeRightAnimationName, StringComparison.Ordinal))
            {
                result = EntPlayerController.StrafeRightClipStringName;
            }
            else if (string.Equals(animationName, FirstPersonKinematics.RunAnimationName, StringComparison.Ordinal))
            {
                result = EntPlayerController.RunClipStringName;
            }
            else if (string.Equals(animationName, FirstPersonKinematics.CrouchIdleAnimationName, StringComparison.Ordinal))
            {
                result = EntPlayerController.CrouchIdleClipStringName;
            }
            else if (string.Equals(animationName, FirstPersonKinematics.CrouchWalkAnimationName, StringComparison.Ordinal))
            {
                result = EntPlayerController.CrouchWalkClipStringName;
            }
            else if (string.Equals(animationName, FirstPersonKinematics.JumpAnimationName, StringComparison.Ordinal))
            {
                result = EntPlayerController.JumpClipStringName;
            }
            else
            {
                result = new StringName(animationName);
            }

            return result;
        }
        #endregion ResolveCachedAnimationStringName

        #region UpdateLocomotionAnimation
        /// <summary>
        /// Blends smoothly between <c>Jump</c>, <c>CrouchIdle</c>, <c>CrouchWalk</c>, <c>Run</c>, <c>Idle</c>, <c>Walk</c>,
        /// <c>WalkBack</c>, <c>StrafeLeft</c>, and <c>StrafeRight</c> using cached <see cref="StringName"/> constants
        /// and scales <see cref="AnimationPlayer.SpeedScale"/> during <c>Run</c> with zero per-tick interop allocations.
        /// </summary>
        /// <param name="isOnFloor">Whether the character body is currently grounded.</param>
        /// <param name="isCrouched">Whether the character is currently crouched.</param>
        /// <param name="isSprinting">Whether pure-forward sprinting is currently active.</param>
        /// <param name="rightInput">Strafe axis input (<c>-1</c> left, <c>+1</c> right).</param>
        /// <param name="forwardInput">Forward axis input (<c>+1</c> forward, <c>-1</c> backward).</param>
        /// <param name="velocityX">World-space X velocity in meters per second.</param>
        /// <param name="velocityZ">World-space Z velocity in meters per second.</param>
        private void UpdateLocomotionAnimation(
            bool isOnFloor,
            bool isCrouched,
            bool isSprinting,
            float rightInput,
            float forwardInput,
            float velocityX,
            float velocityZ)
        {
            if (this._animationPlayer != null && GodotObject.IsInstanceValid(this._animationPlayer))
            {
                string targetAnimation = FirstPersonKinematics.ResolveStanceLocomotionAnimation(
                    isOnFloor,
                    isCrouched,
                    rightInput,
                    forwardInput,
                    velocityX,
                    velocityZ,
                    isSprinting);

                if (!string.Equals(this._lastRequestedAnimation, targetAnimation, StringComparison.Ordinal))
                {
                    StringName targetClipName = EntPlayerController.ResolveCachedAnimationStringName(targetAnimation);

                    if (!this._animationPlayer.HasAnimation(targetClipName))
                    {
                        if (!isOnFloor || isCrouched)
                        {
                            bool moving = FirstPersonKinematics.IsMoving(velocityX, velocityZ);
                            targetAnimation = moving
                                ? FirstPersonKinematics.WalkAnimationName
                                : FirstPersonKinematics.IdleAnimationName;
                            targetClipName = moving
                                ? EntPlayerController.WalkClipStringName
                                : EntPlayerController.IdleClipStringName;
                        }
                        else if (!string.Equals(targetAnimation, FirstPersonKinematics.IdleAnimationName, StringComparison.Ordinal))
                        {
                            targetAnimation = FirstPersonKinematics.WalkAnimationName;
                            targetClipName = EntPlayerController.WalkClipStringName;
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

                    if (this._animationPlayer.HasAnimation(targetClipName))
                    {
                        this._animationPlayer.Play(targetClipName, 0.15);
                        this._lastRequestedAnimation = targetAnimation;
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

                string activeClip = string.IsNullOrEmpty(this._lastRequestedAnimation)
                    ? targetAnimation
                    : this._lastRequestedAnimation;
                float targetSpeedScale = FirstPersonKinematics.ComputeAnimationSpeedScale(
                    activeClip,
                    velocityX,
                    velocityZ,
                    this.SprintSpeed);

                if (MathF.Abs(this._lastAppliedSpeedScale - targetSpeedScale) > 1e-4f)
                {
                    this._animationPlayer.SpeedScale = targetSpeedScale;
                    this._lastAppliedSpeedScale = targetSpeedScale;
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
        #endregion UpdateLocomotionAnimation

        #region FindFirstChildOfType
        /// <summary>
        /// Recursively searches for the first child node of type <typeparamref name="T"/>.
        /// </summary>
        /// <typeparam name="T">The node type to locate.</typeparam>
        /// <param name="rootNode">The subtree root node to search.</param>
        /// <returns>The first matching node instance, or <c>null</c> if none is found.</returns>
        private T? FindFirstChildOfType<T>(Node rootNode) where T : Node
        {
            T? result = null;
            int childCount = rootNode.GetChildCount();
            int childIndex = 0;

            while (childIndex < childCount && result == null)
            {
                Node child = rootNode.GetChild(childIndex);
                if (child is T typedChild)
                {
                    result = typedChild;
                }
                else
                {
                    result = this.FindFirstChildOfType<T>(child);
                }

                childIndex++;
            }

            return result;
        }
        #endregion FindFirstChildOfType

        #endregion Methods
    }
}
