"""WPF lens over Claude Code transcripts: how agents saw, drove and restarted WPF apps, and where the user had to step in.

Usage: python -B wpf_scan.py [weeks] [--project SUBSTRING]... [--root DIR]...
weeks defaults to 1; 0 or a negative value means every transcript. Prints sections A-D; every number is a count
over the window, and every family names the WpfAgentInspector tool that replaces it.
"""
import collections
import datetime
import glob
import json
import os
import re
import sys

UI_SERVER = re.compile(r'^mcp__([^_].*?)__')
UI_SERVERS = ('wpf-agent-inspector', 'cua-driver', 'computer', 'windows', 'uia', 'flaui', 'ctrader-uia')
FAMILIES = (
    ('screen capture', re.compile(r'CopyFromScreen|PrintWindow|Graphics\]?::FromHwnd|ImageGrab|screencapture|nircmd|RenderTargetBitmap', re.I), 'screenshot'),
    ('UI automation script', re.compile(r'System\.Windows\.Automation|AutomationElement|FlaUI|pywinauto|UIAutomationClient|WinAppDriver', re.I), 'get_tree / find_elements / interact'),
    ('synthetic input', re.compile(r'SendKeys|SendInput|keybd_event|mouse_event|SetCursorPos|AppActivate', re.I), 'send_input / interact'),
    ('window polling', re.compile(r'MainWindowHandle|MainWindowTitle|FindWindow|EnumWindows|GetWindowText', re.I), 'launch / wait_for'),
    ('app launch', re.compile(r'Start-Process\b[^|;\n]{0,160}\.exe|^\s*"?[A-Za-z]:[^\s"]+\.exe"?\s*(&|$)', re.I | re.M), 'launch'),
    ('app kill', re.compile(r'Stop-Process|taskkill|\bkill\s+-9', re.I), 'detach kill=true'),
)
HARNESS = ('Base directory for this skill', 'Another Claude session', '<', '# /', 'This session is being continued',
           '[Request interrupted', 'Caveat:', 'Stop hook feedback')
UI_WORDS = re.compile(r"\b(screenshots?|the ui|on screen|layout|clipped|cut off|overlap|misaligned|not visible|"
                      r"still shows|polish(?:ed)?|ugly|spacing|padding|alignment|colou?r|theme|truncat\w*|"
                      r"doesn'?t (?:show|appear|look)|didn'?t (?:show|appear|check|verify)|verify the ui|live app|running app)\b", re.I)
ERROR_TEXT = re.compile(r'^\s*(ERROR\b|An error occurred|Timed out|No (window|element|screenshot)|Capture-bound|UIPI|Background delivery)'
                        r'|"ok":\s*false|step \d+ of \d+ failed', re.I)
PROSE = re.compile(r'\bgit\s+(add|commit)\b|<<\s*\'?EOF|^\s*[A-Z_]+=\$\(cat', re.I)
NOISE = re.compile(r'\d+|0x[0-9a-f]+|[A-Za-z]:\\[^\s\'"]+|"[^"]{24,}"')


def parse(argv):
    weeks, projects, roots = 1.0, [], []
    items = iter(argv)
    for item in items:
        if item == '--project':
            projects.append(next(items, '').lower())
        elif item == '--root':
            roots.append(next(items, ''))
        else:
            try:
                weeks = float(item)
            except ValueError:
                pass
    home = os.path.expanduser('~')
    roots = roots or [os.path.join(home, name, 'projects') for name in ('.claude', '.claude-me', '.claude-mk')]
    return weeks, projects, roots


def transcripts(weeks, projects, roots):
    cutoff = 0 if weeks <= 0 else datetime.datetime.now().timestamp() - weeks * 7 * 86400
    seen = {}
    for root in roots:
        for path in glob.glob(os.path.join(root, '*', '**', '*.jsonl'), recursive=True):
            slug = os.path.relpath(path, root).split(os.sep)[0].lower()
            if projects and not any(project in slug for project in projects):
                continue
            if os.path.getmtime(path) >= cutoff:
                seen.setdefault(os.path.relpath(path, root).lower(), path)
    return sorted(seen.values())


def texts(content):
    if isinstance(content, str):
        return [content]
    return [block.get('text', '') for block in content or [] if isinstance(block, dict) and block.get('type') == 'text']


def result_text(block):
    content = block.get('content')
    return content if isinstance(content, str) else ' '.join(texts(content))


