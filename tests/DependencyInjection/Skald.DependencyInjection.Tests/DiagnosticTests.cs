using Microsoft.CodeAnalysis;

namespace Skald.DependencyInjection.Tests;

public sealed class DiagnosticTests
{
    [Theory]
    [InlineData("sealed class C : IApplicationContainer;", "must be partial")]
    [InlineData("partial record C : IApplicationContainer;", "not a record")]
    [InlineData("partial struct C : IApplicationContainer;", "must be a class")]
    [InlineData("partial class C<T> : IApplicationContainer;", "generic")]
    [InlineData("abstract partial class C : IApplicationContainer;", "abstract")]
    [InlineData("file partial class C : IApplicationContainer;", "file-local")]
    [InlineData("class Base; partial class C : Base, IApplicationContainer { public partial C(); }", "base class")]
    [InlineData("partial class C : IApplicationContainer, IApplicationContainerModule { public partial C(); }", "not both")]
    [InlineData("partial class C : IApplicationContainer { public partial C(); public void Dispose() { } }", "Dispose")]
    [InlineData("partial class C : IApplicationContainer { public partial C(); void IDisposable.Dispose() { } }", "Dispose")]
    [InlineData("partial class C : IApplicationContainer { public partial C(); private int __ownedServices() => 0; }", "__ownedServices")]
    public void UnsupportedContainerDeclarationsAreReported(string source, string expectedReason)
    {
        // Without an implementation, the compiler may add its own errors.
        var diagnostic = Assert.Single(GeneratorRun.Execute(source).Result.Diagnostics);

        Assert.Equal("SKDI001", diagnostic.Id);
        Assert.Contains(expectedReason, diagnostic.GetMessage());
        GeneratorRun.AssertLocation(source, "C", diagnostic);
    }

