# ArchitectureGuardrails

Small, BCL-only helpers for writing **explicit architecture tests** in .NET: segment-aware namespace matching, signature dependency inspection, MSBuild project discovery and an inventory that shows which projects have architecture tests registered.

It is not a fluent rule engine, a test framework or an IL scanner. Your rules stay ordinary tests in your own test project, written with the test framework you already use. The package targets `net10.0` (consumable from .NET 10 and .NET 11) and has **zero runtime package dependencies**.

## Write a rule

```csharp
using ArchitectureGuardrails;
using Xunit;

public sealed class DomainRules
{
    [Fact]
    [ArchitectureTestFor(typeof(OrderEntity))]
    public void DomainSignaturesDoNotDependOnInfrastructure()
    {
        var domainTypes = typeof(OrderEntity).Assembly.GetTypes()
            .Where(type => ReflectionMetadata.IsInNamespace(type.Namespace, "MyApp.Domain"))
            .ToArray();
        Assert.NotEmpty(domainTypes); // a namespace typo must not pass silently

        var violations = domainTypes
            .SelectMany(type => ReflectionMetadata.SignatureDependencies(type)
                .Where(dependency => ReflectionMetadata.IsInNamespace(dependency.Namespace, "MyApp.Infrastructure"))
                .Select(dependency => $"{type.FullName} -> {dependency.FullName}"))
            .ToArray();
        Assert.True(violations.Length == 0, string.Join(Environment.NewLine, violations));
    }
}
```

- `ReflectionMetadata.IsInNamespace` treats `MyApp.DomainExtra` as *not* inside `MyApp.Domain`.
- `ReflectionMetadata.SignatureDependencies` reads base types, interfaces, fields, properties, events, constructor and method signatures and generic constraints. It does **not** read method bodies.
- `[ArchitectureTestFor(typeof(T))]` registers the test for the assembly that contains `T`.

## Inventory: which projects have architecture tests?

```csharp
using System.Reflection;
using ArchitectureGuardrails;
using Xunit;

public sealed class ArchitectureInventoryTests
{
    [Fact]
    public async Task EveryProjectHasArchitectureTests()
    {
        var testAssembly = typeof(ArchitectureInventoryTests).Assembly;
        var root = ProjectDiscovery.FindRepositoryRoot(AppContext.BaseDirectory, "MyApp.slnx");
        var projects = await ProjectDiscovery.DiscoverAsync(root,
            ProjectDiscoveryOptions.ForAssembly(testAssembly), TestContext.Current.CancellationToken);

        var report = ArchitectureInventory.CreateReport(projects, testAssembly.GetTypes(), IsXunitTest);
        foreach (var entry in report.Uncovered)
        {
            TestContext.Current.AddWarning(entry.ToString()); // visible even when the test passes
        }

        var settings = InventorySettings.Load(Path.Combine(AppContext.BaseDirectory, "testsettings.json"));
        ArchitectureInventory.Enforce(report, settings);
    }

    private static bool IsXunitTest(MethodInfo method) =>
        method.GetCustomAttributes<FactAttribute>().Any(fact => fact.Skip is null && !fact.Explicit);
}
```

Copy `testsettings.json` to the test output (`CopyToOutputDirectory=PreserveNewest`). Uncovered projects are warnings by default; opt into failure with:

```json
{ "EnforceCoverage": true }
```

`ProjectDiscovery` runs `dotnet msbuild -getProperty` for each non-test `.csproj` (it does not build), so build the solution before running tests. For multi-targeted projects, pass `TargetFramework` through `ProjectDiscoveryOptions.Properties`.

## What a green result does not mean

- Method bodies, general attributes, reflection strings and dynamic loading are not analyzed.
- A GREEN inventory entry means a test is *registered*, not that it passed or that all necessary rules exist.
- Only load trusted assemblies and evaluate trusted repositories in the test process.

Full documentation, design notes and examples: <https://github.com/jmfloreszazo/ArchitectureTests>
