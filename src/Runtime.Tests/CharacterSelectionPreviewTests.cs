#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Core.Services.Contracts;
using Core.Services.Implementations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Scripts.Core;

namespace Runtime.Tests
{
    /// <summary>
    /// Unit tests verifying N-model <see cref="CharacterCatalog"/> scalability (<c>N = 2, 3, 5, 12</c>),
    /// decoupled preview vs. committed state in <see cref="CharacterSelectionState"/>, turntable orbit &amp; fixed-scale
    /// camera framing math, obstruction-skipping <see cref="CharacterSelectionService.StepProfile"/>, and static
    /// on-disk contracts for <c>ScrCharacterSelect.tscn</c>, <c>UiShowcaseOverlay.tscn</c>, and <c>Default.tres</c>.
    /// </summary>
    [TestClass]
    [TestCategory("Unit")]
    public class CharacterSelectionPreviewTests
    {
        #region Properties

        /// <summary>
        /// Floating-point comparison tolerance for angle and camera framing assertions.
        /// </summary>
        private const float Tolerance = 1e-4f;

        #endregion Properties

        #region Construction

        #region CharacterSelectionPreviewTests
        /// <summary>
        /// Initializes a new instance of the <see cref="CharacterSelectionPreviewTests"/> class.
        /// </summary>
        public CharacterSelectionPreviewTests()
        {
        }
        #endregion CharacterSelectionPreviewTests

        #endregion Construction

        #region Methods

        #region CharacterCatalog_NScalingLookupWrapAroundAndFiltering_BehavesDeterministically
        /// <summary>
        /// Verifies <see cref="CharacterCatalog"/> lookup, bidirectional <see cref="CharacterCatalog.StepCatalogIndex"/>
        /// wrap-around across <c>N = 2, 3, 5, 12</c> catalogs, <see cref="CharacterCatalog.FilterAvailableProfiles"/>
        /// non-empty fallback guarantees, and <see cref="CharacterCatalog.FormatClearanceWarning"/>.
        /// </summary>
        [TestMethod]
        public void CharacterCatalog_NScalingLookupWrapAroundAndFiltering_BehavesDeterministically()
        {
            int[] rosterSizes = new[] { 2, 3, 5, 12 };

            foreach (int size in rosterSizes)
            {
                IReadOnlyList<CharacterRigProfile> catalog = this.CreateSyntheticCatalog(size);
                Assert.HasCount(size, catalog);

                // Bidirectional wrap-around
                Assert.AreEqual(size - 1, CharacterCatalog.StepCatalogIndex(0, -1, size));
                Assert.AreEqual(0, CharacterCatalog.StepCatalogIndex(size - 1, 1, size));
                Assert.AreEqual(1 % size, CharacterCatalog.StepCatalogIndex(size - 1, 2, size));
                Assert.AreEqual(size - 2, CharacterCatalog.StepCatalogIndex(0, -2, size));

                // Lookup first, middle, last (case-insensitive & trimmed)
                string targetId = $"  model_{size - 1:D2} \t";
                Assert.IsTrue(CharacterCatalog.TryResolveProfileById(targetId, catalog, out CharacterRigProfile resolvedLast));
                Assert.AreEqual($"Model_{size - 1:D2}", resolvedLast.ProfileId);
                Assert.AreEqual(size - 1, CharacterCatalog.FindProfileIndexById($"model_{size - 1:D2}", catalog));

                // Missing profile falls back deterministically to index 0
                Assert.IsFalse(CharacterCatalog.TryResolveProfileById("DoesNotExist", catalog, out CharacterRigProfile fallback));
                Assert.AreEqual(catalog[0].ProfileId, fallback.ProfileId);
                Assert.AreEqual(-1, CharacterCatalog.FindProfileIndexById("DoesNotExist", catalog));
            }

            // Edge count <= 0
            Assert.AreEqual(0, CharacterCatalog.StepCatalogIndex(3, -1, 0));
            Assert.AreEqual(0, CharacterCatalog.StepCatalogIndex(3, 1, -4));

            // FilterAvailableProfiles: partial filter & all-rejected non-empty fallback
            IReadOnlyList<CharacterRigProfile> fiveCatalog = this.CreateSyntheticCatalog(5);
            IReadOnlyList<CharacterRigProfile> filtered = CharacterCatalog.FilterAvailableProfiles(
                fiveCatalog,
                path => path.Contains("Model_01", StringComparison.Ordinal) || path.Contains("Model_03", StringComparison.Ordinal));
            Assert.HasCount(2, filtered);
            Assert.AreEqual("Model_01", filtered[0].ProfileId);
            Assert.AreEqual("Model_03", filtered[1].ProfileId);

            IReadOnlyList<CharacterRigProfile> allRejectedFallback = CharacterCatalog.FilterAvailableProfiles(
                fiveCatalog,
                _ => false);
            Assert.HasCount(1, allRejectedFallback);
            Assert.AreEqual("Model_00", allRejectedFallback[0].ProfileId);

            IReadOnlyList<CharacterRigProfile> nullPredicateCopy = CharacterCatalog.FilterAvailableProfiles(fiveCatalog, null);
            Assert.HasCount(5, nullPredicateCopy);

            // Clearance warning format
            Assert.AreEqual(
                "Insufficient headroom (requires 1.87 m)",
                CharacterCatalog.FormatClearanceWarning(CharacterCatalog.MaleProfile));
        }
        #endregion CharacterCatalog_NScalingLookupWrapAroundAndFiltering_BehavesDeterministically

