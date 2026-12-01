[CmdletBinding()]
param(
    [ValidateSet('net10.0', 'net11.0')]
    [string] $Framework = 'net10.0',
    [string] $DotNet = 'dotnet'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = Split-Path $PSScriptRoot -Parent
$temporaryRoot = Join-Path ([IO.Path]::GetTempPath()) "architectureguardrails-mutations-$([Guid]::NewGuid().ToString('N'))"
$previousLanguage = $env:DOTNET_CLI_UI_LANGUAGE
$previousFramework = $env:ValidationTargetFramework
$reportDirectory = Join-Path $root 'artifacts/mutations'
$results = [Collections.Generic.List[object]]::new()

function Invoke-CheckedDotNet {
    param([string[]] $Arguments)
    & $DotNet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed ($LASTEXITCODE): $($Arguments -join ' ')" }
}

try {
    $env:DOTNET_CLI_UI_LANGUAGE = 'en'
    $env:ValidationTargetFramework = $Framework
    New-Item -ItemType Directory $temporaryRoot | Out-Null
    foreach ($file in Get-ChildItem $root -Recurse -Force -File) {
        $relative = [IO.Path]::GetRelativePath($root, $file.FullName)
        if ($relative -match '(^|[\\/])(\.git|bin|obj|artifacts|TestResults|\.vs|\.vscode|\.idea)([\\/]|$)') { continue }
        if ($file.LinkType) { throw "Symbolic links are not supported in mutation inputs: $relative" }
        $target = Join-Path $temporaryRoot $relative
        New-Item -ItemType Directory (Split-Path $target -Parent) -Force | Out-Null
        Copy-Item $file.FullName $target
    }

    $manifest = Get-Content (Join-Path $temporaryRoot 'tools/mutations.json') -Raw | ConvertFrom-Json
    if ($manifest.mutations.Count -eq 0) { throw 'No controlled mutations were configured.' }
    Push-Location $temporaryRoot
    try {
        $property = "-p:ValidationTargetFramework=$Framework"
        Invoke-CheckedDotNet @('restore', 'ArchitectureGuardrails.slnx', $property)
        Invoke-CheckedDotNet @('build', 'ArchitectureGuardrails.slnx', '-c', 'Release', '--no-restore', $property)
        $testModule = "tests/ArchitectureGuardrails.Tests/bin/Release/$Framework/ArchitectureGuardrails.Tests.dll"
        $testResult = Join-Path $temporaryRoot 'mutation-results.xml'
        $testArguments = @($testModule, '-class', $manifest.testClass, '-result-xml', $testResult)
        Invoke-CheckedDotNet $testArguments
        foreach ($mutation in $manifest.mutations) {
            $originals = @{}
            try {
                foreach ($replacement in $mutation.replacements) {
                    $path = [IO.Path]::GetFullPath((Join-Path $temporaryRoot $replacement.file))
                    $prefix = $temporaryRoot + [IO.Path]::DirectorySeparatorChar
                    if (-not $path.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) { throw 'Mutation path escapes the isolated copy.' }
                    if (-not $originals.ContainsKey($path)) { $originals[$path] = [IO.File]::ReadAllBytes($path) }
                    $content = [IO.File]::ReadAllText($path)
                    $before = [string] $replacement.before
                    if ([string]::IsNullOrEmpty($before) -or ([regex]::Matches($content, [regex]::Escape($before))).Count -ne 1) {
                        throw "Mutation '$($mutation.name)' requires exactly one source match in $($replacement.file)."
                    }
                    [IO.File]::WriteAllText($path, $content.Replace($before, [string] $replacement.after))
                }

                # Compile errors are invalid experiments, never counted as killed mutants.
                # Restore runs because a mutation may change a project file (for example, add a package reference).
                Invoke-CheckedDotNet @('build', 'ArchitectureGuardrails.slnx', '-c', 'Release', $property)
                if (Test-Path $testResult) { Remove-Item $testResult }
                $output = & $DotNet @testArguments 2>&1
                $exitCode = $LASTEXITCODE
                $output | ForEach-Object { Write-Host $_ }
                if (-not (Test-Path $testResult)) { throw 'The xUnit runner did not produce a result file.' }
                [xml] $testResults = Get-Content $testResult -Raw
                $expectedFailure = @($testResults.SelectNodes('//test') | Where-Object {
                    $_.GetAttribute('result') -eq 'Fail' -and $_.GetAttribute('method') -eq $mutation.expectedTest
                })
                if ($exitCode -eq 1 -and $expectedFailure.Count -gt 0) {
                    $results.Add([pscustomobject]@{ name = $mutation.name; status = 'killed'; expectedTest = $mutation.expectedTest; exitCode = $exitCode })
                    Write-Host "KILLED: $($mutation.name)"
                }
                elseif ($exitCode -eq 0) {
                    $results.Add([pscustomobject]@{ name = $mutation.name; status = 'survived'; exitCode = $exitCode })
                    Write-Warning "SURVIVED: $($mutation.name)"
                }
                else {
                    throw "Mutation '$($mutation.name)' did not produce the expected assertion failure (exit $exitCode)."
                }
            }
            finally {
                foreach ($entry in $originals.GetEnumerator()) { [IO.File]::WriteAllBytes($entry.Key, $entry.Value) }
            }
        }

        Invoke-CheckedDotNet @('build', 'ArchitectureGuardrails.slnx', '-c', 'Release', $property)
        Invoke-CheckedDotNet $testArguments
        New-Item -ItemType Directory $reportDirectory -Force | Out-Null
        [pscustomobject]@{
            framework = $Framework
            kind = 'controlled architectural mutations; not a general mutation score'
            mutations = $results.ToArray()
        } | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $reportDirectory "$Framework.json")
        if (@($results | Where-Object status -EQ 'survived').Count -ne 0) { throw 'One or more architectural violations survived.' }
        Write-Host "All $($results.Count) controlled mutations were detected; restored baseline passed."
    }
    finally { Pop-Location }
}
finally {
    $env:DOTNET_CLI_UI_LANGUAGE = $previousLanguage
    $env:ValidationTargetFramework = $previousFramework
    if (Test-Path $temporaryRoot) { Remove-Item $temporaryRoot -Recurse -Force }
}
