#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Scripts.Core
{
    /// <summary>
    /// Data-driven N-model catalog registry and lookup utilities for selectable humanoid character rigs.
    /// </summary>
    public static class CharacterCatalog
    {
        #region Properties

        /// <summary>
        /// Canonical <c>1.70 m</c> female humanoid rig profile (<c>MdlFemaleBase.glb</c>).
        /// </summary>
        public static readonly CharacterRigProfile FemaleProfile = new CharacterRigProfile(
            FirstPersonKinematics.FemaleDisplayName,
            CharacterModelVariant.Female,
            FirstPersonKinematics.FemaleDisplayName,
            FirstPersonKinematics.FemaleModelResourcePath,
            FirstPersonKinematics.FemaleModelNodeName,
            FirstPersonKinematics.DefaultFemaleCrownHeight,
            FirstPersonKinematics.DefaultFemaleEyeHeight,
            FirstPersonKinematics.DefaultFemaleCapsuleHeight,
            FirstPersonKinematics.DefaultFemaleCapsuleCenterY,
            FirstPersonKinematics.CrouchCapsuleHeight,
            FirstPersonKinematics.CrouchEyeHeight,
            "Warm Matte Clay • 1.70 m Humanoid Rig",
            FirstPersonKinematics.DefaultCapsuleRadiusMeters,
            0.72f,
            0.70f,
            0.69f,
            4864);

        /// <summary>
        /// Canonical <c>1.85 m</c> male humanoid rig profile (<c>MdlMaleBase.glb</c>).
        /// </summary>
        public static readonly CharacterRigProfile MaleProfile = new CharacterRigProfile(
            FirstPersonKinematics.MaleDisplayName,
            CharacterModelVariant.Male,
            FirstPersonKinematics.MaleDisplayName,
            FirstPersonKinematics.MaleModelResourcePath,
            FirstPersonKinematics.MaleModelNodeName,
            FirstPersonKinematics.DefaultMaleCrownHeight,
            FirstPersonKinematics.DefaultMaleEyeHeight,
            FirstPersonKinematics.DefaultMaleCapsuleHeight,
            FirstPersonKinematics.DefaultMaleCapsuleCenterY,
            FirstPersonKinematics.DefaultMaleCrouchCapsuleHeight,
            FirstPersonKinematics.DefaultMaleCrouchEyeHeight,
            "Cool Matte Clay • 1.85 m Humanoid Rig",
            FirstPersonKinematics.DefaultCapsuleRadiusMeters,
            0.68f,
            0.70f,
            0.72f,
            4552);

        /// <summary>
        /// Gets the default fallback character rig profile (<see cref="FemaleProfile"/>).
        /// </summary>
        public static CharacterRigProfile DefaultProfile
        {
            get
            {
                CharacterRigProfile result = CharacterCatalog.FemaleProfile;
                return result;
            }
        }

        /// <summary>
        /// Gets the ordered immutable default roster of character rig profiles.
        /// </summary>
        public static IReadOnlyList<CharacterRigProfile> DefaultProfiles { get; } = new List<CharacterRigProfile>
        {
            CharacterCatalog.FemaleProfile,
            CharacterCatalog.MaleProfile
        }.AsReadOnly();

        #endregion Properties

        #region Methods

        #region StepCatalogIndex
        /// <summary>
        /// Computes a wrapped catalog index after stepping <paramref name="currentIndex"/> by <paramref name="delta"/>
        /// across a roster of <paramref name="count"/> entries.
        /// </summary>
        /// <param name="currentIndex">The current zero-based index.</param>
        /// <param name="delta">The signed step offset (positive or negative).</param>
        /// <param name="count">The total number of catalog entries.</param>
        /// <returns>The wrapped index in <c>[0, count - 1]</c>, or <c>0</c> when <paramref name="count"/> is non-positive.</returns>
        public static int StepCatalogIndex(int currentIndex, int delta, int count)
        {
            int result = 0;

            if (count > 0)
            {
                int normalized = (currentIndex + delta) % count;
                if (normalized < 0)
                {
                    normalized += count;
                }
                else
                {
                    //Do nothing
                }

                result = normalized;
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion StepCatalogIndex

        #region FindProfileIndexById
        /// <summary>
        /// Finds the zero-based index of a profile matching <paramref name="rawId"/> (case-insensitive, trimmed)
        /// within <paramref name="catalog"/>.
        /// </summary>
        /// <param name="rawId">The candidate profile identifier or display name.</param>
        /// <param name="catalog">Optional catalog list (defaults to <see cref="DefaultProfiles"/>).</param>
        /// <returns>The matching zero-based index, or <c>-1</c> if not found.</returns>
        public static int FindProfileIndexById(string? rawId, IReadOnlyList<CharacterRigProfile>? catalog = null)
        {
            int result = -1;

            if (!string.IsNullOrWhiteSpace(rawId))
            {
                IReadOnlyList<CharacterRigProfile> effectiveCatalog =
                    (catalog != null && catalog.Count > 0) ? catalog : CharacterCatalog.DefaultProfiles;
                string trimmedId = rawId.Trim();

                int index = 0;
                while (index < effectiveCatalog.Count && result < 0)
                {
                    CharacterRigProfile candidate = effectiveCatalog[index];
                    if (string.Equals(candidate.ProfileId, trimmedId, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(candidate.DisplayName, trimmedId, StringComparison.OrdinalIgnoreCase))
                    {
                        result = index;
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
        #endregion FindProfileIndexById

        #region TryResolveProfileById
        /// <summary>
        /// Resolves a character profile by case-insensitive, whitespace-trimmed identifier,
        /// falling back deterministically to the first catalog entry or <see cref="DefaultProfile"/>.
        /// </summary>
        /// <param name="rawId">The candidate profile identifier.</param>
        /// <param name="catalog">Optional catalog list (defaults to <see cref="DefaultProfiles"/>).</param>
        /// <param name="profile">Receives the resolved profile, or the deterministic fallback.</param>
        /// <returns><c>true</c> if <paramref name="rawId"/> matched a registered profile; otherwise, <c>false</c>.</returns>
        public static bool TryResolveProfileById(
            string? rawId,
            IReadOnlyList<CharacterRigProfile>? catalog,
            out CharacterRigProfile profile)
        {
            bool result = false;
            IReadOnlyList<CharacterRigProfile> effectiveCatalog =
                (catalog != null && catalog.Count > 0) ? catalog : CharacterCatalog.DefaultProfiles;
            profile = effectiveCatalog[0];

            int matchedIndex = CharacterCatalog.FindProfileIndexById(rawId, effectiveCatalog);
            if (matchedIndex >= 0)
            {
                profile = effectiveCatalog[matchedIndex];
                result = true;
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion TryResolveProfileById

        #region FilterAvailableProfiles
        /// <summary>
        /// Filters <paramref name="catalog"/> to entries whose <see cref="CharacterRigProfile.ModelResourcePath"/>
        /// satisfies <paramref name="resourceExistsPredicate"/>, guaranteeing a non-empty fallback list.
        /// </summary>
        /// <param name="catalog">Optional source catalog (defaults to <see cref="DefaultProfiles"/>).</param>
        /// <param name="resourceExistsPredicate">Optional predicate testing resource availability.</param>
        /// <returns>A non-empty immutable list of available <see cref="CharacterRigProfile"/> entries.</returns>
        public static IReadOnlyList<CharacterRigProfile> FilterAvailableProfiles(
            IReadOnlyList<CharacterRigProfile>? catalog,
            Func<string, bool>? resourceExistsPredicate)
        {
            IReadOnlyList<CharacterRigProfile> result;
            IReadOnlyList<CharacterRigProfile> effectiveCatalog =
                (catalog != null && catalog.Count > 0) ? catalog : CharacterCatalog.DefaultProfiles;

            if (resourceExistsPredicate == null)
            {
                List<CharacterRigProfile> copy = new List<CharacterRigProfile>(effectiveCatalog.Count);
                int copyIndex = 0;
                while (copyIndex < effectiveCatalog.Count)
                {
                    copy.Add(effectiveCatalog[copyIndex]);
                    copyIndex++;
                }

                result = copy.AsReadOnly();
            }
            else
            {
                List<CharacterRigProfile> filtered = new List<CharacterRigProfile>(effectiveCatalog.Count);
                int index = 0;
                while (index < effectiveCatalog.Count)
                {
                    CharacterRigProfile entry = effectiveCatalog[index];
                    if (!string.IsNullOrWhiteSpace(entry.ModelResourcePath) &&
                        resourceExistsPredicate.Invoke(entry.ModelResourcePath))
                    {
                        filtered.Add(entry);
                    }
                    else
                    {
                        //Do nothing
                    }

                    index++;
                }

                if (filtered.Count == 0)
                {
                    filtered.Add(effectiveCatalog[0]);
                }
                else
                {
                    //Do nothing
                }

                result = filtered.AsReadOnly();
            }

            return result;
        }
        #endregion FilterAvailableProfiles

        #region FormatClearanceWarning
        /// <summary>
        /// Formats the overhead clearance warning string for a character rig that cannot stand at the current location.
        /// </summary>
        /// <param name="profile">The obstructed target character rig profile.</param>
        /// <returns>A formatted clearance warning string showing required headroom in meters.</returns>
        public static string FormatClearanceWarning(CharacterRigProfile profile)
        {
            float requiredMeters = profile.StandingCapsuleHeightMeters + FirstPersonKinematics.OverheadClearanceMarginMeters;
            string result = string.Format(
                CultureInfo.InvariantCulture,
                "Insufficient headroom (requires {0:F2} m)",
                requiredMeters);
            return result;
        }
        #endregion FormatClearanceWarning

        #endregion Methods
    }
}
