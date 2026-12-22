namespace Skald.DependencyInjection.Generator;

/// <summary>
/// The output for one container class. Compared by value, so that unchanged containers are not emitted again.
/// </summary>
internal sealed class GeneratedContainer(string hintName, string? source, IReadOnlyList<DiagnosticInfo> diagnostics) : IEquatable<GeneratedContainer>
{
    public IReadOnlyList<DiagnosticInfo> Diagnostics
    {
        get;
    } = diagnostics;

    public string HintName
    {
        get;
    } = hintName;

    /// <summary>
    /// Null if the declaration does not permit an implementation.
    /// </summary>
    public string? Source
    {
        get;
    } = source;

    public bool Equals(GeneratedContainer? other)
    {
        return other is not null
               && HintName == other.HintName
               && Source == other.Source
               && Diagnostics.SequenceEqual(other.Diagnostics);
    }

    public override bool Equals(object? obj)
    {
        return Equals(obj as GeneratedContainer);
    }

    public override int GetHashCode()
    {
        return HintName.GetHashCode();
    }
}
