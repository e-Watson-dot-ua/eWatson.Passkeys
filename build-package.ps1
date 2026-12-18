<#
.SYNOPSIS
    Build and package eWatson.Passkeys NuGet packages.

.DESCRIPTION
    This script runs the tests of the browser script (Node.js needed), builds the
    eWatson.Passkeys solution, runs its .NET tests and creates NuGet packages for the projects
    under src/. Packages are
    output to the ./nupkgs directory.

.PARAMETER Version
    Override the package version. If not specified, uses version from
    Directory.Build.props.

.PARAMETER Configuration
    Build configuration (Debug or Release). Default is Release.

.PARAMETER IncludeSymbols
    Include symbol package (.snupkg) for debugging. Default is true.

.PARAMETER Clean
    Clean build output before building. Default is true.

.PARAMETER SkipBuild
    Skip the explicit solution build step. The pack step still builds the
    packed projects.
    Default is false.

.EXAMPLE
    .\build-package.ps1
    Build and pack eWatson.Passkeys with Release configuration.

.EXAMPLE
    .\build-package.ps1 -Version 1.0.0-preview.2
    Build and pack with a specific version.

.EXAMPLE
    .\build-package.ps1 -Configuration Debug
    Build and pack with Debug configuration.

.EXAMPLE
    .\build-package.ps1 -SkipBuild
    Skip the explicit solution build and run pack directly.
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory = $false)]
    [string]$Version,

    [Parameter(Mandatory = $false)]
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    [Parameter(Mandatory = $false)]
    [bool]$Clean = $true,

    [Parameter(Mandatory = $false)]
    [bool]$SkipBuild = $false,

    [Parameter(Mandatory = $false)]
    [bool]$IncludeSymbols = $true
)

# Script configuration
$ErrorActionPreference = 'Stop'
$OutputDir = Join-Path $PSScriptRoot 'nupkgs'
$SolutionFile = Join-Path $PSScriptRoot 'eWatson.Passkeys.slnx'

# Helper function to write colored output
function Write-Step {
    param([string]$Message)
    Write-Host "`n==> $Message" -ForegroundColor Cyan
}

function Write-Success {
    param([string]$Message)
    Write-Host "[+] $Message" -ForegroundColor Green
}

function Write-Error-Message {
    param([string]$Message)
    Write-Host "[x] $Message" -ForegroundColor Red
}

# Ensure output directory exists
if (-not (Test-Path $OutputDir)) {
    New-Item -ItemType Directory -Path $OutputDir | Out-Null
    Write-Success "Created output directory: $OutputDir"
}

# Clean previous packages if requested
if ($Clean) {
    Write-Step "Cleaning previous packages"
    Get-ChildItem -Path $OutputDir -Filter *.nupkg | Remove-Item -Force
    Get-ChildItem -Path $OutputDir -Filter *.snupkg | Remove-Item -Force
    Write-Success "Cleaned output directory"
}

# Browser script tests: Node's own runner, no npm package. Node is needed to pack.
Write-Step "Testing the browser script"
if (-not (Get-Command node -ErrorAction SilentlyContinue)) {
    Write-Error-Message "Node.js not found: it runs the tests of the browser script (node --test)"
    exit 1
}
& node --test (Join-Path $PSScriptRoot 'tests/eWatson.Passkeys.Scripts.Tests')
if ($LASTEXITCODE -ne 0) {
    Write-Error-Message "Browser script tests failed"
    exit $LASTEXITCODE
}
Write-Success "Browser script tests passed"

# Build arguments
$buildArgs = @(
    'build'
    $SolutionFile
    '--configuration', $Configuration
)

if ($Version) {
    $buildArgs += "-p:Version=$Version"
}

# Restore and build
if (-not $SkipBuild) {
    Write-Step "Restoring NuGet packages"
    & dotnet restore $SolutionFile
    if ($LASTEXITCODE -ne 0) {
        Write-Error-Message "Restore failed"
        exit $LASTEXITCODE
    }
    Write-Success "Restore completed"

    Write-Step "Building solution ($Configuration)"
    & dotnet @buildArgs
    if ($LASTEXITCODE -ne 0) {
        Write-Error-Message "Build failed"
        exit $LASTEXITCODE
    }
    Write-Success "Build completed"
}

# .NET tests of the whole solution: no package from a build whose tests fail. After the build
# above, the tests run on its output; with -SkipBuild, dotnet test builds them itself.
Write-Step "Running the .NET tests ($Configuration)"
$testArgs = @(
    'test'
    $SolutionFile
    '--configuration', $Configuration
)

if ($SkipBuild) {
    if ($Version) {
        $testArgs += "-p:Version=$Version"
    }
}
else {
    $testArgs += '--no-build'
}

& dotnet @testArgs
if ($LASTEXITCODE -ne 0) {
    Write-Error-Message ".NET tests failed"
    exit $LASTEXITCODE
}
Write-Success ".NET tests passed"

# Pack arguments
$packArgs = @(
    '--configuration', $Configuration
    '--output', $OutputDir
)

if ($SkipBuild) {
    $packArgs += '--no-restore'
}

if ($IncludeSymbols) {
    $packArgs += '--include-symbols'
    $packArgs += '-p:SymbolPackageFormat=snupkg'
}

if ($Version) {
    $packArgs += "-p:Version=$Version"
}

# Pack the projects under src/ only: packing the solution warns about every project that is
# not packable (the sample).
Write-Step "Creating NuGet packages"

$projects = Get-ChildItem -Path (Join-Path $PSScriptRoot 'src') -Filter *.csproj -Recurse
foreach ($project in $projects) {
    & dotnet pack $project.FullName @packArgs
    if ($LASTEXITCODE -ne 0) {
        Write-Error-Message "Pack failed: $($project.Name)"
        exit $LASTEXITCODE
    }
}

Write-Success "Packages created successfully"

# Display created packages
Write-Step "Created packages"
$packages = Get-ChildItem -Path $OutputDir -Filter *.nupkg |
    Where-Object { $_.Name -notlike '*.symbols.nupkg' }

foreach ($package in $packages) {
    $size = '{0:N2}' -f ($package.Length / 1KB)
    Write-Host "  * $($package.Name) ($size KB)" -ForegroundColor Gray
}

Write-Host ""
Write-Success "Packaging complete! Output: $OutputDir"
Write-Host ""
