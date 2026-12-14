#nullable enable

namespace Core.Services.Contracts
{
    /// <summary>
    /// Contract for retrieving the application semantic version and build metadata.
    /// </summary>
    public interface IGameVersionService
    {
        #region Properties

        /// <summary>
        /// Gets the base semantic version string (for example, <c>0.1.0</c>).
        /// </summary>
        string Version { get; }

        /// <summary>
        /// Gets the build number metadata string (for example, <c>1000</c>).
        /// </summary>
        string BuildNumber { get; }

        /// <summary>
        /// Gets the formatted full SemVer 2.0 display string (for example, <c>v0.1.0+1000</c>).
        /// </summary>
        string FullVersion { get; }

        #endregion Properties
    }
}
