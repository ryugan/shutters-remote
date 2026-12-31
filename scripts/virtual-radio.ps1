#Requires -Version 7.0
# Functions of run-on-virtual-chip.ps1 -WithRadio. Renode emulates four radio chips on one Zigbee network: a
# coordinator, which receives our orders, and three dimmable lights: two play shutters, the last one plays itself.
# See docs/VIRTUAL-CHIP.md.

$LightHash = '06932F7E440ED86A9863E7C17BD5F482ACA9CF000E1B149A2F96EA3A2BD4C461'
$LightCount = 3
# A real device says what it is. These three are the same, so the script decides.
$RealLightIndex = 3
# One second for the lights, about six for us: four emulated chips run slower than the clock.
$FullTravelTenths = 10
# An answer takes a fraction of a second. Two waits in a row stay under the 4 seconds of the box.
$RadioTimeoutSeconds = 1.5
# A light, like a motor, starts a moment after it accepts the order.
$SettledSeconds = 1
$IdleReadingSeconds = 2

# 255 means "unknown" in Zigbee, so a level stops at 254. Only the minimum depends on the type of the device.
$MaxLevel = 254
$ShutterMinLevel = 0
$LightMinLevel = 1

function ConvertTo-Level([int] $Position, [int] $MinLevel) {
    return $MinLevel + [int] [Math]::Round($Position * ($MaxLevel - $MinLevel) / 100)
}

function ConvertFrom-Level([int] $Level, [int] $MinLevel) {
    return [Math]::Clamp([int] [Math]::Round(($Level - $MinLevel) * 100 / ($MaxLevel - $MinLevel)), 0, 100)
}

function Get-FreePorts([int] $Count) {
    $listeners = 1..$Count | ForEach-Object { [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 0) }
    $listeners | ForEach-Object { $_.Start() }
    $listeners | ForEach-Object { $_.LocalEndpoint.Port }
    $listeners | ForEach-Object { $_.Stop() }
}

