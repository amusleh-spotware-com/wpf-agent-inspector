# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html). The tool surface is the public contract
(see [RELEASING.md](RELEASING.md)).

## [Unreleased]

## [0.7.0] - 2026-12-31

### Added

- **`interact`, `send_input` and `audit_ui` name an element that covers the target.** `interact` clicks and selections and `send_input` mouse gestures (`mode=wpf`) still act, and add `covered by eN Type #Name at its centre - a user's click there does not reach the target` when another element of the same window is in front of the target's centre; `audit_ui` lists enabled buttons, text boxes, combo boxes and sliders covered that way, one line per covering element. Popups and other windows above the target are not checked. Covered by `MouseCoverTests`, `MouseCoverCommandTests` and `MouseCoverE2ETests`.
- **`record action=replay texts=["10=..."]`** gives a flow the texts the recording left out. A missing one is refused with every step that needs it before the first step runs (it stopped half way before), the text is not written to the recording, and a failure that would show it is answered without its details. Covered by `SuppliedTextsTests` and `ReplayTextsE2ETests`.
- **The guard answers a screen capture or UI script once a session**, also one handed to a VM runner or `ssh`: it names the tools that replace it and the VM server registered in Claude Code's user settings, or the steps to get one. `doctor` lists the VM servers it finds there. Covered by `GuestScriptTests`, `Guard_Post_AfterAScreenScript_NamesTheVmSteps_OnceASession` and `Doctor_SaysWhetherAVmServerIsRegistered`.

### Changed

- **`find_elements` names a parent once.** The first row under a parent ends `< eN Type #Name @AutomationId`; later rows, and rows whose parent is itself an earlier row, end `< eN`. A 20-row answer with 3 parents is 18% fewer tokens. Covered by `FindElementsParentTests` and `FindElementsE2ETests`.
- **An app that exits after an attach is explained**: the next call that names it, by pid or by name, answers its exit code, how long after the attach, this server's last call before it (or the call it did not answer) and, for a launched app, its last output, instead of `pid N is not running`. Covered by `AppExitTests`, `WatchedAppsTests` and `AppExitE2ETests`.
- **The guard's reminder follows a UI edit, not a build**: it comes once, on the first build after a `.xaml` or `.xaml.cs` file was really written, at most every 10 minutes. MCP `build` tools and files named inside `edits=` or `files=` count. It names the view and the `launch path=` of an exe built after the edit, and is dropped when the agent has already called `launch` or `attach`. Covered by `SessionReminderTests`, `GuardAdviceTests` and `Guard_Post_RemindsOnTheFirstBuildAfterAUiEdit_AndOnlyThen`.
- **The xUnit export of `record` presses keys** (Enter, Tab, End, arrows, F keys) on the recorded element instead of skipping the step; letters and chords are exported when recorded with `mode=os`, and the skip says so. Covered by `FlaUiKeysTests` and `RecordE2ETests`.
- **`watch_property action=start`** says when the watch may not end by itself: the element is not loaded now, or the target (`app`, a view model) has no `Unloaded` event. Covered by `WatchNoteTests`.
- **`watch_property` no longer reads the stack on every change of a burst**: past 250 changes a second it reads the caller of every 100th, marks the others `caller=skipped` and says how many. 100 000 changes in a loop hold the UI thread 58 ms instead of 778 ms. Covered by `CallerBudgetTests` and `WatchNoteTests`.

### Fixed

- **A `wait_for` or `ui_health` whose client cancels it stops in the app too**, also when the server goes away or stops waiting for the answer; before, a `wait_for` kept searching the tree every 100 ms until its own timeout, up to 5 minutes. Actions such as `interact` and `send_input` still finish. Covered by `AgentClientTests`, `RequestCancellationTests` and `CancelledCallE2ETests`.
- **`emulate reset=true` no longer stops at a hung UI thread or a restore that throws**: every window, culture and the theme is restored on its own within one 10 s deadline, the answer names what was not restored and why, and a second reset finishes it. When the agent stops, a hung window no longer keeps the others from being restored. Texts are also restored when the app threw while they were being lengthened. Covered by `EmulateResetTests` and `EmulateResetE2ETests`.
- **`trace_log source=http since=N` shows how a request ended that was still running at the last read**: an end takes its own number, so the request is listed once more, marked `(started as #N)`, and not on later reads. An ended request now shows the number of its end; pass the highest `#` you have read. A request cleared or pushed out of the 500-entry log before it ended is not listed. Covered by `HttpReadingTests`, `HttpLogCursorTests` and `HttpLogCursorE2ETests`.
- **`launch timeoutSeconds=` outside 5-300 is no longer changed silently**; the answer ends with `capped at` or `raised to`. Covered by `LaunchOptionsTests` and `LaunchOptionsE2ETests`.
- **`attach` to a 32-bit app on Windows on ARM** no longer hangs for 30 s and fails: `LoadLibraryW` is looked up in the app's own memory instead of in the file on disk. An attach that still times out says whether it was loading the bootstrap or starting the agent. CI now attaches to an emulated x64 and an x86 .NET Framework app on an arm64 machine. Covered by `MappedImageTests` and `NativeArchitectureE2ETests`.

