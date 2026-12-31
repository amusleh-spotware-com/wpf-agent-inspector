---
name: wpf-agent-inspector
description: Use whenever you build, change, debug or verify a WPF app (XAML, view models, styles, bindings, layout) and need to know what the running app really shows - instead of screenshots, screen captures or UI-automation scripts. Teaches the WpfAgentInspector MCP tools that read and drive the live visual tree.
---

# WpfAgentInspector

WpfAgentInspector puts an agent inside the running WPF app. It answers from the live object graph - the same
objects WPF renders - so an answer is a fact, not a guess from pixels.

## 🚫 HARD GATE - check WPF UI work with WpfAgentInspector, before pixels

Before saying a WPF change works, look at it in the running app with these tools. A build that
succeeds says nothing about what the user sees: a binding can fail silently, a style can lose to a
local value, a control can be collapsed, clipped or behind another one.

Prefer these tools to screen captures and UI-automation scripts for a WPF app: they answer the same questions
exactly and faster. Before calling UI work done, run `audit_ui` and one `assert` per criterion a user can see. The
guard hooks only remind, on the first build after a XAML edit: make the `launch path=` call the reminder names.
`install --guard-strict` also denies shell commands that capture the screen.

## Start

| Situation | Call |
|---|---|
| you just built the app | `launch path=<bin/.../App.exe>` - the agent is inside before `Main` runs (.NET 8+), or injected at the first window (.NET Framework) |
| the app needs environment variables, or shows a splash or login first | `launch path= env=["NAME=value"] waitFor=#MainElement` - answers only when that element is on screen; `NAME=` removes a variable |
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
| what is on screen | `get_tree` (visual; `tree=logical`, `tree=automation`, `parts=true` for template and text-editor internals) |
| where is X | `find_elements query=<word, phrase or selector>` first (`#Name`, `@AutomationId`, `Type#Name`, `Type[n]`, `"exact text"`; `*` after `#` and `@`), then `type= name= automationId= text= property= value=`; no match lists what was searched and the closest elements. A row ends with `< parent`; a parent the answer already named is only `< eN` |
| what is at this point | `element_at x= y=` or `mouse=true` |
| what has focus | `get_focus` |
| app summary, windows, UI threads | `app_info` |
| every value and where it comes from | `get_properties` (`all=true`, `filter=`) |
| one value in depth, its binding, delve into the view model | `get_property name=DataContext.Customer.Name` |
| why is the binding empty | `binding_errors` (alike traces fold to one `xN`; `max=`, `verbose=true` for all), then `get_property name=Text explain=true`: which path segment is null, missing or throws |
| change a value live to try a fix | `set_property name= value=` (`clear=true` restores styles) |
| which style, setter or trigger won | `get_styles` (triggers marked ACTIVE) |
| how does it look hovered, pressed, focused or disabled | `force_state element= state=hover` (or a VisualState name; no `state=` lists them), then `screenshot` / `audit_ui`, then `clear=true` |
| which resource and where it is defined | `get_resources key=` |
| why is it cut off / misplaced / invisible | `get_layout` |
| is the UI done - clipped text, elements past the window, invented colours, unnamed buttons, covered controls, low text contrast | `audit_ui` (every visible window, or `element=`) - run it before saying UI work is finished |
| the view model behind an element, its values and each command's CanExecute | `get_datacontext element=` |
| try a theme or resource change live (brush, colour, size, style) | `set_resource key= value=` - DynamicResource users repaint at once; a XAML `value` is parsed inside the app and can create any type, so pass only markup you wrote |
| does it hold at another size, scale, language, theme or with longer texts | `emulate width= height= scale= culture= theme= replace= text=`, then `audit_ui`, then `emulate reset=true` (`not restored:` names a window whose UI thread hangs; the rest is back, so free it and reset again) - scale is a layout scale, not a DPI change; text already read from resx keeps its language until its view is created again |
| the runtime markup | `get_xaml` (`template=true` for the control template) |
| what it looks like | `screenshot element=` (or `path=` to save the PNG for a ticket or a PR instead of returning it) |
| what changed since an earlier picture | `screenshot element= path=before.png`, change the UI, then `screenshot element= compare=before.png` - `same`, or the changed %, each area with its element, and the picture outlined |
| point it out to a human | `highlight element=` |
| click, toggle, select, expand, set a value | `interact element= action=` - UI Automation, no mouse, no focus stealing |
| type text, press keys, Ctrl+S | `send_input text= keys=` (`mode=os` for real Windows input) |
| right-click, double-click, hover, wheel, drag a splitter | `send_input element= click=right`, `wheel=-3`, `dragTo=<element>` or `dragTo=40,0` - the user's mouse stays put; `mode=os` for drag-and-drop |
| close, maximize, minimize or restore a window; bring any element into view | `interact element=<window> action=close`, `action=scroll-into-view` |
| focus an element | `set_focus element=` |
| wait for the UI to change | `wait_for element= property= equals=` or `gone=true` - never sleep |
| which routed events fired and who handled them | `trace_events action=start`, act, `trace_events action=read` |
| binding/resource warnings, Trace output and exceptions | `trace_log` (`unique=true`; `filter=Exception` for unhandled and dispatcher exceptions, with their first frame) |
| a state that comes and goes between two calls (spinner, error flash), and which code set it | `watch_property action=start element= name=`, act, `watch_property` - `caller=skipped` marks changes in a burst whose method was not read; `action=stop` a watch whose start answer says it may not end |
| is the app slow, janky or frozen | `ui_health` (`seconds=1..10`) while another call drives it; the last line is the verdict |
| a list is empty: was it the HTTP call? | `trace_log source=http` (HttpClient requests: method, address without query values, status, time or the failure; .NET 8+). Read on with `since=` the highest `#` you have: a request that was still running comes back once it ends, marked `(started as #N)` |
| close the app before rebuilding it | `detach close=true` (graceful), `kill=true` (forced) - a running app locks its exe |
| free a build folder that several processes lock | `detach folder=<bin folder> kill=true` - ends every process whose exe is under it, helpers included |
| call a view-model method or command | `list_methods path=DataContext`, `invoke_method path=DataContext method=Save` |
| prove a value, with evidence | `assert element= property= equals=` - PASS or FAIL with expected, actual and a screenshot on FAIL |
| what changed across several actions | `snapshot action=take`, act, `snapshot action=diff` |
| turn what you just did into a repeatable test | `record action=start`, operate and assert, `record action=stop`, then `action=replay` (PASS n steps, or FAIL at the first failing one) or `action=export path= format=json` / `xunit`; the text of password boxes and of calls that name a password, secret or token is left out - still read an export before you commit it. `replay` needs those texts as `texts=["3=..."]` (step number = text); press chords and letters with `mode=os` if the xunit export must contain them |
| a MessageBox or file dialog is open (`interact` says so) | `dialogs`, then `dialogs action=click button=No` (`input=` types a file name first) |
| undo a live edit | `set_property name= revert=true` - restores the exact original, binding included |
| which XAML line made this element | `get_xaml element=` - its `source:` line names file, line and column when the app was started with `launch` |