    [Fact]
    public void NestedContainersAreReported()
    {
        const string source = "partial class Outer { partial class C : IApplicationContainer { public partial C(); } }";

        var diagnostic = Assert.Single(GeneratorRun.Execute(source).Result.Diagnostics);

        Assert.Equal("SKDI001", diagnostic.Id);
        Assert.Contains("nested", diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("partial class C : IApplicationContainer;", "C")]
    [InlineData("partial class C(int value) : IApplicationContainer { public int Value => value; }", "C")]
    [InlineData("partial class C : IApplicationContainer { public C() { } }", "C")]
    [InlineData("partial class C : IApplicationContainer { public partial C(); public partial C() { } }", "C")]
    [InlineData("partial class C : IApplicationContainer { public partial C(); public partial C(int value); }", "C")]
    [InlineData("partial class C : IApplicationContainer { public unsafe partial C(); }", "C")]
    [InlineData("partial class C : IApplicationContainer { public partial C(ref int value); }", "value")]
    [InlineData("partial class C : IApplicationContainer { public partial C(params int[] value); }", "value")]
    [InlineData("partial class C : IApplicationContainer { public partial C(Span<int> value); }", "value")]
    [InlineData("unsafe partial class C : IApplicationContainer { public partial C(int*[] value); }", "value")]
    public void InvalidContainerConstructorsAreReported(string source, string expectedLocation)
    {
        var diagnostic = Assert.Single(GeneratorRun.Execute(source).Result.Diagnostics);

        Assert.Equal("SKDI002", diagnostic.Id);
        GeneratorRun.AssertLocation(source, expectedLocation, diagnostic);
    }

    [Theory]
    [InlineData("Singleton<Service>")]
    [InlineData("Import<Module>")]
    public void RegistrationsOutsideContainersAreReported(string attribute)
    {
        GeneratorRun.ExecuteInvalid(
            $$"""
              public class Service;
              public partial class Module : IApplicationContainerModule { public partial Module(); }
              [{{attribute}}]
              public partial class NotAContainer;
              """,
            "SKDI003", attribute);
    }

    [Fact]
    public void ImportsAreReportedAsUnsupported()
    {
        GeneratorRun.ExecuteInvalid(
            """
            public sealed partial class Module : IApplicationContainerModule { public partial Module(); }
            [Import<Module>]
            public sealed partial class Container : IApplicationContainer { public partial Container(); }
            """,
            "SKDI004", "Import<Module>");
    }

    [Theory]
    [InlineData("Parent parent")]
    [InlineData("IApplicationContainer parent")]
    public void ParentContainersAreReportedAsUnsupported(string parameter)
    {
        GeneratorRun.ExecuteInvalid(
            $$"""
              public sealed partial class Parent : IApplicationContainer { public partial Parent(); }
              public class Service(Parent parent) { public Parent Parent => parent; }
              public sealed partial class Container : IApplicationContainer { public partial Container({{parameter}}); }
              """,
            "SKDI004", "parent");
    }

    [Theory]
    [InlineData("Singleton<Service>", "SKDI005")]
    [InlineData("Singleton<Service, Derived>", "SKDI005")]
    [InlineData("Factory<Service, ServiceFactory>", "SKDI005")]
    [InlineData("Alias<Service, Derived>", "SKDI005")]
    public void DuplicateServicesAreReported(string attribute, string expectedId)
    {
        GeneratorRun.ExecuteInvalid(
            $$"""
              public class Service;
              public class Derived : Service;
              public class ServiceFactory : IServiceFactory<Service> { public Service Create() => new(); }
              [Singleton<Derived>]
              [Singleton<Service>()]
              [{{attribute}}]
              public sealed partial class Container : IApplicationContainer { public partial Container(); }
              """,
            expectedId, attribute);
    }

    [Fact]
    public void DuplicateInputsAreReported()
    {
        GeneratorRun.ExecuteInvalid(
            "public sealed partial class Container : IApplicationContainer { public partial Container(string first, string second); }",
            "SKDI005", "second");
    }

    [Fact]
    public void RegistrationOfAnInputTypeIsReported()
    {
        GeneratorRun.ExecuteInvalid(
            """
            public class Service;
            [Singleton<Service>]
            public sealed partial class Container : IApplicationContainer { public partial Container(Service service); }
            """,
            "SKDI005", "Singleton<Service>");
    }

    [Theory]
    [InlineData("Singleton<Consumer>")]
    [InlineData("Factory<Product, ProductFactory>")]
    public void MissingDependenciesAreReported(string attribute)
    {
        var diagnostic = GeneratorRun.ExecuteInvalid(
            $$"""
              public interface IService;
              public class Service : IService;
              public class Product;
              public class Consumer(Service dependency) { public Service Dependency => dependency; }
              public class ProductFactory(Service dependency) : IServiceFactory<Product> { public Service Dependency => dependency; public Product Create() => new(); }
              [Singleton<IService, Service>]
              [{{attribute}}]
              public sealed partial class Container : IApplicationContainer { public partial Container(); }
              """,
            "SKDI006", attribute);

        // Neither the implementation type of another registration nor an unregistered class satisfies a dependency.
        Assert.Contains("requires 'Service' for constructor parameter 'dependency'", diagnostic.GetMessage());
    }

    [Fact]
    public void OptionalParametersAreNotSkipped()
    {
        GeneratorRun.ExecuteInvalid(
            """
            public class Service(int value = 5) { public int Value => value; }
            [Singleton<Service>]
            public sealed partial class Container : IApplicationContainer { public partial Container(); }
            """,
            "SKDI006", "Singleton<Service>");
    }

    [Theory]
    [InlineData("", "is not registered")]
    [InlineData("Service service", "is a constructor input")]
    public void MissingAliasTargetsAreReported(string parameters, string expectedReason)
    {
        var diagnostic = GeneratorRun.ExecuteInvalid(
            $$"""
              public interface IContract;
              public class Service : IContract;
              [Alias<IContract, Service>]
              public sealed partial class Container : IApplicationContainer { public partial Container({{parameters}}); }
              """,
            "SKDI007", "Alias<IContract, Service>");

        Assert.Contains(expectedReason, diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("Singleton<Self>", "Self -> Self")]
    [InlineData("Singleton<First>, Singleton<Second>", "First -> Second -> First")]
    [InlineData("Alias<IContract, IContract>", "IContract -> IContract")]
    [InlineData("Alias<IContract, Implementation>, Singleton<Implementation>", "IContract -> Implementation -> IContract")]
    [InlineData("Factory<Product, ProductFactory>, Singleton<ProductUser>", "Product -> ProductUser -> Product")]
    [InlineData("Singleton<IContract, Implementation>", "IContract -> IContract")]
    public void DependencyCyclesAreReported(string attributes, string expectedCycle)
    {
        var diagnostic = GeneratorRun.ExecuteInvalid(
            $$"""
              public class Self(Self self) { public Self Value => self; }
              public class First(Second second) { public Second Value => second; }
              public class Second(First first) { public First Value => first; }
              public interface IContract;
              public class Implementation(IContract contract) : IContract { public IContract Value => contract; }
              public class Product;
              public class ProductUser(Product product) { public Product Value => product; }
              public class ProductFactory(ProductUser user) : IServiceFactory<Product> { public ProductUser Value => user; public Product Create() => new(); }
              [{{attributes}}]
              public sealed partial class Container : IApplicationContainer { public partial Container(); }
              """,
            "SKDI008", attributes.Split(">, ") is [var first, _] ? first + ">" : attributes);

        Assert.EndsWith(": " + expectedCycle, diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("private Service() { }", "SKDI009")]
    [InlineData("protected Service() { }", "SKDI009")]
    [InlineData("public Service() { } internal Service(int value) { }", "SKDI010")]
    [InlineData("public Service(in int value) { }", "SKDI011")]
    [InlineData("public Service(params int[] values) { }", "SKDI011")]
    [InlineData("public required int Value { get; init; }", "SKDI011")]
    [InlineData("[Obsolete] public Service() { }", "SKDI011")]
    public void UnusableServiceConstructorsAreReported(string members, string expectedId)
    {
        GeneratorRun.ExecuteInvalid(
            $$"""
              public class Service { {{members}} }
              [Singleton<Service>]
              public sealed partial class Container : IApplicationContainer { public partial Container(); }
              """,
            expectedId, "Singleton<Service>");
    }

    [Theory]
    [InlineData("Singleton<IContract>")]
    [InlineData("Singleton<AbstractService>")]
    [InlineData("Singleton<IContract, AbstractService>")]
    [InlineData("Singleton<int[]>")]
    [InlineData("Singleton<Container.Hidden>")]
    [InlineData("Singleton<FileLocal>")]
    [InlineData("Singleton<IContract, FileLocal>")]
    [InlineData("Singleton<Module>")]
    [InlineData("Singleton<IDisposable, Module>")]
    public void UnsupportedTypesAreReported(string attribute)
    {
        GeneratorRun.ExecuteInvalid(
            $$"""
              public interface IContract;
              public abstract class AbstractService : IContract;
              file class FileLocal : IContract;
              public sealed partial class Module : IApplicationContainerModule { public partial Module(); }
              [{{attribute}}]
              public sealed partial class Container : IApplicationContainer { public partial Container(); private class Hidden; }
              """,
            "SKDI012", attribute);
    }

    [Fact]
    public void TypesBehindAnExternAliasAreReported()
    {
        var library = GeneratorRun.CreateCompilation("public class External;");
        GeneratorRun.ExecuteInvalid(
            """
            extern alias Library;
            [Singleton<Library::External>]
            public sealed partial class Container : IApplicationContainer { public partial Container(); }
            """,
            "SKDI012", "Singleton<Library::External>", library.WithAssemblyName("Library").ToMetadataReference(["Library"]));
    }

    [Theory]
    [InlineData("Singleton<Service>, Alias<IService, Service>", "Alias<IService, Service>", "")]
    [InlineData("Singleton<Service>, Singleton<Other.Service>", "Singleton<Other.Service>", "")]
    [InlineData("Singleton<Service>", "Singleton<Service>", "private int Service() => 0;")]
    [InlineData("Singleton<Container.Nested.Container>", "Singleton<Container.Nested.Container>", "public class Nested { public class Container; }")]
    [InlineData("Singleton<Other.ToString>", "Singleton<Other.ToString>", "")]
    [InlineData("Singleton<Other.Dispose>", "Singleton<Other.Dispose>", "")]
    public void PropertyNameCollisionsAreReported(string attributes, string expectedLocation, string member)
    {
        GeneratorRun.ExecuteInvalid(
            $$"""
              [{{attributes}}]
              public sealed partial class Container : IApplicationContainer { public partial Container(); {{member}} }
              public interface IService;
              public class Service : IService;
              namespace Other
              {
                  public class Service;
                  public class ToString;
                  public class Dispose;
              }
              """,
            "SKDI013", expectedLocation);
    }

    [Theory]
    [InlineData("Singleton<AsyncOnly>")]
    [InlineData("Factory<Product, AsyncOnlyFactory>")]
    [InlineData("Factory<AsyncOnly, ProductFactory>")]
    public void AsyncOnlyServicesAreReported(string attribute)
    {
        GeneratorRun.ExecuteInvalid(
            $$"""
              public class Product;
              public sealed class AsyncOnly : IAsyncDisposable { public ValueTask DisposeAsync() => default; }
              public class AsyncOnlyFactory : IServiceFactory<Product>, IAsyncDisposable { public Product Create() => new(); public ValueTask DisposeAsync() => default; }
              public class ProductFactory : IServiceFactory<AsyncOnly> { public AsyncOnly Create() => new(); }
              [{{attribute}}]
              public sealed partial class Container : IApplicationContainer { public partial Container(); }
              """,
            "SKDI014", attribute);
    }

    [Theory]
    [InlineData("string?", "string")]
    [InlineData("string?[]", "string[]")]
    [InlineData("Func<string?>", "Func<string>")]
    [InlineData("Action<string>", "Action<string?>")]
    [InlineData("Holder<string?>", "Holder<string>")]
    [InlineData("Holder<string>", "Holder<string?>")]
    [InlineData("Holder<string[]>", "Holder<string?[]>")]
    [InlineData("Func<Holder<string>>", "Func<Holder<string?>>")]
    [InlineData("Holder<string>.Nested", "Holder<string?>.Nested")]
    [InlineData("(string?, int)", "(string, int)")]
    public void NullabilityMismatchesOfInputsAreReported(string input, string required)
    {
        var source = CreateNullabilitySource($"public partial Container({input} value);", "", required);
        var diagnostic = GeneratorRun.ExecuteInvalid(source, "SKDI015", "Singleton<Consumer>");
        AssertCompilerWarnsAboutHandwrittenCode(input, required);

        Assert.Contains($"provides '{input}'", diagnostic.GetMessage().Replace("System.", string.Empty));
    }

    [Theory]
    [InlineData("string", "string?")]
    [InlineData("string[]", "string?[]")]
    [InlineData("Func<string>", "Func<string?>")]
    [InlineData("Action<string?>", "Action<string>")]
    [InlineData("Holder<string?>", "Holder<string?>")]
    [InlineData("Func<Action<string?>>", "Func<Action<string>>")]
    [InlineData("(string, int)", "(string?, int)")]
    [InlineData("(string, int)?", "(string?, int)?")]
    public void CompatibleNullabilityOfInputsIsAccepted(string input, string required)
    {
        GeneratorRun.ExecuteValid(CreateNullabilitySource($"public partial Container({input} value);", "", required));
    }

    [Theory]
    [InlineData("Singleton<Holder<string>>", "Holder<string?>")]
    [InlineData("Singleton<IHolder<string>, Holder<string>>", "IHolder<string?>")]
    [InlineData("Factory<Holder<string>, HolderFactory>", "Holder<string?>")]
    [InlineData("Singleton<Holder<string>>, Alias<IHolder<string>, Holder<string>>(\"Contract\")", "IHolder<string?>")]
    [InlineData("Factory<Holder<string>, HolderFactory>, Alias<IHolder<string>, Holder<string>>(\"Contract\")", "IHolder<string?>")]
    [InlineData("Singleton<Holder<Func<string>[]>>", "Holder<Func<string?>[]>")]
    public void NullabilityMismatchesOfRegisteredServicesAreReported(string registrations, string required)
    {
        GeneratorRun.ExecuteInvalid(CreateNullabilitySource("public partial Container();", $"[{registrations}]", required), "SKDI015", "Singleton<Consumer>");
    }

    [Theory]
    [InlineData("Singleton<Holder<string>>", "Holder<string>?")]
    [InlineData("Singleton<IReader<string>, Holder<string>>", "IReader<string?>")]
    [InlineData("Singleton<Holder<string>>, Alias<IReader<string>, Holder<string>>", "IReader<string?>")]
    [InlineData("Factory<Holder<string>, HolderFactory>", "Holder<string>")]
    public void CompatibleNullabilityOfRegisteredServicesIsAccepted(string registrations, string required)
    {
        GeneratorRun.ExecuteValid(CreateNullabilitySource("public partial Container();", $"[{registrations}]", required));
    }

    [Fact]
    public void NullabilityMismatchesOfFactoryDependenciesAreReported()
    {
        GeneratorRun.ExecuteInvalid(
            """
            public class Holder<T>;
            public class Product;
            public class ProductFactory(Holder<string?> holder) : IServiceFactory<Product> { public Holder<string?> Holder => holder; public Product Create() => new(); }
            [Singleton<Holder<string>>]
            [Factory<Product, ProductFactory>]
            public sealed partial class Container : IApplicationContainer { public partial Container(); }
            """,
            "SKDI015", "Factory<Product, ProductFactory>");
    }

    [Theory]
    [InlineData("Singleton<IHolder<string>, NullableHolder>")]
    [InlineData("Factory<Holder<string>, NullableHolderFactory>")]
    [InlineData("Singleton<NullableHolder>, Alias<IHolder<string>, NullableHolder>")]
    public void ContractsWithDifferentNullabilityAreReportedByTheCompiler(string registrations)
    {
        var run = GeneratorRun.Execute(
            $$"""
              public interface IHolder<T>;
              public class Holder<T> : IHolder<T>;
              public class NullableHolder : IHolder<string?>;
              public class NullableHolderFactory : IServiceFactory<Holder<string?>> { public Holder<string?> Create() => new(); }
              [{{registrations}}]
              public sealed partial class Container : IApplicationContainer { public partial Container(); }
              """);

        Assert.Contains(run.Diagnostics, diagnostic => diagnostic.Id == "CS8631" && diagnostic.Location.SourceTree?.FilePath == GeneratorRun.FilePath);
    }

    [Theory]
    [InlineData("Singleton<Consumer>", "dynamic value", "dynamic")]
    [InlineData("Singleton<Consumer>", "object value", "dynamic")]
    [InlineData("Singleton<Consumer>", "", "dynamic?")]
    [InlineData("Factory<Product, ProductFactory>", "dynamic value", "dynamic")]
    public void DynamicDependenciesAreReported(string attribute, string input, string dependency)
    {
        GeneratorRun.ExecuteInvalid(
            $$"""
              public class Product;
              public class Consumer({{dependency}} value) { public object? Value => value; }
              public class ProductFactory({{dependency}} value) : IServiceFactory<Product> { public object? Value => value; public Product Create() => new(); }
              [{{attribute}}]
              public sealed partial class Container : IApplicationContainer { public partial Container({{input}}); }
              """,
            "SKDI016", attribute);
    }

    [Fact]
    public void DynamicInputsDoNotSatisfyObjectDependencies()
    {
        GeneratorRun.ExecuteInvalid(
            """
            public class Consumer(object value) { public object Value => value; }
            [Singleton<Consumer>]
            public sealed partial class Container : IApplicationContainer { public partial Container(dynamic value); }
            """,
            "SKDI006", "Singleton<Consumer>");
    }

    [Theory]
    [InlineData("""Singleton<Service>("")""")]
    [InlineData("""Singleton<Service>("1st")""")]
    [InlineData("""Singleton<IService, Service>("Two words")""")]
    [InlineData("""Factory<Service, ServiceFactory>("Name;")""")]
    [InlineData("""Singleton<Service>("@Name")""")]
    [InlineData("""Singleton<Service>("Na\u200Dme")""")]
    public void InvalidPropertyNamesAreReported(string attribute)
    {
        GeneratorRun.ExecuteInvalid(CreateNamingSource(attribute), "SKDI017", attribute);
    }

    [Fact]
    public void InvalidAliasNamesAreReported()
    {
        const string attribute = """Alias<IService, Service>("a.b")""";
        GeneratorRun.ExecuteInvalid(CreateNamingSource("Singleton<Service>, " + attribute), "SKDI017", attribute);
    }

    [Fact]
    public void NamesThatAreNotConstantAreReportedByTheCompiler()
    {
        var run = GeneratorRun.Execute(CreateNamingSource("Singleton<Service>(string.Empty)"));

        Assert.Equal("CS0182", Assert.Single(run.Diagnostics).Id);
    }

    [Theory]
    [InlineData("""Singleton<Service>, Singleton<IService, Service>("Service")""", """Singleton<IService, Service>("Service")""")]
    [InlineData("""Singleton<Service>("Same"), Alias<IService, Service>("Same")""", """Alias<IService, Service>("Same")""")]
    [InlineData("""Singleton<Service>("IService"), Alias<IService, Service>, Singleton<Other>("Service")""", """Singleton<Other>("Service")""")]
    [InlineData("""Singleton<Service>("get_Other"), Singleton<Other>""", "Singleton<Other>")]
    [InlineData("""Singleton<Service>("Container")""", """Singleton<Service>("Container")""")]
    [InlineData("""Singleton<Service>("Dispose")""", """Singleton<Service>("Dispose")""")]
    [InlineData("""Singleton<Service>("__ownedServices")""", """Singleton<Service>("__ownedServices")""")]
    [InlineData("""Singleton<Service>("GetHashCode")""", """Singleton<Service>("GetHashCode")""")]
    [InlineData("""Singleton<Service>("Member")""", """Singleton<Service>("Member")""")]
    [InlineData("""Singleton<Service>("Accessor")""", """Singleton<Service>("Accessor")""")]
    [InlineData("""Singleton<Service>("Item")""", """Singleton<Service>("Item")""")]
    public void ExplicitNameCollisionsAreReported(string attributes, string expectedLocation)
    {
        var diagnostic = GeneratorRun.ExecuteInvalid(
            CreateNamingSource(attributes, "private int Member; private int get_Accessor() => Member; private int this[int index] => Member = index;"), "SKDI013", expectedLocation);

        Assert.Contains("set the name argument", diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("""Singleton<Service>("Second")""")]
    [InlineData("""Singleton<Service, Derived>("Second")""")]
    [InlineData("""Factory<Service, ServiceFactory>("Second")""")]
    [InlineData("""Alias<Service, Derived>("Second")""")]
    public void DifferentNamesDoNotPermitDuplicateServices(string attribute)
    {
        GeneratorRun.ExecuteInvalid(CreateNamingSource($"""Singleton<Derived>, Singleton<Service>("First"), {attribute}"""), "SKDI005", attribute);
    }

    [Fact]
    public void NamesAreNotUsedForResolution()
    {
        GeneratorRun.ExecuteInvalid(
            """
            public interface IService;
            public class Service : IService;
            public class Consumer(Service service) { public Service Value => service; }
            [Singleton<IService, Service>("Service")]
            [Singleton<Consumer>]
            public sealed partial class Container : IApplicationContainer { public partial Container(); }
            """,
            "SKDI006", "Singleton<Consumer>");
    }

    [Theory]
    [InlineData("Singleton<IContract, Service>", "CS0311")]
    [InlineData("Factory<Service, Service>", "CS0311")]
    [InlineData("Alias<IContract, Service>", "CS0311")]
    [InlineData("Singleton<int>", "CS0452")]
    [InlineData("Singleton<Unknown>", "CS0246")]
    [InlineData("Singleton<Holder.Hidden>", "CS0122")]
    public void ErrorsReportedByTheCompilerAreNotRepeated(string attribute, string expectedId)
    {
        var run = GeneratorRun.Execute(
            $$"""
              public interface IContract;
              public class Service;
              public class Holder { private class Hidden; }
              public class Consumer(Service service, IContract contract) { public Service Service => service; public IContract Contract => contract; }
              [Singleton<Consumer>]
              [{{attribute}}]
              public sealed partial class Container : IApplicationContainer { public partial Container(); }
              """);

        Assert.Contains(run.Diagnostics, diagnostic => diagnostic.Id == expectedId);
        Assert.DoesNotContain(run.Diagnostics, diagnostic => diagnostic.Location.SourceTree?.FilePath is not (null or GeneratorRun.FilePath));
    }

    [Fact]
    public void IndependentErrorsAreAllReported()
    {
        var run = GeneratorRun.Execute(
            """
            public interface IFirst;
            public interface ISecond;
            public class Service(string first, int second) { public string First => first; public int Second => second; }
            [Singleton<Service>]
            [Alias<IFirst, IFirst>]
            [Singleton<ISecond>]
            public sealed partial class Container : IApplicationContainer { public partial Container(); }
            """);

        Assert.Equal(["SKDI006", "SKDI006", "SKDI008", "SKDI012"], run.Diagnostics.Select(diagnostic => diagnostic.Id).Order());
    }

    [Fact]
    public void ErrorsCannotBeSuppressed()
    {
        var compilation = GeneratorRun.CreateCompilation("[Singleton<IDisposable>] public sealed partial class Container : IApplicationContainer { public partial Container(); }");
        var options = compilation.Options.WithSpecificDiagnosticOptions([new KeyValuePair<string, ReportDiagnostic>("SKDI012", ReportDiagnostic.Suppress)]);

        GeneratorRun.CreateDriver().RunGeneratorsAndUpdateCompilation(compilation.WithOptions(options), out _, out var diagnostics, TestContext.Current.CancellationToken);

        Assert.Equal("SKDI012", Assert.Single(diagnostics).Id);
    }

    [Fact]
    public void IncompleteSourceDoesNotCrashTheGenerator()
    {
        const string source = """
                              [Singleton<Service>]
                              [Factory<Service, ServiceFactory>]
                              [Alias<IContract, Service>, Singleton<>, Singleton]
                              public sealed partial class Container : IApplicationContainer
                              {
                                  public partial Container(string name, Service);
                              }
                              public interface IContract;
                              public class Service(Service service) : IContract;
                              """;

        // What an editor passes to the generator while the source is being typed.
        for (var length = 0; length <= source.Length; length++)
        {
            Assert.Null(Assert.Single(GeneratorRun.Execute(source[..length]).Result.Results).Exception);
        }
    }

    private static string CreateNamingSource(string attributes, string members = "")
    {
        return $$"""
                 #pragma warning disable CS0169, CS0649
                 public interface IService;
                 public class Service : IService;
                 public class Derived : Service;
                 public class Other;
                 public class ServiceFactory : IServiceFactory<Service> { public Service Create() => new(); }
                 [{{attributes}}]
                 public sealed partial class Container : IApplicationContainer { public partial Container(); {{members}} }
                 """;
    }

    private static string CreateNullabilitySource(string constructor, string registrations, string required)
    {
        return $$"""
                 public interface IReader<out T>;
                 public interface IHolder<T>;
                 public class Holder<T> : IHolder<T>, IReader<T> { public class Nested; }
                 public class HolderFactory : IServiceFactory<Holder<string>> { public Holder<string> Create() => new(); }
                 public class Consumer({{required}} value) { public {{required}} Value => value; }
                 {{registrations}}
                 [Singleton<Consumer>]
                 public sealed partial class Container : IApplicationContainer { {{constructor}} }
                 """;
    }

    /// <summary>
    /// Confirms that an expected mismatch is one for the compiler too.
    /// </summary>
    private static void AssertCompilerWarnsAboutHandwrittenCode(string provided, string required)
    {
        var run = GeneratorRun.Execute(
            $$"""
              public class Holder<T> { public class Nested; }
              public class Consumer({{required}} value) { public {{required}} Value => value; }
              public static class Composition { public static Consumer Create({{provided}} value) => new(value); }
              """);

        Assert.StartsWith("CS8", Assert.Single(run.Diagnostics).Id);
    }
}
