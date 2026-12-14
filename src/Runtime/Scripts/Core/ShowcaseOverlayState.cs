#nullable enable
using System;
using System.Globalization;
using System.Text;

namespace Scripts.Core
{
    /// <summary>
    /// Immutable telemetry snapshot captured from the active player controller for the <c>F3</c> showcase HUD.
    /// </summary>
    public readonly struct ShowcaseTelemetrySnapshot
    {
        #region Properties

        /// <summary>
        /// Gets the active character rig display name.
        /// </summary>
        public string VariantDisplayName { get; }

        /// <summary>
        /// Gets the active character standing crown height in meters.
        /// </summary>
        public float CrownHeightMeters { get; }

        /// <summary>
        /// Gets the active character mesh polygon (quad) count.
        /// </summary>
        public int PolygonCount { get; }

        /// <summary>
        /// Gets a value indicating whether the first-person <c>HeadMesh</c> uses <c>ShadowsOnly</c> casting.
        /// </summary>
        public bool IsHeadShadowsOnly { get; }

        /// <summary>
        /// Gets the local eye camera pivot X coordinate in meters.
        /// </summary>
        public float EyeX { get; }

        /// <summary>
        /// Gets the local eye camera pivot Y coordinate in meters.
        /// </summary>
        public float EyeY { get; }

        /// <summary>
        /// Gets the local eye camera pivot Z coordinate in meters.
        /// </summary>
        public float EyeZ { get; }

        /// <summary>
        /// Gets the active <c>Camera3D.Near</c> clipping plane distance in meters.
        /// </summary>
        public float NearClipMeters { get; }

        /// <summary>
        /// Gets the active <c>Camera3D.Fov</c> in degrees.
        /// </summary>
        public float FovDegrees { get; }

        /// <summary>
        /// Gets the active player <c>CapsuleShape3D.Radius</c> in meters.
        /// </summary>
        public float CapsuleRadiusMeters { get; }

        /// <summary>
        /// Gets the active player <c>CapsuleShape3D.Height</c> in meters.
        /// </summary>
        public float CapsuleHeightMeters { get; }

        /// <summary>
        /// Gets a value indicating whether the character body is currently grounded.
        /// </summary>
        public bool IsOnFloor { get; }

        /// <summary>
        /// Gets a value indicating whether overhead geometry currently blocks standing clearance.
        /// </summary>
        public bool HasCeilingObstruction { get; }

        /// <summary>
        /// Gets the horizontal XZ speed magnitude in meters per second.
        /// </summary>
        public float PlanarSpeedMetersPerSecond { get; }

        /// <summary>
        /// Gets the vertical Y velocity in meters per second.
        /// </summary>
        public float VerticalSpeedMetersPerSecond { get; }

        /// <summary>
        /// Gets the current look yaw angle in degrees.
        /// </summary>
        public float YawDegrees { get; }

        /// <summary>
        /// Gets the current look pitch angle in degrees.
        /// </summary>
        public float PitchDegrees { get; }

        /// <summary>
        /// Gets the active locomotion animation clip name.
        /// </summary>
        public string ActiveAnimationName { get; }

        /// <summary>
        /// Gets the normalized <c>[0, 1]</c> phase within the active animation clip.
        /// </summary>
        public float NormalizedAnimationPhase { get; }

        /// <summary>
        /// Gets the measured runtime frame rate in frames per second.
        /// </summary>
        public float FramesPerSecond { get; }

        /// <summary>
        /// Gets the formatted semantic version string (for example, <c>v1.0.0+1000</c>).
        /// </summary>
        public string FullVersion { get; }

        #endregion Properties

        #region Construction

        #region ShowcaseTelemetrySnapshot
        /// <summary>
        /// Initializes a new instance of the <see cref="ShowcaseTelemetrySnapshot"/> struct.
        /// </summary>
        /// <param name="variantDisplayName">Active character display name.</param>
        /// <param name="crownHeightMeters">Standing crown height in meters.</param>
        /// <param name="polygonCount">Reference polygon quad count.</param>
        /// <param name="isHeadShadowsOnly">Whether <c>HeadMesh</c> uses <c>ShadowsOnly</c>.</param>
        /// <param name="eyeX">Local camera pivot X offset in meters.</param>
        /// <param name="eyeY">Local camera pivot Y height in meters.</param>
        /// <param name="eyeZ">Local camera pivot Z offset in meters.</param>
        /// <param name="nearClipMeters">Camera near clip plane distance in meters.</param>
        /// <param name="fovDegrees">Active camera vertical FOV in degrees.</param>
        /// <param name="capsuleRadiusMeters">Active capsule radius in meters.</param>
        /// <param name="capsuleHeightMeters">Active capsule height in meters.</param>
        /// <param name="isOnFloor">Whether player is grounded.</param>
        /// <param name="hasCeilingObstruction">Whether ceiling blocks uncrouching.</param>
        /// <param name="planarSpeedMetersPerSecond">Horizontal XZ speed in meters per second.</param>
        /// <param name="verticalSpeedMetersPerSecond">Vertical Y velocity in meters per second.</param>
        /// <param name="yawDegrees">Current yaw angle in degrees.</param>
        /// <param name="pitchDegrees">Current pitch angle in degrees.</param>
        /// <param name="activeAnimationName">Active animation clip name.</param>
        /// <param name="normalizedAnimationPhase">Normalized clip playback phase in <c>[0, 1]</c>.</param>
        /// <param name="framesPerSecond">Runtime frame rate in FPS.</param>
        /// <param name="fullVersion">Formatted application version string.</param>
        public ShowcaseTelemetrySnapshot(
            string variantDisplayName,
            float crownHeightMeters,
            int polygonCount,
            bool isHeadShadowsOnly,
            float eyeX,
            float eyeY,
            float eyeZ,
            float nearClipMeters,
            float fovDegrees,
            float capsuleRadiusMeters,
            float capsuleHeightMeters,
            bool isOnFloor,
            bool hasCeilingObstruction,
            float planarSpeedMetersPerSecond,
            float verticalSpeedMetersPerSecond,
            float yawDegrees,
            float pitchDegrees,
            string activeAnimationName,
            float normalizedAnimationPhase,
            float framesPerSecond,
            string fullVersion)
        {
            this.VariantDisplayName = variantDisplayName ?? string.Empty;
            this.CrownHeightMeters = crownHeightMeters;
            this.PolygonCount = polygonCount;
            this.IsHeadShadowsOnly = isHeadShadowsOnly;
            this.EyeX = eyeX;
            this.EyeY = eyeY;
            this.EyeZ = eyeZ;
            this.NearClipMeters = nearClipMeters;
            this.FovDegrees = fovDegrees;
            this.CapsuleRadiusMeters = capsuleRadiusMeters;
            this.CapsuleHeightMeters = capsuleHeightMeters;
            this.IsOnFloor = isOnFloor;
            this.HasCeilingObstruction = hasCeilingObstruction;
            this.PlanarSpeedMetersPerSecond = planarSpeedMetersPerSecond;
            this.VerticalSpeedMetersPerSecond = verticalSpeedMetersPerSecond;
            this.YawDegrees = yawDegrees;
            this.PitchDegrees = pitchDegrees;
            this.ActiveAnimationName = activeAnimationName ?? string.Empty;
            this.NormalizedAnimationPhase = normalizedAnimationPhase;
            this.FramesPerSecond = framesPerSecond;
            this.FullVersion = fullVersion ?? string.Empty;
        }
        #endregion ShowcaseTelemetrySnapshot

        #endregion Construction
    }

