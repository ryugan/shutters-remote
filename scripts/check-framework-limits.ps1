#Requires -Version 7.0
<#
.SYNOPSIS
Checks the limits of nanoFramework that our code works around, not our code. Run it after each update of nanoFramework
or of its Visual Studio extension. The list is in docs/WORKAROUNDS.md, the reasons in docs/adr/0010.

.DESCRIPTION
Ends with code 0 while every limit is there. An error names the one that is gone, and the code that can become simpler.

Limit of the Visual Studio extension, 64 KB of texts per assembly: compiles a program of 60 KB of texts, which must
pass, then one of 70 KB, which must be refused.

Limit of nanoFramework.CoreLibrary, Array.IndexOf: starts a program that looks for a text in an array that contains
null, which must stop the virtual device.

Limit of the firmware, serial buffer: asks GitHub if the two files that hold the defect are the same as in version
1.18.0, where it was found. Nothing is downloaded but their Git hashes. The defect is too rare to be looked for by
running it.

The limits that do not stop the virtual device are unit tests: FrameworkLimitTests.

.EXAMPLE
./scripts/check-framework-limits.ps1

.EXAMPLE
./scripts/check-framework-limits.ps1 -FirmwareVersion v1.17.0
#>
[CmdletBinding()]
param(
    # A tag or a branch of nanoframework/nf-interpreter. By default: the last release.
    [ValidatePattern('^[\w.\-]+$')]
    [string] $FirmwareVersion
)

$ErrorActionPreference = 'Stop'

$Root = Split-Path $PSScriptRoot
$Repository = 'nanoframework/nf-interpreter'
$KnownVersion = 'v1.18.0'

# Git hashes in $KnownVersion, whose code was read: the buffer, then the driver that fills it without a lock.
$SerialFiles = @{
    'src/HAL/Include/nanoHAL.h' = '2b50af2a505c7e6210651ecbe41c868ec8552a14'
    'targets/ESP32/_nanoCLR/System.IO.Ports/sys_io_ser_native_System_IO_Ports_SerialPort.cpp' = '4871920e4f55e26552dda3bbad21ee8700f8b801'
}

function Find-MSBuild {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $path = & $vswhere -latest -products * -find 'MSBuild\Current\Bin\amd64\MSBuild.exe' | Select-Object -First 1
    return $path ?? $(throw 'MSBuild est introuvable dans Visual Studio.')
}

# The version of the library that the application uses.
function Find-CoreLibrary {
    $project = Get-Content "$Root/src/Shutters.Domain/Shutters.Domain.nfproj" -Raw
    $path = [regex]::Match($project, 'packages\\nanoFramework\.CoreLibrary\.[^<]+mscorlib\.dll').Value
    if (-not $path -or -not (Test-Path "$Root\$path")) {
        throw 'Bibliothèque de nanoFramework absente. Lancer d''abord scripts/build-and-test.ps1.'
    }

    return "$Root\$path"
}

function New-WorkDirectory {
    $path = Join-Path ([System.IO.Path]::GetTempPath()) "framework-limits-$([guid]::NewGuid())"
    return (New-Item $path -ItemType Directory).FullName
}

# Returns what MSBuild said. $LASTEXITCODE says if the program was accepted.
function Build-Program([string] $Directory, [string] $Members) {
    New-Item $Directory -ItemType Directory | Out-Null
    Set-Content "$Directory/Program.cs" "using System; using System.Diagnostics; public static class Program { $Members }"
    Set-Content "$Directory/Program.nfproj" @"
<Project ToolsVersion="Current" DefaultTargets="Build" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
  <PropertyGroup>
    <NanoFrameworkProjectSystemPath>`$(MSBuildExtensionsPath)\nanoFramework\v1.0\</NanoFrameworkProjectSystemPath>
    <Configuration>Debug</Configuration>
    <Platform>AnyCPU</Platform>
    <ProjectGuid>{6D0B1F0C-52B7-4C1C-9C39-0A6E3D5B1AFF}</ProjectGuid>
    <OutputType>Exe</OutputType>
    <AssemblyName>Program</AssemblyName>
    <TargetFrameworkVersion>v1.0</TargetFrameworkVersion>
  </PropertyGroup>
  <Import Project="`$(NanoFrameworkProjectSystemPath)NFProjectSystem.Default.props" />
  <Import Project="`$(NanoFrameworkProjectSystemPath)NFProjectSystem.props" />
  <ItemGroup>
    <Compile Include="Program.cs" />
    <Reference Include="mscorlib">
      <HintPath>$(Find-CoreLibrary)</HintPath>
    </Reference>
  </ItemGroup>
  <Import Project="`$(NanoFrameworkProjectSystemPath)NFProjectSystem.CSharp.targets" />
</Project>
"@
    return & (Find-MSBuild) "$Directory/Program.nfproj" -nologo -v:minimal -nodeReuse:false
}

