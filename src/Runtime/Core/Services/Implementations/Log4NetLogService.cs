#nullable enable
using System;
using System.IO;
using System.Reflection;
using System.Text;
using Core.Services.Contracts;
#if GODOT
using Godot;
#endif
using log4net;
using log4net.Appender;
using log4net.Config;
using log4net.Repository;
using log4net.Repository.Hierarchy;

namespace Core.Services.Implementations
{
    /// <summary>
    /// Project-agnostic structured logging service backed by Apache log4net and <see cref="GodotAppender"/>.
    /// Reads <c>res://log4net.config</c> when Godot is initialized, falls back to loose file or
    /// embedded XML configuration for shared libraries and unit tests, and redirects file output.
    /// </summary>
    public class Log4NetLogService : ILogService
    {
        #region Properties

        /// <summary>
        /// Resource path to the Godot-bundled log4net configuration file.
        /// </summary>
        private const string ConfigResourcePath = "res://log4net.config";

        /// <summary>
        /// Synchronization lock protecting one-time repository configuration across concurrent callers.
        /// </summary>
        private static readonly object _repoSyncRoot = new object();

        /// <summary>
        /// Tracks whether the executing assembly's log4net repository has already been configured.
        /// </summary>
        private static bool _isRepositoryConfigured;

        /// <summary>
        /// Embedded fallback XML configuration used when external <c>log4net.config</c> files are unavailable.
        /// </summary>
        private static readonly string DefaultLog4NetXml =
            "<?xml version=\"1.0\" encoding=\"utf-8\" ?>" +
            "<log4net>" +
            "  <appender name=\"GodotAppender\" type=\"" + typeof(GodotAppender).FullName + ", " + typeof(GodotAppender).Assembly.GetName().Name + "\">" +
            "    <layout type=\"log4net.Layout.PatternLayout\">" +
            "      <conversionPattern value=\"%date{HH:mm:ss} [%level] %logger - %message%newline\" />" +
            "    </layout>" +
            "  </appender>" +
            "  <appender name=\"RollingFileAppender\" type=\"log4net.Appender.RollingFileAppender\">" +
            "    <file type=\"log4net.Util.PatternString\" value=\"%property{LogFilePath}\" />" +
            "    <appendToFile value=\"true\" />" +
            "    <rollingStyle value=\"Size\" />" +
            "    <maxSizeRollBackups value=\"5\" />" +
            "    <maximumFileSize value=\"5MB\" />" +
            "    <staticLogFileName value=\"true\" />" +
            "    <layout type=\"log4net.Layout.PatternLayout\">" +
            "      <conversionPattern value=\"%date{yyyy-MM-dd HH:mm:ss.fff} [%thread] %-5level %logger - %message%newline\" />" +
            "    </layout>" +
            "  </appender>" +
            "  <root>" +
            "    <level value=\"DEBUG\" />" +
            "    <appender-ref ref=\"GodotAppender\" />" +
            "    <appender-ref ref=\"RollingFileAppender\" />" +
            "  </root>" +
            "</log4net>";

        /// <summary>
        /// Underlying log4net logger instance for this application.
        /// </summary>
        private readonly ILog _logger;

        /// <summary>
        /// Resolved application name used for logger naming and log filenames.
        /// </summary>
        private readonly string _applicationName;

        /// <summary>
        /// Computed filename for the rolling log file.
        /// </summary>
        private readonly string _logFileName;

        #endregion Properties

        #region Construction

        #region Log4NetLogService
        /// <summary>
        /// Initializes a new instance of the <see cref="Log4NetLogService"/> class, dynamically resolving the project name
        /// and configuring log4net output to both Godot's console and rolling log files.
        /// </summary>
        /// <param name="applicationName">Optional application name override used for logger and log filename.</param>
        public Log4NetLogService(string? applicationName = null)
        {
            log4net.Util.LogLog.InternalDebugging = false;

            this._applicationName = this.ResolveApplicationName(applicationName);
            this._logFileName = $"{this._applicationName.ToLowerInvariant().Replace(' ', '_')}.log";

            Assembly executingAssembly = Assembly.GetExecutingAssembly();
            ILoggerRepository repository = LogManager.GetRepository(executingAssembly);

            string userLogDir = this.ResolveUserLogDirectory();
            string logFilePath = Path.Combine(userLogDir, this._logFileName);

            lock (Log4NetLogService._repoSyncRoot)
            {
                GlobalContext.Properties["LogFilePath"] = logFilePath;

                if (!Log4NetLogService._isRepositoryConfigured || !repository.Configured)
                {
                    this.ConfigureRepository(repository);
                    this.RedirectFileAppender(repository, logFilePath);
                    Log4NetLogService._isRepositoryConfigured = true;
                }
                else
                {
                    //Do nothing
                }
            }

            this._logger = LogManager.GetLogger(executingAssembly, this._applicationName);
            this._logger.Info($"[Log4NetLogService] Log4NetLogService initialized for '{this._applicationName}'.");
        }
        #endregion Log4NetLogService

