# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html). The tool surface is the public contract
(see [RELEASING.md](RELEASING.md)).

## [Unreleased]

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

[Unreleased]: https://github.com/amusleh-spotware-com/wpf-agent-inspector/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/amusleh-spotware-com/wpf-agent-inspector/releases/tag/v0.1.0