    /// <summary>
    /// Pure C# visibility state machine and deterministic text formatter for the <c>F1</c>/<c>F3</c> showcase overlay.
    /// </summary>
    public sealed class ShowcaseOverlayState
    {
        #region Properties

        /// <summary>
        /// Gets a value indicating whether the expanded <c>F1</c> controls guide is toggled on.
        /// </summary>
        public bool IsHelpVisible { get; private set; }

        /// <summary>
        /// Gets a value indicating whether the <c>F3</c> technical telemetry card is toggled on.
        /// </summary>
        public bool IsTelemetryVisible { get; private set; }

        /// <summary>
        /// Gets a value indicating whether a modal pause screen is currently suppressing HUD overlays.
        /// </summary>
        public bool IsPaused { get; private set; }

        /// <summary>
        /// Gets a value indicating whether <c>IFeatureService.IsShowcaseOverlayEnabled</c> permits rendering.
        /// </summary>
        public bool IsOverlayFeatureEnabled { get; private set; }

        /// <summary>
        /// Gets a value indicating whether <c>--e2e</c> startup suppression is currently hiding overlays.
        /// </summary>
        public bool IsE2ESuppressed { get; private set; }

        /// <summary>
        /// Gets a value indicating whether the expanded <c>F1</c> controls guide card should be visible.
        /// </summary>
        public bool ShouldShowExpandedHelp
        {
            get
            {
                bool result = this.IsOverlayFeatureEnabled &&
                    !this.IsPaused &&
                    !this.IsE2ESuppressed &&
                    this.IsHelpVisible;
                return result;
            }
        }

