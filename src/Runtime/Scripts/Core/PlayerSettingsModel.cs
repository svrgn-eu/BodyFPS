#nullable enable
using System;
using System.Collections.Generic;

namespace Scripts.Core
{
    /// <summary>
    /// Pure C# sanitizer, model, and CLI automation detector for persisted desktop player showcase settings.
    /// </summary>
    public sealed class PlayerSettingsModel
    {
        #region Properties

        /// <summary>
        /// Default mouse sensitivity multiplier.
        /// </summary>
        public const float DefaultMouseSensitivity = 1.00f;

        /// <summary>
        /// Minimum allowed mouse sensitivity multiplier.
        /// </summary>
        public const float MinMouseSensitivity = 0.20f;

        /// <summary>
        /// Maximum allowed mouse sensitivity multiplier.
        /// </summary>
        public const float MaxMouseSensitivity = 3.00f;

        /// <summary>
        /// Discrete slider/stepper increment for mouse sensitivity adjustments.
        /// </summary>
        public const float MouseSensitivityStep = 0.05f;

        /// <summary>
        /// Gets the clamped mouse sensitivity multiplier in <c>[0.20, 3.00]</c>.
        /// </summary>
        public float MouseSensitivityMultiplier { get; private set; }

        /// <summary>
        /// Gets a value indicating whether vertical mouse look pitch is inverted.
        /// </summary>
        public bool InvertYAxis { get; private set; }

        /// <summary>
        /// Gets a value indicating whether fullscreen window mode is active.
        /// </summary>
        public bool IsFullscreen { get; private set; }

        /// <summary>
        /// Gets a value indicating whether the F1 controls guide starts expanded on launch.
        /// </summary>
        public bool ShowControlsHintOnStartup { get; private set; }

        /// <summary>
        /// Gets the persisted active character profile identifier.
        /// </summary>
        public string ActiveCharacterProfileId { get; private set; }

        #endregion Properties

        #region Construction

        #region PlayerSettingsModel
        /// <summary>
        /// Initializes a new instance of the <see cref="PlayerSettingsModel"/> class.
        /// </summary>
        /// <param name="mouseSensitivityMultiplier">Initial mouse sensitivity multiplier.</param>
        /// <param name="invertYAxis">Whether vertical pitch input is inverted.</param>
        /// <param name="isFullscreen">Whether fullscreen display mode is enabled.</param>
        /// <param name="showControlsHintOnStartup">Whether the F1 guide starts expanded on startup.</param>
        /// <param name="activeCharacterProfileId">Persisted active character profile identifier.</param>
        public PlayerSettingsModel(
            float mouseSensitivityMultiplier = PlayerSettingsModel.DefaultMouseSensitivity,
            bool invertYAxis = false,
            bool isFullscreen = false,
            bool showControlsHintOnStartup = true,
            string? activeCharacterProfileId = null)
        {
            this.MouseSensitivityMultiplier = PlayerSettingsModel.ClampMouseSensitivity(mouseSensitivityMultiplier);
            this.InvertYAxis = invertYAxis;
            this.IsFullscreen = isFullscreen;
            this.ShowControlsHintOnStartup = showControlsHintOnStartup;
            this.ActiveCharacterProfileId = string.IsNullOrWhiteSpace(activeCharacterProfileId)
                ? CharacterCatalog.DefaultProfile.ProfileId
                : activeCharacterProfileId.Trim();
        }
        #endregion PlayerSettingsModel

        #endregion Construction

        #region Methods

        #region SetMouseSensitivityMultiplier
        /// <summary>
        /// Updates <see cref="MouseSensitivityMultiplier"/> with clamping and non-finite fallback.
        /// </summary>
        /// <param name="multiplier">Candidate sensitivity multiplier.</param>
        /// <returns>The clamped sensitivity multiplier.</returns>
        public float SetMouseSensitivityMultiplier(float multiplier)
        {
            float result = PlayerSettingsModel.ClampMouseSensitivity(multiplier);
            this.MouseSensitivityMultiplier = result;
            return result;
        }
        #endregion SetMouseSensitivityMultiplier

        #region SetInvertYAxis
        /// <summary>
        /// Updates <see cref="InvertYAxis"/>.
        /// </summary>
        /// <param name="invertY">Whether vertical mouse pitch is inverted.</param>
        /// <returns>The updated <see cref="InvertYAxis"/> value.</returns>
        public bool SetInvertYAxis(bool invertY)
        {
            bool result = invertY;
            this.InvertYAxis = result;
            return result;
        }
        #endregion SetInvertYAxis

        #region SetIsFullscreen
        /// <summary>
        /// Updates <see cref="IsFullscreen"/>.
        /// </summary>
        /// <param name="isFullscreen">Whether fullscreen display mode is active.</param>
        /// <returns>The updated <see cref="IsFullscreen"/> value.</returns>
        public bool SetIsFullscreen(bool isFullscreen)
        {
            bool result = isFullscreen;
            this.IsFullscreen = result;
            return result;
        }
        #endregion SetIsFullscreen

        #region SetShowControlsHintOnStartup
        /// <summary>
        /// Updates <see cref="ShowControlsHintOnStartup"/>.
        /// </summary>
        /// <param name="showOnStartup">Whether the F1 controls card starts expanded on launch.</param>
        /// <returns>The updated <see cref="ShowControlsHintOnStartup"/> value.</returns>
        public bool SetShowControlsHintOnStartup(bool showOnStartup)
        {
            bool result = showOnStartup;
            this.ShowControlsHintOnStartup = result;
            return result;
        }
        #endregion SetShowControlsHintOnStartup

