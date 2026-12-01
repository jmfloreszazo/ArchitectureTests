<#
.SYNOPSIS
Checks a release candidate against its manifest, the release tag and nuget.org without writing anything.

.OUTPUTS
$true when the exact candidate payload is already on nuget.org, $false when the version is absent.
Throws when the candidate is incomplete, the tag points elsewhere or a different payload owns the version.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $Version,
    [Parameter(Mandatory)][string] $Commit,
    [string] $PackageDirectory = 'artifacts/packages',
    [string] $PackageId = 'ArchitectureGuardrails'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$packagePath = Join-Path $PackageDirectory "$PackageId.$Version.nupkg"
$symbolPath = Join-Path $PackageDirectory "$PackageId.$Version.snupkg"
if (-not (Test-Path $packagePath) -or -not (Test-Path $symbolPath)) { throw 'Expected candidate and symbols missing.' }
$manifest = Get-Content (Join-Path $PackageDirectory 'release.json') -Raw | ConvertFrom-Json
if ($manifest.commit -ne $Commit -or $manifest.version -ne $Version) { throw 'Candidate identity mismatch.' }

$tag = "v$Version"
if (git tag --list $tag) {
    $target = git rev-parse "$tag^{commit}"
    if ($LASTEXITCODE -or $target -ne $Commit) { throw 'Existing tag targets a different commit.' }
}

function Get-Payload([string] $Path) {
    $zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path $Path))
    try {
        $entries = [Collections.Generic.Dictionary[string, string]]::new([StringComparer]::Ordinal)
        foreach ($entry in $zip.Entries) {
            # nuget.org adds its repository signature; everything else must match byte for byte.
            if ($entry.FullName -eq '.signature.p7s') { continue }
            if ($entries.ContainsKey($entry.FullName)) { throw 'Duplicate ZIP entry.' }
            $stream = $entry.Open()
            try { $entries[$entry.FullName] = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)) }
            finally { $stream.Dispose() }
        }
        return $entries
    }
    finally { $zip.Dispose() }
}

$id = $PackageId.ToLowerInvariant()
$normalizedVersion = $Version.ToLowerInvariant()
$url = "https://api.nuget.org/v3-flatcontainer/$id/$normalizedVersion/$id.$normalizedVersion.nupkg"
$published = Join-Path ([IO.Path]::GetTempPath()) "published-$([Guid]::NewGuid().ToString('N')).nupkg"
try {
    $response = Invoke-WebRequest $url -SkipHttpErrorCheck -OutFile $published -PassThru
    if ($response.StatusCode -eq 404) { return $false }
    if ($response.StatusCode -ne 200) { throw "NuGet lookup failed: $($response.StatusCode)" }

    $candidate = Get-Payload $packagePath
    $remote = Get-Payload $published
    if ($candidate.Count -ne $remote.Count) { throw 'Published package differs from candidate. STOP: versions are immutable.' }
    foreach ($name in $candidate.Keys) {
        if (-not $remote.ContainsKey($name) -or $candidate[$name] -cne $remote[$name]) { throw "Published package differs: $name" }
    }
    return $true
}
finally {
    if (Test-Path $published) { Remove-Item $published -Force }
}
