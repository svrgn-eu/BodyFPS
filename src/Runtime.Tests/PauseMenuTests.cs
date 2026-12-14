#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Core.Services.Contracts;
using Core.Services.Implementations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Scripts.Core;

namespace Runtime.Tests
{
    /// <summary>
    /// Unit tests verifying <see cref="PauseMenuState"/>, <see cref="PauseService"/>,
    /// and the on-disk <c>ScrPauseMenu.tscn</c> / <c>Default.tres</c> / <c>SysMainGameWindow.tscn</c> contracts.
    /// </summary>
    [TestClass]
    [TestCategory("Unit")]
    [DoNotParallelize]
    public class PauseMenuTests
    {
        #region Construction

        #region PauseMenuTests
        /// <summary>
        /// Initializes a new instance of the <see cref="PauseMenuTests"/> class.
        /// </summary>
        public PauseMenuTests()
        {
        }
        #endregion PauseMenuTests

        #endregion Construction

        #region Methods

        #region PauseMenuState_DefaultAndOptionLabels_MatchResumeAndQuitContract
        /// <summary>
        /// Verifies canonical option labels (<c>Resume</c> and <c>Quit</c>), default unpaused state,
        /// and mouse-capture mapping on <see cref="PauseMenuState"/>.
        /// </summary>
        [TestMethod]
        public void PauseMenuState_DefaultAndOptionLabels_MatchResumeAndQuitContract()
        {
            // Arrange
            PauseMenuState state = new PauseMenuState();
            string actualTitle = string.Concat(PauseMenuState.MenuTitleText);
            string actualResume = string.Concat(PauseMenuState.ResumeOptionLabel);
            string actualCharacterPrefix = string.Concat(PauseMenuState.CharacterOptionPrefix);
            string actualQuit = string.Concat(PauseMenuState.QuitOptionLabel);

            // Assert
            Assert.AreEqual("PAUSED", actualTitle);
            Assert.AreEqual("Resume", actualResume);
            Assert.AreEqual("Character: ", actualCharacterPrefix);
            Assert.AreEqual("Quit", actualQuit);
            Assert.IsFalse(state.IsOpen);
            Assert.IsFalse(state.IsQuitRequested);
            Assert.AreEqual(CharacterModelVariant.Female, state.SelectedCharacterVariant);
            Assert.AreEqual("Character: Female", PauseMenuState.FormatCharacterOptionLabel(CharacterModelVariant.Female));
            Assert.AreEqual("Character: Male", PauseMenuState.FormatCharacterOptionLabel(CharacterModelVariant.Male));
            Assert.AreEqual("Character: Female", PauseMenuState.FormatCharacterOptionLabel((CharacterModelVariant)77));
            Assert.AreEqual(CharacterModelVariant.Male, state.CycleSelectedCharacterVariant());
            Assert.AreEqual(CharacterModelVariant.Male, state.SelectedCharacterVariant);
            Assert.AreEqual(CharacterModelVariant.Female, state.SetSelectedCharacterVariant((CharacterModelVariant)77));
            Assert.IsTrue(PauseMenuState.ShouldCaptureMouse(false));
            Assert.IsFalse(PauseMenuState.ShouldCaptureMouse(true));
        }
        #endregion PauseMenuState_DefaultAndOptionLabels_MatchResumeAndQuitContract

        #region PauseMenuState_EscapeResumeAndQuitTransitions_AreDeterministic
        /// <summary>
        /// Verifies <c>Escape</c> open/close toggling, <c>Resume</c> dismissal, and <c>Quit</c> terminal locking.
        /// </summary>
        [TestMethod]
        public void PauseMenuState_EscapeResumeAndQuitTransitions_AreDeterministic()
        {
            // Arrange
            PauseMenuState state = new PauseMenuState();

            // Act & Assert: Escape opens menu
            bool afterFirstEscape = state.ToggleEscape();
            Assert.IsTrue(afterFirstEscape);
            Assert.IsTrue(state.IsOpen);

            // Resume closes menu
            bool afterResume = state.Resume();
            Assert.IsFalse(afterResume);
            Assert.IsFalse(state.IsOpen);

            // Escape opens and second Escape closes menu
            Assert.IsTrue(state.ToggleEscape());
            Assert.IsFalse(state.ToggleEscape());
            Assert.IsFalse(state.IsOpen);

            // Explicit Open followed by Quit locks out reopening
            Assert.IsTrue(state.Open());
            Assert.IsTrue(state.IsOpen);
            Assert.IsTrue(state.RequestQuit());
            Assert.IsFalse(state.IsOpen);
            Assert.IsTrue(state.IsQuitRequested);
            Assert.IsFalse(state.Open());
            Assert.IsFalse(state.ToggleEscape());
        }
        #endregion PauseMenuState_EscapeResumeAndQuitTransitions_AreDeterministic

