# CLAUDE.md

This file provides guidance to Claude Code when working with code in this repository.

## What this is

WpfAgentInspector is an MCP server shipped as the .NET global tool `wpf-agent-inspector` (package id `WpfAgentInspector`). It attaches to
a running WPF app and gives a coding agent the live visual, logical and automation trees, every property
with its value source, bindings, styles, triggers, resources, layout, routed events, screenshots of single
elements and input - so the agent checks its UI work against the real app instead of pixels.

Prime directive, used to settle design arguments: **an answer from the live object graph beats a guess
from pixels.** A tool that does not beat the screenshot or script it replaces does not ship, and a tool
without an E2E test is not done.

## 🚫 HARD GATE - develop WpfAgentInspector with TerseSharp, verify it with WpfAgentInspector

Every read, search, edit, build and test of this repository goes through the `terse-sharp` MCP server
(`get_file_outline`, `search_symbols`, `find_usages`, `replace_symbol_body`, `edit_text`, `build`,
`run_tests`, `changed_files`, `diff_symbols`, `history`). Every check of how a WPF app behaves goes
through WpfAgentInspector itself - the freshly built `src/WpfAgentInspector.Server/bin/<Configuration>/net11.0/wpf-agent-inspector.dll`
via `dotnet <that dll> call <tool> --json '{...}'`, never the installed tool, which is whatever
`dotnet tool update` last put on PATH. Say which binary answered.

## Commands

```bash
dotnet build WpfAgentInspector.slnx
dotnet test  WpfAgentInspector.slnx                     # unit + integration + E2E
dotnet pack src/WpfAgentInspector.Server -c Release -o artifacts/nupkg
dotnet src/WpfAgentInspector.Server/bin/Debug/net11.0/wpf-agent-inspector.dll call get_tree --json '{"app":"MyApp"}'
```

Those shell forms are for humans and CI. From an agent they are `build`, `run_tests`, `rerun_failed`,
`cleanup verify=true fix=ci` and `gate`. Requirements: Windows, the .NET 11 SDK (`global.json`), the .NET 10
runtime for the Net10 sample, and the Visual Studio C++ build tools - NativeAOT links the bootstrap.

## Architecture

Four projects. **The agent holds all WPF logic, the server holds only MCP plumbing, injection and install.**

| Project | TFMs | Role |
|---|---|---|
| `src/WpfAgentInspector.Agent` | net462, net8.0-windows, net11.0-windows | runs **inside the target app**: `PipeHost` serves `\\.\pipe\wpf-agent-inspector-<pid>`, `CommandRouter` dispatches one command per tool, `Ui.RunAsync` marshals onto the element's dispatcher with a 10 s deadline. Zero package dependencies. |
| `src/WpfAgentInspector.Boot` | net11.0 NativeAOT shared library | the injected native bootstrap, export `WpfAgentInspectorBoot`: joins CoreCLR through `hostfxr_initialize_for_runtime_config` + `load_assembly_and_get_function_pointer`, or the .NET Framework CLR through `ICLRMetaHost` / `ICLRRuntimeHost::ExecuteInDefaultAppDomain`. |
| `src/WpfAgentInspector.Server` | net11.0 (Windows-only; `PackAsTool` refuses a `-windows` TFM) | `wpf-agent-inspector`: MCP host and tools (`Tools/`), sessions and injection (`Sessions/`, `Native/`), guard hooks (`Guard/`), installer and doctor (`Install/`), update check (`Updates/`). Links `src/WpfAgentInspector.Agent/Protocol/*.cs` and the boot request types. |
| `samples/WpfAgentInspector.Sample.*` | net11.0-windows, net10.0-windows, net48 | one shared XAML app built three times; the E2E targets. Startup flags (`--relaunch*`, `--fail-startup`, `--second`) reproduce real apps' startup behaviour. |
| `benchmarks/WpfAgentInspector.Benchmarks` | net11.0-windows | BenchmarkDotNet suite of the per-call hot paths; `dotnet run -c Release -- --filter "*"` (in-process by default). |

