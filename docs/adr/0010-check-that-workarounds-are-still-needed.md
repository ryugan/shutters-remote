# 10. Check that each workaround is still needed

Date: 2027-01-02. Status: accepted.

## Context

Some of our code only exists because of a limit or a defect of nanoFramework. It was tested, but nothing said when it could go: after an update, it would have stayed for ever, and nobody would have dared to touch it. The owner asked for a check that passes as long as the defect is there.

## Decision

**A workaround comes with a check that says if it is still needed.** It passes while the limit is there, and fails with the code to simplify when it is gone. The smallest check that gives a sure answer is used:

1. **A unit test**, when the limit shows on the virtual device: [`FrameworkLimitTests`](../../tests/Shutters.Infrastructure.Tests/FrameworkLimitTests.cs). The versions of the packages are exact, so it can only change with an update.
2. **[`check-framework-limits.ps1`](../../scripts/check-framework-limits.ps1)**, after each update, for what a unit test cannot do: a program that must not compile, a defect that stops the virtual device, a defect that only exists on the chip.

The rule holds for everything we depend on: nanoFramework, the software of the Zigbee module, Alexa. But a check is written **with** a workaround, never before: today, only nanoFramework has some. A service such as Alexa changes without any update on our side, so its checks would have to run on a schedule.

Rejected:

- **Looking for the [defect of the serial buffer](../WORKAROUNDS.md#the-serial-buffer) on the emulated chip.** It showed twice in 30,000 readings, so seeing nothing proved nothing. The script compares the code of nanoFramework instead.
- **Running the script at each build.** It needs the network, and a limit that goes away must not block a commit about something else.

## Consequences

- The list is in [Workarounds](../WORKAROUNDS.md): whose limit, our code, and its check. It has to be kept up to date with the code.
- Each check says in its comment that it is there for a limit, and whose.
- A red check is good news, but someone has to read it: the script has to be started by hand after an update.
- The same code does not always mean the same behaviour, nor a change a fix: for the serial port, the script asks to read the new code, and does not decide.
- Limits of the language, such as generics, have no check: they will go with v2, which is [another decision](0004-stay-on-nanoframework-v1.md).
