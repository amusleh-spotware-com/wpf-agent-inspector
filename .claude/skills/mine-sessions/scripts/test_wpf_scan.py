"""Runs wpf_scan.py over a synthetic corpus whose answers are known. Prints `0 failed` or the failures."""
import datetime
import json
import os
import subprocess
import sys
import tempfile

from wpf_scan import places

HERE = os.path.dirname(os.path.abspath(__file__))


def use(use_id, name, **arguments):
    return {'type': 'assistant', 'message': {'content': [{'type': 'tool_use', 'id': use_id, 'name': name, 'input': arguments}]}}


def result(use_id, text, error=False):
    return {'type': 'user', 'message': {'content': [{'type': 'tool_result', 'tool_use_id': use_id, 'is_error': error, 'content': text}]}}


def prompt(text):
    return {'type': 'user', 'message': {'content': text}}


RECORDS = [
    prompt('Base directory for this skill: the UI layout skill'),
    prompt('I see you used a yellow colour that is not in our theme, and the text is clipped'),
    use('a', 'PowerShell', command="Add-Type -AssemblyName System.Drawing; $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen(0,0,0,0,$s)"),
    use('b', 'Bash', command='taskkill /F /IM MyApp.exe'),
    use('c', 'PowerShell', command="$p = Start-Process 'C:\\app\\bin\\MyApp.exe' -PassThru; while ($p.MainWindowHandle -eq 0) { Start-Sleep 1 }"),
    use('d', 'mcp__cua-driver__get_window_state', pid=1),
    result('d', 'No window with window_id 54725470 exists.', error=True),
    use('e', 'mcp__wpf-agent-inspector__get_tree', app='MyApp'),
    result('e', '3 nodes'),
    use('f', 'mcp__terse-sharp__read_text', path='a.cs'),
    use('g', 'Bash', command="git commit -F - <<'EOF'\nUse FlaUI and SendKeys and taskkill in the docs\nEOF"),
    use('h', 'mcp__cua-driver__run_steps', pid=1),
    result('h', '{"executed":1,"failed_step":null,"ok":true}'),
]

EXPECTED = (
    'screen capture: 1 calls, 1 sessions -> screenshot',
    'app kill: 1 calls, 1 sessions -> detach kill=true  host=1 guest=0',
    'app launch: 1 calls, 1 sessions -> launch',
    'window polling: 1 calls, 1 sessions -> launch / wait_for',
    'mcp__cua-driver__get_window_state: 1 calls, 1 errors',
    'mcp__wpf-agent-inspector__get_tree: 1 calls, 0 errors',
    'User interventions about the UI: 1 prompts, 0 pasted images',
    'mcp__cua-driver__run_steps: 1 calls, 0 errors',
    'UI automation script: 0 calls',
    'D. SUMMARY hand-rolled=4 wpf-agent-inspector=1 other-ui-tools=2 interventions=1 host=4 guest=0',
    'outside window=0 calls in 0 records',
)
ABSENT = ('read_text', 'the UI layout skill')

REMIND = 'PostToolUse:mcp__terse-sharp__build'
KILL = "Invoke-Command -VMName box -ScriptBlock { Stop-Process -Name MyApp }"
VIEW = [{'path': 'Views/Login.xaml', 'oldText': 'a', 'newText': 'b'}]


def aged(days, records):
    when = datetime.datetime.now(datetime.timezone.utc) - datetime.timedelta(days=days)
    return [{**record, 'timestamp': when.isoformat().replace('+00:00', 'Z')} for record in records]


def reminder(text='WPF UI changed. Check it in the running app.'):
    return {'type': 'attachment', 'attachment': {'type': 'hook_additional_context', 'hookName': REMIND, 'content': [text]}}


# One transcript that began before the window: a kill, a prompt and a view edit are older than it, and so is the call whose
# failure arrives inside it. Its reminder follows that edit, and an inspector call follows the reminder.
LONG = aged(9, [use('l1', 'Bash', command='taskkill /F /IM MyApp.exe'), prompt('the layout is clipped'), reminder(),
                use('l2', 'mcp__terse-sharp__edit_text', edits=VIEW), use('l3', 'mcp__cua-driver__click', pid=1)])
LONG += [result('l2', 'Login.xaml changedLines=1')]
LONG += aged(1, [result('l3', 'No window with window_id 1 exists.', error=True), use('l4', 'PowerShell', command=KILL),
                 reminder(), use('l5', 'mcp__wpf-agent-inspector__get_tree', app='MyApp')])
