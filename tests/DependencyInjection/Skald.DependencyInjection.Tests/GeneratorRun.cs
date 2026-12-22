using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Skald.DependencyInjection.Generator;

namespace Skald.DependencyInjection.Tests;

/// <summary>
/// Compiles test source together with the output the generator produces for it.
/// </summary>
internal sealed class GeneratorRun
{
    public const string FilePath = "Test.cs";

    private const string Usings = """
                                  global using System;
                                  global using System.Threading.Tasks;
                                  global using Skald.DependencyInjection;
                                  """;

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

    private static readonly ImmutableArray<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator)
        .Where(path => Path.GetFileName(path).StartsWith("System.", StringComparison.Ordinal) || Path.GetFileName(path) == "Microsoft.CSharp.dll")
        .Append(typeof(IApplicationContainer).Assembly.Location)
        .Select(path => MetadataReference.CreateFromFile(path))
    ];

    private GeneratorRun(Compilation output, GeneratorDriverRunResult result)
    {
        Output = output;
        Result = result;
    }

    /// <summary>
    /// The errors and warnings of the generator and of the compiler for source and generated code.
    /// </summary>
    public ImmutableArray<Diagnostic> Diagnostics =>
    [
        .. Result.Diagnostics,
        .. Output.GetDiagnostics(TestContext.Current.CancellationToken).Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
    ];

    public string GeneratedSource => Assert.Single(Result.GeneratedTrees).ToString();

    public Compilation Output
    {
        get;
    }

    public GeneratorDriverRunResult Result
    {
        get;
    }

    public static GeneratorDriver CreateDriver()
    {
        return CSharpGeneratorDriver.Create(
            [new ContainerGenerator().AsSourceGenerator()],
            parseOptions: ParseOptions,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, true));
    }

    public static Compilation CreateCompilation(string source, params MetadataReference[] additionalReferences)
    {
        return CSharpCompilation.Create(
            "Test",
            [Parse(Usings, "Usings.cs"), Parse(source, FilePath)],
            [.. References, .. additionalReferences],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true, warningLevel: 9999, nullableContextOptions: NullableContextOptions.Enable));
    }

    public static SyntaxTree Parse(string source, string path)
    {
        return CSharpSyntaxTree.ParseText(source, ParseOptions, path);
    }

    public static GeneratorRun Execute(string source, params MetadataReference[] additionalReferences)
    {
        var input = CreateCompilation(source, additionalReferences);
        var driver = CreateDriver().RunGeneratorsAndUpdateCompilation(input, out var output, out _, TestContext.Current.CancellationToken);
        return new GeneratorRun(output, driver.GetRunResult());
    }

    /// <summary>
    /// Expects valid source: neither generator nor compiler report anything, including warnings.
    /// </summary>
    public static GeneratorRun ExecuteValid(string source, params MetadataReference[] additionalReferences)
    {
        var run = Execute(source, additionalReferences);
        Assert.Empty(run.Diagnostics);
        return run;
    }

    /// <summary>
    /// Expects exactly one error from the generator and none from the compiler. The error must be located at the
    /// given text of the source.
    /// </summary>
    public static Diagnostic ExecuteInvalid(string source, string expectedId, string expectedLocation, params MetadataReference[] additionalReferences)
    {
        var diagnostic = Assert.Single(Execute(source, additionalReferences).Diagnostics);
        Assert.Equal(expectedId, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        AssertLocation(source, expectedLocation, diagnostic);
        return diagnostic;
    }

    public static void AssertLocation(string source, string expectedLocation, Diagnostic diagnostic, [CallerArgumentExpression(nameof(diagnostic))] string? name = null)
    {
        var position = diagnostic.Location.GetLineSpan();
        var span = diagnostic.Location.SourceSpan;
        Assert.Equal(FilePath, position.Path);
        Assert.True(source.Substring(span.Start, span.Length) == expectedLocation, $"{name} is located at '{source.Substring(span.Start, span.Length)}'.");
        Assert.Equal(source[..span.Start].Count(character => character == '\n'), position.StartLinePosition.Line);
    }
}