function New-RadioScript([string] $Path, [string] $Light, [string] $Received, [int[]] $Ports) {
    $light = $Light -replace '\\', '/'
    $received = $Received -replace '\\', '/'
    $text = @"
emulation SetGlobalSerialExecution true
emulation SetGlobalQuantum "0.000020"
emulation CreateIEEE802_15_4Medium "wireless"
logLevel 3

"@
    # The program of the light has two functions that need hardware missing here: they are skipped, as in the tests of
    # Renode. The console does not show the answers of the other chips, so the coordinator copies them to a file.
    for ($i = 0; $i -lt $Ports.Count; $i++) {
        $text += @"
mach create "node$i"
machine LoadPlatformDescription @platforms/boards/silabs/brd4186c.repl
sysbus LoadELF @$light
cpu AddHook ``sysbus GetSymbolAddress "sl_zigbee_af_main_init_cb"`` "cpu.SetRegisterUlong(0, 0); cpu.PC = cpu.LR"
cpu AddHook ``sysbus GetSymbolAddress "sl_zigbee_af_stack_status_cb"`` "cpu.SetRegisterUlong(0, 0); cpu.PC = cpu.LR"

"@
        if ($i -eq 0) {
            $text += @"
cpu AddHook ``sysbus GetSymbolAddress "sl_zigbee_af_pre_message_received_cb"``
"""
message = cpu.GetRegister(0).RawValue
payload = cpu.Bus.ReadDoubleWord(message + 8)
length = cpu.Bus.ReadWord(message + 12)
source = cpu.Bus.ReadWord(message + 14)
data = ' '.join(['%02X' % cpu.Bus.ReadByte(payload + i) for i in range(min(length, 32))])
output = open('$received', 'a')
output.write('0x%04X %s\n' % (source, data))
output.close()
"""
cpu AddHook ``sysbus GetSymbolAddress "sl_zigbee_af_pre_zdo_message_received_cb"``
"""
frame = cpu.GetRegister(1).RawValue
payload = cpu.GetRegister(2).RawValue
length = cpu.GetRegister(3).RawValue & 0xFFFF
source = cpu.GetRegister(0).RawValue & 0xFFFF
data = ' '.join(['%02X' % cpu.Bus.ReadByte(payload + i) for i in range(min(length, 100))])
output = open('$received.zdo', 'a')
output.write('0x%04X %04X %s\n' % (source, cpu.Bus.ReadWord(frame + 2), data))
output.close()
"""

"@
        }

        $text += @"
macro reset
"""
sysbus LoadSymbolsFrom @$light
cpu VectorTableOffset ``sysbus GetSymbolAddress "__Vectors"``
"""
runMacro `$reset
connector Connect sysbus.radio wireless
emulation CreateServerSocketTerminal $($Ports[$i]) "console$i" false
connector Connect sysbus.eusart0 console$i
mach clear

"@
    }

    [System.IO.File]::WriteAllText($Path, "$text`nstart`n")
}

function Connect-Console([int] $Port, [System.Diagnostics.Process] $Process) {
    $end = [DateTime]::UtcNow.AddSeconds(30)
    while ([DateTime]::UtcNow -lt $end -and -not $Process.HasExited) {
        try {
            $client = [System.Net.Sockets.TcpClient]::new('127.0.0.1', $Port)
            return @{ Client = $client; Stream = $client.GetStream(); Text = '' }
        }
        catch [System.Net.Sockets.SocketException] {
            Start-Sleep -Milliseconds 300
        }
    }

    throw 'Renode ne démarre pas.'
}

function Send-ConsoleLine([hashtable] $Console, [string] $Line) {
    $Console.Text = ''
    $Console.Stream.Write([System.Text.Encoding]::ASCII.GetBytes("$Line`r`n"))
}

function Wait-Console([hashtable] $Console, [string] $Pattern, [int] $Seconds = 40) {
    $buffer = [byte[]]::new(4096)
    $end = [DateTime]::UtcNow.AddSeconds($Seconds)
    while ([DateTime]::UtcNow -lt $end) {
        while ($Console.Client.Available -gt 0) {
            $count = $Console.Stream.Read($buffer, 0, $buffer.Length)
            $Console.Text += [System.Text.Encoding]::ASCII.GetString($buffer, 0, $count)
        }

        if ($Console.Text -match $Pattern) {
            return $Matches
        }

        Start-Sleep -Milliseconds 10
    }

    throw "Puce radio simulée : « $Pattern » attendu, reçu :`n$($Console.Text)"
}

function Start-Radio([string] $ToolsDirectory, [string] $Work) {
    $renode = Get-RequiredFile "$ToolsDirectory/renode/renode.exe" 'Voir docs/VIRTUAL-CHIP.md.'
    $light = Get-RequiredFile "$ToolsDirectory/radio/light.out" 'Voir docs/VIRTUAL-CHIP.md.'
    if ((Get-FileHash $light).Hash -ne $LightHash) {
        throw 'Le programme de la lampe simulée n''est pas la version attendue.'
    }

    $received = "$Work/received.txt"
    [System.IO.File]::WriteAllText($received, '')
    [System.IO.File]::WriteAllText("$received.zdo", '')
    $ports = Get-FreePorts ($LightCount + 1)
    New-RadioScript "$Work/radio.resc" $light $received $ports

    $radio = @{ Received = $received; Read = 0; Ports = $ports; Consoles = @(); Lights = @{} }
    $script = "$Work/radio.resc" -replace '\\', '/'
    # Without a window, and without waiting for the keyboard.
    $radio.MonitorPort = Get-FreePorts 1
    $radio.Process = Start-Process $renode @('--disable-xwt', '--plain', '-P', $radio.MonitorPort, '-e', "`"include @$script`"") `
        -WorkingDirectory (Split-Path $renode) -PassThru -NoNewWindow `
        -RedirectStandardOutput "$Work/renode.txt" -RedirectStandardError "$Work/renode-errors.txt"
    return $radio
}

function Join-Network([hashtable] $Radio) {
    $Radio.Consoles = @($Radio.Ports | ForEach-Object { Connect-Console $_ $Radio.Process })
    foreach ($console in $Radio.Consoles) {
        Send-ConsoleLine $console ''
        Wait-Console $console 'z3_light>' | Out-Null
    }

    $coordinator = $Radio.Consoles[0]
    Send-ConsoleLine $coordinator 'plugin network-creator form 0 0xABCD 0 15'
    $Radio.Address = (Wait-Console $coordinator 'NETWORK_UP (0x[0-9A-F]{4})')[1]
    Send-ConsoleLine $coordinator 'plugin network-creator-security open-network'
    Wait-Console $coordinator 'NETWORK_OPENED' | Out-Null
    Write-Host 'Réseau Zigbee simulé créé.'

    for ($i = 1; $i -le $LightCount; $i++) {
        Send-ConsoleLine $Radio.Consoles[$i] 'plugin network-steering start 1'
    }

    for ($i = 1; $i -le $LightCount; $i++) {
        $address = (Wait-Console $Radio.Consoles[$i] 'NETWORK_UP (0x[0-9A-F]{4})')[1]
        Wait-Console $Radio.Consoles[$i] 'Join network complete: 0x00' | Out-Null
        # The addresses of the shutters in tests/Shutters.VirtualChip.
        $Radio.Lights["00124B000000000$i"] = @{
            Address = $address; Position = $null; Goal = $null; Movement = 'S'; SilenceCount = 0
            IsRealLight = $i -eq $RealLightIndex
            MinLevel = $i -eq $RealLightIndex ? $LightMinLevel : $ShutterMinLevel
            ChangedAt = [DateTime]::UtcNow; ReadAt = [DateTime]::UtcNow
        }
        Write-Host "Lampe $i entrée dans le réseau, adresse $address."
    }
}

# A file that Renode is still writing.
function Read-SharedFile([string] $Path) {
    $file = [System.IO.File]::Open($Path, 'Open', 'Read', 'ReadWrite')
    try {
        return [System.IO.StreamReader]::new($file).ReadToEnd()
    }
    finally {
        $file.Dispose()
    }
}

# Asks a device about itself or its neighbors. Empty when nothing comes, or when it refuses.
function Invoke-Discovery([hashtable] $Radio, [string] $Address, [string] $Command, [string] $Cluster) {
    $path = "$($Radio.Received).zdo"
    $start = (Read-SharedFile $path).Length
    Send-ConsoleLine $Radio.Consoles[0] $Command
    $end = [DateTime]::UtcNow.AddSeconds(2 * $RadioTimeoutSeconds)
    while ([DateTime]::UtcNow -lt $end) {
        # Number of the message, status 00, then the answer.
        if ((Read-SharedFile $path).Substring($start) -match "(?m)^$Address $Cluster [0-9A-F]{2} 00 (.*)`n") {
            return -split $Matches[1]
        }

        Start-Sleep -Milliseconds 10
    }

    return @()
}

