#Requires -Version 7.0
<#
.SYNOPSIS
Starts the application on an emulated ESP32-S3, with the real nanoFramework firmware. See docs/VIRTUAL-CHIP.md.

.DESCRIPTION
Without -WithModule: starts Shutters.Box and waits for "Hello World".
With -WithModule: starts tests/Shutters.VirtualChip, connected to a fake Zigbee module, with two shutters and a light.
With -LoadTest: starts tests/Shutters.LoadTest, with -DeviceCount devices, and shows the peaks. Beyond -MaxDevices,
it checks that the box keeps the first ones. Raise both to find what the chip can hold.
With -HouseTest: the everyday use of a house of 10 shutters, with orders for 1, 2, 3, 5 then 10 of them.
With -WithRadio: the same program, connected to three lights on an emulated Zigbee network.

.EXAMPLE
./scripts/run-on-virtual-chip.ps1

.EXAMPLE
./scripts/run-on-virtual-chip.ps1 -WithModule

.EXAMPLE
./scripts/run-on-virtual-chip.ps1 -WithRadio

.EXAMPLE
./scripts/run-on-virtual-chip.ps1 -LoadTest -DeviceCount 25

.EXAMPLE
./scripts/run-on-virtual-chip.ps1 -LoadTest -DeviceCount 25 -SendingMode group

.EXAMPLE
./scripts/run-on-virtual-chip.ps1 -HouseTest
#>
[CmdletBinding()]
param(
    [switch] $WithModule,

    [switch] $WithRadio,

    [switch] $LoadTest,

    [switch] $HouseTest,

    # Nothing or "*": as many as -MaxDevices.
    [ValidatePattern('^(\*|[1-9][0-9]{0,3})$')]
    [string] $DeviceCount = '*',

    # Written in technical.json by the load test. By default: the value of config/technical.json, or 200. "*" there also means 200 here:
    # no test without a limit on a PC.
    [ValidateRange(1, 2000)]
    [int] $MaxDevices,

    # Written in technical.json by the load test and the house test.
    [ValidateSet('oneByOne', 'severalAtOnce', 'group')]
    [string] $SendingMode = 'oneByOne',

    # Written in technical.json by the load test and the house test: debug mode. It slows the chip down.
    [switch] $ShowDetails,

    # Holds the chip at this number of million instructions per second. 0: the speed of this PC.
    # By default: "virtualChipSpeed" of config/technical.json, or 0.
    [ValidateSet(0, 125, 250)]
    [int] $ChipSpeed,

    # Holds the extracted downloads: qemu/ and firmware/, and also renode/ and radio/ for the radio.
    [string] $ToolsDirectory = (Join-Path $PSScriptRoot '../.virtual-chip'),

    [int] $TimeoutSeconds = 300
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'virtual-radio.ps1')

$Root = Split-Path $PSScriptRoot
$TechnicalPath = "$Root/config/technical.json"
$technical = (Test-Path $TechnicalPath) ? (Get-Content $TechnicalPath -Raw | ConvertFrom-Json) : $null

if (-not $PSBoundParameters.ContainsKey('MaxDevices')) {
    $MaxDevices = $technical.maxDevices -in $null, '*' ? 200 : $technical.maxDevices
}

if ($HouseTest) {
    $DeviceCount = 10
}
elseif ($DeviceCount -eq '*') {
    $DeviceCount = $MaxDevices
}

if (-not $PSBoundParameters.ContainsKey('ChipSpeed')) {
    $ChipSpeed = $technical.virtualChipSpeed ?? 0
}

$FirmwareVersion = '1.18.0.119'
$FirmwareHash = 'A4F68A8D55E82F7741C91562C49F9769E3874E14D091760FDC030EA42F1B596F'
$FlashSize = 8MB
$ApplicationOffset = 0x1B0000
$ApplicationMaxSize = 0x2E0000

# The emulator has neither the analog converter nor the Wi-Fi, and the firmware waits for both without end at startup.
# Offsets in nanoCLR.bin, valid for this version only.
$Patches = @(
    # The loop that waits for the end of an analog conversion: no more wait.
    @{ Offset = 0xA0433; Old = 0x16, 0x19, 0xFF; New = 0xF0, 0x20, 0x00 }
    # Start of the Wi-Fi: answers "failed" at once, as the firmware does when the Wi-Fi is disabled.
    @{ Offset = 0x57A93; Old = 0x25, 0xCA, 0xFF, 0x71; New = 0x7C, 0xF2, 0x1D, 0xF0 }
)

