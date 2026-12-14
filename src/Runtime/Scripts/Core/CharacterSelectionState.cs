#nullable enable
using System;
using System.Collections.Generic;

namespace Scripts.Core
{
    /// <summary>
    /// Encapsulates deterministic fixed-scale camera framing metrics for the 3D character preview stage.
    /// </summary>
    public readonly struct StageCameraFraming
    {
        #region Properties

        /// <summary>
        /// Gets the vertical camera center height in meters.
        /// </summary>
        public float CenterY { get; }

        /// <summary>
        /// Gets the camera Z distance in meters from the turntable center.
        /// </summary>
        public float DistanceZ { get; }

        /// <summary>
        /// Gets the vertical camera field of view in degrees.
        /// </summary>
        public float FovDegrees { get; }

        /// <summary>
        /// Gets the minimum framed vertical world height in meters.
        /// </summary>
        public float MinVisibleY { get; }

        /// <summary>
        /// Gets the maximum framed vertical world height in meters.
        /// </summary>
        public float MaxVisibleY { get; }

        #endregion Properties

        #region Construction

        #region StageCameraFraming
        /// <summary>
        /// Initializes a new instance of the <see cref="StageCameraFraming"/> struct.
        /// </summary>
        /// <param name="centerY">Vertical camera center height in meters.</param>
        /// <param name="distanceZ">Camera Z distance in meters.</param>
        /// <param name="fovDegrees">Vertical field of view in degrees.</param>
        /// <param name="minVisibleY">Minimum framed vertical height in meters.</param>
        /// <param name="maxVisibleY">Maximum framed vertical height in meters.</param>
        public StageCameraFraming(
            float centerY,
            float distanceZ,
            float fovDegrees,
            float minVisibleY,
            float maxVisibleY)
        {
            this.CenterY = centerY;
            this.DistanceZ = distanceZ;
            this.FovDegrees = fovDegrees;
            this.MinVisibleY = minVisibleY;
            this.MaxVisibleY = maxVisibleY;
        }
        #endregion StageCameraFraming

        #endregion Construction
    }

    /// <summary>
    /// Pure C# state machine managing non-destructive N-model preview browsing vs. committed rig selection,
    /// 360-degree turntable orbit state, and fixed-scale 3D preview camera framing.
    /// </summary>
    public sealed class CharacterSelectionState
    {
        #region Properties

        /// <summary>
        /// Default 3/4 sculptural presentation yaw in radians (<c>+22.0</c> degrees).
        /// </summary>
        public const float DefaultPreviewYawRadians = 22.0f * (MathF.PI / 180.0f);

        /// <summary>
        /// Default idle turntable auto-rotation speed in degrees per second.
        /// </summary>
        public const float DefaultAutoRotateDegreesPerSecond = 12.0f;

        /// <summary>
        /// Default idle turntable auto-rotation speed in radians per second.
        /// </summary>
        public const float DefaultAutoRotateRadiansPerSecond = 12.0f * (MathF.PI / 180.0f);

        /// <summary>
        /// Discrete manual orbit step in radians (<c>22.5</c> degrees) per rotate button click.
        /// </summary>
        public const float ManualRotateStepRadians = 22.5f * (MathF.PI / 180.0f);

        /// <summary>
        /// Canonical animation clip name played continuously on the 3D preview turntable.
        /// </summary>
        public const string PreviewAnimationClipName = FirstPersonKinematics.IdleAnimationName;

        /// <summary>
        /// Default minimum visible world Y height on the fixed preview stage in meters.
        /// </summary>
        public const float StageMinVisibleY = -0.05f;

        /// <summary>
        /// Default maximum visible world Y height on the fixed preview stage in meters.
        /// </summary>
        public const float StageMaxVisibleY = 2.05f;

        /// <summary>
        /// Default preview camera vertical field of view in degrees.
        /// </summary>
        public const float StageCameraFovDegrees = 32.0f;

        /// <summary>
        /// Default preview pedestal clearance offset added to camera Z distance in meters.
        /// </summary>
        public const float StagePedestalRadius = 0.44f;

