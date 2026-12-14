#nullable enable
using Core.Services;
using Core.Services.Contracts;
using Godot;
using Microsoft.Extensions.DependencyInjection;
using Scripts.Core;

namespace UI.ShowcaseOverlay
{
    /// <summary>
    /// Zero-texture HUD overlay presenting the <c>F1</c> showcase controls guide (top-left)
    /// and <c>F3</c> live technical proof telemetry card (top-right).
    /// </summary>
    public partial class UiShowcaseOverlay : Control
    {
        #region Properties

        /// <summary>
        /// Canonical header text displayed at the top of the expanded <c>F1</c> controls card.
        /// </summary>
        private const string HelpCardTitleText = "BODYFPS — FULL-BODY FPV SHOWCASE";

        /// <summary>
        /// Canonical header text displayed at the top of the <c>F3</c> technical telemetry card.
        /// </summary>
        private const string TelemetryCardTitleText = "TECHNICAL PROOF TELEMETRY";

        /// <summary>
        /// Exported reference to the expanded <c>F1</c> controls <see cref="PanelContainer"/>.
        /// </summary>
        [Export]
        private PanelContainer? _helpCardPanel;

        /// <summary>
        /// Exported reference to the <c>F1</c> controls card header <see cref="Label"/>.
        /// </summary>
        [Export]
        private Label? _helpTitleLabel;

        /// <summary>
        /// Exported reference to the <c>F1</c> controls card body <see cref="Label"/>.
        /// </summary>
        [Export]
        private Label? _helpBodyLabel;

        /// <summary>
        /// Exported reference to the collapsed single-line hint pill <see cref="PanelContainer"/>.
        /// </summary>
        [Export]
        private PanelContainer? _hintPillPanel;

        /// <summary>
        /// Exported reference to the collapsed single-line hint pill <see cref="Label"/>.
        /// </summary>
        [Export]
        private Label? _hintPillLabel;

        /// <summary>
        /// Exported reference to the <c>F3</c> technical telemetry <see cref="PanelContainer"/>.
        /// </summary>
        [Export]
        private PanelContainer? _telemetryCardPanel;

        /// <summary>
        /// Exported reference to the <c>F3</c> telemetry card header <see cref="Label"/>.
        /// </summary>
        [Export]
        private Label? _telemetryTitleLabel;

        /// <summary>
        /// Exported reference to the <c>F3</c> telemetry card body <see cref="Label"/>.
        /// </summary>
        [Export]
        private Label? _telemetryBodyLabel;

        /// <summary>
        /// Pure C# visibility and formatting state machine for the showcase overlay.
        /// </summary>
        private ShowcaseOverlayState _state;

        /// <summary>
        /// Optional centralized settings service persisting <c>ShowControlsHintOnStartup</c>.
        /// </summary>
        private ISettingsService? _settingsService;

        /// <summary>
        /// Optional feature toggle service governing <c>IsShowcaseOverlayEnabled</c>.
        /// </summary>
        private IFeatureService? _featureService;

        /// <summary>
        /// Optional application version service formatting the collapsed hint banner.
        /// </summary>
        private IGameVersionService? _gameVersionService;

        /// <summary>
        /// Optional structured log service resolved from <see cref="ServiceLocator"/>.
        /// </summary>
        private ILogService? _logService;

        /// <summary>
        /// Gets a value indicating whether the expanded <c>F1</c> controls guide is currently active.
        /// </summary>
        public bool IsHelpVisible
        {
            get
            {
                bool result = this._state.IsHelpVisible;
                return result;
            }
        }

        /// <summary>
        /// Gets a value indicating whether the <c>F3</c> live telemetry card is currently active.
        /// </summary>
        public bool IsTelemetryVisible
        {
            get
            {
                bool result = this._state.IsTelemetryVisible;
                return result;
            }
        }

        #endregion Properties

        #region Construction

        #region UiShowcaseOverlay
        /// <summary>
        /// Initializes a new instance of the <see cref="UiShowcaseOverlay"/> class.
        /// </summary>
        public UiShowcaseOverlay()
        {
            this._state = new ShowcaseOverlayState();
        }
        #endregion UiShowcaseOverlay

        #endregion Construction

        #region Methods

