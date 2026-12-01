using System.Reflection;
using System.Runtime.Versioning;

namespace ArchitectureGuardrails.Tests;

public sealed class LibraryArchitectureTests
{
    /// <summary>Public key tokens of .NET shared-framework assemblies.</summary>
    private static readonly string[] FrameworkPublicKeyTokens = ["b03f5f7f11d50a3a", "cc7b13ffcd2ddd51"];

    /// <remarks>Name prefixes alone would accept a third-party "System.*" assembly; tokens and versions narrow that down.
    /// Verify.ps1 additionally rejects any package dependency in the packed nuspec.</remarks>
    [Fact]
    [ArchitectureTestFor(typeof(ReflectionMetadata))]
    public void LibraryDependsOnlyOnSharedFrameworkAssemblies()
    {
        var library = typeof(ReflectionMetadata).Assembly;
        var targetVersion = new FrameworkName(library.GetCustomAttribute<TargetFrameworkAttribute>()!.FrameworkName).Version;
        var references = library.GetReferencedAssemblies();

        Assert.NotEmpty(references);
        var violations = references
            .Where(reference => !FrameworkPublicKeyTokens.Contains(Convert.ToHexStringLower(reference.GetPublicKeyToken() ?? []))
                || reference.Version is null || reference.Version.Major > targetVersion.Major)
            .Select(reference => reference.FullName)
            .ToArray();
        Assert.True(violations.Length == 0, $"The library must reference only .NET shared-framework assemblies: {string.Join(", ", violations)}");
    }
}