        #endregion Construction

        #region Methods

        #region ResolveApplicationName
        /// <summary>
        /// Resolves the application name from explicit parameter, Godot project settings, or assembly metadata.
        /// </summary>
        /// <param name="explicitName">Optional explicit application name override.</param>
        /// <returns>The resolved non-empty application name.</returns>
        private string ResolveApplicationName(string? explicitName)
        {
            string result = "GodotApp";

            if (!string.IsNullOrWhiteSpace(explicitName))
            {
                result = explicitName.Trim();
            }
            else if (GodotEngineHelper.IsEngineInitialized())
            {
#if GODOT
                try
                {
                    Variant settingValue = ProjectSettings.GetSetting("application/config/name", "GodotApp");
                    string configuredName = settingValue.AsString();
                    if (!string.IsNullOrWhiteSpace(configuredName))
                    {
                        result = configuredName.Trim();
                    }
                    else
                    {
                        //Do nothing
                    }
                }
                catch
                {
                    //Do nothing
                }
#else
                //Do nothing
#endif
            }
            else
            {
                string? assemblyName = Assembly.GetExecutingAssembly().GetName().Name;
                if (!string.IsNullOrWhiteSpace(assemblyName))
                {
                    result = assemblyName;
                }
                else
                {
                    //Do nothing
                }
            }

            return result;
        }
        #endregion ResolveApplicationName

        #region ResolveUserLogDirectory
        /// <summary>
        /// Resolves and ensures the target directory for rolling log files.
        /// </summary>
        /// <returns>The absolute directory path where log files are stored.</returns>
        private string ResolveUserLogDirectory()
        {
            string result = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");

            if (GodotEngineHelper.IsEngineInitialized())
            {
#if GODOT
                try
                {
                    string globalized = ProjectSettings.GlobalizePath("user://logs");
                    if (!string.IsNullOrWhiteSpace(globalized))
                    {
                        result = globalized;
                    }
                    else
                    {
                        //Do nothing
                    }
                }
                catch
                {
                    //Do nothing
                }
#else
                //Do nothing
#endif
            }
            else
            {
                //Do nothing
            }

            try
            {
                if (!Directory.Exists(result))
                {
                    Directory.CreateDirectory(result);
                }
                else
                {
                    //Do nothing
                }
            }
            catch
            {
                //Do nothing
            }

            return result;
        }
        #endregion ResolveUserLogDirectory

