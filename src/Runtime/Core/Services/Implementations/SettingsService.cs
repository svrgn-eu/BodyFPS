#nullable enable
using System;
using System.Globalization;
using Core.Services.Contracts;
using Scripts.Core;
#if GODOT
using Godot;
#endif

namespace Core.Services.Implementations
{
    /// <summary>
    /// Centralized settings service synchronizing <c>user://settings.cfg</c> sections
    /// (<c>[character]</c>, <c>[controls]</c>, <c>[display]</c>, <c>[onboarding]</c>, and <c>[debug]</c>)
    /// while remaining fully testable outside the Godot runtime under <c>dotnet test</c>.
    /// </summary>
    public class SettingsService : ISettingsService
    {
        #region Events

        /// <inheritdoc />
        public event Action? SettingsChanged;

        #endregion Events

        #region Properties

        /// <summary>
        /// Canonical Godot user configuration file path.
        /// </summary>
        public const string SettingsFilePath = "user://settings.cfg";

        /// <summary>
        /// INI section storing active character rig selection.
        /// </summary>
        public const string CharacterSection = "character";

        /// <summary>
        /// INI key storing the active character profile identifier.
        /// </summary>
        public const string VariantKey = "variant";

        /// <summary>
        /// INI section storing mouse and input control ergonomics.
        /// </summary>
        public const string ControlsSection = "controls";

        /// <summary>
        /// INI key storing the mouse sensitivity multiplier.
        /// </summary>
        public const string MouseSensitivityKey = "mouse_sensitivity";

        /// <summary>
        /// INI key storing the vertical Y-axis inversion toggle.
        /// </summary>
        public const string InvertYKey = "invert_y";

        /// <summary>
        /// INI section storing window and display preferences.
        /// </summary>
        public const string DisplaySection = "display";

        /// <summary>
        /// INI key storing fullscreen window state.
        /// </summary>
        public const string FullscreenKey = "fullscreen";

        /// <summary>
        /// INI section storing showcase onboarding dismissal flags.
        /// </summary>
        public const string OnboardingSection = "onboarding";

        /// <summary>
        /// INI key storing whether the <c>F1</c> controls guide starts expanded.
        /// </summary>
        public const string ShowControlsHintKey = "show_controls_hint";

        /// <summary>
        /// INI section storing hidden release debug overrides.
        /// </summary>
        public const string DebugSection = "debug";

        /// <summary>
        /// INI key controlling hidden release debug tools availability.
        /// </summary>
        public const string DebugToolsKey = "enable_debug_tools";

        /// <summary>
        /// Synchronization lock protecting all <c>ConfigFile</c> reads and writes across services.
        /// </summary>
        private static readonly object _configSyncRoot = new object();

        /// <summary>
        /// Optional structured log service for recording settings I/O diagnostics.
        /// </summary>
        private readonly ILogService? _logService;

        /// <summary>
        /// Optional custom configuration value reader delegate for deterministic headless tests.
        /// </summary>
        private readonly Func<string, string, object?, object?>? _configReader;

        /// <summary>
        /// Optional custom configuration value writer delegate for deterministic headless tests.
        /// </summary>
        private readonly Action<string, string, object>? _configWriter;

        /// <summary>
        /// Optional test override controlling whether interactive persistence is enabled.
        /// </summary>
        private readonly bool? _interactivePersistenceOverride;

        /// <summary>
        /// Optional test override controlling whether <c>--e2e</c> suppression is reported.
        /// </summary>
        private readonly bool? _e2eInvocationOverride;

        /// <summary>
        /// Pure C# settings domain model storing sanitized current setting values.
        /// </summary>
        private readonly PlayerSettingsModel _model;

        /// <inheritdoc />
        public string ActiveCharacterProfileId
        {
            get
            {
                string result = this._model.ActiveCharacterProfileId;
                return result;
            }
        }

        /// <inheritdoc />
        public float MouseSensitivityMultiplier
        {
            get
            {
                float result = this._model.MouseSensitivityMultiplier;
                return result;
            }
        }

        /// <inheritdoc />
        public bool InvertYAxis
        {
            get
            {
                bool result = this._model.InvertYAxis;
                return result;
            }
        }