# As the real module will do: asks each device for its neighbors, until nobody is new, then what it is. Only questions,
# which change nothing on the network. A sleeping remote does not answer, but its neighbors know it.
function Find-Devices([hashtable] $Radio) {
    $known = [System.Collections.Generic.List[string]]::new()
    $known.Add($Radio.Address)
    for ($i = 0; $i -lt $known.Count; $i++) {
        $first = 0
        do {
            # Total, first and number of neighbors in this answer, then 22 bytes for each.
            $answer = @(Invoke-Discovery $Radio $known[$i] "zdo mgmt-lqi $($known[$i]) $first" '8031')
            $count = $answer.Count -ge 3 ? [Convert]::ToInt32($answer[2], 16) : 0
            for ($neighbor = 0; $neighbor -lt $count; $neighbor++) {
                $offset = 3 + 22 * $neighbor + 16
                $address = "0x$($answer[$offset + 1])$($answer[$offset])"
                if (-not $known.Contains($address)) {
                    $known.Add($address)
                }
            }

            $first += $count
        } while ($count -gt 0 -and $first -lt [Convert]::ToInt32($answer[0], 16))
    }

    $types = @{}
    foreach ($address in $known | Select-Object -Skip 1) {
        # Address, length, endpoint and profile, then the type of the device.
        $answer = @(Invoke-Discovery $Radio $address "zdo simple $address 1" '8004')
        $type = $answer.Count -ge 8 ? "$($answer[7])$($answer[6])" : ''
        $name = $Radio.Lights.Keys | Where-Object { $Radio.Lights[$_].Address -eq $address }
        $types[$name] = switch ($type) { '0202' { 'shutter' } { $_ -in '0100', '0101' } { 'light' } default { 'other' } }
    }

    return $types
}

