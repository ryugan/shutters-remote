# 2. Keep a memory and a feedback loop outside the code

Date: 2027-01-02. Status: accepted, in place since the first day (30 December 2026).

## Context

An AI agent forgets everything when its session is lost, and part of it when a long one is summarized. Explaining the project again costs time and tokens, on a tight budget. And a correction given only in a conversation is lost with it.

## Decision

Keep two local files, never committed:

- **A state file, `ETAT.md`**: where the work stands, what comes next, the known traps. The agent reads it first and updates it before the end of a session. It allows a cold restart, and gives the next step along the way.
- **An experience journal**: what went wrong or not well, and how the owner corrected the agent. It is used to write these notes, and to adjust the rules, the scripts and the constraints.

Together they are a memory and a feedback loop. They are private working notes and do not need to be published: the public version is what they become, in the code or in these notes.

## Consequences

- **What a reader can see is the result.** A remark on style became a rule of [`CLAUDE.md`](../../CLAUDE.md), then an error of the build ([`.editorconfig`](../../.editorconfig)). The angles of a review became [the missions of the reviewers](../REVIEWERS.md). "Keep running, and trace" became a rule, then [note 9](0009-keep-running-and-trace-anomalies.md).
- `CLAUDE.md` asks for the state file, but a reader will not find it here. That is intended.
- A state file that is not updated misleads the next session.
- There is no history and no backup. Losing these files is acceptable: they save time, and what matters is in the code, the tests, the rules and these notes.
