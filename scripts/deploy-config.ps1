#Requires -Version 7.0
<#
.SYNOPSIS
Checks config/shutters.json and sends it to the device as I:\shutters.json.

.DESCRIPTION
Sending is not tested on hardware.

.EXAMPLE
./scripts/deploy-config.ps1 -ValidateOnly

.EXAMPLE
./scripts/deploy-config.ps1 -Port COM5
#>
[CmdletBinding(DefaultParameterSetName = 'Deploy')]
param(
    [Parameter(Mandatory, ParameterSetName = 'Deploy')]
    [ValidatePattern('^COM\d+$')]
    [string] $Port,

    [Parameter(Mandatory, ParameterSetName = 'Validate')]
    [switch] $ValidateOnly,

    [string] $ConfigPath = (Join-Path $PSScriptRoot '../config/shutters.json')
)

$ErrorActionPreference = 'Stop'

$SupportedSchemaVersion = 1
$MaxNameBytes = 32
$DevicePath = 'I:\shutters.json'

function Test-WholeNumber([object] $Value) {
    return $Value -is [int] -or $Value -is [long]
}

function Get-EntryError([object] $Entry) {
    if ($Entry -isnot [System.Collections.IDictionary]) {
        return 'ce n''est pas un objet JSON'
    }

    $errors = @()

    if ($Entry['address'] -isnot [string] -or $Entry['address'] -notmatch '\A0x[0-9A-Fa-f]{16}\z') {
        $errors += 'adresse invalide, attendu 0x suivi de 16 chiffres hexadécimaux, entre guillemets'
    }
    elseif ($Entry['address'] -match '\A0x0{16}\z') {
        $errors += 'adresse nulle'
    }

    if ($Entry['name'] -isnot [string] -or [string]::IsNullOrWhiteSpace($Entry['name'])) {
        $errors += 'nom absent ou vide'
    }
    else {
        $byteCount = [System.Text.Encoding]::UTF8.GetByteCount($Entry['name'])
        if ($byteCount -gt $MaxNameBytes) {
            $errors += "nom trop long : $byteCount octets, $MaxNameBytes au maximum (un accent compte pour 2)"
        }
    }

    if ($Entry.Contains('description') -and $Entry['description'] -isnot [string]) {
        $errors += 'description invalide, texte attendu'
    }

    if ($Entry.Contains('favoritePosition')) {
        $favorite = $Entry['favoritePosition']
        if (-not (Test-WholeNumber $favorite) -or $favorite -lt 0 -or $favorite -gt 100) {
            $errors += 'favoritePosition invalide, nombre entier de 0 à 100 attendu'
        }
    }

    return $errors
}

function Get-DuplicateError([object[]] $Entries, [string] $Field, [string] $Label) {
    $positionsByValue = [System.Collections.Specialized.OrderedDictionary]::new([System.StringComparer]::OrdinalIgnoreCase)

    for ($i = 0; $i -lt $Entries.Count; $i++) {
        if ($Entries[$i] -isnot [System.Collections.IDictionary] -or $Entries[$i][$Field] -isnot [string]) {
            continue
        }

        $value = $Entries[$i][$Field].Trim()
        if ($value -eq '') {
            continue
        }

        if (-not $positionsByValue.Contains($value)) {
            $positionsByValue.Add($value, @())
        }

        $positionsByValue[[object] $value] += $i + 1
    }

    foreach ($value in $positionsByValue.Keys) {
        $positions = $positionsByValue[[object] $value]
        if ($positions.Count -gt 1) {
            "$Label en double, « $value » : volets n° $($positions -join ', ')"
        }
    }
}

function Get-ConfigurationError([string] $Path) {
    try {
        $configuration = Get-Content -LiteralPath $Path -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable -NoEnumerate
    }
    catch {
        return "JSON illisible : $($_.Exception.Message)"
    }

    if ($configuration -isnot [System.Collections.IDictionary]) {
        return 'le fichier doit contenir un objet JSON'
    }

    if (-not (Test-WholeNumber $configuration['schemaVersion']) -or $configuration['schemaVersion'] -ne $SupportedSchemaVersion) {
        "schemaVersion absent ou non pris en charge, attendu $SupportedSchemaVersion"
    }

    if ($configuration['shutters'] -isnot [array]) {
        return 'la liste « shutters » est absente'
    }

    $entries = $configuration['shutters']
    for ($i = 0; $i -lt $entries.Count; $i++) {
        foreach ($entryError in Get-EntryError $entries[$i]) {
            "volet n° $($i + 1) : $entryError"
        }
    }

    Get-DuplicateError $entries 'address' 'adresse'
    Get-DuplicateError $entries 'name' 'nom'
}

function Send-Configuration([string] $Path, [string] $SerialPort) {
    $deployment = @{
        serialport = $SerialPort
        files      = @(@{ DestinationFilePath = $DevicePath; SourceFilePath = $Path })
    }
    $deploymentPath = Join-Path ([System.IO.Path]::GetTempPath()) "shutters-deploy-$([guid]::NewGuid()).json"

    # The local tool manifest is only found from inside the repository.
    Push-Location (Join-Path $PSScriptRoot '..')
    try {
        $deployment | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath $deploymentPath -Encoding utf8

        dotnet tool restore
        if ($LASTEXITCODE -ne 0) {
            throw 'Installation de nanoff impossible.'
        }

        dotnet tool run nanoff -- --filedeployment $deploymentPath
        if ($LASTEXITCODE -ne 0) {
            throw "Échec de l'envoi par nanoff (code $LASTEXITCODE)."
        }
    }
    finally {
        Pop-Location
        Remove-Item -LiteralPath $deploymentPath -ErrorAction Ignore
    }
}

if (-not (Test-Path -LiteralPath $ConfigPath -PathType Leaf)) {
    Write-Host "Fichier introuvable : $ConfigPath" -ForegroundColor Red
    Write-Host 'Copiez config/shutters.example.json vers config/shutters.json, puis remplacez les volets par les vôtres.'
    exit 1
}

$resolvedPath = (Resolve-Path -LiteralPath $ConfigPath).ProviderPath
$configurationErrors = @(Get-ConfigurationError $resolvedPath)

if ($configurationErrors.Count -gt 0) {
    Write-Host 'Configuration refusée :' -ForegroundColor Red
    foreach ($configurationError in $configurationErrors) {
        Write-Host "- $configurationError"
    }
    exit 1
}

Write-Host 'Configuration valide.' -ForegroundColor Green

if (-not $ValidateOnly) {
    Send-Configuration $resolvedPath $Port
    Write-Host "Fichier envoyé vers $DevicePath. Redémarrez le boîtier." -ForegroundColor Green
}
