using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Skald.DependencyInjection.Generator;

/// <summary>
/// A diagnostic without references to syntax trees, compared by value.
/// </summary>
internal sealed class DiagnosticInfo : IEquatable<DiagnosticInfo>
{
    private readonly object[] _arguments;
    private readonly DiagnosticDescriptor _descriptor;
    private readonly string _filePath;
    private readonly LinePositionSpan _lineSpan;
    private readonly TextSpan _textSpan;

    public DiagnosticInfo(DiagnosticDescriptor descriptor, Location location, params object[] arguments)
    {
        _descriptor = descriptor;
        _arguments = arguments;
        _filePath = location.SourceTree?.FilePath ?? string.Empty;
        _textSpan = location.SourceSpan;
        _lineSpan = location.GetLineSpan().Span;
    }

    public bool Equals(DiagnosticInfo? other)
    {
        return other is not null
               && _descriptor.Id == other._descriptor.Id
               && _filePath == other._filePath
               && _textSpan == other._textSpan
               && _lineSpan == other._lineSpan
               && _arguments.SequenceEqual(other._arguments);
    }

    public Diagnostic ToDiagnostic()
    {
        return Diagnostic.Create(_descriptor, Location.Create(_filePath, _textSpan, _lineSpan), _arguments);
    }

    public override bool Equals(object? obj)
    {
        return Equals(obj as DiagnosticInfo);
    }

    public override int GetHashCode()
    {
        return _textSpan.GetHashCode();
    }
}
