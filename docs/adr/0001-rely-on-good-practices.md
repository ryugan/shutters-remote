# 1. Rely on good practices, even when they look heavy

Date: 2027-01-02. Status: accepted. Started with the first commit, on 30 December 2026, and completed the next day.

## Context

AI agents write the code; the owner sets the rules, reviews and decides. An agent is fast, and just as fast in the wrong direction. The hardware is not there yet, so nothing can be checked by trying it on a shutter.

## Decision

Accept more layers, interfaces and tests than a project of this size seems to need. The practices below are the main ones, not all of them: the detail is in [`CLAUDE.md`](../../CLAUDE.md).

| Practice | What it gives here |
|---|---|
| Test first | The test tells the agent what is expected. Seen failing first, it proves that it checks something. The history does not show this step: a test and its code are committed together |
| Light DDD | A domain without hardware, and types that carry the meaning: `DeviceId`, `Position`, `Scenario`. No aggregates nor bounded contexts: the project is too small |
| Clean code | One subject per file and names that tell the truth, so the right place is found without reading everything |
| Nullable reference types | The compiler reports a forgotten `null`. Not `Nullable<T>`, which nanoFramework v1 does not have |
| Interfaces and injection | [`CompositionRoot`](../../src/Shutters.Box/CompositionRoot.cs) alone picks the implementations. A test replaces the clock, the files or the wire |
| Layers, model apart from DTO | A change of file format stays out of the domain |
| Three levels of tests | Unit tests for the details, a few [whole chains](../../tests/Shutters.Tests/Integration/ApplicationChainTests.cs), both run by the CI, and a [load test](../VIRTUAL-CHIP.md#load-test) started by hand |
| Rules checked by the build | Style, comments and exact dates are refused by [the script](../../scripts/build-and-test.ps1), not only written down |

Rejected: a shared "framework" project. A search found only one repeated check.

## Consequences

- **The price:** many small files, and a new feature often touches several projects.
- **What it allowed:** lights were added without rewriting the orders, the groups or the scenarios ([note 6](0006-one-class-per-device-type.md)). About thirty files were renamed in the process. The ways to send were added beside the existing one ([note 7](0007-keep-three-sending-modes.md)).
- **Different levels found different defects:** detailed unit tests, a departure after midnight left out of the announcement; the load test, a serial buffer too small for 50 devices.
- **It does not prevent defects.** A review found three, two of them in the group mode just written. Each was reproduced by a failing test, then fixed.
- These benefits were observed on this project, not measured, and **nothing has run on hardware**.
