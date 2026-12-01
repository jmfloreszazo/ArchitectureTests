# Instructions for AI coding agents

This repository builds architecture guardrails for agent-assisted development, so it holds itself to them. Human contributors follow [CONTRIBUTING.md](CONTRIBUTING.md); everything there applies to you too.

## Layout

- `src/ArchitectureGuardrails`: the NuGet library (net10.0, BCL only, zero package dependencies).
- `src/SampleApp`: synthetic Domain/Application/Infrastructure code that the example rules check.
- `tests/ArchitectureGuardrails.Tests`: xUnit v3 rules, deliberate violations (`Fixtures/`) and the inventory test.
- `tools/`: `Verify.ps1` (full validation), `Test-Mutations.ps1` + `mutations.json` (controlled mutations), release scripts.

## Before you say a change is done

Run, and report the real result:

```powershell
pwsh ./tools/Verify.ps1 -Framework net10.0
pwsh ./tools/Test-Mutations.ps1 -Framework net10.0
```

Use `-Framework net11.0` as well when the .NET 11 SDK is available. If you could not run something, say so.

## Hard rules

- Never delete, skip, weaken or mark `Explicit` an architecture rule or its regression test to make a build pass. A failing rule is a finding; report it.
- Never edit `tools/mutations.json`, the workflows, `nuget.config`, lock files or the dependency policy unless the task is explicitly about them.
- Never add package references to the library or the sample application. Test-only packages must stay within the families in `nuget.config`.
- Never suppress analyzer warnings or disable nullable analysis, warnings-as-errors or package validation.
- Do not add a fluent rule API, a custom test framework, an IL/method-body analyzer, DI containers or abstractions without a concrete need.
- Do not publish, push tags or run the publish workflow.

## Conventions

- One type per file; the file name matches the type name. English everywhere.
- Example rules are violation functions (`Type -> string?`) plus a selection. Add a valid case, a deliberate violation with its exact message, and a controlled mutation for every new rule.
- Empty selections, failed evaluation and missing outputs must fail or stay RED, never pass silently.
- Keep documentation honest about limits: signature inspection does not read method bodies, and GREEN inventory means registration, not correctness.
- Release status lives only in the README `Status` section; the version lives only in the library project's `<Version>`.
- Pull-request titles use Conventional Commits; `!` or `BREAKING CHANGE:` bumps the major version, even before 1.0.
