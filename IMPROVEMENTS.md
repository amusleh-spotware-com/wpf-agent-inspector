# Improvements backlog

Closed rows: [IMPROVEMENTS-ARCHIVE.md](IMPROVEMENTS-ARCHIVE.md)

## Open

| Finding | Tool | Proposed change | Expected saving | Rejected |
|---|---|---|---|---|
| **I5** CI `dotnet format style` flagged `IMPORTS` in TreeWriter.cs while the in-server `format verify=true` said clean; and CI format logs "Required references did not load" for Server, UnitTests and E2ETests, so those three are not checked | CI format step | restore with the same `WpfAgentInspectorBootRids` before `dotnet format`; report the IMPORTS gap upstream to TerseSharp | one red CI round | - |