# Different texts of 1 KB each: the same one twice would only count once.
function Build-Texts([string] $Directory, [int] $Kilobytes) {
    $texts = foreach ($number in 1..$Kilobytes) { '"' + $number.ToString('D4') + ('x' * 1019) + '"' }
    return Build-Program $Directory "public static readonly string[] Texts = new string[] { $($texts -join ', ') }; public static void Main() { }"
}

# Limit of the Visual Studio extension of nanoFramework. Worked around by two test projects.
function Assert-TextLimit {
    $work = New-WorkDirectory
    try {
        # Proves that a refusal comes from the size, not from the program.
        $output = Build-Texts "$work/60" 60
        if ($LASTEXITCODE -ne 0) {
            $output | Write-Host
            throw 'Limite de 64 Ko : non vérifiée, le programme de 60 Ko de textes devait être accepté.'
        }

        $output = Build-Texts "$work/70" 70
        if ($LASTEXITCODE -eq 0) {
            throw 'Limite de 64 Ko de textes par programme : disparue, les deux projets de tests peuvent être réunis.'
        }

        if (-not ($output -match 'String table overflow')) {
            $output | Write-Host
            throw 'Limite de 64 Ko : non vérifiée, le programme de 70 Ko de textes est refusé pour une autre raison.'
        }

        Write-Host 'Limite de 64 Ko de textes par programme : toujours là. Garder deux projets de tests.'
    }
    finally {
        Remove-Item $work -Recurse
    }
}

# Limit of nanoFramework.CoreLibrary. Worked around by a loop in ErrorMessageService. Not a unit test: it stops the virtual device, and all the tests after it.
function Assert-IndexOfDefect {
    $nanoclr = (Get-Command nanoclr -ErrorAction Ignore)?.Source ?? "$HOME/.dotnet/tools/nanoclr.exe"
    if (-not (Test-Path $nanoclr)) {
        throw 'Array.IndexOf : non vérifié, nanoclr est introuvable. Lancer d''abord scripts/build-and-test.ps1.'
    }

    $work = New-WorkDirectory
    try {
        # The first search proves that the program runs.
        $output = Build-Program "$work/index" 'public static void Main() { Debug.WriteLine("SANS " + Array.IndexOf(new string[] { "a", "b" }, "b").ToString()); Debug.WriteLine("AVEC " + Array.IndexOf(new string[] { null, "b" }, "b").ToString()); }'
        if ($LASTEXITCODE -ne 0) {
            $output | Write-Host
            throw 'Array.IndexOf : non vérifié, le programme ne compile pas.'
        }

        $library = [System.IO.Path]::ChangeExtension((Find-CoreLibrary), '.pe')
        # PowerShell 7.1 would stop here on what the virtual device writes when it falls.
        $ErrorActionPreference = 'Continue'
        $output = & $nanoclr run --assemblies $library "$work/index/bin/Debug/Program.pe" 2>&1 | Out-String
        $ErrorActionPreference = 'Stop'
        if (-not $output.Contains('SANS 1')) {
            Write-Host $output
            throw 'Array.IndexOf : non vérifié, le programme ne s''est pas exécuté.'
        }

        if ($output.Contains('AVEC ')) {
            throw 'Array.IndexOf sur un tableau contenant null : corrigé, la boucle de ErrorMessageService.IsAlreadySaid n''est plus nécessaire.'
        }

        Write-Host 'Array.IndexOf sur un tableau contenant null : fait toujours tomber l''appareil virtuel. Garder une boucle.'
    }
    finally {
        Remove-Item $work -Recurse
    }
}

function Get-GitHub([string] $Path) {
    try {
        return Invoke-RestMethod "https://api.github.com/repos/$Repository/$Path" -TimeoutSec 20
    }
    catch {
        throw "Défaut du tampon série : non vérifié, GitHub n'a pas répondu pour « $Path ». Version inconnue, fichier déplacé ou pas de réseau : $($_.Exception.Message)"
    }
}

# Limit of the firmware, nf-interpreter. Worked around by SerialByteLink and UartDeviceBus.
function Assert-SerialDefect([string] $Version) {
    if (-not $Version) {
        $Version = (Get-GitHub 'releases/latest').tag_name
    }

    $changed = foreach ($path in $SerialFiles.Keys | Sort-Object) {
        $file = Get-GitHub "contents/${path}?ref=$Version"
        if ($file.sha -ne $SerialFiles[$path]) {
            $path
        }
    }

    if ($changed) {
        throw "Défaut du tampon série : code modifié entre $KnownVersion et $Version, le défaut est peut-être corrigé. À relire avant de toucher à SerialByteLink :`n$(($changed | ForEach-Object { "  https://github.com/$Repository/blob/$Version/$_" }) -join "`n")"
    }

    Write-Host "Défaut du tampon série : toujours là dans $Version, le code n'a pas changé. Garder la parade."
}

# All are always checked: one answer must not hide the other.
$failures = foreach ($check in { Assert-TextLimit }, { Assert-IndexOfDefect }, { Assert-SerialDefect $FirmwareVersion }) {
    try {
        & $check
    }
    catch {
        $_.Exception.Message
    }
}

if ($failures) {
    throw $failures -join "`n"
}