# A build of a console project: no view edited, one view edit refused, one replayed as a dry run, nobody looks. The last
# attachment is another hook's text and the prompt only quotes the reminder.
SHORT = aged(1, [use('s1', 'Bash', command='dotnet build'), reminder(),
                 use('s2', 'Edit', file_path='Views/Login.xaml', old_string='a', new_string='b'),
                 result('s2', 'String to replace not found', error=True),
                 use('s3', 'mcp__terse-sharp__edit_text', path='Views/Login.xaml', dryRun=True), result('s3', 'ok'), reminder(),
                 *[use(f's{n}', 'Read', file_path='a.cs') for n in range(4, 29)],
                 use('s29', 'mcp__wpf-agent-inspector__get_tree', app='MyApp'),
                 reminder('Call this instead: changed_files'), prompt('what does WPF UI changed mean?')])
OLD = aged(9, [use('o1', 'Bash', command='taskkill /F /IM MyApp.exe')])
WINDOWED = (
    'WPF LENS over 2 transcripts',
    'outside window=4 calls in 7 records older than the window: not counted',
    'app kill: 1 calls, 1 sessions -> detach kill=true  host=0 guest=1',
    'mcp__wpf-agent-inspector__get_tree: 2 calls, 0 errors',
    'User interventions about the UI: 0 prompts',
    'interventions=0 host=0 guest=1',
    'reminders sent=3 with no UI edit seen before=2 followed by an inspector call within 25 calls=1 ',
)

# (what it is, the shell tool, the command, the families it belongs to; `guest` marks one that only runs in a guest)
COMMANDS = (
    ('a path of a diff', 'Bash', 'git diff main -- **/PhysicalScreenCapture.cs', ()),
    ('a script that edits test code', 'Bash',
     "python - <<'EOF'\nimport io\ntext = io.open('a.cs').read()\ntext = text.replace('using X;', 'using FlaUI.Core.AutomationElements;')\n"
     "io.open('a.cs', 'w').write(text)\nEOF", ()),
    ('a script that prints a pattern', 'Bash', 'python -c "import re; print(re.compile(\'SendKeys|CopyFromScreen\'))"', ()),
    ('a json payload', 'Bash', 'terse call search_symbols --json \'{"query":"PhysicalScreenCapture"}\'', ()),
    ('a json payload of any program', 'Bash', '"$EXE" call find --json \'{"query":"PrintWindow"}\'', ()),
    ('a note', 'Bash', "cat > notes.md <<'NOTE'\nUse FlaUI, never taskkill\nNOTE", ()),
    ('a commit message', 'Bash', 'git commit -m "$(cat <<\'EOF\'\nIt doesn\'t use FlaUI (or SendKeys)\nEOF\n)"', ()),
    ('an echoed note', 'Bash', 'echo "FlaUI is not used" >> notes.txt && echo done with PrintWindow', ()),
    ('a comment', 'Bash', '# no taskkill here\nls', ()),
    ('a searched stack frame', 'PowerShell', "Get-Content log.txt | Select-String '^\\s+at (UITests|FlaUI)'", ()),
    ('a compared text', 'PowerShell', "$lines | Where-Object { $_ -match 'MainWindowTitle' -or $_ -like '*FlaUI*' }", ()),
    ('a replaced text', 'PowerShell', "(Get-Content $f) -replace 'SendInput','PrintWindow' | Set-Content $f", ()),
    ('a file written from a here-string', 'PowerShell', "@'\nusing FlaUI.Core;\n'@ | Set-Content tests\\A.cs", ()),
    ('a browser', 'PowerShell', "Start-Process 'C:\\Program Files\\Edge\\msedge.exe' -ArgumentList '--headless'", ()),
    ('a dotnet server', 'PowerShell', "Start-Process -FilePath dotnet -ArgumentList 'bin\\Server.dll','--exe','a.exe'", ()),
    ('a capture', 'Bash', 'powershell -NoProfile -Command "Add-Type -AssemblyName System.Drawing; \\$g.CopyFromScreen(0,0,0,0,\\$s)"',
     ('screen capture',)),
    ('an app start with arguments', 'PowerShell', "Start-Process -FilePath 'C:\\app\\MyApp.exe' -ArgumentList 'dotnet'", ('app launch',)),
    ('a kill', 'PowerShell', 'Get-Process MyApp | Stop-Process -Force', ('app kill',)),
    ('a polling loop', 'PowerShell', "while (-not (Get-Process MyApp).MainWindowTitle) { Write-Host 'waiting' }", ('window polling',)),
    ('a printed title', 'PowerShell', 'Write-Host "title: $($p.MainWindowTitle)"', ('window polling',)),
    ('an automation assembly', 'PowerShell', 'Add-Type -AssemblyName UIAutomationClient', ('UI automation script',)),
    ('a quoted automation assembly', 'PowerShell', "Add-Type -AssemblyName 'UIAutomationClient'", ('UI automation script',)),
    ('compiled native calls', 'PowerShell', "$code = @'\n[DllImport] SetCursorPos(int x, int y);\n'@\nAdd-Type -TypeDefinition $code", ('synthetic input',)),
    ('a script run by python', 'Bash', "python - <<'EOF'\nfrom pywinauto import Desktop\nEOF", ('UI automation script',)),
    ('a script that starts a shell', 'Bash', "python - <<'EOF'\nimport subprocess\nsubprocess.run(['taskkill', '/IM', 'a.exe'])\nEOF", ('app kill',)),
    ('a script written, then run', 'Bash', "cat > /tmp/a.ps1 <<'EOF'\n$g.CopyFromScreen(0,0,0,0,$s)\nEOF\npowershell -NoProfile -File /tmp/a.ps1", ('screen capture',)),
    ('a stored script a guest tool runs', 'PowerShell', "$job = @'\n$g.CopyFromScreen(0,0,0,0,$s)\n'@; .\\tools\\guest.ps1 vm -Job $job 2>&1 | Select-Object -Last 3",
     ('guest screen capture',)),
    ('a stored message', 'PowerShell', "$note = @'\nuses FlaUI\n'@; .\\tools\\post.ps1 -Message $note", ()),
    ('a stored script, then run', 'PowerShell', "$run = @'\nStop-Process -Name a\n'@\n& $guest exec -Command $run", ('guest app kill',)),
    ('a block sent to a virtual machine', 'PowerShell', KILL, ('guest app kill',)),
    ('a block sent before its machine is named', 'PowerShell', 'Invoke-Command -ScriptBlock { Stop-Process -Name a } -VMName box', ('guest app kill',)),
    ('a command over ssh', 'Bash', 'ssh box "taskkill /F /IM a.exe"', ('guest app kill',)),
    ('a runner named by its quoted path', 'Bash', 'powershell -File "C:/tools/vm-lab/run.ps1" -Command "Stop-Process -Name a"', ('guest app kill',)),
    ('a kill on both sides', 'PowerShell', KILL + '\nStop-Process -Name b', ('app kill',)),
    ('a kill on the host after a guest call', 'PowerShell', '.\\tools\\guest.ps1 vm -Job $job; Stop-Process -Name a', ('app kill',)),
    ('a local script that takes a command', 'PowerShell', '.\\tools\\retry.ps1 -Command "Stop-Process -Name a"', ('app kill',)),
)


