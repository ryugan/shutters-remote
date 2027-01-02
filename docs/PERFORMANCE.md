# Performance

Before and after the optimizations of 31 December 2026. The reasons are in [note 7](adr/0007-keep-three-sending-modes.md), for the ways to send, and [note 8](adr/0008-prepare-at-startup.md), for the code.

> **Measured on the emulated chip, at the speed of the PC, with a fake Zigbee module that answers at once.** These figures compare two versions of the program. They do not predict the real box, and even less real shutters: nothing was measured on hardware.

Everyday use is an order to one or a few shutters. 10 is the real maximum, 50 only a load test.

## Load test

`before` is the version before any optimization. The three others are the same final program, with each [`sendingMode`](../config/README.md#technical-settings). Mean of two runs.

| Shutters | Version | Order to all, longest of six (ms) | Whole test (s) | Processor during the orders (%) | Peak memory (bytes) | Files (bytes) |
|---|---|---|---|---|---|---|
| 1 | before | 30 | 19.1 | 6.5 | 34,002 | 7,520 |
| 1 | `oneByOne` | 40 | 19.3 | 7.5 | 42,174 | 7,559 |
| 1 | `severalAtOnce` | 40 | 19.2 | 4 | 45,036 | 7,564 |
| 1 | `group` | 30 | 19.6 | 4.5 | 43,080 | 7,556 |
| 5 | before | 160 | 20.9 | 10.5 | 35,052 | 8,228 |
| 5 | `oneByOne` | 160 | 20.8 | 10 | 48,996 | 8,267 |
| 5 | `severalAtOnce` | 75 | 20.2 | 6.5 | 59,868 | 8,272 |
| 5 | `group` | 30 | 19.6 | 5 | 57,552 | 8,264 |
| 10 | before | 285 | 22.2 | 16.5 | 35,682 | 9,112 |
| 10 | `oneByOne` | 270 | 22.4 | 7 | 59,340 | 9,151 |
| 10 | `severalAtOnce` | 105 | 20.3 | 6 | 68,922 | 9,156 |
| 10 | `group` | 40 | 20.1 | 9 | 72,066 | 9,148 |

- Durations move in steps of 10 to 20 ms: 30 and 40 ms cannot be told apart.
- The processor use varies a lot between two runs of the same program: 14 % and 0 % for `oneByOne` with 10 shutters. No gain can be claimed from it.
- With the same way to send, an order takes about as long as before. The gain comes from the mode, from two shutters on.
- With 50 devices, the files are read 1.7 to 1.9 s after the start, instead of 3.0 s: one run each, `severalAtOnce` and `group` only. With 10, the difference is within the noise.

### With 50 devices

What the box uses at most, measured on 31 December 2026:

| | Peak | Available | Used |
|---|---|---|---|
| Memory for objects | 175 KB | 7.2 MB | 2.4 % |
| Files on `I:` | 17 KB | 2 MB, with the 8 MB layout | 0.8 % |
| Processor | 93 % for a quarter of a second, 34 % on average | One emulated core | Relative to the PC |
| Longest wait of an urgent thread | 150 ms | | Relative to the PC |

Memory and files do not depend on the speed of the chip. The processor has to be measured again on the device.

## House test

Measured before the [lost answers](WORKAROUNDS.md#the-serial-buffer) were worked around. The trials made since show similar durations.

A box already running, with 10 shutters. Mean of 90 orders, final program.

| Shutters in the order | `oneByOne` | `severalAtOnce` | `group` |
|---|---|---|---|
| 1 | 23 ms | 23 ms | 22 ms |
| 2 | 46 ms | 27 ms | 23 ms |
| 3 | 68 ms | 28 ms | 23 ms |
| 3, in no common group | 67 ms | 29 ms | 65 ms |
| 5 | 114 ms | 48 ms | 23 ms |
| 10 | 226 ms | 81 ms | 24 ms |

About 20 ms per message come from the fake module, which looks at the serial port every 15 ms or so.

## Preparing a scenario, alone

What is now done once at startup instead of at every order. One run of 1,000 repetitions. The small program of this measure was not kept in the repository.

| Shutters | At every order | Prepared at startup |
|---|---|---|
| 1 | 0.26 ms | 0.02 ms |
| 2 | 0.39 ms | 0.03 ms |
| 3 | 0.43 ms | 0.06 ms |
| 5 | 0.58 ms | 0.09 ms |
| 10 | 0.86 ms | 0.13 ms |

## Not solved

At the speed of the PC, one load test with 50 devices froze, and the next twelve passed. Another one froze with the chip slowed down. The cause is unknown.

## Measure again

Run the [load test](VIRTUAL-CHIP.md#load-test) or the [house test](VIRTUAL-CHIP.md#house-test), one at a time: two emulators slow each other down.
