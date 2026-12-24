# Improvements backlog

Closed rows: [IMPROVEMENTS-ARCHIVE.md](IMPROVEMENTS-ARCHIVE.md)

## Open

| Finding | Tool | Proposed change | Expected saving | Rejected |
|---|---|---|---|---|
| **I5** CI `dotnet format style` flagged `IMPORTS` in TreeWriter.cs while the in-server `format verify=true` said clean; and CI format logs "Required references did not load" for Server, UnitTests and E2ETests, so those three are not checked | CI format step | restore with the same `WpfAgentInspectorBootRids` before `dotnet format`; report the IMPORTS gap upstream to TerseSharp | one red CI round | - |
| **I35** user report: after `dotnet tool install` + `install`, the server was missing from Claude Code's user MCPs; `doctor` said `claude-code NotRegistered` in `%CLAUDE_CONFIG_DIR%\.claude.json` while VS Code was registered - Claude Code rewrites `.claude.json` from memory and drops an edit made while a session is open | `install` | register Claude Code through `claude mcp add -s user wpf-agent-inspector -- wpf-agent-inspector serve` when `claude` is on PATH (JSON edit only as fallback), and after any registration re-read the file and report a lost write | one silent missing-server setup and a manual diagnosis per affected user | - |
