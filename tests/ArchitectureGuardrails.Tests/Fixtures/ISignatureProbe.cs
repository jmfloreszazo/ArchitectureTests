using SampleApp.Application;
using SampleApp.Infrastructure;

namespace ArchitectureGuardrails.Tests.Fixtures;

internal interface ISignatureProbe
{
    Dictionary<string, List<InMemoryOrderRepository[,][]>[]> Read(ref IOrderRepository repository);
}
