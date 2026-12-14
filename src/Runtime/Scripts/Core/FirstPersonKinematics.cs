#nullable enable
using System;

namespace Scripts.Core
{
    /// <summary>
    /// Encapsulates interpolated crouch stance state, bottom-anchored capsule collider dimensions,
    /// first-person camera eye framing, and active horizontal movement speed.
    /// </summary>
    public readonly struct StanceState
    {
        #region Properties

        /// <summary>
        /// Gets a value indicating whether the character is logically in the crouched stance.
        /// </summary>
        public bool IsCrouched { get; }

        /// <summary>
        /// Gets the normalized stance interpolation factor in <c>[0.0f, 1.0f]</c> (<c>0.0f</c> standing, <c>1.0f</c> crouched).
        /// </summary>
        public float CrouchBlend { get; }

        /// <summary>
        /// Gets the active bottom-anchored <c>CapsuleShape3D.Height</c> in meters.
        /// </summary>
        public float CapsuleHeight { get; }

        /// <summary>
        /// Gets the active <c>CollisionShape3D.Position.Y</c> vertical center offset in meters (<c>CapsuleHeight * 0.5f</c>).
        /// </summary>
        public float CapsuleCenterY { get; }

        /// <summary>
        /// Gets the active first-person <c>CameraPivot.Position.Y</c> eye height in meters.
        /// </summary>
        public float EyeHeight { get; }

        /// <summary>
        /// Gets the active first-person <c>CameraPivot.Position.Z</c> forward torso clearance offset in meters.
        /// </summary>
        public float CameraForwardOffset { get; }

        /// <summary>
        /// Gets the active horizontal movement speed in meters per second.
        /// </summary>
        public float ActiveMoveSpeed { get; }

        #endregion Properties

        #region Construction

        #region StanceState
        /// <summary>
        /// Initializes a new instance of the <see cref="StanceState"/> struct.
        /// </summary>
        /// <param name="isCrouched">Logical crouch state after evaluating input and overhead clearance.</param>
        /// <param name="crouchBlend">Normalized crouch interpolation factor in <c>[0.0f, 1.0f]</c>.</param>
        /// <param name="capsuleHeight">Bottom-anchored capsule collider height in meters.</param>
        /// <param name="capsuleCenterY">Capsule collider vertical center offset in meters.</param>
        /// <param name="eyeHeight">First-person camera pivot eye height in meters.</param>
        /// <param name="cameraForwardOffset">First-person camera pivot forward <c>-Z</c> offset in meters.</param>
        /// <param name="activeMoveSpeed">Interpolated horizontal movement speed in meters per second.</param>
        public StanceState(
            bool isCrouched,
            float crouchBlend,
            float capsuleHeight,
            float capsuleCenterY,
            float eyeHeight,
            float cameraForwardOffset,
            float activeMoveSpeed)
        {
            this.IsCrouched = isCrouched;
            this.CrouchBlend = crouchBlend;
            this.CapsuleHeight = capsuleHeight;
            this.CapsuleCenterY = capsuleCenterY;
            this.EyeHeight = eyeHeight;
            this.CameraForwardOffset = cameraForwardOffset;
            this.ActiveMoveSpeed = activeMoveSpeed;
        }
        #endregion StanceState

        #endregion Construction
    }

    /// <summary>
    /// Encapsulates pure-forward sprinting state, hold/toggle latch status, toggle-crouch auto-stand signaling,
    /// interpolated movement speed, eye-level forward-lean framing, first-person FOV degrees, and animation speed scale.
    /// </summary>
    public readonly struct SprintState
    {
        #region Properties

        /// <summary>
        /// Gets a value indicating whether pure-forward sprinting is actively engaged.
        /// </summary>
        public bool IsSprinting { get; }

        /// <summary>
        /// Gets a value indicating whether toggle-sprint mode is currently latched on.
        /// </summary>
        public bool IsSprintLatched { get; }

        /// <summary>
        /// Gets a value indicating whether initiating forward sprint in toggle-crouch mode with clear headroom
        /// requests automatic uncrouching.
        /// </summary>
        public bool ShouldCancelToggleCrouch { get; }

        /// <summary>
        /// Gets the normalized sprint interpolation factor in <c>[0.0f, 1.0f]</c> (<c>0.0f</c> walk, <c>1.0f</c> full sprint).
        /// </summary>
        public float SprintBlend { get; }

        /// <summary>
        /// Gets the active horizontal movement speed in meters per second after composing crouch and sprint blends.
        /// </summary>
        public float ActiveMoveSpeed { get; }

        /// <summary>
        /// Gets the active first-person <c>CameraPivot.Position.Y</c> eye height in meters including athletic sprint dip.
        /// </summary>
        public float EyeHeight { get; }

        /// <summary>
        /// Gets the active first-person <c>CameraPivot.Position.Z</c> forward torso clearance offset in meters.
        /// </summary>
        public float CameraForwardOffset { get; }

        /// <summary>
        /// Gets the active clamped first-person <c>Camera3D.Fov</c> in degrees.
        /// </summary>
        public float CameraFovDegrees { get; }

        /// <summary>
        /// Gets the <c>AnimationPlayer.SpeedScale</c> multiplier (<c>[0.85f, 1.15f]</c> during <c>"Run"</c>, <c>1.0f</c> otherwise).
        /// </summary>
        public float AnimationSpeedScale { get; }

        #endregion Properties

        #region Construction

        #region SprintState
        /// <summary>
        /// Initializes a new instance of the <see cref="SprintState"/> struct.
        /// </summary>
        /// <param name="isSprinting">Whether pure-forward sprinting is actively engaged.</param>
        /// <param name="isSprintLatched">Whether toggle-sprint mode remains latched.</param>
        /// <param name="shouldCancelToggleCrouch">Whether toggle-crouch should automatically stand up.</param>
        /// <param name="sprintBlend">Normalized sprint blend factor in <c>[0.0f, 1.0f]</c>.</param>
        /// <param name="activeMoveSpeed">Resolved horizontal movement speed in meters per second.</param>
        /// <param name="eyeHeight">Resolved first-person camera pivot eye height in meters.</param>
        /// <param name="cameraForwardOffset">Resolved first-person camera pivot forward <c>-Z</c> offset in meters.</param>
        /// <param name="cameraFovDegrees">Resolved clamped first-person camera FOV in degrees.</param>
        /// <param name="animationSpeedScale">Resolved animation playback speed scale multiplier.</param>
        public SprintState(
            bool isSprinting,
            bool isSprintLatched,
            bool shouldCancelToggleCrouch,
            float sprintBlend,
            float activeMoveSpeed,
            float eyeHeight,
            float cameraForwardOffset,
            float cameraFovDegrees,
            float animationSpeedScale)
        {
            this.IsSprinting = isSprinting;
            this.IsSprintLatched = isSprintLatched;
            this.ShouldCancelToggleCrouch = shouldCancelToggleCrouch;
            this.SprintBlend = sprintBlend;
            this.ActiveMoveSpeed = activeMoveSpeed;
            this.EyeHeight = eyeHeight;
            this.CameraForwardOffset = cameraForwardOffset;
            this.CameraFovDegrees = cameraFovDegrees;
            this.AnimationSpeedScale = animationSpeedScale;
        }
        #endregion SprintState

        #endregion Construction
    }

    /// <summary>
    /// Pure C# deterministic first-person kinematics helpers for mouse look clamping,
    /// <c>-Z</c>-forward horizontal movement velocity computation, and directional animation selection.
    /// </summary>
    public static class FirstPersonKinematics
    {
        #region Properties

        /// <summary>
        /// Canonical animation clip name for stationary breathing idle.
        /// </summary>
        public const string IdleAnimationName = "Idle";

        /// <summary>
        /// Canonical animation clip name for forward walking locomotion.
        /// </summary>
        public const string WalkAnimationName = "Walk";

        /// <summary>
        /// Canonical animation clip name for backward walking locomotion.
        /// </summary>
        public const string WalkBackAnimationName = "WalkBack";

        /// <summary>
        /// Canonical animation clip name for leftward lateral strafe locomotion.
        /// </summary>
        public const string StrafeLeftAnimationName = "StrafeLeft";

        /// <summary>
        /// Canonical animation clip name for rightward lateral strafe locomotion.
        /// </summary>
        public const string StrafeRightAnimationName = "StrafeRight";

        /// <summary>
        /// Canonical animation clip name for brisk running locomotion.
        /// </summary>
        public const string RunAnimationName = "Run";

        /// <summary>
        /// Canonical animation clip name for jump takeoff and landing.
        /// </summary>
        public const string JumpAnimationName = "Jump";

        /// <summary>
        /// Canonical animation clip name for stationary crouched breathing idle.
        /// </summary>
        public const string CrouchIdleAnimationName = "CrouchIdle";

        /// <summary>
        /// Canonical animation clip name for crouched walking locomotion.
        /// </summary>
        public const string CrouchWalkAnimationName = "CrouchWalk";

        /// <summary>
        /// Canonical display and persistence identifier for the female character variant.
        /// </summary>
        public const string FemaleDisplayName = "Female";

        /// <summary>
        /// Canonical display and persistence identifier for the male character variant.
        /// </summary>
        public const string MaleDisplayName = "Male";