function Get-RequiredFile([string] $Path, [string] $Advice) {
    if (-not (Test-Path $Path -PathType Leaf)) {
        throw "Fichier absent : $Path. $Advice"
    }

    return (Resolve-Path $Path).Path
}

# An ESP32 image ends with a XOR checksum, then the SHA-256 of all that precedes.
function Update-ImageHash([byte[]] $Image) {
    $length = $Image.Length - 32
    [System.Security.Cryptography.SHA256]::HashData([byte[]] $Image[0..($length - 1)]).CopyTo($Image, $length)
}

function Get-PatchedFirmware([string] $Path) {
    if ((Get-FileHash $Path).Hash -ne $FirmwareHash) {
        throw "Ce firmware n'est pas la version $FirmwareVersion : les deux modifications ne seraient pas au bon endroit."
    }

    $image = [System.IO.File]::ReadAllBytes($Path)
    $checksum = $image.Length - 33
    foreach ($patch in $Patches) {
        for ($i = 0; $i -lt $patch.Old.Count; $i++) {
            $offset = $patch.Offset + $i
            if ($image[$offset] -ne $patch.Old[$i]) {
                throw "Octet inattendu dans le firmware, à la position $offset."
            }

            $image[$offset] = $patch.New[$i]
            $image[$checksum] = $image[$checksum] -bxor $patch.Old[$i] -bxor $patch.New[$i]
        }
    }

    Update-ImageHash $image
    return , $image
}

function Get-Bootloader([string] $Path) {
    $image = [System.IO.File]::ReadAllBytes($Path)
    # Size of the flash in the header, as the flashing tool writes it: 3 means 8 MB.
    $image[3] = ($image[3] -band 0x0F) -bor 0x30
    Update-ImageHash $image
    return , $image
}

function New-FlashImage([string] $Path, [string] $Firmware, [string] $Application) {
    $applicationBytes = [System.IO.File]::ReadAllBytes($Application)
    if ($applicationBytes.Length -gt $ApplicationMaxSize) {
        throw "Programme trop grand : $($applicationBytes.Length) octets, $ApplicationMaxSize au maximum."
    }

    $flash = [byte[]]::new($FlashSize)
    [Array]::Fill($flash, [byte] 0xFF)
    (Get-Bootloader "$Firmware/bootloader.bin").CopyTo($flash, 0)
    [System.IO.File]::ReadAllBytes("$Firmware/partitions_8mb.bin").CopyTo($flash, 0x8000)
    (Get-PatchedFirmware "$Firmware/nanoCLR.bin").CopyTo($flash, 0x10000)
    $applicationBytes.CopyTo($flash, $ApplicationOffset)
    [System.IO.File]::WriteAllBytes($Path, $flash)
}

# CRC-16/CCITT-FALSE, as in ZigbeeModuleFrame.
function Get-Crc([string] $Text) {
    $crc = 0xFFFF
    foreach ($value in [System.Text.Encoding]::ASCII.GetBytes($Text)) {
        $crc = $crc -bxor ([int] $value -shl 8)
        for ($bit = 0; $bit -lt 8; $bit++) {
            $crc = ($crc -band 0x8000) ? ((($crc -shl 1) -bxor 0x1021) -band 0xFFFF) : (($crc -shl 1) -band 0xFFFF)
        }
    }

    return $crc.ToString('X4')
}

function Send-Frame([System.IO.Stream] $Stream, [string] $Content) {
    Write-Host "  module > $Content" -ForegroundColor DarkGray
    $Stream.Write([System.Text.Encoding]::ASCII.GetBytes("`$$Content*$(Get-Crc $Content)`n"))
}

# The answer to a search: one line per device, then their number.
function Send-Found([System.IO.Stream] $Stream, [hashtable] $Types) {
    foreach ($address in $Types.Keys | Sort-Object) {
        Send-Frame $Stream "FOUND $address $($Types[$address])"
    }

    Send-Frame $Stream "FOUND - $($Types.Count)"
}

function Read-Frame([string] $Line) {
    if ($Line -notmatch '\$(?<content>[^$*]+)\*(?<crc>[0-9A-F]{4})$' -or (Get-Crc $Matches.content) -ne $Matches.crc) {
        throw "Trame invalide reçue par le faux module : $Line"
    }

    Write-Host "  puce   > $($Matches.content)" -ForegroundColor DarkGray
    return $Matches.content
}

