# Configuration

What the box needs to know about your house. No `.cs` file changes when you add or rename a shutter.

Each subject has its own file, with an example and a schema that guides the editor. Your files are ignored by Git, and only `shutters.json` is required.

| Your file | Example to copy | Content |
|---|---|---|
| [`shutters.json`](#shutters) | `shutters.example.json` | Address and name of each shutter |
| [`groups.json`](#groups) | `groups.example.json` | Groups of shutters, such as a floor |
| [`scenarios.json`](#scenarios) | `scenarios.example.json` | Orders sent together |
| [`schedules.json`](#schedules) | `schedules.example.json` | Scenarios run at fixed times |
| [`settings.json`](#settings) | `settings.example.json` | Language and time zone |

## Steps

Requires PowerShell 7 and the .NET SDK. Sending is not tested on hardware. Run the commands from the root of the repository.

1. Copy the examples and remove `.example` from their names.
2. Replace the shutters with yours, then adapt the groups, the scenarios and the schedules.
3. Check the files: `./scripts/deploy-config.ps1 -ValidateOnly`
4. Send them: `./scripts/deploy-config.ps1 -Port COM5`
5. Restart the device: the files are only read at startup.

The script refuses everything if one entry is wrong, and spots a misspelled field in a scenario action or a schedule. The device is more tolerant: it refuses an invalid or duplicated entry, says why in the debug console, and loads the others.

A name is at most 32 bytes long, and an accent counts for 2.

## Shutters

```json
"shutters": [
  { "address": "0x00124B0000000001", "name": "Bedroom" },
  { "address": "0x00124B0000000003", "name": "Living room", "favoritePosition": 30 }
]
```

| Field | Meaning |
|---|---|
| `address` | Zigbee address: `0x` and 16 hexadecimal digits. Unique |
| `name` | Name of the shutter. Unique |
| `description` | Optional note, for you |
| `favoritePosition` | Optional, from 0 (closed) to 100 (open) |

## Groups

```json
"groups": [
  { "name": "Upstairs", "shutters": ["Bedroom", "Office"] }
]
```

`shutters` takes the exact names. A group cannot have the name of a shutter.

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
| `target` | `*` for every shutter, the exact name of a shutter or a group, or a list of names: `["Bedroom", "Kitchen"]` |
| `except` | Optional. Takes the same names and leaves these shutters alone: `{ "target": "*", "except": "Bedroom", "do": "open" }` |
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
  { "name": "Evening", "scenario": "Good night", "at": "21:30", "random": 15, "enabled": false }
]
```

| Field | Meaning |
|---|---|
| `name` | Name of the schedule. Unique |
| `scenario` | Exact name of a scenario |
| `at` | Time of the house, from `00:00` to `23:59` |
| `days` | Optional: `mon`, `tue`, `wed`, `thu`, `fri`, `sat`, `sun`. Every day when absent |
| `random` | Optional: largest shift in minutes, before or after, up to 120. It changes every day and stays the same during the day |
| `enabled` | Optional: `false` keeps the schedule without running it |

- A schedule applies even if someone moved the shutter by hand before.
- A departure up to 15 minutes late still runs. Beyond that, it is forgotten.
- After a restart, the box starts from the present: what was due during the power cut is lost.
- At the same minute, the order of the file decides, and the last order wins.
- When the clock changes, a time skipped in spring leaves at 03:00 in Paris, and a time repeated in autumn leaves once.

## Settings

| Field | Values |
|---|---|
| `language` | Language of the error messages: `en` (default) or `fr` |
| `timeZone` | Time zone of the schedules: `Europe/Paris` (default), `Europe/London` or `UTC`. Summer time is included |

The device itself counts in UTC. The time zone only serves to read the schedules.
