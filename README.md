# Shutter remote

[![build](https://github.com/ryugan/shutters-remote/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/ryugan/shutters-remote/actions/workflows/build.yml)

A small box that drives about ten Profalux Zigbee 3.0 roller shutters, without replacing the wall remotes already in the house.

> **Status: simulation only.** The code runs on a PC, against simulated shutters. Nothing has been tested on hardware, and no real shutter has been driven.

## The problem

The shutters already work with their wall remotes, and those must keep working. The box joins the existing Zigbee network as one more remote, so a shutter can move without the box having asked for it.

## Architecture

```mermaid
flowchart LR
    Remote[Wall remotes] -->|Zigbee| Shutters[Roller shutters]
    S3["Atom VoiceS3R (ESP32-S3)<br/>C#, .NET nanoFramework"] <-->|UART| H2["Unit Gateway H2 (ESP32-H2)<br/>C firmware"]
    H2 <-->|Zigbee| Shutters
```

The C# code talks to an interface and knows nothing about Zigbee. This first milestone runs entirely on a PC. The C# side of the dialogue with the H2 is written and tested against a fake H2. The serial port is written but not used yet, and not tested on hardware. The H2 firmware and Alexa come later.

| Project | Role |
|---|---|
| `Shutters.Domain` | Shutters, positions, calibration, and the interfaces the rest implements |
| `Shutters.Application` | Orders to one shutter, a group or all of them, scenarios, last known state |
| `Shutters.Infrastructure` | JSON configuration, clock, console |
| `Shutters.Simulation` | Simulated shutters, wall remote and unreachable shutters included |
| `Shutters.Device` | Startup, and the only place that picks implementations |

## Building and testing

Requires Windows, PowerShell 7, an Internet connection, and Visual Studio 2026 with the .NET desktop workload and the .NET nanoFramework extension. Clone into a short path: with a very long one, the test runner finds no test.

```powershell
./scripts/build-and-test.ps1
```

The tests run on the nanoFramework virtual device. Its test adapter installs the `nanoclr` global tool on the first run.

To start the application on the virtual device, after a build:

```powershell
nanoclr run --assemblies (Get-ChildItem src/Shutters.Device/bin/Debug/*.pe).FullName
```

It prints `Hello World`, then waits. Press Ctrl+C to stop it.

## Configuring your shutters

Requires PowerShell 7 and the .NET SDK. Sending is not tested on hardware. No `.cs` file changes when you add or rename a shutter.

Each subject has its own file in `config/`, with an example and a schema that guides the editor:

| Your file, ignored by Git | Example to copy | Content |
|---|---|---|
| `shutters.json` | `shutters.example.json` | Address and name of each shutter |
| `groups.json`, optional | `groups.example.json` | Groups of shutters, such as a floor |
| `scenarios.json`, optional | `scenarios.example.json` | Orders sent together |
| `settings.json`, optional | `settings.example.json` | Language of the error messages, `en` or `fr`, and time zone of the house: `Europe/Paris` (default), `Europe/London` or `UTC` |

1. Copy the examples and remove `.example` from their names.
2. Replace the shutters with yours, then adapt the groups and the scenarios.
3. Check the files: `./scripts/deploy-config.ps1 -ValidateOnly`
4. Send them: `./scripts/deploy-config.ps1 -Port COM5`
5. Restart the device.

The device refuses an invalid or duplicated entry, says why in the debug console, and loads the others. This version always runs in simulation, says so at startup, and falls back to ten simulated shutters when no shutter is loaded.

### Groups and scenarios

A group names several shutters, such as a floor. A scenario sends several orders at once. In `groups.json`:

```json
"groups": [
  { "name": "Upstairs", "shutters": ["Bedroom", "Office"] }
]
```

In `scenarios.json`:

```json
"scenarios": [
  { "name": "Good night", "actions": [{ "target": "*", "do": "close" }] },
  {
    "name": "Movie",
    "actions": [
      { "target": "*", "do": "close" },
      { "target": "Living room", "do": "goto", "position": 30 }
    ]
  }
]
```

- `target` is `*` for every shutter, the exact name of a shutter or a group, or a list of names: `["Bedroom", "Kitchen"]`.
- `except`, optional, takes the same names and leaves these shutters alone: `{ "target": "*", "except": "Bedroom", "do": "open" }`.
- `do` is `open`, `close`, `goto` with a `position` from 0 (closed) to 100 (open), `favorite`, or `raise` and `lower` with `by`, above 0.
- A position below 0 closes the shutter, and one above 100 opens it.
- `raise` and `lower` start from the current position and stop at fully open or fully closed. A shutter whose position is unknown does not move and is reported.
- When several actions concern the same shutter, the last one wins and it receives a single order. "Close, then raise by 20" only raises by 20.

The example comes with `Good morning`, `Good night`, `Heat wave`, `More light` and `Favorite positions`, which work in any house, `Nap upstairs`, which needs the `Upstairs` group, and `Quiet morning`, which needs the `Bedroom` shutter. If you rename the example shutters, update the group and this scenario too.

Nothing starts a scenario on the device yet: that comes with the button and Alexa. The tests run them on simulated shutters.

### Error messages

Each failure has a cause, explained in the language of `settings.json`: "Bedroom is not responding. Check its power, then try again." English replaces a missing file, an unknown language or a missing sentence. The messages of the debug console and of the script stay in French.

The answers of the shutters (Zigbee statuses) are translated into these causes, and each cause has a matching Alexa error type. Nothing speaks or shows them yet: that comes with Alexa. In a smart home skill, Alexa builds its own sentence from the type and does not say ours.

### Blocked shutters

The box compares where a shutter stops with the position it was asked for, and tells two cases apart: it never moved, or it stopped on the way. A stop or a new order from the box cancels the comparison, and so does a shutter that moves the other way.

The motor does not say who stopped it. A stop pressed on the wall remote therefore looks like an obstacle, and the sentence says so: "If nobody stopped this shutter, look for something in its way." A gap of 5 points or less counts as arrived.

A shutter that loses its power on the way says nothing. When no end of the move is seen after 60 seconds, the box asks it once, and then says that it is blocked or that it does not respond. For now these sentences only go to the debug console. Not tested on hardware.

### Error log

Unexpected errors, starts and stops are kept on the device in `I:\errors.log` and `I:\errors.old.log`, 16 KB at most in all. A start that does not follow a stop means a power cut or a crash. The log is printed on the debug console at each start and never leaves the device. A crash of nanoFramework itself leaves no error line, only the next start. Not tested on hardware.

## Flashing the device

**Not tested on hardware.** The target is an M5Stack Atom VoiceS3R. The firmware image is expected to be `ESP32_S3_OCTAL`, to be confirmed at the first flash.

```powershell
dotnet tool restore
dotnet nanoff --target ESP32_S3_OCTAL --serialport COM5 --update
```

Then deploy `Shutters.Device` from Visual Studio, with the device selected in the Device Explorer.

## How this project is built

I define the needs, the architecture rules and the failure cases, and I decide what ships. AI agents write the briefings and the code. I review the design and the key parts of the code, and my feedback becomes rules and automated checks. Tests and a build script then verify every change.

## Disclaimer

This project is neither affiliated with nor endorsed by Profalux.

## License

[MIT](LICENSE)
