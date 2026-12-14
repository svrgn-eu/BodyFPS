#nullable enable
using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Scripts.Core;

namespace Runtime.Tests
{
    /// <summary>
    /// Unit tests verifying deterministic look-angle clamping, <c>-Z</c>-forward horizontal velocity,
    /// diagonal normalization, and locomotion thresholds in <see cref="FirstPersonKinematics"/>.
    /// </summary>
    [TestClass]
    [TestCategory("Unit")]
    public class FirstPersonKinematicsTests
    {
        #region Properties

        /// <summary>
        /// Floating-point comparison tolerance for kinematic assertions.
        /// </summary>
        private const float Tolerance = 1e-4f;

        #endregion Properties

        #region Construction

        #region FirstPersonKinematicsTests
        /// <summary>
        /// Initializes a new instance of the <see cref="FirstPersonKinematicsTests"/> class.
        /// </summary>
        public FirstPersonKinematicsTests()
        {
        }
        #endregion FirstPersonKinematicsTests

        #endregion Construction

        #region Methods

        #region UpdateLookAngles_ExtremeMouseDown_ClampsToMinPitch
        /// <summary>
        /// Verifies that extreme downward mouse movement clamps pitch strictly to <see cref="FirstPersonKinematics.MinPitchRadians"/>.
        /// </summary>
        [TestMethod]
        public void UpdateLookAngles_ExtremeMouseDown_ClampsToMinPitch()
        {
            // Arrange
            float startYaw = 0.0f;
            float startPitch = 0.0f;

            // Act
            LookAngles result = FirstPersonKinematics.UpdateLookAngles(startYaw, startPitch, 0.0f, 10000.0f);

            // Assert
            Assert.AreEqual(FirstPersonKinematics.MinPitchRadians, result.PitchRadians, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion UpdateLookAngles_ExtremeMouseDown_ClampsToMinPitch

        #region UpdateLookAngles_ExtremeMouseUp_ClampsToMaxPitch
        /// <summary>
        /// Verifies that extreme upward mouse movement clamps pitch strictly to <see cref="FirstPersonKinematics.MaxPitchRadians"/>.
        /// </summary>
        [TestMethod]
        public void UpdateLookAngles_ExtremeMouseUp_ClampsToMaxPitch()
        {
            // Arrange
            float startYaw = 0.0f;
            float startPitch = 0.0f;

            // Act
            LookAngles result = FirstPersonKinematics.UpdateLookAngles(startYaw, startPitch, 0.0f, -10000.0f);

            // Assert
            Assert.AreEqual(FirstPersonKinematics.MaxPitchRadians, result.PitchRadians, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion UpdateLookAngles_ExtremeMouseUp_ClampsToMaxPitch

        #region UpdateLookAngles_HorizontalDelta_TurnsRightAndWrapsYaw
        /// <summary>
        /// Verifies that positive horizontal mouse delta decreases yaw (turns right) and wraps past <c>-PI</c>.
        /// </summary>
        [TestMethod]
        public void UpdateLookAngles_HorizontalDelta_TurnsRightAndWrapsYaw()
        {
            // Arrange
            float startYaw = -3.1f;
            float deltaX = 200.0f;
            float sensitivity = 0.0025f;

            // Act
            LookAngles result = FirstPersonKinematics.UpdateLookAngles(startYaw, 0.0f, deltaX, 0.0f, sensitivity);

            // Assert
            Assert.IsGreaterThanOrEqualTo(-MathF.PI, result.YawRadians);
            Assert.IsLessThan(MathF.PI, result.YawRadians);
            Assert.IsGreaterThan(0.0f, result.YawRadians);
        }
        #endregion UpdateLookAngles_HorizontalDelta_TurnsRightAndWrapsYaw

        #region ComputeHorizontalVelocity_ZeroInput_ReturnsZeroVelocity
        /// <summary>
        /// Verifies that zero movement input produces zero horizontal velocity.
        /// </summary>
        [TestMethod]
        public void ComputeHorizontalVelocity_ZeroInput_ReturnsZeroVelocity()
        {
            // Arrange
            float yaw = 0.75f;

            // Act
            HorizontalVelocity velocity = FirstPersonKinematics.ComputeHorizontalVelocity(yaw, 0.0f, 0.0f, 4.0f);

            // Assert
            Assert.AreEqual(0.0f, velocity.X, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.0f, velocity.Z, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion ComputeHorizontalVelocity_ZeroInput_ReturnsZeroVelocity

        #region ComputeHorizontalVelocity_ForwardAtZeroYaw_MovesAlongNegativeZ
        /// <summary>
        /// Verifies that forward input at zero yaw produces velocity strictly along <c>-Z</c>.
        /// </summary>
        [TestMethod]
        public void ComputeHorizontalVelocity_ForwardAtZeroYaw_MovesAlongNegativeZ()
        {
            // Arrange
            float walkSpeed = 4.0f;

            // Act
            HorizontalVelocity velocity = FirstPersonKinematics.ComputeHorizontalVelocity(0.0f, 0.0f, 1.0f, walkSpeed);

            // Assert
            Assert.AreEqual(0.0f, velocity.X, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(-walkSpeed, velocity.Z, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion ComputeHorizontalVelocity_ForwardAtZeroYaw_MovesAlongNegativeZ

        #region ComputeHorizontalVelocity_RightStrafeAtZeroYaw_MovesAlongPositiveX
        /// <summary>
        /// Verifies that right-strafe input at zero yaw produces velocity strictly along <c>+X</c>.
        /// </summary>
        [TestMethod]
        public void ComputeHorizontalVelocity_RightStrafeAtZeroYaw_MovesAlongPositiveX()
        {
            // Arrange
            float walkSpeed = 4.0f;

            // Act
            HorizontalVelocity velocity = FirstPersonKinematics.ComputeHorizontalVelocity(0.0f, 1.0f, 0.0f, walkSpeed);

            // Assert
            Assert.AreEqual(walkSpeed, velocity.X, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.0f, velocity.Z, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion ComputeHorizontalVelocity_RightStrafeAtZeroYaw_MovesAlongPositiveX

        #region ComputeHorizontalVelocity_DiagonalInput_NormalizesSpeed
        /// <summary>
        /// Verifies that simultaneous forward and strafe inputs normalize speed to <c>walkSpeed</c>.
        /// </summary>
        [TestMethod]
        public void ComputeHorizontalVelocity_DiagonalInput_NormalizesSpeed()
        {
            // Arrange
            float walkSpeed = 4.0f;

            // Act
            HorizontalVelocity velocity = FirstPersonKinematics.ComputeHorizontalVelocity(0.5f, 1.0f, 1.0f, walkSpeed);
            float magnitude = MathF.Sqrt((velocity.X * velocity.X) + (velocity.Z * velocity.Z));

            // Assert
            Assert.AreEqual(walkSpeed, magnitude, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion ComputeHorizontalVelocity_DiagonalInput_NormalizesSpeed

        #region ComputeHorizontalVelocity_TurnedRightNinetyDegrees_ForwardMovesAlongPositiveX
        /// <summary>
        /// Verifies that turning 90 degrees right (<c>yaw = -PI/2</c>) maps forward input to <c>+X</c>.
        /// </summary>
        [TestMethod]
        public void ComputeHorizontalVelocity_TurnedRightNinetyDegrees_ForwardMovesAlongPositiveX()
        {
            // Arrange
            float yaw = -MathF.PI * 0.5f;
            float walkSpeed = 3.5f;

            // Act
            HorizontalVelocity velocity = FirstPersonKinematics.ComputeHorizontalVelocity(yaw, 0.0f, 1.0f, walkSpeed);

            // Assert
            Assert.AreEqual(walkSpeed, velocity.X, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.0f, velocity.Z, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion ComputeHorizontalVelocity_TurnedRightNinetyDegrees_ForwardMovesAlongPositiveX

        #region IsMoving_ThresholdChecks_ReturnsExpectedState
        /// <summary>
        /// Verifies that <see cref="FirstPersonKinematics.IsMoving"/> distinguishes idle from active locomotion.
        /// </summary>
        [TestMethod]
        public void IsMoving_ThresholdChecks_ReturnsExpectedState()
        {
            // Arrange & Act
            bool idle = FirstPersonKinematics.IsMoving(0.01f, 0.01f);
            bool moving = FirstPersonKinematics.IsMoving(0.0f, -2.0f);

            // Assert
            Assert.IsFalse(idle);
            Assert.IsTrue(moving);
        }
        #endregion IsMoving_ThresholdChecks_ReturnsExpectedState

        #region WrapAngle_BoundaryAndNonFiniteInputs_ReturnsCanonicalRange
        /// <summary>
        /// Verifies that <see cref="FirstPersonKinematics.WrapAngle"/> wraps boundary angles into <c>[-PI, PI)</c>
        /// and recovers safely to <c>0.0f</c> on <c>NaN</c> and infinity inputs.
        /// </summary>
        [TestMethod]
        public void WrapAngle_BoundaryAndNonFiniteInputs_ReturnsCanonicalRange()
        {
            // Arrange
            float[] nonFiniteInputs = new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity };

            // Act & Assert non-finite inputs
            foreach (float invalid in nonFiniteInputs)
            {
                float wrapped = FirstPersonKinematics.WrapAngle(invalid);
                Assert.IsTrue(float.IsFinite(wrapped));
                Assert.AreEqual(0.0f, wrapped, FirstPersonKinematicsTests.Tolerance);
            }

            // Act & Assert finite boundary inputs
            float wrappedPi = FirstPersonKinematics.WrapAngle(MathF.PI);
            float wrappedNegPi = FirstPersonKinematics.WrapAngle(-MathF.PI);
            float wrappedThreePi = FirstPersonKinematics.WrapAngle(3.0f * MathF.PI);
            float wrappedNegThreePi = FirstPersonKinematics.WrapAngle(-3.0f * MathF.PI);

            Assert.AreEqual(-MathF.PI, wrappedPi, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(-MathF.PI, wrappedNegPi, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(-MathF.PI, wrappedThreePi, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(-MathF.PI, wrappedNegThreePi, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion WrapAngle_BoundaryAndNonFiniteInputs_ReturnsCanonicalRange

        #region UpdateLookAngles_NonFiniteInputs_SafelyRecoversWithoutNaN
        /// <summary>
        /// Verifies that <see cref="FirstPersonKinematics.UpdateLookAngles(float, float, float, float, float, float, float)"/>
        /// never propagates <c>NaN</c> or infinity across any of its float parameters (including <c>Infinity * 0.0f</c>).
        /// </summary>
        [TestMethod]
        public void UpdateLookAngles_NonFiniteInputs_SafelyRecoversWithoutNaN()
        {
            // Arrange
            float[] nonFiniteValues = new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity };

            foreach (float bad in nonFiniteValues)
            {
                // Act
                LookAngles badYaw = FirstPersonKinematics.UpdateLookAngles(bad, 0.2f, 10.0f, 5.0f);
                LookAngles badPitch = FirstPersonKinematics.UpdateLookAngles(0.5f, bad, 10.0f, 5.0f);
                LookAngles badDeltaXZeroSens = FirstPersonKinematics.UpdateLookAngles(0.5f, 0.2f, bad, 0.0f, 0.0f);
                LookAngles badDeltaY = FirstPersonKinematics.UpdateLookAngles(0.5f, 0.2f, 0.0f, bad);
                LookAngles badSensitivity = FirstPersonKinematics.UpdateLookAngles(0.5f, 0.2f, 10.0f, 10.0f, bad);
                LookAngles badBounds = FirstPersonKinematics.UpdateLookAngles(0.5f, 0.2f, 10.0f, 10.0f, 0.0025f, bad, bad);

                // Assert
                LookAngles[] cases = new[] { badYaw, badPitch, badDeltaXZeroSens, badDeltaY, badSensitivity, badBounds };
                foreach (LookAngles entry in cases)
                {
                    Assert.IsTrue(float.IsFinite(entry.YawRadians));
                    Assert.IsTrue(float.IsFinite(entry.PitchRadians));
                    Assert.IsGreaterThanOrEqualTo(-MathF.PI, entry.YawRadians);
                    Assert.IsLessThan(MathF.PI, entry.YawRadians);
                    Assert.IsGreaterThanOrEqualTo(FirstPersonKinematics.MinPitchRadians, entry.PitchRadians);
                    Assert.IsLessThanOrEqualTo(FirstPersonKinematics.MaxPitchRadians, entry.PitchRadians);
                }
            }
        }
        #endregion UpdateLookAngles_NonFiniteInputs_SafelyRecoversWithoutNaN

        #region UpdateLookAngles_NegativeSensitivityAndInvertedPitchBounds_NormalizesSafely
        /// <summary>
        /// Verifies that negative sensitivity clamps to zero and inverted min/max pitch bounds are ordered safely.
        /// </summary>
        [TestMethod]
        public void UpdateLookAngles_NegativeSensitivityAndInvertedPitchBounds_NormalizesSafely()
        {
            // Arrange
            float minBound = -0.5f;
            float maxBound = 0.5f;

            // Act
            LookAngles negSens = FirstPersonKinematics.UpdateLookAngles(0.4f, 0.1f, 500.0f, 500.0f, -0.01f);
            LookAngles invertedBounds = FirstPersonKinematics.UpdateLookAngles(0.0f, 0.0f, 0.0f, -1000.0f, 0.0025f, maxBound, minBound);

            // Assert
            Assert.AreEqual(0.4f, negSens.YawRadians, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.1f, negSens.PitchRadians, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(maxBound, invertedBounds.PitchRadians, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion UpdateLookAngles_NegativeSensitivityAndInvertedPitchBounds_NormalizesSafely

        #region ComputeHorizontalVelocity_NonFiniteInputs_ReturnsZeroVelocity
        /// <summary>
        /// Verifies that non-finite yaw, input axes, or walk speed yield zero finite horizontal velocity.
        /// </summary>
        [TestMethod]
        public void ComputeHorizontalVelocity_NonFiniteInputs_ReturnsZeroVelocity()
        {
            // Arrange
            float[] nonFiniteValues = new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity };

            foreach (float bad in nonFiniteValues)
            {
                // Act
                HorizontalVelocity badYaw = FirstPersonKinematics.ComputeHorizontalVelocity(bad, 1.0f, 1.0f, 4.0f);
                HorizontalVelocity badRight = FirstPersonKinematics.ComputeHorizontalVelocity(0.0f, bad, 1.0f, 4.0f);
                HorizontalVelocity badForward = FirstPersonKinematics.ComputeHorizontalVelocity(0.0f, 1.0f, bad, 4.0f);
                HorizontalVelocity badSpeed = FirstPersonKinematics.ComputeHorizontalVelocity(0.0f, 1.0f, 1.0f, bad);

                // Assert
                HorizontalVelocity[] cases = new[] { badYaw, badRight, badForward, badSpeed };
                foreach (HorizontalVelocity v in cases)
                {
                    Assert.IsTrue(float.IsFinite(v.X));
                    Assert.IsTrue(float.IsFinite(v.Z));
                    Assert.AreEqual(0.0f, v.X, FirstPersonKinematicsTests.Tolerance);
                    Assert.AreEqual(0.0f, v.Z, FirstPersonKinematicsTests.Tolerance);
                }
            }
        }
        #endregion ComputeHorizontalVelocity_NonFiniteInputs_ReturnsZeroVelocity

        #region ComputeHorizontalVelocity_LargeFiniteInputsAndNegativeWalkSpeed_NormalizesWithoutOverflow
        /// <summary>
        /// Verifies that <c>(float.MaxValue, float.MaxValue)</c> inputs normalize without float overflow-to-zero,
        /// negative walk speeds clamp to zero, and sub-deadzone inputs stay zero.
        /// </summary>
        [TestMethod]
        public void ComputeHorizontalVelocity_LargeFiniteInputsAndNegativeWalkSpeed_NormalizesWithoutOverflow()
        {
            // Arrange
            float walkSpeed = 4.0f;
            float expectedComponent = walkSpeed / MathF.Sqrt(2.0f);

            // Act
            HorizontalVelocity maxInput = FirstPersonKinematics.ComputeHorizontalVelocity(0.0f, float.MaxValue, float.MaxValue, walkSpeed);
            HorizontalVelocity negSpeed = FirstPersonKinematics.ComputeHorizontalVelocity(0.0f, 1.0f, 1.0f, -5.0f);
            HorizontalVelocity deadzone = FirstPersonKinematics.ComputeHorizontalVelocity(0.0f, 1e-8f, -1e-8f, walkSpeed);

            // Assert
            Assert.IsTrue(float.IsFinite(maxInput.X));
            Assert.IsTrue(float.IsFinite(maxInput.Z));
            Assert.AreEqual(expectedComponent, maxInput.X, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(-expectedComponent, maxInput.Z, FirstPersonKinematicsTests.Tolerance);

            Assert.AreEqual(0.0f, negSpeed.X, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.0f, negSpeed.Z, FirstPersonKinematicsTests.Tolerance);

            Assert.AreEqual(0.0f, deadzone.X, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.0f, deadzone.Z, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion ComputeHorizontalVelocity_LargeFiniteInputsAndNegativeWalkSpeed_NormalizesWithoutOverflow

        #region IsMoving_NonFiniteAndBoundaryInputs_ReturnsExpectedState
        /// <summary>
        /// Verifies that <see cref="FirstPersonKinematics.IsMoving"/> returns <c>false</c> for non-finite inputs
        /// and respects the <c>0.15 m/s</c> squared threshold boundary.
        /// </summary>
        [TestMethod]
        public void IsMoving_NonFiniteAndBoundaryInputs_ReturnsExpectedState()
        {
            // Act & Assert non-finite inputs
            Assert.IsFalse(FirstPersonKinematics.IsMoving(float.NaN, 0.0f));
            Assert.IsFalse(FirstPersonKinematics.IsMoving(0.0f, float.NaN));
            Assert.IsFalse(FirstPersonKinematics.IsMoving(float.PositiveInfinity, 0.0f));
            Assert.IsFalse(FirstPersonKinematics.IsMoving(0.0f, float.NegativeInfinity));

            // Act & Assert threshold boundary (0.15^2 == 0.0225)
            Assert.IsFalse(FirstPersonKinematics.IsMoving(0.15f, 0.0f));
            Assert.IsTrue(FirstPersonKinematics.IsMoving(0.16f, 0.0f));
        }
        #endregion IsMoving_NonFiniteAndBoundaryInputs_ReturnsExpectedState

        #region ResolveLocomotionAnimation_CardinalDiagonalAndIdleInputs_SelectsExpectedClip
        /// <summary>
        /// Verifies that <see cref="FirstPersonKinematics.ResolveLocomotionAnimation"/> selects
        /// <c>Idle</c>, <c>Walk</c>, <c>WalkBack</c>, <c>StrafeLeft</c>, and <c>StrafeRight</c> deterministically.
        /// </summary>
        [TestMethod]
        public void ResolveLocomotionAnimation_CardinalDiagonalAndIdleInputs_SelectsExpectedClip()
        {
            // Arrange & Act
            string idleClip = FirstPersonKinematics.ResolveLocomotionAnimation(0.0f, 0.0f, 0.0f, 0.0f);
            string walkFwdClip = FirstPersonKinematics.ResolveLocomotionAnimation(0.0f, 1.0f, 0.0f, -4.0f);
            string walkBackClip = FirstPersonKinematics.ResolveLocomotionAnimation(0.0f, -1.0f, 0.0f, 4.0f);
            string strafeLeftClip = FirstPersonKinematics.ResolveLocomotionAnimation(-1.0f, 0.0f, -4.0f, 0.0f);
            string strafeRightClip = FirstPersonKinematics.ResolveLocomotionAnimation(1.0f, 0.0f, 4.0f, 0.0f);
            string diagFwdRightClip = FirstPersonKinematics.ResolveLocomotionAnimation(1.0f, 1.0f, 2.8f, -2.8f);
            string diagBackLeftClip = FirstPersonKinematics.ResolveLocomotionAnimation(-1.0f, -1.0f, -2.8f, 2.8f);
            string nonFiniteInputMoving = FirstPersonKinematics.ResolveLocomotionAnimation(float.NaN, 1.0f, 0.0f, -3.0f);

            // Assert
            Assert.AreEqual(FirstPersonKinematics.IdleAnimationName, idleClip);
            Assert.AreEqual(FirstPersonKinematics.WalkAnimationName, walkFwdClip);
            Assert.AreEqual(FirstPersonKinematics.WalkBackAnimationName, walkBackClip);
            Assert.AreEqual(FirstPersonKinematics.StrafeLeftAnimationName, strafeLeftClip);
            Assert.AreEqual(FirstPersonKinematics.StrafeRightAnimationName, strafeRightClip);
            Assert.AreEqual(FirstPersonKinematics.WalkAnimationName, diagFwdRightClip);
            Assert.AreEqual(FirstPersonKinematics.WalkBackAnimationName, diagBackLeftClip);
            Assert.AreEqual(FirstPersonKinematics.WalkAnimationName, nonFiniteInputMoving);
        }
        #endregion ResolveLocomotionAnimation_CardinalDiagonalAndIdleInputs_SelectsExpectedClip

        #region ResolveDefaultEyeHeight_FemaleAndMaleVariants_ReturnsCalibratedEyeHeights
        /// <summary>
        /// Verifies that <see cref="FirstPersonKinematics.ResolveDefaultEyeHeight"/> returns calibrated eye heights
        /// for <see cref="CharacterModelVariant.Female"/> and <see cref="CharacterModelVariant.Male"/>.
        /// </summary>
        [TestMethod]
        public void ResolveDefaultEyeHeight_FemaleAndMaleVariants_ReturnsCalibratedEyeHeights()
        {
            // Act
            float femaleEyeHeight = FirstPersonKinematics.ResolveDefaultEyeHeight(CharacterModelVariant.Female);
            float maleEyeHeight = FirstPersonKinematics.ResolveDefaultEyeHeight(CharacterModelVariant.Male);

            // Assert
            Assert.AreEqual(FirstPersonKinematics.DefaultFemaleEyeHeight, femaleEyeHeight, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(FirstPersonKinematics.DefaultMaleEyeHeight, maleEyeHeight, FirstPersonKinematicsTests.Tolerance);
            Assert.IsGreaterThan(femaleEyeHeight, maleEyeHeight);
        }
        #endregion ResolveDefaultEyeHeight_FemaleAndMaleVariants_ReturnsCalibratedEyeHeights

        #region GetCharacterRigProfile_FemaleMaleAndUnknown_ReturnsCalibratedDimensionsAndPaths
        /// <summary>
        /// Verifies that <see cref="FirstPersonKinematics.GetCharacterRigProfile"/> returns exact spatial bounds,
        /// node names, and resource paths for <see cref="CharacterModelVariant.Female"/> and <see cref="CharacterModelVariant.Male"/>,
        /// falling back safely to <c>Female</c> on undefined values.
        /// </summary>
        [TestMethod]
        public void GetCharacterRigProfile_FemaleMaleAndUnknown_ReturnsCalibratedDimensionsAndPaths()
        {
            // Act
            CharacterRigProfile female = FirstPersonKinematics.GetCharacterRigProfile(CharacterModelVariant.Female);
            CharacterRigProfile male = FirstPersonKinematics.GetCharacterRigProfile(CharacterModelVariant.Male);
            CharacterRigProfile unknown = FirstPersonKinematics.GetCharacterRigProfile((CharacterModelVariant)99);

            // Assert Female
            Assert.AreEqual(CharacterModelVariant.Female, female.Variant);
            Assert.AreEqual("Female", female.DisplayName);
            Assert.AreEqual("res://assets/models/MdlFemaleBase.glb", female.ModelResourcePath);
            Assert.AreEqual("MdlFemaleBase", female.NodeName);
            Assert.AreEqual(1.70f, female.CrownHeightMeters, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.57f, female.EyeHeightMeters, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.70f, female.StandingCapsuleHeightMeters, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.85f, female.CapsuleCenterYMeters, FirstPersonKinematicsTests.Tolerance);

            // Assert Male
            Assert.AreEqual(CharacterModelVariant.Male, male.Variant);
            Assert.AreEqual("Male", male.DisplayName);
            Assert.AreEqual("res://assets/models/MdlMaleBase.glb", male.ModelResourcePath);
            Assert.AreEqual("MdlMaleBase", male.NodeName);
            Assert.AreEqual(1.85f, male.CrownHeightMeters, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.72f, male.EyeHeightMeters, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.85f, male.StandingCapsuleHeightMeters, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.925f, male.CapsuleCenterYMeters, FirstPersonKinematicsTests.Tolerance);

            // Assert Unknown fallback
            Assert.AreEqual(CharacterModelVariant.Female, unknown.Variant);
            Assert.AreEqual("Female", unknown.DisplayName);
        }
        #endregion GetCharacterRigProfile_FemaleMaleAndUnknown_ReturnsCalibratedDimensionsAndPaths

        #region CycleAndTryParseCharacterVariant_ValidMixedCaseWhitespaceAndInvalid_BehavesDeterministically
        /// <summary>
        /// Verifies <see cref="FirstPersonKinematics.CycleCharacterVariant"/> and
        /// <see cref="FirstPersonKinematics.TryParseCharacterVariant"/> across valid, mixed-case, whitespace, and invalid inputs.
        /// </summary>
        [TestMethod]
        public void CycleAndTryParseCharacterVariant_ValidMixedCaseWhitespaceAndInvalid_BehavesDeterministically()
        {
            // Act & Assert Cycling
            Assert.AreEqual(CharacterModelVariant.Male, FirstPersonKinematics.CycleCharacterVariant(CharacterModelVariant.Female));
            Assert.AreEqual(CharacterModelVariant.Female, FirstPersonKinematics.CycleCharacterVariant(CharacterModelVariant.Male));
            Assert.AreEqual(CharacterModelVariant.Male, FirstPersonKinematics.CycleCharacterVariant((CharacterModelVariant)42));

            // Act & Assert Parsing
            Assert.IsTrue(FirstPersonKinematics.TryParseCharacterVariant("Female", out CharacterModelVariant parsedFemale));
            Assert.AreEqual(CharacterModelVariant.Female, parsedFemale);

            Assert.IsTrue(FirstPersonKinematics.TryParseCharacterVariant("Male", out CharacterModelVariant parsedMale));
            Assert.AreEqual(CharacterModelVariant.Male, parsedMale);

            Assert.IsTrue(FirstPersonKinematics.TryParseCharacterVariant("  mAlE \t", out CharacterModelVariant parsedTrimmedMale));
            Assert.AreEqual(CharacterModelVariant.Male, parsedTrimmedMale);

            Assert.IsTrue(FirstPersonKinematics.TryParseCharacterVariant("FEMALE", out CharacterModelVariant parsedUpperFemale));
            Assert.AreEqual(CharacterModelVariant.Female, parsedUpperFemale);

            Assert.IsFalse(FirstPersonKinematics.TryParseCharacterVariant(null, out CharacterModelVariant fallbackNull));
            Assert.AreEqual(CharacterModelVariant.Female, fallbackNull);

            Assert.IsFalse(FirstPersonKinematics.TryParseCharacterVariant("   ", out CharacterModelVariant fallbackWhitespace));
            Assert.AreEqual(CharacterModelVariant.Female, fallbackWhitespace);

            Assert.IsFalse(FirstPersonKinematics.TryParseCharacterVariant("Cyborg", out CharacterModelVariant fallbackUnknown));
            Assert.AreEqual(CharacterModelVariant.Female, fallbackUnknown);
        }
        #endregion CycleAndTryParseCharacterVariant_ValidMixedCaseWhitespaceAndInvalid_BehavesDeterministically

        #region ComputeTransferredAnimationTime_ProportionalAndNonFiniteInputs_MapsAndClampsSafely
        /// <summary>
        /// Verifies proportional normalized gait phase mapping and <c>NaN</c>/<c>Infinity</c>/zero-length safety in
        /// <see cref="FirstPersonKinematics.ComputeTransferredAnimationTime"/>.
        /// </summary>
        [TestMethod]
        public void ComputeTransferredAnimationTime_ProportionalAndNonFiniteInputs_MapsAndClampsSafely()
        {
            // Act
            float midPhaseMapped = FirstPersonKinematics.ComputeTransferredAnimationTime(0.4f, 0.8f, 1.2f);
            float negativeClamped = FirstPersonKinematics.ComputeTransferredAnimationTime(-0.25f, 1.0f, 1.4f);
            float overshootClamped = FirstPersonKinematics.ComputeTransferredAnimationTime(2.5f, 1.0f, 1.4f);
            float zeroPrevLen = FirstPersonKinematics.ComputeTransferredAnimationTime(0.3f, 0.0f, 1.0f);
            float negativeNextLen = FirstPersonKinematics.ComputeTransferredAnimationTime(0.3f, 1.0f, -1.0f);
            float nanPos = FirstPersonKinematics.ComputeTransferredAnimationTime(float.NaN, 1.0f, 1.0f);
            float infPrevLen = FirstPersonKinematics.ComputeTransferredAnimationTime(0.5f, float.PositiveInfinity, 1.0f);
            float infNextLen = FirstPersonKinematics.ComputeTransferredAnimationTime(0.5f, 1.0f, float.NegativeInfinity);

            // Assert
            Assert.AreEqual(0.6f, midPhaseMapped, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.0f, negativeClamped, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.4f, overshootClamped, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.0f, zeroPrevLen, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.0f, negativeNextLen, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.0f, nanPos, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.0f, infPrevLen, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.0f, infNextLen, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion ComputeTransferredAnimationTime_ProportionalAndNonFiniteInputs_MapsAndClampsSafely

        #region ComputeVerticalVelocity_GroundedJumpImpulseAndGuards_BehavesDeterministically
        /// <summary>
        /// Verifies grounded jump impulse launch (<c>+4.2 m/s</c>) and rejection when airborne, disabled by feature flag,
        /// or blocked by overhead obstruction / ceiling contact.
        /// </summary>
        [TestMethod]
        public void ComputeVerticalVelocity_GroundedJumpImpulseAndGuards_BehavesDeterministically()
        {
            // Act
            float validJump = FirstPersonKinematics.ComputeVerticalVelocity(
                0.0f,
                true,
                false,
                true,
                true,
                false,
                1.0f / 60.0f);

            float groundedIdle = FirstPersonKinematics.ComputeVerticalVelocity(
                -1.2f,
                true,
                false,
                false,
                true,
                false,
                1.0f / 60.0f);

            float disabledFlagJump = FirstPersonKinematics.ComputeVerticalVelocity(
                0.0f,
                true,
                false,
                true,
                false,
                false,
                1.0f / 60.0f);

            float obstructedJump = FirstPersonKinematics.ComputeVerticalVelocity(
                0.0f,
                true,
                false,
                true,
                true,
                true,
                1.0f / 60.0f);

            float ceilingGroundedJump = FirstPersonKinematics.ComputeVerticalVelocity(
                0.0f,
                true,
                true,
                true,
                true,
                false,
                1.0f / 60.0f);

            float airborneDoubleJumpRejected = FirstPersonKinematics.ComputeVerticalVelocity(
                1.0f,
                false,
                false,
                true,
                true,
                false,
                0.1f);

            // Assert
            Assert.AreEqual(FirstPersonKinematics.DefaultJumpVelocity, validJump, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.0f, groundedIdle, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.0f, disabledFlagJump, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.0f, obstructedJump, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.0f, ceilingGroundedJump, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.0f - (FirstPersonKinematics.DefaultGravity * 0.1f), airborneDoubleJumpRejected, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion ComputeVerticalVelocity_GroundedJumpImpulseAndGuards_BehavesDeterministically

        #region ComputeVerticalVelocity_CeilingClampGravityAndMaxFallSpeed_ClampsSafely
        /// <summary>
        /// Verifies ceiling-hit upward velocity clamping, downward gravity integration, and <c>-25.0 m/s</c> terminal fall speed clamping.
        /// </summary>
        [TestMethod]
        public void ComputeVerticalVelocity_CeilingClampGravityAndMaxFallSpeed_ClampsSafely()
        {
            // Act
            float ceilingHitZeroDelta = FirstPersonKinematics.ComputeVerticalVelocity(
                3.5f,
                false,
                true,
                false,
                true,
                false,
                0.0f);

            float ceilingHitWithDelta = FirstPersonKinematics.ComputeVerticalVelocity(
                3.5f,
                false,
                true,
                false,
                true,
                false,
                0.1f);

            float ceilingWhileFalling = FirstPersonKinematics.ComputeVerticalVelocity(
                -2.0f,
                false,
                true,
                false,
                true,
                false,
                0.1f);

            float terminalFallClamped = FirstPersonKinematics.ComputeVerticalVelocity(
                -24.5f,
                false,
                false,
                false,
                true,
                false,
                0.5f);

            // Assert
            Assert.AreEqual(0.0f, ceilingHitZeroDelta, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(-0.98f, ceilingHitWithDelta, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(-2.98f, ceilingWhileFalling, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(-FirstPersonKinematics.DefaultMaxFallSpeed, terminalFallClamped, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion ComputeVerticalVelocity_CeilingClampGravityAndMaxFallSpeed_ClampsSafely

        #region ComputeVerticalVelocity_NonFiniteInputs_RecoversWithoutNaN
        /// <summary>
        /// Verifies that <see cref="FirstPersonKinematics.ComputeVerticalVelocity"/> sanitizes <c>NaN</c>, <c>Infinity</c>,
        /// and negative tuning inputs without propagating non-finite floats.
        /// </summary>
        [TestMethod]
        public void ComputeVerticalVelocity_NonFiniteInputs_RecoversWithoutNaN()
        {
            // Arrange
            float[] nonFiniteValues = new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity };

            foreach (float bad in nonFiniteValues)
            {
                // Act
                float badVy = FirstPersonKinematics.ComputeVerticalVelocity(bad, false, false, false, true, false, 0.05f);
                float badDelta = FirstPersonKinematics.ComputeVerticalVelocity(2.0f, false, false, false, true, false, bad);
                float badJump = FirstPersonKinematics.ComputeVerticalVelocity(0.0f, true, false, true, true, false, 0.016f, bad);
                float badGrav = FirstPersonKinematics.ComputeVerticalVelocity(2.0f, false, false, false, true, false, 0.1f, 4.2f, bad);
                float badMaxFall = FirstPersonKinematics.ComputeVerticalVelocity(-100.0f, false, false, false, true, false, 0.1f, 4.2f, 9.8f, bad);

                // Assert
                Assert.IsTrue(float.IsFinite(badVy));
                Assert.IsTrue(float.IsFinite(badDelta));
                Assert.IsTrue(float.IsFinite(badJump));
                Assert.IsTrue(float.IsFinite(badGrav));
                Assert.IsTrue(float.IsFinite(badMaxFall));
                Assert.AreEqual(FirstPersonKinematics.DefaultJumpVelocity, badJump, FirstPersonKinematicsTests.Tolerance);
                Assert.AreEqual(-FirstPersonKinematics.DefaultMaxFallSpeed, badMaxFall, FirstPersonKinematicsTests.Tolerance);
            }

            float negativeDelta = FirstPersonKinematics.ComputeVerticalVelocity(1.5f, false, false, false, true, false, -0.5f);
            Assert.AreEqual(1.5f, negativeDelta, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion ComputeVerticalVelocity_NonFiniteInputs_RecoversWithoutNaN

        #region UpdateStance_EndpointsHoldAndToggleModes_InterpolatesDeterministically
        /// <summary>
        /// Verifies exact standing (<c>CrouchBlend == 0.0f</c>), mid-blend (<c>0.5f</c>), and crouched (<c>1.0f</c>)
        /// spatial dimensions, hold-to-crouch transitions, toggle-crouch transitions, and feature-flag gating.
        /// </summary>
        [TestMethod]
        public void UpdateStance_EndpointsHoldAndToggleModes_InterpolatesDeterministically()
        {
            // Standing endpoint (blend 0.0)
            StanceState standing = FirstPersonKinematics.UpdateStance(
                false,
                0.0f,
                false,
                false,
                false,
                true,
                false,
                0.016f);

            Assert.IsFalse(standing.IsCrouched);
            Assert.AreEqual(0.0f, standing.CrouchBlend, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.70f, standing.CapsuleHeight, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.85f, standing.CapsuleCenterY, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.57f, standing.EyeHeight, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(-0.10f, standing.CameraForwardOffset, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(4.0f, standing.ActiveMoveSpeed, FirstPersonKinematicsTests.Tolerance);

            // Hold-to-crouch midpoint (0.05s * 10.0 1/s = 0.50 blend)
            StanceState midCrouch = FirstPersonKinematics.UpdateStance(
                false,
                0.0f,
                true,
                true,
                false,
                true,
                false,
                0.05f);

            Assert.IsTrue(midCrouch.IsCrouched);
            Assert.AreEqual(0.50f, midCrouch.CrouchBlend, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.425f, midCrouch.CapsuleHeight, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.7125f, midCrouch.CapsuleCenterY, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.295f, midCrouch.EyeHeight, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(-0.12f, midCrouch.CameraForwardOffset, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(3.0f, midCrouch.ActiveMoveSpeed, FirstPersonKinematicsTests.Tolerance);

            // Full crouched endpoint (blend 1.0)
            StanceState crouched = FirstPersonKinematics.UpdateStance(
                midCrouch.IsCrouched,
                midCrouch.CrouchBlend,
                true,
                false,
                false,
                true,
                false,
                0.10f);

            Assert.IsTrue(crouched.IsCrouched);
            Assert.AreEqual(1.0f, crouched.CrouchBlend, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.15f, crouched.CapsuleHeight, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.575f, crouched.CapsuleCenterY, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.02f, crouched.EyeHeight, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(-0.14f, crouched.CameraForwardOffset, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(2.0f, crouched.ActiveMoveSpeed, FirstPersonKinematicsTests.Tolerance);

            // Toggle mode: first press enters crouch, no-press holds crouch, second press exits crouch
            StanceState toggledOn = FirstPersonKinematics.UpdateStance(false, 0.0f, true, true, true, true, false, 0.20f);
            StanceState toggledHeld = FirstPersonKinematics.UpdateStance(toggledOn.IsCrouched, toggledOn.CrouchBlend, false, false, true, true, false, 0.05f);
            StanceState toggledOff = FirstPersonKinematics.UpdateStance(toggledHeld.IsCrouched, toggledHeld.CrouchBlend, true, true, true, true, false, 0.20f);

            Assert.IsTrue(toggledOn.IsCrouched);
            Assert.AreEqual(1.0f, toggledOn.CrouchBlend, FirstPersonKinematicsTests.Tolerance);
            Assert.IsTrue(toggledHeld.IsCrouched);
            Assert.AreEqual(1.0f, toggledHeld.CrouchBlend, FirstPersonKinematicsTests.Tolerance);
            Assert.IsFalse(toggledOff.IsCrouched);
            Assert.AreEqual(0.0f, toggledOff.CrouchBlend, FirstPersonKinematicsTests.Tolerance);

            // Disabled feature flag prevents entering crouch
            StanceState disabledCrouch = FirstPersonKinematics.UpdateStance(false, 0.0f, true, true, false, false, false, 0.20f);
            Assert.IsFalse(disabledCrouch.IsCrouched);
            Assert.AreEqual(0.0f, disabledCrouch.CrouchBlend, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion UpdateStance_EndpointsHoldAndToggleModes_InterpolatesDeterministically

        #region UpdateStance_CeilingObstructionAndNonFiniteInputs_EnforcesStandUpLockAndFiniteOutputs
        /// <summary>
        /// Verifies overhead obstruction stand-up locking after releasing crouch and safe recovery across
        /// <c>NaN</c>, <c>Infinity</c>, and negative <c>deltaSeconds</c>.
        /// </summary>
        [TestMethod]
        public void UpdateStance_CeilingObstructionAndNonFiniteInputs_EnforcesStandUpLockAndFiniteOutputs()
        {
            // Releasing crouch while obstructed keeps IsCrouched == true and drives blend to 1.0f
            StanceState lockedUnderCeiling = FirstPersonKinematics.UpdateStance(
                true,
                0.8f,
                false,
                false,
                false,
                true,
                true,
                0.05f);

            Assert.IsTrue(lockedUnderCeiling.IsCrouched);
            Assert.AreEqual(1.0f, lockedUnderCeiling.CrouchBlend, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.15f, lockedUnderCeiling.CapsuleHeight, FirstPersonKinematicsTests.Tolerance);

            // Clearing ceiling obstruction allows automatic stand-up
            StanceState clearedCeiling = FirstPersonKinematics.UpdateStance(
                lockedUnderCeiling.IsCrouched,
                lockedUnderCeiling.CrouchBlend,
                false,
                false,
                false,
                true,
                false,
                0.20f);

            Assert.IsFalse(clearedCeiling.IsCrouched);
            Assert.AreEqual(0.0f, clearedCeiling.CrouchBlend, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.70f, clearedCeiling.CapsuleHeight, FirstPersonKinematicsTests.Tolerance);

            // Standing character is not involuntarily crouched by overhead flag when not crouched
            StanceState standingNotForced = FirstPersonKinematics.UpdateStance(
                false,
                0.0f,
                false,
                false,
                false,
                true,
                true,
                0.05f);

            Assert.IsFalse(standingNotForced.IsCrouched);
            Assert.AreEqual(0.0f, standingNotForced.CrouchBlend, FirstPersonKinematicsTests.Tolerance);

            // Non-finite and negative delta sanitization
            float[] badFloats = new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            foreach (float bad in badFloats)
            {
                StanceState sanitized = FirstPersonKinematics.UpdateStance(
                    true,
                    bad,
                    true,
                    false,
                    false,
                    true,
                    false,
                    bad,
                    bad,
                    bad,
                    bad,
                    bad,
                    bad,
                    bad,
                    bad,
                    bad,
                    bad);

                Assert.IsTrue(float.IsFinite(sanitized.CrouchBlend));
                Assert.IsTrue(float.IsFinite(sanitized.CapsuleHeight));
                Assert.IsTrue(float.IsFinite(sanitized.CapsuleCenterY));
                Assert.IsTrue(float.IsFinite(sanitized.EyeHeight));
                Assert.IsTrue(float.IsFinite(sanitized.CameraForwardOffset));
                Assert.IsTrue(float.IsFinite(sanitized.ActiveMoveSpeed));
                Assert.AreEqual(1.15f, sanitized.CapsuleHeight, FirstPersonKinematicsTests.Tolerance);
            }

            StanceState negativeDelta = FirstPersonKinematics.UpdateStance(true, 0.4f, true, false, false, true, false, -1.0f);
            Assert.AreEqual(0.4f, negativeDelta.CrouchBlend, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion UpdateStance_CeilingObstructionAndNonFiniteInputs_EnforcesStandUpLockAndFiniteOutputs

        #region SelectLocomotionAnimation_AllEightBooleanCombinations_MatchesTruthTable
        /// <summary>
        /// Verifies <see cref="FirstPersonKinematics.SelectLocomotionAnimation"/> across all 8 boolean combinations
        /// of <c>(isOnFloor, isCrouched, isMoving)</c> and directional fallback via
        /// <see cref="FirstPersonKinematics.ResolveStanceLocomotionAnimation(bool, bool, float, float, float, float)"/>.
        /// </summary>
        [TestMethod]
        public void SelectLocomotionAnimation_AllEightBooleanCombinations_MatchesTruthTable()
        {
            // Airborne (4 combinations -> all Jump)
            Assert.AreEqual("Jump", FirstPersonKinematics.SelectLocomotionAnimation(false, false, false));
            Assert.AreEqual("Jump", FirstPersonKinematics.SelectLocomotionAnimation(false, false, true));
            Assert.AreEqual("Jump", FirstPersonKinematics.SelectLocomotionAnimation(false, true, false));
            Assert.AreEqual("Jump", FirstPersonKinematics.SelectLocomotionAnimation(false, true, true));

            // Grounded & crouched (2 combinations -> CrouchIdle / CrouchWalk)
            Assert.AreEqual("CrouchIdle", FirstPersonKinematics.SelectLocomotionAnimation(true, true, false));
            Assert.AreEqual("CrouchWalk", FirstPersonKinematics.SelectLocomotionAnimation(true, true, true));

            // Grounded & standing (2 combinations -> Idle / Walk)
            Assert.AreEqual("Idle", FirstPersonKinematics.SelectLocomotionAnimation(true, false, false));
            Assert.AreEqual("Walk", FirstPersonKinematics.SelectLocomotionAnimation(true, false, true));

            // Stance + directional resolution
            Assert.AreEqual("Jump", FirstPersonKinematics.ResolveStanceLocomotionAnimation(false, false, 0.0f, 1.0f, 0.0f, -4.0f));
            Assert.AreEqual("CrouchIdle", FirstPersonKinematics.ResolveStanceLocomotionAnimation(true, true, 0.0f, 0.0f, 0.0f, 0.0f));
            Assert.AreEqual("CrouchWalk", FirstPersonKinematics.ResolveStanceLocomotionAnimation(true, true, -1.0f, 0.0f, -2.0f, 0.0f));
            Assert.AreEqual("StrafeLeft", FirstPersonKinematics.ResolveStanceLocomotionAnimation(true, false, -1.0f, 0.0f, -4.0f, 0.0f));
            Assert.AreEqual("WalkBack", FirstPersonKinematics.ResolveStanceLocomotionAnimation(true, false, 0.0f, -1.0f, 0.0f, 4.0f));
        }
        #endregion SelectLocomotionAnimation_AllEightBooleanCombinations_MatchesTruthTable

        #region CanSprintInDirection_PureForwardVsDiagonalLateralBackwardAndNonFinite_EnforcesThreshold
        /// <summary>
        /// Verifies that <see cref="FirstPersonKinematics.CanSprintInDirection"/> admits pure-forward input (<c>normForward &gt;= 0.95f</c>)
        /// while rejecting diagonals (<c>0.7071f</c>), pure strafes, backward motion, stationary input, and non-finite axes.
        /// </summary>
        [TestMethod]
        public void CanSprintInDirection_PureForwardVsDiagonalLateralBackwardAndNonFinite_EnforcesThreshold()
        {
            // Pure forward (W / Up)
            Assert.IsTrue(FirstPersonKinematics.CanSprintInDirection(0.0f, 1.0f));
            Assert.IsTrue(FirstPersonKinematics.CanSprintInDirection(0.20f, 1.0f));
            Assert.IsTrue(FirstPersonKinematics.CanSprintInDirection(0.0f, float.MaxValue));

            // Forward diagonals (W+A, W+D -> normForward ~ 0.7071 < 0.95)
            Assert.IsFalse(FirstPersonKinematics.CanSprintInDirection(-1.0f, 1.0f));
            Assert.IsFalse(FirstPersonKinematics.CanSprintInDirection(1.0f, 1.0f));
            Assert.IsFalse(FirstPersonKinematics.CanSprintInDirection(float.MaxValue, float.MaxValue));

            // Stationary, pure lateral strafe (A, D), backward (S), and backward diagonals (S+A, S+D)
            Assert.IsFalse(FirstPersonKinematics.CanSprintInDirection(0.0f, 0.0f));
            Assert.IsFalse(FirstPersonKinematics.CanSprintInDirection(-1.0f, 0.0f));
            Assert.IsFalse(FirstPersonKinematics.CanSprintInDirection(1.0f, 0.0f));
            Assert.IsFalse(FirstPersonKinematics.CanSprintInDirection(0.0f, -1.0f));
            Assert.IsFalse(FirstPersonKinematics.CanSprintInDirection(-1.0f, -1.0f));
            Assert.IsFalse(FirstPersonKinematics.CanSprintInDirection(1.0f, -1.0f));

            // Non-finite inputs
            Assert.IsFalse(FirstPersonKinematics.CanSprintInDirection(float.NaN, 1.0f));
            Assert.IsFalse(FirstPersonKinematics.CanSprintInDirection(0.0f, float.NaN));
            Assert.IsFalse(FirstPersonKinematics.CanSprintInDirection(float.PositiveInfinity, 1.0f));
            Assert.IsFalse(FirstPersonKinematics.CanSprintInDirection(0.0f, float.PositiveInfinity));
            Assert.IsTrue(FirstPersonKinematics.CanSprintInDirection(0.0f, 1.0f, float.NaN));
        }
        #endregion CanSprintInDirection_PureForwardVsDiagonalLateralBackwardAndNonFinite_EnforcesThreshold

        #region UpdateSprint_PureForwardAndVelocityMagnitude_ReachesExactSprintAndWalkSpeeds
        /// <summary>
        /// Verifies pure-forward sprint acceleration to <c>6.5 m/s</c> (<c>FOV 84.0</c>, <c>ForwardZ -0.12</c>, <c>Eye 1.555</c>),
        /// diagonal/lateral/backward rejection back to <c>4.0 m/s</c> (<c>FOV 80.0</c>), and exact planar velocity magnitudes.
        /// </summary>
        [TestMethod]
        public void UpdateSprint_PureForwardAndVelocityMagnitude_ReachesExactSprintAndWalkSpeeds()
        {
            // Exact resting walk endpoint (SprintBlend == 0.0f)
            SprintState atRest = FirstPersonKinematics.UpdateSprint(
                false,
                false,
                0.0f,
                false,
                false,
                false,
                true,
                true,
                true,
                false,
                0.0f,
                false,
                false,
                false,
                false,
                0.0f,
                1.0f,
                0.016f);

            Assert.IsFalse(atRest.IsSprinting);
            Assert.AreEqual(0.0f, atRest.SprintBlend, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(4.0f, atRest.ActiveMoveSpeed, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.57f, atRest.EyeHeight, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(-0.10f, atRest.CameraForwardOffset, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(80.0f, atRest.CameraFovDegrees, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.0f, atRest.AnimationSpeedScale, FirstPersonKinematicsTests.Tolerance);

            // Midpoint blend (0.05s * 10.0 1/s = 0.50f)
            SprintState midSprint = FirstPersonKinematics.UpdateSprint(
                false,
                false,
                0.0f,
                true,
                true,
                false,
                true,
                true,
                true,
                false,
                0.0f,
                false,
                false,
                false,
                false,
                0.0f,
                1.0f,
                0.05f);

            Assert.IsTrue(midSprint.IsSprinting);
            Assert.AreEqual(0.50f, midSprint.SprintBlend, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(5.25f, midSprint.ActiveMoveSpeed, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(82.0f, midSprint.CameraFovDegrees, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(-0.11f, midSprint.CameraForwardOffset, FirstPersonKinematicsTests.Tolerance);

            // Exact full sprint endpoint (SprintBlend == 1.0f)
            SprintState fullSprint = FirstPersonKinematics.UpdateSprint(
                midSprint.IsSprinting,
                false,
                midSprint.SprintBlend,
                true,
                false,
                false,
                true,
                true,
                true,
                false,
                0.0f,
                false,
                false,
                false,
                false,
                0.0f,
                1.0f,
                0.10f,
                true,
                6.5f);

            Assert.IsTrue(fullSprint.IsSprinting);
            Assert.AreEqual(1.0f, fullSprint.SprintBlend, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(6.5f, fullSprint.ActiveMoveSpeed, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.555f, fullSprint.EyeHeight, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(-0.12f, fullSprint.CameraForwardOffset, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(84.0f, fullSprint.CameraFovDegrees, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.0f, fullSprint.AnimationSpeedScale, FirstPersonKinematicsTests.Tolerance);

            HorizontalVelocity sprintVel = FirstPersonKinematics.ComputeHorizontalVelocity(0.0f, 0.0f, 1.0f, fullSprint.ActiveMoveSpeed);
            float sprintMag = MathF.Sqrt((sprintVel.X * sprintVel.X) + (sprintVel.Z * sprintVel.Z));
            Assert.AreEqual(6.5f, sprintMag, FirstPersonKinematicsTests.Tolerance);

            // Adding diagonal strafe (W+D) disengages sprint and returns to exact 4.0 m/s diagonal walk
            SprintState diagonalDisengaged = FirstPersonKinematics.UpdateSprint(
                fullSprint.IsSprinting,
                false,
                fullSprint.SprintBlend,
                true,
                false,
                false,
                true,
                true,
                true,
                false,
                0.0f,
                false,
                false,
                false,
                false,
                1.0f,
                1.0f,
                0.20f);

            Assert.IsFalse(diagonalDisengaged.IsSprinting);
            Assert.AreEqual(0.0f, diagonalDisengaged.SprintBlend, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(4.0f, diagonalDisengaged.ActiveMoveSpeed, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(80.0f, diagonalDisengaged.CameraFovDegrees, FirstPersonKinematicsTests.Tolerance);

            HorizontalVelocity diagVel = FirstPersonKinematics.ComputeHorizontalVelocity(0.35f, 1.0f, 1.0f, diagonalDisengaged.ActiveMoveSpeed);
            float diagMag = MathF.Sqrt((diagVel.X * diagVel.X) + (diagVel.Z * diagVel.Z));
            Assert.AreEqual(4.0f, diagMag, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion UpdateSprint_PureForwardAndVelocityMagnitude_ReachesExactSprintAndWalkSpeeds

        #region UpdateSprint_HoldVsToggleLifecycleAndFocusLoss_ManagesLatchDeterministically
        /// <summary>
        /// Verifies Hold-to-Sprint key-release decay and Toggle-Sprint rising-edge latch, second-press unlatch,
        /// and automatic latch reset when forward input stops, crouch engages, or cursor capture is lost.
        /// </summary>
        [TestMethod]
        public void UpdateSprint_HoldVsToggleLifecycleAndFocusLoss_ManagesLatchDeterministically()
        {
            // Hold-to-sprint disengages immediately upon releasing Shift
            SprintState holdActive = FirstPersonKinematics.UpdateSprint(
                false, false, 0.0f, true, true, false, true, true, true, false, 0.0f, false, false, false, false, 0.0f, 1.0f, 0.20f);
            SprintState holdReleased = FirstPersonKinematics.UpdateSprint(
                holdActive.IsSprinting, holdActive.IsSprintLatched, holdActive.SprintBlend, false, false, false, true, true, true, false, 0.0f, false, false, false, false, 0.0f, 1.0f, 0.20f);

            Assert.IsTrue(holdActive.IsSprinting);
            Assert.IsFalse(holdReleased.IsSprinting);
            Assert.AreEqual(0.0f, holdReleased.SprintBlend, FirstPersonKinematicsTests.Tolerance);

            // Toggle-sprint: first rising edge latches on, stays active after Shift release, second rising edge toggles off
            SprintState toggleOn = FirstPersonKinematics.UpdateSprint(
                false, false, 0.0f, true, true, true, true, true, true, false, 0.0f, false, false, false, false, 0.0f, 1.0f, 0.20f);
            SprintState toggleSustained = FirstPersonKinematics.UpdateSprint(
                toggleOn.IsSprinting, toggleOn.IsSprintLatched, toggleOn.SprintBlend, false, false, true, true, true, true, false, 0.0f, false, false, false, false, 0.0f, 1.0f, 0.05f);
            SprintState toggleOff = FirstPersonKinematics.UpdateSprint(
                toggleSustained.IsSprinting, toggleSustained.IsSprintLatched, toggleSustained.SprintBlend, true, true, true, true, true, true, false, 0.0f, false, false, false, false, 0.0f, 1.0f, 0.20f);

            Assert.IsTrue(toggleOn.IsSprinting);
            Assert.IsTrue(toggleOn.IsSprintLatched);
            Assert.IsTrue(toggleSustained.IsSprinting);
            Assert.IsTrue(toggleSustained.IsSprintLatched);
            Assert.IsFalse(toggleOff.IsSprinting);
            Assert.IsFalse(toggleOff.IsSprintLatched);

            // Auto-cancel toggle latch when forward input stops, crouch engages, or capture is lost
            SprintState cancelledByStop = FirstPersonKinematics.UpdateSprint(
                true, true, 1.0f, false, false, true, true, true, true, false, 0.0f, false, false, false, false, 0.0f, 0.0f, 0.20f);
            SprintState cancelledByCrouch = FirstPersonKinematics.UpdateSprint(
                true, true, 1.0f, false, false, true, true, true, true, true, 1.0f, true, true, false, false, 0.0f, 1.0f, 0.20f);
            SprintState cancelledByFocusLoss = FirstPersonKinematics.UpdateSprint(
                true, true, 1.0f, false, false, true, true, false, true, false, 0.0f, false, false, false, false, 0.0f, 1.0f, 0.20f);

            Assert.IsFalse(cancelledByStop.IsSprintLatched);
            Assert.IsFalse(cancelledByCrouch.IsSprintLatched);
            Assert.IsFalse(cancelledByFocusLoss.IsSprintLatched);
        }
        #endregion UpdateSprint_HoldVsToggleLifecycleAndFocusLoss_ManagesLatchDeterministically

        #region UpdateSprint_StanceCeilingAirborneWallStopAndNonFinite_EnforcesAllSafetyInvariants
        /// <summary>
        /// Verifies hold-crouch priority (<c>2.0 m/s</c>), toggle-crouch auto-stand only when unobstructed,
        /// ceiling obstruction sprint lockout, disabled feature toggle clamping, airborne sprint-jump momentum conservation,
        /// wall-stop FOV recovery, and <c>NaN</c>/<c>Infinity</c> parameter sanitization.
        /// </summary>
        [TestMethod]
        public void UpdateSprint_StanceCeilingAirborneWallStopAndNonFinite_EnforcesAllSafetyInvariants()
        {
            // Hold-crouch overrides sprint -> 2.0 m/s, FOV 80.0
            SprintState holdCrouchOverride = FirstPersonKinematics.UpdateSprint(
                true, false, 1.0f, true, false, false, true, true, true, true, 1.0f, true, false, false, false, 0.0f, 1.0f, 0.20f);

            Assert.IsFalse(holdCrouchOverride.IsSprinting);
            Assert.IsFalse(holdCrouchOverride.ShouldCancelToggleCrouch);
            Assert.AreEqual(2.0f, holdCrouchOverride.ActiveMoveSpeed, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(80.0f, holdCrouchOverride.CameraFovDegrees, FirstPersonKinematicsTests.Tolerance);

            // ToggleCrouch with clear headroom requests automatic stand-up
            SprintState toggleCrouchOpen = FirstPersonKinematics.UpdateSprint(
                false, false, 0.0f, true, true, false, true, true, true, true, 1.0f, false, false, true, false, 0.0f, 1.0f, 0.016f);
            Assert.IsTrue(toggleCrouchOpen.ShouldCancelToggleCrouch);

            // ToggleCrouch under BlockCrouchLintel (hasCeilingObstruction == true) stays locked at 2.0 m/s
            SprintState toggleCrouchObstructed = FirstPersonKinematics.UpdateSprint(
                false, false, 0.0f, true, true, false, true, true, true, true, 1.0f, false, false, true, true, 0.0f, 1.0f, 0.20f);
            Assert.IsFalse(toggleCrouchObstructed.ShouldCancelToggleCrouch);
            Assert.IsFalse(toggleCrouchObstructed.IsSprinting);
            Assert.AreEqual(2.0f, toggleCrouchObstructed.ActiveMoveSpeed, FirstPersonKinematicsTests.Tolerance);

            // Disabled feature flag clamps SprintBlend to 0.0f
            SprintState featureDisabled = FirstPersonKinematics.UpdateSprint(
                true, true, 1.0f, true, false, false, false, true, true, false, 0.0f, false, false, false, false, 0.0f, 1.0f, 0.20f);
            Assert.IsFalse(featureDisabled.IsSprinting);
            Assert.AreEqual(0.0f, featureDisabled.SprintBlend, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(4.0f, featureDisabled.ActiveMoveSpeed, FirstPersonKinematicsTests.Tolerance);

            // Airborne sprint-jump preserves 6.5 m/s while Shift + W remain held, then decays if released mid-air
            SprintState airborneSprintJump = FirstPersonKinematics.UpdateSprint(
                true, false, 1.0f, true, false, false, true, true, false, false, 0.0f, false, false, false, false, 0.0f, 1.0f, 0.05f);
            SprintState airborneReleased = FirstPersonKinematics.UpdateSprint(
                airborneSprintJump.IsSprinting, false, airborneSprintJump.SprintBlend, false, false, false, true, true, false, false, 0.0f, false, false, false, false, 0.0f, 1.0f, 0.20f);

            Assert.IsTrue(airborneSprintJump.IsSprinting);
            Assert.AreEqual(6.5f, airborneSprintJump.ActiveMoveSpeed, FirstPersonKinematicsTests.Tolerance);
            Assert.IsFalse(airborneReleased.IsSprinting);
            Assert.AreEqual(4.0f, airborneReleased.ActiveMoveSpeed, FirstPersonKinematicsTests.Tolerance);

            // Head-on wall stop (isActuallyMoving == false) settles FOV back to 80.0
            SprintState wallStopped = FirstPersonKinematics.UpdateSprint(
                true, false, 1.0f, true, false, false, true, true, true, false, 0.0f, false, false, false, false, 0.0f, 1.0f, 0.20f, false);
            Assert.IsFalse(wallStopped.IsSprinting);
            Assert.AreEqual(0.0f, wallStopped.SprintBlend, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(80.0f, wallStopped.CameraFovDegrees, FirstPersonKinematicsTests.Tolerance);

            // Non-finite and negative delta sanitization across all float parameters
            float[] badFloats = new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            foreach (float bad in badFloats)
            {
                SprintState sanitized = FirstPersonKinematics.UpdateSprint(
                    true,
                    false,
                    bad,
                    true,
                    false,
                    false,
                    true,
                    true,
                    true,
                    false,
                    bad,
                    false,
                    false,
                    false,
                    false,
                    0.0f,
                    1.0f,
                    bad,
                    true,
                    bad,
                    bad,
                    bad,
                    bad,
                    bad,
                    bad,
                    bad,
                    bad,
                    bad,
                    bad,
                    bad,
                    bad,
                    bad,
                    bad);

                Assert.IsTrue(float.IsFinite(sanitized.SprintBlend));
                Assert.IsTrue(float.IsFinite(sanitized.ActiveMoveSpeed));
                Assert.IsTrue(float.IsFinite(sanitized.EyeHeight));
                Assert.IsTrue(float.IsFinite(sanitized.CameraForwardOffset));
                Assert.IsTrue(float.IsFinite(sanitized.CameraFovDegrees));
                Assert.IsTrue(float.IsFinite(sanitized.AnimationSpeedScale));
                Assert.IsGreaterThanOrEqualTo(FirstPersonKinematics.MinAllowedFovDegrees, sanitized.CameraFovDegrees);
                Assert.IsLessThanOrEqualTo(FirstPersonKinematics.MaxAllowedFovDegrees, sanitized.CameraFovDegrees);
            }

            SprintState negativeDelta = FirstPersonKinematics.UpdateSprint(
                true, false, 0.4f, true, false, false, true, true, true, false, 0.0f, false, false, false, false, 0.0f, 1.0f, -1.0f);
            Assert.AreEqual(0.4f, negativeDelta.SprintBlend, FirstPersonKinematicsTests.Tolerance);
        }
        #endregion UpdateSprint_StanceCeilingAirborneWallStopAndNonFinite_EnforcesAllSafetyInvariants

        #region ResolveStanceLocomotionAnimationAndSpeedScale_SprintStates_SelectsRunJumpCrouchAndClampsScale
        /// <summary>
        /// Verifies that <see cref="FirstPersonKinematics.ResolveStanceLocomotionAnimation(bool, bool, float, float, float, float, bool)"/>
        /// selects <c>"Run"</c> only when grounded, uncrouched, moving, and pure-forward sprinting,
        /// while <see cref="FirstPersonKinematics.ComputeAnimationSpeedScale"/> clamps <c>"Run"</c> scale to <c>[0.85f, 1.15f]</c>.
        /// </summary>
        [TestMethod]
        public void ResolveStanceLocomotionAnimationAndSpeedScale_SprintStates_SelectsRunJumpCrouchAndClampsScale()
        {
            Assert.AreEqual("Run", FirstPersonKinematics.ResolveStanceLocomotionAnimation(true, false, 0.0f, 1.0f, 0.0f, -6.5f, true));
            Assert.AreEqual("Walk", FirstPersonKinematics.ResolveStanceLocomotionAnimation(true, false, 0.0f, 1.0f, 0.0f, -4.0f, false));
            Assert.AreEqual("Walk", FirstPersonKinematics.ResolveStanceLocomotionAnimation(true, false, 1.0f, 1.0f, 2.8f, -2.8f, true));
            Assert.AreEqual("Idle", FirstPersonKinematics.ResolveStanceLocomotionAnimation(true, false, 0.0f, 1.0f, 0.0f, 0.0f, true));
            Assert.AreEqual("Jump", FirstPersonKinematics.ResolveStanceLocomotionAnimation(false, false, 0.0f, 1.0f, 0.0f, -6.5f, true));
            Assert.AreEqual("CrouchWalk", FirstPersonKinematics.ResolveStanceLocomotionAnimation(true, true, 0.0f, 1.0f, 0.0f, -2.0f, true));

            Assert.AreEqual(1.0f, FirstPersonKinematics.ComputeAnimationSpeedScale("Run", 0.0f, -6.5f, 6.5f), FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.85f, FirstPersonKinematics.ComputeAnimationSpeedScale("Run", 0.0f, -4.5f, 6.5f), FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.15f, FirstPersonKinematics.ComputeAnimationSpeedScale("Run", 0.0f, -9.0f, 6.5f), FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.85f, FirstPersonKinematics.ComputeAnimationSpeedScale("Run", float.NaN, -6.5f, float.NaN), FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.0f, FirstPersonKinematics.ComputeAnimationSpeedScale("Walk", 0.0f, -4.0f, 6.5f), FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(1.0f, FirstPersonKinematics.ComputeAnimationSpeedScale("Jump", 0.0f, -6.5f, 6.5f), FirstPersonKinematicsTests.Tolerance);
        }
        #endregion ResolveStanceLocomotionAnimationAndSpeedScale_SprintStates_SelectsRunJumpCrouchAndClampsScale

        #region UpdateLookAngles_InvertYOverloadAndCapsuleRadius_BehavesDeterministically
        /// <summary>
        /// Verifies the 8-parameter <see cref="FirstPersonKinematics.UpdateLookAngles(float, float, float, float, float, bool, float, float)"/>
        /// overload with <c>invertY</c> enabled/disabled and verifies <see cref="FirstPersonKinematics.DefaultCapsuleRadiusMeters"/>.
        /// </summary>
        [TestMethod]
        public void UpdateLookAngles_InvertYOverloadAndCapsuleRadius_BehavesDeterministically()
        {
            // Arrange
            float sensitivity = FirstPersonKinematics.DefaultMouseSensitivity;
            float deltaX = 100.0f;
            float deltaY = 80.0f;

            // Act
            LookAngles standardLook = FirstPersonKinematics.UpdateLookAngles(
                0.0f,
                0.0f,
                deltaX,
                deltaY,
                sensitivity,
                false);
            LookAngles invertedLook = FirstPersonKinematics.UpdateLookAngles(
                0.0f,
                0.0f,
                deltaX,
                deltaY,
                sensitivity,
                true);
            LookAngles nonFiniteInverted = FirstPersonKinematics.UpdateLookAngles(
                0.0f,
                0.1f,
                float.NaN,
                float.PositiveInfinity,
                sensitivity,
                true);

            // Assert
            Assert.AreEqual(standardLook.YawRadians, invertedLook.YawRadians, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(-0.20f, standardLook.PitchRadians, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(0.20f, invertedLook.PitchRadians, FirstPersonKinematicsTests.Tolerance);
            Assert.IsTrue(float.IsFinite(nonFiniteInverted.YawRadians));
            Assert.IsTrue(float.IsFinite(nonFiniteInverted.PitchRadians));
            Assert.AreEqual(0.1f, nonFiniteInverted.PitchRadians, FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(
                FirstPersonKinematics.DefaultCapsuleRadiusMeters,
                CharacterCatalog.FemaleProfile.CapsuleRadiusMeters,
                FirstPersonKinematicsTests.Tolerance);
            Assert.AreEqual(
                FirstPersonKinematics.DefaultCapsuleRadiusMeters,
                CharacterCatalog.MaleProfile.CapsuleRadiusMeters,
                FirstPersonKinematicsTests.Tolerance);
        }
        #endregion UpdateLookAngles_InvertYOverloadAndCapsuleRadius_BehavesDeterministically

        #endregion Methods
    }
}
