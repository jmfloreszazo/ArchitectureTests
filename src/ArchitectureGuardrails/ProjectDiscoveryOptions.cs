using System.Collections.ObjectModel;
using System.Reflection;

namespace ArchitectureGuardrails;

/// <summary>Settings for <see cref="ProjectDiscovery"/>.</summary>
public sealed record ProjectDiscoveryOptions
{
    /// <summary>Gets the directory names skipped by default: .git, .vs, bin, obj, artifacts, TestResults and node_modules.</summary>
    public static IReadOnlyList<string> DefaultExcludedDirectoryNames { get; } =
        [".git", ".vs", "bin", "obj", "artifacts", "TestResults", "node_modules"];

    /// <summary>Gets the build configuration whose outputs are inventoried, for example <c>Release</c>.</summary>
    public required string Configuration { get; init; }

    /// <summary>Gets additional global MSBuild properties, for example <c>TargetFramework</c> for multi-targeted projects.</summary>
    public IReadOnlyDictionary<string, string> Properties { get; init; } = ReadOnlyDictionary<string, string>.Empty;

    /// <summary>Gets directory names (case-insensitive) that are not searched for projects.</summary>
    public IReadOnlyCollection<string> ExcludedDirectoryNames { get; init; } = DefaultExcludedDirectoryNames;

    /// <summary>Gets the dotnet executable. When null: DOTNET_HOST_PATH, the current dotnet host, DOTNET_ROOT, then <c>dotnet</c> on PATH.</summary>
    public string? DotNetPath { get; init; }

    /// <summary>Gets the maximum time allowed to evaluate one project.</summary>
    public TimeSpan EvaluationTimeout { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>Gets how many projects are evaluated concurrently.</summary>
    public int MaxDegreeOfParallelism { get; init; } = Math.Clamp(Environment.ProcessorCount, 1, 4);

    /// <summary>Creates options that use the build configuration recorded in an SDK-built (test) assembly.</summary>
    /// <exception cref="InvalidOperationException">The assembly has no <see cref="AssemblyConfigurationAttribute"/>.</exception>
    public static ProjectDiscoveryOptions ForAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        var configuration = assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration;
        if (string.IsNullOrWhiteSpace(configuration))
        {
            throw new InvalidOperationException($"{assembly.GetName().Name} has no AssemblyConfigurationAttribute. Set ProjectDiscoveryOptions.Configuration explicitly.");
        }

        return new() { Configuration = configuration };
    }
}
