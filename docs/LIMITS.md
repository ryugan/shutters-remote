# Limits of the platform

What .NET nanoFramework and the two chips can and cannot do, and what it means for this project. Read on 31 December 2026.

**Nothing blocks the project on paper.** The tightest limits are the texts of an assembly, already met by the tests, and the clock, which is lost at each power cut. Memory, speed and radio range remain to be measured on hardware.

Each line says where it comes from:

- **Documented**: written by the manufacturer, or read in the source code.
- **Measured**: observed here, on a PC. "Emulated" means on the [emulated chip](VIRTUAL-CHIP.md). Nothing was measured on the device.
- **Assumed**: deduced, to be checked on hardware.

## .NET nanoFramework v1

| Limit | Value | Origin | For this project |
|---|---|---|---|
| Texts of one assembly | 65,535 bytes, names of classes and methods included | [Documented][strings] | **Met by the tests**, now in two projects of 44 KB and 41 KB. The largest project of the application uses 9 KB |
| Assemblies loaded | 64 | [Documented][runtime] | 17 used |
| Room for the C# program | 2.9 MB with the 8 MB layout, 1.9 MB with the 4 MB one | [Documented][parts], read by the emulated chip | 183 KB used, libraries included (measured) |
| Room for the files on `I:` | 2 MB with the 8 MB layout, 256 KB with the 4 MB one | [Documented][parts], read by the emulated chip | The error log stops at 16 KB. With 50 devices, the configuration takes 12 KB |
| Flash really used | The firmware comes with layouts for 4, 8, 16 and 32 MB. The 8 MB one starts on the emulated chip | Measured, emulated. What `nanoff` installs has to be confirmed at the first flash | Both are enough |
| Memory for objects | 7.2 MB free out of the 8 MB of external memory | [Documented][memory], measured, emulated | The application uses at most 175 KB of it with 50 devices, and 75 KB with 10, during the [load test](VIRTUAL-CHIP.md#load-test). To be measured on the device after a day |
| Threads | Each one runs for 20 ms at most, then the next one | [Documented][runtime] | 5 threads at most, the main one included, plus 3 with the [`severalAtOnce`](../config/README.md#technical-settings) mode |
| Number of threads | No limit found. The memory of their stacks decides | Assumed | Threads are few. They are created at startup and kept |
| Processor cores | The C# program runs on one core out of two | [Documented][appmain] | Two C# threads never run at the same instant, but one can interrupt another anywhere: locks are still needed |
| Garbage collection | Can stop every thread for a few milliseconds | Assumed | Without effect on a shutter |
| Precision of a date | 100 ns | Documented | Dates are whole numbers of ticks. After 1,000 conversions back and forth, none is lost. The same date in a `float` loses 28 seconds (measured) |
| Real time | None: a thread can wait for its turn | Assumed | The motors stop by themselves at both ends, so no order needs an exact instant |
| Language | No generics, `async` nor `record` | Measured, see `CLAUDE.md` | Arrays and threads |

With 5 busy threads, one waits 80 ms for its turn at worst. At 115,200 bauds the serial port then receives about 900 bytes. With 50 devices moving at once, up to 150 ms were measured. The reception buffer keeps 4,096 bytes, enough for 350 ms, instead of the 256 of nanoFramework, which lost messages in the [load test](VIRTUAL-CHIP.md#load-test).

This buffer also loses bytes that arrive while it is being emptied: the box always leaves one byte in it, see [note 5](adr/0005-separate-zigbee-module.md). Read in the code of nanoFramework 1.18: to be checked again with another version.

What our code works around, and the check that says if each workaround is still needed, are in [Workarounds](WORKAROUNDS.md).

## Main chip: ESP32-S3, in the Atom VoiceS3R

| Limit | Value | Origin | For this project |
|---|---|---|---|
| Processor | 2 cores at 240 MHz | [Documented][s3] | The box sleeps nearly all the time |
| Decimal numbers | The hardware only helps `float`. `double` is computed by software, so slower | [Documented][s3] for the hardware, assumed for the rest | The times of the sun use `double` for their precision, a few times per check |
| Internal memory | 512 KB, plus 16 KB kept during sleep | [Documented][s3] | Shared with Wi-Fi |
| External memory and flash | 8 MB each | [Documented][m5] | See above |
| External memory during a write to the flash | Not reachable | [Documented][psram] | A write to a file can stop the C# program for a moment. Files are only written for errors, starts, schedules that leave and changes of mode |
| Wear of the flash | About 100,000 writes per sector | [Documented][s3] | A few writes a day: more than a lifetime, even without wear leveling |
| Serial ports | 3 | [Documented][s3] | 1 for the Zigbee module |
| Pins of the serial port `COM2` | nanoFramework gives pin 0 to both directions by default | [Documented][pins], seen in the firmware | The application asks for G2 and G1 before each opening, and refuses one pin for both. The emulated chip has no pins, so the numbers have to be checked on hardware |
| Wi-Fi | 2.4 GHz only | [Documented][s3] | The router must offer 2.4 GHz. It shares this band with Zigbee |
| Zigbee | None on this chip | [Documented][s3] | Hence the second chip |
| Clock | Lost when the power is cut. It drifts during sleep | [Documented][clock] | No battery: after a power cut, schedules wait for the network to give the time |
| Temperature of the box | 0 to 40 °C | [Documented][m5] | **Neither outside nor in an attic** |
| Power | 5 V, no battery mentioned | [Documented][m5] | A phone charger. Without power, only the wall remotes work |

## Zigbee chip: ESP32-H2, in the Unit Gateway H2

| Limit | Value | Origin | For this project |
|---|---|---|---|
| Processor | 1 core at 96 MHz | [Documented][h2] | It only translates messages |
| Memory | 320 KB, plus 4 KB kept during sleep | [Documented][h2] | nanoFramework is not used on it: its firmware is in C |
| Radio | Zigbee and Bluetooth LE, no Wi-Fi | [Documented][h2] | Hence the first chip |
| Serial ports | 2 | [Documented][h2] | 1 for the main chip, and the logs on USB |
| Size of the Zigbee network | Tables planned for 64 devices by default, adjustable. Espressif gives no maximum | [Documented][zigbee], for another chip of the family | About 10 shutters and their remotes. The box accepts 200 devices by default, so the firmware of the module has to enlarge its tables |
| Devices known to the box | 200 tested, with 224 KB of memory out of 7.2 MB. No limit found | Measured, emulated, without radio | Default value of [`maxDevices`](../config/README.md#technical-settings), and `"*"` removes the limit. **To be confirmed with the real module** |
| Most devices with ZBOSS, the Zigbee stack of version 1 of the Espressif SDK | 200 | [Documented][zboss] by Nordic, for its own chips | Nothing shows that the module reaches it, nor what version 2, without ZBOSS, allows |
| Bindings | 16 by default, adjustable | [Documented][zigbee], for another chip of the family | Enough for 10 shutters if one binding each is needed |

## To measure on the device

1. Free memory after the start, then after a day.
2. Duration of a write to `I:`, and of the computation of the sun.
3. Bytes lost on the serial port when every thread is busy.
4. Drift of the clock over a day without network.
5. Layout of the flash really installed by `nanoff`.

[strings]: https://github.com/nanoframework/metadata-processor/blob/main/MetadataProcessor.Shared/Tables/nanoStringTable.cs
[runtime]: https://github.com/nanoframework/nf-interpreter/blob/main/src/CLR/Include/nanoCLR_Runtime.h
[parts]: https://github.com/nanoframework/nf-interpreter/tree/main/targets/ESP32/_IDF/esp32s3
[pins]: https://github.com/nanoframework/nf-interpreter/blob/main/targets/ESP32/_common/ESP32_S3_DeviceMapping.cpp
[memory]: https://github.com/nanoframework/nf-interpreter/blob/main/targets/ESP32/_nanoCLR/Memory.cpp
[appmain]: https://github.com/nanoframework/nf-interpreter/blob/main/targets/ESP32/_IDF/esp32s3/app_main.c
[s3]: https://documentation.espressif.com/esp32-s3_datasheet_en.pdf
[h2]: https://documentation.espressif.com/esp32-h2_datasheet_en.pdf
[m5]: https://docs.m5stack.com/en/core/Atom_VoiceS3R
[psram]: https://docs.espressif.com/projects/esp-idf/en/latest/esp32s3/api-guides/external-ram.html
[clock]: https://docs.espressif.com/projects/esp-idf/en/latest/esp32s3/api-reference/system/system_time.html
[zboss]: https://ncsdoc.z6.web.core.windows.net/zboss/3.6.0.0/zigbee_mem_cfg_feature_ram.html
[zigbee]: https://docs.espressif.com/projects/esp-zigbee-sdk/en/release-v1.0/esp32c6/api-reference/esp_zigbee_core.html
