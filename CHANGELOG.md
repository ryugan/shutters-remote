# Changelog

Versions follow [Semantic Versioning](https://semver.org/). The project stays in `0.x` until it has driven real shutters.

## Unreleased

- Drive one or all shutters through a service, with a calibration and an optional favorite position per shutter.
- Name groups of shutters, such as a floor, and run scenarios on them. Five example scenarios are delivered.
- Simulate shutters, the wall remote and an unreachable shutter.
- Load the shutters from `shutters.json`, and refuse invalid or duplicated entries without stopping.
- Check the configuration on the PC and send it to the device. Sending is not tested on hardware.
- Print `Hello World` at startup, in simulation.
