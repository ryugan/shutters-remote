# How this project is built

What I knew at the start, who does what, and how the constraints were found along the way. The technical choices themselves are in the [decision notes](adr).

## Where it started

| Known on the first day | Not known |
|---|---|
| The need: drive the shutters of a house without replacing their wall remotes | The brand of the shutters and how their network works: an agent found out from the remotes I had |
| How the shutters behave, as someone who uses them | The chips, the serial link and Zigbee |
| C#, and the architecture I wanted: a domain that ignores the hardware | .NET nanoFramework and its limits. I was ready to start from nothing if needed |

Testing without a device was an intuition: I was not the first to need it, so a way to emulate a chip probably existed. If not, a simulation with a fake module would do until the hardware came. Both are used today.

So the density of rules in [`CLAUDE.md`](../CLAUDE.md) is not the mark of an embedded expert. Several of its nanoFramework rules come from a problem met here.

## Who does what

- **I** define the needs, the architecture rules and the failure cases. I review the design and the key parts of the code, and decide what ships.
- **AI agents** write the briefings, the code, the tests and the documentation, this page included. They also compare the options, and sometimes get it wrong: the decision notes say where I disagreed.
- **The build** refuses what a script can check, for them and for me. The rest depends on the reviews.

`CLAUDE.md` is the contract with the agents: they read it at the start of each session. The commits written with an agent carry a `Co-Authored-By` line.

## How a constraint becomes a rule

1. Start from a need and from what can fail, not from a feature of the platform.
2. An agent proposes, with a failing test first. I review.
3. What we learn becomes a rule, and a check of the build when a script can see it.

| Found along the way | What it became |
|---|---|
| The texts of one nanoFramework assembly stop at 64 KB: the build of the tests broke | A second test project, and a [list of the limits](LIMITS.md) instead of waiting for the next one |
| A date carried by a `float` loses 28 seconds after 1,000 conversions. With a `double`, the loss is too small for an ordinary test to see it | A rule, and [a check that refuses it](../scripts/build-and-test.ps1) |
| On the [emulated chip](VIRTUAL-CHIP.md), nanoFramework gave pin 0 to both directions of the serial port | The application asks for its pins, and refuses one pin for both |
| 50 devices moving at once filled the 256 bytes of the serial buffer | 4,096 bytes, and a load test that can be run again |

## What is not proven

Everything here ran on a PC or on an emulated chip. The next unknown is the hardware itself: it can still prove some of these choices wrong.
