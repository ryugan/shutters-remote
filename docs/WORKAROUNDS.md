# Workarounds to check again

The code that only exists because of a limit or a defect of something we depend on. Each line has a check that passes as long as the limit is there, and fails when it is gone: the code can then become simpler. The reasons are in [note 10](adr/0010-check-that-workarounds-are-still-needed.md).

**Update this page with the code:** a line is added with a workaround and its check, and removed with them.

## When to check

| Check | Runs |
|---|---|
| Unit tests | At each `./scripts/build-and-test.ps1` |
| `./scripts/check-framework-limits.ps1`, five seconds, needs the network | By hand, after each update of nanoFramework or of its Visual Studio extension |

## nanoFramework

| Limit | Whose | Seen with | Our workaround | Check |
|---|---|---|---|---|
| 64 KB of texts per assembly | Visual Studio extension (metadata processor) | 2 January 2027 | Two test projects | Script, `Assert-TextLimit`: 60 KB compile, 70 KB are refused |
| `Array.IndexOf` stops the device on an array that contains null | `nanoFramework.CoreLibrary` | 1.17.11 | A loop in [`ErrorMessageService`](../src/Shutters.Application/Implementations/ErrorMessageService.cs) | Script, `Assert-IndexOfDefect`: a small program, which has to fall |
| The serial port loses bytes that arrive while its buffer is being emptied | Firmware (nf-interpreter) | 1.18.0 | [`SerialByteLink`](../src/Shutters.Infrastructure/ZigbeeModule/SerialByteLink.cs) leaves one byte, [`UartDeviceBus`](../src/Shutters.Infrastructure/ZigbeeModule/UartDeviceBus.cs) opens the port again | Script, `Assert-SerialDefect`: GitHub says if the two files that hold the defect have changed. If so, read them first |
| An empty place of an array of texts is not null | `nanoFramework.CoreLibrary` | 1.17.11 | A `bool[]` next to the texts | [`FrameworkLimitTests`](../tests/Shutters.Infrastructure.Tests/FrameworkLimitTests.cs) |
| An enum gives its number, not its name | `nanoFramework.CoreLibrary` | 1.17.11 | A `switch` in [`TraceLine`](../src/Shutters.Infrastructure/TraceLine.cs) | `FrameworkLimitTests` |
| No time zone | `nanoFramework.CoreLibrary` | 1.17.11 | [`HouseTimeZone`](../src/Shutters.Domain/Model/HouseTimeZone.cs) | `FrameworkLimitTests` |
| Numbers, texts and durations that nobody registered are filled without a word | `nanoFramework.DependencyInjection` | 1.1.32 | Options classes, such as [`MoveWatchOptions`](../src/Shutters.Application/MoveWatchOptions.cs) | `FrameworkLimitTests` |
| No number beyond 64 bits | `nanoFramework.Json` | 2.2.213 | The whole file is refused, with a message | `JsonDeviceRepositoryTests` and `JsonScenarioRepositoryTests`, `NumberTooBigForTheLibrary_RefusesTheWholeFile` |
| No list inside a list | `nanoFramework.Json` | 2.2.213 | The whole file is refused, with a message | `JsonScenarioRepositoryTests`, `ListInsideAList_RefusesTheWholeFile` |

### The serial buffer

Two [house tests](VIRTUAL-CHIP.md#house-test) out of twelve, with `severalAtOnce`, lost answers: the box read old bytes again instead of the new ones.

- **The cause:** the driver fills the reception buffer without a lock, while a reading that empties it puts its positions back to 0. Leaving one byte avoids it, and the protocol does not change: the last digit of the checksum already completes a message.
- **A rarer fault, seen only in the code:** the buffer loses count of its bytes, and every answer is late from then on. The port is opened again when the module is silent.
- **Checked:** [the tests](../tests/Shutters.Infrastructure.Tests/SerialBufferTests.cs) replay both faults, and 30 house tests in a row on the emulated chip lost nothing. Not tested on hardware.

## Zigbee module, Alexa

Nothing yet: no code of ours works around them.
