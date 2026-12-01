[CmdletBinding()]
param(
    [string] $Repository = (Split-Path $PSScriptRoot -Parent),
    [string] $Commit = 'HEAD'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
function Invoke-Git {
    param([Parameter(ValueFromRemainingArguments)][string[]] $Arguments)
    $result = & git -C $Repository @Arguments
    if ($LASTEXITCODE -ne 0) { throw "git failed: $($Arguments -join ' ')" }
    return $result
}

$sha = Invoke-Git rev-parse --verify "$Commit^{commit}"
$tags = @(Invoke-Git tag --merged $sha | Where-Object { $_ -cmatch '^v(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$' })
$latest = $tags | Sort-Object { [version] $_.Substring(1) } -Descending | Select-Object -First 1
$base = if ($latest) { $latest.Substring(1) } else { $null }
if ($latest -and (Invoke-Git rev-parse "$latest^{commit}") -eq $sha) {
    return [pscustomobject] @{ Version = $base; ShouldRelease = $true; PreviousTag = $latest; Commit = $sha; AlreadyTagged = $true; Bump = 'none' }
}
$range = if ($latest) { "$latest..$sha" } else { $sha }
$bump = 0
foreach ($hash in @(Invoke-Git rev-list $range)) {
    $message = (Invoke-Git show -s --format=%B $hash) -join "`n"
    $title = ($message -split "`n")[0]
    if ($title -cmatch '^[a-z]+(\([^()\r\n]+\))?!: \S' -or $message -cmatch '(?m)^BREAKING[ -]CHANGE: \S') {
        $bump = 3
    }
    elseif ($title -cmatch '^feat(\([^()\r\n]+\))?: \S') { $bump = [Math]::Max($bump, 2) }
    elseif ($title -cmatch '^fix(\([^()\r\n]+\))?: \S') { $bump = [Math]::Max($bump, 1) }
}
$version = $null
if ($bump -gt 0) {
    if (-not $base) { $version = '0.1.0' }
    else {
        $parts = [version] $base
        $version = switch ($bump) {
            3 { "$($parts.Major + 1).0.0" }
            2 { "$($parts.Major).$($parts.Minor + 1).0" }
            1 { "$($parts.Major).$($parts.Minor).$($parts.Build + 1)" }
        }
    }
}
[pscustomobject] @{ Version = $version; ShouldRelease = ($bump -gt 0); PreviousTag = $latest; Commit = $sha; AlreadyTagged = $false; Bump = @('none', 'patch', 'minor', 'major')[$bump] }
