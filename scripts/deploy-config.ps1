#Requires -Version 7.0
<#
.SYNOPSIS
Checks devices.json, groups.json, scenarios.json, schedules.json, settings.json and technical.json in config/, and sends them to the device.

.DESCRIPTION
Only devices.json is required. Sending is not tested on hardware.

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

    [string] $ConfigDirectory = (Join-Path $PSScriptRoot '../config')
)

$ErrorActionPreference = 'Stop'

$SupportedSchemaVersion = 1
$MaxNameBytes = 32

# As in TechnicalSettings, when technical.json does not say it: the box leaves out the next ones.
$DefaultMaxDevices = 200

$DeviceTypes = 'shutter', 'light'
$FileNames = 'devices.json', 'groups.json', 'scenarios.json', 'schedules.json', 'settings.json', 'technical.json'
$ChipSpeeds = 0, 125, 250
$SendingModes = 'oneByOne', 'severalAtOnce', 'group'
$MaxRandomMinutes = 120
$MaxOffsetMinutes = 240
$TimePattern = '\A([01][0-9]|2[0-3]):[0-5][0-9]\z'
$SunEvents = 'dawn', 'sunrise', 'sunset', 'dusk'
$DayNames = 'mon', 'tue', 'wed', 'thu', 'fri', 'sat', 'sun'
$Languages = 'fr', 'en'
$TimeZones = 'Europe/Paris', 'Europe/London', 'UTC'

function Test-WholeNumber([object] $Value) {
    return $Value -is [int] -or $Value -is [long]
}

function Test-Degree([object] $Value, [int] $Max) {
    return ((Test-WholeNumber $Value) -or $Value -is [double] -or $Value -is [decimal]) -and $Value -ge -$Max -and $Value -le $Max
}

function Get-NameError([object] $Name) {
    if ($Name -isnot [string] -or [string]::IsNullOrWhiteSpace($Name)) {
        return 'nom absent ou vide'
    }

    $byteCount = [System.Text.Encoding]::UTF8.GetByteCount($Name)
    if ($byteCount -gt $MaxNameBytes) {
        return "nom trop long : $byteCount octets, $MaxNameBytes au maximum (un accent compte pour 2)"
    }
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

    $errors += @(Get-NameError $Entry['name'])

    if ($Entry.Contains('description') -and $Entry['description'] -isnot [string]) {
        $errors += 'description invalide, texte attendu'
    }

    if ($Entry.Contains('type') -and $DeviceTypes -cnotcontains $Entry['type']) {
        $errors += "type inconnu « $($Entry['type']) », types possibles : $($DeviceTypes -join ', ')"
    }

    if ($Entry.Contains('favoritePosition')) {
        $favorite = $Entry['favoritePosition']
        if (-not (Test-WholeNumber $favorite)) {
            $errors += 'favoritePosition invalide, nombre entier attendu'
        }
    }

    return $errors
}

function Get-GroupError([object] $Group, [object[]] $Devices) {
    if ($Group -isnot [System.Collections.IDictionary]) {
        return 'ce n''est pas un objet JSON'
    }

    Get-NameError $Group['name']

    if ($Group['name'] -is [string]) {
        $name = $Group['name'].Trim()
        if ($name -eq '*') {
            '« * » est réservé'
        }
        elseif (@($Devices | ForEach-Object { "$($_['name'])".Trim() }) -contains $name) {
            'ce nom est déjà celui d''un appareil'
        }
    }

    if ($Group['devices'] -isnot [array] -or $Group['devices'].Count -eq 0) {
        return 'la liste « devices » est absente ou vide'
    }

    $knownNames = @($Devices | ForEach-Object { $_['name'] })
    $seenNames = @()
    foreach ($name in $Group['devices']) {
        if ($name -isnot [string] -or $knownNames -cnotcontains $name) {
            "appareil inconnu « $name »"
        }
        elseif ($seenNames -ccontains $name) {
            "appareil cité deux fois « $name »"
        }
        $seenNames += $name
    }
}