# Sends a Zigbee command and waits for the answer of the light. Empty when nothing comes.
function Invoke-Zigbee([hashtable] $Radio, [string] $Address, [string] $Command) {
    $coordinator = $Radio.Consoles[0]
    Send-ConsoleLine $coordinator $Command
    # The second byte is the number of the message, found again in the answer.
    $number = (Wait-Console $coordinator 'buffer: [0-9A-F]{2} ([0-9A-F]{2}) ')[1]
    Send-ConsoleLine $coordinator "send $Address 1 1"

    $end = [DateTime]::UtcNow.AddSeconds($RadioTimeoutSeconds)
    while ([DateTime]::UtcNow -lt $end) {
        $text = Read-SharedFile $Radio.Received

        # Only what is new, since the numbers soon come back. A character, not a text: .NET does not find the text "`n"
        # inside a Windows end of line.
        if ($text.Substring($Radio.Read) -match "(?m)^$Address [0-9A-F]{2} $number (.*)`n") {
            $Radio.Read = $text.LastIndexOf([char] 10) + 1
            return -split $Matches[1]
        }

        Start-Sleep -Milliseconds 10
    }

    return @()
}

function Read-LightPosition([hashtable] $Radio, [hashtable] $Light) {
    # Command 01, attribute 0000, status 00, type, value.
    $answer = @(Invoke-Zigbee $Radio $Light.Address 'zcl global read 8 0')
    $isOff = $false
    if ($Light.IsRealLight -and $answer.Count -ge 6) {
        # A light that is off keeps its level in memory.
        $answer = @($answer[5]) + @(Invoke-Zigbee $Radio $Light.Address 'zcl global read 6 0')
        $isOff = $answer.Count -ge 7 -and $answer[6] -eq '00'
        $answer = @($answer | Select-Object -Skip 1 -First 5) + $answer[0]
    }

    $Light.ReadAt = [DateTime]::UtcNow
    if ($answer.Count -lt 6 -or $answer[0] -ne '01' -or $answer[3] -ne '00') {
        $Light.SilenceCount++
        return $null
    }

    $Light.SilenceCount = 0
    $position = $isOff ? 0 : (ConvertFrom-Level ([Convert]::ToInt32($answer[5], 16)) $Light.MinLevel)
    $Light.Position ??= $position
    return $position
}

function Get-OrderReply([string] $Number, [string[]] $Answer) {
    # Command 0B, order, status.
    if ($Answer.Count -lt 3 -or $Answer[0] -ne '0B') {
        return "ERR $Number UNREACH"
    }

    return $Answer[2] -eq '00' ? "OK $Number" : "ERR $Number REFUSED $($Answer[2])"
}

# What the firmware of the ESP32-H2 will do: from our messages to Zigbee, and back.
function Invoke-RadioRequest([System.IO.Stream] $Stream, [hashtable] $Radio, [string] $Content) {
    $type, $number, $address, $target = $Content -split ' '
    if ($type -eq 'HELLO') {
        Send-Frame $Stream "READY $number 1 00124B00000000F0"
        return
    }

    if ($type -eq 'SCAN') {
        Send-Frame $Stream "OK $number"
        Send-Found $Stream (Find-Devices $Radio)
        return
    }

    $light = $Radio.Lights[$address]
    if (-not $light) {
        Send-Frame $Stream "ERR $number UNREACH"
        return
    }

    $position = Read-LightPosition $Radio $light
    if ($null -eq $position) {
        Send-Frame $Stream "ERR $number UNREACH"
        return
    }

    if ($type -eq 'READ') {
        Send-Frame $Stream "VALUE $number $position $($light.Movement)"
        return
    }

    if ($type -eq 'STOP') {
        $answer = @(Invoke-Zigbee $Radio $light.Address 'zcl level-control stop 1 1')
        $goal = $null
    }
    else {
        $goal = switch ($type) { 'OPEN' { 100 } 'CLOSE' { 0 } 'GOTO' { [int] $target } }
        $time = [int] ([Math]::Abs($goal - $position) * $FullTravelTenths / 100)
        # For a real light, the order that also switches on, and off at level 0.
        $level = $light.IsRealLight -and $goal -eq 0 ? 0 : (ConvertTo-Level $goal $light.MinLevel)
        $order = $light.IsRealLight ? "o-mv-to-level $level $time" : "mv-to-level $level $time 1 1"
        $answer = @(Invoke-Zigbee $Radio $light.Address "zcl level-control $order")
    }

    $reply = Get-OrderReply $number $answer
    Send-Frame $Stream $reply
    if ($reply.StartsWith('OK')) {
        $light.Goal = $goal
        $light.Movement = $null -eq $goal -or $goal -ge $position ? 'O' : 'C'
        $light.ChangedAt = [DateTime]::UtcNow
    }
}

