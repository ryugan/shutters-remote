# Limits of the platform

What .NET nanoFramework and the two chips can and cannot do, and what it means for this project. Read on 31 December 2026.

**Nothing blocks the project on paper.** The tightest limits are the texts of an assembly, already met by the tests, and the clock, which is lost at each power cut. Memory, speed and radio range remain to be measured on hardware.

Each line says where it comes from:

- **Documented**: written by the manufacturer, or read in the source code.
- **Measured**: observed here, on a PC. Nothing was measured on the device.
- **Assumed**: deduced, to be checked on hardware.

## .NET nanoFramework v1

| Limit | Value | Origin | For this project |
|---|---|---|---|
| Texts of one assembly | 65,535 bytes, names of classes and methods included | [Documented][strings] | **Met by the tests**, now in two projects of 38 KB each. The largest project of the application uses 8 KB |
| Assemblies loaded | 64 | [Documented][runtime] | 17 used |
| Room for the C# program | 1.9 MB with the 4 MB layout | [Documented][parts4] | 183 KB used, libraries included (measured) |
| Room for the files on `I:` | 256 KB with the 4 MB layout | [Documented][parts4] | The error log stops at 16 KB, and the configuration takes a few KB |
| Flash really used | 4 MB out of 8: the `ESP32_S3` octal configuration read in the sources selects the 4 MB layout | [Documented][octal], to be confirmed at the first flash | Enough. An 8 MB layout exists in the sources |
| Memory for objects | The external memory (8 MB), minus a reserve for the system | [Documented][memory], size assumed | Plenty, to be measured |
| Threads | Each one runs for 20 ms at most, then the next one | [Documented][runtime] | 5 threads at most, the main one included |
| Number of threads | No limit found. The memory of their stacks decides | Assumed | Threads are few, and created at startup only |
| Processor cores | The C# program runs on one core out of two | [Documented][appmain] | Two C# threads never run at the same instant, but one can interrupt another anywhere: locks are still needed |
| Garbage collection | Can stop every thread for a few milliseconds | Assumed | Without effect on a shutter |
| Precision of a date | 100 ns | Documented | Dates are whole numbers of ticks. After 1,000 conversions back and forth, none is lost. The same date in a `float` loses 28 seconds (measured) |
| Real time | None: a thread can wait for its turn | Assumed | The motors stop by themselves at both ends, so no order needs an exact instant |
| Language | No generics, `async` nor `record` | Measured, see `CLAUDE.md` | Arrays and threads |

With 5 busy threads, one waits 80 ms for its turn at worst. At 115,200 bauds the serial port then receives about 900 bytes. The messages of the Zigbee module are 64 bytes long at most and rare, but the size of the reception buffer has to be checked on hardware.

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
| Size of the Zigbee network | Tables planned for 64 devices by default, adjustable | [Documented][zigbee], for another chip of the family | About 10 shutters and their remotes |
| Bindings | 16 by default, adjustable | [Documented][zigbee], for another chip of the family | Enough for 10 shutters if one binding each is needed |

## To measure on the device

1. Free memory after the start, then after a day.
2. Duration of a write to `I:`, and of the computation of the sun.
3. Bytes lost on the serial port when every thread is busy.
4. Drift of the clock over a day without network.
5. Layout of the flash really installed by `nanoff`.

[strings]: https://github.com/nanoframework/metadata-processor/blob/main/MetadataProcessor.Shared/Tables/nanoStringTable.cs
[runtime]: https://github.com/nanoframework/nf-interpreter/blob/main/src/CLR/Include/nanoCLR_Runtime.h
[parts4]: https://github.com/nanoframework/nf-interpreter/blob/main/targets/ESP32/_IDF/esp32s3/partitions_nanoclr_4mb.csv
[octal]: https://github.com/nanoframework/nf-interpreter/blob/main/targets/ESP32/_IDF/sdkconfig.default_octal_ble.esp32s3
[memory]: https://github.com/nanoframework/nf-interpreter/blob/main/targets/ESP32/_nanoCLR/Memory.cpp
[appmain]: https://github.com/nanoframework/nf-interpreter/blob/main/targets/ESP32/_IDF/esp32s3/app_main.c
[s3]: https://documentation.espressif.com/esp32-s3_datasheet_en.pdf
[h2]: https://documentation.espressif.com/esp32-h2_datasheet_en.pdf
[m5]: https://docs.m5stack.com/en/core/Atom_VoiceS3R
[psram]: https://docs.espressif.com/projects/esp-idf/en/latest/esp32s3/api-guides/external-ram.html
[clock]: https://docs.espressif.com/projects/esp-idf/en/latest/esp32s3/api-reference/system/system_time.html
[zigbee]: https://docs.espressif.com/projects/esp-zigbee-sdk/en/release-v1.0/esp32c6/api-reference/esp_zigbee_core.html
