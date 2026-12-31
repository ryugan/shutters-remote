# Performance reviewers

Seven reviewers. Six for the critical path: what runs to send an order and to handle a message. One for dead code, in the whole project. Each one has a single angle, because a reviewer who looks for everything misses things.

Run them only on request, once the known optimizations are done.

## Missions

| Reviewer | Question | Looks for |
|---|---|---|
| Overall | Is every step of the path useful, and in the right place? | Steps to remove, move or merge, from the scenario to the serial port and back |
| Loops | Is a list walked more than needed? | Repeated, nested or avoidable loops, searches that a table would replace |
| Single reads | Is the same thing read or computed again for nothing? | Values read one by one, texts built then thrown away, repeated conversions |
| Cache | What can be kept instead of computed again? | Values that never change, and what must not be kept |
| Basic functions | Can it be written differently and faster, without losing quality? | Addresses, positions, states, moves, conversions, CRC, reading of numbers |
| Sending and receiving | Same question | Building and reading of frames, dialogue with the module, serial port |
| Dead code | Does anything use it? | Classes, methods, parameters, settings, test doubles, files and texts that nothing uses, or that only a test uses |

The first four look for useless work. The next two look for a better way to write work that is needed. The last one looks for what can be removed.

## Rules

- A reviewer reads and reports. It changes nothing.
- It goes through every file and every function of the critical path, for its own angle only. The dead code reviewer goes through the whole project, scripts included.
- It answers for each function, "nothing to report" included, so that a function cannot be forgotten.
- It gives the file, the function, the problem, the proposal and the risk.
- Before calling something dead, it looks for its name everywhere: dependency injection, project files, scripts, JSON files and tests. What waits for the hardware is reported as such, not as dead.
- It never proposes to cache the position of a shutter: the motor owns it, and a wall remote can change it.
- It checks its proposals against `CLAUDE.md` and `docs/LIMITS.md`. nanoFramework interprets the code: a trick that is fast on a PC may bring nothing here.

## After the reviews

1. Merge the findings and remove the duplicates.
2. Check each one in the code.
3. Fix one at a time. Results stay the same, the existing tests pass, and the code stays as readable.
4. Measure again in the same conditions. A faster way of writing is kept only if the measure shows it.
