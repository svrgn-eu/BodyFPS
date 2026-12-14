#nullable enable
using System;
using Core.Services.Contracts;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Scripts.Core;

namespace Runtime.Tests
{
    /// <summary>
    /// Unit tests verifying <see cref="ShowcaseOverlayState"/> visibility gating, modal/E2E/feature suppression,
    /// and deterministic formatting of <see cref="ShowcaseTelemetrySnapshot"/> across character rigs.
    /// </summary>
    [TestClass]
    [TestCategory("Unit")]
    public class ShowcaseOverlayStateTests
    {
        #region Construction

        #region ShowcaseOverlayStateTests
        /// <summary>
        /// Initializes a new instance of the <see cref="ShowcaseOverlayStateTests"/> class.
        /// </summary>
        public ShowcaseOverlayStateTests()
        {
        }
        #endregion ShowcaseOverlayStateTests

        #endregion Construction

        #region Methods

        #region ShowcaseOverlayState_HelpTelemetryAndPauseSuppression_BehavesDeterministically
        /// <summary>
        /// Verifies first-launch expanded help vs. dismissed hint pill, independent <c>F1</c>/<c>F3</c>
        /// toggling, automatic suppression during modal pause (<c>IsPaused == true</c>), <c>--e2e</c> suppression,
        /// and <see cref="IFeatureService.IsShowcaseOverlayEnabled"/> gating.
        /// </summary>
        [TestMethod]
        public void ShowcaseOverlayState_HelpTelemetryAndPauseSuppression_BehavesDeterministically()
        {
            // Arrange: default first launch (help expanded, telemetry hidden)
            Mock<IFeatureService> enabledFeatures = new Mock<IFeatureService>();
            enabledFeatures.Setup(f => f.IsShowcaseOverlayEnabled).Returns(true);
            ShowcaseOverlayState state = new ShowcaseOverlayState(
                initialHelpVisible: true,
                isOverlayFeatureEnabled: enabledFeatures.Object.IsShowcaseOverlayEnabled,
                isE2ESuppressed: false);

            // Assert initial expanded help state
            Assert.IsTrue(state.IsHelpVisible);
            Assert.IsFalse(state.IsTelemetryVisible);
            Assert.IsTrue(state.ShouldShowExpandedHelp);
            Assert.IsFalse(state.ShouldShowCollapsedHintPill);
            Assert.IsFalse(state.ShouldShowTelemetryCard);
            Assert.IsTrue(state.ShouldRenderAnyOverlay);

            // F1 collapses help into compact hint pill
            Assert.IsFalse(state.ToggleHelp());
            Assert.IsFalse(state.ShouldShowExpandedHelp);
            Assert.IsTrue(state.ShouldShowCollapsedHintPill);
            Assert.IsTrue(state.ShouldRenderAnyOverlay);

            // F3 toggles telemetry independently while hint pill stays visible
            Assert.IsTrue(state.ToggleTelemetry());
            Assert.IsTrue(state.IsTelemetryVisible);
            Assert.IsTrue(state.ShouldShowTelemetryCard);
            Assert.IsTrue(state.ShouldShowCollapsedHintPill);

            // Modal pause hides all overlays without losing toggle state across resume
            state.SetPaused(true);
            Assert.IsFalse(state.ShouldShowExpandedHelp);
            Assert.IsFalse(state.ShouldShowCollapsedHintPill);
            Assert.IsFalse(state.ShouldShowTelemetryCard);
            Assert.IsFalse(state.ShouldRenderAnyOverlay);

            state.SetPaused(false);
            Assert.IsTrue(state.ShouldShowCollapsedHintPill);
            Assert.IsTrue(state.ShouldShowTelemetryCard);
            Assert.IsTrue(state.ShouldRenderAnyOverlay);

            // IFeatureService.IsShowcaseOverlayEnabled = false suppresses entire overlay
            Mock<IFeatureService> disabledFeatures = new Mock<IFeatureService>();
            disabledFeatures.Setup(f => f.IsShowcaseOverlayEnabled).Returns(false);
            state.SetOverlayFeatureEnabled(disabledFeatures.Object.IsShowcaseOverlayEnabled);
            Assert.IsFalse(state.ShouldRenderAnyOverlay);
            Assert.IsFalse(state.ShouldShowTelemetryCard);
            Assert.IsFalse(state.ShouldShowCollapsedHintPill);

            // --e2e suppression hides overlay by default until explicitly unsuppressed
            ShowcaseOverlayState e2eState = new ShowcaseOverlayState(
                initialHelpVisible: false,
                isOverlayFeatureEnabled: true,
                isE2ESuppressed: true);
            Assert.IsFalse(e2eState.ShouldRenderAnyOverlay);
            e2eState.SetE2ESuppressed(false);
            Assert.IsTrue(e2eState.ShouldShowCollapsedHintPill);
            Assert.IsTrue(e2eState.ShouldRenderAnyOverlay);
        }
        #endregion ShowcaseOverlayState_HelpTelemetryAndPauseSuppression_BehavesDeterministically