        #region CharacterSelectionState_PreviewVsCommittedTurntableAndCameraFraming_AreDeterministic
        /// <summary>
        /// Verifies decoupled preview vs. committed state, turntable auto-rotation (<c>12.0 deg/s</c>),
        /// manual orbit pinning, <c>NaN</c>/<c>Infinity</c> safety, <c>+22 deg</c> reset, <c>Idle</c> clip constant,
        /// and <see cref="CharacterSelectionState.ComputeFixedStageCameraFraming"/> geometry invariants.
        /// </summary>
        [TestMethod]
        public void CharacterSelectionState_PreviewVsCommittedTurntableAndCameraFraming_AreDeterministic()
        {
            // Arrange
            IReadOnlyList<CharacterRigProfile> catalog = this.CreateSyntheticCatalog(5);
            CharacterSelectionState state = new CharacterSelectionState(catalog, "Model_01");

            // Assert initial state
            Assert.AreEqual(1, state.CommittedIndex);
            Assert.AreEqual(1, state.PreviewIndex);
            Assert.IsFalse(state.HasUncommittedChange);
            Assert.AreEqual(CharacterSelectionState.DefaultPreviewYawRadians, state.PreviewYawRadians, CharacterSelectionPreviewTests.Tolerance);
            Assert.IsFalse(state.IsManualOrbitPinned);
            Assert.AreEqual(FirstPersonKinematics.IdleAnimationName, state.PreviewProfile.ProfileId == "Model_01" ? CharacterSelectionState.PreviewAnimationClipName : string.Empty);

            // Preview browsing does NOT mutate CommittedProfile; Cancel restores CommittedIndex
            Assert.AreEqual(2, state.StepPreview(1));
            Assert.IsTrue(state.HasUncommittedChange);
            Assert.AreEqual("Model_02", state.PreviewProfile.ProfileId);
            Assert.AreEqual("Model_01", state.CommittedProfile.ProfileId);

            Assert.IsTrue(state.SelectPreviewById("Model_04"));
            Assert.AreEqual(4, state.PreviewIndex);
            Assert.IsFalse(state.SelectPreviewIndex(-1));
            Assert.IsFalse(state.SelectPreviewIndex(5));

            state.CancelPreview();
            Assert.AreEqual(1, state.PreviewIndex);
            Assert.IsFalse(state.HasUncommittedChange);

            // Step backward wrap + CommitPreview
            Assert.AreEqual(0, state.StepPreview(-1));
            Assert.AreEqual(4, state.StepPreview(-1));
            CharacterRigProfile committed = state.CommitPreview();
            Assert.AreEqual("Model_04", committed.ProfileId);
            Assert.AreEqual(4, state.CommittedIndex);
            Assert.IsFalse(state.HasUncommittedChange);

            // Auto-turntable advances at 12.0 deg/s when unpinned
            float expectedYawAfter1s = FirstPersonKinematics.WrapAngle(
                CharacterSelectionState.DefaultPreviewYawRadians + (12.0f * (MathF.PI / 180.0f)));
            float steppedYaw = state.StepAutoTurntable(1.0f);
            Assert.AreEqual(expectedYawAfter1s, steppedYaw, CharacterSelectionPreviewTests.Tolerance);

            // Manual drag/step pins orbit, pauses auto-rotate, sanitizes NaN/Inf, and wraps [-PI, PI)
            float afterManualStep = state.AddManualYawDelta(MathF.PI);
            Assert.IsTrue(state.IsManualOrbitPinned);
            Assert.IsGreaterThanOrEqualTo(-MathF.PI, afterManualStep);
            Assert.IsLessThan(MathF.PI, afterManualStep);
            Assert.AreEqual(afterManualStep, state.StepAutoTurntable(2.0f), CharacterSelectionPreviewTests.Tolerance);

            float afterNaNManual = state.AddManualYawDelta(float.NaN);
            float afterInfManual = state.AddManualYawDelta(float.PositiveInfinity);
            Assert.AreEqual(afterManualStep, afterNaNManual, CharacterSelectionPreviewTests.Tolerance);
            Assert.AreEqual(afterManualStep, afterInfManual, CharacterSelectionPreviewTests.Tolerance);

            // ResetPreviewYaw restores +22 deg and resumes auto-turntable
            float resetYaw = state.ResetPreviewYaw();
            Assert.AreEqual(22.0f * (MathF.PI / 180.0f), resetYaw, CharacterSelectionPreviewTests.Tolerance);
            Assert.IsFalse(state.IsManualOrbitPinned);

            // Fixed-scale stage camera framing places [0.00 m, 2.00 m] safely inside 32 deg vertical frustum
            StageCameraFraming framing = CharacterSelectionState.ComputeFixedStageCameraFraming();
            Assert.AreEqual(0.98f, framing.CenterY, CharacterSelectionPreviewTests.Tolerance);
            Assert.AreEqual(32.0f, framing.FovDegrees, CharacterSelectionPreviewTests.Tolerance);
            Assert.IsGreaterThan(3.50f, framing.DistanceZ);
            Assert.IsLessThan(4.50f, framing.DistanceZ);

            float halfVerticalSpanAtOrigin = MathF.Tan((framing.FovDegrees * (MathF.PI / 180.0f)) * 0.5f) *
                (framing.DistanceZ - CharacterSelectionState.StagePedestalRadius);
            float frustumBottomY = framing.CenterY - halfVerticalSpanAtOrigin;
            float frustumTopY = framing.CenterY + halfVerticalSpanAtOrigin;
            Assert.IsLessThanOrEqualTo(0.00f, frustumBottomY);
            Assert.IsGreaterThanOrEqualTo(2.00f, frustumTopY);

            StageCameraFraming sanitizedFraming = CharacterSelectionState.ComputeFixedStageCameraFraming(
                float.NaN,
                float.PositiveInfinity,
                float.NaN,
                -2.0f);
            Assert.IsTrue(float.IsFinite(sanitizedFraming.CenterY));
            Assert.IsTrue(float.IsFinite(sanitizedFraming.DistanceZ));
        }
        #endregion CharacterSelectionState_PreviewVsCommittedTurntableAndCameraFraming_AreDeterministic