**Attach flow:** `ProcessCatalog` finds WPF apps by their `HwndWrapper[` windows → `TargetProcess.Inspect`
reads the runtime (`coreclr.dll` path or `clr.dll`) and architecture → `AgentFiles` stages the agent and
bootstrap in `%LOCALAPPDATA%\WpfAgentInspector\<kind>\<content hash>` (a target app locks what it loaded) →
`Injector` calls `LoadLibraryW` then `WpfAgentInspectorBoot` through `CreateRemoteThread`, export addresses from
`PeExports` (no local `LoadLibrary`, so x86 targets work from the x64 server; kernel32 is read from the target's own memory by
`MappedImage`, because on Windows on ARM the file on disk has other offsets) → `AgentClient` connects
and multiplexes requests by id. `launch` skips injection for .NET 8+ apps with `DOTNET_STARTUP_HOOKS`.

**Agent version per target:** .NET Framework → net462; .NET 8-10 → net8.0-windows; .NET 11+ →
net11.0-windows. A process-wide named event (`Local\wpf-agent-inspector-agent-<pid>`) keeps a second copy - another
AppDomain or AssemblyLoadContext - from serving the same pipe.

### Responses and errors

Answers are compact text built by the agent: one line per element, `eN Type #Name @AutomationId "text" WxH flags`.
Element ids are `eN` from a process-wide `Handles` table (weak references), stable while the element lives.
Errors are `ERROR <Code>: <message>\nremedy: <remedy>` from `AgentErrors`/`ServerErrors`; an unexpected
exception renders as `Internal` with its first WpfAgentInspector stack frame. **Never answer what you cannot prove**:
an ambiguous selector lists candidates (`AmbiguousElement`), an ambiguous app lists pids (`AmbiguousApp`).

## 🚫 HARD GATE - the agent runs inside other people's apps

- **Never block or crash the host.** Every UI access goes through `Ui.RunAsync`/`Ui.OnAsync` with the
  deadline; every handler is wrapped by `CommandRouter.DispatchAsync`; nothing throws into WPF.
- **Materialize inside the dispatcher call.** A lazy `IEnumerable` returned from a `Ui.RunAsync` lambda
  is enumerated on the pipe thread and throws `The calling thread cannot access this object` (shipped once
  in `get_focus`; `.ToList()` inside the lambda).
- **No dependencies, no tuples on net462.** The agent loads into apps that own their own `System.Memory`,
  `System.ValueTuple` and `System.Text.Json` versions. Use records instead of tuples, `TextScan` for
  span-or-not string helpers under `#if NET`, and hand-written protocol code.
- **The pipe is current-user only** (`PipeOptions.CurrentUserOnly` on .NET).

## 🚫 HARD GATE - the docs ship with the change

`README.md`, `NUGET_README.md` and `src/WpfAgentInspector.Server/Assets/SKILL.md` are part of the tool surface; the
skill is installed by `wpf-agent-inspector install --skill` into the agent's context. A change to a tool, a parameter,
a default or a response format updates all three and `CHANGELOG.md` under `## [Unreleased]` in the same
commit. `CensusE2ETests.EveryAdvertisedTool_IsTaughtByTheSkillAndBothReadmes` enforces the names.

## Adding or changing a tool

1. The behaviour is an agent command in `src/WpfAgentInspector.Agent/Commands/` registered in `CommandRouter.Create`.
2. The MCP tool is a one-line forward in `src/WpfAgentInspector.Server/Tools/` - `[McpServerTool(Name = "snake_case")]`,
   a `[Description]` that says what it answers and what it replaces, every optional parameter with a C#
   default, `app` first. Keep two or three tools per class: the TerseSharp code-health policy rejects a
   file of wide MCP signatures.
3. An integration test in `tests/WpfAgentInspector.IntegrationTests` against `SampleWindow`, asserting values.
4. An E2E test in `tests/WpfAgentInspector.E2ETests` against the sample apps, and the name in
   `CensusE2ETests.Exercised` (both directions are checked), plus the docs above.
5. If it replaces a shell command or another tool, extend `GuardPolicy` and `GuardPolicyTests` in both
   directions (the replaced command denied, the neighbouring one still allowed).

Removing or renaming a tool, making a parameter required, changing a response format or bumping
`ProtocolInfo.Version` is a **MAJOR** change (see `RELEASING.md`).

## 🚫 HARD GATE - nothing lands without tests at every tier it can reach

This repository is changed by several agents at once; the census tests, not reviewers, keep it honest. They run
in `dotnet test` and in CI, and they fail the build:

| Tier | What it must cover | Enforced by |
|---|---|---|
| Unit | every server type (`src/WpfAgentInspector.Server`, `Tools/` excepted) is referenced by a unit test | `CensusUnitTests` + `tests/untested-server-types.txt`, a ratchet that may only **shrink** |
| Integration | every agent command in `CommandRouter` is called by an integration test | `CensusIntegrationTests` |
| E2E | every advertised MCP tool is called by an E2E test and named in README, NuGet README and SKILL | `CensusE2ETests` |
| Any | a pull request that changes `src/**.cs`/`.xaml` changes `tests/**.cs` | `.github/scripts/require-tests.ps1` in CI |

An agent feature needs all three tiers; a server-only feature (a CLI command, Win32 dialogs, remote mode) needs unit
and E2E, and says so in its tests. Write the test first and watch it fail on the old code - a test that has never
been red proves nothing. Never edit the ratchet file to make a new type pass: write its unit test.

## 🚫 HARD GATE - measure before and after a hot-path change

`benchmarks/WpfAgentInspector.Benchmarks` (BenchmarkDotNet, in-process) covers the paths every call crosses: the pipe
protocol, value formatting, tree diff, argument checks and the guard. Before changing one of them - or adding a
new per-call path - run the matching benchmark, change, run it again, and put both numbers in the commit message;
a change that is slower or allocates more is not merged without a reason written there. The deterministic half is
`AllocationBudgetTests` (unit tier): every budget there is a hard limit, and a new hot path adds its own. CI runs
the suite with `--job Dry` so it always compiles and runs. See `benchmarks/README.md`.


## 🚫 HARD GATE - continuous improvement: every task ends with a tool-usage review

Before declaring a task done, review the tool calls the task made - round trips, payload, fallbacks,
failures, unanswerable questions - measured, not impressionistic. Every finding is one row in
`IMPROVEMENTS.md` (`## Open`: Finding | Tool | Proposed change | Expected saving | Rejected); a closed row
moves to `IMPROVEMENTS-ARCHIVE.md` (`## Closed`: Finding | Tool | Change | Outcome). One heading pair, one
table and one pointer line per file, no prose. `/mine-sessions` measures real sessions and fills the
backlog; `/ship-improvements` closes it; `/sync-docs` re-aligns the docs; `/release` cuts a version.

## 🚫 HARD GATE - async and allocation discipline

The server's request path is async end to end (`src/BannedSymbols.txt` makes `.Result`, `.Wait()`,
`Thread.Sleep`, synchronous file reads and writes and `Dispatcher.Invoke` build errors). Process and
thread waits use `ThreadPool.RegisterWaitForSingleObject` (`ThreadWait`), not a blocking wait. Spans for
inspection, strings only for values that leave the method. `runtime-async=on` for net11 projects under
`src/`.

## 🚫 HARD GATE - a green build and a green suite are not a green CI

CI (`.github/workflows/ci.yml`, windows-latest) also runs `dotnet format analyzers` and `dotnet format
style` with `--verify-no-changes --severity info`, packs with the win-arm64 bootstrap, and verifies the
package payload and the installed tool. Locally: `build`, `run_tests`, then `cleanup verify=true fix=ci`.

## Release gate

No tag, pack or push while a code review is open or a CRITICAL/WARNING is unaddressed. Every
`## [X.Y.Z] - date` heading in `CHANGELOG.md` has a link definition, and `[Unreleased]` compares against the
newest tag. Use `/release`.

## Traps that cost time - session-hardened

- **A background-less panel rendered blank.** An absolute `VisualBrush.Viewbox` with `Stretch.Fill` drew
  nothing for a `StackPanel` without a background; draw over `VisualTreeHelper.GetDescendantBounds` with
  `Stretch.None` (`Capture.Render`).
- **A list item's own automation peer has no SelectionItem pattern.** Select through the owning
  `ItemsControl`'s `ItemAutomationPeer` (`TreeWriter.ItemPeerOf`).
- **WPF emits binding traces only after `PresentationTraceSources.Refresh()`** unless a debugger is
  attached; `TraceLog.Install` calls it before adding its listener.
- **"The main window" is `Application.MainWindow`**, not the first presentation source: a window on a
  second UI thread can come first.
