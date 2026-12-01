# Minimal package, explicit architecture rules

## Structure

- `src/ArchitectureGuardrails`: the MIT `ArchitectureGuardrails` NuGet library, targeting net10.0 with zero runtime package dependencies. Its public surface is `ReflectionMetadata`, `ProjectDiscovery` (with `ProjectDiscoveryOptions`), the inventory types and `ArchitectureTestForAttribute`. The package has its own [README](../src/ArchitectureGuardrails/README.md).
- `src/SampleApp`: synthetic application types in Domain, Application and Infrastructure namespaces.
- `tests/ArchitectureGuardrails.Tests`: explicit xUnit v3 rules, deliberate violations and the repository's own inventory test on Microsoft.Testing.Platform.
- `tools/Verify.ps1`: restore, build, tests, formatting, dependency policy, packing and an isolated NuGet consumer.
- `tools/Test-Mutations.ps1` and `tools/mutations.json`: controlled architectural source mutations in an isolated temporary copy.

The package is consumable from .NET 10 and .NET 11. It does not supply a fluent rules language, custom testing framework or IL decoder. Rules remain ordinary tests owned by the consuming application, rather than hidden policy inside the library. All handwritten types live in separate files. No customer implementation is included. Release status: see the [README](../README.md#status).

## Checks

The example rules check entity names, repository namespaces, base classes, interfaces, unwanted test-framework assembly references and domain signatures that mention outer-layer types. Every selection must be non-empty: a namespace typo must not silently pass.

Each rule is written as a *violation function* (`Type -> string?`) plus a selection. The rule test applies the function to the sample application and expects no violations; a regression test applies the same function to a deliberate violation and expects the exact message. Weakening the function therefore fails its regression test, not only the [controlled mutations](mutation-testing.md).

`ReflectionMetadata.IsInNamespace` respects segment boundaries and ordinal case: `SampleApp.DomainExtra` is not a child of `SampleApp.Domain`.

`ReflectionMetadata.SignatureDependencies` inspects one type's member signatures, inheritance/interfaces and generic constraints. It unwraps nested generics, arrays and by-reference types, with cycle protection for recursive constraints, and returns a read-only set.

`ReflectionMetadata.IsCompilerGenerated` identifies closures, async/iterator state machines and anonymous types (and types nested in them). Exclude them from naming and inheritance selections; otherwise the first lambda in a namespace breaks a naming rule.

## Inventory integration

Public inventory APIs in namespace `ArchitectureGuardrails`:

- `ArchitectureTestForAttribute`, used as `[ArchitectureTestFor(typeof(OrderEntity))]` on an actual architecture-test method.
- `ProjectDiscovery.FindRepositoryRoot(string startDirectory, params string[] markers)`: the nearest ancestor containing every marker file or directory.
- `ProjectDiscovery.DiscoverAsync(string root, ProjectDiscoveryOptions options, CancellationToken)`: evaluates every non-test `.csproj` below the root and returns `EvaluatedProject(ProjectPath, AssemblyName, TargetPath)` entries ordered by path.
- `ProjectDiscoveryOptions`: `Configuration` (required; `ForAssembly(testAssembly)` reads it from the SDK-generated `AssemblyConfigurationAttribute`), extra global MSBuild `Properties`, `ExcludedDirectoryNames`, `DotNetPath`, `EvaluationTimeout` and `MaxDegreeOfParallelism`.
- `ArchitectureInventory.CountTests(EvaluatedProject, IEnumerable<Type>, Func<MethodInfo, bool>)`: the registered method count for one project.
- `ArchitectureInventory.CreateReport(IEnumerable<EvaluatedProject>, IEnumerable<Type>, Func<MethodInfo, bool>)`: an `InventoryReport` with `Entries`, `Uncovered`, `IsFullyCovered` and a GREEN/RED `ToString()`. Each output assembly is read once.
- `ArchitectureInventory.Enforce(InventoryReport, InventorySettings)`: throws for uncovered projects only in strict mode.
- `InventorySettings(bool EnforceCoverage = false)`, with `Parse(string json)` and `Load(string path)`.

### Discovery

`DiscoverAsync` runs `dotnet msbuild <project> -getProperty:IsTestProject,AssemblyName,TargetPath -property:Configuration=<configuration>` for each project, in parallel, from the repository root (so `global.json` selects the SDK). It skips `.git`, `.vs`, `bin`, `obj`, `artifacts`, `TestResults`, `node_modules` and reparse points. Projects whose evaluated `IsTestProject` is `true` are excluded regardless of their name; an invalid value, a missing `AssemblyName`/`TargetPath`, a failed evaluation or a timeout is an error, never an empty result.

- Pass the same configuration and properties that built the solution: `TargetPath` must point to the outputs that tests will count. This repository passes `ValidationTargetFramework`; a multi-targeted project needs `TargetFramework`.
- The `dotnet` executable is `DotNetPath`, else `DOTNET_HOST_PATH`, else the current process when it is the dotnet host, else `DOTNET_ROOT`, else `dotnet` on `PATH`.
- Evaluation runs project logic. Only discover trusted repositories.

### Test-framework predicate

Pass the test assembly's types and a predicate that recognizes runnable tests. For xUnit v3, use `method.GetCustomAttributes<FactAttribute>().Any(attribute => attribute.Skip is null && !attribute.Explicit)`; `TheoryAttribute` derives from `FactAttribute`. This requires `System.Reflection` and `Xunit` in the consumer, not a package dependency on xUnit. Recognition is not evidence that a test was executed or passed.

Public test classes, including public nested classes, are scanned; abstract and open generic classes are not. A test inherited from an abstract base counts once per concrete derived class, matching how the test framework runs it.

### GREEN, RED and enforcement

A non-test project is **GREEN** with at least one registered actual test for its built assembly, and **RED** otherwise. The marker alone does not count. Matching uses the evaluated assembly name and the output PE module's MVID against the marker type's assembly, including copied build outputs. A missing output DLL is uncovered. Counts describe methods, not theory rows, line coverage or completeness of architectural constraints.

Uncovered projects produce warnings by default. Report them where people will see them even when the test passes: with xUnit v3, `TestContext.Current.AddWarning(entry.ToString())` for each `report.Uncovered` entry. Load a consumer `testsettings.json` to opt into strict mode:

```json
{
  "EnforceCoverage": true
}
```

Strict mode throws `InvalidOperationException` for uncovered projects. An empty inventory or null entries are errors independently of strict mode; malformed settings, unknown or duplicate keys and non-boolean values are rejected. Merely installing the package or adding a settings file does not wire the inventory into a test runner.

The repository's own inventory test also writes `architecture-inventory.txt` to the test output; `Verify.ps1` prints it and adds it to the GitHub job summary, and CI keeps it as an artifact. A GREEN inventory does not excuse a failing rule or prove that all necessary rules exist.

## What a green test does not mean

- Method bodies are **not inspected** by `SignatureDependencies`: constructor calls, local variables, static method calls and dependencies inside async/iterator bodies are not covered.
- `SignatureDependencies(type)` does not include the type's nested types. Assembly-wide selections such as `Assembly.GetTypes()` do return nested types, **and also compiler-generated ones** (closures, async/iterator state machines). Their fields can incidentally reveal some body-level dependencies, so a domain rule may flag a captured or hoisted local. That detection depends on compiler lowering; treat it as a bonus, never as body coverage.
- General attributes and their arguments are not inspected as dependency edges. Reading the dedicated inventory marker does not extend signature-dependency coverage to arbitrary attributes.
- There is no transitive dependency traversal, dataflow analysis, reflection-string interpretation or dynamic-code analysis.
- `GetReferencedAssemblies` sees assembly-level references, not which namespace or type uses them, and only references the compiler kept because code uses them. Because the sample layers share an assembly, it cannot enforce boundaries between those layers.
- A signature reference does not prove the code path runs; absence of a signature reference does not prove absence of a runtime dependency.

`MethodBodyDependenciesAreOutsideThisExamplesScope`, `NestedTypesAreNotPartOfTheOwnerSignature` and `CompilerGeneratedTypesCanIncidentallyExposeBodyDependencies` document these edges as tests. Do not describe these examples as a complete replacement for NetArchTest or another static analyzer. If method-body dependencies are a requirement, use an appropriate analyzer or redesign the boundary into separately referenced assemblies.

Run tests on ordinary build outputs with metadata available, not trimmed, single-file or NativeAOT artifacts. Only load trusted assemblies in the test process.

## .NET practices and governance

The sample and tests target .NET 10 or .NET 11 through `ValidationTargetFramework` (.NET 10 by default); the package stays net10.0 in both validation runs. Nullable analysis, recommended SDK analyzers, deterministic builds, warnings-as-errors and NuGet package validation are enabled. No third-party analyzers, mocks or assertion libraries are permitted beyond the documented xUnit test-tooling exception.

Controlled mutations exercise every rule in `ArchitectureExamples` using source changes in an isolated temporary copy. They do not establish an exhaustive mutation score, complete fault detection or a guarantee of correctness. See [mutation checks](mutation-testing.md).

Review the rules as carefully as application code. Important agreed architectural constraints should be mandatory CI checks; this library itself is not mandatory. Protect `main` so an agent deleting a failing test cannot bypass the architectural decision. These are focused checks, not a security sandbox or proof of correct generated code.
