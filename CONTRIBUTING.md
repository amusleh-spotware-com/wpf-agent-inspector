# Contributing

## Build and test

```bash
dotnet build WpfAgentInspector.slnx
dotnet test WpfAgentInspector.slnx
```

Requirements: Windows, the .NET 11 SDK (`global.json`), the .NET 10 runtime and the .NET Framework 4.8
developer pack for the sample apps, and the Visual Studio C++ build tools (NativeAOT links the bootstrap).

| Tier | Project | What it proves |
|---|---|---|
| Unit | `tests/WpfAgentInspector.UnitTests` | protocol, PE export parsing, versions, guard, installer, update check |
| Integration | `tests/WpfAgentInspector.IntegrationTests` | every agent command against a live WPF window in-process |
| E2E | `tests/WpfAgentInspector.E2ETests` | the packaged server over stdio, injected into .NET 11, .NET 10 and .NET Framework 4.8 sample apps |

## Rules

1. **Nothing lands without tests.** `CensusE2ETests` fails when an advertised tool has no E2E test or is not named
   in the README, the NuGet README and the skill; `CensusIntegrationTests` when an agent command has no integration
   test; `CensusUnitTests` when a server type has no unit test (the `tests/untested-server-types.txt` ratchet only
   shrinks); and CI refuses a pull request that changes `src/` without changing `tests/`.
2. **Assert values, never survival.** A test that cannot fail on the sample apps is not coverage.
3. **Docs ship with the change**: `README.md`, `NUGET_README.md`, `src/WpfAgentInspector.Server/Assets/SKILL.md`
   and `CHANGELOG.md` under `[Unreleased]`.
4. **The agent runs inside other people's apps.** It must not throw into the app, block its UI thread
   or load extra assemblies: no package dependencies, every UI call through `Ui.RunAsync` with a deadline.
5. **The agent targets net462.** No `ValueTuple`, no span-only APIs outside `#if NET`.
6. **Measure hot paths.** Run `benchmarks/WpfAgentInspector.Benchmarks` before and after a change to the protocol,
   value formatting, tree diff, argument checks or the guard, and keep `AllocationBudgetTests` green.

See [CLAUDE.md](CLAUDE.md) for the full working rules and [IMPROVEMENTS.md](IMPROVEMENTS.md) for the backlog.
