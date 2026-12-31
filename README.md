<h1 align="center">WpfAgentInspector</h1>

<p align="center">
  <b>Live eyes and hands inside a running WPF app - 38 tools over MCP.</b><br/>
  Your coding agent sees what the user sees, from the objects WPF renders, not from pixels.
</p>

<p align="center">
  <a href="https://www.nuget.org/packages/WpfAgentInspector"><img src="https://img.shields.io/nuget/v/WpfAgentInspector.svg?logo=nuget&label=NuGet" alt="NuGet"/></a>
  <a href="https://www.nuget.org/packages/WpfAgentInspector"><img src="https://img.shields.io/nuget/dt/WpfAgentInspector.svg?logo=nuget&label=downloads" alt="Downloads"/></a>
  <a href="https://github.com/amusleh-spotware-com/wpf-agent-inspector/actions/workflows/ci.yml"><img src="https://github.com/amusleh-spotware-com/wpf-agent-inspector/actions/workflows/ci.yml/badge.svg" alt="CI"/></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-yellow.svg" alt="MIT"/></a>
  <img src="https://img.shields.io/badge/.NET-11-512BD4.svg?logo=dotnet&logoColor=white" alt=".NET 11"/>
  <img src="https://img.shields.io/badge/tools-38-26C281.svg" alt="38 tools"/>
  <img src="https://img.shields.io/badge/WPF-.NET_Framework_4.6.2%2B_%7C_.NET_8%2B-0078D4.svg" alt="WPF on .NET Framework 4.6.2+ and .NET 8+"/>
</p>

<p align="center">
  <a href="#-see-what-the-user-sees">See</a> ·
  <a href="#-drive-it">Drive</a> ·
  <a href="#-any-wpf-app-no-code-changes">Any app</a> ·
  <a href="#%EF%B8%8F-stays-on-the-rails">Rails</a> ·
  <a href="#-install">Install</a> ·
  <a href="#-all-38-tools">All tools</a>
</p>

---

## What it is

Coding agents build WPF UIs blind. They change XAML, run the build, and then either guess or take a
screenshot and squint at it. A binding that failed silently, a style that lost to a local value, a
control that is collapsed or clipped - none of it shows up in a green build, and most of it does not
show up reliably in a screenshot either.

WpfAgentInspector puts an agent **inside** the running app. It attaches to any WPF process, reads the live
visual, logical and automation trees, every property with the reason it has its value, and operates
the UI the way assistive technology does. The answer is a fact from the object graph WPF renders.

> **Without it:** build → launch → screenshot the desktop → guess why the label is empty.
> **With it:** `launch` → `binding_errors` → *`TextBlock #Greeting .Text  +Binding(CustomerNme PathError)`* - one call, the cause named.

| | | |
|:---:|:---:|:---:|
| 🔎 **See** | 🕹️ **Drive** | 🧩 **Any app** |
| trees, values, value sources, bindings, styles, triggers, resources, layout, events | click, toggle, select, type, press keys, call view-model methods - no focus stealing | .NET Framework 4.6.2+ and .NET 8+, attached without changing the app |

---

## 🔎 See what the user sees

| You ask | The guessing way | WpfAgentInspector |
|---|---|---|
| What is on screen? | a desktop screenshot, ~640 tokens for 800×600, read by eye | `get_tree` - every element with its id, name, text, size and state, ~300 tokens for the sample window |
| Why is this label empty? | read the XAML, read the view model, guess | `binding_errors` names the broken binding and path; `get_property explain=true` walks the path and marks the segment that is null or missing |
| Why is it red? | search the styles | `get_styles` lists the style, every setter, and each trigger marked **ACTIVE** or inactive |
| Why is it cut off? | crop a screenshot | `get_layout` - sizes, margins, alignment, layout slot, "clipped" |
| Is it done? | eyeball a screenshot | `audit_ui` - clipped text, elements past the window, colours in no theme dictionary, buttons with no accessible name, controls another element covers, text below the WCAG contrast ratio |
| Did my change move anything else? | compare two screenshots by eye | `screenshot compare=before.png` - changed %, each changed area and the element in it |
| What does the view model say? | read the code, guess the state | `get_datacontext` - the view model's type, every property's live value, each command's CanExecute |
| What does it look like? | capture the desktop, overlapping windows included | `screenshot element=#Card` - exactly that element, rendered by WPF, even behind other windows |