        /// <summary>
        /// Gets a value indicating whether the compact single-line <c>F1</c> hint pill should be visible.
        /// </summary>
        public bool ShouldShowCollapsedHintPill
        {
            get
            {
                bool result = this.IsOverlayFeatureEnabled &&
                    !this.IsPaused &&
                    !this.IsE2ESuppressed &&
                    !this.IsHelpVisible;
                return result;
            }
        }

        /// <summary>
        /// Gets a value indicating whether the <c>F3</c> technical telemetry card should be visible.
        /// </summary>
        public bool ShouldShowTelemetryCard
        {
            get
            {
                bool result = this.IsOverlayFeatureEnabled &&
                    !this.IsPaused &&
                    !this.IsE2ESuppressed &&
                    this.IsTelemetryVisible;
                return result;
            }
        }

        /// <summary>
        /// Gets a value indicating whether any showcase overlay card or pill should currently render.
        /// </summary>
        public bool ShouldRenderAnyOverlay
        {
            get
            {
                bool result = this.ShouldShowExpandedHelp ||
                    this.ShouldShowCollapsedHintPill ||
                    this.ShouldShowTelemetryCard;
                return result;
            }
        }

        #endregion Properties

        #region Construction

        #region ShowcaseOverlayState
        /// <summary>
        /// Initializes a new instance of the <see cref="ShowcaseOverlayState"/> class.
        /// </summary>
        /// <param name="initialHelpVisible">Whether the <c>F1</c> controls guide starts expanded.</param>
        /// <param name="isOverlayFeatureEnabled">Whether showcase overlay rendering is enabled by feature flags.</param>
        /// <param name="isE2ESuppressed">Whether <c>--e2e</c> mode suppresses default overlay rendering.</param>
        public ShowcaseOverlayState(
            bool initialHelpVisible = true,
            bool isOverlayFeatureEnabled = true,
            bool isE2ESuppressed = false)
        {
            this.IsHelpVisible = initialHelpVisible;
            this.IsTelemetryVisible = false;
            this.IsPaused = false;
            this.IsOverlayFeatureEnabled = isOverlayFeatureEnabled;
            this.IsE2ESuppressed = isE2ESuppressed;
        }
        #endregion ShowcaseOverlayState

        #endregion Construction

        #region Methods

        #region ToggleHelp
        /// <summary>
        /// Toggles <see cref="IsHelpVisible"/> and returns the updated state.
        /// </summary>
        /// <returns>The updated <see cref="IsHelpVisible"/> state.</returns>
        public bool ToggleHelp()
        {
            this.IsHelpVisible = !this.IsHelpVisible;
            bool result = this.IsHelpVisible;
            return result;
        }
        #endregion ToggleHelp

        #region ToggleTelemetry
        /// <summary>
        /// Toggles <see cref="IsTelemetryVisible"/> and returns the updated state.
        /// </summary>
        /// <returns>The updated <see cref="IsTelemetryVisible"/> state.</returns>
        public bool ToggleTelemetry()
        {
            this.IsTelemetryVisible = !this.IsTelemetryVisible;
            bool result = this.IsTelemetryVisible;
            return result;
        }
        #endregion ToggleTelemetry