## Arguments

An argument the tool does not take answers `ERROR InvalidArgument` with the names it does take - rename it and
call again. A misnamed one with a single possible meaning is bound, and the answer ends `read root= as element=`: use
the declared name next time. Hyphens, underscores and case in `action=`, `click=` and scroll values do not matter. A number outside its range ends the answer with `timeoutMs=900000 capped at 300000`.
`wait_for` compares with `equals=`, not `value=`, and waits up to 300000 ms; `get_properties filter=Width,Margin` takes a list.

## Traps agents hit

- **`app=` is not optional for `detach close=true` / `kill=true`** when more than one app is around: it is refused,
  never guessed. Check a variable holding a pid is not empty before you call - an empty `app` means "pick one".
- **A cold first start can be slow** (a freshly built app, a VM with little memory): `launch` keeps retrying the
  handshake for `timeoutSeconds`; raise it to 240 instead of calling `launch` twice.
- **Some apps relaunch themselves** (an updater, a single-instance check): `launch` follows the new process and
  says so on its first line - use that pid, not the one you started.
- **Elevated apps** (started through an admin helper) can only be inspected by a server at the same level - in a VM
  run `guest` with the default `--run-level highest`.
- **`audit_ui` findings are leads, not verdicts**: confirm a clipped label with `screenshot` before editing XAML. A low
  contrast line is computed from the live brushes; "needs review" means a gradient, image, effect or overlap lies behind the text.

## An app in a VM

A second server, usually `wpf-agent-inspector-vm`, drives apps inside a VM (`wpf-agent-inspector bundle` on the host,
then `guest.cmd` in the VM set it up; `doctor --remote <url> --token <t>` checks it). Use it whenever the app runs in the VM - the developer keeps their own mouse and screen. Its `launch
path=` is a path inside the VM, `screenshot` returns the image to you (a `path=` would save inside the VM), and an
AppExited or AttachFailed answer describes the VM's process, not the host's. The VM server starts again within a minute
if it stops; `guest --remove` stops it for good. Say in your report which server
answered.

## Working rules

1. **Facts before pixels.** `get_tree`, `find_elements` and `get_properties` cost a fraction of a
   screenshot and cannot be misread. Use `screenshot` to judge visual design, not to read text.
2. **Act, then verify the state.** `interact` and `send_input` answer the element's new state and what changed:
   `state:` old -> new, `opened:` / `closed:` / `hidden:` / `shown:` windows and popups with their eN ids, up to three changed texts and `changed: +N -M`;
   `diff=true` lists every changed element. Follow up with `get_property` or `wait_for` only for what is not there.
   `covered by eN ...` means the action worked, but a user's click at the target's centre does not reach it: check the overlap before you report success. Popups and other windows above are not checked. A disabled button names the command that disabled it.
3. **Audit before you call it done.** `audit_ui` catches what a screenshot hides: a translated label that
   no longer fits, a colour that is in no theme dictionary, a button a screen reader cannot name.
4. **Fix the cause, then re-check live.** `set_property` proves a fix in seconds; then change the
   XAML or code, rebuild, `launch` again and confirm.
5. **Errors carry a `remedy:` line** - follow it. `ElementNotFound` lists the closest elements - use one
   of their ids or re-query with `find_elements query=`; `AppExited` carries the app's own last output; when an app you attached to has exited, the next call with its pid or name answers its exit code, how long after the attach, your last call before it and, for a launched app, its last output; `AmbiguousElement` means pick one listed id; `UiThreadBusy` means the app's UI
   thread is blocked (a modal dialog, long work).
6. A last line `UPDATE wpf-agent-inspector X -> Y is available` is for the user: tell them, do not run the update.
