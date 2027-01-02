# Configuration

What the box needs to know about your house. No `.cs` file changes when you add or rename a device.

Each subject has its own file, with an example and a schema that guides the editor. Your files are ignored by Git, and only `devices.json` is required.

| Your file | Example to copy | Content |
|---|---|---|
| [`devices.json`](#devices) | `devices.example.json` | Address, name and type of each device |
| [`groups.json`](#groups) | `groups.example.json` | Groups of devices, such as a floor |
| [`scenarios.json`](#scenarios) | `scenarios.example.json` | Orders sent together |
| [`schedules.json`](#schedules) | `schedules.example.json` | Scenarios run at a fixed time or with the sun |
| [`settings.json`](#settings) | `settings.example.json` | Language, time zone and position of the house |
| [`technical.json`](#technical-settings) | `technical.example.json` | How many devices the box accepts, debug mode, ways to send orders, and speed of the emulated chip |

## Steps

Requires PowerShell 7 and the .NET SDK. Sending is not tested on hardware. Run the commands from the root of the repository.

1. Copy the examples and remove `.example` from their names.
2. Replace the devices with yours, then adapt the groups, the scenarios and the schedules.
3. Check the files: `./scripts/deploy-config.ps1 -ValidateOnly`
4. Send them: `./scripts/deploy-config.ps1 -Port COM5`
5. Restart the device: the files are only read at startup.

The script refuses everything if one entry is wrong, and spots a misspelled field in a scenario action or a schedule. The device is more tolerant: it refuses an invalid or duplicated entry, says why in the debug console, and loads the others.

A name is at most 32 bytes long, and an accent counts for 2.

### When a value makes no sense

A box that stops because of a typo leaves the house without its shutters. So a mistake that is not serious never stops the service: **the box goes on with the default value, and leaves a warning** that names the setting and the value used.

```text
Attention : le paramétrage de language (« de ») était inconnu, passage sur la valeur par défaut « en » pour la continuité de service. Attendu : fr ou en.
```

The warning is not only for the person who wrote the file: it can reveal a bad technical choice, or something to fix in the program.

- This covers `settings.json`, `technical.json` and the saved state of the schedules. A missing optional field is not a mistake: its default applies without a warning.
- What could move the wrong shutter is never guessed. A device, a group, a scenario or a schedule with an error is refused and reported, and the others still work.

## Devices

```json
"devices": [
  { "address": "0x00124B0000000001", "name": "Bedroom" },
  { "address": "0x00124B0000000003", "name": "Living room", "favoritePosition": 30 },
  { "address": "0x00124B0000000004", "name": "Lamp", "type": "light" }
]
```

| Field | Meaning |
|---|---|
| `address` | Zigbee address: `0x` and 16 hexadecimal digits. Unique. The box can [list them](../docs/TROUBLESHOOTING.md#finding-the-devices-of-the-network) |
| `name` | Name of the device. Unique |
| `type` | Optional: `shutter` (default) or `light`, see below |
| `description` | Optional note, for you |
| `favoritePosition` | Optional, from 0 (closed or off) to 100 (open or full brightness) |

### Hardware handled

| Type | Orders | What 0 and 100 mean | Tried on |
|---|---|---|---|
| `shutter` | Open, close, stop, position, favorite, raise, lower. A shutter that stops on the way is reported | Closed, open | Simulated only |
| `light` | The same orders: `open` switches on at full brightness, `close` switches off | Off, full brightness | Simulated Zigbee lights only |

- **No real hardware has been tried yet**, not even a shutter.
- The color of a light is not handled, even when it has one.
- A real light would first have to join the same Zigbee network as the shutters. Not tried.
- Any other type is ignored, with a message, and the rest of the house works. The PC script refuses it, to catch a typing mistake.
- `*` in a scenario means every device, lights included. Use a group or `except` to leave them alone.

**At most 200 devices**, unless `maxDevices` in [the technical settings](#technical-settings) says otherwise. The next ones are ignored, with a message and a line in the error log, and the groups go on without them.

## Groups

```json
"groups": [
  { "name": "Upstairs", "devices": ["Bedroom", "Office"] }
]
```

`devices` takes the exact names. A group cannot have the name of a device.

## Scenarios

```json
"scenarios": [
  { "name": "Good night", "actions": [{ "target": "*", "do": "close" }] },
  {
    "name": "Movie",
    "actions": [
      { "target": "*", "do": "close" },
      { "target": "Living room", "do": "goto", "position": 30 }
    ]
  }
]
```

| Field of an action | Meaning |
|---|---|
| `target` | `*` for every device, the exact name of a device or a group, or a list of names: `["Bedroom", "Kitchen"]` |
| `except` | Optional. Takes the same names and leaves these devices alone: `{ "target": "*", "except": "Bedroom", "do": "open" }` |
| `do` | `open`, `close`, `goto`, `favorite`, `raise` or `lower` |
| `position` | For `goto`, from 0 (closed) to 100 (open) |
| `by` | For `raise` and `lower`, a percentage of the full travel, above 0 |

- A position below 0 closes the shutter, and one above 100 opens it.
- `raise` and `lower` start from the current position and stop at fully open or fully closed. A shutter whose position is unknown does not move and is reported.
- `favorite` on `*` skips the shutters without a favorite position.
- When several actions concern the same shutter, the last one wins and it receives a single order. "Close, then raise by 20" only raises by 20.

The example comes with `Good morning`, `Good night`, `Heat wave`, `More light` and `Favorite positions`, which work in any house, `Nap upstairs`, which needs the `Upstairs` group, and `Quiet morning`, which needs the `Bedroom` shutter. If you rename the example shutters, update the group and this scenario too.

## Schedules

**Not active on the device yet:** it does not receive the time, and this version always runs in simulation. The tests run them with a simulated clock.

```json
"schedules": [
  { "name": "Weekday morning", "scenario": "Good morning", "at": "07:30", "days": ["mon", "tue", "wed", "thu", "fri"] },
  { "name": "Evening", "scenario": "Good night", "at": "dusk", "notAfter": "22:00" },
  { "name": "Away evening", "scenario": "Good night", "at": "21:00", "random": 30, "when": "away" }
]
```

| Field | Meaning |
|---|---|
| `name` | Name of the schedule. Unique |
| `scenario` | Exact name of a scenario |
| `at` | Time of the house, from `00:00` to `23:59`, or `dawn`, `sunrise`, `sunset`, `dusk` |
| `offset` | Sun only, optional: minutes after the event, or before it when negative, from -240 to 240 |
| `notBefore`, `notAfter` | Sun only, optional: an earlier or later departure is brought back to this time, never cancelled |
| `days` | Optional: `mon`, `tue`, `wed`, `thu`, `fri`, `sat`, `sun`. Every day when absent |
| `random` | Optional: largest shift in minutes, before or after, up to 120. It changes every day and stays the same during the day |
| `when` | Optional: `home` (default) when the house is occupied, `away` when it is empty, `always` for both |
| `enabled` | Optional: `false` keeps the schedule without running it |

- A schedule applies even if someone moved the shutter by hand before.
- A departure up to 15 minutes late still runs. Beyond that, it is forgotten.
- After a power cut, the same 15 minutes apply: what was due just before the restart still runs, once.
- `dawn` and `dusk` are when it is dark, about 30 minutes before sunrise and after sunset in France. The times are computed on the box, to the minute, without Internet. They need the `location` of the [settings](#settings).
- The offset and the random shift come first, and `notBefore` and `notAfter` have the last word.
- The box can suspend every schedule, or be told that the house is empty, and remembers it after a power cut. Nothing lets you do it yet: that comes with the button and Alexa.
- At the same minute, the order of the file decides, and the last order wins.
- When the clock changes, a time skipped in spring leaves at 03:00 in Paris, and a time repeated in autumn leaves once.

## Settings

| Field | Values |
|---|---|
| `language` | Language of the error messages: `en` (default) or `fr` |
| `timeZone` | Time zone of the schedules: `Europe/Paris` (default), `Europe/London` or `UTC`. Summer time is included |
| `location` | Optional: `{ "latitude": 48.86, "longitude": 2.35 }`, positive in the north and in the east. Needed by the schedules that follow the sun. Two decimals are enough |

The device itself counts in UTC. The time zone only serves to read the schedules. The position stays in your file and on the device: it is never shown.

## Technical settings

Most houses do not need this file. Without it, or without a field, the default value applies.

| Field | Values |
|---|---|
| `maxDevices` | How many devices the box accepts: a number, or `"*"` for no limit. 200 by default, **the most tested, and only on the [emulated chip](../docs/VIRTUAL-CHIP.md)**. The tables of the Zigbee module have to follow, see [the limits](../docs/LIMITS.md#zigbee-chip-esp32-h2-in-the-unit-gateway-h2) |
| `debug` | `true` traces the details and what the program uses of the chip, see [Debug mode](../docs/TROUBLESHOOTING.md#debug-mode). `false` by default |
| `sendingMode` | How an order for several devices leaves. **None of the three is tested on hardware yet**, and an unknown one is explained in the traces, then replaced by the default one.<br>`"oneByOne"` (default): each order waits for the answer to the previous one.<br>`"severalAtOnce"`: four orders wait for their answer at the same time. The Zigbee module has to accept it. **Avoid it for now: answers were lost in two trials.**<br>`"group"`: one message for all the devices, or for a group of `groups.json`. **Choosing it writes into each device** at the next start with the module: the device keeps its membership in its own memory. Nobody confirms such a message: a device that did not hear it is asked after 60 seconds of silence. For a stop, each device is also asked one by one, right after the message |
| `virtualChipSpeed` | Only for the [emulated chip](../docs/VIRTUAL-CHIP.md): `125` or `250` million instructions per second, or `0` (default) for the speed of the PC. The real box ignores it. Its durations are not reliable yet: the emulator makes the writes to files far too long, and it froze once |
