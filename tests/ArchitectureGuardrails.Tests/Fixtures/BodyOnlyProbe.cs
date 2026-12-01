using SampleApp.Infrastructure;

namespace ArchitectureGuardrails.Tests.Fixtures;

internal static class BodyOnlyProbe
{
    public static object Create() => new InMemoryOrderRepository();
}
