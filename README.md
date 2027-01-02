# Shutter remote

[![build](https://github.com/ryugan/shutters-remote/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/ryugan/shutters-remote/actions/workflows/build.yml)

Drives Profalux Zigbee roller shutters without replacing their wall remotes, in C# (nanoFramework). Simulation only.

> **Status: simulation only.** The code runs on a PC, against simulated shutters, and on an emulated ESP32-S3 with a simulated Zigbee network. Nothing has been tested on hardware, and no real shutter has been driven.

Worth a look first:

- [How it is built](docs/PROCESS.md): a C# developer new to embedded, AI agents, and constraints turned into rules.
- [The decision notes](docs/adr): why each choice, what it costs, and where the owner and the agents disagreed.
- [The emulated chip](docs/VIRTUAL-CHIP.md): `./scripts/run-on-virtual-chip.ps1 -WithModule` drives shutters and a light on an emulated ESP32-S3, with a fake Zigbee module.

It already handles shutters and lights, groups, scenarios, and schedules at a fixed time or with the sun. A load test on the emulated chip passed with 200 devices.

## The problem

About ten Zigbee 3.0 shutters already work with their wall remotes, and those must keep working. The box joins the existing Zigbee network as one more remote, so a shutter can move without the box having asked for it.

## What it looks like

The start of the program on the emulated chip, with a fake Zigbee module. One shutter of the configuration is missing, so the box searches the network and says what to check. The messages are in French. Some lines are left out:

```text
[+1.480s][INFORMATION][UartDeviceBus] : Module Zigbee connecté, réseau 00124B00000000F0.
[+6.550s][WARNING][NetworkCheck] : Appareils qui répondent : 1 sur 2. Sans réponse : « Garage ».
[+6.560s][INFORMATION][NetworkCheck] : Recherche des appareils du réseau Zigbee.
[+6.600s][INFORMATION][NetworkCheck] : Trouvé : 0x00124B0000000001, volet, « Bedroom ».
[+6.610s][INFORMATION][NetworkCheck] : Trouvé : 0x00124B0000000002, volet, absent de devices.json.
[+6.610s][INFORMATION][NetworkCheck] : Trouvé : 0x00124B0000000003, lampe, absent de devices.json.
[+6.610s][INFORMATION][NetworkCheck] : Recherche terminée, appareils trouvés : 3.
[+6.610s][WARNING][NetworkCheck] : « Garage » n'est pas sur le réseau. Vérifiez son courant, puis son adresse 0x00124B0000000009 dans devices.json.
```

## Building and testing

Requires Windows, PowerShell 7, an Internet connection, and Visual Studio 2026 with the .NET desktop workload and the .NET nanoFramework extension. Clone into a short path: with a very long one, the test runner finds no test.

```powershell
./scripts/build-and-test.ps1
```

The tests run on the nanoFramework virtual device, and [their index](tests/README.md) says what each file covers. Its test adapter installs the `nanoclr` global tool on the first run.

To start the application on the virtual device, after a build:

```powershell
nanoclr run --assemblies (Get-ChildItem src/Shutters.Box/bin/Debug/*.pe).FullName
```

It prints `Hello World`, then waits. Press Ctrl+C to stop it.

To go further without hardware, run it on an emulated ESP32-S3 with a fake Zigbee module or a simulated Zigbee network, or load it with up to 200 devices: see [Virtual chip](docs/VIRTUAL-CHIP.md).

## Configuring your house

Copy the examples of `config/`, replace the devices with yours, then check your files:

```powershell
./scripts/deploy-config.ps1 -ValidateOnly
```

Hardware handled, groups, scenarios, schedules, time zone and sending to the device: see [Configuration](config/README.md). To put the program on the device, see [Flashing](docs/FLASHING.md): not tested on hardware.

This version always runs in simulation, says so at startup, and falls back to ten simulated shutters when no shutter is loaded. Nothing starts a scenario on the device yet.

## Architecture

```mermaid
flowchart LR
    Remote[Wall remotes] -->|Zigbee| Shutters[Roller shutters]
    S3["Atom VoiceS3R (ESP32-S3)<br/>C#, .NET nanoFramework"] <-->|UART| H2["Unit Gateway H2 (ESP32-H2)<br/>C firmware"]
    H2 <-->|Zigbee| Shutters
```

Inside the C# code, every dependency points to the domain, and what stands behind an interface can be replaced:

```mermaid
flowchart TB
    Box["Shutters.Box<br/>picks the implementations"] --> Application["Shutters.Application<br/>orders, groups, scenarios, schedules"]
    Box --> Simulation & Infrastructure & Domain
    Application --> Domain["Shutters.Domain<br/>devices, positions, interfaces"]
    Simulation["Shutters.Simulation<br/>simulated shutters"] -->|implements IDeviceBus| Domain
    Infrastructure["Shutters.Infrastructure<br/>files, clock, Zigbee module"] -->|implements IDeviceBus| Domain
    Infrastructure <-->|serial messages| Module["Zigbee module:<br/>fake, simulated radio,<br/>or the real one later"]
```

The C# code talks to an interface and knows nothing about Zigbee. The C# side of the dialogue with the H2 is written and tested against a fake H2. The serial port is tested on an emulated chip, but the application does not use it yet. It is not tested on hardware. The H2 firmware and Alexa come later.

| Project | Role |
|---|---|
| `Shutters.Domain` | Devices (shutters and lights), positions, calibration, and the interfaces the rest implements |
| `Shutters.Application` | Orders to one device, a group or all of them, scenarios, schedules, last known state, check of the network |
| `Shutters.Infrastructure` | JSON configuration, link to the Zigbee module, clock, console, error log |
| `Shutters.Simulation` | Simulated shutters, wall remote and unreachable shutters included |
| `Shutters.Box` | Startup, and the only place that picks implementations |

## How this project is built

I define the needs, the architecture rules and the failure cases, and I decide what ships. AI agents write the briefings and the code. I review the design and the key parts of the code, and my feedback becomes rules and automated checks. Tests and a build script then verify every change.

[`CLAUDE.md`](CLAUDE.md) is the contract with the agents. See also [the process](docs/PROCESS.md), [the decision notes](docs/adr) and [the roadmap](docs/ROADMAP.md): software first, hardware last. Everything else is in [the documentation](docs/README.md).

## Questions and contributions

Questions and bug reports are welcome in the [issues](https://github.com/ryugan/shutters-remote/issues). Pull requests are not accepted: this is a personal project, and the license lets you adapt your own copy.

## Disclaimer

This project is neither affiliated with nor endorsed by Profalux.

## License

[MIT](LICENSE)
