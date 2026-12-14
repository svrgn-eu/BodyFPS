#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Core.Services.Contracts;
using Core.Services.Implementations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Scripts.Core;

namespace Runtime.Tests
{
    /// <summary>
    /// Unit tests verifying core DI services (<see cref="GodotEngineHelper"/>, <see cref="Log4NetLogService"/>,
    /// <see cref="GodotAppender"/>, <see cref="GameVersionService"/>, and <see cref="IFeatureService"/>) outside Godot.
    /// </summary>
    [TestClass]
    [TestCategory("Unit")]
    [DoNotParallelize]
    public class CoreServicesTests
    {
        #region Construction

        #region CoreServicesTests
        /// <summary>
        /// Initializes a new instance of the <see cref="CoreServicesTests"/> class.
        /// </summary>
        public CoreServicesTests()
        {
        }
        #endregion CoreServicesTests

        #endregion Construction

        #region Methods

        #region GodotEngineHelper_InTestHost_ReturnsFalse
        /// <summary>
        /// Verifies that <see cref="GodotEngineHelper.IsEngineInitialized"/> safely reports <c>false</c> under <c>dotnet test</c>.
        /// </summary>
        [TestMethod]
        public void GodotEngineHelper_InTestHost_ReturnsFalse()
        {
            // Act
            bool initialized = GodotEngineHelper.IsEngineInitialized();

            // Assert
            Assert.IsFalse(initialized);
        }
        #endregion GodotEngineHelper_InTestHost_ReturnsFalse

        #region GameVersionService_DefaultOverrides_FormatsSemVer
        /// <summary>
        /// Verifies that <see cref="GameVersionService"/> formats SemVer 2.0 strings cleanly outside Godot.
        /// </summary>
        [TestMethod]
        public void GameVersionService_DefaultOverrides_FormatsSemVer()
        {
            // Arrange
            IGameVersionService defaultService = new GameVersionService();
            IGameVersionService customService = new GameVersionService("0.2.5", "2048");

            // Assert
            Assert.AreEqual("1.0.0", defaultService.Version);
            Assert.AreEqual("1000", defaultService.BuildNumber);
            Assert.AreEqual("v1.0.0+1000", defaultService.FullVersion);

            Assert.AreEqual("0.2.5", customService.Version);
            Assert.AreEqual("2048", customService.BuildNumber);
            Assert.AreEqual("v0.2.5+2048", customService.FullVersion);
        }
        #endregion GameVersionService_DefaultOverrides_FormatsSemVer

        #region Log4NetLogService_HeadlessLogging_AppendsToGodotAppenderRingBuffer
        /// <summary>
        /// Verifies that <see cref="Log4NetLogService"/> initializes without <see cref="PlatformNotSupportedException"/>
        /// or <see cref="NullReferenceException"/> and records formatted messages in <see cref="GodotAppender"/>.
        /// </summary>
        [TestMethod]
        public void Log4NetLogService_HeadlessLogging_AppendsToGodotAppenderRingBuffer()
        {
            // Arrange
            string marker = $"BodyFPS_LogTest_{Guid.NewGuid():N}";
            ILogService logService = new Log4NetLogService("BodyFPSTest");

            // Act
            logService.Info<CoreServicesTests>(marker);
            logService.LogWarning($"{marker}_Warn", "UnitTest");
            string[] recentLogs = GodotAppender.GetRecentLogs(20);

            // Assert
            Assert.IsTrue(recentLogs.Any(line => line.Contains(marker, StringComparison.Ordinal)));
            Assert.IsTrue(recentLogs.Any(line => line.Contains($"{marker}_Warn", StringComparison.Ordinal)));
        }
        #endregion Log4NetLogService_HeadlessLogging_AppendsToGodotAppenderRingBuffer