        #region SetPaused
        /// <summary>
        /// Updates modal pause suppression state.
        /// </summary>
        /// <param name="isPaused"><c>true</c> when a modal pause screen is open; otherwise, <c>false</c>.</param>
        public void SetPaused(bool isPaused)
        {
            this.IsPaused = isPaused;
        }
        #endregion SetPaused

        #region SetOverlayFeatureEnabled
        /// <summary>
        /// Updates whether the showcase overlay feature toggle is enabled.
        /// </summary>
        /// <param name="enabled"><c>true</c> if enabled; otherwise, <c>false</c>.</param>
        public void SetOverlayFeatureEnabled(bool enabled)
        {
            this.IsOverlayFeatureEnabled = enabled;
        }
        #endregion SetOverlayFeatureEnabled

        #region SetE2ESuppressed
        /// <summary>
        /// Updates whether <c>--e2e</c> launch suppression is hiding the overlay.
        /// </summary>
        /// <param name="suppressed"><c>true</c> to suppress overlay visibility; otherwise, <c>false</c>.</param>
        public void SetE2ESuppressed(bool suppressed)
        {
            this.IsE2ESuppressed = suppressed;
        }
        #endregion SetE2ESuppressed

        #region FormatCollapsedHintText
        /// <summary>
        /// Formats the compact single-line hint pill shown when the <c>F1</c> guide is collapsed.
        /// </summary>
        /// <param name="fullVersion">Application version string (for example, <c>v1.0.0+1000</c>).</param>
        /// <returns>The formatted single-line hint string.</returns>
        public static string FormatCollapsedHintText(string fullVersion)
        {
            string safeVersion = string.IsNullOrWhiteSpace(fullVersion) ? "v1.0.0" : fullVersion.Trim();
            string result = $"BodyFPS {safeVersion} — Press F1 for Controls • F3 for Telemetry";
            return result;
        }
        #endregion FormatCollapsedHintText

        #region FormatHelpCardText
        /// <summary>
        /// Returns the formatted controls legend and architectural showcase thesis for the <c>F1</c> guide card.
        /// </summary>
        /// <returns>The formatted multi-line controls and showcase thesis text.</returns>
        public static string FormatHelpCardText()
        {
            StringBuilder builder = new StringBuilder(384);
            builder.AppendLine("Pitch down to -85° to inspect your full 51-bone body,");
            builder.AppendLine("hands, feet, and real-time ShadowsOnly ground shadow.");
            builder.AppendLine("WASD   : Walk (4.0 m/s)");
            builder.AppendLine("Shift  : Sprint Forward (6.5 m/s)");
            builder.AppendLine("Ctrl/C : Crouch (1.30 m Lintel)");
            builder.AppendLine("Space  : Jump");
            builder.AppendLine("Esc    : Pause / 3D Character Preview & Settings");
            builder.AppendLine("F1     : Toggle Guide   F3 : Telemetry");
            builder.Append("F11    : Toggle Fullscreen");

            string result = builder.ToString();
            return result;
        }
        #endregion FormatHelpCardText

