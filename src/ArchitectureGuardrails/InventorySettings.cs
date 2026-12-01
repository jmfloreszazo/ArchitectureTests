using System.Text.Json;

namespace ArchitectureGuardrails;

/// <summary>Controls whether uncovered projects fail inventory validation.</summary>
/// <param name="EnforceCoverage">When true, uncovered projects cause an exception; defaults to warning-only.</param>
public sealed record InventorySettings(bool EnforceCoverage = false)
{
    /// <summary>Loads strict JSON settings from a file and provides actionable missing-file diagnostics.</summary>
    public static InventorySettings Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        try
        {
            return Parse(File.ReadAllText(path));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException($"Cannot read testsettings.json at '{path}'. Set CopyToOutputDirectory to PreserveNewest in the test project.", exception);
        }
    }

    /// <summary>Parses an object with one optional boolean EnforceCoverage property; rejects unknown or duplicate properties.</summary>
    public static InventorySettings Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        const string help = "Invalid testsettings.json. Use an object with only the optional boolean EnforceCoverage, for example {\"EnforceCoverage\":false}.";
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException(help);
            }

            var properties = document.RootElement.EnumerateObject().ToArray();
            if (properties.Length > 1 || properties.Any(property => property.Name != "EnforceCoverage"
                || property.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False)))
            {
                throw new InvalidOperationException(help);
            }

            return new(properties.Length == 1 && properties[0].Value.GetBoolean());
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException(help, exception);
        }
    }
}
