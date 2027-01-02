# 5. Leave Zigbee to a separate module

Date: 2027-01-02. Status: accepted, decided on 30 December 2026. The firmware of the module is not written yet.

## Context

The ESP32-S3 has Wi-Fi but no Zigbee radio. The ESP32-H2 has the radio but no Wi-Fi. The Zigbee libraries for these chips are in C.

- **One chip with both radios, such as the ESP32-C6**: Zigbee would have to live inside the nanoFramework firmware, which would then need a custom build.
- **The Matter-Zigbee bridge of Espressif**, on the same two chips: a complete C++ program, which would replace the C# application and forms its own Zigbee network. The box must join the network of the wall remotes, never create one.

## Decision

The S3 holds the logic, in C#. The H2 only translates orders into Zigbee, in C. They exchange short text messages with a checksum, over a serial link.

## Consequences

- The application only sees interfaces, [`IDeviceBus`](../../src/Shutters.Domain/IDeviceBus.cs) first. A simulator, a [fake module](../../tests/Shutters.Tests/TestDoubles/FakeZigbeeModule.cs) or a [simulated radio](../VIRTUAL-CHIP.md#with-a-simulated-zigbee-radio) can stand behind it, so the work went on without the hardware.
- There are two programs to flash and a protocol to keep in step.
- The link brings its own failures: silent module, restart, damaged line, unplugged cable. Each one has its tests, for [the dialogue](../../tests/Shutters.Infrastructure.Tests/UartDeviceBusTests.cs) and for [the messages](../../tests/Shutters.Infrastructure.Tests/ZigbeeModuleFrameTests.cs).
- **Known defect:** two trials with several orders at once lost answers. The second one, run with detailed traces, shows how: the box read old bytes again instead of the new ones. The likely cause is a race in the serial buffer of nanoFramework. It is neither proven nor worked around.
- **Not proven:** that the network of the shutters accepts a module of another brand. This is the first thing to try on hardware, before writing its firmware.
