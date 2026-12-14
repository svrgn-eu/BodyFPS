#nullable enable
using System;
using System.Collections.Generic;
using Core.Services.Contracts;
using Scripts.Core;

namespace Core.Services.Implementations
{
    /// <summary>
    /// Coordinates runtime player N-model <see cref="CharacterRigProfile"/> selection,
    /// legacy <see cref="CharacterModelVariant"/> compatibility, pre-mutation transition validation,
    /// idempotent change notifications, and centralized <see cref="ISettingsService"/> persistence
    /// while remaining fully testable outside the Godot runtime under <c>dotnet test</c>.
    /// </summary>
    public class CharacterSelectionService : ICharacterSelectionService
    {
        #region Events

        /// <inheritdoc />
        public event Action<CharacterModelVariant>? VariantChanged;

        /// <inheritdoc />
        public event Action<CharacterRigProfile>? ProfileChanged;

        #endregion Events

        #region Properties

        /// <summary>
        /// User settings file path storing persisted interactive character selection preferences.
        /// </summary>
        public const string SettingsFilePath = SettingsService.SettingsFilePath;

        /// <summary>
        /// INI section name storing character selection preferences inside <see cref="SettingsFilePath"/>.
        /// </summary>
        public const string CharacterSection = SettingsService.CharacterSection;

        /// <summary>
        /// INI key name storing the selected profile identifier string.
        /// </summary>
        public const string VariantKey = SettingsService.VariantKey;

        /// <summary>
        /// Optional feature toggle service governing whether character selection is enabled.
        /// </summary>
        private readonly IFeatureService? _featureService;

        /// <summary>
        /// Optional centralized settings service owning <c>user://settings.cfg</c> persistence.
        /// </summary>
        private readonly ISettingsService? _settingsService;

        /// <summary>
        /// Optional structured log service for recording profile changes and validation diagnostics.
        /// </summary>
        private readonly ILogService? _logService;

        /// <summary>
        /// Optional custom reader override for persisted profile identifiers.
        /// </summary>
        private readonly Func<string?>? _persistedVariantReader;

        /// <summary>
        /// Optional custom writer override for persisted profile identifiers.
        /// </summary>
        private readonly Action<string>? _persistedVariantWriter;

        /// <summary>
        /// Registered pre-mutation transition validators evaluated prior to committing any character swap.
        /// </summary>
        private readonly List<Func<CharacterRigProfile, CharacterTransitionValidation>> _transitionValidators;

        /// <inheritdoc />
        public CharacterModelVariant CurrentVariant { get; private set; }

        /// <inheritdoc />
        public CharacterRigProfile CurrentProfile { get; private set; }

        /// <inheritdoc />
        public IReadOnlyList<CharacterRigProfile> AvailableProfiles { get; }

        /// <inheritdoc />
        public int CurrentIndex { get; private set; }

        #endregion Properties

        #region Construction

