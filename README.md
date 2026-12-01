# ArchitectureGuardrails

[![CI](https://github.com/jmfloreszazo/ArchitectureTests/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/jmfloreszazo/ArchitectureTests/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/ArchitectureGuardrails?logo=nuget&label=NuGet)](https://www.nuget.org/packages/ArchitectureGuardrails/)
[![NuGet downloads](https://img.shields.io/nuget/dt/ArchitectureGuardrails?logo=nuget&label=downloads)](https://www.nuget.org/packages/ArchitectureGuardrails/)
[![.NET](https://img.shields.io/badge/.NET-10%20%7C%2011-512BD4?logo=dotnet)](https://dotnet.microsoft.com/download)
[![License](https://img.shields.io/github/license/jmfloreszazo/ArchitectureTests)](LICENSE)
<br>
[![GitHub Repo stars](https://img.shields.io/github/stars/jmfloreszazo/ArchitectureTests?style=flat&logo=github)](https://github.com/jmfloreszazo/ArchitectureTests/stargazers)
[![GitHub contributors](https://img.shields.io/github/contributors/jmfloreszazo/ArchitectureTests)](https://github.com/jmfloreszazo/ArchitectureTests/graphs/contributors)
[![GitHub last commit](https://img.shields.io/github/last-commit/jmfloreszazo/ArchitectureTests)](https://github.com/jmfloreszazo/ArchitectureTests/commits/main)
[![GitHub commit activity](https://img.shields.io/github/commit-activity/m/jmfloreszazo/ArchitectureTests)](https://github.com/jmfloreszazo/ArchitectureTests/graphs/commit-activity)
[![Open issues](https://img.shields.io/github/issues/jmfloreszazo/ArchitectureTests)](https://github.com/jmfloreszazo/ArchitectureTests/issues)

**Simple architecture guardrails for agentic AI-assisted .NET development.**

`ArchitectureGuardrails` is a small MIT NuGet library with BCL-only reflection helpers, MSBuild project discovery and an architecture-test inventory. Architectural rules stay explicit tests in your own test project; the library only supplies the primitives. It targets **net10.0**, is consumable from .NET 10 and .NET 11, and has **zero runtime package dependencies**. It is not a fluent rule engine, a test framework or an IL scanner.

## Status

This is the single source of truth for release status; other documents link here.

- **Latest release:** [`ArchitectureGuardrails` 0.1.0 on NuGet](https://www.nuget.org/packages/ArchitectureGuardrails/) ([GitHub release](https://github.com/jmfloreszazo/ArchitectureTests/releases/tag/v0.1.0)). Releases are versioned automatically from Conventional Commit titles after merge and published through NuGet trusted publishing ([release guide](docs/publishing.md)). The `<Version>` in the library project is only a local fallback.
- **Repository:** public, with protected `main`, squash merges and private vulnerability reporting.
- **Validated:** CI on Windows and Linux with .NET 10 and .NET 11 (build, tests, formatting, dependency policy, NuGet consumer and controlled mutations), before every merge and again on the exact package before publication.

## Quick start

Add the package to your test project:

```powershell
dotnet add .\tests\MyApp.ArchitectureTests package ArchitectureGuardrails
```

To try unreleased changes, pack a local feed with `dotnet pack .\src\ArchitectureGuardrails\ArchitectureGuardrails.csproj -c Release -o .\artifacts\packages` and add `--prerelease --source <path to artifacts\packages>`.

The package does not bring a test framework with it; use the one your test project already has. A first rule with xUnit v3:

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

For naming or inheritance rules over `Assembly.GetTypes()`, skip compiler-generated types with `ReflectionMetadata.IsCompilerGenerated(type)`; otherwise the first lambda in a namespace breaks the rule. See [the examples](tests/ArchitectureGuardrails.Tests/ArchitectureExamples.cs): each rule is a violation function applied both to the sample application and to deliberate violations, so a weakened rule fails its own regression test.

## Inventory: which projects have architecture tests?

`ProjectDiscovery` finds every non-test `.csproj` under your repository root and evaluates its `AssemblyName` and `TargetPath` with `dotnet msbuild` (it does not build). `ArchitectureInventory` then marks each project:

- **GREEN** when at least one real test method carries `[ArchitectureTestFor(typeof(SomeTypeInThatAssembly))]` and matches the built output (assembly name and module MVID).
- **RED** otherwise. A marker on an ordinary method does not count, and a missing build output is uncovered.

```csharp
var testAssembly = typeof(ArchitectureInventoryTests).Assembly;
var root = ProjectDiscovery.FindRepositoryRoot(AppContext.BaseDirectory, "MyApp.slnx");
var projects = await ProjectDiscovery.DiscoverAsync(root,
    ProjectDiscoveryOptions.ForAssembly(testAssembly), TestContext.Current.CancellationToken);

var report = ArchitectureInventory.CreateReport(projects, testAssembly.GetTypes(), IsXunitTest);
foreach (var entry in report.Uncovered)
{
    TestContext.Current.AddWarning(entry.ToString()); // visible even when the test passes
}

ArchitectureInventory.Enforce(report, InventorySettings.Load(Path.Combine(AppContext.BaseDirectory, "testsettings.json")));
```

RED projects are **warnings by default**. Opt into failure with a `testsettings.json` copied to the test output:

```json
{
  "EnforceCoverage": true
}
```

**GREEN means registration, not correctness**: it does not prove the registered tests pass, that all necessary rules exist or that every code path is covered. Full integration details: [inventory integration](docs/architecture.md#inventory-integration).

## What the checks can and cannot see

They can check namespaces and naming conventions, inheritance and interface implementation, dependencies exposed through type/member signatures, and assembly references where the boundary is a separate assembly.

**Signature inspection does not read method bodies.** Calls, local variables, async/iterator bodies, reflection strings and dynamic loading are outside its scope. Assembly-reference checks are coarse-grained and cannot distinguish namespaces inside one assembly. These tests do not replace a full dependency analyzer. See [design and limitations](docs/architecture.md).

## Why this exists

An agent's change can compile and pass behavior tests while crossing an architectural boundary. Prompts explain intentions; executable checks provide repeatable feedback. These tests are one additional guardrail alongside CI and human review, not a security boundary or a guarantee of correct generated code.

Concern about NetArchTest's prolonged inactivity prompted an exploration of alternatives. The design packages only reusable reflection, discovery and inventory primitives; direct assertions still express the application's decisions. This is not a fork or a drop-in replacement, and release frequency alone does not prove abandonment. Important agreed architectural constraints should have mandatory CI checks, but using this particular library is not mandatory.

## Develop and verify

Install PowerShell 7 and the .NET SDK for the framework you want to test:

```powershell
pwsh .\tools\Verify.ps1 -Framework net10.0
pwsh .\tools\Verify.ps1 -Framework net11.0
pwsh .\tools\Test-Mutations.ps1 -Framework net10.0
```

`Verify.ps1` restores (locked mode in CI), builds with warnings as errors, runs xUnit v3 on Microsoft.Testing.Platform, checks formatting and the dependency policy, packs the library and runs an isolated NuGet consumer. The sample application and tests target the selected framework; the library stays net10.0. `Test-Mutations.ps1` applies [controlled architectural mutations](docs/mutation-testing.md) in a temporary copy, never in your working tree.

To run only the tests: `dotnet test --project .\tests\ArchitectureGuardrails.Tests -c Release`.

## Contribute

**Fork → branch → pull request → CI → merge.** Fork PR validation uses read-only permissions; contributors need no upstream write access or publishing credentials.

- [Contribution guide](CONTRIBUTING.md) and [code of conduct](CODE_OF_CONDUCT.md)
- [Instructions for AI coding agents](AGENTS.md)
- [GitHub setup, releases and main protection](docs/publishing.md)
- [Design and limitations](docs/architecture.md)
- [Dependency policy](docs/dependency-policy.md)
- [Controlled mutation checks](docs/mutation-testing.md)
- [Security policy](SECURITY.md)

## License

[MIT](LICENSE), copyright 2026 jmfloreszazo. Development/test dependencies are limited to Microsoft tooling and xUnit v3 on Microsoft.Testing.Platform. xUnit is an explicitly permitted Apache-2.0 test-tooling exception; it is not MIT. No other third-party dependencies are permitted.