## [0.6.0] - 2026-12-24

### Added
- **`record`** keeps the successful `interact`, `send_input`, `set_focus`, `set_property`, `invoke_method`, `wait_for` and `assert` calls as steps with selectors that survive a restart, replays them with a first-failure stop, and exports them as JSON or as an xUnit + FlaUI test. The text of password boxes, and of calls that name a password, secret or token, is left out; read an export before you commit it. Covered by `RecordingTests`, `SelectorCommandTests` and `RecordE2ETests`.
- **`emulate`** sets window size, layout scale, culture, theme dictionary and longer texts on the running app, undone by `reset=true` or when the agent stops. High contrast is Windows-wide and not offered. Covered by `EmulateCommandTests` and `EmulateE2ETests`.
- **`screenshot compare=<png>`** compares the element with a picture an earlier `path=` saved: `same`, or the changed percentage, up to 10 changed areas with the element in each, and the picture with the areas outlined. Covered by `PixelDifferenceTests`, `ScreenshotComparisonTests` and `ScreenshotCompareE2ETests`.
- **`audit_ui` checks text contrast** (WCAG 2.2: 4.5:1, large text 3:1) of every enabled TextBlock against the colour painted behind it; what it cannot prove is counted as needs review. Covered by `ContrastTests`, `ContrastAuditTests` and `ContrastE2ETests`.
- **`launch`** takes `env=["NAME=value"]` (`NAME=` removes one; values are never printed) and `waitFor=<selector>`, which answers only when that element is on screen, also after a splash window or a relaunch. Covered by `LaunchOptionsTests` and `LaunchOptionsE2ETests`.
- **`detach folder=<path> kill=true`** ends every process whose exe is under that folder, one line each, and names what something keeps restarting; drive roots, the Windows folder and folders holding Program Files or the user profile are refused. Covered by `FolderEndingTests` and `FolderDetachE2ETests`.
- **`watch_property`** records every change of a dependency or view-model property: old and new value, value source and the app method that made it, also when an object in the middle of the path is replaced. Covered by `WatchCommandTests`, `WatchedOwnerTests` and `WatchE2ETests`.
- **`ui_health`** samples input latency, frame rate, visual elements, memory, collections and handles, ends with a verdict, and answers even while the UI thread is blocked. Covered by `HealthVerdictTests`, `HealthCommandTests` and `HealthE2ETests`.
- **`get_properties filter=`** accepts a comma-separated list. Covered by `ArgumentNoteTests`.
- **`force_state`** holds an element in hover, pressed, focused, disabled or a VisualState of its template without the mouse or keyboard focus, names the triggers that became ACTIVE, and restores it with `clear=true` or when the agent stops. Covered by `ForceStateCommandTests` and `ForceStateE2ETests`.
- **`trace_log source=http`**: the app's outgoing HttpClient requests with status and time, or why they failed. No headers, bodies or query values are recorded, and the app's requests are not changed. .NET 8 and later; .NET Framework answers `Unsupported`. Covered by `HttpLogCommandTests` and `TraceLog_SourceHttp_OnAnInjectedNet10App_ShowsTheRequestAnImageSends`.
- **`install --guard-strict`** also denies shell commands that capture the screen or drive a UI by script. Covered by `Install_GuardStrict_AddsTheDenyingHook_AndGuardRemovesIt`.
- **`get_property explain=true`** walks a binding from its source hop by hop and marks the segment that is null, missing or throws. Covered by `BindingExplainTests`.
- **`send_input` pointer gestures inside the app**: right, middle and double click, hover, `wheel=` and `dragTo=` without moving the user's mouse; `mode=os` does them with the real mouse and puts the cursor back. A handler that throws is reported as the app's own error. Covered by `PointerCommandTests`, `PointerSafetyTests`, `PointerE2ETests` and, on CI only, `OsPointerE2ETests`.
- **win-arm64 is built locally** when the ARM64 C++ build tools are installed, and CI launches and attaches to a native arm64 app. Covered by `NativeArchitectureE2ETests`.

### Changed

