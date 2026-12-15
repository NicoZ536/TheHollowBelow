using System;

namespace HollowBelow.Core.Logging
{
    /// <summary>Severity of a log message. Ordered from most to least verbose.</summary>
    public enum LogLevel
    {
        Trace = 0,
        Debug = 1,
        Info = 2,
        Warning = 3,
        Error = 4,
        None = 5
    }

    /// <summary>Destination for log messages (Unity console, file, test capture ...).</summary>
    public interface ILogSink
    {
        void Write(LogLevel level, string channel, string message, Exception exception);
    }

    /// <summary>
    /// Engine-independent logging facade. The Unity layer installs a sink that forwards to
    /// <c>UnityEngine.Debug</c>; tests install a capturing sink.
    /// Guard expensive message construction with <see cref="IsEnabled"/> to avoid per-frame allocations.
    /// Main-thread usage is expected; the facade itself holds no mutable state besides the sink and level.
    /// </summary>
    public static class Log
    {
        private static ILogSink _sink = NullLogSink.Instance;

        /// <summary>Messages below this level are discarded.</summary>
        public static LogLevel MinimumLevel { get; set; } = LogLevel.Info;

        public static ILogSink Sink => _sink;

        public static void SetSink(ILogSink sink)
        {
            _sink = sink ?? NullLogSink.Instance;
        }

        public static bool IsEnabled(LogLevel level)
        {
            return level >= MinimumLevel && level != LogLevel.None;
        }

        public static void Trace(string channel, string message) => Write(LogLevel.Trace, channel, message, null);

        public static void Debug(string channel, string message) => Write(LogLevel.Debug, channel, message, null);

        public static void Info(string channel, string message) => Write(LogLevel.Info, channel, message, null);

        public static void Warning(string channel, string message) => Write(LogLevel.Warning, channel, message, null);

        public static void Error(string channel, string message) => Write(LogLevel.Error, channel, message, null);

        public static void Exception(string channel, Exception exception, string context = null)
        {
            if (exception == null)
            {
                return;
            }

            Write(LogLevel.Error, channel, context ?? exception.Message, exception);
        }

        private static void Write(LogLevel level, string channel, string message, Exception exception)
        {
            if (!IsEnabled(level))
            {
                return;
            }

            try
            {
                _sink.Write(level, channel ?? "General", message ?? string.Empty, exception);
            }
            catch
            {
                // A failing sink must never take down the game loop.
            }
        }
    }

    /// <summary>Sink that discards everything. Default until a real sink is installed.</summary>
    public sealed class NullLogSink : ILogSink
    {
        public static readonly NullLogSink Instance = new NullLogSink();

        private NullLogSink()
        {
        }

        public void Write(LogLevel level, string channel, string message, Exception exception)
        {
        }
    }

    /// <summary>Well-known log channel names. Sessions may add their own channel strings.</summary>
    public static class LogChannels
    {
        public const string Core = "Core";
        public const string Events = "Events";
        public const string Services = "Services";
        public const string Save = "Save";
        public const string Settings = "Settings";
        public const string Flow = "Flow";
        public const string Tick = "Tick";
    }
}
