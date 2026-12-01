# Security policy

ArchitectureGuardrails is a development-time NuGet library for reflection helpers, MSBuild project discovery and architecture-test inventory, not a sandbox or a security scanner. Architectural rules remain explicit consumer tests. Signature inspection does not read method bodies, and a GREEN inventory entry proves only test registration, not security, completeness or a passing rule. Uncovered projects warn by default; consumers must explicitly wire strict enforcement when required.

Treat its inputs as code:

- Do not use it to load untrusted assemblies in a privileged process.
- `ProjectDiscovery` starts `dotnet msbuild` on every `.csproj` below the root you give it. MSBuild evaluation runs project logic, so only discover trusted repositories.

## Reporting

Do not post credentials, private customer code or exploit details in a public issue. Use GitHub's **Security > Report a vulnerability** feature on the upstream repository once private vulnerability reporting is enabled ([setup status](README.md#status)). If that feature is unavailable, contact the maintainer privately using the contact information in their GitHub profile before sharing sensitive details.

Use synthetic reproductions and explain affected versions, expected behavior and impact. There is no guaranteed response SLA for this personal project.

## Contribution boundaries

Fork pull-request workflows must run with read-only permissions and without secrets. Do not introduce `pull_request_target` workflows that check out and execute untrusted contributor code. The PR-title check reads its rule from the base commit, so a pull request cannot relax the check that judges it. Automatic SemVer releases after merge must not give fork PRs publication privileges. NuGet publication uses an opt-in OIDC trusted-publishing setup, not credentials made available to contributors. Follow [the setup guide](docs/publishing.md) before enabling publication.

Protect `main` and review changes to CI, dependency policy and architecture checks with particular care. Packages restore only from nuget.org within the mapped families in `nuget.config`, CI restores against committed lock files, and GitHub Actions are pinned by commit SHA and updated through reviewed Dependabot pull requests. When adapting examples, record the source commit and review subsequent changes rather than automatically replacing your local rules. Controlled mutations run source changes in an isolated temporary copy; isolation avoids modifying the checkout but does not make executing untrusted code safe.
