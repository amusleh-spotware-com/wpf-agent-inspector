# WpfAgentInspector

**Live eyes and hands inside a running WPF app - 38 tools over MCP.** Your coding agent sees what the
user sees, from the objects WPF renders, not from pixels.

WpfAgentInspector attaches to any running WPF app - .NET Framework 4.6.2+ or .NET 8+, x64 or x86 - without
changing it, and answers from the live object graph: the visual, logical and automation trees, every
property with its value source, bindings and binding errors, styles and active triggers, resources,
layout, routed events and screenshots of single elements. It operates the UI through UI Automation
and in-app input, with no focus stealing. Several agents can attach to one app, and one agent to
several apps.

## Install

```bash
dotnet tool install -g WpfAgentInspector
wpf-agent-inspector install --skill --guard
```

Restart your agent. It works with Claude Code, Cursor, VS Code, Windsurf and any MCP client over stdio.
`wpf-agent-inspector doctor` checks the setup. `--guard` reminds the agent to check UI changes in the live app
(`--guard-strict` also denies screen-capture commands); `--skill` teaches the agent the tools.

## Tools

| Group | Tools |
|---|---|
| Apps | `list_apps` · `attach` · `launch` · `detach` · `app_info` |
| Trees | `get_tree` · `find_elements` · `element_at` · `get_focus` |
| Properties & bindings | `get_properties` · `get_property` · `set_property` · `binding_errors` |
| Styles & resources | `get_styles` · `get_resources` · `force_state` |
| Code | `list_methods` · `invoke_method` |
| Visuals | `screenshot` (`compare=` diffs against a saved PNG) · `highlight` · `get_layout` · `get_xaml` · `audit_ui` |
| View model and theme | `get_datacontext` · `set_resource` · `emulate` |
| Input | `interact` · `send_input` · `set_focus` · `wait_for` |
| Checks | `assert` · `snapshot` · `record` |
| Dialogs | `dialogs` |
| Diagnostics | `watch_property` (in a burst over 250 changes a second most methods are not read, and it says so) · `ui_health` · `trace_events` · `trace_log` (`source=http`: the app's HttpClient requests; `since=N` also shows how running ones ended) |

An argument a tool does not take is refused with the list it does take, never silently ignored. `get_xaml` names
the XAML file, line and column of an element in an app started with `launch`. `find_elements` names each parent once, then
only by its id. `interact` says when the target is `covered by` another element, an app that exited is answered with its exit
code and last output, and `record action=replay texts=["3=..."]` gives a replay the passwords the recording left out.

**Drive an app in a VM from your machine:** `wpf-agent-inspector bundle --out <folder>` writes the tool with its own
.NET runtime; copy the folder into the VM and run `guest.cmd` there (it serves MCP over HTTP from the console
session with a bearer token), then `wpf-agent-inspector install --remote http://<vm>:5590/mcp --token <token> --name
wpf-agent-inspector-vm` on the host. `doctor --remote <url> --token <token>` checks it. The local and the VM server
work side by side.

WpfAgentInspector checks for a new release at most once a day; `WPF_AGENT_INSPECTOR_UPDATE=0` turns that off.

Source, docs and issues: https://github.com/amusleh-spotware-com/wpf-agent-inspector
