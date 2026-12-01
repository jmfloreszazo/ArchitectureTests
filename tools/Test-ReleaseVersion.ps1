$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$fixture = Join-Path (Split-Path $PSScriptRoot -Parent) "artifacts/release-tests-$([Guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $fixture -Force | Out-Null
# PATH can list the same executable twice (for example /usr/bin and /bin on Ubuntu); use the first match.
$git = (Get-Command git -CommandType Application -TotalCount 1).Source
function Invoke-FixtureGit {
    param([Parameter(ValueFromRemainingArguments)][string[]] $Arguments)
    & $git -C $fixture @Arguments | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Fixture git failed: $($Arguments -join ' ')" }
}
function Commit([string] $Message) { Invoke-FixtureGit -c commit.gpgsign=false commit --allow-empty -qm $Message }
function Assert-Version([string] $Expected, [bool] $Release = $true) {
    $actual = & "$PSScriptRoot/Get-ReleaseVersion.ps1" -Repository $fixture
    if ([string] $actual.Version -ne $Expected -or $actual.ShouldRelease -ne $Release) {
        throw "Expected $Expected / $Release; got $($actual | ConvertTo-Json -Compress)"
    }
}
try {
    Invoke-FixtureGit init -q --initial-branch=main
    Invoke-FixtureGit config user.email fixture@example.invalid
    Invoke-FixtureGit config user.name Fixture
    Commit 'docs: initial documentation'
    Assert-Version '' $false
    Commit 'feat(rules): initial API'
    Assert-Version '0.1.0'
    Invoke-FixtureGit tag v0.1.0
    Assert-Version '0.1.0'
    Commit 'chore: maintenance'
    Assert-Version '' $false
    Commit 'fix(rules): correct comparison'
    Assert-Version '0.1.1'
    Commit 'feat: new rule'
    Assert-Version '0.2.0'
    Commit 'docs(api)!: remove obsolete contract'
    Assert-Version '1.0.0'
    Invoke-FixtureGit tag v1.0.0
    Commit "chore: migrate`n`nBREAKING CHANGE: remove API"
    Assert-Version '2.0.0'
    Invoke-FixtureGit tag v2.0.0
    Commit "refactor: migrate`n`nBREAKING-CHANGE: remove API"
    Assert-Version '3.0.0'
    Invoke-FixtureGit tag v3.0.0
    Invoke-FixtureGit tag v99.0.0-preview.1
    Invoke-FixtureGit tag v03.0.0
    Commit 'fix: patch'
    Invoke-FixtureGit tag v3.0.1
    Commit 'docs: clarify usage'
    Assert-Version '' $false
    Invoke-FixtureGit checkout -qb unrelated HEAD~1
    Commit 'feat!: unrelated branch'
    Invoke-FixtureGit tag v99.0.0
    Invoke-FixtureGit checkout -q main
    Commit 'fix: only reachable releases count'
    Assert-Version '3.0.2'
    Invoke-FixtureGit tag v3.0.2
    Invoke-FixtureGit tag v1.9.9
    Commit 'feat: highest semantic tag wins'
    Assert-Version '3.1.0'
    Invoke-FixtureGit checkout -q --orphan first-fix
    Commit 'fix: first working implementation'
    Assert-Version '0.1.0'
    Invoke-FixtureGit checkout -q --orphan first-breaking
    Commit 'feat(api)!: initial public contract'
    Assert-Version '0.1.0'
    Invoke-FixtureGit checkout -q --orphan ignored-commits
    Commit 'docs: feat: this is documentation, not a feature'
    Commit "chore: explain compatibility`n`nThis is not a BREAKING CHANGE: footer."
    Assert-Version '' $false

    foreach ($title in @('fix: repair', 'feat(scope): add rule', 'docs!: breaking', 'chore(deps)!: change')) {
        & "$PSScriptRoot/Test-PullRequestTitle.ps1" -Title $title
    }
    foreach ($title in @('Fix: repair', 'feat:no space', 'feat(): empty scope', 'random text', 'fix: ', "fix: first`nsecond", ' feat: leading')) {
        $rejected = $false
        try { & "$PSScriptRoot/Test-PullRequestTitle.ps1" -Title $title } catch { $rejected = $true }
        if (-not $rejected) { throw "Accepted malformed title: $title" }
    }
    Write-Host 'Release version and pull-request title fixtures passed.'
}
finally { Remove-Item $fixture -Recurse -Force }