        #region FormatHelpers_FemaleMaleAndNonFiniteTelemetry_FormatsDeterministicStrings
        /// <summary>
        /// Verifies <see cref="ShowcaseOverlayState.FormatCollapsedHintText"/>,
        /// <see cref="ShowcaseOverlayState.FormatHelpCardText"/>, and
        /// <see cref="ShowcaseOverlayState.FormatTelemetryText(in ShowcaseTelemetrySnapshot)"/>
        /// across <c>Female</c> (<c>1.70 m</c>), <c>Male</c> (<c>1.85 m</c>), and non-finite fallback inputs.
        /// </summary>
        [TestMethod]
        public void FormatHelpers_FemaleMaleAndNonFiniteTelemetry_FormatsDeterministicStrings()
        {
            // Arrange
            ShowcaseTelemetrySnapshot femaleSnapshot = new ShowcaseTelemetrySnapshot(
                "Female",
                1.70f,
                4864,
                true,
                0.0f,
                1.57f,
                -0.10f,
                0.04f,
                80.0f,
                0.30f,
                1.70f,
                true,
                false,
                4.00f,
                0.0f,
                -45.0f,
                -65.0f,
                "Walk",
                0.35f,
                60.0f,
                "v1.0.0+1000");

            ShowcaseTelemetrySnapshot maleSnapshot = new ShowcaseTelemetrySnapshot(
                "Male",
                1.85f,
                4552,
                true,
                0.0f,
                1.705f,
                -0.12f,
                0.04f,
                84.0f,
                0.30f,
                1.85f,
                false,
                true,
                6.50f,
                2.15f,
                12.5f,
                -75.0f,
                "Run",
                0.72f,
                120.0f,
                "v1.0.0+1000");

            ShowcaseTelemetrySnapshot sanitizedSnapshot = new ShowcaseTelemetrySnapshot(
                string.Empty,
                float.NaN,
                -10,
                false,
                float.NaN,
                float.PositiveInfinity,
                float.NegativeInfinity,
                float.NaN,
                float.NaN,
                float.NaN,
                float.NaN,
                false,
                false,
                float.NaN,
                float.NaN,
                float.NaN,
                float.NaN,
                string.Empty,
                5.0f,
                float.NaN,
                string.Empty);

            // Act
            string hint = ShowcaseOverlayState.FormatCollapsedHintText("v1.0.0+1000");
            string help = ShowcaseOverlayState.FormatHelpCardText();
            string femaleTelemetry = ShowcaseOverlayState.FormatTelemetryText(in femaleSnapshot);
            string maleTelemetry = ShowcaseOverlayState.FormatTelemetryText(in maleSnapshot);
            string sanitizedTelemetry = ShowcaseOverlayState.FormatTelemetryText(in sanitizedSnapshot);

            // Assert
            Assert.AreEqual("BodyFPS v1.0.0+1000 — Press F1 for Controls • F3 for Telemetry", hint);
            Assert.IsTrue(help.Contains("-85°", StringComparison.Ordinal));
            Assert.IsTrue(help.Contains("ShadowsOnly", StringComparison.Ordinal));
            Assert.IsTrue(help.Contains("F11", StringComparison.Ordinal));

            Assert.IsTrue(femaleTelemetry.Contains("Rig      : Female (1.70 m | 4864 quads)", StringComparison.Ordinal));
            Assert.IsTrue(femaleTelemetry.Contains("HeadMesh : ShadowsOnly (0 clip, +shadow)", StringComparison.Ordinal));
            Assert.IsTrue(femaleTelemetry.Contains("Eye/FOV  : (0.00, 1.57, -0.10) m | 80.0°", StringComparison.Ordinal));
            Assert.IsTrue(femaleTelemetry.Contains("Near/Cap : 0.04 m near | 0.30x1.70 m | Floor: Yes | Ceil: Clear", StringComparison.Ordinal));
            Assert.IsTrue(femaleTelemetry.Contains("Anim     : Walk (phase 0.35)", StringComparison.Ordinal));
            Assert.IsTrue(femaleTelemetry.Contains("Runtime  : 60 FPS | v1.0.0+1000", StringComparison.Ordinal));

            Assert.IsTrue(maleTelemetry.Contains("Rig      : Male (1.85 m | 4552 quads)", StringComparison.Ordinal));
            Assert.IsTrue(maleTelemetry.Contains("Eye/FOV  : (0.00, 1.71, -0.12) m | 84.0°", StringComparison.Ordinal));
            Assert.IsTrue(maleTelemetry.Contains("Near/Cap : 0.04 m near | 0.30x1.85 m | Floor: No | Ceil: Blocked", StringComparison.Ordinal));
            Assert.IsTrue(maleTelemetry.Contains("Anim     : Run (phase 0.72)", StringComparison.Ordinal));

            Assert.IsFalse(sanitizedTelemetry.Contains("NaN", StringComparison.OrdinalIgnoreCase));
            Assert.IsFalse(sanitizedTelemetry.Contains("Infinity", StringComparison.OrdinalIgnoreCase));
            Assert.IsTrue(sanitizedTelemetry.Contains("Rig      : Female (0.00 m | 0 quads)", StringComparison.Ordinal));
            Assert.IsTrue(sanitizedTelemetry.Contains("HeadMesh : Visible", StringComparison.Ordinal));
            Assert.IsTrue(sanitizedTelemetry.Contains("Anim     : Idle (phase 1.00)", StringComparison.Ordinal));
        }
        #endregion FormatHelpers_FemaleMaleAndNonFiniteTelemetry_FormatsDeterministicStrings

        #endregion Methods
    }
}
