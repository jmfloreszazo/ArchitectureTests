using SampleApp.Application;

namespace ArchitectureGuardrails.Tests.Fixtures;

internal interface IConstrainedProbe<T> where T : IComparable<T>
{
    void Read<TRepository>() where TRepository : IOrderRepository;
}