        #region FeatureService_MockedContract_ReturnsConfiguredFlags
        /// <summary>
        /// Verifies <see cref="IFeatureService"/> contract interaction via <see cref="Moq.Mock{T}"/>.
        /// </summary>
        [TestMethod]
        public void FeatureService_MockedContract_ReturnsConfiguredFlags()
        {
            // Arrange
            Mock<IFeatureService> mockFeature = new Mock<IFeatureService>();
            mockFeature.Setup(f => f.IsJumpingEnabled).Returns(true);
            mockFeature.Setup(f => f.IsCrouchingEnabled).Returns(true);
            mockFeature.Setup(f => f.IsSprintingEnabled).Returns(true);
            mockFeature.Setup(f => f.IsDebugToolsEnabled).Returns(true);
            mockFeature.Setup(f => f.IsCrosshairEnabled).Returns(true);
            mockFeature.Setup(f => f.IsCharacterSelectionEnabled).Returns(true);
            mockFeature.Setup(f => f.IsShowcaseOverlayEnabled).Returns(true);
            mockFeature.Setup(f => f.IsFeatureEnabled("EnableJumping")).Returns(true);
            mockFeature.Setup(f => f.IsFeatureEnabled("EnableCrouching")).Returns(true);
            mockFeature.Setup(f => f.IsFeatureEnabled("EnableSprinting")).Returns(true);
            mockFeature.Setup(f => f.IsFeatureEnabled("EnableDebugTools")).Returns(true);
            mockFeature.Setup(f => f.IsFeatureEnabled("ShowCrosshair")).Returns(true);
            mockFeature.Setup(f => f.IsFeatureEnabled("EnableCharacterSelection")).Returns(true);
            mockFeature.Setup(f => f.IsFeatureEnabled("EnableShowcaseOverlay")).Returns(true);

            // Act
            IFeatureService featureService = mockFeature.Object;

            // Assert
            Assert.IsTrue(featureService.IsJumpingEnabled);
            Assert.IsTrue(featureService.IsCrouchingEnabled);
            Assert.IsTrue(featureService.IsSprintingEnabled);
            Assert.IsTrue(featureService.IsDebugToolsEnabled);
            Assert.IsTrue(featureService.IsCrosshairEnabled);
            Assert.IsTrue(featureService.IsCharacterSelectionEnabled);
            Assert.IsTrue(featureService.IsShowcaseOverlayEnabled);
            Assert.IsTrue(featureService.IsFeatureEnabled("EnableJumping"));
            Assert.IsTrue(featureService.IsFeatureEnabled("EnableCrouching"));
            Assert.IsTrue(featureService.IsFeatureEnabled("EnableSprinting"));
            Assert.IsTrue(featureService.IsFeatureEnabled("EnableDebugTools"));
            Assert.IsTrue(featureService.IsFeatureEnabled("ShowCrosshair"));
            Assert.IsTrue(featureService.IsFeatureEnabled("EnableCharacterSelection"));
            Assert.IsTrue(featureService.IsFeatureEnabled("EnableShowcaseOverlay"));
            mockFeature.Verify(f => f.IsFeatureEnabled("EnableJumping"), Times.Once);
            mockFeature.Verify(f => f.IsFeatureEnabled("EnableCrouching"), Times.Once);
            mockFeature.Verify(f => f.IsFeatureEnabled("EnableSprinting"), Times.Once);
            mockFeature.Verify(f => f.IsFeatureEnabled("EnableDebugTools"), Times.Once);
            mockFeature.Verify(f => f.IsFeatureEnabled("ShowCrosshair"), Times.Once);
            mockFeature.Verify(f => f.IsFeatureEnabled("EnableCharacterSelection"), Times.Once);
            mockFeature.Verify(f => f.IsFeatureEnabled("EnableShowcaseOverlay"), Times.Once);
        }
        #endregion FeatureService_MockedContract_ReturnsConfiguredFlags

