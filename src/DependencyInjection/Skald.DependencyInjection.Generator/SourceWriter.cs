using System.Text;

namespace Skald.DependencyInjection.Generator;

/// <summary>
/// Builds indented source text with LF line endings.
/// </summary>
internal sealed class SourceWriter
{
    private readonly StringBuilder _builder = new();
    private int _indentation;

    public void CloseBlock()
    {
        _indentation--;
        WriteLine("}");
    }

    public void OpenBlock()
    {
        WriteLine("{");
        _indentation++;
    }

    public void WriteLine(string text = "")
    {
        if (text.Length > 0)
        {
            _builder.Append(' ', _indentation * 4).Append(text);
        }

        _builder.Append('\n');
    }

    public override string ToString()
    {
        return _builder.ToString();
    }
}
