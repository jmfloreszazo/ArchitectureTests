namespace ArchitectureGuardrails;

/// <summary>Associates a test method with the assembly containing a marker type.</summary>
/// <param name="markerType">A type from the assembly whose architecture is tested.</param>
/// <remarks>This marker does not turn a helper into a test; inventory callers supply a framework predicate.</remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
public sealed class ArchitectureTestForAttribute(Type markerType) : Attribute
{
    /// <summary>Gets the type identifying the assembly under test.</summary>
    public Type MarkerType { get; } = markerType ?? throw new ArgumentNullException(nameof(markerType));
}
