# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html). The tool surface is the public contract
(see [RELEASING.md](RELEASING.md)).

## [Unreleased]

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

[Unreleased]: https://github.com/amusleh-spotware-com/wpf-agent-inspector/compare/v0.2.0...HEAD
[0.2.0]: https://github.com/amusleh-spotware-com/wpf-agent-inspector/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/amusleh-spotware-com/wpf-agent-inspector/releases/tag/v0.1.0