        #region CharacterSelectionService
        /// <summary>
        /// Initializes a new instance of the <see cref="CharacterSelectionService"/> class with default headless state.
        /// </summary>
        public CharacterSelectionService()
            : this(null, null, null, null, null, null, null)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="CharacterSelectionService"/> class with optional feature and log services.
        /// </summary>
        /// <param name="featureService">Optional feature flag service.</param>
        /// <param name="logService">Optional structured logging service.</param>
        public CharacterSelectionService(IFeatureService? featureService, ILogService? logService = null)
            : this(featureService, null, logService, null, null, null, null)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="CharacterSelectionService"/> class with explicit persistence delegates.
        /// </summary>
        /// <param name="featureService">Optional feature flag service.</param>
        /// <param name="logService">Optional structured logging service.</param>
        /// <param name="persistedVariantReader">Optional reader returning a persisted profile identifier string.</param>
        /// <param name="persistedVariantWriter">Optional writer persisting the active profile identifier.</param>
        public CharacterSelectionService(
            IFeatureService? featureService,
            ILogService? logService,
            Func<string?>? persistedVariantReader,
            Action<string>? persistedVariantWriter)
            : this(featureService, null, logService, persistedVariantReader, persistedVariantWriter, null, null)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="CharacterSelectionService"/> class with centralized settings
        /// and optional custom N-model catalog filtering.
        /// </summary>
        /// <param name="featureService">Optional feature flag service.</param>
        /// <param name="settingsService">Optional centralized settings service.</param>
        /// <param name="logService">Optional structured logging service.</param>
        /// <param name="customCatalog">Optional custom character rig catalog.</param>
        /// <param name="resourceExistsPredicate">Optional predicate verifying character scene availability.</param>
        public CharacterSelectionService(
            IFeatureService? featureService,
            ISettingsService? settingsService,
            ILogService? logService,
            IReadOnlyList<CharacterRigProfile>? customCatalog = null,
            Func<string, bool>? resourceExistsPredicate = null)
            : this(featureService, settingsService, logService, null, null, customCatalog, resourceExistsPredicate)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="CharacterSelectionService"/> class with full dependency
        /// and catalog injection support.
        /// </summary>
        /// <param name="featureService">Optional feature flag service.</param>
        /// <param name="settingsService">Optional centralized settings service.</param>
        /// <param name="logService">Optional structured logging service.</param>
        /// <param name="persistedVariantReader">Optional reader returning a persisted profile identifier.</param>
        /// <param name="persistedVariantWriter">Optional writer persisting the active profile identifier.</param>
        /// <param name="customCatalog">Optional custom character rig catalog.</param>
        /// <param name="resourceExistsPredicate">Optional predicate verifying character scene availability.</param>
        public CharacterSelectionService(
            IFeatureService? featureService,
            ISettingsService? settingsService,
            ILogService? logService,
            Func<string?>? persistedVariantReader,
            Action<string>? persistedVariantWriter,
            IReadOnlyList<CharacterRigProfile>? customCatalog = null,
            Func<string, bool>? resourceExistsPredicate = null)
        {
            this._featureService = featureService;
            this._settingsService = settingsService;
            this._logService = logService;
            this._persistedVariantReader = persistedVariantReader;
            this._persistedVariantWriter = persistedVariantWriter;
            this._transitionValidators = new List<Func<CharacterRigProfile, CharacterTransitionValidation>>();
            this.AvailableProfiles = CharacterCatalog.FilterAvailableProfiles(customCatalog, resourceExistsPredicate);

            int initialIndex = this.ResolveInitialIndex();
            this.CurrentIndex = initialIndex;
            this.CurrentProfile = this.AvailableProfiles[initialIndex];
            this.CurrentVariant = this.CurrentProfile.Variant;
        }
        #endregion CharacterSelectionService

        #endregion Construction

        #region Methods

        #region SetVariant
        /// <inheritdoc />
        public bool SetVariant(CharacterModelVariant variant, bool persist = true)
        {
            string targetProfileId = this.ResolveProfileIdForVariant(variant);
            bool result = this.SetProfile(targetProfileId, persist);
            return result;
        }
        #endregion SetVariant

        #region CycleVariant
        /// <inheritdoc />
        public CharacterModelVariant CycleVariant(bool persist = true)
        {
            this.StepProfile(1, persist);
            CharacterModelVariant result = this.CurrentVariant;
            return result;
        }
        #endregion CycleVariant

        #region SetProfile
        /// <inheritdoc />
        public bool SetProfile(string profileId, bool persist = true)
        {
            bool result = false;
            int targetIndex = CharacterCatalog.FindProfileIndexById(profileId, this.AvailableProfiles);

            if (targetIndex < 0)
            {
                this._logService?.Warn<CharacterSelectionService>(
                    $"Character profile '{profileId}' was not found in the available catalog.");
                result = false;
            }
            else if (targetIndex == this.CurrentIndex)
            {
                result = true;
            }
            else
            {
                CharacterRigProfile targetProfile = this.AvailableProfiles[targetIndex];
                CharacterTransitionValidation validation = this.CanSelectProfile(targetProfile.ProfileId);

                if (validation.IsAllowed)
                {
                    this.CurrentIndex = targetIndex;
                    this.CurrentProfile = targetProfile;
                    this.CurrentVariant = targetProfile.Variant;

                    this._logService?.Info<CharacterSelectionService>(
                        $"Character profile changed: ProfileId={targetProfile.ProfileId}, Variant={this.CurrentVariant}.");

                    if (persist)
                    {
                        this.WritePersistedProfileId(targetProfile.ProfileId);
                    }
                    else
                    {
                        //Do nothing
                    }

                    this.VariantChanged?.Invoke(this.CurrentVariant);
                    this.ProfileChanged?.Invoke(this.CurrentProfile);
                    result = true;
                }
                else
                {
                    this._logService?.Info<CharacterSelectionService>(
                        $"Character transition to '{targetProfile.ProfileId}' rejected: {validation.RejectionReason}");
                    result = false;
                }
            }

            return result;
        }
        #endregion SetProfile

