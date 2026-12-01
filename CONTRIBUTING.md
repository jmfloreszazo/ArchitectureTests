# Contributing

Thank you for helping make architecture guardrails dependable. Please follow the [code of conduct](CODE_OF_CONDUCT.md). If you use an AI coding agent, point it at [AGENTS.md](AGENTS.md).

## Development

Install the [.NET 10 and .NET 11 SDKs](https://dotnet.microsoft.com/download) and PowerShell 7 for the full validation matrix. Fork the repository (`jmfloreszazo/ArchitectureTests`; see the [README status](README.md#status)) to your own GitHub account, clone your fork and create a feature branch. No write access to upstream is required.

```powershell
gh repo fork jmfloreszazo/ArchitectureTests --clone
cd ArchitectureTests
git switch -c feat/my-rule
```

Then run:

```powershell
pwsh .\tools\Verify.ps1 -Framework net10.0
pwsh .\tools\Test-Mutations.ps1 -Framework net10.0
# With the .NET 11 SDK installed:
pwsh .\tools\Verify.ps1 -Framework net11.0
pwsh .\tools\Test-Mutations.ps1 -Framework net11.0
```

The synthetic application and tests target the selected framework (.NET 10 by default). The `ArchitectureGuardrails` package stays at net10.0 and is consumed from both frameworks. CI covers .NET 10 and .NET 11 on Windows and Linux. `global.json` permits stable newer SDKs; the CI matrix selects the SDK explicitly. Restore uses only the sources and package families in `nuget.config`; CI restores in locked mode.

The package version lives only in the library project's `<Version>`; release builds override it. Do not publish externally as part of routine validation.

## Design standards

- One type per file, including test fixtures. File names match type names.
- English identifiers, comments, diagnostics and documentation.
- Prefer direct, readable assertions in consumer tests. Keep the public library limited to BCL-based `ReflectionMetadata`, `ProjectDiscovery`, inventory primitives and the registration marker.
- Do not introduce a fluent rule engine, a custom test framework or an IL parser.
- Use explicit validation and deterministic failure messages. Preserve public API compatibility and document any breaking change; package validation runs on every build.
- Use the BCL. The package and sample have zero runtime package dependencies. Development/test dependencies are limited to Microsoft tooling and xUnit v3 on Microsoft.Testing.Platform; inspect transitive dependencies and licenses too, and regenerate both lock files when versions change ([dependency policy](docs/dependency-policy.md)).
- Do not add DI containers, repositories, mediator layers or abstractions without a concrete need.
- Examples must explain what they check and what they cannot detect. Update the repository README, the [package README](src/ArchitectureGuardrails/README.md) and consumer-integration guidance when behavior changes.
- Nullable analysis, recommended .NET analyzers and warnings-as-errors stay enabled. Do not suppress warnings to conceal defects.
- Analysis failures must not turn into successful architecture checks. Treat empty selections explicitly.
- Inventory registration requires an actual recognized test method and `ArchitectureTestFor`, not the marker alone. Keep uncovered projects RED; default warnings and opt-in `EnforceCoverage` in `testsettings.json` must remain distinct from rule-test outcomes. GREEN is not a coverage or correctness guarantee.

## Writing an example rule

Write the rule as a violation function (`Type -> string?`) plus a selection, as in [ArchitectureExamples.cs](tests/ArchitectureGuardrails.Tests/ArchitectureExamples.cs). Test the function against the sample (no violations), a valid case and a deliberate violation (exact message). Add a compile-valid controlled mutation for the rule to [mutations.json](tools/mutations.json).

## Pull requests

1. Open an issue describing the architectural rule or analysis gap and a minimal synthetic reproduction (the issue templates ask for this).
2. Add a failing regression test before changing behavior. Cover a real violation, a valid case and relevant boundaries.
3. Keep changes focused. Run verification and the mutation checks, update the documentation and describe limitations. The mutation script changes source in an isolated temporary copy; selected mutations do not establish an exhaustive mutation score or a correctness guarantee.
4. Explain reflection coverage and any recursion or performance implications.
5. Push your branch to your fork and open a pull request targeting upstream `main`. Fill in the pull-request template: problem, solution, test evidence and compatibility impact.
6. Use a Conventional Commit PR title such as `fix: ...`, `feat: ...` or `docs: ...`; the squash-merge history drives automatic SemVer releases. Explicitly identify breaking changes: `!` or `BREAKING CHANGE:` bumps the **major** version, even before 1.0 ([version policy](docs/publishing.md#version-policy-and-package-validation)).
7. Maintainers squash-merge after the required checks succeed. External NuGet publication is a separate trusted post-merge workflow; a local merge is not evidence of a published release.

The intended `main` protection forbids direct pushes, force pushes and deletion and requires PRs plus the `CI / quality-gate` and `PR title / pr-title` checks. The solo-maintainer setup does not require a second person's approval, because GitHub does not allow authors to approve their own PRs. External contributions still need a maintainer to merge them.

Fork PR workflows run with read-only permissions and no secrets. Do not add workflows that run untrusted PR code with privileged tokens. Publication belongs to the trusted post-merge release path; contributors do not need a NuGet account, publishing token or OIDC permissions.

AI-assisted contributions are welcome. Contributors remain responsible for understanding, testing and reviewing the code. Do not submit customer code, personal data, credentials or content you cannot license under MIT. Describe significant AI assistance and independently verify assumptions; generated tests alone are not proof of correctness.

By contributing you agree that your contribution is licensed under the project's MIT license. No CLA is required.