        #region FeatureService_HeadlessConstruction_ResolvesExpectedDefaults
        /// <summary>
        /// Verifies real <see cref="FeatureService"/> instantiation, property accessors, and unknown/empty key guards outside Godot.
        /// </summary>
        [TestMethod]
        public void FeatureService_HeadlessConstruction_ResolvesExpectedDefaults()
        {
            // Arrange
            IFeatureService featureService = new FeatureService();

            // Act & Assert
            Assert.IsTrue(featureService.IsCombatPauseEnabled);
            Assert.IsTrue(featureService.IsJumpingEnabled);
            Assert.IsTrue(featureService.IsCrouchingEnabled);
            Assert.IsTrue(featureService.IsSprintingEnabled);
            Assert.IsTrue(featureService.IsChromaticAberrationEnabled);
            Assert.IsFalse(featureService.IsGlitchEffectEnabled);
            Assert.IsTrue(featureService.IsDebugToolsEnabled);
            Assert.IsTrue(featureService.IsMusicEnabled);
            Assert.IsTrue(featureService.IsCrosshairEnabled);
            Assert.IsTrue(featureService.IsCharacterSelectionEnabled);
            Assert.IsTrue(featureService.IsShowcaseOverlayEnabled);

            Assert.IsTrue(featureService.IsFeatureEnabled("CombatPause"));
            Assert.IsTrue(featureService.IsFeatureEnabled("EnableJumping"));
            Assert.IsTrue(featureService.IsFeatureEnabled("EnableCrouching"));
            Assert.IsTrue(featureService.IsFeatureEnabled("EnableSprinting"));
            Assert.IsTrue(featureService.IsFeatureEnabled("ChromaticAberration"));
            Assert.IsFalse(featureService.IsFeatureEnabled("GlitchEffect"));
            Assert.IsTrue(featureService.IsFeatureEnabled("EnableDebugTools"));
            Assert.IsTrue(featureService.IsFeatureEnabled("EnableMusic"));
            Assert.IsTrue(featureService.IsFeatureEnabled("ShowCrosshair"));
            Assert.IsTrue(featureService.IsFeatureEnabled("EnableCharacterSelection"));
            Assert.IsTrue(featureService.IsFeatureEnabled("EnableShowcaseOverlay"));
            Assert.IsFalse(featureService.IsFeatureEnabled("NonExistentFlag"));
            Assert.IsFalse(featureService.IsFeatureEnabled(string.Empty));
            Assert.IsFalse(featureService.IsFeatureEnabled(null!));
        }
        #endregion FeatureService_HeadlessConstruction_ResolvesExpectedDefaults

        #region GameVersionService_WhitespaceAndTrimmableOverrides_HandlesEdgeCases
        /// <summary>
        /// Verifies that <see cref="GameVersionService"/> falls back to defaults on whitespace/null overrides
        /// and trims surrounding whitespace from valid overrides.
        /// </summary>
        [TestMethod]
        public void GameVersionService_WhitespaceAndTrimmableOverrides_HandlesEdgeCases()
        {
            // Arrange
            IGameVersionService whitespaceService = new GameVersionService("   ", "\t\n");
            IGameVersionService trimmedService = new GameVersionService("  1.2.3  ", "  42  ");

            // Assert
            Assert.AreEqual("1.0.0", whitespaceService.Version);
            Assert.AreEqual("1000", whitespaceService.BuildNumber);
            Assert.AreEqual("v1.0.0+1000", whitespaceService.FullVersion);

            Assert.AreEqual("1.2.3", trimmedService.Version);
            Assert.AreEqual("42", trimmedService.BuildNumber);
            Assert.AreEqual("v1.2.3+42", trimmedService.FullVersion);
        }
        #endregion GameVersionService_WhitespaceAndTrimmableOverrides_HandlesEdgeCases

        #region GodotAppender_BoundaryCountsAndRingBufferEviction_RetainsLatest64
        /// <summary>
        /// Verifies that <see cref="GodotAppender.GetRecentLogs"/> handles zero/negative counts safely
        /// and evicts oldest entries when exceeding the 64-entry ring buffer capacity.
        /// </summary>
        [TestMethod]
        public void GodotAppender_BoundaryCountsAndRingBufferEviction_RetainsLatest64()
        {
            // Arrange
            string batchId = Guid.NewGuid().ToString("N");
            ILogService logService = new Log4NetLogService("BodyFPSRingTest");

            // Act
            string[] zeroLogs = GodotAppender.GetRecentLogs(0);
            string[] negativeLogs = GodotAppender.GetRecentLogs(-5);

            int index = 0;
            while (index < 70)
            {
                logService.Info($"RingEntry_{batchId}_{index:D2}");
                index++;
            }

            string[] retainedLogs = GodotAppender.GetRecentLogs(100);

            // Assert
            Assert.IsEmpty(zeroLogs);
            Assert.IsEmpty(negativeLogs);
            Assert.HasCount(64, retainedLogs);
            Assert.IsFalse(retainedLogs.Any(line => line.Contains($"RingEntry_{batchId}_00", StringComparison.Ordinal)));
            Assert.IsFalse(retainedLogs.Any(line => line.Contains($"RingEntry_{batchId}_05", StringComparison.Ordinal)));
            Assert.IsTrue(retainedLogs[0].Contains($"RingEntry_{batchId}_06", StringComparison.Ordinal));
            Assert.IsTrue(retainedLogs[^1].Contains($"RingEntry_{batchId}_69", StringComparison.Ordinal));
        }
        #endregion GodotAppender_BoundaryCountsAndRingBufferEviction_RetainsLatest64