**Every value carries its source.** `get_properties` answers `Background = #FF0078D4  Style` or
`Text = "Alice"  Local +Expression +Binding(CustomerName Active)` - whether a value came from a local
set, a style, a trigger, a template, inheritance or the default, and whether a binding is live.

<details>
<summary>A real answer</summary>

```
26 nodes
e1 MainWindow #Root "WpfAgentInspector Sample (.NET 11.0.0)" 820x640 thread=2
  e2 Grid #LayoutRoot 781x579
    e3 StackPanel #NameRow 781x18
      e4 TextBlock "Name:" 34x16
      e5 TextBox #NameBox @NameInput "Alice" 200x18
    e8 TextBlock #Greeting "Hello, Alice" 781x16
    e9 StackPanel #ButtonRow 781x26
      e10 Button #SaveButton "Save" 51x26
      e12 Button #DisabledButton "Disabled" 50x26 disabled
```

Every `eN` is an id the next call takes: `get_styles element=e10`. `find_elements` ends a row with its parent, `< eN Type #Name`,
and with `< eN` alone once the answer has named that parent.
</details>

---

## 🕹️ Drive it

- **`interact`** clicks, toggles, selects, expands, scrolls and sets values through UI Automation - no
  mouse, no focus stealing, works while the app is behind your editor - closes, maximizes and restores windows, and brings
  any element into view. It answers the new state.
- **`send_input`** types text, presses keys (`Ctrl+S` runs the key binding), right-clicks, double-clicks, hovers, turns the
  wheel and drags inside the app without touching your mouse, or sends real Windows input with `mode=os`.
- **`invoke_method`** calls a view-model method or executes a command; **`set_property`** tries a fix
  live before you change the XAML, and **`set_resource`** swaps a theme brush or colour so every
  DynamicResource user repaints at once.
- **`force_state`** holds a control in hover, pressed, focused, disabled or any VisualState without the mouse, so its trigger
  styles can be checked; `clear=true` puts it back.
- **What the action did** - `interact` and `send_input` name opened and closed windows and popups, changed texts and a
  count; `diff=true` lists every element. `covered by` names the element in front of the target's
  centre, so a user's click there does not reach it; popups and other windows above are not checked.
- **`emulate`** shows the running app at another size, scale, culture or theme, or with longer texts; `reset=true` puts it back, and names any window whose UI thread hangs instead of stopping there.
- **`record`** turns what the agent did into steps it can replay, or into an xUnit + FlaUI test for your suite. The text of
  password boxes is left out of the recording; `action=replay texts=["3=..."]` gives step 3 its text back.
- **`wait_for`** waits for a state instead of sleeping; **`trace_events`** shows which routed events
  fired and who handled them.
- **`assert`** answers PASS or FAIL with the expected and actual value, and a screenshot of the element on
  FAIL; **`snapshot`** remembers a tree, and `action=diff` lists what changed across several actions and which windows opened.
- **`dialogs`** lists and answers a MessageBox or file dialog - which blocks the app's UI thread, so every
  other tool would wait - and `interact` says at once when a click opened one.
- **`set_property revert=true`** undoes a live edit exactly, binding or resource reference included, and
  **`get_xaml`** names the element's XAML file, line and column (apps started with `launch`), so the fix
  goes into the right line.

---

## 🧩 Any WPF app, no code changes

