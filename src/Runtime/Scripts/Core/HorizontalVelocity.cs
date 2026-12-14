#nullable enable

namespace Scripts.Core
{
    /// <summary>
    /// Represents computed world-space horizontal velocity components on the XZ ground plane.
    /// </summary>
    public readonly struct HorizontalVelocity
    {
        #region Properties

        /// <summary>
        /// Gets the world-space X velocity component in meters per second.
        /// </summary>
        public float X { get; }

        /// <summary>
        /// Gets the world-space Z velocity component in meters per second.
        /// </summary>
        public float Z { get; }

        #endregion Properties

        #region Construction

        #region HorizontalVelocity
        /// <summary>
        /// Initializes a new instance of the <see cref="HorizontalVelocity"/> struct.
        /// </summary>
        /// <param name="x">World-space X velocity in meters per second.</param>
        /// <param name="z">World-space Z velocity in meters per second.</param>
        public HorizontalVelocity(float x, float z)
        {
            this.X = x;
            this.Z = z;
        }
        #endregion HorizontalVelocity

        #endregion Construction
    }
}