        #region PauseService_SystemAndTacticalPauseTransitions_FireEventsIdempotently
        /// <summary>
        /// Verifies <see cref="PauseService"/> system pause, tactical pause, <c>GameplayTimeScale</c>,
        /// idempotent event emission, <c>ResetAll</c>, and structured log output outside Godot.
        /// </summary>
        [TestMethod]
        public void PauseService_SystemAndTacticalPauseTransitions_FireEventsIdempotently()
        {
            // Arrange
            ILogService logService = new Log4NetLogService("BodyFPSPauseTest");
            IPauseService pauseService = new PauseService(logService);
            List<(bool SystemPaused, bool TacticalPaused)> recordedEvents = new List<(bool SystemPaused, bool TacticalPaused)>();
            pauseService.PauseStateChanged += (sys, tac) => recordedEvents.Add((sys, tac));

            // Assert initial defaults
            Assert.IsFalse(pauseService.IsSystemPaused);
            Assert.IsFalse(pauseService.IsTacticalPaused);
            Assert.AreEqual(1.0f, pauseService.GameplayTimeScale, 1e-4f);

            // Act: Enable system pause + duplicate call (idempotency)
            pauseService.SetSystemPause(true);
            pauseService.SetSystemPause(true);

            Assert.IsTrue(pauseService.IsSystemPaused);
            Assert.AreEqual(0.0f, pauseService.GameplayTimeScale, 1e-4f);
            Assert.HasCount(1, recordedEvents);
            Assert.AreEqual((true, false), recordedEvents[0]);

            // Toggle system pause off
            pauseService.ToggleSystemPause();
            Assert.IsFalse(pauseService.IsSystemPaused);
            Assert.AreEqual(1.0f, pauseService.GameplayTimeScale, 1e-4f);
            Assert.HasCount(2, recordedEvents);
            Assert.AreEqual((false, false), recordedEvents[1]);

            // Tactical pause + ResetAll
            pauseService.ToggleTacticalPause();
            pauseService.SetTacticalPause(true);
            Assert.IsTrue(pauseService.IsTacticalPaused);
            Assert.AreEqual(0.0f, pauseService.GameplayTimeScale, 1e-4f);
            Assert.HasCount(3, recordedEvents);
            Assert.AreEqual((false, true), recordedEvents[2]);

            pauseService.SetSystemPause(true);
            Assert.HasCount(4, recordedEvents);
            Assert.AreEqual((true, true), recordedEvents[3]);

            pauseService.ResetAll();
            pauseService.ResetAll();
            Assert.IsFalse(pauseService.IsSystemPaused);
            Assert.IsFalse(pauseService.IsTacticalPaused);
            Assert.AreEqual(1.0f, pauseService.GameplayTimeScale, 1e-4f);
            Assert.HasCount(5, recordedEvents);
            Assert.AreEqual((false, false), recordedEvents[4]);

            string[] recentLogs = GodotAppender.GetRecentLogs(20);
            Assert.IsTrue(recentLogs.Any(line => line.Contains("All pause states reset.", StringComparison.Ordinal)));
        }
        #endregion PauseService_SystemAndTacticalPauseTransitions_FireEventsIdempotently

        #region PauseService_MockedContract_SupportsMoqVerification
        /// <summary>
        /// Verifies <see cref="IPauseService"/> contract mocking via <see cref="Moq.Mock{T}"/>.
        /// </summary>
        [TestMethod]
        public void PauseService_MockedContract_SupportsMoqVerification()
        {
            // Arrange
            Mock<IPauseService> mockPause = new Mock<IPauseService>();
            mockPause.Setup(p => p.IsSystemPaused).Returns(true);
            mockPause.Setup(p => p.GameplayTimeScale).Returns(0.0f);

            // Act
            IPauseService service = mockPause.Object;
            service.SetSystemPause(true);
            service.ResetAll();

            // Assert
            Assert.IsTrue(service.IsSystemPaused);
            Assert.AreEqual(0.0f, service.GameplayTimeScale, 1e-4f);
            mockPause.Verify(p => p.SetSystemPause(true), Times.Once);
            mockPause.Verify(p => p.ResetAll(), Times.Once);
        }
        #endregion PauseService_MockedContract_SupportsMoqVerification