def misjudged():
    """Every command whose families differ from the ones it is known to run."""
    return [f'{what}: counted {found}, expected {list(expected)}' for what, shell, command, expected in COMMANDS
            if (found := [family if place == 'host' else f'guest {family}' for family, place in places(command, shell)]) != list(expected)]


def lens(root, weeks):
    return subprocess.run([sys.executable, '-B', os.path.join(HERE, 'wpf_scan.py'), weeks, '--root', root, '--project', 'myapp'],
                          capture_output=True, text=True, encoding='utf-8', check=False).stdout


def main():
    with tempfile.TemporaryDirectory() as root:
        os.makedirs(os.path.join(root, 'C--Projects-MyApp'))
        with open(os.path.join(root, 'C--Projects-MyApp', 'session1.jsonl'), 'w', encoding='utf-8') as handle:
            handle.writelines(json.dumps(record) + '\n' for record in RECORDS)
        output = lens(root, '0')
        weekly = os.path.join(root, 'weekly')
        os.makedirs(os.path.join(weekly, 'C--Projects-MyApp'))
        for name, records in (('long', LONG), ('short', SHORT), ('old', OLD)):
            with open(os.path.join(weekly, 'C--Projects-MyApp', f'{name}.jsonl'), 'w', encoding='utf-8') as handle:
                handle.writelines(json.dumps(record) + '\n' for record in records)
        windowed = lens(weekly, '1')
    failures = [f'missing: {line}' for line in EXPECTED if line not in output]
    failures += [f'missing in the weekly run: {line}' for line in WINDOWED if line not in windowed]
    failures += [f'present: {text}' for text in ABSENT if text in output]
    wrong = misjudged()
    print(f'{len(failures) + len(wrong)} failed')
    for line in wrong:
        print('  ' + line)
    for failure in failures:
        print('  ' + failure)
    if failures:
        print(output + windowed)
    return 1 if failures or wrong else 0


if __name__ == '__main__':
    sys.exit(main())
