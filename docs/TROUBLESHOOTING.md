# When something goes wrong

What the box says and keeps when a shutter, the radio or the program fails. Nothing here is tested on hardware.

## At startup: who answers

Once connected, the box asks every device of `devices.json` for its state, and asks the silent ones again 5 seconds later. The debug console then says who answered:

| Message | What to check |
|---|---|
| `Appareils qui répondent : 3 sur 3.` | Nothing |
| `Appareils qui répondent : 2 sur 3. Sans réponse : « Garage ».` | The lines that follow say why |
| `Appareils qui répondent : 0 sur 3. Vérifiez que le boîtier…` | One common cause: the box is in another network or too far, or the power of the house is cut |
| `Aucun appareil dans devices.json.` | Copy the addresses from the list that follows |

## Finding the devices of the network

When a device is silent, or when none is configured, the box also searches the network and lists everyone, with addresses to copy into `devices.json`:

```text
Trouvé : 0x00124B0000000001, volet, « Bedroom ».
Trouvé : 0x00124B0000000002, volet, absent de devices.json.
Recherche terminée, appareils trouvés : 2.
« Garage » n'est pas sur le réseau. Vérifiez son courant, puis son adresse 0x00124B0000000009 dans devices.json.
```

- Listed, but silent: its address is right. It is too far, or it has just lost its power.
- Not listed: it has no power, or its address is wrong. Look for a device `absent de devices.json`.
- `Recherche incomplète`: some devices may be missing from the list, so none is declared absent.

The search only asks questions and adds nothing by itself. A battery remote sleeps, so it may be missing or listed as another device. Tried on a [simulated Zigbee network](VIRTUAL-CHIP.md#with-a-simulated-zigbee-radio), not on hardware.

## Error messages

Each failure has a cause, explained in the [language of the settings](../config/README.md#settings): "Bedroom is not responding. Check its power, then try again." English replaces a missing file, an unknown language or a missing sentence. The messages of the debug console and of the script stay in French.

The answers of the shutters (Zigbee statuses) are translated into these causes, and each cause has a matching Alexa error type. Nothing speaks or shows them yet: that comes with Alexa. In a smart home skill, Alexa builds its own sentence from the type and does not say ours.

## Blocked shutters

The box compares where a shutter stops with the position it was asked for, and tells two cases apart: it never moved, or it stopped on the way. A stop or a new order from the box cancels the comparison, and so does a shutter that moves the other way.

The motor does not say who stopped it. A stop pressed on the wall remote therefore looks like an obstacle, and the sentence says so: "If nobody stopped this shutter, look for something in its way." A gap of 5 points or less counts as arrived.

A shutter that loses its power on the way says nothing. When no end of the move is seen after 60 seconds, the box asks it once, and then says that it is blocked or that it does not respond. For now these sentences only go to the debug console. Not tested on hardware.

## Reading the traces

A line that starts with `Attention` means that the box goes on with a default value: see [When a value makes no sense](../config/README.md#when-a-value-makes-no-sense).

Every line of the debug console has the same form: `[time][level][class that speaks] : message`.

```text
[+4.060s][INFORMATION][NetworkCheck] : Appareils qui répondent : 3 sur 3.
[+12.345s 2027-01-01 06:30:05Z][DEBUG][UartDeviceBus] : Envoyé : CLOSE 8 00124B0000000001
```

- **Time:** seconds since the start, then the date once the box has it. `Z` means UTC: in Paris, add one hour in winter and two in summer. The seconds never jump, so use them to compare two lines.
- **Level:** those of .NET.

  | Level | Meaning |
  |---|---|
  | `DEBUG` | Details, such as each message exchanged with the Zigbee module. Only in [debug mode](#debug-mode), and never in the error log |
  | `INFORMATION` | What the box normally does |
  | `WARNING` | Something is wrong, but was expected and handled: a silent device, a refused entry |
  | `ERROR` | Something that nobody expected. The rest goes on |
  | `CRITICAL` | The program stops |

- **Class:** where to look in the code.

### Debug mode

To follow the real use of a box, add `"debug": true` to [`technical.json`](../config/README.md#technical-settings), send the file and restart. Nothing has to be compiled again. The console then also shows:

- the `DEBUG` lines;
- every 30 seconds, what the program uses of the chip:

  ```text
  [+60.250s][DEBUG][ResourceWatch] : Mémoire utilisée au plus : 32000 octets, il en restait 7140000. Disque : 9000 octets. Processeur : 25 % en moyenne, 90 % au plus. Attente la plus longue : 40 ms.
  ```

  Memory is the worst value since the start. The processor and the longest wait of an urgent thread are those of the last 30 seconds.

**Remove it afterwards.** To measure the processor, a thread of the lowest priority works without end: the chip never rests and may warm up. The start also takes one more second. Not tested on hardware.

`Trames ignorées` counts the messages of the Zigbee module that arrived damaged. A few are harmless. If the number grows, check the cable.

## Error log

Unexpected errors, starts and stops are kept on the device in `I:\errors.log` and `I:\errors.old.log`, 16 KB at most in all. The lines have the form of the console, after the number of the start, because the seconds begin again at each one: `#8 [+125.000s 2027-01-01 06:30:05Z][ERROR][ScheduleWatch] : …`. A start that does not follow a stop means a power cut or a crash. The log is printed on the debug console at each start and never leaves the device. A crash of nanoFramework itself leaves no error line, only the next start. Not tested on hardware.