        #region _Ready
        /// <summary>
        /// Enforces mouse pass-through and <see cref="Node.ProcessModeEnum.Always"/>, binds DI services,
        /// validates exported node references, initializes <see cref="ShowcaseOverlayState"/>, and applies visibility.
        /// </summary>
        public override void _Ready()
        {
            this.ProcessMode = Node.ProcessModeEnum.Always;
            this.MouseFilter = Control.MouseFilterEnum.Ignore;

            if (!Engine.IsEditorHint())
            {
                this._logService = ServiceLocator.Provider?.GetService<ILogService>();
                this._settingsService = ServiceLocator.Provider?.GetService<ISettingsService>();
                this._featureService = ServiceLocator.Provider?.GetService<IFeatureService>();
                this._gameVersionService = ServiceLocator.Provider?.GetService<IGameVersionService>();

                this.ValidateExportedNodes();

                bool isFeatureEnabled = this._featureService == null || this._featureService.IsShowcaseOverlayEnabled;
                bool isE2ESuppressed = this._settingsService != null && this._settingsService.IsE2EInvocation;
                bool initialHelpVisible = !isE2ESuppressed &&
                                          (this._settingsService == null || this._settingsService.ShowControlsHintOnStartup);

                this._state = new ShowcaseOverlayState(
                    initialHelpVisible,
                    isFeatureEnabled,
                    isE2ESuppressed);

                this.PopulateStaticText();
                this.ApplyVisualState();
                this._logService?.Info<UiShowcaseOverlay>(
                    $"UiShowcaseOverlay initialized (Help={initialHelpVisible}, E2ESuppressed={isE2ESuppressed}).");
            }
            else
            {
                this.PopulateStaticText();
            }
        }
        #endregion _Ready

        #region ToggleHelp
        /// <summary>
        /// Toggles the <c>F1</c> expanded controls card vs. compact hint pill, unsuppressing <c>--e2e</c>
        /// startup hiding when explicitly invoked, and persists dismissal on first interactive collapse.
        /// </summary>
        public void ToggleHelp()
        {
            if (this._state.IsE2ESuppressed)
            {
                this._state.SetE2ESuppressed(false);
            }
            else
            {
                //Do nothing
            }

            bool nextHelpVisible = this._state.ToggleHelp();

            if (!nextHelpVisible &&
                this._settingsService != null &&
                !this._settingsService.IsE2EInvocation &&
                this._settingsService.ShowControlsHintOnStartup)
            {
                this._settingsService.SetShowControlsHintOnStartup(false, true);
            }
            else
            {
                //Do nothing
            }

            this.ApplyVisualState();
        }
        #endregion ToggleHelp

        #region ToggleTelemetry
        /// <summary>
        /// Toggles the <c>F3</c> live technical proof telemetry card, unsuppressing <c>--e2e</c>
        /// startup hiding when explicitly invoked.
        /// </summary>
        public void ToggleTelemetry()
        {
            if (this._state.IsE2ESuppressed)
            {
                this._state.SetE2ESuppressed(false);
            }
            else
            {
                //Do nothing
            }

            this._state.ToggleTelemetry();
            this.ApplyVisualState();
        }
        #endregion ToggleTelemetry

        #region SetPaused
        /// <summary>
        /// Hides or restores overlay cards based on whether a modal pause menu is open.
        /// </summary>
        /// <param name="isPaused"><c>true</c> when a modal pause view is open; otherwise, <c>false</c>.</param>
        public void SetPaused(bool isPaused)
        {
            this._state.SetPaused(isPaused);
            this.ApplyVisualState();
        }
        #endregion SetPaused

