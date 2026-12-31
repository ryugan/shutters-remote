# How to run the application on an emulated ESP32-S3

Start the real nanoFramework firmware and our application on a chip emulated by a PC, without any hardware. With a fake Zigbee module at the end of the serial port, or a simulated Zigbee network, the whole box runs: files, orders, schedules.

Checked on 31 December 2026, on Windows 11. Expect about ten minutes, downloads included.

## Before you start

- Windows on an x64 processor, with PowerShell 7.
- The application built once with `./scripts/build-and-test.ps1`: see [Building and testing](../README.md#building-and-testing).
- 200 MB of free disk space, or 700 MB with the simulated radio.
- An Internet connection for the downloads only.

**Ports: nothing to open**, neither in the firewall nor on the router.

| Use | Protocol | Address |
|---|---|---|
| Downloads | TCP 443, outgoing | `github.com` and `dl.cloudsmith.io` |
| Emulator to fake Zigbee module | TCP, on a free port chosen by Windows | `127.0.0.1`, never leaves the PC |
| Consoles of the simulated radio | TCP, on 5 free ports chosen by Windows, only with `-WithRadio` | Every network card, see [below](#with-a-simulated-zigbee-radio) |
| UDP | Not used | |

## Install

Run these commands from the root of the repository. Everything goes to `.virtual-chip/`, which Git ignores.

1. Create the folders.

   ```powershell
   New-Item -ItemType Directory -Force .virtual-chip/firmware
   ```

2. Download the emulator, QEMU by Espressif (35 MB).

   ```powershell
   Invoke-WebRequest https://github.com/espressif/qemu/releases/download/esp-develop-9.2.2-20261109/qemu-xtensa-softmmu-esp_develop_9.2.2_20261109-x86_64-w64-mingw32.tar.xz -OutFile .virtual-chip/qemu.tar.xz
   ```

3. Download the nanoFramework firmware (1 MB). Take this exact version: the script refuses the others, see [What the script changes](#what-the-script-changes-in-the-firmware).

   ```powershell
   Invoke-WebRequest https://dl.cloudsmith.io/public/net-nanoframework/nanoframework-images/raw/names/ESP32_S3_OCTAL/versions/1.18.0.119/ESP32_S3_OCTAL-1.18.0.119.zip -OutFile .virtual-chip/firmware.zip
   ```

4. Check both files.

   ```powershell
   Get-FileHash .virtual-chip/qemu.tar.xz, .virtual-chip/firmware.zip | Format-List Path, Hash
   ```

   Stop here if a hash differs:

   | File | SHA-256 |
   |---|---|
   | `qemu.tar.xz` | `1FFA852B5F80AC6D51CDFAC463658323C27A22B94C0D7E74B58065B00B2BF25F` |
   | `firmware.zip` | `CBD427A033C7E48EF2EFACE690B3DBEA865BC81BAAE9687FEF25D864CE17ADF5` |

5. Extract them.

   ```powershell
   tar -xf .virtual-chip/qemu.tar.xz -C .virtual-chip
   Expand-Archive .virtual-chip/firmware.zip .virtual-chip/firmware
   ```

To uninstall, delete `.virtual-chip/`. Nothing else is installed.

## Run

The application as it is delivered, in simulation:

```powershell
./scripts/run-on-virtual-chip.ps1
```

After a few seconds, it prints `Hello World`, then `Réussi en 2 s sur la puce simulée.`

The whole chain, with the fake Zigbee module, in about 45 seconds:

```powershell
./scripts/run-on-virtual-chip.ps1 -WithModule
```

It starts [a small program](../tests/Shutters.VirtualChip/Program.cs) that starts with a mistake in the files, to check what the box says of a missing device. Then it drives two shutters and a light, alone, in groups and with scenarios: stop on the way, opposite order, wall remote, device cut off, schedule. The messages exchanged are shown, and it ends with `ESSAI RÉUSSI`. The script fails when a step does.

## What it proves, and what it does not

| Part | On the emulated chip |
|---|---|
| nanoFramework firmware, C# program, memory, threads | Real program |
| Files on `I:`, kept after a restart | Real program, emulated flash |
| Serial port and dialogue with the Zigbee module | Real C# side, up to the bytes. The module is fake |
| Schedules | Real, once the program sets the time. No network gives it |
| Speed | Not representative: the PC sets the pace |
| Pins of the serial port | Asked for by the real code and accepted, but the emulator has no pins: a wrong number is not seen |
| Button, sound, USB | Not emulated |
| Wi-Fi and Bluetooth | Not emulated. The emulator offers a wired network, which this firmware is not known to support |
| Zigbee radio | Only with `-WithRadio`, on chips of another brand |
| ESP32-H2 firmware, real shutters | Not covered: hardware needed |

The fake module follows our own protocol. It shows that the C# side is consistent, not that real shutters behave this way.

## With a simulated Zigbee radio

Optional: it replaces the fake module by a real Zigbee network between emulated chips. It adds 122 MB of downloads and 330 MB on the disk.

**[Renode](https://github.com/renode/renode), free, emulates radio chips by Silicon Labs, not our ESP32-H2.** Four of them form the network: a coordinator, which receives our orders, and three dimmable lights, whose program is [published by Silicon Labs](https://github.com/SiliconLabsSoftware/renode/releases/tag/firmware-dev). A script on the PC translates our messages into Zigbee commands, as the H2 firmware will. Two lights play shutters, with their level as the position. The third one is a light, `"type": "light"`.

1. Download Renode (117 MB) and the program of the light (5 MB).

   ```powershell
   Invoke-WebRequest https://github.com/renode/renode/releases/download/v1.17.1/renode-1.17.1.windows-portable.zip -OutFile .virtual-chip/renode.zip
   ```

   ```powershell
   New-Item -ItemType Directory -Force .virtual-chip/radio
   ```

   ```powershell
   Invoke-WebRequest https://github.com/SiliconLabsSoftware/renode/releases/download/firmware-dev/xg24_zigbee_z3_light_v2025.6.2.out -OutFile .virtual-chip/radio/light.out
   ```

2. Check both files, and stop here if a hash differs.

   ```powershell
   Get-FileHash .virtual-chip/renode.zip, .virtual-chip/radio/light.out | Format-List Path, Hash
   ```

   | File | SHA-256 |
   |---|---|
   | `renode.zip` | `226E7F984E9532847733EF3BEFE11063A225991E6AD7E7C1423D1F59EDF2E744` |
   | `light.out` | `06932F7E440ED86A9863E7C17BD5F482ACA9CF000E1B149A2F96EA3A2BD4C461` |

3. Extract Renode. The folder of the archive becomes `.virtual-chip/renode`.

   ```powershell
   Expand-Archive .virtual-chip/renode.zip .virtual-chip
   ```

   ```powershell
   Rename-Item .virtual-chip/renode_1.17.1-portable renode
   ```

4. Run it. It takes about two minutes, because four emulated chips run slower than the clock.

   ```powershell
   ./scripts/run-on-virtual-chip.ps1 -WithRadio
   ```

**Ports:** five more TCP ports, chosen by Windows, for the consoles of the chips and the one of Renode. Renode listens on every network card, not only on `127.0.0.1`. Windows may ask to allow it: refuse, the trial does not need it. Use a network that you trust, because these consoles have no password while the trial runs.

What it shows that the fake module does not: orders and answers that really cross a Zigbee radio, a device cut off and back on its network, another device that gives an order without telling the box, and the search of the network from neighbor to neighbor. **It proves nothing about real shutters**, the H2 firmware, the range or the walls.

## Load test

As many devices as you ask, all moving at once with the fake module: 6 orders each, 10 groups of all the devices, 60 errors in the log, then 10 schedules at the same minute. About a minute for 50 devices, three for 200.

Without `-DeviceCount`, it takes as many devices as the box accepts: `maxDevices` of [`technical.json`](../config/README.md#technical-settings), or 200. **200 is the most that was tested here**, and it passed. `"*"`, no limit, is only covered by a unit test.

```powershell
./scripts/run-on-virtual-chip.ps1 -LoadTest -DeviceCount 50
```

[The program](../tests/Shutters.LoadTest/Program.cs) prints the peaks on the lines that start with `RELEVÉ`, and fails when more than half of the memory or of the disk is used, when an order is lost, or when the error log goes over 16 KB. Run it again after a change in the link, the files or the threads.

`-SendingMode severalAtOnce` or `-SendingMode group` tries [the other ways to send](../config/README.md#technical-settings). `-ShowDetails` turns the debug mode on, which slows the chip down.

Measured on 31 December 2026, with 50 devices:

| | Peak | Available | Used |
|---|---|---|---|
| Memory for objects | 175 KB | 7.2 MB | 2.4 % |
| Files on `I:` | 17 KB | 2 MB, with the 8 MB layout | 0.8 % |
| Processor | 93 % for a quarter of a second, 34 % on average | One emulated core | Relative to the PC |
| Longest wait of an urgent thread | 150 ms | | Relative to the PC |

**The processor has to be measured again on the device:** the emulator does not run at its speed. Memory and files do not depend on it.

Its first run found a real defect: with 50 devices moving, the serial port received more than the 256 bytes it could keep, and messages were lost. It now keeps 4,096.

## House test

The load test looks for the limits. This one looks at everyday use: 10 shutters on a box that is already running, and 30 orders in a row for 1, 2, 3, 5 and 10 of them.

```powershell
./scripts/run-on-virtual-chip.ps1 -HouseTest
```

It prints the mean, the first and the longest duration of an order, with the processor, the memory and the disk used. The fake module looks at the serial port about every 15 ms: most of the time of one order is this wait, not the work of the box. Compare two versions of the program with each other, not with real shutters.

## Other simulators

The other tools, from their documentation only:

| Tool | What it offers | Use for this project |
|---|---|---|
| Fake module of this repository | Our messages, with shutters that travel | **Used here** |
| [zstack-adapter-emulator](https://github.com/romanlum/zstack-adapter-emulator) | Makes zigbee2mqtt believe that a radio is there. No device can join | None |
| [happyfunball](https://github.com/erikh/happyfunball) | Encrypted Zigbee frames between simulated nodes, not the whole protocol | None for now |
| [ns-3](https://www.nsnam.org/docs/models/html/zigbee.html) | Studies of routing in a network | None: no shutter in it |
| [ZBOSS, open version](https://github.com/enikulenkov/zboss) | An old Zigbee stack that builds on Linux | To look at when the H2 firmware starts |
| [Matter `closure-app`](https://github.com/project-chip/connectedhomeip/tree/master/examples/closure-app) | An example of closing device, in another protocol than Zigbee | Only if the box speaks Matter one day |

## What the script changes in the firmware

The emulator has neither the analog converter nor the Wi-Fi, and the firmware waits for both without end at startup. The script changes 7 bytes in a temporary copy, never in your download:

- the wait for the end of an analog conversion is removed;
- the start of the Wi-Fi answers at once that it failed, as when the Wi-Fi is disabled.

These places are only valid for version 1.18.0.119, so the script checks the hash of the firmware first. **Never flash this copy on a device.**

To move to another version, both places have to be found again. The emulator tells where the processor waits: add `-monitor stdio`, then type `info registers`.

## When it does not work

| Message | What to do |
|---|---|
| `Fichier absent : …qemu-system-xtensa.exe` or `…nanoCLR.bin` | Do the installation again, from step 5 |
| `Fichier absent : ….bin`, with `build-and-test.ps1` | Build the application |
| `Ce firmware n'est pas la version 1.18.0.119` | Download the version of step 3 |
| `« Hello World » n'est pas apparu en 60 s` | The PC may be busy: try `-TimeoutSeconds 180` |
| `Renode ne démarre pas.` | Check that `.virtual-chip/renode/renode.exe` exists, then try again: the first start is slow |
| `Puce radio simulée : « … » attendu` | A radio chip did not answer in time. Close heavy programs and try again |
| `ESSAI EN ÉCHEC : …` | The application is at fault: the sentence says which step |
| Step 3 answers 404 | This development version was removed from the server. Another one needs new places, see above |