        #region StepProfile
        /// <inheritdoc />
        public CharacterRigProfile StepProfile(int direction, bool persist = true)
        {
            CharacterRigProfile result = this.CurrentProfile;
            int count = this.AvailableProfiles.Count;

            if (count > 1 && direction != 0)
            {
                int normalizedStep = direction < 0 ? -1 : 1;
                int attempt = 0;
                int candidateIndex = this.CurrentIndex;
                bool applied = false;

                while (attempt < count - 1 && !applied)
                {
                    candidateIndex = CharacterCatalog.StepCatalogIndex(candidateIndex, normalizedStep, count);
                    CharacterRigProfile candidateProfile = this.AvailableProfiles[candidateIndex];
                    CharacterTransitionValidation validation = this.CanSelectProfile(candidateProfile.ProfileId);

                    if (validation.IsAllowed)
                    {
                        applied = this.SetProfile(candidateProfile.ProfileId, persist);
                        if (applied)
                        {
                            result = this.CurrentProfile;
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

                    attempt++;
                }

                if (!applied)
                {
                    this._logService?.Info<CharacterSelectionService>(
                        $"No candidate profile permitted transition from '{this.CurrentProfile.ProfileId}'.");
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
        #endregion StepProfile

        #region CanSelectProfile
        /// <inheritdoc />
        public CharacterTransitionValidation CanSelectProfile(string profileId)
        {
            CharacterTransitionValidation result = CharacterTransitionValidation.Allowed();
            int targetIndex = CharacterCatalog.FindProfileIndexById(profileId, this.AvailableProfiles);

            if (targetIndex < 0)
            {
                result = CharacterTransitionValidation.Rejected(
                    $"Character profile '{profileId}' is not available in the active catalog.");
            }
            else if (targetIndex == this.CurrentIndex)
            {
                result = CharacterTransitionValidation.Allowed();
            }
            else if (!this.IsSelectionFeatureEnabled())
            {
                result = CharacterTransitionValidation.Rejected(
                    "Character selection is disabled by feature configuration.");
            }
            else
            {
                CharacterRigProfile candidateProfile = this.AvailableProfiles[targetIndex];
                int validatorIndex = 0;
                while (validatorIndex < this._transitionValidators.Count && result.IsAllowed)
                {
                    Func<CharacterRigProfile, CharacterTransitionValidation> validator = this._transitionValidators[validatorIndex];
                    CharacterTransitionValidation candidateValidation = validator.Invoke(candidateProfile);

                    if (!candidateValidation.IsAllowed)
                    {
                        result = candidateValidation;
                    }
                    else
                    {
                        //Do nothing
                    }

                    validatorIndex++;
                }
            }

            return result;
        }
        #endregion CanSelectProfile

        #region CanSelectVariant
        /// <inheritdoc />
        public CharacterTransitionValidation CanSelectVariant(CharacterModelVariant variant)
        {
            string targetProfileId = this.ResolveProfileIdForVariant(variant);
            CharacterTransitionValidation result = this.CanSelectProfile(targetProfileId);
            return result;
        }

        /// <inheritdoc />
        public bool CanSelectVariant(CharacterModelVariant variant, out string? rejectionReason)
        {
            CharacterTransitionValidation validation = this.CanSelectVariant(variant);
            rejectionReason = validation.RejectionReason;
            bool result = validation.IsAllowed;
            return result;
        }
        #endregion CanSelectVariant

        #region RegisterTransitionValidator
        /// <inheritdoc />
        public void RegisterTransitionValidator(Func<CharacterRigProfile, CharacterTransitionValidation> validator)
        {
            if (validator != null)
            {
                bool alreadyPresent = false;
                int index = 0;
                while (index < this._transitionValidators.Count && !alreadyPresent)
                {
                    if (object.ReferenceEquals(this._transitionValidators[index], validator))
                    {
                        alreadyPresent = true;
                    }
                    else
                    {
                        //Do nothing
                    }

                    index++;
                }

                if (!alreadyPresent)
                {
                    this._transitionValidators.Add(validator);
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
        #endregion RegisterTransitionValidator

        #region UnregisterTransitionValidator
        /// <inheritdoc />
        public void UnregisterTransitionValidator(Func<CharacterRigProfile, CharacterTransitionValidation> validator)
        {
            if (validator != null)
            {
                int index = this._transitionValidators.Count - 1;
                while (index >= 0)
                {
                    if (object.ReferenceEquals(this._transitionValidators[index], validator))
                    {
                        this._transitionValidators.RemoveAt(index);
                    }
                    else
                    {
                        //Do nothing
                    }

                    index--;
                }
            }
            else
            {
                //Do nothing
            }
        }
        #endregion UnregisterTransitionValidator

        #region IsSelectionFeatureEnabled
        /// <summary>
        /// Evaluates whether runtime character selection is currently enabled by <see cref="IFeatureService"/>.
        /// </summary>
        /// <returns><c>true</c> if character selection is enabled or no feature service is bound; otherwise, <c>false</c>.</returns>
        private bool IsSelectionFeatureEnabled()
        {
            bool result = true;

            if (this._featureService != null && !this._featureService.IsCharacterSelectionEnabled)
            {
                result = false;
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion IsSelectionFeatureEnabled

        #region ResolveInitialIndex
        /// <summary>
        /// Resolves the startup catalog index from injected reader delegate or <see cref="ISettingsService"/>,
        /// enforcing index <c>0</c> when disabled, unset, or unknown.
        /// </summary>
        /// <returns>The resolved zero-based startup catalog index.</returns>
        private int ResolveInitialIndex()
        {
            int result = 0;

            if (this.IsSelectionFeatureEnabled())
            {
                string? rawPersisted = null;

                if (this._persistedVariantReader != null)
                {
                    rawPersisted = this._persistedVariantReader.Invoke();
                }
                else if (this._settingsService != null)
                {
                    rawPersisted = this._settingsService.ActiveCharacterProfileId;
                }
                else
                {
                    //Do nothing
                }

                int matchedIndex = CharacterCatalog.FindProfileIndexById(rawPersisted, this.AvailableProfiles);
                if (matchedIndex >= 0)
                {
                    result = matchedIndex;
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
        #endregion ResolveInitialIndex

        #region ResolveProfileIdForVariant
        /// <summary>
        /// Resolves the canonical profile identifier inside <see cref="AvailableProfiles"/> corresponding to <paramref name="variant"/>.
        /// </summary>
        /// <param name="variant">The legacy variant enum value.</param>
        /// <returns>The matching profile identifier, or the fallback profile identifier at index <c>0</c>.</returns>
        private string ResolveProfileIdForVariant(CharacterModelVariant variant)
        {
            string result = this.AvailableProfiles[0].ProfileId;
            string preferredId = variant == CharacterModelVariant.Male
                ? FirstPersonKinematics.MaleDisplayName
                : FirstPersonKinematics.FemaleDisplayName;

            int exactIndex = CharacterCatalog.FindProfileIndexById(preferredId, this.AvailableProfiles);
            if (exactIndex >= 0)
            {
                result = this.AvailableProfiles[exactIndex].ProfileId;
            }
            else
            {
                int index = 0;
                bool foundByEnum = false;
                while (index < this.AvailableProfiles.Count && !foundByEnum)
                {
                    if (this.AvailableProfiles[index].Variant == variant)
                    {
                        result = this.AvailableProfiles[index].ProfileId;
                        foundByEnum = true;
                    }
                    else
                    {
                        //Do nothing
                    }

                    index++;
                }
            }

            return result;
        }
        #endregion ResolveProfileIdForVariant

        #region WritePersistedProfileId
        /// <summary>
        /// Persists <paramref name="profileId"/> via custom writer delegate or <see cref="ISettingsService"/>.
        /// </summary>
        /// <param name="profileId">The active profile identifier to persist.</param>
        private void WritePersistedProfileId(string profileId)
        {
            if (this._persistedVariantWriter != null)
            {
                this._persistedVariantWriter.Invoke(profileId);
            }
            else if (this._settingsService != null)
            {
                this._settingsService.SetActiveCharacterProfileId(profileId, true);
            }
            else
            {
                //Do nothing
            }
        }
        #endregion WritePersistedProfileId

        #endregion Methods
    }
}
