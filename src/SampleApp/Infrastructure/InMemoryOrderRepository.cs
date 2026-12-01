using SampleApp.Application;
using SampleApp.Domain;

namespace SampleApp.Infrastructure;

public sealed class InMemoryOrderRepository : IOrderRepository
{
    private readonly Dictionary<Guid, OrderEntity> orders = [];

    public void Add(OrderEntity order)
    {
        ArgumentNullException.ThrowIfNull(order);
        orders.Add(order.Id, order);
    }

    public OrderEntity? Find(Guid id) => orders.GetValueOrDefault(id);
}
