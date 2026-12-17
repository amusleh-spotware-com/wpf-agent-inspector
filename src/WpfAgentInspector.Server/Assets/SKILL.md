---
name: wpf-agent-inspector
description: Use whenever you build, change, debug or verify a WPF app (XAML, view models, styles, bindings, layout) and need to know what the running app really shows - instead of screenshots, screen captures or UI-automation scripts. Teaches the WpfAgentInspector MCP tools that read and drive the live visual tree.
---

# WpfAgentInspector

WpfAgentInspector puts an agent inside the running WPF app. It answers from the live object graph - the same
objects WPF renders - so an answer is a fact, not a guess from pixels.

## 🚫 HARD GATE - check WPF UI work with WpfAgentInspector, never with pixels

Before saying a WPF change works, look at it in the running app with these tools. A build that
succeeds says nothing about what the user sees: a binding can fail silently, a style can lose to a
local value, a control can be collapsed, clipped or behind another one.

Forbidden for a WPF app, and denied by the WpfAgentInspector guard when it is installed: screen captures
(`CopyFromScreen`, `PrintWindow`, snipping tools, `pyautogui`, computer-use screenshot tools) and
UI-automation scripts (`System.Windows.Automation`, `UIAutomationClient`, FlaUI, pywinauto,
WinAppDriver). WpfAgentInspector answers the same questions exactly and faster.

## Start

| Situation | Call |
|---|---|
| you just built the app | `launch path=<bin/.../App.exe>` - the agent is inside before `Main` runs (.NET 8+), or injected at the first window (.NET Framework) |
| the app is already running | `attach app=<pid, process name or window title>` - or just call any tool: every tool auto-attaches when one WPF app runs |
| which apps are there | `list_apps` |
| done with an app you launched | `detach kill=true` |

Several agents may attach to the same app, and one agent may attach to several apps; pass `app=`
when more than one is attached.

## Addressing elements

Every answer prints elements as `eN Type #Name @AutomationId "text" WxH flags`. Pass any of these as
`element=`:

- `e12` - the id an earlier answer printed (stable while the element lives)
- `#SaveButton` - x:Name
- `@NameInput` - AutomationProperties.AutomationId
- `Button`, `Button#SaveButton`, `TextBox[1]` (0-based index), `"Save"` (exact displayed text)
- `app` - the Application object (for its resources and methods)

An ambiguous selector is refused with the candidates listed - pick one id, never guess.

## The tool for each question

| Question | Tool |
|---|---|
| what is on screen | `get_tree` (visual; `tree=logical`, `tree=automation`, `parts=true` for template internals) |
| where is X | `find_elements type= name= automationId= text= property= value=` |
| what is at this point | `element_at x= y=` or `mouse=true` |
| what has focus | `get_focus` |
| app summary, windows, UI threads | `app_info` |
| every value and where it comes from | `get_properties` (`all=true`, `filter=`) |
| one value in depth, its binding, delve into the view model | `get_property name=DataContext.Customer.Name` |
| why is the binding empty | `binding_errors`, then `get_property` on the bound property |
| change a value live to try a fix | `set_property name= value=` (`clear=true` restores styles) |
| which style, setter or trigger won | `get_styles` (triggers marked ACTIVE) |
| which resource and where it is defined | `get_resources key=` |
| why is it cut off / misplaced / invisible | `get_layout` |
| the runtime markup | `get_xaml` (`template=true` for the control template) |
| what it looks like | `screenshot element=` (or `path=` to save the PNG instead of returning it) |
| point it out to a human | `highlight element=` |
| click, toggle, select, expand, set a value | `interact element= action=` - UI Automation, no mouse, no focus stealing |
| type text, press keys, Ctrl+S | `send_input text= keys=` (`mode=os` for real Windows input and `click=`) |
| focus an element | `set_focus element=` |
| wait for the UI to change | `wait_for element= property= equals=` or `gone=true` - never sleep |
| which routed events fired and who handled them | `trace_events action=start`, act, `trace_events action=read` |
| binding/resource warnings and Trace output | `trace_log` (`unique=true`) |
| call a view-model method or command | `list_methods path=DataContext`, `invoke_method path=DataContext method=Save` |

## Working rules

1. **Facts before pixels.** `get_tree`, `find_elements` and `get_properties` cost a fraction of a
   screenshot and cannot be misread. Use `screenshot` to judge visual design, not to read text.
2. **Act, then verify the state.** `interact` and `send_input` answer the element's new state; follow
   up with `get_property` or `wait_for` instead of assuming the click worked.
3. **Fix the cause, then re-check live.** `set_property` proves a fix in seconds; then change the
   XAML or code, rebuild, `launch` again and confirm.
4. **Errors carry a `remedy:` line** - follow it. `ElementNotFound` means re-query with
   `find_elements`; `AmbiguousElement` means pick one listed id; `UiThreadBusy` means the app's UI
   thread is blocked (a modal dialog, long work).
5. A last line `UPDATE wpf-agent-inspector X -> Y is available` is for the user: tell them, do not run the update.