- **`wpf-agent-inspector call` answers from its own process** instead of starting a `serve` child for every call (`list_apps` 545 -> 387 ms). A one-shot `call` no longer refreshes a stale skill or guard registration; the next `serve` does. `call record action=start` is refused, because the recording would end with the process. Covered by `Call_AnswersFromItsOwnProcess_WithoutStartingAServerChild` and `InProcessServerTests`.
- **An argument name only one declared argument can mean** (`root`/`element`, `limit`/`max`, `timeout_ms`) is bound, and the answer ends with `read root= as element=`; other refusals name the closest argument. Covered by `ArgumentAliasesTests` and `ArgumentAliasE2ETests`.
- **`wait_for`** waits up to 300000 ms (was 60000).
- **`interact` and `send_input` answer a change summary by default**, at most six lines: the element's own state old -> new, opened, closed, hidden and shown windows and popups with their ids, changed texts and a count. An action that shows no effect waits up to 500 ms for one. Covered by `ActionEffectTextTests`, `ActionEffectCommandTests`, `ActedOnStateTests` and `ActionEffectE2ETests`.
- **`audit_ui`** counts a colour that arrives through a data binding as a theme colour, and folds repeats from one control template to one use with `xN`. Covered by `ContrastAuditTests`.
- **`install --guard` only reminds.** The denying hook 0.5.0 and older registered is removed by `install --guard` and by the next server start after an update; `install --guard-strict` brings it back. Tools of other MCP servers are never denied. The reminder and the server instructions end with `audit_ui` and `assert`. Covered by `GuardAdviceTests` and `GuardHooksTests`.
- **`guest` registers its logon task from XML**: a stopped server starts again within a minute, the task no longer has a run-time limit or battery stop, and a long install path is no longer refused. Covered by `GuestTaskXmlTests`.
- **An `Internal` error names the command and its arguments**; text, values, keys, passwords and tokens appear only as their length. Covered by `CallArgumentsTests` and `InternalErrorTests`.
- **`find_elements`** reads `query=` as a selector (`#Name`, `@AutomationId`, `Type#Name`, `Type[n]`, `"exact text"`), tries several words one by one, and on no match says what was searched, how many matches are not visible, and the closest elements. Covered by `FindQueryTests`, `FindElementsCommandTests` and `FindElementsE2ETests`.
- **`get_tree` and the change summary hide text-editor internals**; `parts=true` shows them. Covered by `TextEditorTreeTests`.
- **`binding_errors`** folds traced errors of one shape to the newest example with `xN`, does not repeat a listed live binding, and lists 30 lines by default; `max=` and `verbose=true` widen it. Covered by `TraceFoldTests` and `BindingErrorsFoldTests`.
- **Hyphens, underscores and case in `action=`, `click=` and scroll values do not matter.** Covered by `InputSpellingTests`.

### Fixed

- **A number outside its range is no longer changed silently**; the answer ends with `capped at` or `raised to`. Covered by `ArgumentLimitTests` and `ArgumentNoteTests`.
- **`diff=true` and `snapshot action=diff`** name windows and popups that opened or closed, on every UI thread, instead of answering that nothing changed. Covered by `ActionEffectCommandTests`.
- **`screenshot maxSize=`** no longer returns a picture one pixel over the limit.
- **A server start no longer puts back a guard hook the user removed.** Covered by `Refresh_WithOnlyTheReminders_AddsNoDenyingHook_AndCountsAsCurrent`.
- **The guard judges what a command runs, not its text**: test code, notes and searches that only name a UI library pass, and read-only tools no longer trigger the reminder. Covered by `GuardAdviceTests`, `ShellScannerTests` and `ShellIntentTests`.
- **`interact` close, maximize, minimize and restore work on WPF windows**, and scroll-into-view on any element. Covered by `WindowActionCommandTests`.
- **CI's format step checks the Server, UnitTests, E2ETests and Benchmarks projects too**, and fails when a project does not load.
- **`install` no longer reports a registration that Claude Code dropped.** It goes through `claude mcp add --scope user` when `claude` is on PATH, edits the file otherwise and says why, reads the entry back twice, and exits 1 on a lost write; `uninstall` does the same in reverse, and `doctor` adds the advice. A remote server's token is never put on a command line. Covered by `ClaudeRegistrationTests` and `Install_WithClaudeOnPath_RegistersThroughTheCli_AndUninstallRemovesItTheSameWay`.

## [0.5.0] - 2026-12-17

### Added

- `dialogs` lists the MessageBox and common file dialogs an app shows - which block its UI thread, so no other tool
  can answer - with their texts and buttons, and `action=click button=<text>` (with `input=` for a file name)
  answers one. `interact` now says at once when a click opened a modal dialog instead of waiting out its deadline.
