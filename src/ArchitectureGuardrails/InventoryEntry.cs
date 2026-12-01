namespace ArchitectureGuardrails;

/// <summary>One project's registration status in an architecture-test inventory.</summary>
/// <param name="Project">The evaluated non-test project.</param>
/// <param name="TestCount">Distinct registered methods accepted by the caller's test-framework predicate.</param>
public sealed record InventoryEntry(EvaluatedProject Project, int TestCount)
{
    /// <summary>Gets whether at least one registered test method exists. Registration is not correctness.</summary>
    public bool IsCovered => TestCount > 0;

    /// <summary>Returns the GREEN/RED report line, including warning guidance for an uncovered project.</summary>
    public override string ToString() =>
        $"{(IsCovered ? "GREEN" : "RED")} {Project.ProjectPath} [{Project.AssemblyName}]: {TestCount} architecture test methods"
        + (IsCovered ? "" : " — WARNING: add [ArchitectureTestFor(typeof(YourType))] to a real test method.");
}