        /// <summary>
        /// Gets the ordered immutable catalog of selectable character profiles.
        /// </summary>
        public IReadOnlyList<CharacterRigProfile> Catalog { get; }

        /// <summary>
        /// Gets the zero-based catalog index of the currently committed in-game character rig.
        /// </summary>
        public int CommittedIndex { get; private set; }

        /// <summary>
        /// Gets the zero-based catalog index of the currently highlighted 3D preview rig.
        /// </summary>
        public int PreviewIndex { get; private set; }

        /// <summary>
        /// Gets the currently committed in-game <see cref="CharacterRigProfile"/>.
        /// </summary>
        public CharacterRigProfile CommittedProfile
        {
            get
            {
                CharacterRigProfile result = this.Catalog[this.CommittedIndex];
                return result;
            }
        }

        /// <summary>
        /// Gets the currently previewed <see cref="CharacterRigProfile"/>.
        /// </summary>
        public CharacterRigProfile PreviewProfile
        {
            get
            {
                CharacterRigProfile result = this.Catalog[this.PreviewIndex];
                return result;
            }
        }

        /// <summary>
        /// Gets a value indicating whether the highlighted preview differs from the committed rig.
        /// </summary>
        public bool HasUncommittedChange
        {
            get
            {
                bool result = this.PreviewIndex != this.CommittedIndex;
                return result;
            }
        }

        /// <summary>
        /// Gets the current turntable Y-axis yaw angle in radians wrapped to <c>[-PI, PI)</c>.
        /// </summary>
        public float PreviewYawRadians { get; private set; }

        /// <summary>
        /// Gets a value indicating whether manual drag or step buttons have paused idle auto-rotation.
        /// </summary>
        public bool IsManualOrbitPinned { get; private set; }

        #endregion Properties

        #region Construction

        #region CharacterSelectionState
        /// <summary>
        /// Initializes a new instance of the <see cref="CharacterSelectionState"/> class.
        /// </summary>
        /// <param name="catalog">Optional character catalog (defaults to <see cref="CharacterCatalog.DefaultProfiles"/>).</param>
        /// <param name="committedProfileId">Optional initial committed profile identifier.</param>
        public CharacterSelectionState(
            IReadOnlyList<CharacterRigProfile>? catalog = null,
            string? committedProfileId = null)
        {
            if (catalog != null && catalog.Count > 0)
            {
                List<CharacterRigProfile> copy = new List<CharacterRigProfile>(catalog.Count);
                int index = 0;
                while (index < catalog.Count)
                {
                    copy.Add(catalog[index]);
                    index++;
                }

                this.Catalog = copy.AsReadOnly();
            }
            else
            {
                this.Catalog = CharacterCatalog.DefaultProfiles;
            }

            this.OpenWithCommitted(committedProfileId);
        }
        #endregion CharacterSelectionState

        #endregion Construction

        #region Methods

        #region OpenWithCommitted
        /// <summary>
        /// Resets preview state to match <paramref name="committedProfileId"/>, resets turntable yaw
        /// to <see cref="DefaultPreviewYawRadians"/>, and re-enables idle auto-rotation.
        /// </summary>
        /// <param name="committedProfileId">The currently active character profile identifier.</param>
        public void OpenWithCommitted(string? committedProfileId)
        {
            int resolvedIndex = CharacterCatalog.FindProfileIndexById(committedProfileId, this.Catalog);
            if (resolvedIndex < 0)
            {
                resolvedIndex = 0;
            }
            else
            {
                //Do nothing
            }

            this.CommittedIndex = resolvedIndex;
            this.PreviewIndex = resolvedIndex;
            this.PreviewYawRadians = CharacterSelectionState.DefaultPreviewYawRadians;
            this.IsManualOrbitPinned = false;
        }
        #endregion OpenWithCommitted

