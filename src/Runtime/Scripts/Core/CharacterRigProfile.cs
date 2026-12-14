#nullable enable

namespace Scripts.Core
{
    /// <summary>
    /// Encapsulates calibrated spatial dimensions, matte clay color swatch, polygon count,
    /// resource paths, and scene node identifiers for a selectable character rig profile.
    /// </summary>
    public readonly struct CharacterRigProfile
    {
        #region Properties

        /// <summary>
        /// Gets the stable case-insensitive profile identifier persisted to <c>user://settings.cfg</c>
        /// (for example, <c>"Female"</c> or <c>"Male"</c>).
        /// </summary>
        public string ProfileId { get; }

        /// <summary>
        /// Gets the legacy <see cref="CharacterModelVariant"/> enumeration associated with this profile.
        /// </summary>
        public CharacterModelVariant Variant { get; }

        /// <summary>
        /// Gets the human-readable UI display name (<c>"Female"</c> or <c>"Male"</c>).
        /// </summary>
        public string DisplayName { get; }

        /// <summary>
        /// Gets a concise architectural description of the rig's proportions and clay finish.
        /// </summary>
        public string SummaryDescription { get; }

        /// <summary>
        /// Gets the Godot <c>res://</c> model scene path for this character rig.
        /// </summary>
        public string ModelResourcePath { get; }

        /// <summary>
        /// Gets the expected child node name when instanced under <c>EntPlayer</c>.
        /// </summary>
        public string NodeName { get; }

        /// <summary>
        /// Gets the standing crown height in meters with soles flush at <c>Y = 0.00 m</c>.
        /// </summary>
        public float CrownHeightMeters { get; }

        /// <summary>
        /// Gets the calibrated first-person eye-level <c>CameraPivot.Position.Y</c> height in meters.
        /// </summary>
        public float EyeHeightMeters { get; }

        /// <summary>
        /// Gets the bottom-anchored standing <c>CapsuleShape3D</c> total height in meters.
        /// </summary>
        public float StandingCapsuleHeightMeters { get; }

        /// <summary>
        /// Gets the vertical center offset <c>CollisionShape3D.Position.Y</c> in meters (<c>Height / 2</c>).
        /// </summary>
        public float CapsuleCenterYMeters { get; }

        /// <summary>
        /// Gets the bottom-anchored crouched <c>CapsuleShape3D</c> total height in meters.
        /// </summary>
        public float CrouchCapsuleHeightMeters { get; }

        /// <summary>
        /// Gets the calibrated crouched first-person eye-level <c>CameraPivot.Position.Y</c> height in meters.
        /// </summary>
        public float CrouchEyeHeightMeters { get; }

        /// <summary>
        /// Gets the <c>CapsuleShape3D</c> horizontal radius in meters (default <c>0.30 m</c>).
        /// </summary>
        public float CapsuleRadiusMeters { get; }

        /// <summary>
        /// Gets the normalized red channel (<c>[0, 1]</c>) of the untextured matte clay swatch.
        /// </summary>
        public float ClayR { get; }

        /// <summary>
        /// Gets the normalized green channel (<c>[0, 1]</c>) of the untextured matte clay swatch.
        /// </summary>
        public float ClayG { get; }

        /// <summary>
        /// Gets the normalized blue channel (<c>[0, 1]</c>) of the untextured matte clay swatch.
        /// </summary>
        public float ClayB { get; }

        /// <summary>
        /// Gets the reference polygon (quad) count for technical showcase telemetry.
        /// </summary>
        public int QuadCount { get; }

        #endregion Properties

        #region Construction

        #region CharacterRigProfile
        /// <summary>
        /// Initializes a new instance of the <see cref="CharacterRigProfile"/> struct using legacy 10-parameter arguments.
        /// </summary>
        /// <param name="variant">The character model variant identifier.</param>
        /// <param name="displayName">Canonical persisted and UI display name.</param>
        /// <param name="modelResourcePath">Godot <c>res://</c> model path.</param>
        /// <param name="nodeName">Instanced rig child node name.</param>
        /// <param name="crownHeightMeters">Standing crown height in meters.</param>
        /// <param name="eyeHeightMeters">Calibrated first-person eye height in meters.</param>
        /// <param name="standingCapsuleHeightMeters">Standing capsule collider height in meters.</param>
        /// <param name="capsuleCenterYMeters">Standing capsule center Y offset in meters.</param>
        /// <param name="crouchCapsuleHeightMeters">Crouched capsule collider height in meters.</param>
        /// <param name="crouchEyeHeightMeters">Calibrated crouched first-person eye height in meters.</param>
        public CharacterRigProfile(
            CharacterModelVariant variant,
            string displayName,
            string modelResourcePath,
            string nodeName,
            float crownHeightMeters,
            float eyeHeightMeters,
            float standingCapsuleHeightMeters,
            float capsuleCenterYMeters,
            float crouchCapsuleHeightMeters = FirstPersonKinematics.CrouchCapsuleHeight,
            float crouchEyeHeightMeters = FirstPersonKinematics.CrouchEyeHeight)
            : this(
                string.IsNullOrWhiteSpace(displayName) ? variant.ToString() : displayName,
                variant,
                displayName,
                modelResourcePath,
                nodeName,
                crownHeightMeters,
                eyeHeightMeters,
                standingCapsuleHeightMeters,
                capsuleCenterYMeters,
                crouchCapsuleHeightMeters,
                crouchEyeHeightMeters,
                string.Empty,
                FirstPersonKinematics.DefaultCapsuleRadiusMeters,
                variant == CharacterModelVariant.Male ? 0.68f : 0.72f,
                0.70f,
                variant == CharacterModelVariant.Male ? 0.72f : 0.69f,
                variant == CharacterModelVariant.Male ? 4552 : 4864)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="CharacterRigProfile"/> struct with complete N-model metadata.
        /// </summary>
        /// <param name="profileId">Stable case-insensitive profile identifier persisted to settings.</param>
        /// <param name="variant">Associated legacy <see cref="CharacterModelVariant"/> enum value.</param>
        /// <param name="displayName">Human-readable UI display name.</param>
        /// <param name="modelResourcePath">Godot <c>res://</c> model path.</param>
        /// <param name="nodeName">Instanced rig child node name.</param>
        /// <param name="crownHeightMeters">Standing crown height in meters.</param>
        /// <param name="eyeHeightMeters">Calibrated first-person eye height in meters.</param>
        /// <param name="standingCapsuleHeightMeters">Standing capsule collider height in meters.</param>
        /// <param name="capsuleCenterYMeters">Standing capsule center Y offset in meters.</param>
        /// <param name="crouchCapsuleHeightMeters">Crouched capsule collider height in meters.</param>
        /// <param name="crouchEyeHeightMeters">Calibrated crouched first-person eye height in meters.</param>
        /// <param name="summaryDescription">Concise description of the rig proportions and clay finish.</param>
        /// <param name="capsuleRadiusMeters">Capsule collider radius in meters.</param>
        /// <param name="clayR">Normalized red channel of the matte clay swatch.</param>
        /// <param name="clayG">Normalized green channel of the matte clay swatch.</param>
        /// <param name="clayB">Normalized blue channel of the matte clay swatch.</param>
        /// <param name="quadCount">Reference polygon quad count for telemetry display.</param>
        public CharacterRigProfile(
            string profileId,
            CharacterModelVariant variant,
            string displayName,
            string modelResourcePath,
            string nodeName,
            float crownHeightMeters,
            float eyeHeightMeters,
            float standingCapsuleHeightMeters,
            float capsuleCenterYMeters,
            float crouchCapsuleHeightMeters = FirstPersonKinematics.CrouchCapsuleHeight,
            float crouchEyeHeightMeters = FirstPersonKinematics.CrouchEyeHeight,
            string summaryDescription = "",
            float capsuleRadiusMeters = FirstPersonKinematics.DefaultCapsuleRadiusMeters,
            float clayR = 0.72f,
            float clayG = 0.70f,
            float clayB = 0.69f,
            int quadCount = 0)
        {
            string safeDisplayName = string.IsNullOrWhiteSpace(displayName)
                ? (string.IsNullOrWhiteSpace(profileId) ? variant.ToString() : profileId.Trim())
                : displayName.Trim();
            string safeProfileId = string.IsNullOrWhiteSpace(profileId) ? safeDisplayName : profileId.Trim();

            this.ProfileId = safeProfileId;
            this.Variant = variant;
            this.DisplayName = safeDisplayName;
            this.ModelResourcePath = modelResourcePath ?? string.Empty;
            this.NodeName = nodeName ?? string.Empty;
            this.CrownHeightMeters = crownHeightMeters;
            this.EyeHeightMeters = eyeHeightMeters;
            this.StandingCapsuleHeightMeters = standingCapsuleHeightMeters;
            this.CapsuleCenterYMeters = capsuleCenterYMeters;
            this.CrouchCapsuleHeightMeters = crouchCapsuleHeightMeters;
            this.CrouchEyeHeightMeters = crouchEyeHeightMeters;
            this.SummaryDescription = summaryDescription ?? string.Empty;
            this.CapsuleRadiusMeters = capsuleRadiusMeters;
            this.ClayR = clayR;
            this.ClayG = clayG;
            this.ClayB = clayB;
            this.QuadCount = quadCount > 0 ? quadCount : 0;
        }
        #endregion CharacterRigProfile

        #endregion Construction
    }
}
