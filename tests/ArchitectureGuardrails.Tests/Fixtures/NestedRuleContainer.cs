using SampleApp.Domain;

namespace ArchitectureGuardrails.Tests.Fixtures;

/// <summary>A real rule declared in a public nested class, proving the inventory counts nested test classes.</summary>
public static class NestedRuleContainer
{
    public sealed class DomainRules
    {
        [Fact]
        [ArchitectureTestFor(typeof(OrderEntity))]
        public void DomainClassesAreSealedOrAbstract()
        {
            var types = typeof(Entity).Assembly.GetTypes()
                .Where(type => type.IsClass && !ReflectionMetadata.IsCompilerGenerated(type)
                    && ReflectionMetadata.IsInNamespace(type.Namespace, "SampleApp.Domain"))
                .ToArray();

            Assert.NotEmpty(types);
            Assert.All(types, type => Assert.True(type.IsSealed || type.IsAbstract, $"{type.FullName} must be sealed or abstract."));
        }
    }
}