        #region FormatTelemetryText
        /// <summary>
        /// Formats a deterministic multi-line technical telemetry readout from <paramref name="snapshot"/>.
        /// </summary>
        /// <param name="snapshot">The captured telemetry snapshot.</param>
        /// <returns>The formatted multi-line telemetry block.</returns>
        public static string FormatTelemetryText(in ShowcaseTelemetrySnapshot snapshot)
        {
            string variant = string.IsNullOrWhiteSpace(snapshot.VariantDisplayName)
                ? CharacterCatalog.DefaultProfile.DisplayName
                : snapshot.VariantDisplayName.Trim();
            float crownHeight = ShowcaseOverlayState.SanitizeFinite(snapshot.CrownHeightMeters, 0.0f);
            int polyCount = snapshot.PolygonCount > 0 ? snapshot.PolygonCount : 0;
            string headMode = snapshot.IsHeadShadowsOnly
                ? "ShadowsOnly (0 clip, +shadow)"
                : "Visible";

            float eyeX = ShowcaseOverlayState.SanitizeFinite(snapshot.EyeX, 0.0f);
            float eyeY = ShowcaseOverlayState.SanitizeFinite(snapshot.EyeY, 0.0f);
            float eyeZ = ShowcaseOverlayState.SanitizeFinite(snapshot.EyeZ, 0.0f);
            float fov = ShowcaseOverlayState.SanitizeFinite(snapshot.FovDegrees, FirstPersonKinematics.DefaultBaseFovDegrees);
            float nearClip = ShowcaseOverlayState.SanitizeFinite(snapshot.NearClipMeters, 0.04f);
            float capRadius = ShowcaseOverlayState.SanitizeFinite(snapshot.CapsuleRadiusMeters, FirstPersonKinematics.DefaultCapsuleRadiusMeters);
            float capHeight = ShowcaseOverlayState.SanitizeFinite(snapshot.CapsuleHeightMeters, FirstPersonKinematics.StandingCapsuleHeight);
            float planarSpeed = ShowcaseOverlayState.SanitizeFinite(snapshot.PlanarSpeedMetersPerSecond, 0.0f);
            float verticalSpeed = ShowcaseOverlayState.SanitizeFinite(snapshot.VerticalSpeedMetersPerSecond, 0.0f);
            float yawDeg = ShowcaseOverlayState.SanitizeFinite(snapshot.YawDegrees, 0.0f);
            float pitchDeg = ShowcaseOverlayState.SanitizeFinite(snapshot.PitchDegrees, 0.0f);
            float phase = Math.Clamp(ShowcaseOverlayState.SanitizeFinite(snapshot.NormalizedAnimationPhase, 0.0f), 0.0f, 1.0f);
            float fps = MathF.Max(0.0f, ShowcaseOverlayState.SanitizeFinite(snapshot.FramesPerSecond, 0.0f));
            string animName = string.IsNullOrWhiteSpace(snapshot.ActiveAnimationName)
                ? FirstPersonKinematics.IdleAnimationName
                : snapshot.ActiveAnimationName.Trim();
            string version = string.IsNullOrWhiteSpace(snapshot.FullVersion)
                ? "v1.0.0+1000"
                : snapshot.FullVersion.Trim();
            string floorState = snapshot.IsOnFloor ? "Yes" : "No";
            string ceilingState = snapshot.HasCeilingObstruction ? "Blocked" : "Clear";

            StringBuilder builder = new StringBuilder(384);
            builder.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "Rig      : {0} ({1:F2} m | {2} quads)",
                variant,
                crownHeight,
                polyCount));
            builder.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "HeadMesh : {0}",
                headMode));
            builder.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "Eye/FOV  : ({0:F2}, {1:F2}, {2:F2}) m | {3:F1}°",
                eyeX,
                eyeY,
                eyeZ,
                fov));
            builder.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "Near/Cap : {0:F2} m near | {1:F2}x{2:F2} m | Floor: {3} | Ceil: {4}",
                nearClip,
                capRadius,
                capHeight,
                floorState,
                ceilingState));
            builder.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "Velocity : {0:F2} m/s XZ | {1:+0.00;-0.00;+0.00} m/s Y",
                planarSpeed,
                verticalSpeed));
            builder.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "Look     : Yaw {0:+0.0;-0.0;+0.0}° | Pitch {1:+0.0;-0.0;+0.0}°",
                yawDeg,
                pitchDeg));
            builder.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "Anim     : {0} (phase {1:F2})",
                animName,
                phase));
            builder.Append(string.Format(
                CultureInfo.InvariantCulture,
                "Runtime  : {0:F0} FPS | {1}",
                fps,
                version));

            string result = builder.ToString();
            return result;
        }
        #endregion FormatTelemetryText

        #region SanitizeFinite
        /// <summary>
        /// Returns <paramref name="value"/> when finite, or <paramref name="fallback"/> otherwise.
        /// </summary>
        /// <param name="value">The candidate floating-point value.</param>
        /// <param name="fallback">Fallback finite value.</param>
        /// <returns>A guaranteed finite float.</returns>
        private static float SanitizeFinite(float value, float fallback)
        {
            float result = float.IsFinite(value) ? value : fallback;
            return result;
        }
        #endregion SanitizeFinite

        #endregion Methods
    }
}
