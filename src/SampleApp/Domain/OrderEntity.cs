namespace SampleApp.Domain;

public sealed class OrderEntity(Guid id, string description) : Entity(id)
{
    public string Description { get; } = description;
}
