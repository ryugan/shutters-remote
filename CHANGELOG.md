# Changelog

Versions follow [Semantic Versioning](https://semver.org/). The project stays in `0.x` until it has driven real shutters.

## Unreleased

- Drive one or all shutters through a service, with a calibration and an optional favorite position per shutter.
- Name groups of shutters, such as a floor, and run scenarios on them. A scenario can target a list, or everything except some shutters. Seven example scenarios are delivered.
- Explain each failure in French or English, with the language in `settings.json`.
- Run scenarios at fixed times on chosen days, with an optional random shift, from `schedules.json`. The device does not receive the time yet, so nothing leaves on it. Not tested on hardware.
- Run scenarios at dawn, sunrise, sunset or dusk, with an offset and limits, computed on the box from the position in `settings.json`.
- Announce the next schedule in the debug console.
- Suspend every schedule, or tell the box that the house is empty: other schedules then apply. Both are remembered after a power cut, and so is the last departure. Nothing calls them yet: that comes with the button and Alexa.
- Keep the time in UTC, and choose the time zone of the house in `settings.json`: Paris by default, summer time included.
- Raise or lower one shutter, a group or all of them by a percentage of the full travel. A position beyond 0 or 100 stops at 0 or 100.
- Drive the shutters through the Zigbee module, against a fake one. Not tested on hardware.
- Talk to the Zigbee module through a serial port, opened again after a failure. The application does not use it yet. Not tested on hardware.
- Tell one silent shutter from a radio that reaches none, and then say to unplug the box.
- Tell a shutter that never moved from one that stopped before the requested position, and explain each case. Not tested on hardware.
- Follow the moves correctly when the device receives the time on the way.
- Ask once a shutter that gives no news 60 seconds after an order, and say when it does not respond. Not tested on hardware.
- Keep unexpected errors, starts and stops in a log of 16 KB at most on the device. Not tested on hardware.
- Simulate shutters, the wall remote and an unreachable shutter.
- Load `shutters.json`, `groups.json`, `scenarios.json` and `schedules.json`, one file per subject, and refuse invalid or duplicated entries without stopping.
- Check the configuration on the PC and send it to the device. Sending is not tested on hardware.
- Document the limits of nanoFramework and of the two chips.
- Print `Hello World` at startup, in simulation.
