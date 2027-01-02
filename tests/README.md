# Test index

The files below are in `Shutters.Tests/`, unless said otherwise. One line per file. Each test also has a comment that says what it checks and why. Update this page when a test file is added, renamed or removed.

Run everything with `./scripts/build-and-test.ps1`. After an update of nanoFramework, there is [one more script](../docs/WORKAROUNDS.md#when-to-check).

## Domain

| File | Covers |
|---|---|
| `Domain/PositionTests.cs` | Bounds of a position and of a step, raising and lowering |
| `Domain/CalibrationTests.cs` | Conversion between the real opening and the motor position |
| `Domain/DeviceIdTests.cs` | Reading, writing and comparing Zigbee addresses |
| `Domain/DeviceIndexTests.cs` | Finding a device in a list by its address |
| `Domain/DeviceStateTests.cs` | Known and unknown states |
| `Domain/ShutterMoveTests.cs` | Deciding whether a shutter arrived, never moved, stopped early or was moved by someone else |
| `Domain/HouseTimeZoneTests.cs` | From UTC to the time of the house and back, on the days of the time changes too |
| `Domain/ScheduleTests.cs` | When a schedule leaves: days, midnight, time changes, random shift, sun, offset and limits |
| `Domain/SunCalculatorTests.cs` | Times of the sun against a reference table, to the minute, and every day of four years |
| `Domain/ShutterTests.cs` | Defaults, name and calibration of a shutter |
| `Domain/LightTests.cs` | A light is never calibrated |
| `Domain/ScenarioTests.cs` | Scenarios and actions that make no sense |

## Application

| File | Covers |
|---|---|
| `Application/DeviceServiceTests.cs` | Orders to one or all shutters, raising and lowering, calibration, last known state, wall remote |
| `Application/BlockedShutterTests.cs` | Which orders are followed until the shutter stops, and when no alert is given |
| `Application/GroupSendingTests.cs` | One message for a group, or several orders at once |
| `Application/DeviceTypeTests.cs` | Orders shared by every type, those of one type only, and a group of both |
| `Application/NetworkCheckTests.cs` | Who answers at startup, and the search of the network: one test per case |
| `Application/SilentDeviceTests.cs` | Asking a shutter that gives no news after an order, and the thread that does it |
| `Application/DeviceGroupServiceTests.cs` | Orders to a group |
| `Application/ScenarioServiceTests.cs` | Running a scenario |
| `Application/ScheduleServiceTests.cs` | What leaves between two checks: late checks, unknown time, clock set back, suspension, absence, power cuts, and the thread that runs it |
| `Application/ExampleConfigurationTests.cs` | The delivered example files, up to the orders sent and the final positions |
| `Application/ErrorMessageServiceTests.cs` | Explaining a failure to the user, falling back to English |
| `Application/ErrorTextsTests.cs` | Every cause has a sentence in both languages |
| `Application/ContainerTests.cs` | Dependency injection |
| `Application/StatusServiceTests.cs` | Startup message |

## Integration

Whole chains: the wiring of the device, real files on the virtual disk, and a fake module at the end of the wire. Keep them few. A detail belongs in the unit tests of its class; add a chain only for a new path through the application.

| File | Covers |
|---|---|
| `Integration/ApplicationChainTests.cs` | From the files to the bytes received by the module, and to the sentence for the user |

## Standard .NET, in `Shutters.Portability/`

Nothing runs: it compiles the domain and the application with standard .NET, and fails if one of them starts to depend on nanoFramework. Built by the same script.

## Emulated chip, in `Shutters.VirtualChip/`

Not a unit test: a program that runs the whole chain on an emulated ESP32-S3, started by hand with `./scripts/run-on-virtual-chip.ps1 -WithModule`, or `-WithRadio` for a simulated Zigbee network. See [how to install it](../docs/VIRTUAL-CHIP.md). `build-and-test.ps1` only compiles it.

| File | Covers |
|---|---|
| `Program.cs` | Files on the flash, serial port, check of the network, scenarios on shutters, a light and groups, stop, wall remote, device cut off, schedule |
| `KeepingDisplay.cs` | Keeps the messages shown, to check them |

## Load test, in `Shutters.LoadTest/`

Also started by hand, with `./scripts/run-on-virtual-chip.ps1 -LoadTest`: see [Load test](../docs/VIRTUAL-CHIP.md#load-test).

`HouseTest.cs` measures everyday orders on 1 to 10 shutters, with `-HouseTest`: see [House test](../docs/VIRTUAL-CHIP.md#house-test).

| File | Covers |
|---|---|
| `Program.cs` | As many devices as asked with `-DeviceCount`, moving at once, with errors and schedules at the same minute. Fails above half of the memory or of the disk |

## Simulation

| File | Covers |
|---|---|
| `Simulation/SimulatedDeviceBusTests.cs` | Simulated moves, wall remote, unreachable shutter |
| `SmokeTests.cs` | The test runner itself |

## Infrastructure, in `Shutters.Infrastructure.Tests/`

A second project, because of a [limit of nanoFramework](../docs/WORKAROUNDS.md#nanoframework). It uses the test doubles of the first one.

| File | Covers |
|---|---|
| `JsonDeviceRepositoryTests.cs` | Reading `devices.json`: types, limit on their number, mistakes included |
| `JsonDeviceGroupRepositoryTests.cs` | Reading `groups.json`, mistakes included |
| `JsonScenarioRepositoryTests.cs` | Reading `scenarios.json`: lists and exceptions of targets, mistakes included |
| `JsonScheduleRepositoryTests.cs` | Reading `schedules.json`, mistakes included |
| `JsonScheduleStateRepositoryTests.cs` | What the box remembers about the schedules, damaged file included |
| `JsonSettingsRepositoryTests.cs` | Reading `settings.json`, mistakes included |
| `JsonTechnicalSettingsRepositoryTests.cs` | Reading `technical.json`, mistakes included |
| `ZigbeeModuleFrameTests.cs` | Frames of the Zigbee module, damaged ones included |
| `RequestWindowTests.cs` | How many requests wait together, and who goes first |
| `ZigbeeGroupsTests.cs` | Groups of the network, and several requests at once against the fake module |
| `UartDeviceBusTests.cs` | Dialogue with the Zigbee module: orders, silences, restarts, unplugged cable |
| `UartDeviceNetworkTests.cs` | Which devices stay silent at startup, and the search of the network: lost line, no end, refusal, mute module |
| `DebugStatusDisplayTests.cs` | The details are hidden outside the debug mode |
| `ResourceWatchTests.cs` | Use of the chip traced in debug mode, a measure that fails, and the real meter |
| `TraceLineTests.cs` | Time, level and class of a trace, with and without the date |
| `FrameworkLimitTests.cs` | [Limits of nanoFramework](../docs/WORKAROUNDS.md) that our code works around |
| `FileErrorLogTests.cs` | Error log: size limit, repeated errors, missing, damaged or unreadable file, encodings, threads |
| `SerialBufferTests.cs` | Answers that arrive while the port is read, in the three sending modes, and a link opened again. Replays [two faults of nanoFramework](../docs/WORKAROUNDS.md#the-serial-buffer) |
| `SerialByteLinkTests.cs` | Pins asked for before each opening, impossible pins, port that cannot open. The virtual device has no port |
| `Esp32SerialPinsTests.cs` | Function of the chip for each port and direction |
| `ZigbeeStatusTests.cs` | Zigbee statuses turned into causes |
| `AlexaErrorTypeTests.cs` | Causes turned into Alexa error types |
| `InMemoryDeviceRepositoryTests.cs` | Finding a shutter, refusing duplicates |
| `ConfigurationTimeTests.cs` | From the times and minutes of the files to a `TimeSpan`, every minute of the day |
| `DateRoundTripTests.cs` | Dates converted back and forth up to a thousand times: no tick is lost |
| `FileConfigurationSourceTests.cs` | Reading a file on the virtual device |

## Test doubles, in `Shutters.Tests/TestDoubles/`

| Double | Use |
|---|---|
| `ExampleHouse` | The example files connected to simulated shutters |
| `InstalledBox` | The whole application as the device assembles it, with a fake module |
| `FlawedSerialPort` | The same two faults, which here happen every time |
| `FakeZigbeeModule` | The Zigbee module as the protocol describes it, with its possible faults |
| `SpyDeviceBus` | Notes the orders sent, and lets the simulator carry them out |
| `RecordingDeviceBus` | Notes the last order, with a state or a failure chosen by the test |
| `RecordingGroupBus` | The same, with one group of the network |
| `MeetingDeviceBus` | Counts the orders in progress at the same time |
| `RecordingSerialPins` | Notes the pins asked for, or refuses them |
| `LimitedDeviceRepository` | Some devices, and the name of one that was left out |
| `StubDeviceNetwork` | A network whose devices are chosen by the test |
| `FakeClock` | Moves time forward without waiting |
| `TestTime` | Writes a date from a readable text |
| `StateChangeRecorder` | Counts the signalled state changes |
| `RecordingStatusDisplay` | Keeps the messages shown, or throws like a bug |
| `SlowStatusDisplay` | Makes threads meet, and notes when two are inside at once |
| `BlockedShutterRecorder` | Notes the shutters reported as blocked |
| `RecordingErrorLog` | Keeps the errors recorded |
| `RecordingScenarioService` | Notes the scenarios run, or fails like a bug |
| `RecordingScheduleStateRepository` | The disk that outlives a restart, with a count of the writes |
| `StubConfigurationSource`, `StubScenarioRepository`, `StubScheduleRepository`, `StubDeviceGroupRepository`, `StubSettingsRepository`, `StubErrorTexts` | Give a chosen content |
