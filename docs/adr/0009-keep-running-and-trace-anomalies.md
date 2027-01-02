# 9. Keep running, and trace what was wrong

Date: 2027-01-02. Status: accepted, decided on 31 December 2026. Not tested on hardware.

## Context

A typo in a file must not stop the shutters, and its author must be able to find it afterwards. The agent had planned for what works; the owner asked for what lets someone understand a problem once the box is in service.

## Decision

- **An unexpected value that is not critical never stops the service.** The default is used, and a warning names the setting and the value used, with the same sentence for every setting: [`ConfigurationText.DescribeDefault`](../../src/Shutters.Infrastructure/ConfigurationText.cs).
- **An anomaly that does not block is traced, never swallowed.** It can reveal a bad technical choice, or something to fix.
- **What could move the wrong shutter is never guessed.** An invalid device, group, scenario or schedule is refused and reported, and the others still work.
- A background thread catches what nobody expected, records it in a small error log and goes on.

Rejected for now: a separate thread for the error log. It would not slow the others down, but the trace would be lost in a crash, when it matters most.

## Consequences

- Applying the rule found a silence: a failed write to the serial port was swallowed, and looked like a shutter that does not answer. It is now [reported](../../src/Shutters.Infrastructure/ZigbeeModule/UartDeviceBus.cs), and [tested](../../tests/Shutters.Infrastructure.Tests/UartDeviceBusTests.cs).
- Checking this note against the code found four more, now fixed with their tests: an error log that cannot be read, the `group` mode without effect in simulation, a group left out because its number is taken, and a group stop that a shutter did not hear ([note 7](0007-keep-three-sending-modes.md)).
- A box can run for a long time with a setting that is not the one written. Only the trace says so, and for now it is read on the console.
- Each new setting needs a default, a sentence and a test, such as [these](../../tests/Shutters.Infrastructure.Tests/JsonTechnicalSettingsRepositoryTests.cs).
- The rule is explained to the person who writes the files, in [Configuration](../../config/README.md#when-a-value-makes-no-sense).
