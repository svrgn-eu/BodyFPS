#nullable enable
using System;
using System.Collections.Generic;
using Scripts.Core;

namespace Core.Services.Contracts
{
    /// <summary>
    /// Represents the outcome of a pre-mutation character transition validation check.
    /// </summary>
    public readonly struct CharacterTransitionValidation
    {
        #region Properties

        /// <summary>
        /// Gets a value indicating whether the candidate character transition is permitted.
        /// </summary>
        public bool IsAllowed { get; }

        /// <summary>
        /// Gets an optional human-readable explanation when <see cref="IsAllowed"/> is <c>false</c>.
        /// </summary>
        public string? RejectionReason { get; }

        #endregion Properties

        #region Construction

        #region CharacterTransitionValidation
        /// <summary>
        /// Initializes a new instance of the <see cref="CharacterTransitionValidation"/> struct.
        /// </summary>
        /// <param name="isAllowed">Whether the transition is permitted.</param>
        /// <param name="rejectionReason">Optional rejection explanation when disallowed.</param>
        public CharacterTransitionValidation(bool isAllowed, string? rejectionReason = null)
        {
            this.IsAllowed = isAllowed;
            this.RejectionReason = rejectionReason;
        }
        #endregion CharacterTransitionValidation

        #endregion Construction

        #region Methods

        #region Allowed
        /// <summary>
        /// Creates a validation result permitting the character transition.
        /// </summary>
        /// <returns>An allowed <see cref="CharacterTransitionValidation"/> instance.</returns>
        public static CharacterTransitionValidation Allowed()
        {
            CharacterTransitionValidation result = new CharacterTransitionValidation(true, null);
            return result;
        }
        #endregion Allowed

        #region Rejected
        /// <summary>
        /// Creates a validation result rejecting the character transition with <paramref name="reason"/>.
        /// </summary>
        /// <param name="reason">Human-readable rejection explanation.</param>
        /// <returns>A disallowed <see cref="CharacterTransitionValidation"/> instance.</returns>
        public static CharacterTransitionValidation Rejected(string reason)
        {
            string safeReason = string.IsNullOrWhiteSpace(reason)
                ? "Character transition rejected."
                : reason.Trim();
            CharacterTransitionValidation result = new CharacterTransitionValidation(false, safeReason);
            return result;
        }
        #endregion Rejected

        #endregion Methods
    }

    /// <summary>
    /// Contract for managing the active N-model <see cref="CharacterRigProfile"/> catalog,
    /// legacy <see cref="CharacterModelVariant"/> compatibility, pre-mutation transition validation,
    /// idempotent change notifications, and session persistence.
    /// </summary>
    public interface ICharacterSelectionService
    {
        #region Events

        /// <summary>
        /// Raised idempotently whenever <see cref="CurrentVariant"/> transitions to a different variant.
        /// </summary>
        event Action<CharacterModelVariant>? VariantChanged;

        /// <summary>
        /// Raised idempotently whenever <see cref="CurrentProfile"/> transitions to a different profile.
        /// </summary>
        event Action<CharacterRigProfile>? ProfileChanged;

        #endregion Events

        #region Properties

        /// <summary>
        /// Gets the currently active player character model variant.
        /// </summary>
        CharacterModelVariant CurrentVariant { get; }

        /// <summary>
        /// Gets the calibrated spatial and resource profile for the active character rig.
        /// </summary>
        CharacterRigProfile CurrentProfile { get; }

        /// <summary>
        /// Gets the ordered list of available character rig profiles.
        /// </summary>
        IReadOnlyList<CharacterRigProfile> AvailableProfiles { get; }

        /// <summary>
        /// Gets the zero-based index of <see cref="CurrentProfile"/> within <see cref="AvailableProfiles"/>.
        /// </summary>
        int CurrentIndex { get; }

        #endregion Properties

        #region Methods

        /// <summary>
        /// Applies the requested <see cref="CharacterModelVariant"/> when permitted by feature configuration
        /// and active transition validators, optionally persisting the choice.
        /// </summary>
        /// <param name="variant">The desired character model variant.</param>
        /// <param name="persist">Whether to persist the selection during interactive sessions.</param>
        /// <returns><c>true</c> if <paramref name="variant"/> is active after the call; otherwise, <c>false</c>.</returns>
        bool SetVariant(CharacterModelVariant variant, bool persist = true);

        /// <summary>
        /// Cycles to the next permitted character variant, optionally persisting the choice.
        /// </summary>
        /// <param name="persist">Whether to persist the selection during interactive sessions.</param>
        /// <returns>The active <see cref="CharacterModelVariant"/> after cycling.</returns>
        CharacterModelVariant CycleVariant(bool persist = true);

        /// <summary>
        /// Applies the character profile identified by <paramref name="profileId"/> when permitted by
        /// feature configuration and registered validators, optionally persisting the choice.
        /// </summary>
        /// <param name="profileId">The target profile identifier.</param>
        /// <param name="persist">Whether to persist the selection during interactive sessions.</param>
        /// <returns><c>true</c> if the target profile is active after the call; otherwise, <c>false</c>.</returns>
        bool SetProfile(string profileId, bool persist = true);

        /// <summary>
        /// Steps forward or backward across <see cref="AvailableProfiles"/> by <paramref name="direction"/>,
        /// committing the first candidate permitted by active validators.
        /// </summary>
        /// <param name="direction">Signed step direction (<c>+1</c> next, <c>-1</c> previous).</param>
        /// <param name="persist">Whether to persist the selection during interactive sessions.</param>
        /// <returns>The active <see cref="CharacterRigProfile"/> after stepping.</returns>
        CharacterRigProfile StepProfile(int direction, bool persist = true);

        /// <summary>
        /// Evaluates whether transitioning to <paramref name="profileId"/> is permitted without mutating state.
        /// </summary>
        /// <param name="profileId">The target profile identifier to evaluate.</param>
        /// <returns>The validation result indicating eligibility and any rejection reason.</returns>
        CharacterTransitionValidation CanSelectProfile(string profileId);

        /// <summary>
        /// Evaluates whether transitioning to <paramref name="variant"/> is permitted without mutating state.
        /// </summary>
        /// <param name="variant">The target character variant to evaluate.</param>
        /// <returns>The validation result indicating eligibility and any rejection reason.</returns>
        CharacterTransitionValidation CanSelectVariant(CharacterModelVariant variant);

        /// <summary>
        /// Evaluates whether transitioning to <paramref name="variant"/> is permitted without mutating state.
        /// </summary>
        /// <param name="variant">The target character variant to evaluate.</param>
        /// <param name="rejectionReason">Receives the rejection explanation if disallowed; otherwise, <c>null</c>.</param>
        /// <returns><c>true</c> if the transition is permitted; otherwise, <c>false</c>.</returns>
        bool CanSelectVariant(CharacterModelVariant variant, out string? rejectionReason);

        /// <summary>
        /// Registers a pre-mutation transition validator evaluated before applying any character switch.
        /// </summary>
        /// <param name="validator">The validator predicate returning a <see cref="CharacterTransitionValidation"/>.</param>
        void RegisterTransitionValidator(Func<CharacterRigProfile, CharacterTransitionValidation> validator);

        /// <summary>
        /// Unregisters a previously registered pre-mutation transition validator.
        /// </summary>
        /// <param name="validator">The validator delegate to remove.</param>
        void UnregisterTransitionValidator(Func<CharacterRigProfile, CharacterTransitionValidation> validator);

        #endregion Methods
    }
}