- **Attach to a running app.** WpfAgentInspector injects a small agent - a NativeAOT bootstrap written in C#, no
  C++ - that joins the app's own runtime: CoreCLR through `hostfxr`, the .NET Framework CLR through
  `ICLRRuntimeHost`. x64, x86 and arm64.
- **Or launch it.** `launch path=<exe>` starts a .NET 8+ app with the agent loaded by
  `DOTNET_STARTUP_HOOKS` before `Main`, so startup binding errors are captured too. `env=` sets variables and
  `waitFor=` waits past a splash window; `detach folder=<bin> kill=true` frees a build folder afterwards.
- **Many agents, many apps.** Each app serves a named pipe; several agents can attach to one app and
  one agent can attach to several apps at once.
- **Every window and UI thread.** Popups, context menus and windows on secondary UI threads are
  inspected through their own dispatcher.

---

## 🛡️ Stays on the rails

- **The guard.** `wpf-agent-inspector install --guard` adds Claude Code hooks that remind and deny nothing. `--guard-strict`
  also denies shell commands that capture the screen or drive a UI by script in a WPF workspace; tools of other MCP
  servers are never denied.
- **The nudge.** On the first build after a XAML edit (`dotnet build`/`run`, MSBuild or an MCP `build` tool), at most every
  10 minutes, the agent is told which view changed, the `launch path=` to check it with, and to finish with `audit_ui`
  and `assert`. The first command of a session that captures the screen or scripts a UI, here or handed to a VM runner,
  gets the tools that replace it and the VM server to use. `doctor` says whether one is registered.
- **The skill.** `wpf-agent-inspector install --skill` teaches the agent which tool answers which question.
- **Updates.** WpfAgentInspector checks for a new release at most once a day and says so in a tool answer;
  `WPF_AGENT_INSPECTOR_UPDATE=0` turns that off.

---

## 🚀 Install

```bash
dotnet tool install -g WpfAgentInspector
wpf-agent-inspector install --skill --guard
```

Restart your agent, build your WPF app and ask it to check the UI. It works with Claude Code, Cursor,
VS Code, Windsurf and any MCP client over stdio. The tool runs on the .NET 11 runtime, on Windows.
`wpf-agent-inspector doctor` checks the setup. `install` registers Claude Code through its own `claude mcp add` when
`claude` is on PATH, reads the entry back, and exits 1 if a running session removed it again.

<details>
<summary>Manual MCP setup, building from source</summary>

```json
{ "mcpServers": { "wpf-agent-inspector": { "type": "stdio", "command": "wpf-agent-inspector", "args": ["serve"] } } }
```

Build from source with `dotnet pack src/WpfAgentInspector.Server -c Release -o artifacts/nupkg` (it NativeAOT-publishes
the bootstrap, so the C++ build tools of Visual Studio must be installed), then
`dotnet tool install -g WpfAgentInspector --add-source artifacts/nupkg --prerelease`.
</details>

---

## 🖥️ Drive an app in a VM from your machine

Let the agent drive the app inside a Hyper-V (or any) VM while you keep working: WpfAgentInspector runs in the
VM's **console session** and serves MCP over HTTP; your agent on the host reaches it as a second server next to
the local one. Injection, windows and screenshots all happen inside the VM, so nothing takes your mouse.

```bash
# once, on your machine: the tool with its own .NET runtime - the VM needs nothing installed
wpf-agent-inspector bundle --out C:\wai-bundle
# copy C:\wai-bundle into the VM, then inside the VM (it prints the host command, token included)
C:\wai-bundle\guest.cmd
# once, on your machine
wpf-agent-inspector install --remote http://<vm>.mshome.net:5590/mcp --token <token> --name wpf-agent-inspector-vm
wpf-agent-inspector doctor --remote http://<vm>.mshome.net:5590/mcp --token <token>
```

If the VM already has the tool installed, `wpf-agent-inspector guest` there does the same as `guest.cmd`.

