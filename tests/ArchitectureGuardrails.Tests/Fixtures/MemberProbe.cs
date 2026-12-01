namespace ArchitectureGuardrails.Tests.Fixtures;

internal abstract class MemberProbe : Stream
{
    protected MemberProbe(Uri endpoint)
    {
        Endpoint = endpoint;
    }

    private readonly DateOnly date = new(2026, 1, 1);

    public Uri Endpoint { get; }

    public DateOnly ReadDate() => date;

    public abstract TimeOnly this[Guid id] { get; }

    public abstract event EventHandler Changed;
}
