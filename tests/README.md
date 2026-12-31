# Test index

The files below are in `Shutters.Tests/`, unless said otherwise. One line per file. Each test also has a comment that says what it checks and why. Update this page when a test file is added, renamed or removed.

Run everything with `./scripts/build-and-test.ps1`.

## Domain

| File | Covers |
|---|---|
| `Domain/PositionTests.cs` | Bounds of a position and of a step, raising and lowering |
| `Domain/CalibrationTests.cs` | Conversion between the real opening and the motor position |
| `Domain/ShutterIdTests.cs` | Reading, writing and comparing Zigbee addresses |
| `Domain/ShutterStateTests.cs` | Known and unknown states |
| `Domain/ShutterMoveTests.cs` | Deciding whether a shutter arrived, never moved, stopped early or was moved by someone else |
| `Domain/HouseTimeZoneTests.cs` | From UTC to the time of the house and back, on the days of the time changes too |
| `Domain/ScheduleTests.cs` | When a schedule leaves: days, midnight, time changes, random shift, sun, offset and limits |
| `Domain/SunCalculatorTests.cs` | Times of the sun against a reference table, to the minute, and every day of four years |
| `Domain/ShutterTests.cs` | Defaults and name of a shutter |
| `Domain/ScenarioTests.cs` | Scenarios and actions that make no sense |

## Application

| File | Covers |
|---|---|
| `Application/ShutterServiceTests.cs` | Orders to one or all shutters, raising and lowering, calibration, last known state, wall remote |
| `Application/BlockedShutterTests.cs` | Which orders are followed until the shutter stops, and when no alert is given |
| `Application/SilentShutterTests.cs` | Asking a shutter that gives no news after an order, and the thread that does it |
| `Application/ShutterGroupServiceTests.cs` | Orders to a group |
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

## Simulation

| File | Covers |
|---|---|
| `Simulation/SimulatedShutterBusTests.cs` | Simulated moves, wall remote, unreachable shutter |
| `SmokeTests.cs` | The test runner itself |

## Infrastructure, in `Shutters.Infrastructure.Tests/`

A second project, because the texts of one nanoFramework assembly are limited to 64 KB. It uses the test doubles of the first one.

| File | Covers |
|---|---|
| `JsonShutterRepositoryTests.cs` | Reading `shutters.json`, mistakes included |
| `JsonShutterGroupRepositoryTests.cs` | Reading `groups.json`, mistakes included |
| `JsonScenarioRepositoryTests.cs` | Reading `scenarios.json`: lists and exceptions of targets, mistakes included |
| `JsonScheduleRepositoryTests.cs` | Reading `schedules.json`, mistakes included |
| `JsonScheduleStateRepositoryTests.cs` | What the box remembers about the schedules, damaged file included |
| `JsonSettingsRepositoryTests.cs` | Reading `settings.json`, mistakes included |
| `ZigbeeModuleFrameTests.cs` | Frames of the Zigbee module, damaged ones included |
| `UartShutterBusTests.cs` | Dialogue with the Zigbee module: orders, silences, restarts, unplugged cable |
| `FileErrorLogTests.cs` | Error log: size limit, repeated errors, missing or damaged file, encodings, threads |
| `SerialByteLinkTests.cs` | Serial port that cannot open. The virtual device has none, so nothing else is tested |
| `ZigbeeStatusTests.cs` | Zigbee statuses turned into causes |
| `AlexaErrorTypeTests.cs` | Causes turned into Alexa error types |
| `InMemoryShutterRepositoryTests.cs` | Finding a shutter, refusing duplicates |
| `ConfigurationTimeTests.cs` | From the times and minutes of the files to a `TimeSpan`, every minute of the day |
| `DateRoundTripTests.cs` | Dates converted back and forth up to a thousand times: no tick is lost |
| `FileConfigurationSourceTests.cs` | Reading a file on the virtual device |

## Test doubles, in `Shutters.Tests/TestDoubles/`

| Double | Use |
|---|---|
| `ExampleHouse` | The example files connected to simulated shutters |
| `InstalledBox` | The whole application as the device assembles it, with a fake module |
| `FakeZigbeeModule` | The Zigbee module as the protocol describes it, with its possible faults |
| `SpyShutterBus` | Notes the orders sent, and lets the simulator carry them out |
| `RecordingShutterBus` | Notes the last order, with a state or a failure chosen by the test |
| `FakeClock` | Moves time forward without waiting |
| `TestTime` | Writes a date from a readable text |
| `StateChangeRecorder` | Counts the signalled state changes |
| `RecordingStatusDisplay` | Keeps the messages shown, or throws like a bug |
| `SlowStatusDisplay` | Makes threads meet, and notes when two are inside at once |
| `BlockedShutterRecorder` | Notes the shutters reported as blocked |
| `RecordingErrorLog` | Keeps the errors recorded |
| `RecordingScenarioService` | Notes the scenarios run, or fails like a bug |
| `RecordingScheduleStateRepository` | The disk that outlives a restart, with a count of the writes |
| `StubConfigurationSource`, `StubScenarioRepository`, `StubScheduleRepository`, `StubShutterGroupRepository`, `StubSettingsRepository`, `StubErrorTexts` | Give a chosen content |