- `assert` answers PASS or FAIL with the expected and actual value, and a screenshot of the element on FAIL.
- `snapshot` remembers the tree under an element (`action=take`) and lists what changed since (`action=diff`).
- `set_property revert=true` restores the exact original value, binding or resource reference - for a TwoWay
  binding the view model's value too.
- `get_xaml` names the element's XAML file, line and column (`source:`) in apps started with `launch`.
- `bundle --out <folder>` writes the tool with its own .NET runtime and a `guest.cmd`, so a VM needs nothing
  installed; `doctor --remote <url> --token <t>` checks a VM's server end to end.
- A BenchmarkDotNet suite (`benchmarks/`) and allocation budgets in the unit tests.

### Changed

- `detach close=true` or `kill=true` without `app=` is refused unless exactly one app is attached, instead of
  ending whichever app it guessed.
- Faster and leaner per-call paths: `diff=true` on a 3000-node window 3.7x faster with 5.6x less memory; a
  screenshot reply no longer copies the PNG into a second large buffer; the unknown-argument check allocates
  almost nothing.

### Fixed

- `launch` retries the agent handshake within `timeoutSeconds` when a cold first start misses its 10 s deadline.
- The wait for a late successor is short only after a non-zero exit with output, so a relauncher that logs and
  exits 0 is followed.
- `AmbiguousElement` says how many matches it did not list.
- `get_xaml` keeps an error answer intact instead of inserting a line into it.

## [0.4.0] - 2026-12-17

### Changed

- **An unknown argument is refused** with `ERROR InvalidArgument` naming the arguments the tool takes. It used to be
  dropped silently, so a misspelt `wait_for value=` (the argument is `equals=`) answered `satisfied` on any value.

### Fixed

- `launch` follows an app that relaunches itself when the first process lingers, or when the new process starts
  only after the first one exited (cTrader in the ui-lab VM), instead of answering a timeout or `AppExited`.
- `audit_ui` measures text in the element's own `TextOptions.TextFormattingMode`, so a `Display`-mode label that fits
  is no longer reported as clipped.
- `audit_ui` no longer reports a template part's colour as off-theme when the part only shows its control's brush
  through `TemplateBinding`; the control's own value is judged instead (cTrader: 220 uses fell to 24 real literals).
- `get_resources` (and every value listing) shows a value owned by another UI thread as
  `{Type owned by another UI thread}` instead of failing the whole call with `Internal`.
- `interact` and `send_input` with `diff=true` compare the same window before and after, so an action that
  detaches its own target (a recycled drop-down item) no longer reports the whole window as removed.
- `call` writes UTF-8 when its output is redirected, so non-ASCII UI text (Cyrillic, `€`, no-break spaces) reaches
  the caller intact; its stderr and the guard hooks' input are UTF-8 too.
- A startup crash is reported at once again: `launch` waits for a late successor only when the dead process exited
  silently, and never for a `.dll` launch.

## [0.3.0] - 2026-12-17

### Added

- **Drive an app in a VM from the host.** `serve --http <url>` serves MCP over HTTP behind a bearer token (`--token`
  or `--token-file`; every request without it answers 401). `guest`, run once inside the VM, registers a logon task
  that starts it in the console session (`/IT`, `--run-level highest` by default so apps started elevated can be
  inspected), opens the firewall port, creates the token and prints the host's command.
  `install --remote <url> --token <t> --name <server>` registers it next to the local server (Claude Code, VS Code,
  Cursor and Windsurf entry shapes); `uninstall --name` removes one entry.
- `call --url --token` calls a remote server from the shell; `call --save <png>` writes a returned screenshot.
- `install --token-file` keeps the token out of shell history; `--name` defaults to `wpf-agent-inspector-remote` with
  `--remote`, so the local entry is never replaced. The guest firewall rule accepts the local subnet only.

### Fixed

- `launch` of an app that relaunches itself (the first process exits after starting a second) follows the new
  process and attaches to it, instead of answering a broken pipe.
- Waiting for a launched app to exit no longer hangs on output streams a child process inherited.
- An app WpfAgentInspector cannot read (it runs at a higher integrity level) answers `AttachFailed` with the
  elevation remedy instead of `NotWpf`.

## [0.2.0] - 2026-12-17

### Added

- **`audit_ui`**: clipped text (measured against the layout clip, so a 60 px label holding 183 px of text is
  caught), elements past the window edge, off-theme colours (a brush whose colour is in no resource dictionary,
  grouped by colour with every use) and buttons with no accessible name.