function Invoke-ModuleRequest([System.IO.Stream] $Stream, [hashtable] $Shutters, [string] $Content) {
    $type, $number, $address, $target = $Content -split ' '
    if ($type -eq 'HELLO') {
        Send-Frame $Stream "READY $number 1 00124B00000000F0"
        return
    }

    if ($type -eq 'LOAD') {
        Send-Frame $Stream "LOAD $DeviceCount $MaxDevices $SendingMode $($HouseTest ? 1 : 0) $($ShowDetails ? 1 : 0)"
        return
    }

    if ($type -eq 'SCAN') {
        Send-Frame $Stream "OK $number"
        Send-Found $Stream @{ '00124B0000000001' = 'shutter'; '00124B0000000002' = 'shutter'; '00124B0000000003' = 'light' }
        return
    }

    if ($type -eq 'MEMBER') {
        $Groups[$target] = @($Groups[$target]) + $address
        Send-Frame $Stream "OK $number"
        return
    }

    if ($type -in 'GOPEN', 'GCLOSE', 'GSTOP', 'GGOTO') {
        foreach ($member in $Groups[$address] | Where-Object { $_ }) {
            $shutter = $Shutters[$member]
            $shutter.Target = switch ($type) { 'GOPEN' { 100 } 'GCLOSE' { 0 } 'GSTOP' { $shutter.Position } 'GGOTO' { [int] $target } }
        }

        Send-Frame $Stream "OK $number"
        return
    }

    if ($address -eq $MissingAddress) {
        Send-Frame $Stream "ERR $number UNREACH"
        return
    }

    if (-not $Shutters.ContainsKey($address)) {
        $Shutters[$address] = @{ Position = 100; Target = 100 }
    }

    $shutter = $Shutters[$address]
    if ($shutter.IsCut) {
        Send-Frame $Stream "ERR $number UNREACH"
        return
    }

    switch ($type) {
        'READ' { Send-Frame $Stream "VALUE $number $($shutter.Position) S"; return }
        'OPEN' { $shutter.Target = 100 }
        'CLOSE' { $shutter.Target = 0 }
        'STOP' { $shutter.Target = $shutter.Position }
        'GOTO' { $shutter.Target = [int] $target }
        default { Send-Frame $Stream "ERR $number BADREQ"; return }
    }

    Send-Frame $Stream "OK $number"
}

# What a person does in the house, asked for by the program: "couper 2", "rétablir 2", "télécommande 1 70".
function Invoke-ModuleAction([hashtable] $Shutters, [string] $Action) {
    $verb, $index, $position = $Action -split ' '
    $shutter = $Shutters["00124B000000000$index"]
    switch ($verb) {
        'couper' { $shutter.IsCut = $true }
        'rétablir' { $shutter.IsCut = $false }
        'télécommande' { $shutter.Target = [int] $position }
        default { throw "Action inconnue : $Action" }
    }
}

function Move-Shutters([System.IO.Stream] $Stream, [hashtable] $Shutters) {
    foreach ($address in $Shutters.Keys | Sort-Object) {
        $shutter = $Shutters[$address]
        $gap = $shutter.Target - $shutter.Position
        if ($gap -ne 0) {
            $shutter.Position += [Math]::Clamp($gap, -25, 25)
            $movement = $shutter.Position -eq $shutter.Target ? 'S' : ($gap -gt 0 ? 'O' : 'C')
            Send-Frame $Stream "STATE $address $($shutter.Position) $movement"
        }
    }
}

# QEMU keeps the file open while it writes.
function Read-Console([string] $Path) {
    if (-not (Test-Path $Path)) {
        return ''
    }

    $file = [System.IO.File]::Open($Path, 'Open', 'Read', 'ReadWrite')
    try {
        $text = [System.IO.StreamReader]::new($file).ReadToEnd()
    }
    finally {
        $file.Dispose()
    }

    # What comes before is the bootloader. The zeros belong to the debugger of Visual Studio.
    $start = $text.IndexOf('at offset 0x10000')
    return $start -lt 0 ? '' : ($text.Substring($start + 17) -replace "`0|[\x01-\x08]|NFPKTV1").Trim()
}

# Written in the configuration of tests/Shutters.VirtualChip, but on no network.
$MissingAddress = '00124B0000000009'
# Members of each group of the network, by number.
$Groups = @{}
$hasWire = $WithModule -or $WithRadio -or $LoadTest -or $HouseTest
$project = $LoadTest -or $HouseTest ? 'tests/Shutters.LoadTest' : ($hasWire ? 'tests/Shutters.VirtualChip' : 'src/Shutters.Box')
$name = Split-Path $project -Leaf
$success = $hasWire ? 'ESSAI RÉUSSI' : 'Hello World'
$failure = 'ESSAI EN ÉCHEC'

