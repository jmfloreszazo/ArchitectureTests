using SampleApp.Domain;

namespace SampleApp.Application;

public interface IOrderRepository
{
    OrderEntity? Find(Guid id);
}
