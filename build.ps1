<#
.SYNOPSIS
    Builds Call Stack Recorder (Debug and Release), runs the unit tests and copies the VSIX to .\artifacts.

.DESCRIPTION
    Needs Visual Studio 2022 (any edition) with the ".NET desktop development" workload. The Visual Studio
    extension development workload is NOT required: the VS SDK comes from NuGet (Microsoft.VisualStudio.SDK and
    Microsoft.VSSDK.BuildTools).

.EXAMPLE
    .\build.ps1
    .\build.ps1 -Configuration Release -SkipTests
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release', 'Both')]
    [string] $Configuration = 'Both',
    [switch] $SkipTests
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path $vswhere)) { throw 'vswhere.exe not found: is Visual Studio 2022 installed?' }
$vs = & $vswhere -version '[17.0,18.0)' -latest -requires Microsoft.Component.MSBuild -property installationPath
if (-not $vs) { throw 'Visual Studio 2022 with MSBuild not found.' }
$msbuild = Join-Path $vs 'MSBuild\Current\Bin\MSBuild.exe'
$vstest = Join-Path $vs 'Common7\IDE\Extensions\TestPlatform\vstest.console.exe'
Write-Host "Visual Studio: $vs"

$configurations = if ($Configuration -eq 'Both') { 'Debug', 'Release' } else { , $Configuration }
foreach ($config in $configurations) {
    Write-Host "`n=== Build $config" -ForegroundColor Cyan
    & $msbuild (Join-Path $root 'CallStackRecorder.sln') /restore /m /p:Configuration=$config /nologo /v:m /clp:'Summary;ForceNoAlign'
    if ($LASTEXITCODE -ne 0) { throw "Build failed ($config)." }

    if (-not $SkipTests) {
        Write-Host "`n=== Unit tests $config" -ForegroundColor Cyan
        & $vstest (Join-Path $root "CallStackRecorder.Tests\bin\$config\net48\CallStackRecorder.Tests.dll") /logger:'console;verbosity=minimal'
        if ($LASTEXITCODE -ne 0) { throw "Unit tests failed ($config)." }
    }
}

$artifacts = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Force $artifacts | Out-Null
$vsixConfig = if ($configurations -contains 'Release') { 'Release' } else { 'Debug' }
Copy-Item (Join-Path $root "CallStackRecorder\bin\$vsixConfig\CallStackRecorder.vsix") $artifacts -Force
Write-Host "`nVSIX: $(Join-Path $artifacts 'CallStackRecorder.vsix') ($vsixConfig)" -ForegroundColor Green
