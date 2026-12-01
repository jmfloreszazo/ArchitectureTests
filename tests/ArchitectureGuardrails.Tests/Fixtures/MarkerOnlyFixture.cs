using SampleApp.Domain;

namespace ArchitectureGuardrails.Tests.Fixtures;

public sealed class MarkerOnlyFixture
{
    [ArchitectureTestFor(typeof(OrderEntity))]
    public static void MarkedHelperWithoutFactOrTheory()
    {
    }
}
