#nullable enable

namespace Scripts.Core
{
    /// <summary>
    /// Represents clamped first-person look orientation angles in radians.
    /// </summary>
    public readonly struct LookAngles
    {
        #region Properties

        /// <summary>
        /// Gets the horizontal yaw angle in radians around the world <c>+Y</c> axis.
        /// </summary>
        public float YawRadians { get; }

        /// <summary>
        /// Gets the vertical pitch angle in radians around the local <c>+X</c> axis, clamped to safe look bounds.
        /// </summary>
        public float PitchRadians { get; }

        #endregion Properties

        #region Construction

        #region LookAngles
        /// <summary>
        /// Initializes a new instance of the <see cref="LookAngles"/> struct.
        /// </summary>
        /// <param name="yawRadians">Horizontal yaw angle in radians.</param>
        /// <param name="pitchRadians">Vertical pitch angle in radians.</param>
        public LookAngles(float yawRadians, float pitchRadians)
        {
            this.YawRadians = yawRadians;
            this.PitchRadians = pitchRadians;
        }
        #endregion LookAngles

        #endregion Construction
    }
}
