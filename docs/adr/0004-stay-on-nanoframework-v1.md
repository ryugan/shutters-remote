# 4. Stay on nanoFramework v1 for now

Date: 2027-01-02. Status: accepted, decided on 30 December 2026. Meant to be replaced when v2 is stable.

## Context

Version 2 brings generics, but was still a preview when the choice was made. The packages of v1 and v2 cannot be mixed, and some versions without a preview suffix already depend on v2.

## Decision

Stable v1 packages only, with exact versions. The dependencies of a package are read before it is added or updated.

## Consequences

- No generics, `Nullable<T>`, LINQ, `async`, tuples nor records. Arrays and small named types replace them, and the test doubles are written by hand. The traps already met are in [`CLAUDE.md`](../../CLAUDE.md).
- **The coupling is real.** In the C# code of the application, the `nanoFramework.*` namespaces only appear in three files of `Shutters.Infrastructure`: [`ConfigurationText`](../../src/Shutters.Infrastructure/ConfigurationText.cs), [`ResourceMeter`](../../src/Shutters.Infrastructure/ResourceMeter.cs) and [`Esp32SerialPins`](../../src/Shutters.Infrastructure/ZigbeeModule/Esp32SerialPins.cs). But the project files, the tests and the scripts all depend on it.
- To keep the way to v2 open, `Domain` and `Application` reference no hardware package. [A project](../../tests/Shutters.Portability/Shutters.Portability.csproj) compiles the same files with standard .NET at each build, and fails if one of them starts to depend on nanoFramework. Compiling them with v2 has not been tried.
- **What would change this decision:** a stable v2, with the libraries used here. A new note will then replace this one.