- **`get_datacontext`**: an element's view model - type, INotifyPropertyChanged, where it was set, every property's
  live value and each command's CanExecute.
- **`set_resource`**: replaces a resource live in the dictionary that defines it; DynamicResource users repaint.
- **`diff=true`** on `interact` and `send_input`: the + added and - removed lines of the window's tree.
- **`find_elements query=`**: one word matched against name, automation id, displayed text and type.
- **`detach close=true`**: closes the main window and waits up to 10 s; `kill=true` still forces it.
- **Exceptions in `trace_log`**: unhandled, dispatcher and unobserved-task exceptions, each with its first frame.
- **`ElementNotFound` lists the closest elements** by name, automation id and text.
- `mine-sessions`: `wpf_scan.py`, a WPF lens over session transcripts (UI tools, hand-rolled shell UI work,
  user interventions).

### Changed

- A list item, tab or other content control whose content is a view-model object now shows the text it renders
  in `get_tree`, `find_elements text=` and `"text"` selectors.
- A click on a disabled button names its command and that command's CanExecute.

### Fixed

- `launch` of an app that exits during startup answers `AppExited` with the exit code and the app's last output,
  instead of a timeout that claimed 90 s.
- A launched app no longer inherits the server's or the `call` command's standard handles, so `call launch`
  returns at once and leaves the app running (it used to kill the app with the server's process tree).
- `call --json` with invalid JSON answers `ERROR InvalidArgument` and exit code 2 instead of a stack trace.
- A timeout names the command and the real deadline; a timeout on an app that exited answers `AgentLost`.
- `launch` with an empty path answers `LaunchFailed` instead of an unhandled exception.
- `get_resources` no longer creates every deferred resource of the app to print it: a resource WPF has not created
  yet is listed as `(not created yet)`. Creating them all ran app code and, in cTrader, threw and closed the app.

## [0.1.0] - 2026-12-17

### Added

- **WpfAgentInspector, first release.** An MCP server and .NET global tool (`wpf-agent-inspector`) that attaches to a running
  WPF app on .NET Framework 4.6.2+ or .NET 8+ and gives an agent 27 tools: `list_apps`, `attach`,
  `launch`, `detach`, `app_info`, `get_tree`, `find_elements`, `element_at`, `get_focus`,
  `get_properties`, `get_property`, `set_property`, `binding_errors`, `get_resources`, `get_styles`,
  `list_methods`, `invoke_method`, `trace_events`, `trace_log`, `screenshot`, `highlight`,
  `get_layout`, `get_xaml`, `interact`, `send_input`, `set_focus` and `wait_for`.
- **Attach without changing the app.** A NativeAOT bootstrap written in C# joins the app's runtime -
  CoreCLR through `hostfxr`, the .NET Framework CLR through `ICLRRuntimeHost` - for x64 and x86 apps;
  `launch` loads the agent through `DOTNET_STARTUP_HOOKS` before `Main` runs.
- **Many agents, many apps.** Each app serves a per-process named pipe with a length-prefixed binary
  protocol; replies are multiplexed by request id.
- **`wpf-agent-inspector install --skill --guard`.** Registers the server with Claude Code, Cursor, VS Code and
  Windsurf, installs the agent skill, and installs Claude Code hooks: `PreToolUse` denies screen
  captures and UI-automation scripts in WPF workspaces, `PostToolUse` reminds the agent to verify UI
  changes live, `SessionStart` announces WpfAgentInspector. Covered by `GuardPolicyTests` and
  `Install_RegistersTheServerSkillAndHooks`.
- **Update notice.** At most once a day a tool answer ends with
  `UPDATE wpf-agent-inspector X -> Y is available - run: dotnet tool update -g WpfAgentInspector`. Covered by
  `Serve_WithANewerRelease_AppendsTheUpdateNoticeToAToolAnswer`.

[Unreleased]: https://github.com/amusleh-spotware-com/wpf-agent-inspector/compare/v0.7.0...HEAD
[0.7.0]: https://github.com/amusleh-spotware-com/wpf-agent-inspector/compare/v0.6.0...v0.7.0
[0.6.0]: https://github.com/amusleh-spotware-com/wpf-agent-inspector/compare/v0.5.0...v0.6.0
[0.5.0]: https://github.com/amusleh-spotware-com/wpf-agent-inspector/compare/v0.4.0...v0.5.0
[0.4.0]: https://github.com/amusleh-spotware-com/wpf-agent-inspector/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/amusleh-spotware-com/wpf-agent-inspector/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/amusleh-spotware-com/wpf-agent-inspector/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/amusleh-spotware-com/wpf-agent-inspector/releases/tag/v0.1.0