# Tells the box where the lights are. A light at rest is read too, since someone else may move it, but one that does
# not answer twice in a row waits for the next request of the box: each silence costs time. One alone means nothing,
# the radio loses a message now and then.
function Watch-Lights([System.IO.Stream] $Stream, [hashtable] $Radio) {
    foreach ($address in $Radio.Lights.Keys | Sort-Object) {
        $light = $Radio.Lights[$address]
        $rest = ([DateTime]::UtcNow - $light.ReadAt).TotalSeconds
        if ($light.SilenceCount -ge 2 -or ($light.Movement -eq 'S' -and $rest -lt $IdleReadingSeconds)) {
            continue
        }

        $position = Read-LightPosition $Radio $light
        if ($null -eq $position) {
            continue
        }

        $before = "$($light.Position) $($light.Movement)"
        if ($position -ne $light.Position) {
            $light.Movement = $position -gt $light.Position ? 'O' : 'C'
            $light.ChangedAt = [DateTime]::UtcNow
        }

        # Equal positions right after an order only mean that the light has not started yet.
        $still = ([DateTime]::UtcNow - $light.ChangedAt).TotalSeconds
        if ($position -eq $light.Goal -or $still -ge $SettledSeconds) {
            $light.Movement = 'S'
            $light.Goal = $null
        }

        $light.Position = $position
        if ("$position $($light.Movement)" -ne $before) {
            Send-Frame $Stream "STATE $address $position $($light.Movement)"
        }
    }
}

# What a person does in the house, asked for by the program: "couper 2", "rétablir 2", "télécommande 1 70".
function Invoke-RadioAction([hashtable] $Radio, [string] $Action) {
    $verb, $index, $position = $Action -split ' '
    switch ($verb) {
        'couper' { Send-Monitor $Radio "mach set `"node$index`"", 'connector Disconnect sysbus.radio wireless' }
        'rétablir' {
            # The restart of a real light after a power cut: it finds its network again by itself.
            Send-Monitor $Radio "mach set `"node$index`"", 'connector Connect sysbus.radio wireless'
            Send-ConsoleLine $Radio.Consoles[[int] $index] 'reset'
            Wait-Console $Radio.Consoles[[int] $index] 'NETWORK_UP' | Out-Null
        }
        'télécommande' {
            # Another light gives the order, over the radio: the coordinator does not know about it.
            $light = $Radio.Lights["00124B000000000$index"]
            $sender = $Radio.Consoles[$LightCount]
            Send-ConsoleLine $sender "zcl level-control mv-to-level $(ConvertTo-Level ([int] $position) $light.MinLevel) 20 1 1"
            Wait-Console $sender 'buffer: ' | Out-Null
            Send-ConsoleLine $sender "send $($light.Address) 1 1"
        }
        default { throw "Action inconnue : $Action" }
    }
}

function Send-Monitor([hashtable] $Radio, [string[]] $Commands) {
    $client = [System.Net.Sockets.TcpClient]::new('127.0.0.1', $Radio.MonitorPort)
    try {
        foreach ($command in $Commands) {
            $client.GetStream().Write([System.Text.Encoding]::ASCII.GetBytes("$command`r`n"))
            Start-Sleep -Milliseconds 300
        }
    }
    finally {
        $client.Dispose()
    }
}

function Stop-Radio([hashtable] $Radio) {
    foreach ($console in $Radio.Consoles) {
        $console.Client.Dispose()
    }

    if (-not $Radio.Process.HasExited) {
        $Radio.Process.Kill()
        $Radio.Process.WaitForExit()
    }
}
