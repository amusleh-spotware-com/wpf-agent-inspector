# WpfAgentInspector

**Live eyes and hands inside a running WPF app - 30 tools over MCP.** Your coding agent sees what the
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
`wpf-agent-inspector doctor` checks the setup. `--guard` denies screen captures and UI-automation scripts in WPF
workspaces and points the agent at the WpfAgentInspector call instead; `--skill` teaches the agent the tools.

## Tools

| Group | Tools |
|---|---|
| Apps | `list_apps` · `attach` · `launch` · `detach` · `app_info` |
| Trees | `get_tree` · `find_elements` · `element_at` · `get_focus` |
| Properties & bindings | `get_properties` · `get_property` · `set_property` · `binding_errors` |
| Styles & resources | `get_styles` · `get_resources` |
| Code | `list_methods` · `invoke_method` |
| Visuals | `screenshot` · `highlight` · `get_layout` · `get_xaml` · `audit_ui` |
| View model and theme | `get_datacontext` · `set_resource` |

An argument a tool does not take is refused with the list it does take, never silently ignored.

**Drive an app in a VM from your machine:** run `wpf-agent-inspector guest` once inside the VM (it serves MCP over
HTTP from the console session with a bearer token), then `wpf-agent-inspector install --remote http://<vm>:5590/mcp
--token <token> --name wpf-agent-inspector-vm` on the host. The local and the VM server work side by side.
| Input | `interact` · `send_input` · `set_focus` · `wait_for` |
| Diagnostics | `trace_events` · `trace_log` |

WpfAgentInspector checks for a new release at most once a day; `WPF_AGENT_INSPECTOR_UPDATE=0` turns that off.

Source, docs and issues: https://github.com/amusleh-spotware-com/wpf-agent-inspector