        /// <inheritdoc />
        public bool IsFullscreen
        {
            get
            {
                bool result = this._model.IsFullscreen;
                return result;
            }
        }

        /// <inheritdoc />
        public bool ShowControlsHintOnStartup
        {
            get
            {
                bool result = this._model.ShowControlsHintOnStartup;
                return result;
            }
        }

        /// <inheritdoc />
        public bool IsDebugToolsOverrideEnabled { get; private set; }

        /// <inheritdoc />
        public bool IsInteractivePersistenceEnabled { get; private set; }

        /// <inheritdoc />
        public bool IsE2EInvocation { get; private set; }

        #endregion Properties

        #region Construction

        #region SettingsService
        /// <summary>
        /// Initializes a new instance of the <see cref="SettingsService"/> class.
        /// </summary>
        /// <param name="logService">Optional structured logging service.</param>
        public SettingsService(ILogService? logService = null)
            : this(logService, null, null, null, null)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="SettingsService"/> class with injectable
        /// configuration read/write delegates for deterministic headless testing.
        /// </summary>
        /// <param name="logService">Optional structured logging service.</param>
        /// <param name="configReader">Optional delegate reading <c>(section, key, defaultValue)</c>.</param>
        /// <param name="configWriter">Optional delegate writing <c>(section, key, value)</c>.</param>
        /// <param name="interactivePersistenceOverride">Optional override for interactive persistence flag.</param>
        /// <param name="e2eInvocationOverride">Optional override for <c>--e2e</c> invocation flag.</param>
        public SettingsService(
            ILogService? logService,
            Func<string, string, object?, object?>? configReader,
            Action<string, string, object>? configWriter,
            bool? interactivePersistenceOverride = null,
            bool? e2eInvocationOverride = null)
        {
            this._logService = logService;
            this._configReader = configReader;
            this._configWriter = configWriter;
            this._interactivePersistenceOverride = interactivePersistenceOverride;
            this._e2eInvocationOverride = e2eInvocationOverride;
            this._model = new PlayerSettingsModel();
            this.EvaluateEnvironmentFlags();
            this.Reload();
        }
        #endregion SettingsService

        #endregion Construction

        #region Methods

