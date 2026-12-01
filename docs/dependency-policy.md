# Dependency and licensing policy

## Package and examples

The `ArchitectureGuardrails` library and original examples use the [MIT license](../LICENSE). The library targets net10.0, is consumable from .NET 10 and .NET 11, and has **zero runtime package dependencies**, as does the synthetic application. Its public APIs use only the BCL; tests retain explicit xUnit rules. No NetArchTest source is copied or redistributed. Packaging does not make the development test framework a runtime dependency of consumers.

## Development dependencies

Development/test dependencies are limited to Microsoft tooling and xUnit v3 on Microsoft.Testing.Platform. No other third-party dependencies are permitted. This exception does not extend to assertion libraries, mocking frameworks, third-party coverage or mutation tools, or additional analyzers. Prefer the SDK's built-in analyzers and formatting tools. Controlled mutations use the repository's PowerShell script and JSON manifest rather than an additional package.

xUnit is **Apache-2.0**, not MIT. It is an explicitly permitted, test-only exception. Microsoft test packages and their transitive dependencies retain their own licenses. Do not describe the entire toolchain as MIT merely because this repository is MIT.

## How the policy is enforced

Three independent layers, none of which is cryptographic publisher verification or a complete license audit:

1. **Source mapping** — [nuget.config](../nuget.config) clears machine-level feeds, uses only nuget.org and maps only the `Microsoft.*`, `System.*`, `runtime.native.System.*` and `xunit*` families, plus `ArchitectureGuardrails` itself, which is downloaded only as the package-validation baseline. Restore fails for any other package ID.
2. **Lock files** — the test project commits one lock file per validation framework (`packages.net10.0.lock.json`, `packages.net11.0.lock.json`), including content hashes. In CI, `Verify.ps1` restores in locked mode: a package whose content differs from the recorded hash fails restore (NU1403), and a package reference changed without regenerating the lock file fails restore (NU1004).
3. **Graph and package checks** — `Verify.ps1` checks the restored graph against the same name families, verifies that the library and sample have no package references, and rejects any `<dependency>` in the packed nuspec. `LibraryDependsOnlyOnSharedFrameworkAssemblies` checks that the library references only .NET shared-framework assemblies.

## Changing a package version

1. Verify package ownership and its version-specific NuGet license metadata.
2. Inspect all transitive dependencies (`dotnet list package --include-transitive`).
3. Check whether the SDK already provides the required functionality.
4. Regenerate **both** lock files: `dotnet restore ArchitectureGuardrails.slnx --force-evaluate -p:ValidationTargetFramework=net10.0`, then the same with `net11.0` (requires the .NET 11 SDK). Dependabot updates the project file but may not update these framework-specific lock files; regenerate them on its branch before merging.
5. Run the verification matrix for both frameworks.
6. Keep all test dependencies in the test project; neither the library nor the sample application may gain runtime package dependencies.

Dependabot ([configuration](../.github/dependabot.yml)) proposes weekly updates for NuGet packages and for the SHA-pinned GitHub Actions. Review each update like any other dependency change.

## References

- [xUnit license](https://github.com/xunit/xunit/blob/main/LICENSE)
- [Microsoft Testing Platform license](https://github.com/microsoft/testfx/blob/main/LICENSE)
- [Microsoft .NET runtime license](https://github.com/dotnet/runtime/blob/main/LICENSE.TXT)
- [NuGet package source mapping](https://learn.microsoft.com/nuget/consume-packages/package-source-mapping)
- [NuGet lock files](https://learn.microsoft.com/nuget/consume-packages/package-references-in-project-files#locking-dependencies)

The workflows pin official GitHub action revisions by commit SHA. Those actions are build automation, not application dependencies. Microsoft.Testing.Platform avoids the classic VSTest host's Newtonsoft.Json dependency.
