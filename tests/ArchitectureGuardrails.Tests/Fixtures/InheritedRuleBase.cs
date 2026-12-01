using SampleApp.Domain;

namespace ArchitectureGuardrails.Tests.Fixtures;

/// <summary>A real rule declared in an abstract base class; it runs and counts through each concrete derived class.</summary>
public abstract class InheritedRuleBase
{
    [Fact]
    [ArchitectureTestFor(typeof(OrderEntity))]
    public void ConcreteInfrastructureClassesAreSealed()
    {
        var types = typeof(Entity).Assembly.GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && !ReflectionMetadata.IsCompilerGenerated(type)
                && ReflectionMetadata.IsInNamespace(type.Namespace, "SampleApp.Infrastructure"))
            .ToArray();

        Assert.NotEmpty(types);
        Assert.All(types, type => Assert.True(type.IsSealed, $"{type.FullName} must be sealed."));
    }
}
