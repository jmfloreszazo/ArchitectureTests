using SampleApp.Infrastructure;

namespace ArchitectureGuardrails.Tests.Fixtures;

/// <summary>The captured local is lowered into a compiler-generated closure field, not into this type's signatures.</summary>
internal static class ClosureProbe
{
    public static Func<object> Capture()
    {
        var repository = new InMemoryOrderRepository();
        return () => repository;
    }
}