# Names of the devices that a name or a list of names stands for. Adds an error for each unknown name.
function Resolve-DeviceName([object] $Names, [string] $Field, [string] $Unknown, [object[]] $Devices, [object[]] $Groups, [System.Collections.Generic.List[string]] $Errors) {
    if ($Names -is [array] -and $Names.Count -eq 0) {
        $Errors.Add("la liste « $Field » est vide")
    }

    $deviceNames = @($Devices | ForEach-Object { $_['name'] })
    foreach ($name in @(, $Names | ForEach-Object { $_ })) {
        $group = $Groups | Where-Object { $name -is [string] -and $_['name'] -ceq $name } | Select-Object -First 1
        if ($name -is [string] -and $name -ceq '*') {
            $deviceNames
        }
        elseif ($name -is [string] -and $deviceNames -ccontains $name) {
            $name
        }
        elseif ($group) {
            $group['devices']
        }
        else {
            $Errors.Add("$Unknown « $name »")
        }
    }
}

function Get-ActionError([object] $Action, [object[]] $Devices, [object[]] $Groups) {
    if ($Action -isnot [System.Collections.IDictionary]) {
        return 'ce n''est pas un objet JSON'
    }

    # A misspelled "except" would move the device that had to stay still.
    foreach ($field in $Action.Keys) {
        if (@('target', 'except', 'do', 'position', 'by') -cnotcontains $field) {
            "champ inconnu « $field »"
        }
    }

    $nameErrors = [System.Collections.Generic.List[string]]::new()
    $targetNames = @(Resolve-DeviceName $Action['target'] 'target' 'cible inconnue' $Devices $Groups $nameErrors)
    if ($Action.Contains('except')) {
        $exceptNames = @(Resolve-DeviceName $Action['except'] 'except' 'exception inconnue' $Devices $Groups $nameErrors)
        $targetNames = @($targetNames | Where-Object { $exceptNames -cnotcontains $_ })
        if ($nameErrors.Count -eq 0 -and $targetNames.Count -eq 0) {
            $nameErrors.Add('l''exception ne laisse aucun appareil')
        }
    }
    $nameErrors

    if (@('open', 'close', 'goto', 'favorite', 'raise', 'lower') -cnotcontains $Action['do']) {
        return "action inconnue « $($Action['do']) »"
    }

    if ($Action['do'] -ceq 'goto') {
        $position = $Action['position']
        if (-not (Test-WholeNumber $position)) {
            'position absente ou invalide, nombre entier attendu'
        }
    }
    elseif ($Action.Contains('position')) {
        'position réservée à « goto »'
    }

    if (@('raise', 'lower') -ccontains $Action['do']) {
        $step = $Action['by']
        if (-not (Test-WholeNumber $step) -or $step -lt 1) {
            '« by » absent ou invalide, nombre entier supérieur à 0 attendu'
        }
    }
    elseif ($Action.Contains('by')) {
        '« by » réservé à « raise » et « lower »'
    }

    # For "*", those without a favorite are skipped.
    if ($Action['do'] -ceq 'favorite' -and -not ($Action['target'] -is [string] -and $Action['target'] -ceq '*')) {
        foreach ($device in $Devices) {
            if ($targetNames -ccontains $device['name'] -and -not $device.Contains('favoritePosition')) {
                "« $($device['name']) » n'a pas de position favorite"
            }
        }
    }
}

function Get-ScenarioError([object] $Scenario, [object[]] $Devices, [object[]] $Groups) {
    if ($Scenario -isnot [System.Collections.IDictionary]) {
        return 'ce n''est pas un objet JSON'
    }

    Get-NameError $Scenario['name']

    if ($Scenario['actions'] -isnot [array] -or $Scenario['actions'].Count -eq 0) {
        return 'la liste « actions » est absente ou vide'
    }

    for ($i = 0; $i -lt $Scenario['actions'].Count; $i++) {
        foreach ($actionError in Get-ActionError $Scenario['actions'][$i] $Devices $Groups) {
            "action n° $($i + 1), $actionError"
        }
    }
}

