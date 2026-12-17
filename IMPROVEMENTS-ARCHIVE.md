# Improvements archive

Open rows: [IMPROVEMENTS.md](IMPROVEMENTS.md)

## Closed

| Finding | Tool | Change | Outcome |
|---|---|---|---|
| **I6** `call --json` with invalid JSON (a PowerShell-escaped object) crashed with an unhandled JsonException | `call` | parsed before the server starts; answers `ERROR InvalidArgument` with a PowerShell hint, exit code 2 | `Call_WithInvalidJson_AnswersAnInvalidArgumentErrorInsteadOfCrashing` |
| **I7** a launch whose app died answered "did not answer within 90 s" after 17 s | agent gateway | timeouts name the command and the real deadline; a timeout on a dead app answers `AgentLost` | covered by the launch E2E below |
| **I8** cTrader's own startup failure surfaced as a timeout with no reason | `launch` | `AppExited` with the exit code and the app's last 20 lines of stdout/stderr | `Launch_AnAppThatExitsDuringStartup_ReportsItsExitCodeAndLastOutput` |
| **I9** 557 app kills and 221 launches by hand in 76 cTrader sessions | `detach` | `close=true` closes the main window gracefully (kill=true still forces); skill teaches closing before a rebuild | `Detach_WithClose_ClosesTheLaunchedAppGracefully`; verified on cTrader (exit code 0) |
| **I10** "attach the screenshots to the ticket" interventions (5 prompts) | `screenshot` | already supported by `path=`; the skill now names the ticket use | no code change |
| **I11** "you used a yellow that is not in our theme", "the label is cut off" interventions | new `audit_ui` | clipped text against the layout clip, elements past the window, off-theme colours grouped by colour, unnamed buttons | integration + E2E on net11 and net462; 1409 cTrader elements audited, 2 real clipped labels found |
| **I12** the app's own exceptions were invisible unless its log window was open (ctrader-uia ReadLogs failed 3 of 7) | `trace_log` | unhandled, dispatcher (every UI thread) and unobserved-task exceptions with their first frame | `TraceLog_AfterAClickThatThrows_ShowsTheExceptionTheAppHandled` |
| **I13** an elevated target is unreachable (cua-driver UIPI error) | `attach` | already answers with the elevation remedy | no code change |
| **I14** screenshots at 150% DPI | `screenshot` | already rendered at the element's DPI | no code change |
| **I15** agents guessed view-model state from XAML | new `get_datacontext` | type, INotifyPropertyChanged, origin, every property, each command's CanExecute | integration + E2E; cTrader `AspNewMarketOrderViewModel` read live |
| **I16** "not actionable (disabled)" without a reason | `interact` | a disabled click names its command and CanExecute | `Interact_ClickOnAButtonWhoseCommandCannotExecute_SaysWhichCommandDisabledIt` |
| **I17** every action was followed by a re-read to see what changed | `interact`, `send_input` | `diff=true`: + added and - removed tree lines | integration + E2E; cTrader tab switch answered +117 -19 |
| **I18** theme checks needed a rebuild | new `set_resource` | replaces a resource in its dictionary; DynamicResource users repaint | integration + E2E |
| **I19** `call launch` killed the app it launched with the server's process tree | `call` | the server is stopped by closing stdin, never by killing its tree | `Call_Launch_LeavesTheLaunchedAppRunningAfterTheCommandExits` |
| **I20** `find_elements` refused a plain query | `find_elements` | `query=` matches name, automation id, text and type | integration + E2E |
| **I21** a cTrader sign-in tab showed no label in `get_tree` | `get_tree` | a content control whose content is an object shows the text it renders | `GetTree_AListItemWhoseContentIsAnObject_ShowsTheTextItRenders` |
| **I22** "No element with AutomationId X found" (ctrader-uia, 9 Click and 7 GetText errors) gave no lead | selectors | `ElementNotFound` lists the five closest elements by name, automation id and text | integration + E2E |
| **I23** a launched app inherited the server's and the caller's stdout, so a caller's read never ended (a 10 min test hang) | `launch` | `serve` and `call` mark their standard handles non-inheritable | the `call launch` E2E returns in about 1 s |
| **I24** `launch` with an empty path threw an unhandled exception | `launch` | `LaunchFailed: path is empty` with a remedy | `Launch_WithAnEmptyPath_IsRefusedWithARemedy` |
| **I35** cTrader: `audit_ui` and `get_resources` built every deferred resource of the app; one threw `XamlParseException` and cTrader closed 15 s later | `audit_ui`, `get_resources` | only resources WPF already created are read; the rest list as `(not created yet)` | `AuditUi_NeverRealizesADeferredResource...` observed red, then green; cTrader stayed up for the rest of the session |
| **I36** cTrader in the ui-lab VM relaunched itself; `launch` answered `IOException: Pipe is broken` | `launch` | follows a same-image process started after the launch and attaches to it | `Launch_AnAppThatRelaunchesItself_FollowsTheNewProcessAndAttachesToIt` observed red, then green |
| **I37** ui-lab's `interactive` starts apps at RunLevel Highest, which a limited guest server cannot read | `guest` | `--run-level highest` by default | cTrader 5.12 attached in the VM in 3.2 s |
| **I38** an elevated target answered `NotWpf` | `attach` | unreadable modules answer `AttachFailed` naming the integrity level and the remedy | `Refusal_OfAProcessWhoseModulesCannotBeRead_BlamesTheIntegrityLevelNotWpf` |
| **I39** agents drove the app in the developer's own desktop or through session-0 ssh bridges that see no windows | new remote mode | `serve --http` + bearer token in the VM console session, `guest` setup, `install --remote`, `call --url --save` | E2E over loopback HTTP; live: cTrader 5.12 in the ui-lab VM read, driven, audited and edited from the host |
| **I0** a background-less panel rendered as a blank white PNG | `screenshot` | the VisualBrush is drawn over the element's descendant bounds with `Stretch=None` instead of an absolute viewbox | fixed before 0.1.0; locked by `Screenshot_OfAPanelWithNoBackground_RendersItsChildren` |