        #region CharacterSelectionService_StepProfileAcrossNModels_SkipsObstructedAndPreservesWhenAllBlocked
        /// <summary>
        /// Verifies that <see cref="CharacterSelectionService.StepProfile"/> skips obstructed profiles
        /// in a multi-model catalog (<c>N = 5</c>) and retains <see cref="CharacterSelectionService.CurrentProfile"/>
        /// unchanged when every candidate fails validation.
        /// </summary>
        [TestMethod]
        public void CharacterSelectionService_StepProfileAcrossNModels_SkipsObstructedAndPreservesWhenAllBlocked()
        {
            // Arrange: 5-model catalog where Model_01 & Model_02 are too tall for current headroom
            IReadOnlyList<CharacterRigProfile> catalog = this.CreateSyntheticCatalog(5);
            ILogService logService = new Log4NetLogService("BodyFPSPreviewStepTest");
            List<string> writes = new List<string>();
            CharacterSelectionService service = new CharacterSelectionService(
                null,
                null,
                logService,
                () => "Model_00",
                written => writes.Add(written),
                catalog,
                null);

            Func<CharacterRigProfile, CharacterTransitionValidation> skipMidModels = candidate =>
            {
                bool blocked = candidate.ProfileId == "Model_01" || candidate.ProfileId == "Model_02";
                CharacterTransitionValidation validation = blocked
                    ? CharacterTransitionValidation.Rejected("Obstructed")
                    : CharacterTransitionValidation.Allowed();
                return validation;
            };
            service.RegisterTransitionValidator(skipMidModels);

            // Act: step forward from Model_00 -> skips Model_01 and Model_02, lands on Model_03
            CharacterRigProfile steppedForward = service.StepProfile(1, true);
            Assert.AreEqual("Model_03", steppedForward.ProfileId);
            Assert.AreEqual(3, service.CurrentIndex);
            Assert.HasCount(1, writes);
            Assert.AreEqual("Model_03", writes[0]);

            // Act: step backward from Model_03 -> skips Model_02 and Model_01, lands on Model_00
            CharacterRigProfile steppedBackward = service.StepProfile(-1, true);
            Assert.AreEqual("Model_00", steppedBackward.ProfileId);
            Assert.AreEqual(0, service.CurrentIndex);

            // Block ALL transitions -> StepProfile leaves Model_00 untouched with 0 additional writes
            service.RegisterTransitionValidator(_ => CharacterTransitionValidation.Rejected("All blocked"));
            CharacterRigProfile unchanged = service.StepProfile(1, true);
            Assert.AreEqual("Model_00", unchanged.ProfileId);
            Assert.HasCount(2, writes);
        }
        #endregion CharacterSelectionService_StepProfileAcrossNModels_SkipsObstructedAndPreservesWhenAllBlocked