function Get-ScheduleError([object] $Schedule, [object[]] $Scenarios, [bool] $HasLocation) {
    if ($Schedule -isnot [System.Collections.IDictionary]) {
        return 'ce n''est pas un objet JSON'
    }

    # A misspelled "enabled" or "days" would move the devices at the wrong time.
    foreach ($field in $Schedule.Keys) {
        if (@('name', 'scenario', 'at', 'offset', 'notBefore', 'notAfter', 'days', 'random', 'when', 'enabled') -cnotcontains $field) {
            "champ inconnu « $field »"
        }
    }

    Get-NameError $Schedule['name']

    if ($Schedule['scenario'] -isnot [string] -or @($Scenarios | ForEach-Object { $_['name'] }) -cnotcontains $Schedule['scenario']) {
        "scénario inconnu « $($Schedule['scenario']) »"
    }

    if ($SunEvents -ccontains $Schedule['at']) {
        if (-not $HasLocation) {
            "« $($Schedule['at']) » demande la position « location » dans settings.json"
        }

        $offset = $Schedule['offset']
        if ($Schedule.Contains('offset') -and (-not (Test-WholeNumber $offset) -or [Math]::Abs($offset) -gt $MaxOffsetMinutes)) {
            "« offset » invalide, nombre entier de -$MaxOffsetMinutes à $MaxOffsetMinutes attendu"
        }

        $limits = @('notBefore', 'notAfter' | Where-Object { $Schedule.Contains($_) } | ForEach-Object { , $Schedule[$_] })
        if (@($limits | Where-Object { $_ -isnot [string] -or $_ -notmatch $TimePattern }).Count -gt 0) {
            '« notBefore » ou « notAfter » invalide, attendu de 00:00 à 23:59'
        }
        elseif ($limits.Count -eq 2 -and $limits[0] -gt $limits[1]) {
            '« notBefore » est après « notAfter »'
        }
    }
    else {
        if ($Schedule['at'] -isnot [string] -or $Schedule['at'] -notmatch $TimePattern) {
            "heure invalide « $($Schedule['at']) », attendu de 00:00 à 23:59, dawn, sunrise, sunset ou dusk"
        }

        if ($Schedule.Contains('offset') -or $Schedule.Contains('notBefore') -or $Schedule.Contains('notAfter')) {
            '« offset », « notBefore » et « notAfter » sont réservés aux heures du soleil'
        }
    }

    if ($Schedule.Contains('days')) {
        if ($Schedule['days'] -isnot [array] -or $Schedule['days'].Count -eq 0) {
            'la liste « days » est absente ou vide'
        }
        else {
            foreach ($day in $Schedule['days']) {
                if ($DayNames -cnotcontains $day) {
                    "jour inconnu « $day », jours possibles : $($DayNames -join ', ')"
                }
            }
        }
    }

    if ($Schedule.Contains('random')) {
        $random = $Schedule['random']
        if (-not (Test-WholeNumber $random) -or $random -lt 0 -or $random -gt $MaxRandomMinutes) {
            "« random » invalide, nombre entier de 0 à $MaxRandomMinutes attendu"
        }
    }

    if ($Schedule.Contains('when') -and @('home', 'away', 'always') -cnotcontains $Schedule['when']) {
        "« when » invalide « $($Schedule['when']) », valeurs possibles : home, away, always"
    }

    if ($Schedule.Contains('enabled') -and $Schedule['enabled'] -isnot [bool]) {
        '« enabled » invalide, true ou false attendu'
    }
}

function Get-DuplicateError([object[]] $Entries, [string] $Field, [string] $Label, [string] $Kind) {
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
            "$Label en double, « $value » : $Kind n° $($positions -join ', ')"
        }
    }
}