        #region ConfigureRepository
        /// <summary>
        /// Configures the specified log4net repository using Godot resources, base directory config, or embedded XML.
        /// </summary>
        /// <param name="repository">The log4net repository to configure.</param>
        private void ConfigureRepository(ILoggerRepository repository)
        {
            bool isConfigured = false;

            try
            {
                if (GodotEngineHelper.IsEngineInitialized())
                {
#if GODOT
                    if (Godot.FileAccess.FileExists(Log4NetLogService.ConfigResourcePath))
                    {
                        using (Godot.FileAccess? file = Godot.FileAccess.Open(Log4NetLogService.ConfigResourcePath, Godot.FileAccess.ModeFlags.Read))
                        {
                            if (file != null)
                            {
                                string xmlText = file.GetAsText();
                                if (!string.IsNullOrWhiteSpace(xmlText))
                                {
                                    byte[] bytes = Encoding.UTF8.GetBytes(xmlText);
                                    using (MemoryStream stream = new MemoryStream(bytes))
                                    {
                                        XmlConfigurator.Configure(repository, stream);
                                        isConfigured = true;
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
                        }
                    }
                    else
                    {
                        string globalizedConfig = ProjectSettings.GlobalizePath(Log4NetLogService.ConfigResourcePath);
                        if (File.Exists(globalizedConfig))
                        {
                            XmlConfigurator.Configure(repository, new FileInfo(globalizedConfig));
                            isConfigured = true;
                        }
                        else
                        {
                            //Do nothing
                        }
                    }
#else
                    //Do nothing
#endif
                }
                else
                {
                    //Do nothing
                }

                if (!isConfigured)
                {
                    string localConfigPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "log4net.config");
                    if (File.Exists(localConfigPath))
                    {
                        XmlConfigurator.Configure(repository, new FileInfo(localConfigPath));
                        isConfigured = true;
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

                if (!isConfigured)
                {
                    byte[] fallbackBytes = Encoding.UTF8.GetBytes(Log4NetLogService.DefaultLog4NetXml);
                    using (MemoryStream fallbackStream = new MemoryStream(fallbackBytes))
                    {
                        XmlConfigurator.Configure(repository, fallbackStream);
                        isConfigured = true;
                    }
                }
                else
                {
                    //Do nothing
                }
            }
            catch
            {
                BasicConfigurator.Configure(repository);
            }
        }
        #endregion ConfigureRepository

        #region RedirectFileAppender
        /// <summary>
        /// Updates any configured <see cref="RollingFileAppender"/> to write to <paramref name="targetLogFilePath"/>.
        /// </summary>
        /// <param name="repository">The configured log4net repository.</param>
        /// <param name="targetLogFilePath">The resolved destination log file path.</param>
        private void RedirectFileAppender(ILoggerRepository repository, string targetLogFilePath)
        {
            if (repository is Hierarchy hierarchy)
            {
                foreach (IAppender appender in hierarchy.Root.Appenders)
                {
                    if (appender is RollingFileAppender rollingFileAppender)
                    {
                        try
                        {
                            rollingFileAppender.File = targetLogFilePath;
                            rollingFileAppender.ActivateOptions();
                        }
                        catch
                        {
                            //Do nothing
                        }
                    }
                    else
                    {
                        //Do nothing
                    }
                }
            }
            else
            {
                //Do nothing
            }
        }
        #endregion RedirectFileAppender

        #region FormatCategory
        /// <summary>
        /// Prepends an optional category tag to a log message.
        /// </summary>
        /// <param name="message">The log message body.</param>
        /// <param name="category">Optional category prefix.</param>
        /// <returns>The formatted message string.</returns>
        private static string FormatCategory(string message, string? category)
        {
            string result = message;

            if (!string.IsNullOrWhiteSpace(category))
            {
                result = $"[{category}] {message}";
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion FormatCategory

        #region Debug
        /// <inheritdoc />
        public void Debug(string message)
        {
            this._logger.Debug(message);
        }

        /// <inheritdoc />
        public void Debug<T>(string message)
        {
            this._logger.Debug($"[{typeof(T).Name}] {message}");
        }
        #endregion Debug

        #region Info
        /// <inheritdoc />
        public void Info(string message)
        {
            this._logger.Info(message);
        }

        /// <inheritdoc />
        public void Info<T>(string message)
        {
            this._logger.Info($"[{typeof(T).Name}] {message}");
        }
        #endregion Info

        #region Warn
        /// <inheritdoc />
        public void Warn(string message)
        {
            this._logger.Warn(message);
        }

        /// <inheritdoc />
        public void Warn<T>(string message)
        {
            this._logger.Warn($"[{typeof(T).Name}] {message}");
        }
        #endregion Warn

        #region Error
        /// <inheritdoc />
        public void Error(string message)
        {
            this._logger.Error(message);
        }

        /// <inheritdoc />
        public void Error<T>(string message)
        {
            this._logger.Error($"[{typeof(T).Name}] {message}");
        }

        /// <inheritdoc />
        public void Error(string message, Exception exception)
        {
            this._logger.Error(message, exception);
        }

        /// <inheritdoc />
        public void Error<T>(string message, Exception exception)
        {
            this._logger.Error($"[{typeof(T).Name}] {message}", exception);
        }
        #endregion Error

        #region Fatal
        /// <inheritdoc />
        public void Fatal(string message)
        {
            this._logger.Fatal(message);
        }

        /// <inheritdoc />
        public void Fatal<T>(string message)
        {
            this._logger.Fatal($"[{typeof(T).Name}] {message}");
        }

        /// <inheritdoc />
        public void Fatal(string message, Exception exception)
        {
            this._logger.Fatal(message, exception);
        }

        /// <inheritdoc />
        public void Fatal<T>(string message, Exception exception)
        {
            this._logger.Fatal($"[{typeof(T).Name}] {message}", exception);
        }
        #endregion Fatal

        #region LogDebug
        /// <inheritdoc />
        public void LogDebug(string message, string? category = null)
        {
            this.Debug(Log4NetLogService.FormatCategory(message, category));
        }
        #endregion LogDebug

        #region LogInfo
        /// <inheritdoc />
        public void LogInfo(string message, string? category = null)
        {
            this.Info(Log4NetLogService.FormatCategory(message, category));
        }
        #endregion LogInfo

        #region LogWarning
        /// <inheritdoc />
        public void LogWarning(string message, string? category = null)
        {
            this.Warn(Log4NetLogService.FormatCategory(message, category));
        }
        #endregion LogWarning

        #region LogError
        /// <inheritdoc />
        public void LogError(string message, string? category = null)
        {
            this.Error(Log4NetLogService.FormatCategory(message, category));
        }
        #endregion LogError

        #endregion Methods
    }
}