        #region SceneAndThemeContracts_ScrCharacterSelectUiShowcaseOverlayAndDefaultTheme_SatisfyInvariants
        /// <summary>
        /// Verifies the on-disk scene and theme contracts for <c>ScrCharacterSelect.tscn</c>,
        /// <c>UiShowcaseOverlay.tscn</c>, and <c>Default.tres</c> (<c>OwnWorld3D</c>, <c>TransparentBg</c>,
        /// zero <c>theme_override_*</c>, and zero forbidden texture/shader tokens).
        /// </summary>
        [TestMethod]
        public void SceneAndThemeContracts_ScrCharacterSelectUiShowcaseOverlayAndDefaultTheme_SatisfyInvariants()
        {
            // Arrange
            string repoRoot = this.FindRepositoryRoot();
            string charSelectScenePath = Path.Combine(repoRoot, "src", "Runtime", "UI", "Menus", "CharacterSelect", "ScrCharacterSelect.tscn");
            string charSelectScriptPath = Path.Combine(repoRoot, "src", "Runtime", "UI", "Menus", "CharacterSelect", "ScrCharacterSelectController.cs");
            string overlayScenePath = Path.Combine(repoRoot, "src", "Runtime", "UI", "ShowcaseOverlay", "UiShowcaseOverlay.tscn");
            string overlayScriptPath = Path.Combine(repoRoot, "src", "Runtime", "UI", "ShowcaseOverlay", "UiShowcaseOverlay.cs");
            string themePath = Path.Combine(repoRoot, "src", "Runtime", "UI", "Themes", "Default.tres");

            Assert.IsTrue(File.Exists(charSelectScenePath), $"Missing ScrCharacterSelect.tscn: {charSelectScenePath}");
            Assert.IsTrue(File.Exists(charSelectScriptPath), $"Missing ScrCharacterSelectController.cs: {charSelectScriptPath}");
            Assert.IsTrue(File.Exists(overlayScenePath), $"Missing UiShowcaseOverlay.tscn: {overlayScenePath}");
            Assert.IsTrue(File.Exists(overlayScriptPath), $"Missing UiShowcaseOverlay.cs: {overlayScriptPath}");
            Assert.IsTrue(File.Exists(themePath), $"Missing Default.tres: {themePath}");

            string charSelectText = File.ReadAllText(charSelectScenePath);
            string overlayText = File.ReadAllText(overlayScenePath);
            string themeText = File.ReadAllText(themePath);

            // Assert ScrCharacterSelect.tscn contract
            Assert.IsTrue(charSelectText.Contains("process_mode = 3", StringComparison.Ordinal));
            Assert.IsTrue(charSelectText.Contains("own_world_3d = true", StringComparison.Ordinal));
            Assert.IsTrue(charSelectText.Contains("transparent_bg = true", StringComparison.Ordinal));
            Assert.IsTrue(charSelectText.Contains("msaa_3d = 2", StringComparison.Ordinal));
            Assert.IsTrue(charSelectText.Contains("render_target_update_mode = 2", StringComparison.Ordinal));
            Assert.IsTrue(charSelectText.Contains("name=\"PreviewViewportContainer\" type=\"SubViewportContainer\"", StringComparison.Ordinal));
            Assert.IsTrue(charSelectText.Contains("name=\"PreviewViewport\" type=\"SubViewport\"", StringComparison.Ordinal));
            Assert.IsTrue(charSelectText.Contains("name=\"TurntablePivot\" type=\"Node3D\"", StringComparison.Ordinal));
            Assert.IsTrue(charSelectText.Contains("name=\"PreviewCamera3D\" type=\"Camera3D\"", StringComparison.Ordinal));
            Assert.IsTrue(charSelectText.Contains("fov = 32.0", StringComparison.Ordinal));
            Assert.IsTrue(charSelectText.Contains("position = Vector3(0, 0.98, 4.1)", StringComparison.Ordinal));
            Assert.IsTrue(charSelectText.Contains("name=\"BackButton\" type=\"Button\"", StringComparison.Ordinal));
            Assert.IsTrue(charSelectText.Contains("name=\"ApplyButton\" type=\"Button\"", StringComparison.Ordinal));
            Assert.IsFalse(charSelectText.Contains("theme_override_", StringComparison.Ordinal));

            // Assert UiShowcaseOverlay.tscn contract
            Assert.IsTrue(overlayText.Contains("process_mode = 3", StringComparison.Ordinal));
            Assert.IsTrue(overlayText.Contains("mouse_filter = 2", StringComparison.Ordinal));
            Assert.IsTrue(overlayText.Contains("name=\"HelpCardPanel\" type=\"PanelContainer\"", StringComparison.Ordinal));
            Assert.IsTrue(overlayText.Contains("name=\"HintPillPanel\" type=\"PanelContainer\"", StringComparison.Ordinal));
            Assert.IsTrue(overlayText.Contains("name=\"TelemetryCardPanel\" type=\"PanelContainer\"", StringComparison.Ordinal));
            Assert.IsFalse(overlayText.Contains("theme_override_", StringComparison.Ordinal));

            // Assert Default.tres procedural theme variations
            string[] expectedVariations = new[]
            {
                "CharacterSelectModalPanel",
                "CharacterPreviewStagePanel",
                "CharacterRosterSelectedButton",
                "CharacterMetaTitleLabel",
                "CharacterMetaDetailLabel",
                "CharacterStatusWarningLabel",
                "PauseFooterLabel",
                "ShowcaseOverlayPanel",
                "ShowcaseHintPillPanel",
                "ShowcaseHeaderLabel",
                "ShowcaseBodyLabel",
                "ShowcaseMutedLabel"
            };

            foreach (string variation in expectedVariations)
            {
                Assert.IsTrue(
                    themeText.Contains(variation, StringComparison.Ordinal),
                    $"Default.tres missing expected theme variation '{variation}'.");
            }

            // Assert zero forbidden texture/shader tokens across all three files
            string[] forbiddenTokens = new[]
            {
                "ImageTexture",
                "ViewportTexture",
                "ShaderMaterial",
                "CompressedTexture2D",
                "albedo_texture",
                "normal_texture"
            };

            string[] scannedTexts = new[] { charSelectText, overlayText, themeText };
            foreach (string text in scannedTexts)
            {
                foreach (string token in forbiddenTokens)
                {
                    Assert.IsFalse(
                        text.Contains(token, StringComparison.Ordinal),
                        $"Unexpected forbidden texture/shader token '{token}' found in UI resource.");
                }
            }
        }
        #endregion SceneAndThemeContracts_ScrCharacterSelectUiShowcaseOverlayAndDefaultTheme_SatisfyInvariants

