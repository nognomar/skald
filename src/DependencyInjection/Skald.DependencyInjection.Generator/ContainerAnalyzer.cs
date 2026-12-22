using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Skald.DependencyInjection.Generator;

/// <summary>
/// Validates one container class, resolves its graph and produces its implementation or the errors in it.
/// </summary>
internal sealed class ContainerAnalyzer(Compilation compilation, KnownTypes knownTypes, INamedTypeSymbol container, CancellationToken cancellationToken)
{
    private readonly List<DiagnosticInfo> _diagnostics = [];
    private readonly Dictionary<ITypeSymbol, IParameterSymbol> _inputs = new(SymbolEqualityComparer.Default);
    private readonly List<Registration> _registrations = [];
    private readonly Dictionary<ITypeSymbol, Registration> _services = new(SymbolEqualityComparer.Default);

    /// <summary>
    /// Set if the graph is invalid because of code for which the compiler itself reports an error.
    /// </summary>
    private bool _hasCompilerErrors;

    /// <summary>
    /// Returns null for classes that have nothing to do with dependency injection.
    /// </summary>
    public GeneratedContainer? Analyze()
    {
        var isContainer = KnownTypes.Implements(container, knownTypes.Container);
        var isModule = KnownTypes.Implements(container, knownTypes.Module);
        if (!isContainer && !isModule)
        {
            var registration = container.GetAttributes().FirstOrDefault(IsRegistration);
            if (registration is null)
            {
                return null;
            }

            Report(DiagnosticDescriptors.RegistrationOutsideContainer, GetLocation(registration), container.Name);
            return CreateResult(null);
        }

        if (GetDeclarationProblem(isContainer && isModule) is { } problem)
        {
            Report(DiagnosticDescriptors.UnsupportedContainer, GetContainerLocation(), container.Name, problem);
            return CreateResult(null);
        }

        if (FindConstructor() is not { } constructor)
        {
            return CreateResult(null);
        }

        ReadInputs(constructor);
        ReadRegistrations();
        AssignPropertyNames();
        foreach (var registration in _registrations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Resolve(registration);
        }

        var constructionOrder = SortByDependencies();
        var isValid = _diagnostics.Count == 0 && !_hasCompilerErrors;
        return CreateResult(ContainerEmitter.Emit(container, constructor, _registrations, isValid ? constructionOrder : null));
    }

    private static bool IsAccessibilityModifier(SyntaxToken modifier)
    {
        return modifier.Kind() is SyntaxKind.PublicKeyword or SyntaxKind.InternalKeyword or SyntaxKind.ProtectedKeyword or SyntaxKind.PrivateKeyword;
    }