        #region SetActiveCharacterProfileId
        /// <summary>
        /// Updates <see cref="ActiveCharacterProfileId"/>, falling back to <see cref="CharacterCatalog.DefaultProfile"/>
        /// when <paramref name="profileId"/> is null or whitespace.
        /// </summary>
        /// <param name="profileId">The character profile identifier to store.</param>
        /// <returns>The normalized profile identifier.</returns>
        public string SetActiveCharacterProfileId(string? profileId)
        {
            string result = CharacterCatalog.DefaultProfile.ProfileId;

            if (!string.IsNullOrWhiteSpace(profileId))
            {
                result = profileId.Trim();
            }
            else
            {
                //Do nothing
            }

            this.ActiveCharacterProfileId = result;
            return result;
        }
        #endregion SetActiveCharacterProfileId

        #region ClampMouseSensitivity
        /// <summary>
        /// Clamps a candidate mouse sensitivity multiplier to <c>[0.20, 3.00]</c>,
        /// falling back to <c>1.00</c> for non-finite values.
        /// </summary>
        /// <param name="candidate">Candidate multiplier value.</param>
        /// <returns>A finite sensitivity multiplier within valid bounds.</returns>
        public static float ClampMouseSensitivity(float candidate)
        {
            float result = PlayerSettingsModel.DefaultMouseSensitivity;

            if (float.IsFinite(candidate))
            {
                result = Math.Clamp(
                    candidate,
                    PlayerSettingsModel.MinMouseSensitivity,
                    PlayerSettingsModel.MaxMouseSensitivity);
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion ClampMouseSensitivity

        #region ComputeEffectiveRadiansPerPixel
        /// <summary>
        /// Computes effective mouse look radians per pixel by multiplying sanitized base sensitivity
        /// with a clamped sensitivity multiplier.
        /// </summary>
        /// <param name="baseRadiansPerPixel">Base mouse look sensitivity in radians per pixel.</param>
        /// <param name="multiplier">User-configured sensitivity multiplier.</param>
        /// <returns>The finite non-negative effective sensitivity in radians per pixel.</returns>
        public static float ComputeEffectiveRadiansPerPixel(float baseRadiansPerPixel, float multiplier)
        {
            float safeBase = (float.IsFinite(baseRadiansPerPixel) && baseRadiansPerPixel >= 0.0f)
                ? baseRadiansPerPixel
                : FirstPersonKinematics.DefaultMouseSensitivity;
            float safeMultiplier = PlayerSettingsModel.ClampMouseSensitivity(multiplier);
            float rawProduct = safeBase * safeMultiplier;
            float result = float.IsFinite(rawProduct) ? MathF.Max(0.0f, rawProduct) : FirstPersonKinematics.DefaultMouseSensitivity;
            return result;
        }
        #endregion ComputeEffectiveRadiansPerPixel

        #region ApplyPitchInversion
        /// <summary>
        /// Applies optional Y-axis pitch inversion to a vertical mouse delta while sanitizing non-finite inputs.
        /// </summary>
        /// <param name="mouseDeltaY">Raw vertical pointer delta in pixels.</param>
        /// <param name="invertY">Whether vertical pitch input should be inverted.</param>
        /// <returns>The sanitized and optionally negated vertical delta.</returns>
        public static float ApplyPitchInversion(float mouseDeltaY, bool invertY)
        {
            float result = 0.0f;

            if (float.IsFinite(mouseDeltaY))
            {
                result = invertY ? -mouseDeltaY : mouseDeltaY;
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion ApplyPitchInversion

        #region IsAutomationCommandLine
        /// <summary>
        /// Determines whether the supplied command-line arguments contain an explicit headless, editor,
        /// export, or E2E automation flag that should suppress interactive disk persistence.
        /// Arbitrary launcher or storefront flags are ignored.
        /// </summary>
        /// <param name="args">Command-line argument list to inspect.</param>
        /// <returns><c>true</c> if an explicit automation flag is present; otherwise, <c>false</c>.</returns>
        public static bool IsAutomationCommandLine(IReadOnlyList<string>? args)
        {
            bool result = false;

            if (args != null)
            {
                int index = 0;
                while (index < args.Count && !result)
                {
                    string current = (args[index] ?? string.Empty).Trim();
                    if (string.Equals(current, "--e2e", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(current, "--no-persist", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(current, "--headless", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(current, "--script", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(current, "-s", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(current, "--import", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(current, "--editor", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(current, "--export-release", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(current, "--export-debug", StringComparison.OrdinalIgnoreCase))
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
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion IsAutomationCommandLine

        #region IsE2ECommandLine
        /// <summary>
        /// Determines whether the supplied command-line arguments explicitly request E2E probe mode (<c>--e2e</c>).
        /// </summary>
        /// <param name="args">Command-line argument list to inspect.</param>
        /// <returns><c>true</c> if <c>--e2e</c> is present; otherwise, <c>false</c>.</returns>
        public static bool IsE2ECommandLine(IReadOnlyList<string>? args)
        {
            bool result = false;

            if (args != null)
            {
                int index = 0;
                while (index < args.Count && !result)
                {
                    string current = (args[index] ?? string.Empty).Trim();
                    if (string.Equals(current, "--e2e", StringComparison.OrdinalIgnoreCase))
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
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion IsE2ECommandLine

        #endregion Methods
    }
}