$advice = 'Voir docs/VIRTUAL-CHIP.md.'
$qemu = Get-RequiredFile "$ToolsDirectory/qemu/bin/qemu-system-xtensa.exe" $advice
$firmware = Split-Path (Get-RequiredFile "$ToolsDirectory/firmware/nanoCLR.bin" $advice)
$application = Get-RequiredFile "$Root/$project/bin/Debug/$name.bin" 'Lancer d''abord scripts/build-and-test.ps1.'

$work = Join-Path ([System.IO.Path]::GetTempPath()) "virtual-chip-$PID"
New-Item $work -ItemType Directory | Out-Null
$console = Join-Path $work 'console.txt'
$process = $null
$listener = $null
$client = $null
$radio = $null
try {
    New-FlashImage (Join-Path $work 'flash.bin') $firmware $application

    $arguments = @(
        '-display', 'none', '-monitor', 'none', '-machine', 'esp32s3', '-m', '8M'
        '-global', 'driver=ssi_psram,property=is_octal,value=true'
        '-drive', 'file=flash.bin,if=mtd,format=raw'
        '-serial', 'file:console.txt')
    if ($ChipSpeed) {
        # 2^3 nanoseconds per instruction for 125, 2^2 for 250.
        $arguments += '-icount', "shift=$($ChipSpeed -eq 125 ? 3 : 2)"
    }

    if ($WithRadio) {
        $radio = Start-Radio $ToolsDirectory $work
        Join-Network $radio
    }

    if ($hasWire) {
        # This PC only, on a free port chosen by Windows.
        $listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 0)
        $listener.Start()
        $arguments += '-serial', "tcp:127.0.0.1:$($listener.LocalEndpoint.Port)"
    }

    $process = Start-Process $qemu $arguments -WorkingDirectory $work -PassThru -NoNewWindow `
        -RedirectStandardOutput "$work/qemu.txt" -RedirectStandardError "$work/qemu-errors.txt"

    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    $shutters = @{}
    $received = ''
    $nextMove = 0
    $actionCount = 0
    $text = ''
    while ($watch.Elapsed.TotalSeconds -lt $TimeoutSeconds -and -not $process.HasExited) {
        if ($listener -and -not $client -and $listener.Pending()) {
            $client = $listener.AcceptTcpClient()
            Send-Frame $client.GetStream() 'BOOT'
        }

        while ($client -and $client.Available -gt 0) {
            $value = $client.GetStream().ReadByte()
            if ($value -eq 10) {
                $request = Read-Frame $received
                if ($radio) {
                    Invoke-RadioRequest $client.GetStream() $radio $request
                }
                else {
                    Invoke-ModuleRequest $client.GetStream() $shutters $request
                }

                $received = ''
            }
            else {
                $received += [char] $value
            }
        }

        if ($watch.ElapsedMilliseconds -ge $nextMove) {
            $nextMove = $watch.ElapsedMilliseconds + 500
            if ($client -and $radio) {
                Watch-Lights $client.GetStream() $radio
            }
            elseif ($client) {
                Move-Shutters $client.GetStream() $shutters
            }

            $text = Read-Console $console
            if ($text.Contains($success) -or $text.Contains($failure)) {
                break
            }

            $actions = [regex]::Matches($text, '(?m)^ACTION : (.+?)\r?$')
            for (; $actionCount -lt $actions.Count; $actionCount++) {
                $action = $actions[$actionCount].Groups[1].Value
                Write-Host "  maison > $action" -ForegroundColor DarkGray
                if ($radio) {
                    Invoke-RadioAction $radio $action
                }
                else {
                    Invoke-ModuleAction $shutters $action
                }
            }
        }

        Start-Sleep -Milliseconds 10
    }

    Write-Host "`n$text`n"
    if (-not $text.Contains($success)) {
        Get-Content "$work/qemu-errors.txt" | Write-Host
        throw "« $success » n'est pas apparu en $([int] $watch.Elapsed.TotalSeconds) s."
    }

    Write-Host "Réussi en $([int] $watch.Elapsed.TotalSeconds) s sur la puce simulée."
}
finally {
    if ($process -and -not $process.HasExited) {
        $process.Kill()
        $process.WaitForExit()
    }

    if ($client) { $client.Dispose() }
    if ($listener) { $listener.Stop() }
    if ($radio) { Stop-Radio $radio }
    Remove-Item $work -Recurse
}
