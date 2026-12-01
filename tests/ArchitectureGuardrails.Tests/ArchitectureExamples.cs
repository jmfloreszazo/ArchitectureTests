using System.Reflection;
using ArchitectureGuardrails.Tests.Fixtures;
using SampleApp.Application;
using SampleApp.Domain;
using SampleApp.Infrastructure;
using Xunit.Sdk;

namespace ArchitectureGuardrails.Tests;

/// <summary>
/// Each rule is a selection plus a violation function. Rule tests apply the function to the sample application;
/// regression tests apply the same function to deliberate violations, so weakening a rule makes them fail.
/// </summary>
public sealed class ArchitectureExamples
{
    private static readonly Type[] SampleTypes = typeof(Entity).Assembly.GetTypes();

    [Fact]
    [ArchitectureTestFor(typeof(OrderEntity))]
    public void DomainClassesHaveEntityNames() =>
        AssertNoViolations(SampleTypes.Where(type => type.IsClass && !ReflectionMetadata.IsCompilerGenerated(type)
            && IsIn(type, "SampleApp.Domain")), EntityNameViolation);

    [Fact]
    [ArchitectureTestFor(typeof(OrderEntity))]
    public void RepositoriesResideInInfrastructure() =>
        AssertNoViolations(SampleTypes.Where(type => type.IsClass && type.Name.EndsWith("Repository", StringComparison.Ordinal)),
            InfrastructureNamespaceViolation);

    [Fact]
    [ArchitectureTestFor(typeof(OrderEntity))]
    public void ConcreteEntitiesInheritEntity() =>
        AssertNoViolations(SampleTypes.Where(type => type.IsClass && !type.IsAbstract && !ReflectionMetadata.IsCompilerGenerated(type)
            && IsIn(type, "SampleApp.Domain")), EntityBaseViolation);

    [Fact]
    [ArchitectureTestFor(typeof(OrderEntity))]
    public void ConcreteRepositoriesImplementTheApplicationContract() =>
        AssertNoViolations(SampleTypes.Where(type => type.IsClass && !type.IsAbstract && !ReflectionMetadata.IsCompilerGenerated(type)
            && IsIn(type, "SampleApp.Infrastructure")), RepositoryContractViolation);

    [Fact]
    [ArchitectureTestFor(typeof(OrderEntity))]
    public void SampleAssemblyDoesNotReferenceTestFrameworks()
    {
        var assembly = typeof(Entity).Assembly;
        Assert.NotEmpty(assembly.GetReferencedAssemblies());
        var violation = TestFrameworkReferenceViolation(assembly);
        Assert.True(violation is null, violation);
    }

    /// <remarks>Compiler-generated types are kept on purpose: their fields can reveal some body-level dependencies.</remarks>
    [Fact]
    [ArchitectureTestFor(typeof(OrderEntity))]
    public void DomainSignaturesDoNotDependOnOuterLayers() =>
        AssertNoViolations(SampleTypes.Where(type => IsIn(type, "SampleApp.Domain")), OuterLayerSignatureViolation);

    [Fact]
    public void AnEmptySelectionCannotPass()
    {
        var failure = Assert.ThrowsAny<XunitException>(() => AssertNoViolations([], EntityNameViolation));

        Assert.Contains("empty", failure.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheNamingRuleReportsTheOffendingType()
    {
        Assert.Null(EntityNameViolation(typeof(OrderEntity)));
        Assert.Equal($"{typeof(WrongName).FullName} must end with Entity.", EntityNameViolation(typeof(WrongName)));
    }

    [Fact]
    public void TheNamespaceRuleReportsTheExpectedNamespace()
    {
        Assert.Null(InfrastructureNamespaceViolation(typeof(InMemoryOrderRepository)));
        Assert.Equal($"{typeof(MisplacedRepository).FullName} must reside in SampleApp.Infrastructure.",
            InfrastructureNamespaceViolation(typeof(MisplacedRepository)));
    }

    [Fact]
    public void TheInheritanceRuleReportsTheExpectedBase()
    {
        Assert.Null(EntityBaseViolation(typeof(OrderEntity)));
        Assert.Equal($"{typeof(WrongName).FullName} must inherit {typeof(Entity).FullName}.", EntityBaseViolation(typeof(WrongName)));
    }

    [Fact]
    public void TheContractRuleReportsTheExpectedInterface()
    {
        Assert.Null(RepositoryContractViolation(typeof(InMemoryOrderRepository)));
        Assert.Equal($"{typeof(MisplacedRepository).FullName} must implement {typeof(IOrderRepository).FullName}.",
            RepositoryContractViolation(typeof(MisplacedRepository)));
    }

    [Fact]
    public void TheSignatureRuleIdentifiesTheForbiddenDependency()
    {
        Assert.Null(OuterLayerSignatureViolation(typeof(OrderEntity)));
        Assert.Equal($"{typeof(ViolatingEntity).FullName} has forbidden signature dependencies: {typeof(InMemoryOrderRepository).FullName}",
            OuterLayerSignatureViolation(typeof(ViolatingEntity)));
    }

    [Fact]
    public void TheAssemblyRuleIdentifiesTheTestFramework()
    {
        var violation = TestFrameworkReferenceViolation(typeof(ArchitectureExamples).Assembly);

        Assert.NotNull(violation);
        Assert.Contains("xunit.v3.core", violation, StringComparison.Ordinal);
    }

    private static string? EntityNameViolation(Type type) =>
        type.Name.EndsWith("Entity", StringComparison.Ordinal) ? null : $"{type.FullName} must end with Entity.";

    private static string? InfrastructureNamespaceViolation(Type type) =>
        IsIn(type, "SampleApp.Infrastructure") ? null : $"{type.FullName} must reside in SampleApp.Infrastructure.";

    private static string? EntityBaseViolation(Type type) =>
        typeof(Entity).IsAssignableFrom(type) ? null : $"{type.FullName} must inherit {typeof(Entity).FullName}.";

    private static string? RepositoryContractViolation(Type type) =>
        typeof(IOrderRepository).IsAssignableFrom(type) ? null : $"{type.FullName} must implement {typeof(IOrderRepository).FullName}.";

    private static string? OuterLayerSignatureViolation(Type type)
    {
        var forbidden = ReflectionMetadata.SignatureDependencies(type)
            .Where(dependency => IsIn(dependency, "SampleApp.Application") || IsIn(dependency, "SampleApp.Infrastructure"))
            .Select(dependency => dependency.FullName ?? dependency.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();
        return forbidden.Length == 0 ? null : $"{type.FullName} has forbidden signature dependencies: {string.Join(", ", forbidden)}";
    }

    private static string? TestFrameworkReferenceViolation(Assembly assembly)
    {
        var forbidden = assembly.GetReferencedAssemblies()
            .Where(reference => ReflectionMetadata.IsInNamespace(reference.Name, "xunit"))
            .Select(reference => reference.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();
        return forbidden.Length == 0 ? null : $"{assembly.GetName().Name} has forbidden assembly references: {string.Join(", ", forbidden)}";
    }

    private static void AssertNoViolations(IEnumerable<Type> selection, Func<Type, string?> rule)
    {
        var types = selection.ToArray();
        Assert.True(types.Length > 0, "The rule selected no types; an empty selection must not pass.");
        var violations = types.Select(rule).OfType<string>().ToArray();
        Assert.True(violations.Length == 0, string.Join(Environment.NewLine, violations));
    }

    private static bool IsIn(Type type, string expectedNamespace) => ReflectionMetadata.IsInNamespace(type.Namespace, expectedNamespace);
}
