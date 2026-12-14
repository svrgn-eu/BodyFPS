#nullable enable
using System;
using System.IO;
using System.Text.RegularExpressions;
using Core.Services.Implementations;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Runtime.Tests
{
    /// <summary>
    /// Regression tests verifying canonical semantic version alignment, downstream GitHub Pages and
    /// Release workflow contracts, and upstream GitLab-to-GitHub automatic release tagging rules.
    /// </summary>
    [TestClass]
    [TestCategory("Unit")]
    public class ReleasePipelineTests
    {
        #region Properties

        /// <summary>
        /// Resolved absolute path to the repository root containing <c>src/Runtime.sln</c>.
        /// </summary>
        private string _repositoryRoot;

        #endregion Properties

        #region Construction

        #region ReleasePipelineTests
        /// <summary>
        /// Initializes a new instance of the <see cref="ReleasePipelineTests"/> class.
        /// </summary>
        public ReleasePipelineTests()
        {
            this._repositoryRoot = string.Empty;
        }
        #endregion ReleasePipelineTests

        #endregion Construction

        #region Methods

        #region Setup
        /// <summary>
        /// Resolves the active repository root prior to each test execution.
        /// </summary>
        [TestInitialize]
        public void Setup()
        {
            this._repositoryRoot = this.ResolveRepositoryRoot();
            Assert.IsFalse(
                string.IsNullOrWhiteSpace(this._repositoryRoot),
                "Failed to locate repository root containing src/Runtime.sln.");
        }
        #endregion Setup

        #region CanonicalVersion_ProjectGodotCsprojAndService_AreAlignedSemVer
        /// <summary>
        /// Verifies that <c>src/Runtime/project.godot</c>, <c>src/Runtime/Runtime.csproj</c>, and
        /// <see cref="GameVersionService.Version"/> declare the exact same valid semantic version
        /// consumed by automatic <c>v&lt;SemVer&gt;</c> release tagging.
        /// </summary>
        [TestMethod]
        public void CanonicalVersion_ProjectGodotCsprojAndService_AreAlignedSemVer()
        {
            // Arrange
            string projectGodotText = this.ReadRepositoryText("src/Runtime/project.godot");
            string runtimeCsprojText = this.ReadRepositoryText("src/Runtime/Runtime.csproj");
            GameVersionService versionService = new GameVersionService();

            // Act
            string godotVersion = this.ExtractRegexGroup(
                projectGodotText,
                @"config/version\s*=\s*""([^""]+)""");
            string csprojVersion = this.ExtractRegexGroup(
                runtimeCsprojText,
                @"<Version>([^<]+)</Version>");
            bool isValidSemVer = Regex.IsMatch(
                godotVersion,
                @"^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$");

            // Assert
            Assert.IsTrue(isValidSemVer, $"Expected valid SemVer in project.godot, got '{godotVersion}'.");
            Assert.AreEqual(godotVersion, csprojVersion, "Runtime.csproj <Version> must match project.godot.");
            Assert.AreEqual(
                godotVersion,
                versionService.Version,
                "GameVersionService.Version fallback must match project.godot.");
        }
        #endregion CanonicalVersion_ProjectGodotCsprojAndService_AreAlignedSemVer

        #region ReleaseWorkflow_SupportsTagPushAndWorkflowDispatchPublishing
        /// <summary>
        /// Verifies that <c>.github/workflows/release.yml</c> resolves Godot metadata from
        /// <c>src/.fgvm-version</c>, computes <c>tag_name</c> from <c>src/Runtime/project.godot</c>
        /// when dispatched on <c>main</c>, and publishes releases on both <c>v*.*.*</c> tag pushes
        /// and <c>workflow_dispatch</c> runs.
        /// </summary>
        [TestMethod]
        public void ReleaseWorkflow_SupportsTagPushAndWorkflowDispatchPublishing()
        {
            // Arrange
            string fgvmVersion = this.ReadRepositoryText("src/.fgvm-version").Trim();
            string releaseYaml = this.ReadRepositoryText(".github/workflows/release.yml");

            // Act
            bool runsOnWindows = releaseYaml.Contains("runs-on: windows-latest", StringComparison.Ordinal);
            bool hasFgvmMonoSuffix = fgvmVersion.EndsWith("-mono", StringComparison.Ordinal);
            bool hasTagTrigger = releaseYaml.Contains("\"v*.*.*\"", StringComparison.Ordinal);
            bool hasWorkflowDispatchTrigger = releaseYaml.Contains("workflow_dispatch:", StringComparison.Ordinal);
            bool readsFgvmFile = releaseYaml.Contains("src/.fgvm-version", StringComparison.Ordinal);
            bool verifiesWinZip = releaseYaml.Contains("BodyFPS_v*_win-x64.zip", StringComparison.Ordinal);
            bool allowsDispatchPublish = releaseYaml.Contains(
                "startsWith(github.ref, 'refs/tags/v') || github.event_name == 'workflow_dispatch'",
                StringComparison.Ordinal);
            bool setsExplicitTagName = releaseYaml.Contains(
                "tag_name: ${{ steps.meta.outputs.tag_name }}",
                StringComparison.Ordinal);
            string packageReleasePy = this.ReadRepositoryText("helpers/release/package_release.py");
            int debugBuildIndex = packageReleasePy.IndexOf("\"-c\", \"Debug\"", StringComparison.Ordinal);
            int headlessImportIndex = packageReleasePy.IndexOf("\"--editor\", \"--quit\"", StringComparison.Ordinal);

            // Assert
            Assert.IsTrue(runsOnWindows, "release.yml must run natively on windows-latest for Windows x64 builds and smoke tests.");
            Assert.IsTrue(hasFgvmMonoSuffix, $"src/.fgvm-version must end with '-mono', got '{fgvmVersion}'.");
            Assert.IsTrue(hasTagTrigger, "release.yml must trigger on v*.*.* tag pushes.");
            Assert.IsTrue(hasWorkflowDispatchTrigger, "release.yml must support workflow_dispatch.");
            Assert.IsTrue(readsFgvmFile, "release.yml must derive Godot version from src/.fgvm-version.");
            Assert.IsTrue(verifiesWinZip, "release.yml must package and publish BodyFPS_v*_win-x64.zip.");
            Assert.IsGreaterThan(
                0,
                debugBuildIndex,
                "package_release.py must compile Debug editor assemblies before headless Godot import on fresh checkouts.");
            Assert.IsGreaterThan(
                debugBuildIndex,
                headlessImportIndex,
                "package_release.py must build Debug before running --headless --editor --quit so ServiceLocator autoload compiles.");
            Assert.IsTrue(
                allowsDispatchPublish,
                "release.yml Publish GitHub Release step must execute on workflow_dispatch as well as v* tag refs.");
            Assert.IsTrue(
                setsExplicitTagName,
                "release.yml must pass explicit tag_name output to softprops/action-gh-release@v2.");
        }
        #endregion ReleaseWorkflow_SupportsTagPushAndWorkflowDispatchPublishing

        #region PagesWorkflow_SupportsMainPushAndWorkflowDispatchDeployment
        /// <summary>
        /// Verifies that <c>.github/workflows/pages.yml</c> supports both <c>main</c> branch pushes and
        /// <c>workflow_dispatch</c> so programmatic first-time Pages initialization can trigger an
        /// immediate deployment.
        /// </summary>
        [TestMethod]
        public void PagesWorkflow_SupportsMainPushAndWorkflowDispatchDeployment()
        {
            // Arrange
            string pagesYaml = this.ReadRepositoryText(".github/workflows/pages.yml");

            // Act
            bool hasMainBranchTrigger = pagesYaml.Contains("branches: [\"main\"]", StringComparison.Ordinal);
            bool hasWorkflowDispatch = pagesYaml.Contains("workflow_dispatch:", StringComparison.Ordinal);
            bool hasPagesWritePerm = pagesYaml.Contains("pages: write", StringComparison.Ordinal);
            bool hasIdTokenWritePerm = pagesYaml.Contains("id-token: write", StringComparison.Ordinal);
            bool hasDeployPagesStep = pagesYaml.Contains("actions/deploy-pages@v4", StringComparison.Ordinal);

            // Assert
            Assert.IsTrue(hasMainBranchTrigger, "pages.yml must trigger on pushes to main.");
            Assert.IsTrue(
                hasWorkflowDispatch,
                "pages.yml must expose workflow_dispatch for post-initialization API dispatch.");
            Assert.IsTrue(hasPagesWritePerm, "pages.yml must request pages: write permission.");
            Assert.IsTrue(hasIdTokenWritePerm, "pages.yml must request id-token: write permission.");
            Assert.IsTrue(hasDeployPagesStep, "pages.yml must deploy via actions/deploy-pages@v4.");
        }
        #endregion PagesWorkflow_SupportsMainPushAndWorkflowDispatchDeployment

        #region GitLabSync_WhenPresent_EnforcesPostPushPagesInitAndAutoReleaseTagging
        /// <summary>
        /// Verifies that <c>.gitlab-ci.yml</c> (when present in the internal workspace; omitted in the
        /// sanitized public GitHub tree) pushes <c>main</c> before initializing GitHub Pages, dispatches
        /// <c>pages.yml</c> upon first-time Pages activation, surfaces HTTP status warnings, and
        /// automatically creates/pushes missing <c>v&lt;SemVer&gt;</c> tags from <c>src/Runtime/project.godot</c>.
        /// </summary>
        [TestMethod]
        public void GitLabSync_WhenPresent_EnforcesPostPushPagesInitAndAutoReleaseTagging()
        {
            // Arrange
            string gitlabCiPath = Path.Combine(this._repositoryRoot, ".gitlab-ci.yml");

            // Act & Assert
            if (File.Exists(gitlabCiPath))
            {
                string gitlabCiText = File.ReadAllText(gitlabCiPath);
                int pushMainIndex = gitlabCiText.IndexOf(
                    "git push --force github main",
                    StringComparison.Ordinal);
                int invokePagesIndex = gitlabCiText.IndexOf(
                    "\n        Ensure-GitHubWorkflowPages",
                    StringComparison.Ordinal);
                if (invokePagesIndex < 0)
                {
                    invokePagesIndex = gitlabCiText.IndexOf(
                        "\r\n        Ensure-GitHubWorkflowPages",
                        StringComparison.Ordinal);
                }
                else
                {
                    //Do nothing
                }

                bool dispatchesPagesWorkflow = gitlabCiText.Contains(
                    "actions/workflows/pages.yml/dispatches",
                    StringComparison.Ordinal);
                bool logsExplicitWarning = gitlabCiText.Contains(
                    "Write-Warning \"GitHub Pages workflow initialization failed",
                    StringComparison.Ordinal);
                bool checksRemoteReleaseTag = gitlabCiText.Contains(
                    "git ls-remote --tags github \"refs/tags/$autoTag\"",
                    StringComparison.Ordinal);
                bool checksCompiledWinRelease = gitlabCiText.Contains(
                    "releases/tags/$autoTag",
                    StringComparison.Ordinal) &&
                    gitlabCiText.Contains("*_win-x64.zip", StringComparison.Ordinal);
                bool readsProjectGodotVersion = gitlabCiText.Contains(
                    "src/Runtime/project.godot",
                    StringComparison.Ordinal);

                Assert.IsGreaterThan(
                    0,
                    pushMainIndex,
                    ".gitlab-ci.yml must push sanitized main branch to GitHub.");
                Assert.IsGreaterThan(
                    pushMainIndex,
                    invokePagesIndex,
                    "Ensure-GitHubWorkflowPages must execute after git push --force github main.");
                Assert.IsTrue(
                    dispatchesPagesWorkflow,
                    ".gitlab-ci.yml must dispatch pages.yml after first-time Pages initialization.");
                Assert.IsTrue(
                    logsExplicitWarning,
                    ".gitlab-ci.yml must emit Write-Warning with HTTP status instead of silently masking Pages errors.");
                Assert.IsTrue(
                    readsProjectGodotVersion && checksRemoteReleaseTag && checksCompiledWinRelease,
                    ".gitlab-ci.yml must verify published *_win-x64.zip GitHub Release assets and auto-tag missing releases.");
            }
            else
            {
                //Do nothing
            }
        }
        #endregion GitLabSync_WhenPresent_EnforcesPostPushPagesInitAndAutoReleaseTagging

        #region ResolveRepositoryRoot
        /// <summary>
        /// Walks parent directories from <see cref="AppContext.BaseDirectory"/> to locate the repository
        /// root containing <c>src/Runtime.sln</c>.
        /// </summary>
        /// <returns>The absolute repository root directory path, or an empty string if not found.</returns>
        private string ResolveRepositoryRoot()
        {
            string result = string.Empty;
            DirectoryInfo? cursor = new DirectoryInfo(AppContext.BaseDirectory);

            while (cursor != null && string.IsNullOrEmpty(result))
            {
                string solutionCandidate = Path.Combine(cursor.FullName, "src", "Runtime.sln");
                if (File.Exists(solutionCandidate))
                {
                    result = cursor.FullName;
                }
                else
                {
                    //Do nothing
                }

                cursor = cursor.Parent;
            }

            return result;
        }
        #endregion ResolveRepositoryRoot

        #region ReadRepositoryText
        /// <summary>
        /// Reads UTF-8 text from a file path relative to <see cref="_repositoryRoot"/>.
        /// </summary>
        /// <param name="relativePath">POSIX-style path relative to the repository root.</param>
        /// <returns>The full file contents if the file exists; otherwise, an empty string.</returns>
        private string ReadRepositoryText(string relativePath)
        {
            string result = string.Empty;

            if (!string.IsNullOrWhiteSpace(this._repositoryRoot) && !string.IsNullOrWhiteSpace(relativePath))
            {
                string normalizedRelative = relativePath.Replace('/', Path.DirectorySeparatorChar);
                string fullPath = Path.Combine(this._repositoryRoot, normalizedRelative);
                if (File.Exists(fullPath))
                {
                    result = File.ReadAllText(fullPath);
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
        #endregion ReadRepositoryText

        #region ExtractRegexGroup
        /// <summary>
        /// Extracts the first trimmed capture group matching <paramref name="pattern"/> from
        /// <paramref name="content"/>.
        /// </summary>
        /// <param name="content">Input text to inspect.</param>
        /// <param name="pattern">Regular expression containing at least one capture group.</param>
        /// <returns>The trimmed capture group value if matched; otherwise, an empty string.</returns>
        private string ExtractRegexGroup(string content, string pattern)
        {
            string result = string.Empty;

            if (!string.IsNullOrEmpty(content) && !string.IsNullOrEmpty(pattern))
            {
                Match match = Regex.Match(content, pattern);
                if (match.Success && match.Groups.Count > 1)
                {
                    result = match.Groups[1].Value.Trim();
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
        #endregion ExtractRegexGroup

        #endregion Methods
    }
}
