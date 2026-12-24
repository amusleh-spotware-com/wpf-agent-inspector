"""Runs wpf_scan.py over a synthetic corpus whose answers are known. Prints `0 failed` or the failures."""
import json
import os
import subprocess
import sys
import tempfile

from wpf_scan import families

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
    'app kill: 1 calls, 1 sessions -> detach kill=true',
    'app launch: 1 calls, 1 sessions -> launch',
    'window polling: 1 calls, 1 sessions -> launch / wait_for',
    'mcp__cua-driver__get_window_state: 1 calls, 1 errors',
    'mcp__wpf-agent-inspector__get_tree: 1 calls, 0 errors',
    'User interventions about the UI: 1 prompts, 0 pasted images',
    'mcp__cua-driver__run_steps: 1 calls, 0 errors',
    'UI automation script: 0 calls',
    'D. SUMMARY hand-rolled=4 wpf-agent-inspector=1 other-ui-tools=2 interventions=1',
)
ABSENT = ('read_text', 'the UI layout skill')

# (what it is, the shell tool, the command, the families it belongs to)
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
     ('screen capture',)),
    ('a stored message', 'PowerShell', "$note = @'\nuses FlaUI\n'@; .\\tools\\post.ps1 -Message $note", ()),
    ('a stored script, then run', 'PowerShell', "$run = @'\nStop-Process -Name a\n'@\n& $guest exec -Command $run", ('app kill',)),
)


def misjudged():
    """Every command whose families differ from the ones it is known to run."""
    return [f'{what}: counted {found}, expected {list(expected)}' for what, shell, command, expected in COMMANDS
            if (found := families(command, shell)) != list(expected)]


def main():
    with tempfile.TemporaryDirectory() as root:
        os.makedirs(os.path.join(root, 'C--Projects-MyApp'))
        with open(os.path.join(root, 'C--Projects-MyApp', 'session1.jsonl'), 'w', encoding='utf-8') as handle:
            handle.writelines(json.dumps(record) + '\n' for record in RECORDS)
        output = subprocess.run([sys.executable, '-B', os.path.join(HERE, 'wpf_scan.py'), '0', '--root', root, '--project', 'myapp'],
                                capture_output=True, text=True, encoding='utf-8', check=False).stdout
    failures = [f'missing: {line}' for line in EXPECTED if line not in output]
    failures += [f'present: {text}' for text in ABSENT if text in output]
    wrong = misjudged()
    print(f'{len(failures) + len(wrong)} failed')
    for line in wrong:
        print('  ' + line)
    for failure in failures:
        print('  ' + failure)
    if failures:
        print(output)
    return 1 if failures or wrong else 0


if __name__ == '__main__':
    sys.exit(main())
