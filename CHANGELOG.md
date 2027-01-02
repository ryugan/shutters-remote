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
- Talk to the Zigbee module through a serial port, on the pins of the connector, opened again after a failure. The application does not use it yet. Not tested on hardware.
- Tell one silent shutter from a radio that reaches none, and then say to unplug the box.
- Tell a shutter that never moved from one that stopped before the requested position, and explain each case. Not tested on hardware.
- Follow the moves correctly when the device receives the time on the way.
- Ask once a shutter that gives no news 60 seconds after an order, and say when it does not respond. Not tested on hardware.
- Keep unexpected errors, starts and stops in a log of 16 KB at most on the device. Not tested on hardware.
- Simulate shutters, the wall remote and an unreachable shutter.
- Drive lights as well as shutters, with a `type` for each device: on, off and brightness, without color. An unknown type is ignored. **`shutters.json` becomes `devices.json`, and the `shutters` lists become `devices`, in the groups too.** Not tested on hardware.
- Ignore the devices beyond a limit, with a message, instead of overloading the Zigbee network.
- Say at startup which devices answer. When one does not, list the devices of the network with their addresses, and tell a missing device from a silent one. Not tested on hardware.
- Give the time, the level and the class of each line, in the console and in the error log, and trace the messages of the Zigbee module.
- Read the number of accepted devices from `maxDevices` in `technical.json`, an optional file: 200 by default, the most tested on the emulated chip, and `"*"` for no limit. The same file can hold the emulated chip at a realistic speed.
- Add a debug mode, `"debug": true` in `technical.json`, off by default: it traces the details, and the memory, the disk and the processor used. Not tested on hardware.
- Do less work to send orders and read messages: devices are found without walking the list, addresses and checksums are not computed again, and the details are only written in debug mode.
- Add two optional ways to send an order to several devices, in `technical.json`: `"sendingMode": "severalAtOnce"` for four orders at once, or `"group"` for one message. The usual way, `"oneByOne"`, stays the default. Not tested on hardware.
- Say which default value replaces a setting that makes no sense, always with the same sentence, and trace a message that could not be sent to the Zigbee module.
- Confirm a stop sent to a group with each device, and trace what was ignored without a word: a group left out because its Zigbee number is taken, the `group` mode in simulation, an error log that cannot be read. Not tested on hardware.
- Prepare at startup what each scenario and each group sends, instead of at every order.
- Keep every message of the Zigbee module when many devices move at once: the reception buffer goes from 256 to 4,096 bytes. Not tested on hardware.
- Lose no more answers of the Zigbee module: nanoFramework could read old bytes again instead of those received during a reading. The port is also opened again when the module is silent. Checked on the emulated chip, not tested on hardware.
- Compile the domain and the application with standard .NET too, at each build, to prove that they do not depend on nanoFramework.
- Load `devices.json`, `groups.json`, `scenarios.json` and `schedules.json`, one file per subject, and refuse invalid or duplicated entries without stopping.
- Check the configuration on the PC and send it to the device. Sending is not tested on hardware.
- Run the application on an emulated ESP32-S3, alone, with a fake Zigbee module or with a simulated Zigbee network, and explain how to install it. A load test runs it with the number of devices of your choice.
- Document the limits of nanoFramework and of the two chips, the main technical decisions, and the performance measured on the emulated chip.
- Print `Hello World` at startup, in simulation.
