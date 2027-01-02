# 3. Write the box in C#, with .NET nanoFramework

Date: 2027-01-02. Status: accepted, decided on 30 December 2026. Not tested on hardware.

## Context

The owner is a C# developer and wants the logic in a language they can review. The box is a small device, an ESP32-S3 with 8 MB of flash and 8 MB of external memory. An agent suggested nanoFramework; the owner asked for a check of the alternatives first.

- **C or C++ with ESP-IDF**: direct access to Zigbee and Matter, but not C#.
- **Full .NET on a Raspberry Pi**: the strongest alternative, with the whole language and the usual tools. But it is a Linux computer to maintain, and it still needs a Zigbee radio.
- **Meadow and TinyCLR**: C# too, but documented for their own boards, not for this chip.

## Decision

Use .NET nanoFramework for all the logic. Keep C for what only exists in C: the Zigbee module ([note 5](0005-separate-zigbee-module.md)).

## Consequences

- The tests run on a PC, and the same program runs on an [emulated ESP32-S3](../VIRTUAL-CHIP.md).
- The language is reduced ([note 4](0004-stay-on-nanoframework-v1.md)), and its [limits](../LIMITS.md) had to be listed: 64 KB of texts per assembly already forced the tests into two projects.
- nanoFramework offers no Matter. Alexa will need another way, not decided yet.
- **What would change this decision:** a device too slow or too short of memory once measured. The Raspberry Pi is then the fallback.
