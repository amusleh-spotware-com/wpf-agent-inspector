"""Runs wpf_scan.py over a synthetic corpus whose answers are known. Prints `0 failed` or the failures."""
import json
import os
import subprocess
import sys
import tempfile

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


def main():
    with tempfile.TemporaryDirectory() as root:
        os.makedirs(os.path.join(root, 'C--Projects-MyApp'))
        with open(os.path.join(root, 'C--Projects-MyApp', 'session1.jsonl'), 'w', encoding='utf-8') as handle:
            handle.writelines(json.dumps(record) + '\n' for record in RECORDS)
        output = subprocess.run([sys.executable, '-B', os.path.join(HERE, 'wpf_scan.py'), '0', '--root', root, '--project', 'myapp'],
                                capture_output=True, text=True, encoding='utf-8', check=False).stdout
    failures = [f'missing: {line}' for line in EXPECTED if line not in output]
    failures += [f'present: {text}' for text in ABSENT if text in output]
    print(f'{len(failures)} failed')
    for failure in failures:
        print('  ' + failure)
    if failures:
        print(output)
    return 1 if failures else 0


if __name__ == '__main__':
    sys.exit(main())
