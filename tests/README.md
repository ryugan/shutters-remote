# Test index

One line per file. Each test also has a comment that says what it checks and why. Update this page when a test file is added, renamed or removed.

Run everything with `./scripts/build-and-test.ps1`.

## Domain

| File | Covers |
|---|---|
| `Domain/PositionTests.cs` | Bounds of a position and of a step, raising and lowering |
| `Domain/CalibrationTests.cs` | Conversion between the real opening and the motor position |
| `Domain/ShutterIdTests.cs` | Reading, writing and comparing Zigbee addresses |
| `Domain/ShutterStateTests.cs` | Known and unknown states |
| `Domain/ShutterTests.cs` | Defaults and name of a shutter |
| `Domain/ScenarioTests.cs` | Scenarios and actions that make no sense |

## Application

| File | Covers |
|---|---|
| `Application/ShutterServiceTests.cs` | Orders to one or all shutters, raising and lowering, calibration, last known state, wall remote |
| `Application/ShutterGroupServiceTests.cs` | Orders to a group |
| `Application/ScenarioServiceTests.cs` | Running a scenario |
| `Application/ExampleConfigurationTests.cs` | The delivered example files, up to the orders sent and the final positions |
| `Application/ErrorMessageServiceTests.cs` | Explaining a failure to the user, falling back to English |
| `Application/ErrorTextsTests.cs` | Every cause has a sentence in both languages |
| `Application/ContainerTests.cs` | Dependency injection |
| `Application/StatusServiceTests.cs` | Startup message |

## Infrastructure and simulation

| File | Covers |
|---|---|
| `Infrastructure/JsonShutterRepositoryTests.cs` | Reading `shutters.json`, mistakes included |
| `Infrastructure/JsonShutterGroupRepositoryTests.cs` | Reading `groups.json`, mistakes included |
| `Infrastructure/JsonScenarioRepositoryTests.cs` | Reading `scenarios.json`, mistakes included |
| `Infrastructure/JsonSettingsRepositoryTests.cs` | Reading `settings.json`, mistakes included |
| `Infrastructure/ZigbeeStatusTests.cs` | Zigbee statuses turned into causes |
| `Infrastructure/AlexaErrorTypeTests.cs` | Causes turned into Alexa error types |
| `Infrastructure/InMemoryShutterRepositoryTests.cs` | Finding a shutter, refusing duplicates |
| `Infrastructure/FileConfigurationSourceTests.cs` | Reading a file on the virtual device |
| `Simulation/SimulatedShutterBusTests.cs` | Simulated moves, wall remote, unreachable shutter |
| `SmokeTests.cs` | The test runner itself |

## Test doubles, in `TestDoubles/`

| Double | Use |
|---|---|
| `ExampleHouse` | The example files connected to simulated shutters |
| `SpyShutterBus` | Notes the orders sent, and lets the simulator carry them out |
| `RecordingShutterBus` | Notes the last order, with a state or a failure chosen by the test |
| `FakeClock` | Moves time forward without waiting |
| `StateChangeRecorder` | Counts the signalled state changes |
| `RecordingStatusDisplay` | Keeps the messages shown |
| `StubConfigurationSource`, `StubScenarioRepository`, `StubShutterGroupRepository`, `StubSettingsRepository`, `StubErrorTexts` | Give a chosen content |