        #region Log4NetLogService_AllLogLevelOverloads_RecordMessages
        /// <summary>
        /// Verifies that all <see cref="Log4NetLogService"/> level, generic, exception, and category overloads
        /// log cleanly to <see cref="GodotAppender"/>.
        /// </summary>
        [TestMethod]
        public void Log4NetLogService_AllLogLevelOverloads_RecordMessages()
        {
            // Arrange
            string token = Guid.NewGuid().ToString("N");
            ILogService logService = new Log4NetLogService("BodyFPSOverloadTest");
            InvalidOperationException sampleException = new InvalidOperationException("SampleException");

            // Act
            logService.Debug($"D1_{token}");
            logService.Debug<CoreServicesTests>($"D2_{token}");
            logService.Info($"I1_{token}");
            logService.Warn($"W1_{token}");
            logService.Warn<CoreServicesTests>($"W2_{token}");
            logService.Error($"E1_{token}");
            logService.Error<CoreServicesTests>($"E2_{token}");
            logService.Error($"E3_{token}", sampleException);
            logService.Error<CoreServicesTests>($"E4_{token}", sampleException);
            logService.Fatal($"F1_{token}");
            logService.Fatal<CoreServicesTests>($"F2_{token}");
            logService.Fatal($"F3_{token}", sampleException);
            logService.Fatal<CoreServicesTests>($"F4_{token}", sampleException);
            logService.LogDebug($"LD1_{token}", "DbgCat");
            logService.LogInfo($"LI1_{token}", null);
            logService.LogError($"LE1_{token}", "ErrCat");

            string[] recentLogs = GodotAppender.GetRecentLogs(64);
            string[] expectedFragments = new[]
            {
                $"D1_{token}",
                $"[CoreServicesTests] D2_{token}",
                $"I1_{token}",
                $"W1_{token}",
                $"[CoreServicesTests] W2_{token}",
                $"E1_{token}",
                $"[CoreServicesTests] E2_{token}",
                $"E3_{token}",
                $"[CoreServicesTests] E4_{token}",
                $"F1_{token}",
                $"[CoreServicesTests] F2_{token}",
                $"F3_{token}",
                $"[CoreServicesTests] F4_{token}",
                $"[DbgCat] LD1_{token}",
                $"LI1_{token}",
                $"[ErrCat] LE1_{token}",
            };

            // Assert
            foreach (string fragment in expectedFragments)
            {
                Assert.IsTrue(
                    recentLogs.Any(line => line.Contains(fragment, StringComparison.Ordinal)),
                    $"Expected log fragment not found: {fragment}");
            }
        }
        #endregion Log4NetLogService_AllLogLevelOverloads_RecordMessages