`guest` registers a logon task that starts `serve --http` in the console session (interactive, started again within a
minute if it stops, run level `highest` so apps started elevated are reachable too), opens the firewall port and creates a bearer token; every request
without it gets `401`. The firewall rule accepts the local subnet only (the host on a Hyper-V Default Switch); the
traffic is plain HTTP, so do not run `guest` on a VM bridged to a network you do not trust. `install --token-file
<file>` keeps the token out of your shell history. Paths you pass (`launch path=`) are paths **in the VM**; `screenshot` returns the PNG to
you, and `call --url ... --save shot.png` writes it on your machine. Both servers work side by side: the local
`wpf-agent-inspector` drives apps on your desktop, `wpf-agent-inspector-vm` the ones in the VM.

## 🧰 All 38 tools


| Group | Tools |
|---|---|
| **Apps** | `list_apps` · `attach` · `launch` · `detach` · `app_info` |
| **Trees** - replaces screenshots | `get_tree` · `find_elements` · `element_at` · `get_focus` |
| **Properties & bindings** | `get_properties` · `get_property` · `set_property` · `binding_errors` |
| **Styles & resources** | `get_styles` · `get_resources` · `force_state` |
| **Code** | `list_methods` · `invoke_method` |
| **Visuals** | `screenshot` · `highlight` · `get_layout` · `get_xaml` · `audit_ui` |
| **View model and theme** | `get_datacontext` · `set_resource` · `emulate` |
| **Input** - replaces UI-automation scripts | `interact` · `send_input` · `set_focus` · `wait_for` |
| **Checks** - prove a change | `assert` · `snapshot` · `record` |
| **Dialogs** - MessageBox, file dialogs | `dialogs` |
| **Diagnostics** | `watch_property` (in a burst over 250 changes a second most methods are not read, and it says so) · `ui_health` · `trace_events` · `trace_log` (`source=http` lists the app's HttpClient requests, never headers, bodies or query values; `since=N` also lists a running request again once it ends) |

Each tool's parameters are in its own description, and the shipped agent skill teaches when to use which. An
argument a tool does not take is refused with the list it does take, or bound when only one can be meant, and the answer
says so - never silently ignored.

---

## ❓ FAQ

<details>
<summary>Does it change my app?</summary>

No code or project change. The agent lives in the process only while it runs; it changes the UI only
when your agent calls `set_property`, `interact`, `send_input` or `invoke_method`. `detach stopAgent=true`
stops it listening.
</details>

<details>
<summary>Which apps can it attach to?</summary>

WPF on .NET Framework 4.6.2 or later, and on .NET 8 or later, x64 or x86, running as the same user.
An elevated app needs an elevated agent. A self-contained single-file app cannot be injected into; start
it with `launch` instead.
</details>

<details>
<summary>Is it safe to leave installed?</summary>

The agent's pipe accepts connections from the current user only. Nothing listens until an agent
attaches, and the guard only acts in workspaces that contain a WPF project.
</details>

---

## 🤝 Contributing

Two rules: **a tool without an E2E test is not done**, and **a tool that does not beat the screenshot it
replaces does not ship**. See [CONTRIBUTING.md](CONTRIBUTING.md).

The easiest way to help is to run `/mine-sessions` in Claude Code. It measures where the tools cost you
calls, minutes or tokens, and adds the findings to [IMPROVEMENTS.md](IMPROVEMENTS.md) (closed ones live in
[IMPROVEMENTS-ARCHIVE.md](IMPROVEMENTS-ARCHIVE.md)). Open a PR with that file.

[CHANGELOG.md](CHANGELOG.md) · [RELEASING.md](RELEASING.md) · [SECURITY.md](SECURITY.md) · MIT licensed, see [LICENSE](LICENSE).

<p align="center">
  <sub>Built on WPF, <a href="https://learn.microsoft.com/dotnet/core/deploying/native-aot/">NativeAOT</a> and the
  <a href="https://github.com/modelcontextprotocol/csharp-sdk">MCP C# SDK</a>.</sub>
</p>
