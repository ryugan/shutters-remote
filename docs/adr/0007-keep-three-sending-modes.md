# 7. Keep three ways to send an order

Date: 2027-01-02. Status: accepted, decided on 31 December 2026. The default is provisional, until the trial on real shutters.

## Context

An order for several shutters left one shutter at a time, each waiting for the answer to the previous one. Everyday orders concern one to a few shutters, 10 at most. Two other ways exist, and the emulated chip cannot tell which one real shutters prefer.

## Decision

Keep the three, behind one setting, `sendingMode` in [`technical.json`](../../config/README.md#technical-settings):

- `oneByOne`, the default: the slowest, and the only one that asks nothing more of the module or the shutters;
- `severalAtOnce`: four orders wait for their answer together;
- `group`: one Zigbee message, when the devices are the whole house or a group of `groups.json` and receive the same order. The others still leave one by one.

A single setting, rather than one per technique, avoids combinations that nobody needs. An unknown mode falls back to the default one, with a warning.

## Consequences

- **Ten shutters: 270 ms one by one, 105 ms four at once, 40 ms in a group**, on the emulated chip with a fake module. Nothing is gained for one shutter. See [all the results](../PERFORMANCE.md).
- Nobody confirms a group message, so its time is only that of sending. A shutter that did not hear a move is asked after 60 seconds of silence. A stop cannot wait: after the message for all, each shutter is asked to stop and confirms it. So a group stop sends more messages, not fewer.
- Joining a group writes into each shutter, at the first start in this mode and again when a group changes. It will not be tried on real shutters without the agreement of the owner.
- `severalAtOnce` is the mode that revealed the [defect of the serial buffer](../WORKAROUNDS.md#the-serial-buffer), now worked around. Any mode could meet it.
- Three modes to test instead of one: [`GroupSendingTests`](../../tests/Shutters.Tests/Application/GroupSendingTests.cs).
- **What comes next:** the default becomes the fastest mode that works on real shutters. The others may then go.
