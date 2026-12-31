# Project rules for the agent

Start by reading `ETAT.md` if it exists: it says where the work stands and what comes next. It is local and never committed. Update it before the end of a session.

Requirements, decisions and their reasons live in `docs-local/`, which is local and never committed. `docs/` is public: nothing private goes there.

The index of the tests is in `tests/README.md`. Read it before looking for a test, and update it with the test files.

## Architecture

- Dependencies point to `Shutters.Domain`. `Domain` and `Application` reference no hardware package.
- `Shutters.Device` is the only place that picks implementations. Replacing the simulator must not touch anything else.
- Every service and repository has an interface and is registered through it.
- Shutters, groups, scenarios, schedules and settings each have their own file and repository, and their own service when there is logic. Do not merge them.
- In `Application`, interfaces sit at the root and classes in `Implementations/`.
- Times and durations are `DateTime` and `TimeSpan` in our classes. Raw numbers stay at the borders (files, libraries, formulas), behind a tested conversion such as `ConfigurationTime`. Dates are never computed in `float`, nor through `TotalDays` and the like: the build script refuses them outside `SunCalculator`.
- 0 is closed and 100 is open everywhere in C#. The Zigbee inversion belongs to the real bus.
- The motor owns the position. The repository stores configuration, never state.

## nanoFramework v1

- Stable v1 packages only, with exact versions. Some versions without a preview suffix still depend on v2: read the dependencies before adding or updating one.
- `docs/LIMITS.md` lists the limits of the runtime and of the chips. Check it before adding a thread, a file or many texts.
- No generics, `Nullable<T>`, LINQ, `async` or `record`. The compiler may accept them; the device will not.
- `Array.IndexOf` crashes the runtime on a `string[]` that contains null. Use a loop.
- Dependency injection silently fills `int`, `string` and `TimeSpan` constructor parameters with defaults. Wrap them in an options class.
- Test classes have no instance fields: test methods run without an instance. `[Setup]` and `[Cleanup]` run once per class, not per test, and are counted as tests.
- The assembly of each test project must be named `NFUnitTest`. Its texts are limited to 64 KB in all: `Shutters.Infrastructure.Tests` exists for that, and shares the test doubles of `Shutters.Tests`. Build tests in Debug, and check the number of tests run, not only the exit code.

## Working rules

- Before each commit, `scripts/build-and-test.ps1` passes without any warning.
- TDD: a failing test, the minimum code, then cleanup. Hand-written test doubles only.
- Unit tests cover the details. A few integration tests, in `tests/Shutters.Tests/Integration`, run whole chains with the real wiring and replace only the wire.
- No tuple, neither `Tuple<>` nor `(a, b)`: write a small named type. In a project that does not target nanoFramework, it can be a class or a `record`, whichever fits. In a `.nfproj`, it is a class: the v1 compiler refuses tuples and records. The first project outside nanoFramework needs its own check against tuples in the build script.
- Every test has a short comment above it that says what it checks and why.
- A comment above a function, tests included, is a `/// <summary>`, never `//`. The build script refuses the rest.
- Explicit types, never `var`. Braces always. `new()` when the type is already written on the left, `[a, b]` for arrays, `is not` instead of `!(x is y)`. The build script refuses the rest (IDE0008, IDE0011, IDE0090, IDE0300, IDE0083, set in `.editorconfig`). Check nulls that can really happen.
- Code, commits and repository documentation in English. Console and script messages in French.
- A thread catches what nobody expected, records it with `IErrorLog` and goes on. An expected failure, such as a silent shutter, is not recorded.
- Errors shown to the user go through `ErrorMessageService`, in French and English. A new `ErrorCode` needs both sentences and an Alexa type.
- One short branch per topic, one behaviour per commit, Conventional Commits.
- Anything not run on the device is labelled "not tested on hardware".

## Never

- Commit `config/shutters.json`, `config/groups.json`, `config/scenarios.json`, `config/schedules.json`, `config/settings.json`, a real shutter address, a secret, or a personal e-mail address.
- Rewrite history, create a remote or push without explicit approval.
- Reset a shutter or a wall remote, or write code or instructions that do.
- Add a layer, a pattern or a document the project does not need.