        #region UpdateTelemetry
        /// <summary>
        /// Formats and displays the supplied <see cref="ShowcaseTelemetrySnapshot"/> inside the <c>F3</c> card.
        /// </summary>
        /// <param name="snapshot">The immutable player telemetry snapshot.</param>
        public void UpdateTelemetry(in ShowcaseTelemetrySnapshot snapshot)
        {
            if (this._telemetryBodyLabel != null && GodotObject.IsInstanceValid(this._telemetryBodyLabel))
            {
                this._telemetryBodyLabel.Text = ShowcaseOverlayState.FormatTelemetryText(in snapshot);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion UpdateTelemetry

        #region PopulateStaticText
        /// <summary>
        /// Initializes title labels, <c>F1</c> controls legend text, and the collapsed hint pill banner.
        /// </summary>
        private void PopulateStaticText()
        {
            if (this._helpTitleLabel != null && GodotObject.IsInstanceValid(this._helpTitleLabel))
            {
                this._helpTitleLabel.Text = UiShowcaseOverlay.HelpCardTitleText;
            }
            else
            {
                //Do nothing
            }

            if (this._helpBodyLabel != null && GodotObject.IsInstanceValid(this._helpBodyLabel))
            {
                this._helpBodyLabel.Text = ShowcaseOverlayState.FormatHelpCardText();
            }
            else
            {
                //Do nothing
            }

            string fullVersion = this._gameVersionService != null
                ? this._gameVersionService.FullVersion
                : "v1.0.0+1000";

            if (this._hintPillLabel != null && GodotObject.IsInstanceValid(this._hintPillLabel))
            {
                this._hintPillLabel.Text = ShowcaseOverlayState.FormatCollapsedHintText(fullVersion);
            }
            else
            {
                //Do nothing
            }

            if (this._telemetryTitleLabel != null && GodotObject.IsInstanceValid(this._telemetryTitleLabel))
            {
                this._telemetryTitleLabel.Text = UiShowcaseOverlay.TelemetryCardTitleText;
            }
            else
            {
                //Do nothing
            }

            if (this._telemetryBodyLabel != null && GodotObject.IsInstanceValid(this._telemetryBodyLabel))
            {
                CharacterRigProfile defaultProfile = CharacterCatalog.DefaultProfile;
                ShowcaseTelemetrySnapshot initialSnapshot = new ShowcaseTelemetrySnapshot(
                    defaultProfile.DisplayName,
                    defaultProfile.CrownHeightMeters,
                    defaultProfile.QuadCount,
                    true,
                    0.0f,
                    defaultProfile.EyeHeightMeters,
                    FirstPersonKinematics.StandingCameraForwardOffset,
                    0.04f,
                    FirstPersonKinematics.DefaultBaseFovDegrees,
                    defaultProfile.CapsuleRadiusMeters,
                    defaultProfile.StandingCapsuleHeightMeters,
                    true,
                    false,
                    0.0f,
                    0.0f,
                    0.0f,
                    0.0f,
                    FirstPersonKinematics.IdleAnimationName,
                    0.0f,
                    0.0f,
                    fullVersion);
                this._telemetryBodyLabel.Text = ShowcaseOverlayState.FormatTelemetryText(in initialSnapshot);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion PopulateStaticText

        #region ApplyVisualState
        /// <summary>
        /// Synchronizes Godot <see cref="CanvasItem.Visible"/> flags with <see cref="_state"/>.
        /// </summary>
        private void ApplyVisualState()
        {
            if (this._helpCardPanel != null && GodotObject.IsInstanceValid(this._helpCardPanel))
            {
                this._helpCardPanel.Visible = this._state.ShouldShowExpandedHelp;
            }
            else
            {
                //Do nothing
            }

            if (this._hintPillPanel != null && GodotObject.IsInstanceValid(this._hintPillPanel))
            {
                this._hintPillPanel.Visible = this._state.ShouldShowCollapsedHintPill;
            }
            else
            {
                //Do nothing
            }

            if (this._telemetryCardPanel != null && GodotObject.IsInstanceValid(this._telemetryCardPanel))
            {
                this._telemetryCardPanel.Visible = this._state.ShouldShowTelemetryCard;
            }
            else
            {
                //Do nothing
            }

            this.Visible = this._state.ShouldRenderAnyOverlay;
        }
        #endregion ApplyVisualState

        #region ValidateExportedNodes
        /// <summary>
        /// Logs structured warnings when any required <c>[Export]</c> child node reference is unbound.
        /// </summary>
        private void ValidateExportedNodes()
        {
            this.WarnIfMissing(this._helpCardPanel, nameof(this._helpCardPanel));
            this.WarnIfMissing(this._helpTitleLabel, nameof(this._helpTitleLabel));
            this.WarnIfMissing(this._helpBodyLabel, nameof(this._helpBodyLabel));
            this.WarnIfMissing(this._hintPillPanel, nameof(this._hintPillPanel));
            this.WarnIfMissing(this._hintPillLabel, nameof(this._hintPillLabel));
            this.WarnIfMissing(this._telemetryCardPanel, nameof(this._telemetryCardPanel));
            this.WarnIfMissing(this._telemetryTitleLabel, nameof(this._telemetryTitleLabel));
            this.WarnIfMissing(this._telemetryBodyLabel, nameof(this._telemetryBodyLabel));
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
                this._logService?.Warn<UiShowcaseOverlay>(
                    $"UiShowcaseOverlay is missing exported node reference '{fieldName}'.");
            }
            else
            {
                //Do nothing
            }
        }
        #endregion WarnIfMissing

        #endregion Methods
    }
}
