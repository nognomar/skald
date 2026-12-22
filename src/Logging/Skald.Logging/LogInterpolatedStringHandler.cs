using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Skald.Logging;

/// <summary>
/// Formats an interpolated log message on the calling thread with the invariant culture. When the level is
/// disabled, the compiler-generated call site skips formatting and does not evaluate the interpolation holes.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
[InterpolatedStringHandler]
public ref struct LogInterpolatedStringHandler<TLevel>
    where TLevel : struct, ILogLevelConstant
{
    private DefaultInterpolatedStringHandler _text;

    public LogInterpolatedStringHandler(int literalLength, int formattedCount, Logger logger, out bool isEnabled)
    {
        isEnabled = logger.IsEnabled(TLevel.Level);
        IsEnabled = isEnabled;
        _text = isEnabled ? new DefaultInterpolatedStringHandler(literalLength, formattedCount, CultureInfo.InvariantCulture) : default;
    }

    internal bool IsEnabled
    {
        get;
    }

    public void AppendLiteral(string value)
    {
        _text.AppendLiteral(value);
    }

    public void AppendFormatted<T>(T value)
    {
        _text.AppendFormatted(value);
    }

    public void AppendFormatted<T>(T value, string? format)
    {
        _text.AppendFormatted(value, format);
    }

    public void AppendFormatted<T>(T value, int alignment)
    {
        _text.AppendFormatted(value, alignment);
    }

    public void AppendFormatted<T>(T value, int alignment, string? format)
    {
        _text.AppendFormatted(value, alignment, format);
    }

    public void AppendFormatted(scoped ReadOnlySpan<char> value)
    {
        _text.AppendFormatted(value);
    }

    public void AppendFormatted(scoped ReadOnlySpan<char> value, int alignment, string? format = null)
    {
        _text.AppendFormatted(value, alignment, format);
    }

    internal string ToStringAndClear()
    {
        return _text.ToStringAndClear();
    }
}