    private static bool HasAttribute(ISymbol symbol, string fullName)
    {
        return symbol.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == fullName);
    }

    private static string Display(ITypeSymbol type)
    {
        return type.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat);
    }

    private static string GetDefaultPropertyName(ITypeSymbol service)
    {
        var name = service.Name;
        return service.TypeKind == TypeKind.Interface && name.Length > 1 && name[0] == 'I' && char.IsUpper(name[1])
            ? name.Substring(1)
            : name;
    }

    /// <summary>
    /// Keywords are valid because generated code escapes them. The compiler ignores formatting characters in
    /// identifiers, so they could hide a collision.
    /// </summary>
    private static bool IsValidPropertyName(string name)
    {
        return SyntaxFacts.IsValidIdentifier(name) && !name.Any(character => char.GetUnicodeCategory(character) == UnicodeCategory.Format);
    }

    private string? GetDeclarationProblem(bool isContainerAndModule)
    {
        if (container.TypeKind != TypeKind.Class || container.IsRecord)
        {
            return "must be a class that is not a record";
        }

        if (container.ContainingType is not null)
        {
            return "must not be nested in another type";
        }

        if (container.IsFileLocal)
        {
            return "must not be file-local";
        }

        if (container.IsGenericType)
        {
            return "must not be generic";
        }

        if (container.IsAbstract || container.IsStatic)
        {
            return "must not be abstract or static";
        }

        if (container.BaseType is { TypeKind: not TypeKind.Error, SpecialType: not SpecialType.System_Object })
        {
            return "must not have a base class";
        }

        if (isContainerAndModule)
        {
            return "must implement either IApplicationContainer or IApplicationContainerModule, not both";
        }

        if (!container.DeclaringSyntaxReferences
                .Select(reference => reference.GetSyntax(cancellationToken))
                .OfType<TypeDeclarationSyntax>()
                .All(declaration => declaration.Modifiers.Any(SyntaxKind.PartialKeyword)))
        {
            return "must be partial";
        }

        // An explicit implementation would replace the generated one when the container is used through IDisposable.
        if (container.GetMembers(ContainerEmitter.DisposeMethod).Length > 0
            || knownTypes.Disposable.GetMembers().Any(member => container.FindImplementationForInterfaceMember(member) is not null))
        {
            return "must not declare Dispose, which is generated";
        }

        return container.GetMembers(ContainerEmitter.OwnedServicesField).Length > 0
            ? $"must not declare '{ContainerEmitter.OwnedServicesField}', which is reserved for generated code"
            : null;
    }

    /// <summary>
    /// Finds the partial constructor to implement and reports an error if it is missing or unusable.
    /// </summary>
    private IMethodSymbol? FindConstructor()
    {
        var constructors = container.InstanceConstructors.Where(candidate => !candidate.IsImplicitlyDeclared).ToArray();
        if (constructors.Length != 1 || constructors[0] is not { IsPartialDefinition: true, PartialImplementationPart: null } constructor)
        {
            var location = constructors.Length > 0 ? constructors[constructors.Length - 1].Locations[0] : GetContainerLocation();
            Report(DiagnosticDescriptors.InvalidContainerConstructor, location, container.Name, "must declare exactly one instance constructor, which must be partial and have no body");
            return null;
        }

        var syntax = (ConstructorDeclarationSyntax)constructor.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken);
        if (syntax.Modifiers.Any(modifier => !IsAccessibilityModifier(modifier) && !modifier.IsKind(SyntaxKind.PartialKeyword)))
        {
            Report(DiagnosticDescriptors.InvalidContainerConstructor, constructor.Locations[0], container.Name, "must not use modifiers other than partial and accessibility on its constructor");
            return null;
        }

        var isValid = true;
        foreach (var parameter in constructor.Parameters)
        {
            if (parameter.RefKind != RefKind.None
                || parameter.IsParams
                || parameter.Type.IsRefLikeType)
            {
                Report(DiagnosticDescriptors.InvalidContainerConstructor, parameter.Locations[0], container.Name, $"has the constructor parameter '{parameter.Name}'; ref, in, out, params and ref struct parameters are not supported");
                isValid = false;
            }
            else if (TypeRules.GetNamingObstacle(parameter.Type, compilation) is { } obstacle)
            {
                Report(DiagnosticDescriptors.InvalidContainerConstructor, parameter.Locations[0], container.Name, $"has the constructor parameter '{parameter.Name}', whose type cannot be used: {obstacle}");
                isValid = false;
            }
        }

        return isValid ? constructor : null;
    }

    private void ReadInputs(IMethodSymbol constructor)
    {
        foreach (var parameter in constructor.Parameters)
        {
            if (TypeRules.ContainsError(parameter.Type))
            {
                _hasCompilerErrors = true;
            }
            else if (KnownTypes.Implements(parameter.Type, knownTypes.Container))
            {
                Report(DiagnosticDescriptors.UnsupportedComposition, parameter.Locations[0], $"Constructor parameter '{parameter.Name}' is a parent container, which is not supported yet");
                _inputs[parameter.Type] = parameter;
            }
            else if (_inputs.ContainsKey(parameter.Type))
            {
                Report(DiagnosticDescriptors.DuplicateService, parameter.Locations[0], Display(parameter.Type));
            }
            else
            {
                _inputs.Add(parameter.Type, parameter);
            }
        }
    }

    private bool IsRegistration(AttributeData attribute)
    {
        return IsAttribute(attribute, knownTypes.Import) || GetRegistrationKind(attribute) is not null;
    }

    private static bool IsAttribute(AttributeData attribute, INamedTypeSymbol? definition)
    {
        return definition is not null && SymbolEqualityComparer.Default.Equals(attribute.AttributeClass?.OriginalDefinition, definition);
    }

    private RegistrationKind? GetRegistrationKind(AttributeData attribute)
    {
        if (IsAttribute(attribute, knownTypes.Singleton) || IsAttribute(attribute, knownTypes.SingletonWithContract))
        {
            return RegistrationKind.Singleton;
        }

        if (IsAttribute(attribute, knownTypes.Factory))
        {
            return RegistrationKind.Factory;
        }

        return IsAttribute(attribute, knownTypes.Alias) ? RegistrationKind.Alias : null;
    }

    private void ReadRegistrations()
    {
        foreach (var attribute in container.GetAttributes())
        {
            var location = GetLocation(attribute);
            if (IsAttribute(attribute, knownTypes.Import))
            {
                Report(DiagnosticDescriptors.UnsupportedComposition, location, "Importing modules is not supported yet");
                continue;
            }

            if (GetRegistrationKind(attribute) is not { } kind)
            {
                continue;
            }

            var typeArguments = attribute.AttributeClass!.TypeArguments;
            var service = typeArguments[0];
            var target = typeArguments[typeArguments.Length - 1];
            if (HasCompilerError(kind, service, target) || attribute.ConstructorArguments.Any(argument => argument.Kind == TypedConstantKind.Error))
            {
                _hasCompilerErrors = true;
                continue;
            }

            var registration = new Registration(kind, service, target, attribute.ConstructorArguments.FirstOrDefault().Value as string, location);
            _registrations.Add(registration);
            if (_inputs.ContainsKey(service) || _services.ContainsKey(service))
            {
                Report(DiagnosticDescriptors.DuplicateService, location, Display(service));
            }
            else
            {
                _services.Add(service, registration);
            }
        }
    }

    /// <summary>
    /// Whether the compiler rejects the attribute: an unknown or inaccessible type, or a violated type constraint.
    /// </summary>
    private bool HasCompilerError(RegistrationKind kind, ITypeSymbol service, ITypeSymbol target)
    {
        if (TypeRules.ContainsError(service) || TypeRules.ContainsError(target))
        {
            return true;
        }

        if (!compilation.IsSymbolAccessibleWithin(service, container) || !compilation.IsSymbolAccessibleWithin(target, container))
        {
            return true;
        }

        if (!service.IsReferenceType || !target.IsReferenceType)
        {
            return true;
        }

        var contract = kind == RegistrationKind.Factory ? knownTypes.ServiceFactory?.Construct(service) : service;
        return contract is null || compilation.ClassifyConversion(target, contract) is not { IsImplicit: true, IsUserDefined: false };
    }

    private void AssignPropertyNames()
    {
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var registration in _registrations)
        {
            var service = registration.ServiceType;
            if (GetServiceProblem(service) is { } problem)
            {
                Report(DiagnosticDescriptors.UnsupportedType, registration.Location, Display(service), problem);
                continue;
            }

            if (_services.TryGetValue(service, out var first) && first != registration || _inputs.ContainsKey(service))
            {
                // Already reported as a duplicate.
                continue;
            }

            if (registration.ExplicitName is not null && !IsValidPropertyName(registration.ExplicitName))
            {
                Report(DiagnosticDescriptors.InvalidPropertyName, registration.Location, registration.ExplicitName, Display(service));
                continue;
            }

            var name = registration.ExplicitName ?? GetDefaultPropertyName(service);
            if (GetNameOwner(name, owners) is { } owner)
            {
                Report(DiagnosticDescriptors.PropertyNameCollision, registration.Location, name, Display(service), owner);
                continue;
            }

            foreach (var reserved in GetReservedNames(name))
            {
                owners.Add(reserved, $"the property of service '{Display(service)}'");
            }

            registration.PropertyName = name;
            registration.IsPublic = TypeRules.GetEffectiveAccessibility(service) == Accessibility.Public;
        }
    }

    /// <summary>
    /// A property also reserves the names of its accessors.
    /// </summary>
    private static string[] GetReservedNames(string name)
    {
        return [name, "get_" + name, "set_" + name];
    }

    private string? GetNameOwner(string name, Dictionary<string, string> propertyOwners)
    {
        if (name == container.Name)
        {
            return "the name of the container";
        }

        if (name is ContainerEmitter.DisposeMethod or ContainerEmitter.OwnedServicesField)
        {
            return "a generated member";
        }

        foreach (var reserved in GetReservedNames(name))
        {
            if (propertyOwners.TryGetValue(reserved, out var owner))
            {
                return owner;
            }

            // Accessor names also cover indexers, whose own name differs from the one they reserve.
            if (container.GetMembers(reserved).Length > 0)
            {
                return "a member declared in the container";
            }
        }

        return knownTypes.Object.GetMembers(name).Length > 0 ? "a member of System.Object" : null;
    }

    private string? GetServiceProblem(ITypeSymbol service)
    {
        if (service.TypeKind is not (TypeKind.Class or TypeKind.Interface or TypeKind.Delegate))
        {
            return "a service must be a class, an interface or a delegate";
        }

        if (knownTypes.IsContainerOrModule(service))
        {
            return "containers and modules are not services";
        }

        if (TypeRules.GetEffectiveAccessibility(service) == Accessibility.Private)
        {
            return "a service must be visible in the whole assembly";
        }

        return TypeRules.GetNamingObstacle(service, compilation);
    }

    private void Resolve(Registration registration)
    {
        if (registration.Kind == RegistrationKind.Alias)
        {
            ResolveAlias(registration);
            return;
        }

        CheckDisposal(registration);
        if (GetImplementationProblem(registration.TargetType) is { } problem)
        {
            // The service itself may already have been rejected for the same reason.
            if (!SymbolEqualityComparer.Default.Equals(registration.TargetType, registration.ServiceType) || GetServiceProblem(registration.ServiceType) is null)
            {
                Report(DiagnosticDescriptors.UnsupportedType, registration.Location, Display(registration.TargetType), problem);
            }

            return;
        }

        registration.Constructor = SelectConstructor(registration);
        if (registration.Constructor is null)
        {
            return;
        }

        foreach (var parameter in registration.Constructor.Parameters)
        {
            ResolveArgument(registration, parameter);
        }
    }

    private void ResolveAlias(Registration registration)
    {
        if (_services.TryGetValue(registration.TargetType, out var target))
        {
            registration.AliasTarget = target;
            return;
        }

        var problem = _inputs.ContainsKey(registration.TargetType)
            ? "is a constructor input of the container; only a registered service can have an alias"
            : "is not registered; an alias does not create a registration";
        Report(DiagnosticDescriptors.MissingAliasTarget, registration.Location, Display(registration.ServiceType), Display(registration.TargetType), problem);
    }

    private void CheckDisposal(Registration registration)
    {
        if (knownTypes.IsOnlyAsyncDisposable(registration.TargetType))
        {
            Report(DiagnosticDescriptors.AsyncOnlyDisposal, registration.Location, Display(registration.TargetType));
        }

        // Another product type might hide an IDisposable implementation, so OwnedServices checks the actual instance.
        if (registration is { Kind: RegistrationKind.Factory, ServiceType.IsSealed: true } && knownTypes.IsOnlyAsyncDisposable(registration.ServiceType))
        {
            Report(DiagnosticDescriptors.AsyncOnlyDisposal, registration.Location, Display(registration.ServiceType));
        }
    }

    private string? GetImplementationProblem(ITypeSymbol implementation)
    {
        if (implementation.TypeKind != TypeKind.Class || implementation.IsAbstract)
        {
            return "the container can only construct classes that are not abstract";
        }

        if (knownTypes.IsContainerOrModule(implementation))
        {
            return "containers and modules are not services";
        }

        return TypeRules.GetNamingObstacle(implementation, compilation);
    }

    private IMethodSymbol? SelectConstructor(Registration registration)
    {
        var implementation = (INamedTypeSymbol)registration.TargetType;
        var constructors = implementation.InstanceConstructors
            .Where(candidate => compilation.IsSymbolAccessibleWithin(candidate, container))
            .ToArray();
        if (constructors.Length == 0)
        {
            Report(DiagnosticDescriptors.NoAccessibleConstructor, registration.Location, Display(implementation));
            return null;
        }

        if (constructors.Length > 1)
        {
            Report(DiagnosticDescriptors.AmbiguousConstructor, registration.Location, Display(implementation), constructors.Length.ToString());
            return null;
        }

        if (GetConstructorProblem(implementation, constructors[0]) is { } problem)
        {
            Report(DiagnosticDescriptors.UnsupportedConstructor, registration.Location, Display(implementation), problem);
            return null;
        }

        return constructors[0];
    }

    private static string? GetConstructorProblem(INamedTypeSymbol implementation, IMethodSymbol constructor)
    {
        foreach (var parameter in constructor.Parameters)
        {
            if (parameter.RefKind != RefKind.None || parameter.IsParams)
            {
                return $"has the parameter '{parameter.Name}'; ref, in, out and params parameters are not supported";
            }
        }

        // Generated code suppresses obsolete warnings, so this would otherwise go unnoticed.
        if (HasAttribute(constructor, "System.ObsoleteAttribute"))
        {
            return "is obsolete";
        }

        if (HasAttribute(constructor, "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute"))
        {
            return null;
        }

        for (var type = implementation; type is not null; type = type.BaseType)
        {
            if (type.GetMembers().FirstOrDefault(member => member is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true }) is { } required)
            {
                return $"does not set the required member '{required.Name}'";
            }
        }

        return null;
    }

    private void ResolveArgument(Registration registration, IParameterSymbol parameter)
    {
        if (TypeRules.ContainsError(parameter.Type))
        {
            _hasCompilerErrors = true;
        }
        else if (parameter.Type.TypeKind == TypeKind.Dynamic)
        {
            Report(DiagnosticDescriptors.DynamicDependency, registration.Location, Display(registration.TargetType), parameter.Name);
        }
        else if (_services.TryGetValue(parameter.Type, out var dependency))
        {
            registration.Arguments.Add(new Argument(dependency, null));
            CheckNullability(registration, parameter, dependency.ServiceType);
        }
        else if (_inputs.TryGetValue(parameter.Type, out var input))
        {
            registration.Arguments.Add(new Argument(null, input));
            CheckNullability(registration, parameter, input.Type);
        }
        else if (!_hasCompilerErrors)
        {
            // Otherwise the missing type may be one that the compiler already rejected.
            Report(DiagnosticDescriptors.MissingDependency, registration.Location, Display(registration.TargetType), Display(parameter.Type), parameter.Name);
        }
    }

    private void CheckNullability(Registration registration, IParameterSymbol parameter, ITypeSymbol provided)
    {
        if (TypeRules.HasNullabilityMismatch(provided, parameter.Type))
        {
            Report(DiagnosticDescriptors.NullabilityMismatch, registration.Location, Display(registration.TargetType), Display(parameter.Type), parameter.Name, Display(provided));
        }
    }

    /// <summary>
    /// Orders the registrations so that dependencies come first, otherwise in declaration order, and reports cycles.
    /// </summary>
    private List<Registration> SortByDependencies()
    {
        var sorted = new List<Registration>();
        var visited = new HashSet<Registration>();
        var path = new List<Registration>();
        foreach (var registration in _registrations)
        {
            Visit(registration);
        }

        return sorted;

        void Visit(Registration registration)
        {
            var cycleStart = path.IndexOf(registration);
            if (cycleStart >= 0)
            {
                var cycle = path.Skip(cycleStart).Append(registration).Select(member => Display(member.ServiceType));
                Report(DiagnosticDescriptors.DependencyCycle, registration.Location, string.Join(" -> ", cycle));
                return;
            }

            if (!visited.Add(registration))
            {
                return;
            }

            path.Add(registration);
            foreach (var dependency in registration.GetDependencies())
            {
                Visit(dependency);
            }

            path.RemoveAt(path.Count - 1);
            sorted.Add(registration);
        }
    }

    private GeneratedContainer CreateResult(string? source)
    {
        return new GeneratedContainer(ContainerEmitter.GetHintName(container), source, _diagnostics);
    }

    private Location GetContainerLocation()
    {
        return container.Locations[0];
    }

    private Location GetLocation(AttributeData attribute)
    {
        return attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation() ?? GetContainerLocation();
    }

    private void Report(DiagnosticDescriptor descriptor, Location location, params string[] arguments)
    {
        _diagnostics.Add(new DiagnosticInfo(descriptor, location, [.. arguments]));
    }
}
