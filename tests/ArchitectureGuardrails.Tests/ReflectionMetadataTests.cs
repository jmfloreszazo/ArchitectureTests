using System.Reflection;
using ArchitectureGuardrails.Tests.Fixtures;
using SampleApp.Application;
using SampleApp.Infrastructure;

namespace ArchitectureGuardrails.Tests;

public sealed class ReflectionMetadataTests
{
    [Theory]
    [InlineData("SampleApp.Domain", true)]
    [InlineData("SampleApp.Domain.Orders", true)]
    [InlineData("SampleApp.DomainExtra", false)]
    [InlineData("SampleApp", false)]
    [InlineData("Other.SampleApp.Domain", false)]
    [InlineData("sampleapp.domain", false)]
    [InlineData(null, false)]
    [InlineData("", false)]
    public void NamespaceMatchingRespectsSegmentsAndCase(string? candidate, bool expected)
    {
        Assert.Equal(expected, ReflectionMetadata.IsInNamespace(candidate, "SampleApp.Domain"));
    }

    [Fact]
    public void SignatureDependenciesUnwrapNestedGenericsArraysAndByref()
    {
        var dependencies = ReflectionMetadata.SignatureDependencies(typeof(ISignatureProbe));

        Assert.Contains(typeof(InMemoryOrderRepository), dependencies);
        Assert.Contains(typeof(IOrderRepository), dependencies);
        Assert.Contains(typeof(Dictionary<,>), dependencies);
        Assert.Contains(typeof(List<>), dependencies);
    }

    [Fact]
    public void GenericConstraintsAreIncludedWithoutRecursingForever()
    {
        var dependencies = ReflectionMetadata.SignatureDependencies(typeof(IConstrainedProbe<>));

        Assert.Contains(typeof(IOrderRepository), dependencies);
        Assert.Contains(typeof(IComparable<>), dependencies);
    }

    [Fact]
    public void ConstructorFieldPropertyIndexerEventAndInheritanceMetadataAreIncluded()
    {
        var dependencies = ReflectionMetadata.SignatureDependencies(typeof(MemberProbe));

        Assert.Contains(typeof(Uri), dependencies);
        Assert.Contains(typeof(DateOnly), dependencies);
        Assert.Contains(typeof(TimeOnly), dependencies);
        Assert.Contains(typeof(Guid), dependencies);
        Assert.Contains(typeof(EventHandler), dependencies);
        Assert.Contains(typeof(Stream), dependencies);
        Assert.Contains(typeof(IDisposable), dependencies);
    }

    [Fact]
    public void ClosedGenericTypesAreReducedToDefinitionsAndArguments()
    {
        var dependencies = ReflectionMetadata.SignatureDependencies(typeof(List<InMemoryOrderRepository>));

        Assert.Contains(typeof(InMemoryOrderRepository), dependencies);
        Assert.DoesNotContain(typeof(List<InMemoryOrderRepository>), dependencies);
    }

    [Fact]
    public void MethodBodyDependenciesAreOutsideThisExamplesScope()
    {
        var dependencies = ReflectionMetadata.SignatureDependencies(typeof(BodyOnlyProbe));

        Assert.DoesNotContain(typeof(InMemoryOrderRepository), dependencies);
    }

    [Fact]
    public void NestedTypesAreNotPartOfTheOwnerSignature()
    {
        Assert.DoesNotContain(typeof(InMemoryOrderRepository), ReflectionMetadata.SignatureDependencies(typeof(NestedTypeProbe)));
        Assert.Contains(typeof(InMemoryOrderRepository), ReflectionMetadata.SignatureDependencies(typeof(NestedTypeProbe.Holder)));
        Assert.Contains(typeof(NestedTypeProbe.Holder), typeof(NestedTypeProbe).Assembly.GetTypes());
    }

    /// <summary>
    /// Documents incidental coverage: Assembly.GetTypes() returns the compiler-generated closure, whose field exposes a
    /// dependency that only appears in a method body. This depends on compiler lowering and is not a guarantee.
    /// </summary>
    [Fact]
    public void CompilerGeneratedTypesCanIncidentallyExposeBodyDependencies()
    {
        var closures = typeof(ClosureProbe).GetNestedTypes(BindingFlags.NonPublic)
            .Where(ReflectionMetadata.IsCompilerGenerated)
            .ToArray();

        Assert.False(ReflectionMetadata.IsCompilerGenerated(typeof(ClosureProbe)));
        Assert.DoesNotContain(typeof(InMemoryOrderRepository), ReflectionMetadata.SignatureDependencies(typeof(ClosureProbe)));
        Assert.Contains(closures, closure => ReflectionMetadata.SignatureDependencies(closure).Contains(typeof(InMemoryOrderRepository)));
    }

    [Fact]
    public void OrdinaryNestedTypesAreNotCompilerGenerated()
    {
        Assert.False(ReflectionMetadata.IsCompilerGenerated(typeof(NestedTypeProbe.Holder)));
    }
}