        /// <summary>
        /// Canonical Godot resource path for the female character rig.
        /// </summary>
        public const string FemaleModelResourcePath = "res://assets/models/MdlFemaleBase.glb";

        /// <summary>
        /// Canonical Godot resource path for the male character rig.
        /// </summary>
        public const string MaleModelResourcePath = "res://assets/models/MdlMaleBase.glb";

        /// <summary>
        /// Canonical child node name for the instanced female character rig.
        /// </summary>
        public const string FemaleModelNodeName = "MdlFemaleBase";

        /// <summary>
        /// Canonical child node name for the instanced male character rig.
        /// </summary>
        public const string MaleModelNodeName = "MdlMaleBase";

        /// <summary>
        /// Standing crown height for the female base rig in meters.
        /// </summary>
        public const float DefaultFemaleCrownHeight = 1.70f;

        /// <summary>
        /// Standing crown height for the male base rig in meters.
        /// </summary>
        public const float DefaultMaleCrownHeight = 1.85f;

        /// <summary>
        /// Default anatomical first-person camera eye height for the female base rig (<c>1.70 m</c>) in meters.
        /// </summary>
        public const float DefaultFemaleEyeHeight = 1.57f;

        /// <summary>
        /// Default anatomical first-person camera eye height for the male base rig (<c>1.85 m</c>) in meters.
        /// </summary>
        public const float DefaultMaleEyeHeight = 1.72f;

        /// <summary>
        /// Standing capsule collider height for the female base rig in meters.
        /// </summary>
        public const float DefaultFemaleCapsuleHeight = 1.70f;

        /// <summary>
        /// Standing capsule collider height for the male base rig in meters.
        /// </summary>
        public const float DefaultMaleCapsuleHeight = 1.85f;

        /// <summary>
        /// Standing capsule collider vertical center offset for the female base rig in meters.
        /// </summary>
        public const float DefaultFemaleCapsuleCenterY = 0.85f;

        /// <summary>
        /// Standing capsule collider vertical center offset for the male base rig in meters.
        /// </summary>
        public const float DefaultMaleCapsuleCenterY = 0.925f;

        /// <summary>
        /// Minimum total vertical clearance in meters required to expand into the male rig (<c>1.85 m + 0.02 m</c>).
        /// </summary>
        public const float RequiredMaleHeadroomMeters = 1.87f;

        /// <summary>
        /// Upward capsule sweep distance in meters tested when expanding from the <c>1.70 m</c> female rig to the <c>1.85 m</c> male rig.
        /// </summary>
        public const float MaleExpansionHeadroomSweepMeters = 0.17f;

        /// <summary>
        /// Default player walking speed in meters per second.
        /// </summary>
        public const float DefaultWalkSpeed = 4.0f;

        /// <summary>
        /// Default pure-forward sprinting speed in meters per second (<c>1.625x</c> walk speed).
        /// </summary>
        public const float DefaultSprintSpeed = 6.5f;

        /// <summary>
        /// Default sprint speed and FOV blend interpolation speed in inverse seconds (<c>1/s</c>).
        /// </summary>
        public const float DefaultSprintTransitionSpeed = 10.0f;

        /// <summary>
        /// Minimum normalized forward movement component required to engage or sustain sprinting
        /// (admits pure forward <c>1.00f</c>; rejects diagonal <c>0.7071f</c>, lateral <c>0.00f</c>, and backward <c>&lt; 0.00f</c>).
        /// </summary>
        public const float DefaultSprintMinForwardInput = 0.95f;

        /// <summary>
        /// Subtle athletic vertical camera pivot drop in meters during full sprinting to match <c>"Run"</c> thoracic lean.
        /// </summary>
        public const float DefaultSprintEyeHeightDrop = 0.015f;

        /// <summary>
        /// Default baseline first-person <c>Camera3D.Fov</c> in degrees at rest and walking speed.
        /// </summary>
        public const float DefaultBaseFovDegrees = 80.0f;

        /// <summary>
        /// Default additive first-person <c>Camera3D.Fov</c> widening in degrees at full sprint (<c>80.0 -&gt; 84.0</c>).
        /// </summary>
        public const float DefaultSprintFovOffsetDegrees = 4.0f;

        /// <summary>
        /// Minimum permitted first-person <c>Camera3D.Fov</c> in degrees after sanitization.
        /// </summary>
        public const float MinAllowedFovDegrees = 60.0f;

        /// <summary>
        /// Maximum permitted first-person <c>Camera3D.Fov</c> in degrees after sanitization.
        /// </summary>
        public const float MaxAllowedFovDegrees = 110.0f;

        /// <summary>
        /// Neutral <c>AnimationPlayer.SpeedScale</c> multiplier used for all non-sprinting locomotion clips.
        /// </summary>
        public const float DefaultAnimationSpeedScale = 1.0f;

        /// <summary>
        /// Minimum <c>AnimationPlayer.SpeedScale</c> multiplier applied while the <c>"Run"</c> clip is active.
        /// </summary>
        public const float MinRunAnimationSpeedScale = 0.85f;

        /// <summary>
        /// Maximum <c>AnimationPlayer.SpeedScale</c> multiplier applied while the <c>"Run"</c> clip is active.
        /// </summary>
        public const float MaxRunAnimationSpeedScale = 1.15f;

        /// <summary>
        /// Default crouched walking speed in meters per second.
        /// </summary>
        public const float DefaultCrouchWalkSpeed = 2.0f;

        /// <summary>
        /// Default stance interpolation speed in inverse seconds (<c>1/s</c>).
        /// </summary>
        public const float DefaultCrouchTransitionSpeed = 10.0f;

        /// <summary>
        /// Default grounded vertical jump launch velocity in meters per second.
        /// </summary>
        public const float DefaultJumpVelocity = 4.2f;

        /// <summary>
        /// Default downward gravitational acceleration in meters per second squared.
        /// </summary>
        public const float DefaultGravity = 9.8f;

        /// <summary>
        /// Maximum downward terminal fall speed magnitude in meters per second.
        /// </summary>
        public const float DefaultMaxFallSpeed = 25.0f;

        /// <summary>
        /// Default standing bottom-anchored capsule collider height in meters.
        /// </summary>
        public const float StandingCapsuleHeight = 1.70f;

        /// <summary>
        /// Default crouched bottom-anchored capsule collider height in meters.
        /// </summary>
        public const float CrouchCapsuleHeight = 1.15f;

        /// <summary>
        /// Default standing capsule collider vertical center offset in meters.
        /// </summary>
        public const float StandingCapsuleCenterY = 0.85f;

        /// <summary>
        /// Default crouched capsule collider vertical center offset in meters.
        /// </summary>
        public const float CrouchCapsuleCenterY = 0.575f;

        /// <summary>
        /// Default standing first-person eye-level camera pivot height in meters.
        /// </summary>
        public const float StandingEyeHeight = 1.57f;

        /// <summary>
        /// Default crouched first-person eye-level camera pivot height in meters.
        /// </summary>
        public const float CrouchEyeHeight = 1.02f;

        /// <summary>
        /// Calibrated crouched capsule collider height for the male rig in meters.
        /// </summary>
        public const float DefaultMaleCrouchCapsuleHeight = 1.22f;

        /// <summary>
        /// Calibrated crouched first-person camera eye height for the male rig in meters.
        /// </summary>
        public const float DefaultMaleCrouchEyeHeight = 1.14f;

        /// <summary>
        /// Default standing first-person camera forward <c>-Z</c> torso clearance offset in meters.
        /// </summary>
        public const float StandingCameraForwardOffset = -0.10f;

        /// <summary>
        /// Default sprinting first-person camera forward <c>-Z</c> torso clearance offset in meters matching <c>"Run"</c> forward lean.
        /// </summary>
        public const float SprintCameraForwardOffset = -0.12f;

        /// <summary>
        /// Default crouched first-person camera forward <c>-Z</c> torso clearance offset in meters.
        /// </summary>
        public const float CrouchCameraForwardOffset = -0.14f;

        /// <summary>
        /// Default player capsule collider horizontal radius in meters.
        /// </summary>
        public const float DefaultCapsuleRadiusMeters = 0.30f;

        /// <summary>
        /// Overhead headroom shape-cast radius in meters (<c>0.02 m</c> inset inside <c>0.30 m</c> capsule radius).
        /// </summary>
        public const float OverheadClearanceCheckRadius = 0.28f;

        /// <summary>
        /// Safety margin added above standing capsule height when checking overhead stand-up clearance in meters.
        /// </summary>
        public const float OverheadClearanceMarginMeters = 0.02f;

        /// <summary>
        /// Default mouse look sensitivity in radians per pixel.
        /// </summary>
        public const float DefaultMouseSensitivity = 0.0025f;

        /// <summary>
        /// Minimum vertical pitch angle in radians (<c>-85</c> degrees).
        /// </summary>
        public const float MinPitchRadians = -85.0f * (MathF.PI / 180.0f);

        /// <summary>
        /// Maximum vertical pitch angle in radians (<c>+85</c> degrees).
        /// </summary>
        public const float MaxPitchRadians = 85.0f * (MathF.PI / 180.0f);

        /// <summary>
        /// Threshold squared horizontal speed above which the player is considered moving.
        /// </summary>
        private const float MovingSpeedSquaredThreshold = 0.0225f;

