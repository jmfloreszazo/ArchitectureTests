using SampleApp.Infrastructure;

namespace ArchitectureGuardrails.Tests.Fixtures;

internal sealed class ViolatingEntity
{
    public InMemoryOrderRepository Repository { get; } = new();
}
