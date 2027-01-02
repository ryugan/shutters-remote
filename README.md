# Shutter remote

[![build](https://github.com/ryugan/shutters-remote/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/ryugan/shutters-remote/actions/workflows/build.yml)

A small box that drives about ten Profalux Zigbee 3.0 roller shutters, without replacing the wall remotes already in the house.

> **Status: simulation only.** The code runs on a PC, against simulated shutters, and on an emulated ESP32-S3 with a simulated Zigbee network. Nothing has been tested on hardware, and no real shutter has been driven.

Worth a look first:

- [How it is built](docs/PROCESS.md): a C# developer new to embedded, AI agents, and constraints turned into rules.
- [The decision notes](docs/adr): why each choice, what it costs, and where the owner and the agents disagreed.
- [The emulated chip](docs/VIRTUAL-CHIP.md): `./scripts/run-on-virtual-chip.ps1 -WithModule` drives shutters and a light on an emulated ESP32-S3, with a fake Zigbee module.

## The problem

The shutters already work with their wall remotes, and those must keep working. The box joins the existing Zigbee network as one more remote, so a shutter can move without the box having asked for it.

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

The C# code talks to an interface and knows nothing about Zigbee. This first milestone runs entirely on a PC. The C# side of the dialogue with the H2 is written and tested against a fake H2. The serial port is tested on an emulated chip, but the application does not use it yet. It is not tested on hardware. The H2 firmware and Alexa come later.

| Project | Role |
|---|---|
| `Shutters.Domain` | Devices (shutters and lights), positions, calibration, and the interfaces the rest implements |
| `Shutters.Application` | Orders to one device, a group or all of them, scenarios, schedules, last known state, check of the network |
| `Shutters.Infrastructure` | JSON configuration, link to the Zigbee module, clock, console, error log |
| `Shutters.Simulation` | Simulated shutters, wall remote and unreachable shutters included |
| `Shutters.Box` | Startup, and the only place that picks implementations |

Two of the [decision notes](docs/adr) explain the behavior of the box: [keeping three ways to send an order](docs/adr/0007-keep-three-sending-modes.md) until real shutters decide, and [keeping the box running and tracing what was wrong](docs/adr/0009-keep-running-and-trace-anomalies.md). The [measures](docs/PERFORMANCE.md) come from an emulated chip.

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

Hardware handled, groups, scenarios, schedules, time zone and sending to the device: see [Configuration](config/README.md).

This version always runs in simulation, says so at startup, and falls back to ten simulated shutters when no shutter is loaded. Nothing starts a scenario on the device yet.

## When something goes wrong

Devices that do not answer, search of the network, error messages, blocked shutters and the error log: see [Troubleshooting](docs/TROUBLESHOOTING.md).

## Limits of the platform

Memory, threads, precision, radio, temperature, and what they mean for this project: see [Limits](docs/LIMITS.md).

## Flashing the device

**Not tested on hardware.** The target is an M5Stack Atom VoiceS3R. The firmware image is expected to be `ESP32_S3_OCTAL`, to be confirmed at the first flash.

```powershell
dotnet tool restore
dotnet nanoff --target ESP32_S3_OCTAL --serialport COM5 --update
```

Then deploy `Shutters.Box` from Visual Studio, with the device selected in the Device Explorer.

## Roadmap

Everything that can be done without the hardware comes first. The hardware is the last stretch. No dates.

**Done, in simulation**

- [x] Shutters and lights, groups, scenarios, schedules with the sun
- [x] Silent or blocked shutters, search of the network, error log, messages in French and English
- [x] C# side of the Zigbee module, an emulated chip, a simulated Zigbee network, load tests
- [x] Three ways to send an order, and a first round of optimizations

**Next, without hardware**

- [ ] Serial buffer: reproduce the lost answers in the tests, then work around them
- [ ] Compile `Domain` and `Application` with standard .NET too, to keep the way to nanoFramework v2 open
- [ ] What the button does, tested before it is wired
- [ ] Alexa: choose the kind of skill, then write the C# side

**Last, on the hardware**

- [ ] First of all, check that the Zigbee module can join the network of the shutters, without a reset. The rest depends on it
- [ ] Firmware of the module, in C
- [ ] Time from the network, button and Alexa on the box
- [ ] Performance measured again, and the default way to send chosen on real shutters

## How this project is built

I define the needs, the architecture rules and the failure cases, and I decide what ships. AI agents write the briefings and the code. I review the design and the key parts of the code, and my feedback becomes rules and automated checks. Tests and a build script then verify every change.

[`CLAUDE.md`](CLAUDE.md) is the contract with the agents. [More on the process](docs/PROCESS.md), and on where it started.

## Disclaimer

This project is neither affiliated with nor endorsed by Profalux.

## License

[MIT](LICENSE)