        #region CharacterSelectionService_MockedContract_SupportsMoqVerification
        /// <summary>
        /// Verifies <see cref="ICharacterSelectionService"/> contract interaction via <see cref="Moq.Mock{T}"/>.
        /// </summary>
        [TestMethod]
        public void CharacterSelectionService_MockedContract_SupportsMoqVerification()
        {
            // Arrange
            CharacterRigProfile maleProfile = FirstPersonKinematics.GetCharacterRigProfile(CharacterModelVariant.Male);
            Mock<ICharacterSelectionService> mockSelection = new Mock<ICharacterSelectionService>();
            mockSelection.Setup(s => s.CurrentVariant).Returns(CharacterModelVariant.Male);
            mockSelection.Setup(s => s.CurrentProfile).Returns(maleProfile);
            mockSelection.Setup(s => s.SetVariant(CharacterModelVariant.Male, true)).Returns(true);
            mockSelection.Setup(s => s.CycleVariant(true)).Returns(CharacterModelVariant.Female);

            // Act
            ICharacterSelectionService service = mockSelection.Object;
            bool setResult = service.SetVariant(CharacterModelVariant.Male, true);
            CharacterModelVariant cycled = service.CycleVariant(true);

            // Assert
            Assert.IsTrue(setResult);
            Assert.AreEqual(CharacterModelVariant.Male, service.CurrentVariant);
            Assert.AreEqual(1.72f, service.CurrentProfile.EyeHeightMeters, 1e-4f);
            Assert.AreEqual(CharacterModelVariant.Female, cycled);
            mockSelection.Verify(s => s.SetVariant(CharacterModelVariant.Male, true), Times.Once);
            mockSelection.Verify(s => s.CycleVariant(true), Times.Once);
        }
        #endregion CharacterSelectionService_MockedContract_SupportsMoqVerification

        #region SettingsService_SectionPreservationAndAutomationSuppression_BehavesDeterministically
        /// <summary>
        /// Verifies that <see cref="SettingsService"/> reads and preserves all INI sections
        /// (<c>[character]</c>, <c>[controls]</c>, <c>[display]</c>, <c>[onboarding]</c>, <c>[debug]</c>),
        /// clamps sensitivity, emits <see cref="ISettingsService.SettingsChanged"/> idempotently,
        /// suppresses disk writes under automation flags, and feeds <see cref="FeatureService"/>.
        /// </summary>
        [TestMethod]
        public void SettingsService_SectionPreservationAndAutomationSuppression_BehavesDeterministically()
        {
            // Arrange
            Dictionary<(string Section, string Key), object> store = new Dictionary<(string Section, string Key), object>
            {
                [(SettingsService.CharacterSection, SettingsService.VariantKey)] = "Male",
                [(SettingsService.ControlsSection, SettingsService.MouseSensitivityKey)] = 1.75f,
                [(SettingsService.ControlsSection, SettingsService.InvertYKey)] = true,
                [(SettingsService.DisplaySection, SettingsService.FullscreenKey)] = true,
                [(SettingsService.OnboardingSection, SettingsService.ShowControlsHintKey)] = false,
                [(SettingsService.DebugSection, SettingsService.DebugToolsKey)] = true
            };

            ILogService logService = new Log4NetLogService("BodyFPSSettingsTest");
            SettingsService service = new SettingsService(
                logService,
                (section, key, fallback) => store.TryGetValue((section, key), out object? existing) ? existing : fallback,
                (section, key, value) => store[(section, key)] = value,
                interactivePersistenceOverride: true,
                e2eInvocationOverride: false);

            int settingsChangedCount = 0;
            service.SettingsChanged += () => settingsChangedCount++;

            // Assert initial multi-section load
            Assert.AreEqual("Male", service.ActiveCharacterProfileId);
            Assert.AreEqual(1.75f, service.MouseSensitivityMultiplier, 1e-4f);
            Assert.IsTrue(service.InvertYAxis);
            Assert.IsTrue(service.IsFullscreen);
            Assert.IsFalse(service.ShowControlsHintOnStartup);
            Assert.IsTrue(service.IsDebugToolsOverrideEnabled);
            Assert.IsTrue(service.IsInteractivePersistenceEnabled);
            Assert.IsFalse(service.IsE2EInvocation);

            // Act: update sensitivity & invert-Y; verify clamping and preservation of sibling sections
            service.SetMouseSensitivityMultiplier(9.50f, true);
            service.SetMouseSensitivityMultiplier(3.00f, true);
            service.SetInvertYAxis(false, true);
            service.SetIsFullscreen(false, true);
            service.SetShowControlsHintOnStartup(true, true);
            service.SetActiveCharacterProfileId("Female", true);

            // Assert
            Assert.AreEqual(PlayerSettingsModel.MaxMouseSensitivity, service.MouseSensitivityMultiplier, 1e-4f);
            Assert.IsFalse(service.InvertYAxis);
            Assert.IsFalse(service.IsFullscreen);
            Assert.IsTrue(service.ShowControlsHintOnStartup);
            Assert.AreEqual("Female", service.ActiveCharacterProfileId);
            Assert.AreEqual(5, settingsChangedCount);
            Assert.AreEqual("Female", store[(SettingsService.CharacterSection, SettingsService.VariantKey)]);
            Assert.AreEqual(3.00f, (float)store[(SettingsService.ControlsSection, SettingsService.MouseSensitivityKey)], 1e-4f);
            Assert.IsFalse((bool)store[(SettingsService.ControlsSection, SettingsService.InvertYKey)]);
            Assert.IsFalse((bool)store[(SettingsService.DisplaySection, SettingsService.FullscreenKey)]);
            Assert.IsTrue((bool)store[(SettingsService.OnboardingSection, SettingsService.ShowControlsHintKey)]);
            Assert.IsTrue((bool)store[(SettingsService.DebugSection, SettingsService.DebugToolsKey)]);

            // Automation mode suppresses config writes while keeping in-memory updates active
            List<(string Section, string Key, object Value)> suppressedWrites = new List<(string Section, string Key, object Value)>();
            SettingsService automatedService = new SettingsService(
                logService,
                (section, key, fallback) => store.TryGetValue((section, key), out object? existing) ? existing : fallback,
                (section, key, value) => suppressedWrites.Add((section, key, value)),
                interactivePersistenceOverride: false,
                e2eInvocationOverride: true);

            automatedService.SetMouseSensitivityMultiplier(2.25f, true);
            automatedService.SetActiveCharacterProfileId("Male", true);
            Assert.IsFalse(automatedService.IsInteractivePersistenceEnabled);
            Assert.IsTrue(automatedService.IsE2EInvocation);
            Assert.AreEqual(2.25f, automatedService.MouseSensitivityMultiplier, 1e-4f);
            Assert.AreEqual("Male", automatedService.ActiveCharacterProfileId);
            Assert.IsEmpty(suppressedWrites);

            // FeatureService honors SettingsService wiring cleanly
            IFeatureService wiredFeatureService = new FeatureService(service);
            Assert.IsTrue(wiredFeatureService.IsShowcaseOverlayEnabled);
            Assert.IsTrue(wiredFeatureService.IsDebugToolsEnabled);
        }
        #endregion SettingsService_SectionPreservationAndAutomationSuppression_BehavesDeterministically

