#nullable enable
using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Scripts.Core;

namespace Runtime.Tests
{
    /// <summary>
    /// Unit tests verifying sensitivity clamping, pitch inversion, effective radians-per-pixel math,
    /// and CLI automation flag detection in <see cref="PlayerSettingsModel"/>.
    /// </summary>
    [TestClass]
    [TestCategory("Unit")]
    public class PlayerSettingsModelTests
    {
        #region Properties

        /// <summary>
        /// Floating-point comparison tolerance for settings assertions.
        /// </summary>
        private const float Tolerance = 1e-5f;

        #endregion Properties

        #region Construction

        #region PlayerSettingsModelTests
        /// <summary>
        /// Initializes a new instance of the <see cref="PlayerSettingsModelTests"/> class.
        /// </summary>
        public PlayerSettingsModelTests()
        {
        }
        #endregion PlayerSettingsModelTests

        #endregion Construction

        #region Methods

        #region ClampMouseSensitivity_BoundsAndNonFiniteInputs_ClampsAndFallsBackToDefault
        /// <summary>
        /// Verifies that <see cref="PlayerSettingsModel.ClampMouseSensitivity"/> clamps finite inputs
        /// strictly to <c>[0.20f, 3.00f]</c> and falls back to <c>1.00f</c> on <c>NaN</c> and infinity.
        /// </summary>
        [TestMethod]
        public void ClampMouseSensitivity_BoundsAndNonFiniteInputs_ClampsAndFallsBackToDefault()
        {
            // Act & Assert boundary clamping
            Assert.AreEqual(0.20f, PlayerSettingsModel.ClampMouseSensitivity(-10.0f), PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(0.20f, PlayerSettingsModel.ClampMouseSensitivity(0.05f), PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(0.20f, PlayerSettingsModel.ClampMouseSensitivity(0.20f), PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(1.35f, PlayerSettingsModel.ClampMouseSensitivity(1.35f), PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(3.00f, PlayerSettingsModel.ClampMouseSensitivity(3.00f), PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(3.00f, PlayerSettingsModel.ClampMouseSensitivity(99.0f), PlayerSettingsModelTests.Tolerance);

            // Non-finite fallback to 1.00f
            Assert.AreEqual(1.00f, PlayerSettingsModel.ClampMouseSensitivity(float.NaN), PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(1.00f, PlayerSettingsModel.ClampMouseSensitivity(float.PositiveInfinity), PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(1.00f, PlayerSettingsModel.ClampMouseSensitivity(float.NegativeInfinity), PlayerSettingsModelTests.Tolerance);

            // Instance construction & setters
            PlayerSettingsModel model = new PlayerSettingsModel(float.NaN, true, true, false, "   ");
            Assert.AreEqual(1.00f, model.MouseSensitivityMultiplier, PlayerSettingsModelTests.Tolerance);
            Assert.IsTrue(model.InvertYAxis);
            Assert.IsTrue(model.IsFullscreen);
            Assert.IsFalse(model.ShowControlsHintOnStartup);
            Assert.AreEqual("Female", model.ActiveCharacterProfileId);

            Assert.AreEqual(0.20f, model.SetMouseSensitivityMultiplier(0.01f), PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(3.00f, model.SetMouseSensitivityMultiplier(5.00f), PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(1.00f, model.SetMouseSensitivityMultiplier(float.PositiveInfinity), PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual("Female", model.SetActiveCharacterProfileId(null));
            Assert.AreEqual("Male", model.SetActiveCharacterProfileId("  Male  "));
        }
        #endregion ClampMouseSensitivity_BoundsAndNonFiniteInputs_ClampsAndFallsBackToDefault

        #region ComputeEffectiveRadiansPerPixel_ValidAndInvalidInputs_ComputesFiniteScaledSensitivity
        /// <summary>
        /// Verifies <see cref="PlayerSettingsModel.ComputeEffectiveRadiansPerPixel"/> across nominal multipliers,
        /// clamped extremes, and invalid negative/non-finite base sensitivities.
        /// </summary>
        [TestMethod]
        public void ComputeEffectiveRadiansPerPixel_ValidAndInvalidInputs_ComputesFiniteScaledSensitivity()
        {
            // Act & Assert
            Assert.AreEqual(
                0.0025f,
                PlayerSettingsModel.ComputeEffectiveRadiansPerPixel(0.0025f, 1.00f),
                PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(
                0.0005f,
                PlayerSettingsModel.ComputeEffectiveRadiansPerPixel(0.0025f, 0.01f),
                PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(
                0.0075f,
                PlayerSettingsModel.ComputeEffectiveRadiansPerPixel(0.0025f, 10.0f),
                PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(
                0.0050f,
                PlayerSettingsModel.ComputeEffectiveRadiansPerPixel(float.NaN, 2.00f),
                PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(
                0.0050f,
                PlayerSettingsModel.ComputeEffectiveRadiansPerPixel(-0.5f, 2.00f),
                PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(
                0.0025f,
                PlayerSettingsModel.ComputeEffectiveRadiansPerPixel(float.PositiveInfinity, float.NaN),
                PlayerSettingsModelTests.Tolerance);
        }
        #endregion ComputeEffectiveRadiansPerPixel_ValidAndInvalidInputs_ComputesFiniteScaledSensitivity

        #region ApplyPitchInversion_FiniteAndNonFiniteDeltas_AppliesExpectedSign
        /// <summary>
        /// Verifies <see cref="PlayerSettingsModel.ApplyPitchInversion"/> sign preservation, negation,
        /// and <c>NaN</c>/<c>Infinity</c> recovery to <c>0.0f</c>.
        /// </summary>
        [TestMethod]
        public void ApplyPitchInversion_FiniteAndNonFiniteDeltas_AppliesExpectedSign()
        {
            // Act & Assert
            Assert.AreEqual(24.5f, PlayerSettingsModel.ApplyPitchInversion(24.5f, false), PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(-24.5f, PlayerSettingsModel.ApplyPitchInversion(24.5f, true), PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(12.0f, PlayerSettingsModel.ApplyPitchInversion(-12.0f, true), PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(0.0f, PlayerSettingsModel.ApplyPitchInversion(float.NaN, true), PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(0.0f, PlayerSettingsModel.ApplyPitchInversion(float.PositiveInfinity, false), PlayerSettingsModelTests.Tolerance);
            Assert.AreEqual(0.0f, PlayerSettingsModel.ApplyPitchInversion(float.NegativeInfinity, true), PlayerSettingsModelTests.Tolerance);
        }
        #endregion ApplyPitchInversion_FiniteAndNonFiniteDeltas_AppliesExpectedSign

        #region IsAutomationAndE2ECommandLine_AutomationVsArbitraryUserArgs_DetectsAccurately
        /// <summary>
        /// Verifies that <see cref="PlayerSettingsModel.IsAutomationCommandLine"/> and
        /// <see cref="PlayerSettingsModel.IsE2ECommandLine"/> detect automation flags case-insensitively
        /// while ignoring arbitrary launcher or user CLI flags.
        /// </summary>
        [TestMethod]
        public void IsAutomationAndE2ECommandLine_AutomationVsArbitraryUserArgs_DetectsAccurately()
        {
            // Null / empty / arbitrary user flags -> false
            Assert.IsFalse(PlayerSettingsModel.IsAutomationCommandLine(null));
            Assert.IsFalse(PlayerSettingsModel.IsAutomationCommandLine(Array.Empty<string>()));
            Assert.IsFalse(PlayerSettingsModel.IsAutomationCommandLine(new[] { "--fullscreen", "--steam-deck", "--profile=Male", "   " }));
            Assert.IsFalse(PlayerSettingsModel.IsE2ECommandLine(null));
            Assert.IsFalse(PlayerSettingsModel.IsE2ECommandLine(new[] { "--headless", "--no-persist", "--fullscreen" }));

            // Automation flags -> true
            string[] automationFlags = new[]
            {
                "--e2e",
                "--E2E",
                "--no-persist",
                "--headless",
                "--script",
                "-s",
                "--import",
                "--editor",
                "--export-release",
                "--export-debug"
            };

            foreach (string flag in automationFlags)
            {
                Assert.IsTrue(
                    PlayerSettingsModel.IsAutomationCommandLine(new[] { "--windowed", $" {flag} " }),
                    $"Expected automation flag '{flag}' to be detected.");
            }

            // Explicit --e2e check
            Assert.IsTrue(PlayerSettingsModel.IsE2ECommandLine(new[] { "--fixed-fps", "60", " --E2E " }));
        }
        #endregion IsAutomationAndE2ECommandLine_AutomationVsArbitraryUserArgs_DetectsAccurately

        #endregion Methods
    }
}
