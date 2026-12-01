namespace ArchitectureGuardrails;

/// <summary>Architecture-test registration status for a set of non-test projects.</summary>
/// <remarks>Counts describe registered methods, not execution, passing results or completeness of the rules.</remarks>
public sealed class InventoryReport
{
    internal InventoryReport(IReadOnlyList<InventoryEntry> entries)
    {
        Entries = entries;
        Uncovered = entries.Where(entry => !entry.IsCovered).ToArray();
    }

    /// <summary>Gets one entry per project, in input order.</summary>
    public IReadOnlyList<InventoryEntry> Entries { get; }

    /// <summary>Gets the entries without any registered test method.</summary>
    public IReadOnlyList<InventoryEntry> Uncovered { get; }

    /// <summary>Gets whether every project has at least one registered test method.</summary>
    public bool IsFullyCovered => Uncovered.Count == 0;

    /// <summary>Returns one GREEN/RED line per project.</summary>
    public override string ToString() => string.Join(Environment.NewLine, Entries);
}