- **The protocol files are compiled into both the agent and the server.** A test project referencing both
  needs `Aliases="agent"` on the agent reference and `extern alias agent;`.
- **The bootstrap is published by the server build** (`WpfAgentInspectorPublishBootstrap`, restore then publish per
  RID into `artifacts/boot/<rid>`). Locally only the RIDs whose MSVC libraries exist can link; CI passes
  `WpfAgentInspectorBootRids=win-x64+win-x86+win-arm64` - `+`, because an escaped `%3B` stays one literal item (it broke the first CI run) and the MSBuild command line splits on commas. win-arm64 joins the local default when vswhere finds `VC.Tools.ARM64`.
- **A target that builds other projects must skip `DesignTimeBuild`**, or `dotnet format` cannot load the project, prints
  `Required references did not load`, skips it and exits 0; `.github/scripts/verify-format.ps1` fails on that line.
- **`DragDrop.DoDragDrop` blocks the UI thread until real mouse input arrives.** An in-app gesture that starts one is woken
  by `DragLoopWaker` and cancelled by `DragDropGuard`; without it a test held the thread for 299 s. It posts Escape only to
  OLE's own window (`CLIPBRDWNDCLASS`): posted to any captured window, it answered a dialog the user was pressing OK in with Cancel.

- **A test that starts the server must isolate `CLAUDE_CONFIG_DIR` too**, not only `WPF_AGENT_INSPECTOR_HOME`
  (`ServerProcess.IsolatedEnvironment`): the start-up refresh rewrote the developer's real settings file.
- **An empty `app=` picks an app.** A shell variable holding a pid that came back empty made `detach kill=true` end
  a cTrader nobody attached; `detach close/kill` now refuses without `app=`, but check the variable anyway.
- **The cold first start of a freshly built app is slow**, and an agent's `hello` can miss its 10 s deadline;
  `launch` retries within `timeoutSeconds`. `WPF_AGENT_INSPECTOR_FAULT_SLOW_HELLO_MS` reproduces it in tests.
- **UIA Invoke on a WPF button raises Click asynchronously**, so a click that opens a MessageBox returns at once;
  `interact` checks for a `#32770` dialog afterwards. A handler that blocks synchronously is caught by `Ui.WatchAsync`.
- **Windows reports a process's exit code before its exit time**: `ProcessEnd.At` is null right after a kill, so `WatchedApps` waits
  for it. The answer without the wait failed 12 of 12 times locally and passed on CI.
- **The C# MCP client 2.0.0 sends no `notifications/cancelled`** when a `CallToolAsync` token is cancelled; a cancel test sends it
  itself (`CancelledCallE2ETests`).
- **`Dispatcher.InvokeAsync` with an already cancelled token returns an aborted operation**, and `Abort()` on it throws a
  NullReferenceException; `Ui.RunAsync` aborts only a `Pending` one.
- **Undo and its layout pass run in ONE dispatcher operation.** With the layout in a second one, a handler of the app that throws on
  the restored size ran in WPF's own layout pass in between, unhandled, and ended the UI thread (`EmulationPart.RestoreInOneStep`).
- **A task's `RestartOnFailure` does not start a killed process again**; the one-minute repetition in `GuestTaskXml` does.
- **BenchmarkDotNet's out-of-process toolchain races on the agent's obj folder** (two references build it at once):
  the suite runs `--inProcess`; BenchmarkDotNet 0.15 does not know the .NET 11 runtime, 0.16 does.

## Definition of done

- [ ] `build` clean, read before any test result; `run_tests` green over unit, integration and E2E.
- [ ] `gate` clean and `cleanup verify=true fix=ci` clean.
- [ ] New behaviour has tests at every tier it reaches (the census tests pass), asserting values, observed failing first.
- [ ] A hot-path change carries before/after benchmark numbers in its commit, and `AllocationBudgetTests` pass.
- [ ] Docs gate: README, NUGET_README, SKILL.md, CHANGELOG.
- [ ] Tool-usage review written; findings in `IMPROVEMENTS.md`.
- [ ] `code-review-gate` run; every CRITICAL and WARNING fixed or justified in writing.
- [ ] Commit by path, never `-A`; no `Co-Authored-By`.

## Versioning

Versions come from git tags via MinVer (`v` prefix); no version is stored in any file. See `RELEASING.md`.