# Returns null when the file is absent or unusable. Only the second case adds an error.
function Read-Configuration([string] $Name, [System.Collections.Generic.List[string]] $Errors) {
    $path = Join-Path $ConfigDirectory "$Name.json"
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        return $null
    }

    try {
        $content = Get-Content -LiteralPath $path -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable -NoEnumerate
    }
    catch {
        $Errors.Add("$Name.json : JSON illisible : $($_.Exception.Message)")
        return $null
    }

    if ($content -isnot [System.Collections.IDictionary]) {
        $Errors.Add("$Name.json : le fichier doit contenir un objet JSON")
        return $null
    }

    if (-not (Test-WholeNumber $content['schemaVersion']) -or $content['schemaVersion'] -ne $SupportedSchemaVersion) {
        $Errors.Add("$Name.json : schemaVersion absent ou non pris en charge, attendu $SupportedSchemaVersion")
    }

    return $content
}

function Read-List([string] $Name, [System.Collections.Generic.List[string]] $Errors) {
    $content = Read-Configuration $Name $Errors
    if ($null -eq $content) {
        return , @()
    }

    if ($content[$Name] -isnot [array]) {
        $Errors.Add("$Name.json : la liste « $Name » est absente")
        return , @()
    }

    return , $content[$Name]
}

function Get-ConfigurationError {
    $fileErrors = [System.Collections.Generic.List[string]]::new()
    $devices = Read-List 'devices' $fileErrors
    $groups = Read-List 'groups' $fileErrors
    $scenarios = Read-List 'scenarios' $fileErrors
    $schedules = Read-List 'schedules' $fileErrors
    $settings = Read-Configuration 'settings' $fileErrors
    $technical = Read-Configuration 'technical' $fileErrors

    if ($null -ne $technical -and $null -ne $technical['maxDevices'] -and $technical['maxDevices'] -cne '*' -and -not ((Test-WholeNumber $technical['maxDevices']) -and $technical['maxDevices'] -ge 1)) {
        $fileErrors.Add('technical.json : réglage « maxDevices » invalide, nombre entier à partir de 1 ou « * » attendu')
    }

    if ($null -ne $technical -and $technical.Contains('debug') -and $technical['debug'] -isnot [bool]) {
        $fileErrors.Add('technical.json : réglage « debug » invalide, true ou false attendu')
    }

    if ($null -ne $technical -and $technical.Contains('sendingMode') -and $SendingModes -cnotcontains $technical['sendingMode']) {
        $fileErrors.Add("technical.json : réglage « sendingMode » invalide, $($SendingModes -join ', ') attendu")
    }

    if ($null -ne $technical -and $technical.Contains('virtualChipSpeed') -and $ChipSpeeds -notcontains $technical['virtualChipSpeed']) {
        $fileErrors.Add("technical.json : réglage « virtualChipSpeed » invalide, valeurs possibles : $($ChipSpeeds -join ', ')")
    }

    if ($null -ne $settings -and $settings.Contains('language') -and $Languages -cnotcontains $settings['language']) {
        $fileErrors.Add("settings.json : langue inconnue « $($settings['language']) », langues possibles : $($Languages -join ', ')")
    }

    if ($null -ne $settings -and $settings.Contains('timeZone') -and $TimeZones -cnotcontains $settings['timeZone']) {
        $fileErrors.Add("settings.json : fuseau inconnu « $($settings['timeZone']) », fuseaux possibles : $($TimeZones -join ', ')")
    }

    # The values are private: they are not shown.
    if ($null -ne $settings -and $settings.Contains('location')) {
        $location = $settings['location']
        if ($location -isnot [System.Collections.IDictionary] -or -not (Test-Degree $location['latitude'] 90) -or -not (Test-Degree $location['longitude'] 180)) {
            $fileErrors.Add('settings.json : position « location » invalide, latitude de -90 à 90 et longitude de -180 à 180 attendues')
        }
    }

    # A name cannot be looked up in an unreadable file: its other errors would only be noise.
    if ($fileErrors.Count -gt 0) {
        return $fileErrors
    }

    # Only objects can be looked up by name: the others are reported below.
    $knownDevices = @($devices | Where-Object { $_ -is [System.Collections.IDictionary] })
    $knownScenarios = @($scenarios | Where-Object { $_ -is [System.Collections.IDictionary] })
    $knownGroups = @($groups | Where-Object { $_ -is [System.Collections.IDictionary] })

    for ($i = 0; $i -lt $devices.Count; $i++) {
        foreach ($entryError in Get-EntryError $devices[$i]) {
            "appareil n° $($i + 1) : $entryError"
        }
    }

    for ($i = 0; $i -lt $groups.Count; $i++) {
        foreach ($groupError in Get-GroupError $groups[$i] $knownDevices) {
            "groupe n° $($i + 1) : $groupError"
        }
    }

    for ($i = 0; $i -lt $scenarios.Count; $i++) {
        foreach ($scenarioError in Get-ScenarioError $scenarios[$i] $knownDevices $knownGroups) {
            "scénario n° $($i + 1) : $scenarioError"
        }
    }

    for ($i = 0; $i -lt $schedules.Count; $i++) {
        foreach ($scheduleError in Get-ScheduleError $schedules[$i] $knownScenarios ($null -ne $settings -and $settings.Contains('location'))) {
            "programmation n° $($i + 1) : $scheduleError"
        }
    }

    Get-DuplicateError $devices 'address' 'adresse' 'appareils'
    Get-DuplicateError $devices 'name' 'nom' 'appareils'
    Get-DuplicateError $groups 'name' 'nom' 'groupes'
    Get-DuplicateError $scenarios 'name' 'nom' 'scénarios'
    Get-DuplicateError $schedules 'name' 'nom' 'programmations'
}

