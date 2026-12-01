using SampleApp.Infrastructure;

namespace ArchitectureGuardrails.Tests.Fixtures;

/// <summary>The dependency lives in a nested type, which is not part of the owner's signatures.</summary>
internal static class NestedTypeProbe
{
    internal static class Holder
    {
        public static InMemoryOrderRepository Create() => new();
    }
}
