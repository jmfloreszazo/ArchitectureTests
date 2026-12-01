namespace SampleApp.Domain;

public abstract class Entity(Guid id)
{
    public Guid Id { get; } = id;
}
