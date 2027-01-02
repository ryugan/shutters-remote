#Requires -Version 7.0
<#
.SYNOPSIS
Restores, builds and tests the solution, as the CI does. Any warning fails the build, the style rules of
.editorconfig included.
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

# The style rules that Visual Studio shows come with the .NET SDK. The nanoFramework projects do not load them.
function Find-CodeStyleAnalyzers {
    $version = & dotnet --version
    $sdk = & dotnet --list-sdks | Where-Object { $_.StartsWith("$version [") } | Select-Object -First 1
    if ($sdk) {
        $path = Join-Path ($sdk -replace '^.*\[(.*)\]$', '$1') "$version\Sdks\Microsoft.NET.Sdk\codestyle\cs"
        if (Test-Path $path) {
            return $path
        }
    }

    throw 'The code style rules were not found in the .NET SDK.'
}

# No rule of the .NET SDK sees this one. A comment above a function is "///", also when attributes stand in between.
# A declaration starts with a modifier, or at the indentation of a member for an interface.
function Assert-DocumentationComments {
    $pattern = '(?m)^ *//(?!/).*\n(?: *\[.*\] *\n)*(?: {8}(?=\w)| *(?:public|private|protected|internal|static) )[^=;/\n]*\('
    $errors = foreach ($file in Get-ChildItem src, tests -Recurse -Filter *.cs | Where-Object FullName -NotMatch '\\(bin|obj)\\') {
        $text = (Get-Content $file -Raw) -replace "`r"
        foreach ($match in [regex]::Matches($text, $pattern)) {
            $line = $text.Substring(0, $match.Index).Split("`n").Count
            "$(Resolve-Path $file -Relative):$line : commentaire de fonction en « // », attendu « /// <summary> »."
        }
    }

    if ($errors) {
        $errors | Write-Host
        throw "$(@($errors).Count) commentaire(s) de fonction au mauvais format."
    }
}

# A date carried by a floating-point number loses digits: up to 41 seconds in float. A test does not see it with a
# double on whole minutes, so the code is checked. Only the formulas of the sun need such numbers.
function Assert-ExactDates {
    $files = Get-ChildItem src -Recurse -Filter *.cs |
        Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' -and $_.Name -ne 'SunCalculator.cs' }
    $errors = $files | Select-String -CaseSensitive -Pattern '\bfloat\b|\.Total(Days|Hours|Minutes|Seconds|Milliseconds)\b' | ForEach-Object {
        "$(Resolve-Path $_.Path -Relative):$($_.LineNumber) : « $($_.Matches[0].Value) » interdit, comparer des DateTime, des TimeSpan ou des Ticks."
    }

    if ($errors) {
        $errors | Write-Host
        throw "$(@($errors).Count) conversion(s) de date en nombre à virgule."
    }
}

# The same files compiled with standard .NET: nothing in the domain and the application may depend on nanoFramework.
function Assert-PortableCore {
    $major = (& dotnet --version).Split('.')[0]
    Invoke-Checked 'dotnet' @(
        'build',
        'tests\Shutters.Portability',
        '-nologo',
        '-v:minimal',
        '-nodeReuse:false',
        "-p:InstalledFramework=net$major.0",
        '-warnaserror')
}

Push-Location $Root
try {
    Assert-DocumentationComments
    Assert-ExactDates

    $msbuild = Find-VisualStudioFile 'MSBuild\Current\Bin\amd64\MSBuild.exe'
    $vstest = Find-VisualStudioFile 'Common7\IDE\Extensions\TestPlatform\vstest.console.exe'
    Remove-Item 'TestResults\*.trx' -ErrorAction Ignore

    Invoke-Checked $msbuild @('Shutters.sln', '-nologo', '-v:minimal', '-nodeReuse:false', '-t:restore', '-p:RestorePackagesConfig=true')

    # Rebuilt, because the style of a file that is not compiled again is not checked.
    Invoke-Checked $msbuild @(
        'Shutters.sln',
        '-nologo',
        '-v:minimal',
        '-nodeReuse:false',
        '-t:Rebuild',
        '-p:Configuration=Debug',
        "-p:CodeStyleAnalyzersPath=$(Find-CodeStyleAnalyzers)",
        '-warnaserror')

    Assert-PortableCore

    # Two projects because the texts of one nanoFramework assembly are limited to 64 KB. Run at the same time.
    $failures = 'Shutters.Tests', 'Shutters.Infrastructure.Tests' | ForEach-Object -Parallel {
        $output = & $using:vstest @(
            "tests\$_\bin\Debug\NFUnitTest.dll",
            "/Settings:tests\$_\nano.runsettings",
            "/TestAdapterPath:packages\nanoFramework.TestFramework.$using:TestFrameworkVersion\lib\net48",
            "/Logger:trx;LogFileName=$_.trx",
            '/ResultsDirectory:TestResults')
        $exitCode = $LASTEXITCODE
        $output | Out-Host
        if ($exitCode -ne 0) {
            "$_ ($exitCode)"
        }
    }
    if ($failures) {
        throw "Tests failed: $($failures -join ', ')."
    }

    # vstest succeeds when it finds no test at all, for example when the path of the repository is too long.
    $expected = (Get-ChildItem tests -Recurse -Filter *.cs | Select-String -SimpleMatch '[TestMethod]').Count
    $passed = 0
    foreach ($file in Get-ChildItem 'TestResults\*.trx') {
        $passed += [int] ([xml] (Get-Content $file -Raw)).TestRun.ResultSummary.Counters.passed
    }
    if ($passed -ne $expected) {
        throw "$passed tests passed, $expected expected."
    }

    Write-Host "$passed tests passed."
}
finally {
    Pop-Location
}
