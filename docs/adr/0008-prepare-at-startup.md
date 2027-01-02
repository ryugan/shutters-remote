# 8. Prepare at startup what does not change

Date: 2027-01-02. Status: accepted, decided on 31 December 2026. Measured on the emulated chip only.

## Context

The box is always on, and a button must feel instant. A slightly slower start is acceptable if every order gains from it. This note covers the code; the ways to send are in [note 7](0007-keep-three-sending-modes.md).

## Decision

Find once, at startup, what does not change. Compute nothing twice on the path of an order. Measure before and after in the same conditions, and keep every run.

| When | Optimization | Where |
|---|---|---|
| Startup | Devices and orders of each scenario, and opening, closing and stopping each group, prepared once | `ScenarioService`, `DeviceGroupService`, `PreparedCommand` |
| Startup | Number of each Zigbee group found once, its text written once | `PreparedGroup`, `ZigbeeGroup` |
| Startup | Sending threads created once, for `severalAtOnce` | `OrderWorkers` |
| Startup | Duplicates, members and targets found with a table | `ConfigurationText`, `DeviceIndex`, `InMemoryDeviceRepository` |
| Order, message | Device found with a table, instead of walking the list | `DeviceIndex` |
| Order, message | Address kept as text, and read without intermediate texts | `DeviceId` |
| Order, message | Checksum with a table of 256 values, instead of bit by bit | `ZigbeeModuleFrame` |
| Order, message | Detailed traces only built in debug mode | `UartDeviceBus` |
| Order, message | No computation for a shutter without calibration | `Calibration`, `DeviceService` |
| All the time | No list of devices created when no shutter is silent, every 5 seconds | `DeviceService` |
| All the time | No computation for a schedule without a random shift | `Schedule` |

**Never kept:** the position of a shutter, because a wall remote can change it, nor whether a group is ready. [Tests](../../tests/Shutters.Tests/Application/GroupSendingTests.cs) check that a group is found once and its readiness asked each time.

Rejected: a shorter pause between two readings of the serial port. It would have changed the conditions of the comparison.

## Consequences

- **Preparing a scenario: 0.26 → 0.02 ms for one shutter, 0.86 → 0.13 ms for ten.** The agent had called this gain invisible. The owner insisted, because of the button.
- **A whole order is hardly faster**: it is made of waiting, about 20 ms per message with the fake module. This gain does not show in it.
- **The processor use may be lower with 10 devices, but this is not proven:** two runs of the same program gave 14 % and 0 %. With 1 or 5, nothing changes.
- The price is memory: 36 → 59 KB with 10 devices, out of 7.2 MB.
- Only the preparation of a scenario was measured alone. The other lines were kept without a proof of their own, because they remove useless work and the results stay the same in the tests. That is less than what [the rules of the reviews](../REVIEWERS.md) now ask.
- The [results](../PERFORMANCE.md) have to be measured again on the device.
