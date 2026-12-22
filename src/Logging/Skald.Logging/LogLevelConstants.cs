using System.ComponentModel;

namespace Skald.Logging;

/// <summary>
/// Supplies a level to <see cref="LogInterpolatedStringHandler{TLevel}"/> through its type. The compiler can
/// pass the logger to an interpolated string handler, but not a constant that identifies the called method.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public interface ILogLevelConstant
{
    static abstract LogLevel Level
    {
        get;
    }
}

/// <summary>
/// Level constants used by the <see cref="Logger"/> method signatures. Not intended for direct use.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class LogLevelConstants
{
    public readonly struct Trace : ILogLevelConstant
    {
        public static LogLevel Level => LogLevel.Trace;
    }

    public readonly struct Debug : ILogLevelConstant
    {
        public static LogLevel Level => LogLevel.Debug;
    }

    public readonly struct Info : ILogLevelConstant
    {
        public static LogLevel Level => LogLevel.Info;
    }

    public readonly struct Warning : ILogLevelConstant
    {
        public static LogLevel Level => LogLevel.Warning;
    }

    public readonly struct Error : ILogLevelConstant
    {
        public static LogLevel Level => LogLevel.Error;
    }

    public readonly struct Fatal : ILogLevelConstant
    {
        public static LogLevel Level => LogLevel.Fatal;
    }
}
