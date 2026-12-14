#nullable enable
using System;
#if GODOT
using Godot;
#endif
using log4net.Appender;
using log4net.Core;

namespace Core.Services.Implementations
{
    /// <summary>
    /// Appender that redirects log4net events to Godot's internal output console,
    /// falls back to <see cref="Console"/> during headless unit tests,
    /// and maintains a thread-safe <c>O(1)</c> circular ring buffer for runtime diagnostics.
    /// </summary>
    public class GodotAppender : AppenderSkeleton
    {
        #region Properties

        /// <summary>
        /// Maximum number of recent log entries retained in the in-memory ring buffer.
        /// </summary>
        private const int MaxBufferedLogs = 64;

        /// <summary>
        /// Synchronization lock object protecting access to <see cref="_ringBuffer"/>.
        /// </summary>
        private static readonly object _syncRoot = new object();

        /// <summary>
        /// Fixed-capacity circular ring buffer storing recent formatted log messages.
        /// </summary>
        private static readonly string[] _ringBuffer = new string[GodotAppender.MaxBufferedLogs];

        /// <summary>
        /// Next circular slot index to overwrite on append.
        /// </summary>
        private static int _writeIndex = 0;

        /// <summary>
        /// Number of populated entries currently stored in <see cref="_ringBuffer"/>.
        /// </summary>
        private static int _count = 0;

        #endregion Properties

        #region Methods

        #region GetRecentLogs
        /// <summary>
        /// Returns up to <paramref name="maxCount"/> most recent formatted log lines from the ring buffer.
        /// </summary>
        /// <param name="maxCount">Maximum number of log lines to retrieve.</param>
        /// <returns>An array of recent log messages ordered oldest to newest.</returns>
        public static string[] GetRecentLogs(int maxCount = 10)
        {
            string[] result = Array.Empty<string>();

            if (maxCount > 0)
            {
                lock (GodotAppender._syncRoot)
                {
                    int copyCount = Math.Min(maxCount, GodotAppender._count);
                    if (copyCount > 0)
                    {
                        result = new string[copyCount];
                        int oldestIndex = (GodotAppender._writeIndex - GodotAppender._count + GodotAppender.MaxBufferedLogs) % GodotAppender.MaxBufferedLogs;
                        int startOffset = GodotAppender._count - copyCount;
                        int readStart = (oldestIndex + startOffset) % GodotAppender.MaxBufferedLogs;

                        int index = 0;
                        while (index < copyCount)
                        {
                            int bufferIndex = (readStart + index) % GodotAppender.MaxBufferedLogs;
                            result[index] = GodotAppender._ringBuffer[bufferIndex];
                            index++;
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

            return result;
        }
        #endregion GetRecentLogs

        #region Append
        /// <summary>
        /// Writes a single log event to the Godot Output panel using the configured layout,
        /// or to standard console streams when executing outside the Godot runtime.
        /// Routes WARN and above to standard error.
        /// </summary>
        /// <param name="loggingEvent">The log4net logging event to render.</param>
        protected override void Append(LoggingEvent loggingEvent)
        {
            string message = this.RenderLoggingEvent(loggingEvent).TrimEnd();

            lock (GodotAppender._syncRoot)
            {
                GodotAppender._ringBuffer[GodotAppender._writeIndex] = message;
                GodotAppender._writeIndex = (GodotAppender._writeIndex + 1) % GodotAppender.MaxBufferedLogs;

                if (GodotAppender._count < GodotAppender.MaxBufferedLogs)
                {
                    GodotAppender._count++;
                }
                else
                {
                    //Do nothing
                }
            }

            bool isWarningOrHigher = loggingEvent.Level != null && loggingEvent.Level >= Level.Warn;

#if GODOT
            if (GodotEngineHelper.IsEngineInitialized())
            {
                if (isWarningOrHigher)
                {
                    GD.PrintErr(message);
                }
                else
                {
                    GD.Print(message);
                }
            }
            else
            {
                if (isWarningOrHigher)
                {
                    Console.Error.WriteLine(message);
                }
                else
                {
                    Console.WriteLine(message);
                }
            }
#else
            if (isWarningOrHigher)
            {
                Console.Error.WriteLine(message);
            }
            else
            {
                Console.WriteLine(message);
            }
#endif
        }
        #endregion Append

        #endregion Methods
    }
}