        #region Log4NetLogService_ConcurrentLoggingAndCircularBufferWraparound_RemainsThreadSafe
        /// <summary>
        /// Verifies that concurrent <see cref="Log4NetLogService"/> initialization and logging across
        /// worker threads completes without race exceptions and preserves the 64-entry O(1) circular
        /// ring buffer invariant in <see cref="GodotAppender"/>.
        /// </summary>
        [TestMethod]
        public void Log4NetLogService_ConcurrentLoggingAndCircularBufferWraparound_RemainsThreadSafe()
        {
            // Arrange
            string batchId = Guid.NewGuid().ToString("N");
            const int workerCount = 4;
            const int messagesPerWorker = 30;
            Task[] workers = new Task[workerCount];

            // Act
            int workerIndex = 0;
            while (workerIndex < workerCount)
            {
                int capturedWorker = workerIndex;
                workers[workerIndex] = Task.Run(() =>
                {
                    ILogService logService = new Log4NetLogService($"BodyFPSConcurrent_{capturedWorker}");
                    int msgIndex = 0;
                    while (msgIndex < messagesPerWorker)
                    {
                        logService.Info($"ConcRing_{batchId}_W{capturedWorker}_M{msgIndex:D2}");
                        msgIndex++;
                    }
                });
                workerIndex++;
            }

            Task.WaitAll(workers);
            string[] recentLogs = GodotAppender.GetRecentLogs(128);

            // Assert
            Assert.HasCount(64, recentLogs);
            Assert.IsTrue(recentLogs.All(entry => !string.IsNullOrWhiteSpace(entry)));
            Assert.IsTrue(recentLogs.Any(entry => entry.Contains($"ConcRing_{batchId}_", StringComparison.Ordinal)));
        }
        #endregion Log4NetLogService_ConcurrentLoggingAndCircularBufferWraparound_RemainsThreadSafe

        #endregion Methods
    }
}
