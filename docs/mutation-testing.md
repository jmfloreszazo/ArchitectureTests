# Controlled architectural mutations

These examples use a small, dependency-free mutation runner rather than installing a general mutation-testing product. It deliberately changes synthetic application code so an architecture rule should fail, then checks that it does.

```powershell
pwsh ./tools/Test-Mutations.ps1 -Framework net10.0
pwsh ./tools/Test-Mutations.ps1 -Framework net11.0
```

## Coverage

[mutations.json](../tools/mutations.json) holds one mutation per rule in `ArchitectureExamples`:

| Mutation | Rule expected to fail |
| --- | --- |
| `domain-class-loses-entity-suffix` | `DomainClassesHaveEntityNames` |
| `repository-outside-infrastructure` | `RepositoriesResideInInfrastructure` |
| `entity-loses-base-class` | `ConcreteEntitiesInheritEntity` |
| `repository-loses-contract` | `ConcreteRepositoriesImplementTheApplicationContract` |
| `application-references-test-framework` | `SampleAssemblyDoesNotReferenceTestFrameworks` |
| `domain-signature-references-infrastructure` | `DomainSignaturesDoNotDependOnOuterLayers` |

`application-references-test-framework` edits both `SampleApp.csproj` (a package reference) and code that uses it, because the compiler only keeps assembly references that code actually uses.

## How it works

1. Copy source/configuration into a unique temporary directory, excluding Git metadata, IDE folders and build artifacts. The working tree is never mutated.
2. Restore, build and run the selected architecture test class as a passing baseline.
3. Apply one controlled mutation, which may change several files, each with an exact single source match.
4. Require a successful build (restoring if a project file changed). A compiler error is an invalid experiment, **not a killed mutant**.
5. Run the compiled test executable in xUnit's direct-runner mode with an XML result file. Exit code 1 plus an XML failure for the expected architecture test means the mutant was killed. Exit code 0 means the mutant survived; missing reports, a different failure or other exit codes are invalid experiments. Normal verification uses `dotnet test` with Microsoft.Testing.Platform; direct execution has different arguments and exit codes.
6. Restore the exact original bytes between experiments. Rebuild and rerun the restored baseline at the end.
7. Write results under `artifacts/mutations/` (kept as a CI artifact) and delete the temporary copy in a `finally` block. Surviving mutations fail the command.

The suite is scoped to architectural violations, not arbitrary C# syntax mutations. Read the manifest alongside the rules: removing or weakening a relevant assertion should allow its violation to survive. Keep the manifest and runner under review too. When you add a rule to `ArchitectureExamples`, add a compile-valid mutation for it.

## What this does not guarantee

A killed controlled mutant means the selected test class rejected that synthetic violation. It is not a global mutation score, not line coverage and not proof that tests can never break. It does not measure every possible change to the library or application, and rules outside `ArchitectureExamples` (such as the library's own dependency rule) are covered by regular tests, not by mutations. Baseline failures, compile failures and runner crashes are reported separately rather than counted as successes.

Full mutation testing (for example, with a specialized tool) is a separate decision: it would add tooling outside the current Microsoft/xUnit dependency restriction. For now, violation-function regression tests plus these controlled experiments keep the project small and make important failure modes executable.
