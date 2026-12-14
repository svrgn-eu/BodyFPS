#nullable enable
using System;

namespace Core.Services.Contracts
{
    /// <summary>
    /// Contract for structured application logging backed by log4net.
    /// Supports untyped messages, generic caller-tagged messages, and optional category prefixes.
    /// </summary>
    public interface ILogService
    {
        #region Methods

        /// <summary>Writes a debug-level diagnostic message.</summary>
        /// <param name="message">The diagnostic message text.</param>
        void Debug(string message);

        /// <summary>Writes a debug-level diagnostic message prefixed with <typeparamref name="T"/>.</summary>
        /// <typeparam name="T">The caller type used as the log prefix.</typeparam>
        /// <param name="message">The diagnostic message text.</param>
        void Debug<T>(string message);

        /// <summary>Writes an informational message.</summary>
        /// <param name="message">The informational message text.</param>
        void Info(string message);

        /// <summary>Writes an informational message prefixed with <typeparamref name="T"/>.</summary>
        /// <typeparam name="T">The caller type used as the log prefix.</typeparam>
        /// <param name="message">The informational message text.</param>
        void Info<T>(string message);

        /// <summary>Writes a warning message.</summary>
        /// <param name="message">The warning message text.</param>
        void Warn(string message);

        /// <summary>Writes a warning message prefixed with <typeparamref name="T"/>.</summary>
        /// <typeparam name="T">The caller type used as the log prefix.</typeparam>
        /// <param name="message">The warning message text.</param>
        void Warn<T>(string message);

        /// <summary>Writes an error message.</summary>
        /// <param name="message">The error message text.</param>
        void Error(string message);

        /// <summary>Writes an error message prefixed with <typeparamref name="T"/>.</summary>
        /// <typeparam name="T">The caller type used as the log prefix.</typeparam>
        /// <param name="message">The error message text.</param>
        void Error<T>(string message);

        /// <summary>Writes an error message accompanied by exception details.</summary>
        /// <param name="message">The error message text.</param>
        /// <param name="exception">The exception associated with the error.</param>
        void Error(string message, Exception exception);

        /// <summary>Writes an error message prefixed with <typeparamref name="T"/> and exception details.</summary>
        /// <typeparam name="T">The caller type used as the log prefix.</typeparam>
        /// <param name="message">The error message text.</param>
        /// <param name="exception">The exception associated with the error.</param>
        void Error<T>(string message, Exception exception);

        /// <summary>Writes a fatal error message.</summary>
        /// <param name="message">The fatal error message text.</param>
        void Fatal(string message);

        /// <summary>Writes a fatal error message prefixed with <typeparamref name="T"/>.</summary>
        /// <typeparam name="T">The caller type used as the log prefix.</typeparam>
        /// <param name="message">The fatal error message text.</param>
        void Fatal<T>(string message);

        /// <summary>Writes a fatal error message accompanied by exception details.</summary>
        /// <param name="message">The fatal error message text.</param>
        /// <param name="exception">The exception associated with the fatal failure.</param>
        void Fatal(string message, Exception exception);

        /// <summary>Writes a fatal error message prefixed with <typeparamref name="T"/> and exception details.</summary>
        /// <typeparam name="T">The caller type used as the log prefix.</typeparam>
        /// <param name="message">The fatal error message text.</param>
        /// <param name="exception">The exception associated with the fatal failure.</param>
        void Fatal<T>(string message, Exception exception);

        /// <summary>Writes a debug-level message with an optional category prefix.</summary>
        /// <param name="message">The diagnostic message text.</param>
        /// <param name="category">Optional category tag prepended to the message.</param>
        void LogDebug(string message, string? category = null);

        /// <summary>Writes an informational message with an optional category prefix.</summary>
        /// <param name="message">The informational message text.</param>
        /// <param name="category">Optional category tag prepended to the message.</param>
        void LogInfo(string message, string? category = null);

        /// <summary>Writes a warning message with an optional category prefix.</summary>
        /// <param name="message">The warning message text.</param>
        /// <param name="category">Optional category tag prepended to the message.</param>
        void LogWarning(string message, string? category = null);

        /// <summary>Writes an error message with an optional category prefix.</summary>
        /// <param name="message">The error message text.</param>
        /// <param name="category">Optional category tag prepended to the message.</param>
        void LogError(string message, string? category = null);

        #endregion Methods
    }
}
