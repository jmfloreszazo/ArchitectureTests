using SampleApp.Domain;

namespace SampleApp.Application;

public sealed class OrderService(IOrderRepository repository)
{
    public OrderEntity? Find(Guid id) => repository.Find(id);
}
