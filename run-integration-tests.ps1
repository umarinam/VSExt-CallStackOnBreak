<#
.SYNOPSIS
    Runs the end-to-end tests in the Visual Studio 2022 Experimental Instance.

.DESCRIPTION
    1. Builds the solution and the sample applications (native C++, C#, C++/CLI).
    2. Deploys the extension to the Experimental Instance (/rootsuffix Exp).
    3. Runs CallStackRecorder.IntegrationTests.exe, which starts the Experimental Instance, opens
       Samples\Samples.sln and drives breakpoints, stepping and the extension's commands through DTE.

    Visual Studio windows appear while the tests run; do not use the Experimental Instance meanwhile.
    The last scenario kills the Experimental Instance on purpose (crash test).
    Results: artifacts\integration\<timestamp>\IntegrationReport.md, integration.log and the recordings.

.EXAMPLE
    .\run-integration-tests.ps1
    .\run-integration-tests.ps1 -Only 'Native,Mixed'
#>
[CmdletBinding()]
param(
    [string] $Only,
    [switch] $KeepOpen
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs = & $vswhere -version '[17.0,18.0)' -latest -requires Microsoft.Component.MSBuild -property installationPath
if (-not $vs) { throw 'Visual Studio 2022 not found.' }
$msbuild = Join-Path $vs 'MSBuild\Current\Bin\MSBuild.exe'

if (Get-Process devenv -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like '*Experimental Instance*' }) {
    throw 'Close the Visual Studio Experimental Instance first.'
}

Write-Host '=== Build solution and deploy to the Experimental Instance' -ForegroundColor Cyan
& $msbuild (Join-Path $root 'CallStackRecorder.sln') /restore /p:Configuration=Debug /nologo /v:m
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
& $msbuild (Join-Path $root 'CallStackRecorder\CallStackRecorder.csproj') /p:Configuration=Debug /p:DeployExtension=true /nologo /v:m
if ($LASTEXITCODE -ne 0) { throw 'Deployment failed.' }

Write-Host '=== Build sample applications' -ForegroundColor Cyan
& $msbuild (Join-Path $root 'Samples\Samples.sln') /restore /p:Configuration=Debug /p:Platform=x64 /nologo /v:m
if ($LASTEXITCODE -ne 0) { throw 'Sample build failed.' }

Write-Host '=== Run scenarios' -ForegroundColor Cyan
$arguments = @()
if ($Only) { $arguments += '--only', $Only }
if ($KeepOpen) { $arguments += '--keep-open' }
& (Join-Path $root 'CallStackRecorder.IntegrationTests\bin\Debug\net48\CallStackRecorder.IntegrationTests.exe') @arguments
exit $LASTEXITCODE