        #region ScrPauseMenuScene_OnDiskContract_ContainsResumeAndQuitButtonsAndZeroThemeOverrides
        /// <summary>
        /// Verifies that <c>ScrPauseMenu.tscn</c>, <c>Default.tres</c>, and <c>SysMainGameWindow.tscn</c>
        /// exist on disk, expose all M3 desktop controls (<c>Resume</c>, <c>Character: Female...</c>,
        /// sensitivity slider, invert-Y, window mode, reset position, <c>Quit</c>, and version footer)
        /// with exact cyclic focus neighbors under <c>process_mode = 3</c>, mount cleanly under <c>UILayer</c>,
        /// and contain zero inline <c>theme_override_*</c> properties.
        /// </summary>
        [TestMethod]
        public void ScrPauseMenuScene_OnDiskContract_ContainsResumeAndQuitButtonsAndZeroThemeOverrides()
        {
            // Arrange
            string repoRoot = this.FindRepositoryRoot();
            string pauseScenePath = Path.Combine(repoRoot, "src", "Runtime", "UI", "Menus", "PauseMenu", "ScrPauseMenu.tscn");
            string pauseScriptPath = Path.Combine(repoRoot, "src", "Runtime", "UI", "Menus", "PauseMenu", "ScrPauseMenuController.cs");
            string themePath = Path.Combine(repoRoot, "src", "Runtime", "UI", "Themes", "Default.tres");
            string mainScenePath = Path.Combine(repoRoot, "src", "Runtime", "Core", "MainWindow", "SysMainGameWindow.tscn");

            // Assert existence
            Assert.IsTrue(File.Exists(pauseScenePath), $"Missing ScrPauseMenu.tscn: {pauseScenePath}");
            Assert.IsTrue(File.Exists(pauseScriptPath), $"Missing ScrPauseMenuController.cs: {pauseScriptPath}");
            Assert.IsTrue(File.Exists(themePath), $"Missing Default.tres: {themePath}");
            Assert.IsTrue(File.Exists(mainScenePath), $"Missing SysMainGameWindow.tscn: {mainScenePath}");

            // Act
            string pauseSceneText = File.ReadAllText(pauseScenePath);
            string mainSceneText = File.ReadAllText(mainScenePath);

            // Assert ScrPauseMenu.tscn structure, desktop controls, cyclic focus & zero inline theme_override_*
            Assert.IsTrue(pauseSceneText.Contains("process_mode = 3", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("res://UI/Themes/Default.tres", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("res://UI/Menus/PauseMenu/ScrPauseMenuController.cs", StringComparison.Ordinal));

            Assert.IsTrue(pauseSceneText.Contains("name=\"ResumeButton\" type=\"Button\"", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("text = \"Resume\"", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("name=\"CharacterButton\" type=\"Button\"", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("text = \"Character: Female...\"", StringComparison.Ordinal));

            Assert.IsTrue(pauseSceneText.Contains("name=\"SensitivityRow\" type=\"HBoxContainer\"", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("name=\"SensitivitySlider\" type=\"HSlider\"", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("min_value = 0.2", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("max_value = 3.0", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("step = 0.05", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("name=\"SensitivityValueLabel\" type=\"Label\"", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("text = \"1.00x\"", StringComparison.Ordinal));

            Assert.IsTrue(pauseSceneText.Contains("name=\"InvertYCheckButton\" type=\"CheckButton\"", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("text = \"Invert Y-Axis\"", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("name=\"WindowModeButton\" type=\"Button\"", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("text = \"Display: Windowed (1280x720)\"", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("name=\"ResetPositionButton\" type=\"Button\"", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("text = \"Reset Position\"", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("name=\"QuitButton\" type=\"Button\"", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("text = \"Quit\"", StringComparison.Ordinal));

            Assert.IsTrue(pauseSceneText.Contains("name=\"VersionFooterLabel\" type=\"Label\"", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("theme_type_variation = &\"PauseFooterLabel\"", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("text = \"BodyFPS v1.0.0+1000 • Godot 4.7.2 (.NET 10)\"", StringComparison.Ordinal));

            // Cyclic vertical focus neighbor chain
            Assert.IsTrue(pauseSceneText.Contains("focus_neighbor_top = NodePath(\"../QuitButton\")", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("focus_neighbor_bottom = NodePath(\"../CharacterButton\")", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("focus_neighbor_top = NodePath(\"../ResumeButton\")", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("focus_neighbor_bottom = NodePath(\"../SensitivityRow/SensitivitySlider\")", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("focus_neighbor_top = NodePath(\"../../CharacterButton\")", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("focus_neighbor_bottom = NodePath(\"../../InvertYCheckButton\")", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("focus_neighbor_top = NodePath(\"../SensitivityRow/SensitivitySlider\")", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("focus_neighbor_bottom = NodePath(\"../WindowModeButton\")", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("focus_neighbor_top = NodePath(\"../InvertYCheckButton\")", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("focus_neighbor_bottom = NodePath(\"../ResetPositionButton\")", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("focus_neighbor_top = NodePath(\"../WindowModeButton\")", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("focus_neighbor_bottom = NodePath(\"../QuitButton\")", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("focus_neighbor_top = NodePath(\"../ResetPositionButton\")", StringComparison.Ordinal));
            Assert.IsTrue(pauseSceneText.Contains("focus_neighbor_bottom = NodePath(\"../ResumeButton\")", StringComparison.Ordinal));

            Assert.IsFalse(pauseSceneText.Contains("theme_override_", StringComparison.Ordinal));

            // Assert SysMainGameWindow.tscn mounting & process_mode isolation
            Assert.IsTrue(mainSceneText.Contains("res://UI/ShowcaseOverlay/UiShowcaseOverlay.tscn", StringComparison.Ordinal));
            Assert.IsTrue(mainSceneText.Contains("res://UI/Menus/PauseMenu/ScrPauseMenu.tscn", StringComparison.Ordinal));
            Assert.IsTrue(mainSceneText.Contains("res://UI/Menus/CharacterSelect/ScrCharacterSelect.tscn", StringComparison.Ordinal));
            Assert.IsTrue(mainSceneText.Contains("[node name=\"UiShowcaseOverlay\" parent=\"UILayer\"", StringComparison.Ordinal));
            Assert.IsTrue(mainSceneText.Contains("[node name=\"ScrPauseMenu\" parent=\"UILayer\"", StringComparison.Ordinal));
            Assert.IsTrue(mainSceneText.Contains("[node name=\"ScrCharacterSelect\" parent=\"UILayer\"", StringComparison.Ordinal));
            Assert.IsTrue(mainSceneText.Contains("visible = false", StringComparison.Ordinal));
            Assert.IsTrue(mainSceneText.Contains("process_mode = 1", StringComparison.Ordinal));
        }
        #endregion ScrPauseMenuScene_OnDiskContract_ContainsResumeAndQuitButtonsAndZeroThemeOverrides

        #region CharacterSelectionService_CyclePersistFeatureGateAndHeadroomRevert_BehavesDeterministically
        /// <summary>
        /// Verifies <see cref="CharacterSelectionService"/> default <c>Female</c> state, idempotent <c>VariantChanged</c>
        /// emissions, persistence delegate read/write round-tripping, subscriber headroom revert handling,
        /// and <see cref="IFeatureService.IsCharacterSelectionEnabled"/> gating.
        /// </summary>
        [TestMethod]
        public void CharacterSelectionService_CyclePersistFeatureGateAndHeadroomRevert_BehavesDeterministically()
        {
            // Arrange
            ILogService logService = new Log4NetLogService("BodyFPSCharacterTest");
            IFeatureService defaultFeatures = new FeatureService();
            string? storedValue = null;
            List<string> persistedWrites = new List<string>();
            CharacterSelectionService service = new CharacterSelectionService(
                defaultFeatures,
                logService,
                () => storedValue,
                written =>
                {
                    storedValue = written;
                    persistedWrites.Add(written);
                });

            List<CharacterModelVariant> recordedVariants = new List<CharacterModelVariant>();
            List<CharacterRigProfile> recordedProfiles = new List<CharacterRigProfile>();
            service.VariantChanged += variant => recordedVariants.Add(variant);
            service.ProfileChanged += profile => recordedProfiles.Add(profile);

            // Assert initial Female default
            Assert.AreEqual(CharacterModelVariant.Female, service.CurrentVariant);
            Assert.AreEqual(1.57f, service.CurrentProfile.EyeHeightMeters, 1e-4f);

            // Duplicate Female set is idempotent (0 events, 0 writes)
            Assert.IsTrue(service.SetVariant(CharacterModelVariant.Female, true));
            Assert.IsEmpty(recordedVariants);
            Assert.IsEmpty(recordedProfiles);
            Assert.IsEmpty(persistedWrites);

            // Cycle to Male -> emits 1 event & persists "Male"
            CharacterModelVariant afterFirstCycle = service.CycleVariant(true);
            Assert.AreEqual(CharacterModelVariant.Male, afterFirstCycle);
            Assert.AreEqual(CharacterModelVariant.Male, service.CurrentVariant);
            Assert.AreEqual(1.72f, service.CurrentProfile.EyeHeightMeters, 1e-4f);
            Assert.HasCount(1, recordedVariants);
            Assert.HasCount(1, recordedProfiles);
            Assert.AreEqual(CharacterModelVariant.Male, recordedVariants[0]);
            Assert.AreEqual("Male", recordedProfiles[0].ProfileId);
            Assert.HasCount(1, persistedWrites);
            Assert.AreEqual("Male", persistedWrites[0]);

            // Duplicate Male set is idempotent
            Assert.IsTrue(service.SetVariant(CharacterModelVariant.Male, true));
            Assert.HasCount(1, recordedVariants);
            Assert.HasCount(1, recordedProfiles);
            Assert.HasCount(1, persistedWrites);

            // Reload from persisted "Male" reader
            CharacterSelectionService restoredService = new CharacterSelectionService(
                defaultFeatures,
                logService,
                () => storedValue,
                null);
            Assert.AreEqual(CharacterModelVariant.Male, restoredService.CurrentVariant);

            // Non-persisted cycle back to Female leaves storedValue untouched
            Assert.AreEqual(CharacterModelVariant.Female, service.CycleVariant(false));
            Assert.HasCount(2, recordedVariants);
            Assert.HasCount(2, recordedProfiles);
            Assert.HasCount(1, persistedWrites);
            Assert.AreEqual("Male", storedValue);

            // [CRIT-02] Pre-mutation transition validator rejects Female -> Male with ZERO events and ZERO persistence writes
            int eventsBeforeRejection = recordedVariants.Count;
            int profilesBeforeRejection = recordedProfiles.Count;
            int writesBeforeRejection = persistedWrites.Count;
            Func<CharacterRigProfile, CharacterTransitionValidation> rejectMaleValidator = candidate =>
            {
                CharacterTransitionValidation validation = candidate.Variant == CharacterModelVariant.Male
                    ? CharacterTransitionValidation.Rejected("Insufficient headroom (requires 1.87 m)")
                    : CharacterTransitionValidation.Allowed();
                return validation;
            };

            service.RegisterTransitionValidator(rejectMaleValidator);
            Assert.IsFalse(service.CanSelectVariant(CharacterModelVariant.Male, out string? rejectionReason));
            Assert.AreEqual("Insufficient headroom (requires 1.87 m)", rejectionReason);

            bool rejectedVariantResult = service.SetVariant(CharacterModelVariant.Male, true);
            bool rejectedProfileResult = service.SetProfile("Male", true);

            Assert.IsFalse(rejectedVariantResult);
            Assert.IsFalse(rejectedProfileResult);
            Assert.AreEqual(CharacterModelVariant.Female, service.CurrentVariant);
            Assert.HasCount(eventsBeforeRejection, recordedVariants);
            Assert.HasCount(profilesBeforeRejection, recordedProfiles);
            Assert.HasCount(writesBeforeRejection, persistedWrites);

            // Unregistering validator restores transition eligibility
            service.UnregisterTransitionValidator(rejectMaleValidator);
            Assert.IsTrue(service.CanSelectVariant(CharacterModelVariant.Male).IsAllowed);
            Assert.IsTrue(service.SetProfile("Male", true));
            Assert.AreEqual(CharacterModelVariant.Male, service.CurrentVariant);
            Assert.HasCount(eventsBeforeRejection + 1, recordedVariants);
            Assert.HasCount(profilesBeforeRejection + 1, recordedProfiles);
            Assert.HasCount(writesBeforeRejection + 1, persistedWrites);

            // Disabled feature flag enforces Female and rejects Male
            Mock<IFeatureService> disabledFeatures = new Mock<IFeatureService>();
            disabledFeatures.Setup(f => f.IsCharacterSelectionEnabled).Returns(false);
            CharacterSelectionService gatedService = new CharacterSelectionService(
                disabledFeatures.Object,
                logService,
                () => "Male",
                null);

            Assert.AreEqual(CharacterModelVariant.Female, gatedService.CurrentVariant);
            Assert.IsFalse(gatedService.SetVariant(CharacterModelVariant.Male, true));
            Assert.AreEqual(CharacterModelVariant.Female, gatedService.CycleVariant(true));
        }
        #endregion CharacterSelectionService_CyclePersistFeatureGateAndHeadroomRevert_BehavesDeterministically

        #region PauseMenuState_TwoLevelModalStack_NavigatesDeterministically
        /// <summary>
        /// Verifies the two-level <see cref="PauseModalView"/> stack (<c>Hidden -&gt; PauseRoot -&gt; CharacterSelect -&gt; PauseRoot</c>),
        /// single-level <c>Escape</c> pop behavior without unpausing, and <see cref="PauseMenuState.FormatCharacterMenuEntryLabel"/>.
        /// </summary>
        [TestMethod]
        public void PauseMenuState_TwoLevelModalStack_NavigatesDeterministically()
        {
            // Arrange
            PauseMenuState state = new PauseMenuState();

            // Assert initial hidden state
            Assert.AreEqual(PauseModalView.Hidden, state.CurrentView);
            Assert.IsFalse(state.IsOpen);
            Assert.AreEqual(PauseModalView.Hidden, state.OpenCharacterSelect());

            // Open PauseRoot -> open CharacterSelect
            Assert.IsTrue(state.ToggleEscape());
            Assert.AreEqual(PauseModalView.PauseRoot, state.CurrentView);
            Assert.AreEqual(PauseModalView.CharacterSelect, state.OpenCharacterSelect());
            Assert.IsTrue(state.IsOpen);

            // Escape from CharacterSelect pops ONE level back to PauseRoot while keeping pause active
            Assert.IsTrue(state.ToggleEscape());
            Assert.AreEqual(PauseModalView.PauseRoot, state.CurrentView);
            Assert.IsTrue(state.IsOpen);

            // Reopen CharacterSelect and dismiss via CloseCharacterSelect -> PauseRoot -> Resume -> Hidden
            Assert.AreEqual(PauseModalView.CharacterSelect, state.OpenCharacterSelect());
            Assert.AreEqual(PauseModalView.PauseRoot, state.CloseCharacterSelect());
            Assert.IsFalse(state.Resume());
            Assert.AreEqual(PauseModalView.Hidden, state.CurrentView);

            // Quit locks out OpenCharacterSelect
            Assert.IsTrue(state.Open());
            Assert.IsTrue(state.RequestQuit());
            Assert.AreEqual(PauseModalView.Hidden, state.OpenCharacterSelect());

            // Label formatting
            Assert.AreEqual("Character: Female...", PauseMenuState.FormatCharacterMenuEntryLabel(CharacterCatalog.FemaleProfile, 0, 2));
            Assert.AreEqual("Character: Male...", PauseMenuState.FormatCharacterMenuEntryLabel(CharacterCatalog.MaleProfile, 1, 2));
        }
        #endregion PauseMenuState_TwoLevelModalStack_NavigatesDeterministically

        #region PauseService_ModalCoordinatorRegistration_TracksOwnershipAndHandlesNullDuplicates
        /// <summary>
        /// Verifies <see cref="PauseService.HasModalCoordinator"/> ownership tracking across
        /// <see cref="PauseService.RegisterModalCoordinator"/> and <see cref="PauseService.UnregisterModalCoordinator"/>
        /// including null and duplicate coordinator calls.
        /// </summary>
        [TestMethod]
        public void PauseService_ModalCoordinatorRegistration_TracksOwnershipAndHandlesNullDuplicates()
        {
            // Arrange
            IPauseService pauseService = new PauseService();
            object coordinatorA = new object();
            object coordinatorB = new object();

            // Assert initial empty state
            Assert.IsFalse(pauseService.HasModalCoordinator);

            // Null registration is ignored safely
            pauseService.RegisterModalCoordinator(null!);
            Assert.IsFalse(pauseService.HasModalCoordinator);

            // Registering coordinatorA (and duplicate) enables ownership
            pauseService.RegisterModalCoordinator(coordinatorA);
            pauseService.RegisterModalCoordinator(coordinatorA);
            Assert.IsTrue(pauseService.HasModalCoordinator);

            // Registering coordinatorB retains ownership until both unregister
            pauseService.RegisterModalCoordinator(coordinatorB);
            pauseService.UnregisterModalCoordinator(null!);
            pauseService.UnregisterModalCoordinator(coordinatorA);
            Assert.IsTrue(pauseService.HasModalCoordinator);

            // Unregistering coordinatorB (and duplicate unregister) clears ownership
            pauseService.UnregisterModalCoordinator(coordinatorB);
            pauseService.UnregisterModalCoordinator(coordinatorB);
            Assert.IsFalse(pauseService.HasModalCoordinator);
        }
        #endregion PauseService_ModalCoordinatorRegistration_TracksOwnershipAndHandlesNullDuplicates

        #region PauseService_TacticalPauseFeatureGate_BlocksWhenCombatPauseDisabledAndAllowsWhenEnabled
        /// <summary>
        /// Verifies that <see cref="PauseService.SetTacticalPause"/> is gated to a no-op when
        /// <see cref="IFeatureService.IsCombatPauseEnabled"/> is <c>false</c> and allowed when <c>true</c>.
        /// </summary>
        [TestMethod]
        public void PauseService_TacticalPauseFeatureGate_BlocksWhenCombatPauseDisabledAndAllowsWhenEnabled()
        {
            // Arrange: CombatPause disabled
            Mock<IFeatureService> disabledFeatures = new Mock<IFeatureService>();
            disabledFeatures.Setup(f => f.IsCombatPauseEnabled).Returns(false);
            IPauseService gatedPauseService = new PauseService(null, disabledFeatures.Object);
            List<(bool SystemPaused, bool TacticalPaused)> gatedEvents = new List<(bool SystemPaused, bool TacticalPaused)>();
            gatedPauseService.PauseStateChanged += (sys, tac) => gatedEvents.Add((sys, tac));

            // Act
            gatedPauseService.SetTacticalPause(true);
            gatedPauseService.ToggleTacticalPause();

            // Assert: tactical pause stays false with 0 events, while system pause remains functional
            Assert.IsFalse(gatedPauseService.IsTacticalPaused);
            Assert.AreEqual(1.0f, gatedPauseService.GameplayTimeScale, 1e-4f);
            Assert.IsEmpty(gatedEvents);

            gatedPauseService.SetSystemPause(true);
            Assert.IsTrue(gatedPauseService.IsSystemPaused);
            Assert.AreEqual(0.0f, gatedPauseService.GameplayTimeScale, 1e-4f);
            Assert.HasCount(1, gatedEvents);

            // Arrange: CombatPause enabled
            Mock<IFeatureService> enabledFeatures = new Mock<IFeatureService>();
            enabledFeatures.Setup(f => f.IsCombatPauseEnabled).Returns(true);
            IPauseService allowedPauseService = new PauseService(null, enabledFeatures.Object);
            List<(bool SystemPaused, bool TacticalPaused)> allowedEvents = new List<(bool SystemPaused, bool TacticalPaused)>();
            allowedPauseService.PauseStateChanged += (sys, tac) => allowedEvents.Add((sys, tac));

            // Act
            allowedPauseService.SetTacticalPause(true);

            // Assert
            Assert.IsTrue(allowedPauseService.IsTacticalPaused);
            Assert.AreEqual(0.0f, allowedPauseService.GameplayTimeScale, 1e-4f);
            Assert.HasCount(1, allowedEvents);
            Assert.AreEqual((false, true), allowedEvents[0]);
        }
        #endregion PauseService_TacticalPauseFeatureGate_BlocksWhenCombatPauseDisabledAndAllowsWhenEnabled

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
