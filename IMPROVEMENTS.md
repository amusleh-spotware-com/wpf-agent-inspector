# Improvements backlog

Closed rows: [IMPROVEMENTS-ARCHIVE.md](IMPROVEMENTS-ARCHIVE.md)

## Open

| Finding | Tool | Proposed change | Expected saving | Rejected |
|---|---|---|---|---|
| **I1** win-arm64 apps cannot be injected on a machine without the ARM64 C++ build tools; the release builds the arm64 bootstrap on CI only | `attach` | build the arm64 bootstrap locally when the toolchain exists, and run an arm64 E2E leg | one more architecture verified end to end | - |
| **I3** `wpf-agent-inspector call` starts a whole `serve` child per call (~1 s each); a smoke test of 4 tools paid ~4 s of process start | `call` | host the tools in-process for `call` (one service provider, no stdio hop) | ~1 s per probe call | - |
| **I4** an `Internal` error used to name only the exception type; finding two agent bugs took a probe test per error | agent errors | shipped: the first WpfAgentInspector stack frame is appended; next, include the command name and arguments | one probe round per unexplained error | - |
| **I5** CI `dotnet format style` flagged `IMPORTS` in TreeWriter.cs while the in-server `format verify=true` said clean; and CI format logs "Required references did not load" for Server, UnitTests and E2ETests, so those three are not checked | CI format step | restore with the same `WpfAgentInspectorBootRids` before `dotnet format`; report the IMPORTS gap upstream to TerseSharp | one red CI round | - |
| **I2** `get_tree` shows TextBox internals (`TextBoxView`, `AdornerLayer`) that are not template parts, ~3 lines per text box | `get_tree` | hide editor internals the way template parts are hidden, behind `parts=true` | ~10% of a form's tree | - |
