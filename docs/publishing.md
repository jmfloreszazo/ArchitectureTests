# Automatic GitHub and NuGet releases

ArchitectureGuardrails is a personal MIT community library: small reflection, discovery and inventory helpers for architecture tests, not a Microsoft product. nuget.org hosting is not endorsement. This repository prepares the automation; current setup status is tracked in the [README](../README.md#status).

## Repository and package identity

- Owner/repository: `jmfloreszazo/ArchitectureTests`
- NuGet package ID, assembly and namespace: `ArchitectureGuardrails`
- Description: `Small BCL-only reflection, MSBuild discovery and inventory helpers for .NET architecture tests. Actionable guardrails for agentic AI-assisted development. Zero runtime NuGet dependencies. MIT.`
- Topics: `dotnet`, `dotnet10`, `dotnet11`, `xunit`, `reflection`, `architecture-tests`, `clean-code`, `agentic-ai`, `guardrails`, `testing`, `nuget`, `mit-license`
- Package page after publication: `https://www.nuget.org/packages/ArchitectureGuardrails/`

Check package ID availability immediately before publishing: a registry lookup does not reserve it. If it cannot be claimed, consistently change `PackageId` in the library project, the package paths in `publish.yml`, `Verify.ps1` and `Get-PublishedPackageState.ps1`, and the documentation before enabling releases.

## One-time setup (maintainer, not performed automatically)

1. Review the source for public distribution and confirm your GitHub account with `gh auth status`. Create the public repository under the exact identity above and upload the reviewed initial history. Do not enable releases yet. Set its description and topics as above.
2. Enable Actions and permit the pinned official `actions/*` and `NuGet/login` actions. Enable Dependabot version updates (configured in `.github/dependabot.yml`). Open a test pull request so both required check names are registered.
3. In repository **Settings > General > Pull Requests**, enable **only squash merging** (disable merge commits and rebase). Set squash commit title to **Pull request title**, and default message to **Pull request description**. Keep the actual squash title Conventional Commit compliant at merge time; GitHub permits maintainers to edit it. Do not remove a `!` or a `BREAKING CHANGE:` footer. PR checks cannot validate an edited final merge message.
4. Protect `main`: require a PR, require branches up to date, require conversation resolution, and require two GitHub Actions checks: **`CI / quality-gate`** (release-script fixtures plus all four OS/SDK validations including mutation checks) and **`PR title / pr-title`** (Conventional Commit title, evaluated with the rule from the base branch). Configure **zero required approving reviews** for the solo author. Disallow force pushes and deletion; enforce for administrators with no bypass list. Do not grant a bot permission to bypass `main`.
5. Create GitHub environment **`nuget`**. Set deployment branches/tags to **Selected branches and tags**, with a **branch** rule matching only `main` and no tag rules. Set **no required reviewers and no wait timer**: releases after merge are automatic, not manually approved deployments.
6. Create/verify your nuget.org publishing account. Under **Manage > Trusted Publishing**, add GitHub policy: repository owner **`jmfloreszazo`**, repository **`ArchitectureTests`**, workflow filename **`publish.yml`** (not its display name or full path), environment **`nuget`**. Scope ownership/permissions to this package as supported by your account. For an existing package, the account must have publish rights. See the official trusted-publishing guide below for account and first-package prerequisites. Consider reserving the `ArchitectureGuardrails` ID prefix.
7. Set GitHub Actions repository variable **`NUGET_USER`** to the exact nuget.org username owning that policy. No stored `NUGET_API_KEY` secret is required: official `NuGet/login` exchanges GitHub OIDC for a short-lived key. The publish job alone requests `id-token: write` and `contents: write`.
8. **Rehearse:** run **Publish to NuGet** manually on **main** with **`dry_run=true`**. It works before releases are enabled: it calculates the version, builds the canonical candidate, validates it on the full matrix, compares it with nuget.org and writes what a real run would do to the job summary, without pushing, tagging, releasing or touching the `nuget` environment.
9. Only after verifying all settings and a successful rehearsal, set repository variable **`RELEASE_ENABLED`** to the literal **`true`**. Start **Publish to NuGet** manually on **main** for the first release, or merge a release-bearing PR. Leave recovery inputs empty/false normally. Keep the variable absent or false to disable publication.
10. After the first public release, set `<PackageValidationBaselineVersion>` in the library project to that version, so package validation reports breaking API changes against it (done for `0.1.0`; see below).

Branch/environment protection lives in GitHub settings, not YAML. Validate protection through a normal fork PR before enabling releases. Workflows hard-check the upstream repository identity and main ref: fork copies cannot publish even if they set `RELEASE_ENABLED`. Release tags are created by the workflow; do not manually create/move/delete them. If configuring tag rulesets, allow the release workflow to create `v*` tags while preventing modification/deletion; never add a main-branch bypass to solve tag permissions.

## Fork contribution flow

**Fork → feature branch → PR to upstream main → checks → maintainer squash merge → automatic release if required.** Contributors need no secrets, NuGet account or upstream write access. CI runs `pull_request`, not `pull_request_target`, with read-only permissions and checkout credentials disabled. Do not expose secrets or OIDC to fork code. First-time contributor runs may require GitHub's normal maintainer approval to execute CI; this is unrelated to release approval.

Use titles such as `fix(inventory): handle generic signatures`, `feat: add a reflection helper`, or `feat!: remove an API`. Invalid titles fail the required `PR title` check, including after a title edit; editing a title does not rerun the build matrix. The maintainer reviews workflow changes as trusted code before merging.

## Version policy and package validation

`tools/Get-ReleaseVersion.ps1` reads full Git history and the highest stable `vMAJOR.MINOR.PATCH` tag reachable from the selected commit. Prerelease/malformed tags and tags on unrelated branches are ignored. It examines every commit since that baseline and takes the largest applicable bump:

| Commit | Result |
| --- | --- |
| `fix:` / `fix(scope):` | Patch |
| `feat:` / `feat(scope):` | Minor |
| Conventional header with `!`, or body footer `BREAKING CHANGE:` / `BREAKING-CHANGE:` | Major, including before 1.0 |
| `docs:`, `chore:`, `ci:`, `refactor:`, `perf:` and other non-feature/non-fix changes | No release, unless breaking |

Breaking changes deliberately bump the major version even while the version is 0.x: a single `feat!:` after `0.3.0` publishes `1.0.0`. Use `!` and `BREAKING CHANGE:` only when that is intended.

Package validation compares every packed library with the published release named in `<PackageValidationBaselineVersion>` (currently `0.1.0`), downloaded from nuget.org. An accidental API break therefore fails `Verify.ps1` and CI. When a pull request breaks the API on purpose, mark it with `!` or `BREAKING CHANGE:` and record the accepted differences in the same pull request with `dotnet pack src/ArchitectureGuardrails -c Release -p:ApiCompatGenerateSuppressionFile=true`, which writes `CompatibilitySuppressions.xml` next to the project. After that major release is published, move the baseline to it and delete the suppression file.

The first release-bearing history produces **0.1.0**, even if it contains breaking changes. Documentation-only initial history produces no release. Unreleased documentation changes are included in the next release. Multiple queued merges can be coalesced by GitHub concurrency; the next retained run considers all commits since the last reachable release tag. No version is committed back to protected main. The `<Version>` in the library project is only a local fallback; release builds pass `-p:Version` via `Verify.ps1 -Version`.

The publish workflow serializes version calculation, build, validation and publication (`cancel-in-progress: false`). It first tests the release calculator, then builds one canonical `.nupkg` and `.snupkg`, retains the immutable `release-packages` Actions artifact for 90 days, and downloads that exact candidate for validation on **Linux and Windows, .NET 10 and .NET 11**. Each matrix job explicitly selects its SDK in its transient `global.json`, preserving the MTP test-runner setting. `Verify.ps1 -PackageDirectory artifacts/packages -UseExistingPackage` tests the actual downloaded package rather than repacking it. Mutation checks also run before publishing. Only then does the workflow push that same candidate, create `v<version>` at its source commit and create the GitHub release with assets. It never pushes a source commit to main. `tools/Get-PublishedPackageState.ps1` performs the read-only candidate/tag/nuget.org comparison for both the real run and the dry run.

Local checks:

```powershell
pwsh .\tools\Test-ReleaseVersion.ps1
pwsh .\tools\Verify.ps1 -Framework net10.0 -Version 0.1.0
pwsh .\tools\Verify.ps1 -Framework net11.0 -Version 0.1.0 -PackageDirectory artifacts/packages -UseExistingPackage
```

The dependency-free release fixtures cover initial/docs-only histories, patch/minor/major precedence, scopes, breaking footers, highest/reachable/invalid tags, multiple commits and malformed PR titles. GitHub/Linux execution and real OIDC publication require the configured remote environment; local script tests do not claim to prove them.

## Failure and partial-publication recovery

NuGet versions are immutable. **Never use `--skip-duplicate`, overwrite/move release tags, change the source version, or rebuild a package to stand in for an already attempted artifact.** Before recovery, set `RELEASE_ENABLED=false`, stop further merges, and wait for active runs to finish. Inspect the original run, package validation/indexing and symbol status in your nuget.org account. A successful HTTP push is submission, not proof that asynchronous indexing/validation has finished.

- **Before any artifact was uploaded:** no package push could have happened. Fix the cause through a PR and use a fresh main workflow dispatch (not a rerun that claims a missing original candidate).
- **Candidate exists; validation/push failed:** reruns reuse the original run's artifact. Alternatively run `publish.yml` on main with **`artifact_run_id` equal to the original build run ID**. The workflow validates the run's upstream repository, filename, event, main branch, source ancestry and manifest. Always reference the original build run, not an intermediate recovery run.
- **Package exists but symbols may have failed:** wait until the package is publicly downloadable. Recovery compares every ZIP payload entry against the original candidate, excluding only NuGet's added `.signature.p7s`; ZIP container byte differences are harmless, content differences fail closed. A 404 during indexing does not prove absence: a duplicate push fails, rather than silently succeeding. If symbols are missing, select **`retry_symbols=true`**. If the original symbols were accepted, select **`confirm_symbols=true`** after checking that fact. Neither flag is needed on normal first publication. An existing package without either explicit symbol decision stops before tagging/releasing.
- **Package/symbols published, but tag/release/assets failed:** use the same original artifact and **`confirm_symbols=true`**. The existing tag must point to the original commit. Recovery creates missing release/assets without overwriting existing assets. Inspect existing release assets if somebody changed them manually; the Actions artifact remains the authoritative candidate.
- **Published payload differs:** stop. Identify the owning source/artifact; never accept an unrelated package just because the version matches. Resolve provenance before any further publication.
- **Original artifact expired/deleted:** automated recovery deliberately stops. Do not rebuild. Locate and independently verify retained original release artifacts, then perform an explicitly reviewed manual recovery, or ship a newly versioned corrective change once the original release history is accurately restored.

A dry-run candidate is built by the same trusted workflow from main, so it is a valid recovery source like any other run. Re-enable `RELEASE_ENABLED=true` only when ready to execute the chosen recovery and disable it again if further investigation is needed. Complete partial publication before allowing newer merges/releases. Once recovered, a fresh main dispatch processes any accumulated changes. A dispatch at an already tagged commit is a recovery attempt, not a new version; it requires the original artifact run ID.

## References

- [NuGet trusted publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing)
- [Official NuGet/login action](https://github.com/NuGet/login)
- [Publishing packages](https://learn.microsoft.com/nuget/nuget-org/publish-a-package)
- [Symbol packages and validation](https://learn.microsoft.com/nuget/create-packages/symbol-packages-snupkg)
- [Package validation](https://learn.microsoft.com/dotnet/fundamentals/apicompat/package-validation/overview)