class Tally:
    def __init__(self):
        self.calls = collections.Counter()
        self.errors = collections.Counter()
        self.error_kinds = collections.defaultdict(collections.Counter)
        self.families = collections.Counter()
        self.family_sessions = collections.defaultdict(set)
        self.samples = collections.defaultdict(list)
        self.interventions = []
        self.images = 0
        self.sessions = 0

    def tool(self, name, arguments, session):
        server = UI_SERVER.match(name)
        if server and any(key in server.group(1).lower() for key in UI_SERVERS):
            self.calls[name] += 1
        if name in ('Bash', 'PowerShell'):
            command = str((arguments or {}).get('command', ''))
            if PROSE.search(command):
                return
            for family, pattern, _ in FAMILIES:
                if pattern.search(command):
                    self.families[family] += 1
                    self.family_sessions[family].add(session)
                    if len(self.samples[family]) < 3:
                        self.samples[family].append(' '.join(command.split())[:160])

    def result(self, name, block):
        text = result_text(block)
        if block.get('is_error') or ERROR_TEXT.search(text[:300]):
            self.errors[name] += 1
            self.error_kinds[name][NOISE.sub('#', ' '.join(text.split())[:110])] += 1

    def prompt(self, content, session, is_meta):
        if isinstance(content, list) and any(isinstance(b, dict) and b.get('type') == 'image' for b in content):
            self.images += 1
        for text in texts(content):
            if is_meta or not text.strip() or text.lstrip().startswith(HARNESS):
                continue
            words = sorted({word.lower() for word in UI_WORDS.findall(text)})
            if words:
                self.interventions.append((session, words, ' '.join(text.split())[:200]))


def scan(path, tally):
    session = os.path.basename(path)[:8]
    names = {}
    with open(path, encoding='utf-8', errors='ignore') as handle:
        for line in handle:
            try:
                record = json.loads(line)
            except ValueError:
                continue
            message = record.get('message') or {}
            content = message.get('content')
            if record.get('type') == 'assistant' and isinstance(content, list):
                for block in content:
                    if isinstance(block, dict) and block.get('type') == 'tool_use':
                        names[block.get('id')] = block.get('name', '')
                        tally.tool(block.get('name', ''), block.get('input'), session)
            elif record.get('type') == 'user':
                for block in content if isinstance(content, list) else []:
                    if isinstance(block, dict) and block.get('type') == 'tool_result' and block.get('tool_use_id') in names:
                        name = names.pop(block['tool_use_id'])
                        if name in tally.calls:
                            tally.result(name, block)
                if os.sep + 'subagents' + os.sep not in path:
                    tally.prompt(content, session, record.get('isMeta'))


def report(tally, count):
    print(f'WPF LENS over {count} transcripts')
    print('\nA. UI tool calls (server tool: calls, errors)')
    for name, calls in tally.calls.most_common():
        print(f'  {name}: {calls} calls, {tally.errors[name]} errors')
        for kind, times in tally.error_kinds[name].most_common(2):
            print(f'      {times}x {kind}')
    print('\nB. Hand-rolled UI work in the shell (family: calls, sessions -> replacing tool)')
    for family, _, replacement in FAMILIES:
        print(f'  {family}: {tally.families[family]} calls, {len(tally.family_sessions[family])} sessions -> {replacement}')
        for sample in tally.samples[family]:
            print(f'      {sample}')
    print(f'\nC. User interventions about the UI: {len(tally.interventions)} prompts, {tally.images} pasted images')
    words = collections.Counter(word for _, found, _ in tally.interventions for word in found)
    print('  words: ' + ', '.join(f'{word} {times}' for word, times in words.most_common(12)))
    for session, _, text in tally.interventions[:25]:
        print(f'  {session} | {text}')
    manual = sum(tally.families.values())
    driven = sum(calls for name, calls in tally.calls.items() if 'wpf-agent-inspector' in name)
    print(f'\nD. SUMMARY hand-rolled={manual} wpf-agent-inspector={driven} other-ui-tools={sum(tally.calls.values()) - driven}'
          f' interventions={len(tally.interventions)}')


def main(argv):
    weeks, projects, roots = parse(argv)
    paths = transcripts(weeks, projects, roots)
    if not paths:
        print('no transcripts in the window')
        return 0
    tally = Tally()
    for path in paths:
        scan(path, tally)
    report(tally, len(paths))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