        #region SetActiveCharacterProfileId
        /// <inheritdoc />
        public void SetActiveCharacterProfileId(string profileId, bool persist = true)
        {
            if (!string.IsNullOrWhiteSpace(profileId))
            {
                string previousId = this._model.ActiveCharacterProfileId;
                string updatedId = this._model.SetActiveCharacterProfileId(profileId);
                bool changed = !string.Equals(previousId, updatedId, StringComparison.Ordinal);

                if (persist)
                {
                    this.PersistSettingValue(SettingsService.CharacterSection, SettingsService.VariantKey, updatedId);
                }
                else
                {
                    //Do nothing
                }

                if (changed)
                {
                    this.SettingsChanged?.Invoke();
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
        #endregion SetActiveCharacterProfileId

        #region SetMouseSensitivityMultiplier
        /// <inheritdoc />
        public void SetMouseSensitivityMultiplier(float multiplier, bool persist = true)
        {
            float previous = this._model.MouseSensitivityMultiplier;
            float updated = this._model.SetMouseSensitivityMultiplier(multiplier);
            bool changed = MathF.Abs(previous - updated) > 1e-5f;

            if (persist)
            {
                this.PersistSettingValue(SettingsService.ControlsSection, SettingsService.MouseSensitivityKey, updated);
            }
            else
            {
                //Do nothing
            }

            if (changed)
            {
                this.SettingsChanged?.Invoke();
            }
            else
            {
                //Do nothing
            }
        }
        #endregion SetMouseSensitivityMultiplier

        #region SetInvertYAxis
        /// <inheritdoc />
        public void SetInvertYAxis(bool invertY, bool persist = true)
        {
            bool previous = this._model.InvertYAxis;
            bool updated = this._model.SetInvertYAxis(invertY);
            bool changed = previous != updated;

            if (persist)
            {
                this.PersistSettingValue(SettingsService.ControlsSection, SettingsService.InvertYKey, updated);
            }
            else
            {
                //Do nothing
            }

            if (changed)
            {
                this.SettingsChanged?.Invoke();
            }
            else
            {
                //Do nothing
            }
        }
        #endregion SetInvertYAxis

        #region SetIsFullscreen
        /// <inheritdoc />
        public void SetIsFullscreen(bool isFullscreen, bool persist = true)
        {
            bool previous = this._model.IsFullscreen;
            bool updated = this._model.SetIsFullscreen(isFullscreen);
            bool changed = previous != updated;

            if (persist)
            {
                this.PersistSettingValue(SettingsService.DisplaySection, SettingsService.FullscreenKey, updated);
            }
            else
            {
                //Do nothing
            }

            if (changed)
            {
                this.SettingsChanged?.Invoke();
            }
            else
            {
                //Do nothing
            }
        }
        #endregion SetIsFullscreen

        #region SetShowControlsHintOnStartup
        /// <inheritdoc />
        public void SetShowControlsHintOnStartup(bool showOnStartup, bool persist = true)
        {
            bool previous = this._model.ShowControlsHintOnStartup;
            bool updated = this._model.SetShowControlsHintOnStartup(showOnStartup);
            bool changed = previous != updated;

            if (persist)
            {
                this.PersistSettingValue(SettingsService.OnboardingSection, SettingsService.ShowControlsHintKey, updated);
            }
            else
            {
                //Do nothing
            }

            if (changed)
            {
                this.SettingsChanged?.Invoke();
            }
            else
            {
                //Do nothing
            }
        }
        #endregion SetShowControlsHintOnStartup

        #region Reload
        /// <inheritdoc />
        public void Reload()
        {
            if (this._configReader != null)
            {
                this.LoadFromCustomReader(this._configReader);
            }
            else if (GodotEngineHelper.IsEngineInitialized())
            {
                this.LoadFromEngineConfig();
            }
            else
            {
                this.ResetToDefaults();
            }
        }
        #endregion Reload

        #region EvaluateEnvironmentFlags
        /// <summary>
        /// Evaluates <see cref="IsInteractivePersistenceEnabled"/> and <see cref="IsE2EInvocation"/>
        /// from injected test overrides or Godot <c>OS</c> command-line arguments.
        /// </summary>
        private void EvaluateEnvironmentFlags()
        {
            bool isE2E = false;
            bool isInteractive = false;

            if (GodotEngineHelper.IsEngineInitialized())
            {
#if GODOT
                string[] userArgs = OS.GetCmdlineUserArgs();
                string[] engineArgs = OS.GetCmdlineArgs();
                isE2E = PlayerSettingsModel.IsE2ECommandLine(userArgs) ||
                        PlayerSettingsModel.IsE2ECommandLine(engineArgs);

                bool isAutomated = isE2E ||
                    PlayerSettingsModel.IsAutomationCommandLine(userArgs) ||
                    PlayerSettingsModel.IsAutomationCommandLine(engineArgs);

                bool isHeadlessDisplay = string.Equals(
                    DisplayServer.GetName(),
                    "headless",
                    StringComparison.OrdinalIgnoreCase);

                isInteractive = !Engine.IsEditorHint() && !isHeadlessDisplay && !isAutomated;
#else
                //Do nothing
#endif
            }
            else
            {
                //Do nothing
            }

            this.IsE2EInvocation = this._e2eInvocationOverride ?? isE2E;
            this.IsInteractivePersistenceEnabled = this._interactivePersistenceOverride ?? isInteractive;
        }
        #endregion EvaluateEnvironmentFlags

        #region ResetToDefaults
        /// <summary>
        /// Resets all model settings to their canonical default values.
        /// </summary>
        private void ResetToDefaults()
        {
            this._model.SetActiveCharacterProfileId(CharacterCatalog.DefaultProfile.ProfileId);
            this._model.SetMouseSensitivityMultiplier(PlayerSettingsModel.DefaultMouseSensitivity);
            this._model.SetInvertYAxis(false);
            this._model.SetIsFullscreen(false);
            this._model.SetShowControlsHintOnStartup(true);
            this.IsDebugToolsOverrideEnabled = false;
        }
        #endregion ResetToDefaults

        #region LoadFromCustomReader
        /// <summary>
        /// Loads all setting keys from the injected <paramref name="reader"/> delegate.
        /// </summary>
        /// <param name="reader">Custom reader delegate accepting <c>(section, key, defaultValue)</c>.</param>
        private void LoadFromCustomReader(Func<string, string, object?, object?> reader)
        {
            this.ResetToDefaults();

            string? profileId = this.ReadString(
                reader,
                SettingsService.CharacterSection,
                SettingsService.VariantKey,
                CharacterCatalog.DefaultProfile.ProfileId);
            this._model.SetActiveCharacterProfileId(profileId);

            float sensitivity = this.ReadFloat(
                reader,
                SettingsService.ControlsSection,
                SettingsService.MouseSensitivityKey,
                PlayerSettingsModel.DefaultMouseSensitivity);
            this._model.SetMouseSensitivityMultiplier(sensitivity);

            bool invertY = this.ReadBool(
                reader,
                SettingsService.ControlsSection,
                SettingsService.InvertYKey,
                false);
            this._model.SetInvertYAxis(invertY);

            bool fullscreen = this.ReadBool(
                reader,
                SettingsService.DisplaySection,
                SettingsService.FullscreenKey,
                false);
            this._model.SetIsFullscreen(fullscreen);

            bool showHint = this.ReadBool(
                reader,
                SettingsService.OnboardingSection,
                SettingsService.ShowControlsHintKey,
                true);
            this._model.SetShowControlsHintOnStartup(showHint);

            this.IsDebugToolsOverrideEnabled = this.ReadBool(
                reader,
                SettingsService.DebugSection,
                SettingsService.DebugToolsKey,
                false);
        }
        #endregion LoadFromCustomReader

        #region LoadFromEngineConfig
        /// <summary>
        /// Loads persisted settings from <c>user://settings.cfg</c> when running inside Godot.
        /// </summary>
        private void LoadFromEngineConfig()
        {
            this.ResetToDefaults();

#if GODOT
            lock (SettingsService._configSyncRoot)
            {
                try
                {
                    if (FileAccess.FileExists(SettingsService.SettingsFilePath))
                    {
                        using ConfigFile cfg = new ConfigFile();
                        Error loadError = cfg.Load(SettingsService.SettingsFilePath);
                        if (loadError == Error.Ok)
                        {
                            this.IsDebugToolsOverrideEnabled = SettingsService.ReadEngineBool(
                                cfg,
                                SettingsService.DebugSection,
                                SettingsService.DebugToolsKey,
                                false);

                            if (this.IsInteractivePersistenceEnabled)
                            {
                                string storedVariant = SettingsService.ReadEngineString(
                                    cfg,
                                    SettingsService.CharacterSection,
                                    SettingsService.VariantKey,
                                    CharacterCatalog.DefaultProfile.ProfileId);
                                this._model.SetActiveCharacterProfileId(storedVariant);

                                float storedSens = SettingsService.ReadEngineFloat(
                                    cfg,
                                    SettingsService.ControlsSection,
                                    SettingsService.MouseSensitivityKey,
                                    PlayerSettingsModel.DefaultMouseSensitivity);
                                this._model.SetMouseSensitivityMultiplier(storedSens);

                                bool storedInvertY = SettingsService.ReadEngineBool(
                                    cfg,
                                    SettingsService.ControlsSection,
                                    SettingsService.InvertYKey,
                                    false);
                                this._model.SetInvertYAxis(storedInvertY);

                                bool storedFullscreen = SettingsService.ReadEngineBool(
                                    cfg,
                                    SettingsService.DisplaySection,
                                    SettingsService.FullscreenKey,
                                    false);
                                this._model.SetIsFullscreen(storedFullscreen);

                                bool storedShowHint = SettingsService.ReadEngineBool(
                                    cfg,
                                    SettingsService.OnboardingSection,
                                    SettingsService.ShowControlsHintKey,
                                    true);
                                this._model.SetShowControlsHintOnStartup(storedShowHint);
                            }
                            else
                            {
                                //Do nothing
                            }
                        }
                        else
                        {
                            this._logService?.Warn<SettingsService>(
                                $"Failed to load {SettingsService.SettingsFilePath}: {loadError}.");
                        }
                    }
                    else
                    {
                        //Do nothing
                    }
                }
                catch (Exception exception)
                {
                    this._logService?.Warn<SettingsService>(
                        $"Failed to read persisted settings: {exception.Message}");
                }
            }
#endif
        }
        #endregion LoadFromEngineConfig

        #region PersistSettingValue
        /// <summary>
        /// Writes a single setting key either to the injected test writer delegate or to <c>user://settings.cfg</c>.
        /// </summary>
        /// <param name="section">INI section name.</param>
        /// <param name="key">INI key name.</param>
        /// <param name="value">Typed setting value.</param>
        private void PersistSettingValue(string section, string key, object value)
        {
            if (this._configWriter != null)
            {
                if (this._interactivePersistenceOverride != false)
                {
                    this._configWriter.Invoke(section, key, value);
                }
                else
                {
                    //Do nothing
                }
            }
            else if (this.IsInteractivePersistenceEnabled && GodotEngineHelper.IsEngineInitialized())
            {
#if GODOT
                lock (SettingsService._configSyncRoot)
                {
                    try
                    {
                        using ConfigFile cfg = new ConfigFile();
                        if (FileAccess.FileExists(SettingsService.SettingsFilePath))
                        {
                            cfg.Load(SettingsService.SettingsFilePath);
                        }
                        else
                        {
                            //Do nothing
                        }

                        Variant godotValue = SettingsService.ConvertToGodotVariant(value);
                        cfg.SetValue(section, key, godotValue);

                        Error saveError = cfg.Save(SettingsService.SettingsFilePath);
                        if (saveError != Error.Ok)
                        {
                            this._logService?.Warn<SettingsService>(
                                $"Failed to save setting [{section}] {key} to {SettingsService.SettingsFilePath}: {saveError}.");
                        }
                        else
                        {
                            //Do nothing
                        }
                    }
                    catch (Exception exception)
                    {
                        this._logService?.Warn<SettingsService>(
                            $"Failed to persist setting [{section}] {key}: {exception.Message}");
                    }
                }
#endif
            }
            else
            {
                //Do nothing
            }
        }
        #endregion PersistSettingValue

        #region ReadString
        /// <summary>
        /// Reads a string setting from a custom config reader delegate.
        /// </summary>
        /// <param name="reader">Reader delegate.</param>
        /// <param name="section">INI section name.</param>
        /// <param name="key">INI key name.</param>
        /// <param name="fallback">Default fallback value.</param>
        /// <returns>The resolved string value.</returns>
        private string ReadString(Func<string, string, object?, object?> reader, string section, string key, string fallback)
        {
            string result = fallback;

            try
            {
                object? raw = reader.Invoke(section, key, fallback);
                if (raw is string strVal && !string.IsNullOrWhiteSpace(strVal))
                {
                    result = strVal.Trim();
                }
                else
                {
                    //Do nothing
                }
            }
            catch
            {
                result = fallback;
            }

            return result;
        }
        #endregion ReadString

        #region ReadFloat
        /// <summary>
        /// Reads a float setting from a custom config reader delegate.
        /// </summary>
        /// <param name="reader">Reader delegate.</param>
        /// <param name="section">INI section name.</param>
        /// <param name="key">INI key name.</param>
        /// <param name="fallback">Default fallback value.</param>
        /// <returns>The resolved float value.</returns>
        private float ReadFloat(Func<string, string, object?, object?> reader, string section, string key, float fallback)
        {
            float result = fallback;

            try
            {
                object? raw = reader.Invoke(section, key, fallback);
                if (raw != null)
                {
                    float parsed = Convert.ToSingle(raw, CultureInfo.InvariantCulture);
                    if (float.IsFinite(parsed))
                    {
                        result = parsed;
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
            catch
            {
                result = fallback;
            }

            return result;
        }
        #endregion ReadFloat

        #region ReadBool
        /// <summary>
        /// Reads a boolean setting from a custom config reader delegate.
        /// </summary>
        /// <param name="reader">Reader delegate.</param>
        /// <param name="section">INI section name.</param>
        /// <param name="key">INI key name.</param>
        /// <param name="fallback">Default fallback value.</param>
        /// <returns>The resolved boolean value.</returns>
        private bool ReadBool(Func<string, string, object?, object?> reader, string section, string key, bool fallback)
        {
            bool result = fallback;

            try
            {
                object? raw = reader.Invoke(section, key, fallback);
                if (raw != null)
                {
                    result = Convert.ToBoolean(raw, CultureInfo.InvariantCulture);
                }
                else
                {
                    //Do nothing
                }
            }
            catch
            {
                result = fallback;
            }

            return result;
        }
        #endregion ReadBool

#if GODOT
        #region ReadEngineString
        /// <summary>
        /// Reads a string key safely from a loaded Godot <see cref="ConfigFile"/>.
        /// </summary>
        /// <param name="cfg">Loaded config file.</param>
        /// <param name="section">INI section name.</param>
        /// <param name="key">INI key name.</param>
        /// <param name="fallback">Default fallback string.</param>
        /// <returns>The stored string value or <paramref name="fallback"/>.</returns>
        private static string ReadEngineString(ConfigFile cfg, string section, string key, string fallback)
        {
            string result = fallback;

            if (cfg.HasSectionKey(section, key))
            {
                Variant storedValue = cfg.GetValue(section, key, fallback);
                if (storedValue.VariantType == Variant.Type.String)
                {
                    string candidate = storedValue.AsString();
                    if (!string.IsNullOrWhiteSpace(candidate))
                    {
                        result = candidate.Trim();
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
        #endregion ReadEngineString

        #region ReadEngineFloat
        /// <summary>
        /// Reads a numeric floating-point key safely from a loaded Godot <see cref="ConfigFile"/>.
        /// </summary>
        /// <param name="cfg">Loaded config file.</param>
        /// <param name="section">INI section name.</param>
        /// <param name="key">INI key name.</param>
        /// <param name="fallback">Default fallback float.</param>
        /// <returns>The stored float value or <paramref name="fallback"/>.</returns>
        private static float ReadEngineFloat(ConfigFile cfg, string section, string key, float fallback)
        {
            float result = fallback;

            if (cfg.HasSectionKey(section, key))
            {
                Variant storedValue = cfg.GetValue(section, key, fallback);
                if (storedValue.VariantType == Variant.Type.Float || storedValue.VariantType == Variant.Type.Int)
                {
                    float candidate = storedValue.AsSingle();
                    if (float.IsFinite(candidate))
                    {
                        result = candidate;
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
        #endregion ReadEngineFloat

        #region ReadEngineBool
        /// <summary>
        /// Reads a boolean key safely from a loaded Godot <see cref="ConfigFile"/>.
        /// </summary>
        /// <param name="cfg">Loaded config file.</param>
        /// <param name="section">INI section name.</param>
        /// <param name="key">INI key name.</param>
        /// <param name="fallback">Default fallback boolean.</param>
        /// <returns>The stored boolean value or <paramref name="fallback"/>.</returns>
        private static bool ReadEngineBool(ConfigFile cfg, string section, string key, bool fallback)
        {
            bool result = fallback;

            if (cfg.HasSectionKey(section, key))
            {
                Variant storedValue = cfg.GetValue(section, key, fallback);
                if (storedValue.VariantType == Variant.Type.Bool)
                {
                    result = storedValue.AsBool();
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
        #endregion ReadEngineBool

        #region ConvertToGodotVariant
        /// <summary>
        /// Converts a managed setting value to a Godot <see cref="Variant"/>.
        /// </summary>
        /// <param name="value">The managed value to convert.</param>
        /// <returns>The corresponding Godot <see cref="Variant"/>.</returns>
        private static Variant ConvertToGodotVariant(object value)
        {
            Variant result;

            if (value is bool boolValue)
            {
                result = Variant.From(boolValue);
            }
            else if (value is float floatValue)
            {
                result = Variant.From(floatValue);
            }
            else if (value is double doubleValue)
            {
                result = Variant.From((float)doubleValue);
            }
            else if (value is int intValue)
            {
                result = Variant.From(intValue);
            }
            else
            {
                result = Variant.From(value?.ToString() ?? string.Empty);
            }

            return result;
        }
        #endregion ConvertToGodotVariant
#endif

        #endregion Methods
    }
}
