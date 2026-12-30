#Requires -Version 7.0
<#
.SYNOPSIS
Restores, builds and tests the solution, as the CI does. Any warning fails the build.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$Root = Split-Path $PSScriptRoot
$TestFrameworkVersion = '3.0.87'

function Invoke-Checked([string] $Command, [string[]] $Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$(Split-Path $Command -Leaf) failed with exit code $LASTEXITCODE."
    }
}

function Find-VisualStudioFile([string] $Pattern) {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $path = & $vswhere -latest -products * -find $Pattern | Select-Object -First 1
    if (-not $path) {
        throw "$Pattern was not found in Visual Studio."
    }

    return $path
}

Push-Location $Root
try {
    $msbuild = Find-VisualStudioFile 'MSBuild\Current\Bin\amd64\MSBuild.exe'
    $vstest = Find-VisualStudioFile 'Common7\IDE\Extensions\TestPlatform\vstest.console.exe'
    $results = Join-Path $Root 'TestResults\tests.trx'
    Remove-Item $results -ErrorAction Ignore

    Invoke-Checked $msbuild @('Shutters.sln', '-nologo', '-v:minimal', '-nodeReuse:false', '-t:restore', '-p:RestorePackagesConfig=true')
    Invoke-Checked $msbuild @('Shutters.sln', '-nologo', '-v:minimal', '-nodeReuse:false', '-p:Configuration=Debug', '-warnaserror')
    Invoke-Checked $vstest @(
        'tests\Shutters.Tests\bin\Debug\NFUnitTest.dll',
        '/Settings:tests\Shutters.Tests\nano.runsettings',
        "/TestAdapterPath:packages\nanoFramework.TestFramework.$TestFrameworkVersion\lib\net48",
        '/Logger:trx;LogFileName=tests.trx',
        '/ResultsDirectory:TestResults')

    # vstest succeeds when it finds no test at all, for example when the path of the repository is too long.
    $expected = (Get-ChildItem tests -Recurse -Filter *.cs | Select-String -SimpleMatch '[TestMethod]').Count
    $passed = [int] ([xml] (Get-Content $results -Raw)).TestRun.ResultSummary.Counters.passed
    if ($passed -ne $expected) {
        throw "$passed tests passed, $expected expected."
    }

    Write-Host "$passed tests passed."
}
finally {
    Pop-Location
}