        /// <summary>
        /// Minimum input magnitude treated as intentional directional movement.
        /// </summary>
        private const float InputDeadzone = 1e-6f;

        #endregion Properties

        #region Methods

        #region WrapAngle
        /// <summary>
        /// Wraps an angle in radians into the canonical range <c>[-PI, PI)</c>.
        /// Returns <c>0.0f</c> if <paramref name="angleRadians"/> is non-finite.
        /// </summary>
        /// <param name="angleRadians">The angle in radians to wrap.</param>
        /// <returns>The wrapped angle in radians.</returns>
        public static float WrapAngle(float angleRadians)
        {
            float result = 0.0f;

            if (float.IsFinite(angleRadians))
            {
                float twoPi = 2.0f * MathF.PI;
                float wrapped = (angleRadians + MathF.PI) % twoPi;

                if (wrapped < 0.0f)
                {
                    wrapped += twoPi;
                }
                else
                {
                    //Do nothing
                }

                result = wrapped - MathF.PI;
                if (result >= MathF.PI)
                {
                    result -= twoPi;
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
        #endregion WrapAngle

        #region UpdateLookAngles
        /// <summary>
        /// Updates yaw and pitch angles from relative pointer motion deltas, wrapping yaw
        /// and clamping pitch strictly within <c>[minPitchRadians, maxPitchRadians]</c>.
        /// Non-finite inputs safely fall back to finite defaults without propagating <c>NaN</c> or <c>Infinity</c>.
        /// </summary>
        /// <param name="currentYawRadians">Current yaw angle in radians.</param>
        /// <param name="currentPitchRadians">Current pitch angle in radians.</param>
        /// <param name="mouseDeltaX">Horizontal mouse delta in pixels (positive turns right).</param>
        /// <param name="mouseDeltaY">Vertical mouse delta in pixels (positive pitches down).</param>
        /// <param name="sensitivity">Mouse sensitivity in radians per pixel.</param>
        /// <param name="minPitchRadians">Minimum allowed pitch angle in radians.</param>
        /// <param name="maxPitchRadians">Maximum allowed pitch angle in radians.</param>
        /// <returns>The updated <see cref="LookAngles"/>.</returns>
        public static LookAngles UpdateLookAngles(
            float currentYawRadians,
            float currentPitchRadians,
            float mouseDeltaX,
            float mouseDeltaY,
            float sensitivity = FirstPersonKinematics.DefaultMouseSensitivity,
            float minPitchRadians = FirstPersonKinematics.MinPitchRadians,
            float maxPitchRadians = FirstPersonKinematics.MaxPitchRadians)
        {
            LookAngles result = default;

            float safeYaw = float.IsFinite(currentYawRadians) ? currentYawRadians : 0.0f;
            float safePitch = float.IsFinite(currentPitchRadians) ? currentPitchRadians : 0.0f;
            float safeDeltaX = float.IsFinite(mouseDeltaX) ? mouseDeltaX : 0.0f;
            float safeDeltaY = float.IsFinite(mouseDeltaY) ? mouseDeltaY : 0.0f;
            float safeSensitivity = float.IsFinite(sensitivity) ? MathF.Max(0.0f, sensitivity) : 0.0f;
            float safeMinBound = float.IsFinite(minPitchRadians) ? minPitchRadians : FirstPersonKinematics.MinPitchRadians;
            float safeMaxBound = float.IsFinite(maxPitchRadians) ? maxPitchRadians : FirstPersonKinematics.MaxPitchRadians;

            float effectiveMinPitch = MathF.Min(safeMinBound, safeMaxBound);
            float effectiveMaxPitch = MathF.Max(safeMinBound, safeMaxBound);

            float nextYaw = FirstPersonKinematics.WrapAngle(safeYaw - (safeDeltaX * safeSensitivity));
            float rawNextPitch = safePitch - (safeDeltaY * safeSensitivity);
            float nextPitch = Math.Clamp(
                rawNextPitch,
                effectiveMinPitch,
                effectiveMaxPitch);

            result = new LookAngles(nextYaw, nextPitch);
            return result;
        }

        /// <summary>
        /// Updates yaw and pitch angles from relative pointer motion deltas with optional Y-axis inversion,
        /// wrapping yaw and clamping pitch strictly within <c>[minPitchRadians, maxPitchRadians]</c>.
        /// </summary>
        /// <param name="currentYawRadians">Current yaw angle in radians.</param>
        /// <param name="currentPitchRadians">Current pitch angle in radians.</param>
        /// <param name="mouseDeltaX">Horizontal mouse delta in pixels (positive turns right).</param>
        /// <param name="mouseDeltaY">Vertical mouse delta in pixels (positive pitches down unless inverted).</param>
        /// <param name="sensitivity">Mouse sensitivity in radians per pixel.</param>
        /// <param name="invertY">Whether vertical mouse delta pitch should be inverted.</param>
        /// <param name="minPitchRadians">Minimum allowed pitch angle in radians.</param>
        /// <param name="maxPitchRadians">Maximum allowed pitch angle in radians.</param>
        /// <returns>The updated <see cref="LookAngles"/>.</returns>
        public static LookAngles UpdateLookAngles(
            float currentYawRadians,
            float currentPitchRadians,
            float mouseDeltaX,
            float mouseDeltaY,
            float sensitivity,
            bool invertY,
            float minPitchRadians = FirstPersonKinematics.MinPitchRadians,
            float maxPitchRadians = FirstPersonKinematics.MaxPitchRadians)
        {
            float effectiveDeltaY = PlayerSettingsModel.ApplyPitchInversion(mouseDeltaY, invertY);
            LookAngles result = FirstPersonKinematics.UpdateLookAngles(
                currentYawRadians,
                currentPitchRadians,
                mouseDeltaX,
                effectiveDeltaY,
                sensitivity,
                minPitchRadians,
                maxPitchRadians);
            return result;
        }
        #endregion UpdateLookAngles

        #region ComputeHorizontalVelocity
        /// <summary>
        /// Computes normalized world-space XZ horizontal velocity from right/forward input axes
        /// using Godot's <c>-Z</c> forward convention rotated by <paramref name="yawRadians"/>.
        /// Non-finite inputs safely yield zero velocity and large finite inputs normalize without overflow.
        /// </summary>
        /// <param name="yawRadians">Current character yaw in radians around <c>+Y</c>.</param>
        /// <param name="rightInput">Strafe axis input (<c>-1</c> left, <c>+1</c> right).</param>
        /// <param name="forwardInput">Forward axis input (<c>+1</c> forward along <c>-Z</c>, <c>-1</c> back).</param>
        /// <param name="walkSpeed">Target horizontal speed in meters per second.</param>
        /// <returns>The computed <see cref="HorizontalVelocity"/>.</returns>
        public static HorizontalVelocity ComputeHorizontalVelocity(
            float yawRadians,
            float rightInput,
            float forwardInput,
            float walkSpeed = FirstPersonKinematics.DefaultWalkSpeed)
        {
            HorizontalVelocity result = new HorizontalVelocity(0.0f, 0.0f);

            if (float.IsFinite(yawRadians) &&
                float.IsFinite(rightInput) &&
                float.IsFinite(forwardInput) &&
                float.IsFinite(walkSpeed))
            {
                float safeSpeed = MathF.Max(0.0f, walkSpeed);
                float maxAbs = MathF.Max(MathF.Abs(rightInput), MathF.Abs(forwardInput));

                if (safeSpeed > 0.0f && maxAbs > FirstPersonKinematics.InputDeadzone)
                {
                    float scaledRight = rightInput / maxAbs;
                    float scaledForward = forwardInput / maxAbs;
                    float scaledLengthSquared = (scaledRight * scaledRight) + (scaledForward * scaledForward);

                    if (scaledLengthSquared > 0.0f)
                    {
                        float invLength = 1.0f / MathF.Sqrt(scaledLengthSquared);
                        float normRight = scaledRight * invLength;
                        float normForward = scaledForward * invLength;

                        float sinYaw = MathF.Sin(yawRadians);
                        float cosYaw = MathF.Cos(yawRadians);

                        float forwardX = -sinYaw;
                        float forwardZ = -cosYaw;
                        float rightX = cosYaw;
                        float rightZ = -sinYaw;

                        float velX = ((forwardX * normForward) + (rightX * normRight)) * safeSpeed;
                        float velZ = ((forwardZ * normForward) + (rightZ * normRight)) * safeSpeed;

                        if (float.IsFinite(velX) && float.IsFinite(velZ))
                        {
                            result = new HorizontalVelocity(velX, velZ);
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
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion ComputeHorizontalVelocity

        #region UpdateStance
        /// <summary>
        /// Updates logical crouch state and smoothly interpolates <see cref="StanceState.CrouchBlend"/> in <c>[0.0f, 1.0f]</c>,
        /// computing bottom-anchored capsule collider height, center Y, eye height, camera forward offset, and active movement speed.
        /// Enforces <c>IsCrouched = true</c> whenever <paramref name="hasCeilingObstruction"/> prevents safe stand-up from a crouched state,
        /// and sanitizes all non-finite inputs without propagating <c>NaN</c> or <c>Infinity</c>.
        /// </summary>
        /// <param name="currentlyCrouched">Whether the character was crouched on the previous physics tick.</param>
        /// <param name="currentCrouchBlend">Current crouch blend factor in <c>[0.0f, 1.0f]</c>.</param>
        /// <param name="crouchHeld">Whether <c>game_crouch</c> is currently held down (used in hold mode).</param>
        /// <param name="crouchJustPressed">Whether <c>game_crouch</c> was newly pressed on this tick (used in toggle mode).</param>
        /// <param name="toggleCrouch">Whether crouch operates as press-to-toggle rather than hold-to-crouch.</param>
        /// <param name="isCrouchingEnabled">Whether crouching is enabled in <c>IFeatureService</c>.</param>
        /// <param name="hasCeilingObstruction">Whether low overhead geometry blocks standing clearance.</param>
        /// <param name="deltaSeconds">Elapsed physics tick duration in seconds.</param>
        /// <param name="standingWalkSpeed">Horizontal movement speed while standing in meters per second.</param>
        /// <param name="crouchWalkSpeed">Horizontal movement speed while crouched in meters per second.</param>
        /// <param name="transitionSpeed">Blend interpolation speed in inverse seconds (<c>1/s</c>).</param>
        /// <param name="standingCapsuleHeight">Standing bottom-anchored capsule height in meters.</param>
        /// <param name="crouchCapsuleHeight">Crouched bottom-anchored capsule height in meters.</param>
        /// <param name="standingEyeHeight">Standing camera pivot eye height in meters.</param>
        /// <param name="crouchEyeHeight">Crouched camera pivot eye height in meters.</param>
        /// <param name="standingCameraForwardOffset">Standing camera pivot forward <c>-Z</c> offset in meters.</param>
        /// <param name="crouchCameraForwardOffset">Crouched camera pivot forward <c>-Z</c> offset in meters.</param>
        /// <returns>The updated <see cref="StanceState"/>.</returns>
        public static StanceState UpdateStance(
            bool currentlyCrouched,
            float currentCrouchBlend,
            bool crouchHeld,
            bool crouchJustPressed,
            bool toggleCrouch,
            bool isCrouchingEnabled,
            bool hasCeilingObstruction,
            float deltaSeconds,
            float standingWalkSpeed = FirstPersonKinematics.DefaultWalkSpeed,
            float crouchWalkSpeed = FirstPersonKinematics.DefaultCrouchWalkSpeed,
            float transitionSpeed = FirstPersonKinematics.DefaultCrouchTransitionSpeed,
            float standingCapsuleHeight = FirstPersonKinematics.StandingCapsuleHeight,
            float crouchCapsuleHeight = FirstPersonKinematics.CrouchCapsuleHeight,
            float standingEyeHeight = FirstPersonKinematics.StandingEyeHeight,
            float crouchEyeHeight = FirstPersonKinematics.CrouchEyeHeight,
            float standingCameraForwardOffset = FirstPersonKinematics.StandingCameraForwardOffset,
            float crouchCameraForwardOffset = FirstPersonKinematics.CrouchCameraForwardOffset)
        {
            StanceState result = default;

            float safeBlend = float.IsFinite(currentCrouchBlend)
                ? Math.Clamp(currentCrouchBlend, 0.0f, 1.0f)
                : (currentlyCrouched ? 1.0f : 0.0f);
            float safeDelta = (float.IsFinite(deltaSeconds) && deltaSeconds > 0.0f) ? deltaSeconds : 0.0f;
            float safeTransitionSpeed = float.IsFinite(transitionSpeed)
                ? MathF.Max(0.0f, transitionSpeed)
                : FirstPersonKinematics.DefaultCrouchTransitionSpeed;
            float safeStandingSpeed = float.IsFinite(standingWalkSpeed)
                ? MathF.Max(0.0f, standingWalkSpeed)
                : FirstPersonKinematics.DefaultWalkSpeed;
            float safeCrouchSpeed = float.IsFinite(crouchWalkSpeed)
                ? MathF.Max(0.0f, crouchWalkSpeed)
                : FirstPersonKinematics.DefaultCrouchWalkSpeed;
            float safeStandingHeight = (float.IsFinite(standingCapsuleHeight) && standingCapsuleHeight > 0.0f)
                ? standingCapsuleHeight
                : FirstPersonKinematics.StandingCapsuleHeight;
            float safeCrouchHeight = (float.IsFinite(crouchCapsuleHeight) && crouchCapsuleHeight > 0.0f)
                ? MathF.Min(crouchCapsuleHeight, safeStandingHeight)
                : MathF.Min(FirstPersonKinematics.CrouchCapsuleHeight, safeStandingHeight);
            float safeStandingEye = (float.IsFinite(standingEyeHeight) && standingEyeHeight > 0.0f)
                ? standingEyeHeight
                : FirstPersonKinematics.StandingEyeHeight;
            float safeCrouchEye = (float.IsFinite(crouchEyeHeight) && crouchEyeHeight > 0.0f)
                ? MathF.Min(crouchEyeHeight, safeStandingEye)
                : MathF.Min(FirstPersonKinematics.CrouchEyeHeight, safeStandingEye);
            float safeStandingForward = float.IsFinite(standingCameraForwardOffset)
                ? standingCameraForwardOffset
                : FirstPersonKinematics.StandingCameraForwardOffset;
            float safeCrouchForward = float.IsFinite(crouchCameraForwardOffset)
                ? crouchCameraForwardOffset
                : FirstPersonKinematics.CrouchCameraForwardOffset;

            bool desiredCrouch = false;
            if (isCrouchingEnabled)
            {
                if (toggleCrouch)
                {
                    if (crouchJustPressed)
                    {
                        desiredCrouch = !currentlyCrouched;
                    }
                    else
                    {
                        desiredCrouch = currentlyCrouched;
                    }
                }
                else
                {
                    desiredCrouch = crouchHeld;
                }
            }
            else
            {
                //Do nothing
            }

            bool wasCrouchedOrBlending = currentlyCrouched || (safeBlend > 0.0f);
            bool nextIsCrouched = desiredCrouch;
            if (!nextIsCrouched && wasCrouchedOrBlending && hasCeilingObstruction)
            {
                nextIsCrouched = true;
            }
            else
            {
                //Do nothing
            }

            float targetBlend = nextIsCrouched ? 1.0f : 0.0f;
            float rawStep = safeTransitionSpeed * safeDelta;
            float step = float.IsFinite(rawStep) ? rawStep : 1.0f;
            float nextBlend = safeBlend;

            if (safeBlend < targetBlend)
            {
                nextBlend = MathF.Min(targetBlend, safeBlend + step);
            }
            else if (safeBlend > targetBlend)
            {
                nextBlend = MathF.Max(targetBlend, safeBlend - step);
            }
            else
            {
                //Do nothing
            }

            nextBlend = Math.Clamp(nextBlend, 0.0f, 1.0f);

            float capsuleHeight = FirstPersonKinematics.InterpolateExact(safeStandingHeight, safeCrouchHeight, nextBlend);
            float capsuleCenterY = capsuleHeight * 0.5f;
            float eyeHeight = FirstPersonKinematics.InterpolateExact(safeStandingEye, safeCrouchEye, nextBlend);
            float cameraForwardOffset = FirstPersonKinematics.InterpolateExact(safeStandingForward, safeCrouchForward, nextBlend);
            float activeMoveSpeed = FirstPersonKinematics.InterpolateExact(safeStandingSpeed, safeCrouchSpeed, nextBlend);

            result = new StanceState(
                nextIsCrouched,
                nextBlend,
                capsuleHeight,
                capsuleCenterY,
                eyeHeight,
                cameraForwardOffset,
                activeMoveSpeed);
            return result;
        }
        #endregion UpdateStance

        #region CanSprintInDirection
        /// <summary>
        /// Evaluates whether the horizontal movement input axes represent pure-forward motion eligible for sprinting
        /// (<c>normForward &gt;= minForwardNormalized</c>), normalizing large inputs without overflow and rejecting
        /// diagonal, lateral, backward, stationary, or non-finite inputs.
        /// </summary>
        /// <param name="rightInput">Strafe axis input (<c>-1</c> left, <c>+1</c> right).</param>
        /// <param name="forwardInput">Forward axis input (<c>+1</c> forward along <c>-Z</c>, <c>-1</c> backward).</param>
        /// <param name="minForwardNormalized">Minimum normalized forward component required (defaults to <c>0.95f</c>).</param>
        /// <returns><c>true</c> if normalized forward direction meets the pure-forward threshold; otherwise, <c>false</c>.</returns>
        public static bool CanSprintInDirection(
            float rightInput,
            float forwardInput,
            float minForwardNormalized = FirstPersonKinematics.DefaultSprintMinForwardInput)
        {
            bool result = false;

            if (float.IsFinite(rightInput) && float.IsFinite(forwardInput))
            {
                float safeThreshold = float.IsFinite(minForwardNormalized)
                    ? Math.Clamp(minForwardNormalized, 0.01f, 1.0f)
                    : FirstPersonKinematics.DefaultSprintMinForwardInput;
                float maxAbs = MathF.Max(MathF.Abs(rightInput), MathF.Abs(forwardInput));

                if (forwardInput > FirstPersonKinematics.InputDeadzone && maxAbs > FirstPersonKinematics.InputDeadzone)
                {
                    float scaledRight = rightInput / maxAbs;
                    float scaledForward = forwardInput / maxAbs;
                    float scaledLengthSquared = (scaledRight * scaledRight) + (scaledForward * scaledForward);

                    if (scaledLengthSquared > 0.0f)
                    {
                        float normForward = scaledForward / MathF.Sqrt(scaledLengthSquared);
                        if (float.IsFinite(normForward) && normForward >= safeThreshold)
                        {
                            result = true;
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
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion CanSprintInDirection

        #region ShouldSprintCancelToggleCrouch
        /// <summary>
        /// Determines whether an active forward sprint request in <c>toggleCrouch</c> mode should automatically
        /// cancel a toggled crouch stance when standing overhead headroom is unobstructed.
        /// </summary>
        /// <param name="currentlyCrouched">Whether the character is currently in a toggled crouch stance.</param>
        /// <param name="toggleCrouch">Whether crouch operates in toggle mode rather than hold mode.</param>
        /// <param name="crouchJustPressed">Whether <c>game_crouch</c> was newly pressed on this tick.</param>
        /// <param name="hasCeilingObstruction">Whether low overhead geometry blocks standing headroom.</param>
        /// <param name="isSprintingEnabled">Whether sprinting is enabled in <c>IFeatureService</c>.</param>
        /// <param name="isInputActive">Whether gameplay cursor capture and input processing are active.</param>
        /// <param name="toggleSprint">Whether sprint operates in press-to-toggle mode.</param>
        /// <param name="sprintHeld">Whether <c>game_sprint</c> is currently held down.</param>
        /// <param name="sprintJustPressed">Whether <c>game_sprint</c> was newly pressed on this tick.</param>
        /// <param name="currentlySprintLatched">Whether toggle-sprint was latched on the previous tick.</param>
        /// <param name="rightInput">Strafe axis input (<c>-1</c> left, <c>+1</c> right).</param>
        /// <param name="forwardInput">Forward axis input (<c>+1</c> forward, <c>-1</c> backward).</param>
        /// <param name="minForwardNormalized">Minimum normalized forward direction threshold.</param>
        /// <returns><c>true</c> if toggle-crouch should automatically clear to stand into sprinting; otherwise, <c>false</c>.</returns>
        public static bool ShouldSprintCancelToggleCrouch(
            bool currentlyCrouched,
            bool toggleCrouch,
            bool crouchJustPressed,
            bool hasCeilingObstruction,
            bool isSprintingEnabled,
            bool isInputActive,
            bool toggleSprint,
            bool sprintHeld,
            bool sprintJustPressed,
            bool currentlySprintLatched,
            float rightInput,
            float forwardInput,
            float minForwardNormalized = FirstPersonKinematics.DefaultSprintMinForwardInput)
        {
            bool result = false;

            bool rawSprintRequest = toggleSprint
                ? (sprintJustPressed || currentlySprintLatched)
                : (sprintHeld || sprintJustPressed);

            if (isInputActive &&
                isSprintingEnabled &&
                toggleCrouch &&
                currentlyCrouched &&
                !crouchJustPressed &&
                !hasCeilingObstruction &&
                rawSprintRequest &&
                FirstPersonKinematics.CanSprintInDirection(rightInput, forwardInput, minForwardNormalized))
            {
                result = true;
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion ShouldSprintCancelToggleCrouch

        #region UpdateSprint
        /// <summary>
        /// Evaluates pure-forward sprinting state, hold/toggle input lifecycle, crouch and ceiling mutual exclusion,
        /// airborne sprint-jump momentum conservation, wall-stop FOV recovery, and exact endpoint interpolation for
        /// horizontal speed, eye height, camera forward <c>-Z</c> clearance, clamped <c>Camera3D.Fov</c>, and animation speed scale.
        /// Sanitizes all non-finite inputs without propagating <c>NaN</c> or <c>Infinity</c>.
        /// </summary>
        /// <param name="currentlySprinting">Whether the character was actively sprinting on the previous physics tick.</param>
        /// <param name="currentlySprintLatched">Whether toggle-sprint was latched on the previous physics tick.</param>
        /// <param name="currentSprintBlend">Current sprint blend factor in <c>[0.0f, 1.0f]</c>.</param>
        /// <param name="sprintHeld">Whether <c>game_sprint</c> is currently held down.</param>
        /// <param name="sprintJustPressed">Whether <c>game_sprint</c> was newly pressed on this tick.</param>
        /// <param name="toggleSprint">Whether sprint operates as press-to-toggle rather than hold-to-sprint.</param>
        /// <param name="isSprintingEnabled">Whether sprinting is enabled in <c>IFeatureService</c>.</param>
        /// <param name="isInputActive">Whether gameplay mouse capture and movement input are active.</param>
        /// <param name="isOnFloor">Whether the character body is currently grounded.</param>
        /// <param name="isCrouched">Logical crouch state after evaluating stance and overhead headroom.</param>
        /// <param name="crouchBlend">Normalized crouch blend factor in <c>[0.0f, 1.0f]</c>.</param>
        /// <param name="crouchHeld">Whether <c>game_crouch</c> is currently held down.</param>
        /// <param name="crouchJustPressed">Whether <c>game_crouch</c> was newly pressed on this tick.</param>
        /// <param name="toggleCrouch">Whether crouch operates as press-to-toggle rather than hold-to-crouch.</param>
        /// <param name="hasCeilingObstruction">Whether low overhead geometry blocks standing headroom.</param>
        /// <param name="rightInput">Strafe axis input (<c>-1</c> left, <c>+1</c> right).</param>
        /// <param name="forwardInput">Forward axis input (<c>+1</c> forward, <c>-1</c> backward).</param>
        /// <param name="deltaSeconds">Elapsed physics tick duration in seconds.</param>
        /// <param name="isActuallyMoving">Whether horizontal motion is unobstructed (false when stalled head-on into a wall).</param>
        /// <param name="planarSpeed">Measured horizontal XZ speed in meters per second (<c>&lt; 0</c> uses resolved target speed).</param>
        /// <param name="walkSpeed">Standing walking speed in meters per second.</param>
        /// <param name="sprintSpeed">Standing pure-forward sprinting speed in meters per second.</param>
        /// <param name="crouchWalkSpeed">Crouched walking speed in meters per second.</param>
        /// <param name="sprintTransitionSpeed">Sprint blend interpolation speed in inverse seconds (<c>1/s</c>).</param>
        /// <param name="standingEyeHeight">Standing camera pivot eye height in meters.</param>
        /// <param name="crouchEyeHeight">Crouched camera pivot eye height in meters.</param>
        /// <param name="sprintEyeHeightDrop">Vertical athletic eye-height dip in meters during full sprint.</param>
        /// <param name="standingCameraForwardOffset">Standing camera pivot forward <c>-Z</c> offset in meters.</param>
        /// <param name="sprintCameraForwardOffset">Sprinting camera pivot forward <c>-Z</c> offset in meters.</param>
        /// <param name="crouchCameraForwardOffset">Crouched camera pivot forward <c>-Z</c> offset in meters.</param>
        /// <param name="baseFovDegrees">Baseline first-person camera FOV in degrees.</param>
        /// <param name="sprintFovOffsetDegrees">Additive FOV widening in degrees at full sprint.</param>
        /// <param name="minForwardNormalized">Minimum normalized forward input threshold required to sprint.</param>
        /// <returns>The updated <see cref="SprintState"/>.</returns>
        public static SprintState UpdateSprint(
            bool currentlySprinting,
            bool currentlySprintLatched,
            float currentSprintBlend,
            bool sprintHeld,
            bool sprintJustPressed,
            bool toggleSprint,
            bool isSprintingEnabled,
            bool isInputActive,
            bool isOnFloor,
            bool isCrouched,
            float crouchBlend,
            bool crouchHeld,
            bool crouchJustPressed,
            bool toggleCrouch,
            bool hasCeilingObstruction,
            float rightInput,
            float forwardInput,
            float deltaSeconds,
            bool isActuallyMoving = true,
            float planarSpeed = -1.0f,
            float walkSpeed = FirstPersonKinematics.DefaultWalkSpeed,
            float sprintSpeed = FirstPersonKinematics.DefaultSprintSpeed,
            float crouchWalkSpeed = FirstPersonKinematics.DefaultCrouchWalkSpeed,
            float sprintTransitionSpeed = FirstPersonKinematics.DefaultSprintTransitionSpeed,
            float standingEyeHeight = FirstPersonKinematics.StandingEyeHeight,
            float crouchEyeHeight = FirstPersonKinematics.CrouchEyeHeight,
            float sprintEyeHeightDrop = FirstPersonKinematics.DefaultSprintEyeHeightDrop,
            float standingCameraForwardOffset = FirstPersonKinematics.StandingCameraForwardOffset,
            float sprintCameraForwardOffset = FirstPersonKinematics.SprintCameraForwardOffset,
            float crouchCameraForwardOffset = FirstPersonKinematics.CrouchCameraForwardOffset,
            float baseFovDegrees = FirstPersonKinematics.DefaultBaseFovDegrees,
            float sprintFovOffsetDegrees = FirstPersonKinematics.DefaultSprintFovOffsetDegrees,
            float minForwardNormalized = FirstPersonKinematics.DefaultSprintMinForwardInput)
        {
            SprintState result = default;

            float safeSprintBlend = float.IsFinite(currentSprintBlend)
                ? Math.Clamp(currentSprintBlend, 0.0f, 1.0f)
                : (currentlySprinting ? 1.0f : 0.0f);
            float safeCrouchBlend = float.IsFinite(crouchBlend)
                ? Math.Clamp(crouchBlend, 0.0f, 1.0f)
                : (isCrouched ? 1.0f : 0.0f);
            float safeDelta = (float.IsFinite(deltaSeconds) && deltaSeconds > 0.0f) ? deltaSeconds : 0.0f;
            float safeTransitionSpeed = float.IsFinite(sprintTransitionSpeed)
                ? MathF.Max(0.0f, sprintTransitionSpeed)
                : FirstPersonKinematics.DefaultSprintTransitionSpeed;
            float safeWalkSpeed = float.IsFinite(walkSpeed)
                ? MathF.Max(0.0f, walkSpeed)
                : FirstPersonKinematics.DefaultWalkSpeed;
            float safeSprintSpeed = float.IsFinite(sprintSpeed)
                ? MathF.Max(safeWalkSpeed, sprintSpeed)
                : MathF.Max(safeWalkSpeed, FirstPersonKinematics.DefaultSprintSpeed);
            float safeCrouchSpeed = float.IsFinite(crouchWalkSpeed)
                ? MathF.Max(0.0f, crouchWalkSpeed)
                : FirstPersonKinematics.DefaultCrouchWalkSpeed;
            float safeStandingEye = (float.IsFinite(standingEyeHeight) && standingEyeHeight > 0.0f)
                ? standingEyeHeight
                : FirstPersonKinematics.StandingEyeHeight;
            float safeCrouchEye = (float.IsFinite(crouchEyeHeight) && crouchEyeHeight > 0.0f)
                ? MathF.Min(crouchEyeHeight, safeStandingEye)
                : MathF.Min(FirstPersonKinematics.CrouchEyeHeight, safeStandingEye);
            float maxEyeDrop = MathF.Max(0.0f, safeStandingEye - safeCrouchEye);
            float safeEyeDrop = float.IsFinite(sprintEyeHeightDrop)
                ? Math.Clamp(sprintEyeHeightDrop, 0.0f, maxEyeDrop)
                : Math.Clamp(FirstPersonKinematics.DefaultSprintEyeHeightDrop, 0.0f, maxEyeDrop);
            float safeStandingForward = float.IsFinite(standingCameraForwardOffset)
                ? standingCameraForwardOffset
                : FirstPersonKinematics.StandingCameraForwardOffset;
            float safeSprintForward = float.IsFinite(sprintCameraForwardOffset)
                ? sprintCameraForwardOffset
                : FirstPersonKinematics.SprintCameraForwardOffset;
            float safeCrouchForward = float.IsFinite(crouchCameraForwardOffset)
                ? crouchCameraForwardOffset
                : FirstPersonKinematics.CrouchCameraForwardOffset;
            float safeBaseFov = float.IsFinite(baseFovDegrees)
                ? Math.Clamp(baseFovDegrees, FirstPersonKinematics.MinAllowedFovDegrees, FirstPersonKinematics.MaxAllowedFovDegrees)
                : FirstPersonKinematics.DefaultBaseFovDegrees;
            float safeFovOffset = float.IsFinite(sprintFovOffsetDegrees)
                ? MathF.Max(0.0f, sprintFovOffsetDegrees)
                : FirstPersonKinematics.DefaultSprintFovOffsetDegrees;
            float safeSprintFov = Math.Clamp(
                safeBaseFov + safeFovOffset,
                FirstPersonKinematics.MinAllowedFovDegrees,
                FirstPersonKinematics.MaxAllowedFovDegrees);

            bool canSprintDir = FirstPersonKinematics.CanSprintInDirection(rightInput, forwardInput, minForwardNormalized);
            bool shouldCancelToggleCrouch = FirstPersonKinematics.ShouldSprintCancelToggleCrouch(
                isCrouched,
                toggleCrouch,
                crouchJustPressed,
                hasCeilingObstruction,
                isSprintingEnabled,
                isInputActive,
                toggleSprint,
                sprintHeld,
                sprintJustPressed,
                currentlySprintLatched,
                rightInput,
                forwardInput,
                minForwardNormalized);

            bool holdCrouchActive = !toggleCrouch && crouchHeld;
            bool ceilingTrappedCrouch = hasCeilingObstruction && (isCrouched || safeCrouchBlend > 0.0f);
            bool toggleCrouchEntered = toggleCrouch && crouchJustPressed && isCrouched;
            bool crouchSuppressesSprint =
                holdCrouchActive ||
                ceilingTrappedCrouch ||
                toggleCrouchEntered ||
                (isCrouched && !shouldCancelToggleCrouch);

            bool nextSprintLatched = false;
            if (toggleSprint &&
                isSprintingEnabled &&
                isInputActive &&
                canSprintDir &&
                !crouchSuppressesSprint &&
                isActuallyMoving)
            {
                if (sprintJustPressed)
                {
                    nextSprintLatched = !currentlySprintLatched;
                }
                else
                {
                    nextSprintLatched = currentlySprintLatched;
                }
            }
            else
            {
                //Do nothing
            }

            bool sprintInputRequested = toggleSprint ? nextSprintLatched : sprintHeld;
            bool canSustainInAirOrGround = isOnFloor || currentlySprinting || (safeSprintBlend > 0.0f);
            bool isStandingResolved = !isCrouched && (safeCrouchBlend <= 0.0f);

            bool nextIsSprinting =
                isSprintingEnabled &&
                isInputActive &&
                sprintInputRequested &&
                canSprintDir &&
                !crouchSuppressesSprint &&
                isStandingResolved &&
                canSustainInAirOrGround &&
                isActuallyMoving;

            float targetBlend = nextIsSprinting ? 1.0f : 0.0f;
            float rawStep = safeTransitionSpeed * safeDelta;
            float step = float.IsFinite(rawStep) ? rawStep : 1.0f;
            float nextSprintBlend = safeSprintBlend;

            if (safeSprintBlend < targetBlend)
            {
                nextSprintBlend = MathF.Min(targetBlend, safeSprintBlend + step);
            }
            else if (safeSprintBlend > targetBlend)
            {
                nextSprintBlend = MathF.Max(targetBlend, safeSprintBlend - step);
            }
            else
            {
                //Do nothing
            }

            nextSprintBlend = Math.Clamp(nextSprintBlend, 0.0f, 1.0f);

            float standingTargetSpeed = FirstPersonKinematics.InterpolateExact(safeWalkSpeed, safeSprintSpeed, nextSprintBlend);
            float activeMoveSpeed = FirstPersonKinematics.InterpolateExact(standingTargetSpeed, safeCrouchSpeed, safeCrouchBlend);

            float standingTargetEye = FirstPersonKinematics.InterpolateExact(
                safeStandingEye,
                safeStandingEye - safeEyeDrop,
                nextSprintBlend);
            float eyeHeight = FirstPersonKinematics.InterpolateExact(standingTargetEye, safeCrouchEye, safeCrouchBlend);

            float standingTargetForward = FirstPersonKinematics.InterpolateExact(
                safeStandingForward,
                safeSprintForward,
                nextSprintBlend);
            float cameraForwardOffset = FirstPersonKinematics.InterpolateExact(
                standingTargetForward,
                safeCrouchForward,
                safeCrouchBlend);

            float effectiveFovBlend = nextSprintBlend * (1.0f - safeCrouchBlend);
            float cameraFovDegrees = Math.Clamp(
                FirstPersonKinematics.InterpolateExact(safeBaseFov, safeSprintFov, effectiveFovBlend),
                FirstPersonKinematics.MinAllowedFovDegrees,
                FirstPersonKinematics.MaxAllowedFovDegrees);

            float animationSpeedScale = FirstPersonKinematics.DefaultAnimationSpeedScale;
            if (isOnFloor && !isCrouched && nextIsSprinting && safeSprintSpeed > FirstPersonKinematics.InputDeadzone)
            {
                float speedForScale = (float.IsFinite(planarSpeed) && planarSpeed >= 0.0f)
                    ? planarSpeed
                    : activeMoveSpeed;
                animationSpeedScale = Math.Clamp(
                    speedForScale / safeSprintSpeed,
                    FirstPersonKinematics.MinRunAnimationSpeedScale,
                    FirstPersonKinematics.MaxRunAnimationSpeedScale);
            }
            else
            {
                //Do nothing
            }

            result = new SprintState(
                nextIsSprinting,
                nextSprintLatched,
                shouldCancelToggleCrouch,
                nextSprintBlend,
                activeMoveSpeed,
                eyeHeight,
                cameraForwardOffset,
                cameraFovDegrees,
                animationSpeedScale);
            return result;
        }
        #endregion UpdateSprint

        #region ComputeAnimationSpeedScale
        /// <summary>
        /// Computes the <c>AnimationPlayer.SpeedScale</c> multiplier for the resolved locomotion clip,
        /// clamping <c>planarSpeed / sprintSpeed</c> into <c>[0.85f, 1.15f]</c> during <c>"Run"</c>
        /// and returning <c>1.0f</c> for all other animations.
        /// </summary>
        /// <param name="animationName">The resolved canonical locomotion clip name.</param>
        /// <param name="velocityX">World-space horizontal X velocity in meters per second.</param>
        /// <param name="velocityZ">World-space horizontal Z velocity in meters per second.</param>
        /// <param name="sprintSpeed">Configured sprinting speed in meters per second.</param>
        /// <returns>The finite clamped animation speed scale multiplier.</returns>
        public static float ComputeAnimationSpeedScale(
            string? animationName,
            float velocityX,
            float velocityZ,
            float sprintSpeed = FirstPersonKinematics.DefaultSprintSpeed)
        {
            float result = FirstPersonKinematics.DefaultAnimationSpeedScale;

            if (string.Equals(animationName, FirstPersonKinematics.RunAnimationName, StringComparison.Ordinal))
            {
                float safeSprintSpeed = (float.IsFinite(sprintSpeed) && sprintSpeed > FirstPersonKinematics.InputDeadzone)
                    ? sprintSpeed
                    : FirstPersonKinematics.DefaultSprintSpeed;
                float planarSpeed = 0.0f;

                if (float.IsFinite(velocityX) && float.IsFinite(velocityZ))
                {
                    float maxAbs = MathF.Max(MathF.Abs(velocityX), MathF.Abs(velocityZ));
                    if (maxAbs > 0.0f)
                    {
                        float sx = velocityX / maxAbs;
                        float sz = velocityZ / maxAbs;
                        float candidateSpeed = maxAbs * MathF.Sqrt((sx * sx) + (sz * sz));
                        if (float.IsFinite(candidateSpeed))
                        {
                            planarSpeed = candidateSpeed;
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

                result = Math.Clamp(
                    planarSpeed / safeSprintSpeed,
                    FirstPersonKinematics.MinRunAnimationSpeedScale,
                    FirstPersonKinematics.MaxRunAnimationSpeedScale);
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion ComputeAnimationSpeedScale

        #region ComputeVerticalVelocity
        /// <summary>
        /// Computes vertical Y velocity by applying grounded jump impulse when permitted, zeroing upward velocity
        /// on ceiling contact, integrating downward gravity while airborne, clamping terminal fall speed to
        /// <c>-maxFallSpeed</c>, and sanitizing all non-finite inputs.
        /// </summary>
        /// <param name="currentVerticalVelocity">Current vertical Y velocity in meters per second.</param>
        /// <param name="isOnFloor">Whether the character body is currently grounded on a floor surface.</param>
        /// <param name="isOnCeiling">Whether the character body collided with an overhead ceiling surface.</param>
        /// <param name="jumpJustPressed">Whether a non-echo <c>game_jump</c> press occurred on this tick.</param>
        /// <param name="isJumpingEnabled">Whether jumping is enabled in <c>IFeatureService</c>.</param>
        /// <param name="hasCeilingObstruction">Whether overhead headroom is obstructed above the character.</param>
        /// <param name="deltaSeconds">Elapsed physics tick duration in seconds.</param>
        /// <param name="jumpVelocity">Upward jump launch speed in meters per second.</param>
        /// <param name="gravity">Downward gravitational acceleration in meters per second squared.</param>
        /// <param name="maxFallSpeed">Maximum downward fall speed magnitude in meters per second.</param>
        /// <returns>The updated finite vertical Y velocity in meters per second.</returns>
        public static float ComputeVerticalVelocity(
            float currentVerticalVelocity,
            bool isOnFloor,
            bool isOnCeiling,
            bool jumpJustPressed,
            bool isJumpingEnabled,
            bool hasCeilingObstruction,
            float deltaSeconds,
            float jumpVelocity = FirstPersonKinematics.DefaultJumpVelocity,
            float gravity = FirstPersonKinematics.DefaultGravity,
            float maxFallSpeed = FirstPersonKinematics.DefaultMaxFallSpeed)
        {
            float result = 0.0f;

            float safeCurrentVelocity = float.IsFinite(currentVerticalVelocity) ? currentVerticalVelocity : 0.0f;
            float safeDelta = (float.IsFinite(deltaSeconds) && deltaSeconds > 0.0f) ? deltaSeconds : 0.0f;
            float safeJumpVelocity = float.IsFinite(jumpVelocity)
                ? MathF.Max(0.0f, jumpVelocity)
                : FirstPersonKinematics.DefaultJumpVelocity;
            float safeGravity = float.IsFinite(gravity)
                ? MathF.Max(0.0f, gravity)
                : FirstPersonKinematics.DefaultGravity;
            float safeMaxFallSpeed = float.IsFinite(maxFallSpeed)
                ? MathF.Max(0.0f, maxFallSpeed)
                : FirstPersonKinematics.DefaultMaxFallSpeed;

            if (isOnFloor)
            {
                if (jumpJustPressed && isJumpingEnabled && !hasCeilingObstruction && !isOnCeiling)
                {
                    result = safeJumpVelocity;
                }
                else
                {
                    result = 0.0f;
                }
            }
            else
            {
                float nextVelocity = safeCurrentVelocity;
                if (isOnCeiling && nextVelocity > 0.0f)
                {
                    nextVelocity = 0.0f;
                }
                else
                {
                    //Do nothing
                }

                float gravityStep = safeGravity * safeDelta;
                if (float.IsFinite(gravityStep))
                {
                    nextVelocity -= gravityStep;
                }
                else
                {
                    nextVelocity = -safeMaxFallSpeed;
                }

                if (!float.IsFinite(nextVelocity) || nextVelocity < -safeMaxFallSpeed)
                {
                    nextVelocity = -safeMaxFallSpeed;
                }
                else
                {
                    //Do nothing
                }

                result = nextVelocity;
            }

            return result;
        }
        #endregion ComputeVerticalVelocity

        #region SelectLocomotionAnimation
        /// <summary>
        /// Resolves the primary stance-aware locomotion clip name (<c>"Jump"</c>, <c>"CrouchWalk"</c>,
        /// <c>"CrouchIdle"</c>, <c>"Walk"</c>, or <c>"Idle"</c>) from floor contact, crouch state, and movement state.
        /// </summary>
        /// <param name="isOnFloor">Whether the character body is currently grounded.</param>
        /// <param name="isCrouched">Whether the character is currently crouched.</param>
        /// <param name="isMoving">Whether horizontal speed exceeds the active locomotion threshold.</param>
        /// <returns>The selected canonical locomotion animation clip name.</returns>
        public static string SelectLocomotionAnimation(bool isOnFloor, bool isCrouched, bool isMoving)
        {
            string result = FirstPersonKinematics.IdleAnimationName;

            if (!isOnFloor)
            {
                result = FirstPersonKinematics.JumpAnimationName;
            }
            else if (isCrouched)
            {
                if (isMoving)
                {
                    result = FirstPersonKinematics.CrouchWalkAnimationName;
                }
                else
                {
                    result = FirstPersonKinematics.CrouchIdleAnimationName;
                }
            }
            else if (isMoving)
            {
                result = FirstPersonKinematics.WalkAnimationName;
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion SelectLocomotionAnimation

        #region InterpolateExact
        /// <summary>
        /// Linearly interpolates between <paramref name="startValue"/> and <paramref name="endValue"/> while
        /// preserving exact endpoint values at <c>blend &lt;= 0.0f</c> and <c>blend &gt;= 1.0f</c>.
        /// </summary>
        /// <param name="startValue">Value returned at <c>blend == 0.0f</c>.</param>
        /// <param name="endValue">Value returned at <c>blend == 1.0f</c>.</param>
        /// <param name="blend">Normalized interpolation weight in <c>[0.0f, 1.0f]</c>.</param>
        /// <returns>The interpolated finite float value.</returns>
        private static float InterpolateExact(float startValue, float endValue, float blend)
        {
            float result = startValue;

            if (blend >= 1.0f)
            {
                result = endValue;
            }
            else if (blend > 0.0f)
            {
                result = startValue + ((endValue - startValue) * blend);
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion InterpolateExact

        #region IsMoving
        /// <summary>
        /// Determines whether the supplied horizontal velocity represents active walking locomotion.
        /// Returns <c>false</c> for non-finite velocity components.
        /// </summary>
        /// <param name="velocityX">World-space X velocity in meters per second.</param>
        /// <param name="velocityZ">World-space Z velocity in meters per second.</param>
        /// <returns><c>true</c> if horizontal speed exceeds the idle threshold; otherwise, <c>false</c>.</returns>
        public static bool IsMoving(float velocityX, float velocityZ)
        {
            bool result = false;

            if (float.IsFinite(velocityX) && float.IsFinite(velocityZ))
            {
                float speedSquared = (velocityX * velocityX) + (velocityZ * velocityZ);

                if (speedSquared > FirstPersonKinematics.MovingSpeedSquaredThreshold)
                {
                    result = true;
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
        #endregion IsMoving

        #region ResolveLocomotionAnimation
        /// <summary>
        /// Resolves the active directional locomotion animation clip name (<c>Idle</c>, <c>Walk</c>,
        /// <c>WalkBack</c>, <c>StrafeLeft</c>, or <c>StrafeRight</c>) from local input axes and world XZ velocity.
        /// </summary>
        /// <param name="rightInput">Strafe axis input (<c>-1</c> left, <c>+1</c> right).</param>
        /// <param name="forwardInput">Forward axis input (<c>+1</c> forward, <c>-1</c> backward).</param>
        /// <param name="velocityX">World-space X velocity in meters per second.</param>
        /// <param name="velocityZ">World-space Z velocity in meters per second.</param>
        /// <returns>The canonical directional animation clip name.</returns>
        public static string ResolveLocomotionAnimation(
            float rightInput,
            float forwardInput,
            float velocityX,
            float velocityZ)
        {
            string result = FirstPersonKinematics.IdleAnimationName;

            if (FirstPersonKinematics.IsMoving(velocityX, velocityZ))
            {
                if (float.IsFinite(rightInput) && float.IsFinite(forwardInput))
                {
                    float absRight = MathF.Abs(rightInput);
                    float absForward = MathF.Abs(forwardInput);

                    if (absForward >= absRight)
                    {
                        if (forwardInput < -FirstPersonKinematics.InputDeadzone)
                        {
                            result = FirstPersonKinematics.WalkBackAnimationName;
                        }
                        else
                        {
                            result = FirstPersonKinematics.WalkAnimationName;
                        }
                    }
                    else
                    {
                        if (rightInput < 0.0f)
                        {
                            result = FirstPersonKinematics.StrafeLeftAnimationName;
                        }
                        else
                        {
                            result = FirstPersonKinematics.StrafeRightAnimationName;
                        }
                    }
                }
                else
                {
                    result = FirstPersonKinematics.WalkAnimationName;
                }
            }
            else
            {
                //Do nothing
            }

            return result;
        }

        #endregion ResolveLocomotionAnimation

        #region ResolveStanceLocomotionAnimation
        /// <summary>
        /// Resolves the full locomotion animation clip name across airborne (<c>Jump</c>), crouched
        /// (<c>CrouchWalk</c>, <c>CrouchIdle</c>), and standing directional (<c>Idle</c>, <c>Walk</c>,
        /// <c>WalkBack</c>, <c>StrafeLeft</c>, <c>StrafeRight</c>) states without sprinting.
        /// </summary>
        /// <param name="isOnFloor">Whether the character body is currently grounded.</param>
        /// <param name="isCrouched">Whether the character is currently crouched.</param>
        /// <param name="rightInput">Strafe axis input (<c>-1</c> left, <c>+1</c> right).</param>
        /// <param name="forwardInput">Forward axis input (<c>+1</c> forward, <c>-1</c> backward).</param>
        /// <param name="velocityX">World-space X velocity in meters per second.</param>
        /// <param name="velocityZ">World-space Z velocity in meters per second.</param>
        /// <returns>The canonical animation clip name.</returns>
        public static string ResolveStanceLocomotionAnimation(
            bool isOnFloor,
            bool isCrouched,
            float rightInput,
            float forwardInput,
            float velocityX,
            float velocityZ)
        {
            string result = FirstPersonKinematics.ResolveStanceLocomotionAnimation(
                isOnFloor,
                isCrouched,
                rightInput,
                forwardInput,
                velocityX,
                velocityZ,
                false);
            return result;
        }

        /// <summary>
        /// Resolves the full locomotion animation clip name across airborne (<c>Jump</c>), crouched
        /// (<c>CrouchWalk</c>, <c>CrouchIdle</c>), pure-forward sprinting (<c>Run</c>), and standing directional
        /// (<c>Idle</c>, <c>Walk</c>, <c>WalkBack</c>, <c>StrafeLeft</c>, <c>StrafeRight</c>) states.
        /// </summary>
        /// <param name="isOnFloor">Whether the character body is currently grounded.</param>
        /// <param name="isCrouched">Whether the character is currently crouched.</param>
        /// <param name="rightInput">Strafe axis input (<c>-1</c> left, <c>+1</c> right).</param>
        /// <param name="forwardInput">Forward axis input (<c>+1</c> forward, <c>-1</c> backward).</param>
        /// <param name="velocityX">World-space X velocity in meters per second.</param>
        /// <param name="velocityZ">World-space Z velocity in meters per second.</param>
        /// <param name="isSprinting">Whether pure-forward sprinting is currently active.</param>
        /// <returns>The canonical animation clip name.</returns>
        public static string ResolveStanceLocomotionAnimation(
            bool isOnFloor,
            bool isCrouched,
            float rightInput,
            float forwardInput,
            float velocityX,
            float velocityZ,
            bool isSprinting)
        {
            string result = FirstPersonKinematics.IdleAnimationName;
            bool moving = FirstPersonKinematics.IsMoving(velocityX, velocityZ);

            if (!isOnFloor || isCrouched)
            {
                result = FirstPersonKinematics.SelectLocomotionAnimation(isOnFloor, isCrouched, moving);
            }
            else if (isSprinting && moving && FirstPersonKinematics.CanSprintInDirection(rightInput, forwardInput))
            {
                result = FirstPersonKinematics.RunAnimationName;
            }
            else
            {
                result = FirstPersonKinematics.ResolveLocomotionAnimation(rightInput, forwardInput, velocityX, velocityZ);
            }

            return result;
        }
        #endregion ResolveStanceLocomotionAnimation

        #region ResolveDefaultEyeHeight
        /// <summary>
        /// Returns the calibrated anatomical first-person camera eye height in meters for a <see cref="CharacterModelVariant"/>.
        /// </summary>
        /// <param name="variant">The selected character model variant.</param>
        /// <returns>The eye-level camera pivot height in meters.</returns>
        public static float ResolveDefaultEyeHeight(CharacterModelVariant variant)
        {
            float result = FirstPersonKinematics.GetCharacterRigProfile(variant).EyeHeightMeters;
            return result;
        }
        #endregion ResolveDefaultEyeHeight

        #region GetCharacterRigProfile
        /// <summary>
        /// Returns the complete spatial and asset <see cref="CharacterRigProfile"/> for <paramref name="variant"/>,
        /// delegating to <see cref="CharacterCatalog"/> and defaulting safely to <see cref="CharacterCatalog.FemaleProfile"/>.
        /// </summary>
        /// <param name="variant">The character model variant to inspect.</param>
        /// <returns>The calibrated <see cref="CharacterRigProfile"/>.</returns>
        public static CharacterRigProfile GetCharacterRigProfile(CharacterModelVariant variant)
        {
            CharacterRigProfile result = CharacterCatalog.FemaleProfile;

            if (variant == CharacterModelVariant.Male)
            {
                result = CharacterCatalog.MaleProfile;
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion GetCharacterRigProfile

        #region CycleCharacterVariant
        /// <summary>
        /// Cycles deterministically across the default <see cref="CharacterCatalog"/> entries.
        /// </summary>
        /// <param name="current">The currently active character model variant.</param>
        /// <returns>The next <see cref="CharacterModelVariant"/> in sequence.</returns>
        public static CharacterModelVariant CycleCharacterVariant(CharacterModelVariant current)
        {
            CharacterModelVariant result = CharacterModelVariant.Female;

            if (current != CharacterModelVariant.Male)
            {
                result = CharacterModelVariant.Male;
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion CycleCharacterVariant

        #region TryParseCharacterVariant
        /// <summary>
        /// Parses a persisted configuration string (<c>"Female"</c> or <c>"Male"</c>, case-insensitive)
        /// via <see cref="CharacterCatalog.TryResolveProfileById"/>, falling back deterministically to
        /// <see cref="CharacterModelVariant.Female"/>.
        /// </summary>
        /// <param name="rawValue">The raw persisted variant string to evaluate.</param>
        /// <param name="variant">Receives the parsed variant, or <see cref="CharacterModelVariant.Female"/> when invalid.</param>
        /// <returns><c>true</c> if <paramref name="rawValue"/> matched a known variant; otherwise, <c>false</c>.</returns>
        public static bool TryParseCharacterVariant(string? rawValue, out CharacterModelVariant variant)
        {
            bool result = CharacterCatalog.TryResolveProfileById(
                rawValue,
                CharacterCatalog.DefaultProfiles,
                out CharacterRigProfile resolvedProfile);
            variant = resolvedProfile.Variant;
            return result;
        }
        #endregion TryParseCharacterVariant

        #region ComputeTransferredAnimationTime
        /// <summary>
        /// Maps an active animation playback timestamp proportionally onto a target animation clip duration,
        /// returning <c>0.0f</c> safely when any input is non-finite or either clip length is non-positive.
        /// </summary>
        /// <param name="previousPosition">Playback timestamp in seconds on the previous rig's animation clip.</param>
        /// <param name="previousLength">Total duration in seconds of the previous rig's animation clip.</param>
        /// <param name="nextLength">Total duration in seconds of the target rig's animation clip.</param>
        /// <returns>The clamped playback timestamp in seconds within <c>[0.0f, nextLength]</c>.</returns>
        public static float ComputeTransferredAnimationTime(
            float previousPosition,
            float previousLength,
            float nextLength)
        {
            float result = 0.0f;

            if (float.IsFinite(previousPosition) &&
                float.IsFinite(previousLength) &&
                float.IsFinite(nextLength) &&
                previousLength > 0.0f &&
                nextLength > 0.0f)
            {
                float normalizedPhase = Math.Clamp(previousPosition / previousLength, 0.0f, 1.0f);
                float mappedTime = normalizedPhase * nextLength;

                if (float.IsFinite(mappedTime))
                {
                    result = Math.Clamp(mappedTime, 0.0f, nextLength);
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
        #endregion ComputeTransferredAnimationTime

        #endregion Methods
    }
}