        #region SelectPreviewIndex
        /// <summary>
        /// Highlights the catalog entry at <paramref name="index"/> for 3D preview without mutating <see cref="CommittedIndex"/>.
        /// </summary>
        /// <param name="index">Zero-based catalog index to preview.</param>
        /// <returns><c>true</c> if <paramref name="index"/> is in range; otherwise, <c>false</c>.</returns>
        public bool SelectPreviewIndex(int index)
        {
            bool result = false;

            if (index >= 0 && index < this.Catalog.Count)
            {
                this.PreviewIndex = index;
                result = true;
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion SelectPreviewIndex

        #region SelectPreviewById
        /// <summary>
        /// Highlights the catalog entry matching <paramref name="profileId"/> for 3D preview.
        /// </summary>
        /// <param name="profileId">Target profile identifier.</param>
        /// <returns><c>true</c> if the profile exists in <see cref="Catalog"/>; otherwise, <c>false</c>.</returns>
        public bool SelectPreviewById(string? profileId)
        {
            bool result = false;
            int foundIndex = CharacterCatalog.FindProfileIndexById(profileId, this.Catalog);

            if (foundIndex >= 0)
            {
                this.PreviewIndex = foundIndex;
                result = true;
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion SelectPreviewById

        #region StepPreview
        /// <summary>
        /// Steps <see cref="PreviewIndex"/> by <paramref name="direction"/> with bidirectional wrap-around.
        /// </summary>
        /// <param name="direction">Signed step offset (typically <c>-1</c> or <c>+1</c>).</param>
        /// <returns>The updated <see cref="PreviewIndex"/>.</returns>
        public int StepPreview(int direction)
        {
            int nextIndex = CharacterCatalog.StepCatalogIndex(this.PreviewIndex, direction, this.Catalog.Count);
            this.PreviewIndex = nextIndex;
            int result = this.PreviewIndex;
            return result;
        }
        #endregion StepPreview

        #region StepAutoTurntable
        /// <summary>
        /// Advances <see cref="PreviewYawRadians"/> smoothly when <see cref="IsManualOrbitPinned"/> is <c>false</c>
        /// and <paramref name="deltaSeconds"/> is finite and positive.
        /// </summary>
        /// <param name="deltaSeconds">Elapsed frame time in seconds.</param>
        /// <param name="autoRotateRadiansPerSecond">Angular velocity in radians per second.</param>
        /// <returns>The updated wrapped <see cref="PreviewYawRadians"/>.</returns>
        public float StepAutoTurntable(
            float deltaSeconds,
            float autoRotateRadiansPerSecond = CharacterSelectionState.DefaultAutoRotateRadiansPerSecond)
        {
            if (!this.IsManualOrbitPinned &&
                float.IsFinite(deltaSeconds) &&
                deltaSeconds > 0.0f &&
                float.IsFinite(autoRotateRadiansPerSecond))
            {
                float deltaAngle = deltaSeconds * autoRotateRadiansPerSecond;
                if (float.IsFinite(deltaAngle))
                {
                    this.PreviewYawRadians = FirstPersonKinematics.WrapAngle(this.PreviewYawRadians + deltaAngle);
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

            float result = this.PreviewYawRadians;
            return result;
        }
        #endregion StepAutoTurntable

        #region AddManualYawDelta
        /// <summary>
        /// Applies a manual orbit rotation delta, pins manual orbit to pause idle auto-rotation,
        /// sanitizes non-finite inputs, and wraps <see cref="PreviewYawRadians"/> to <c>[-PI, PI)</c>.
        /// </summary>
        /// <param name="deltaRadians">Manual yaw delta in radians.</param>
        /// <returns>The updated wrapped <see cref="PreviewYawRadians"/>.</returns>
        public float AddManualYawDelta(float deltaRadians)
        {
            this.IsManualOrbitPinned = true;

            if (float.IsFinite(deltaRadians))
            {
                this.PreviewYawRadians = FirstPersonKinematics.WrapAngle(this.PreviewYawRadians + deltaRadians);
            }
            else
            {
                this.PreviewYawRadians = FirstPersonKinematics.WrapAngle(this.PreviewYawRadians);
            }

            float result = this.PreviewYawRadians;
            return result;
        }
        #endregion AddManualYawDelta

        #region ResetPreviewYaw
        /// <summary>
        /// Restores <see cref="PreviewYawRadians"/> to <see cref="DefaultPreviewYawRadians"/> (<c>+22</c> degrees)
        /// and resumes idle auto-turntable rotation.
        /// </summary>
        /// <returns>The reset <see cref="PreviewYawRadians"/>.</returns>
        public float ResetPreviewYaw()
        {
            this.PreviewYawRadians = CharacterSelectionState.DefaultPreviewYawRadians;
            this.IsManualOrbitPinned = false;
            float result = this.PreviewYawRadians;
            return result;
        }
        #endregion ResetPreviewYaw

        #region CommitPreview
        /// <summary>
        /// Commits the highlighted <see cref="PreviewIndex"/> as the active <see cref="CommittedIndex"/>.
        /// </summary>
        /// <returns>The newly committed <see cref="CharacterRigProfile"/>.</returns>
        public CharacterRigProfile CommitPreview()
        {
            this.CommittedIndex = this.PreviewIndex;
            CharacterRigProfile result = this.CommittedProfile;
            return result;
        }
        #endregion CommitPreview

        #region CancelPreview
        /// <summary>
        /// Cancels uncommitted preview browsing by restoring <see cref="PreviewIndex"/> to <see cref="CommittedIndex"/>.
        /// </summary>
        public void CancelPreview()
        {
            this.PreviewIndex = this.CommittedIndex;
        }
        #endregion CancelPreview

        #region ComputeFixedStageCameraFraming
        /// <summary>
        /// Computes fixed-scale full-body camera placement so true metric height differences across
        /// characters remain visually comparable rather than normalized away by per-model auto-zoom.
        /// </summary>
        /// <param name="minVisibleY">Minimum framed world Y height in meters.</param>
        /// <param name="maxVisibleY">Maximum framed world Y height in meters.</param>
        /// <param name="fovDegrees">Camera vertical FOV in degrees.</param>
        /// <param name="pedestalOffset">Additional Z clearance for the pedestal radius in meters.</param>
        /// <returns>The computed <see cref="StageCameraFraming"/>.</returns>
        public static StageCameraFraming ComputeFixedStageCameraFraming(
            float minVisibleY = CharacterSelectionState.StageMinVisibleY,
            float maxVisibleY = CharacterSelectionState.StageMaxVisibleY,
            float fovDegrees = CharacterSelectionState.StageCameraFovDegrees,
            float pedestalOffset = CharacterSelectionState.StagePedestalRadius)
        {
            float safeMinY = float.IsFinite(minVisibleY) ? minVisibleY : CharacterSelectionState.StageMinVisibleY;
            float safeMaxY = (float.IsFinite(maxVisibleY) && maxVisibleY > safeMinY)
                ? maxVisibleY
                : MathF.Max(safeMinY + 0.10f, CharacterSelectionState.StageMaxVisibleY);
            float safeFov = (float.IsFinite(fovDegrees) && fovDegrees > 1.0f && fovDegrees < 179.0f)
                ? fovDegrees
                : CharacterSelectionState.StageCameraFovDegrees;
            float safePedestalOffset = (float.IsFinite(pedestalOffset) && pedestalOffset >= 0.0f)
                ? pedestalOffset
                : CharacterSelectionState.StagePedestalRadius;

            float centerY = ((safeMinY + safeMaxY) * 0.5f) - 0.02f;
            float halfSpan = (safeMaxY - safeMinY) * 0.5f;
            float halfFovRadians = (safeFov * (MathF.PI / 180.0f)) * 0.5f;
            float distanceZ = (halfSpan / MathF.Tan(halfFovRadians)) + safePedestalOffset;

            StageCameraFraming result = new StageCameraFraming(
                centerY,
                distanceZ,
                safeFov,
                safeMinY,
                safeMaxY);
            return result;
        }
        #endregion ComputeFixedStageCameraFraming

        #endregion Methods
    }
}