        #region CreateSyntheticCatalog
        /// <summary>
        /// Builds a deterministic N-model <see cref="CharacterRigProfile"/> roster for scalability tests.
        /// </summary>
        /// <param name="count">The number of synthetic profiles to create.</param>
        /// <returns>An immutable list of <paramref name="count"/> character profiles.</returns>
        private IReadOnlyList<CharacterRigProfile> CreateSyntheticCatalog(int count)
        {
            List<CharacterRigProfile> items = new List<CharacterRigProfile>(count);
            int index = 0;

            while (index < count)
            {
                CharacterModelVariant variant = (index % 2 == 0)
                    ? CharacterModelVariant.Female
                    : CharacterModelVariant.Male;
                string profileId = $"Model_{index:D2}";
                float height = 1.65f + (index * 0.03f);
                items.Add(new CharacterRigProfile(
                    profileId,
                    variant,
                    profileId,
                    $"res://assets/models/Mdl{profileId}.glb",
                    $"Mdl{profileId}",
                    height,
                    height - 0.13f,
                    height,
                    height * 0.5f,
                    1.15f,
                    1.02f,
                    "Synthetic Test Profile",
                    FirstPersonKinematics.DefaultCapsuleRadiusMeters,
                    0.70f,
                    0.70f,
                    0.70f,
                    4800));
                index++;
            }

            IReadOnlyList<CharacterRigProfile> result = items.AsReadOnly();
            return result;
        }
        #endregion CreateSyntheticCatalog

        #region FindRepositoryRoot
        /// <summary>
        /// Walks parent directories from <see cref="AppContext.BaseDirectory"/> to locate the repository root.
        /// </summary>
        /// <returns>The resolved repository root directory path.</returns>
        private string FindRepositoryRoot()
        {
            string result = string.Empty;
            DirectoryInfo? current = new DirectoryInfo(AppContext.BaseDirectory);

            while (current != null && string.IsNullOrEmpty(result))
            {
                string candidateSln = Path.Combine(current.FullName, "src", "Runtime.sln");
                if (File.Exists(candidateSln))
                {
                    result = current.FullName;
                }
                else
                {
                    current = current.Parent;
                }
            }

            Assert.IsFalse(string.IsNullOrEmpty(result), "Unable to resolve repository root containing src/Runtime.sln.");
            return result;
        }
        #endregion FindRepositoryRoot

        #endregion Methods
    }
}
