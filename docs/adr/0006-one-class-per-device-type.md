# 6. One class per type of device

Date: 2027-01-02. Status: accepted, decided on 31 December 2026. Not tested on hardware.

## Context

The project only knew shutters. The simulated radio network offered lights, which played the part of shutters, and the owner asked for several types of devices. A study of the code showed that little was specific to a shutter: its calibration, the search for an obstacle, the reading again after a silence, and some sentences. The rest was general, except for its names.

- **Change nothing**: a light would be reported as blocked by an obstacle.
- **A `type` field tested all over the code**: small at first, more confusing with each new type.

## Decision

An abstract [`Device`](../../src/Shutters.Domain/Model/Device.cs) holds what every device has: an address, a name, a favorite position, and the conversion of a position from 0 to 100. It never stores the current position. [`Shutter`](../../src/Shutters.Domain/Model/Shutter.cs) and [`Light`](../../src/Shutters.Domain/Model/Light.cs) derive from it. What serves every type is called `Device…`; what only makes sense for a shutter keeps its name. The `type` of the file decides the class at one place, when the file is loaded.

There is one service for the orders, not one per type: a second one would copy its locks, the most delicate part.

## Consequences

- [The same tests](../../tests/Shutters.Tests/Application/DeviceTypeTests.cs) drive a shutter, a light and a group of both.
- An unknown type is ignored with a trace, and the other devices still work.
- About thirty files changed name. An agent and the study presented this as a cost; the owner disagreed. A rename is common and mechanical, and the compiler and the tests check it. Keeping false names, or an architecture to redo, costs more.
- The common base stays small: a device that takes other orders than a position, such as a color, does not belong there.
- A real light would have to join the network of the shutters. Nothing proves that it can, nor that it would not disturb the wall remotes.
