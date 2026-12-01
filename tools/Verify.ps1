[CmdletBinding()]
param(
    [ValidateSet('net10.0', 'net11.0')]
    [string] $Framework = 'net10.0',
    [string] $DotNet = 'dotnet',
    # Defaults to the <Version> in src/ArchitectureGuardrails/ArchitectureGuardrails.csproj.
    [string] $Version,
    [string] $PackageDirectory = 'artifacts/packages',
    [switch] $UseExistingPackage
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = Split-Path $PSScriptRoot -Parent
$library = 'src/ArchitectureGuardrails/ArchitectureGuardrails.csproj'
$testProject = 'tests/ArchitectureGuardrails.Tests/ArchitectureGuardrails.Tests.csproj'

function Invoke-DotNet {
    param([string[]] $Arguments)
    & $DotNet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed ($LASTEXITCODE): $($Arguments -join ' ')" }
}

Push-Location $root
$consumer = Join-Path ([IO.Path]::GetTempPath()) "architectureguardrails-consumer-$([Guid]::NewGuid().ToString('N'))"
try {
    if (-not $Version) {
        $Version = (& $DotNet msbuild $library -nologo -getProperty:Version | Out-String).Trim()
        if ($LASTEXITCODE -ne 0) { throw 'Cannot read the package version from the library project.' }
    }
    if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') { throw "Invalid package version '$Version'." }

    $property = "-p:ValidationTargetFramework=$Framework"
    $versionProperty = "-p:Version=$Version"
    $restoreArguments = @('restore', 'ArchitectureGuardrails.slnx', $property, $versionProperty)
    # CI must restore exactly what the committed lock files describe.
    if ($env:CI -eq 'true') { $restoreArguments += '-p:RestoreLockedMode=true' }
    Invoke-DotNet $restoreArguments
    Invoke-DotNet @('build', 'ArchitectureGuardrails.slnx', '-c', 'Release', '--no-restore', $property, $versionProperty)

    $inventoryReport = Join-Path $root "tests/ArchitectureGuardrails.Tests/bin/Release/$Framework/architecture-inventory.txt"
    $testResults = Join-Path $root "artifacts/test-results/$Framework"
    if (Test-Path $inventoryReport) { Remove-Item $inventoryReport }
    try {
        Invoke-DotNet @('test', '--project', $testProject, '-c', 'Release', '--no-build', '--no-restore', $property, $versionProperty,
            '--results-directory', $testResults, '--report-xunit-trx')
    }
    finally {
        if (Test-Path $inventoryReport) {
            $report = Get-Content $inventoryReport
            $report | ForEach-Object { Write-Host $_ }
            if ($env:GITHUB_STEP_SUMMARY) {
                @("### Architecture inventory ($Framework)", '', '```text') + $report + @('```', '') |
                    Add-Content $env:GITHUB_STEP_SUMMARY
            }
        }
    }
    if (-not (Test-Path $inventoryReport)) { throw 'Architecture inventory test did not produce its report.' }

    # dotnet format does not accept MSBuild properties; the environment supplies the same evaluation value.
    $previousFramework = $env:ValidationTargetFramework
    try {
        $env:ValidationTargetFramework = $Framework
        Invoke-DotNet @('format', 'ArchitectureGuardrails.slnx', '--no-restore', '--verify-no-changes')
    }
    finally { $env:ValidationTargetFramework = $previousFramework }

    # Regression guard by name family; nuget.config source mapping enforces the same families at restore time.
    $allowedPackages = '^(Microsoft\.|System\.|xunit($|\.)|runtime\.native\.System\.)'
    foreach ($assets in Get-ChildItem src, tests -Recurse -Filter project.assets.json) {
        $graph = Get-Content $assets.FullName -Raw | ConvertFrom-Json -AsHashtable
        foreach ($entry in $graph.libraries.GetEnumerator()) {
            if ($entry.Value.type -eq 'package' -and ($entry.Key.Split('/')[0] -notmatch $allowedPackages)) {
                throw "Dependency outside the Microsoft/xUnit policy: $($entry.Key)"
            }
        }
    }

    $packages = if ([IO.Path]::IsPathRooted($PackageDirectory)) {
        [IO.Path]::GetFullPath($PackageDirectory)
    }
    else {
        [IO.Path]::GetFullPath((Join-Path $root $PackageDirectory))
    }
    New-Item -ItemType Directory -Force $packages | Out-Null
    if (-not $UseExistingPackage) {
        Invoke-DotNet @('pack', $library, '-c', 'Release', '--no-build', '--no-restore', '--output', $packages, $versionProperty)
    }
    $package = Join-Path $packages "ArchitectureGuardrails.$Version.nupkg"
    $archive = [IO.Compression.ZipFile]::OpenRead($package)
    try {
        foreach ($required in @('lib/net10.0/ArchitectureGuardrails.dll', 'lib/net10.0/ArchitectureGuardrails.xml', 'README.md', 'LICENSE')) {
            if ($null -eq $archive.GetEntry($required)) { throw "Package missing $required" }
        }
        $readmeReader = [IO.StreamReader]::new($archive.GetEntry('README.md').Open())
        try { $packageReadme = $readmeReader.ReadToEnd() } finally { $readmeReader.Dispose() }
        if ($packageReadme -notmatch '^# ArchitectureGuardrails') { throw 'Package README is not the package-specific README.' }
        $nuspecEntry = @($archive.Entries | Where-Object FullName -Like '*.nuspec')[0]
        $reader = [IO.StreamReader]::new($nuspecEntry.Open())
        try { [xml] $nuspec = $reader.ReadToEnd() } finally { $reader.Dispose() }
        if ($nuspec.SelectSingleNode("//*[local-name()='id']").InnerText -cne 'ArchitectureGuardrails') { throw 'Unexpected package ID.' }
        if ($nuspec.SelectSingleNode("//*[local-name()='license']").InnerText -ne 'MIT') { throw 'Package license is not MIT.' }
        if ($nuspec.SelectSingleNode("//*[local-name()='version']").InnerText -cne $Version) { throw 'Package version differs from requested version.' }
        if ($nuspec.SelectNodes("//*[local-name()='dependency']").Count -ne 0) { throw 'Runtime package dependencies are forbidden.' }
    }
    finally { $archive.Dispose() }
    if (-not (Test-Path (Join-Path $packages "ArchitectureGuardrails.$Version.snupkg"))) { throw 'Symbol package missing.' }

    New-Item -ItemType Directory $consumer | Out-Null
    Copy-Item (Join-Path $root 'tools/PackageSmoke.cs') (Join-Path $consumer 'Program.cs')
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>$Framework</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <NuGetAudit>false</NuGetAudit>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="ArchitectureGuardrails" Version="$Version" />
  </ItemGroup>
</Project>
"@ | Set-Content (Join-Path $consumer 'Consumer.csproj')
    Invoke-DotNet @('restore', (Join-Path $consumer 'Consumer.csproj'), '--source', $packages, '--packages', (Join-Path $consumer '.packages'))
    Invoke-DotNet @('build', (Join-Path $consumer 'Consumer.csproj'), '-c', 'Release', '--no-restore')
    Invoke-DotNet @('run', '--project', (Join-Path $consumer 'Consumer.csproj'), '-c', 'Release', '--no-build')
    Write-Host "Verified ${Framework} ${Version}: build, tests, formatting, dependency policy and isolated NuGet consumer."
}
finally {
    if (Test-Path $consumer) { Remove-Item $consumer -Recurse -Force }
    Pop-Location
}