function Send-Configuration([string[]] $Names, [string] $SerialPort) {
    $directory = (Resolve-Path -LiteralPath $ConfigDirectory).ProviderPath
    $deployment = @{
        serialport = $SerialPort
        files      = @($Names | ForEach-Object { @{ DestinationFilePath = "I:\$_"; SourceFilePath = (Join-Path $directory $_) } })
    }
    $deploymentPath = Join-Path ([System.IO.Path]::GetTempPath()) "devices-deploy-$([guid]::NewGuid()).json"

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

if (-not (Test-Path -LiteralPath (Join-Path $ConfigDirectory 'devices.json') -PathType Leaf)) {
    Write-Host "Fichier introuvable : $(Join-Path $ConfigDirectory 'devices.json')" -ForegroundColor Red
    Write-Host 'Copiez config/devices.example.json vers config/devices.json, puis remplacez les volets par les vôtres.'
    exit 1
}

$configurationErrors = @(Get-ConfigurationError)

if ($configurationErrors.Count -gt 0) {
    Write-Host 'Configuration refusée :' -ForegroundColor Red
    foreach ($configurationError in $configurationErrors) {
        Write-Host "- $configurationError"
    }
    exit 1
}

Write-Host 'Configuration valide.' -ForegroundColor Green

$allDevices = Read-List 'devices' ([System.Collections.Generic.List[string]]::new())
$technical = Read-Configuration 'technical' ([System.Collections.Generic.List[string]]::new())
$maxDevices = $null -eq $technical ? $DefaultMaxDevices : $technical['maxDevices'] ?? $DefaultMaxDevices
if ($maxDevices -eq '*') {
    $maxDevices = [int]::MaxValue
}

$ignoredDevices = @($allDevices | Select-Object -Skip $maxDevices)
if ($ignoredDevices.Count -gt 0) {
    $names = ($ignoredDevices | ForEach-Object { "« $($_['name']) »" }) -join ', '
    Write-Host "Attention, $maxDevices appareils au maximum. Le boîtier ignorera : $names." -ForegroundColor Yellow
}

$presentNames = @()
foreach ($fileName in $FileNames) {
    if (Test-Path -LiteralPath (Join-Path $ConfigDirectory $fileName) -PathType Leaf) {
        $presentNames += $fileName
    }
    else {
        Write-Host "$fileName absent : il ne sera pas envoyé, et une ancienne version resterait sur le boîtier."
    }
}

if (-not $ValidateOnly) {
    Send-Configuration $presentNames $Port
    Write-Host "Envoyé : $($presentNames -join ', '). Redémarrez le boîtier." -ForegroundColor Green
}
