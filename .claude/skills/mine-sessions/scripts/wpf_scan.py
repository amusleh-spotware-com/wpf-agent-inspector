"""WPF lens over Claude Code transcripts: how agents saw, drove and restarted WPF apps, and where the user had to step in.

Usage: python -B wpf_scan.py [weeks] [--project SUBSTRING]... [--root DIR]...
weeks defaults to 1; 0 or a negative value means every transcript. Prints sections A-D; every number is a count
over the window, and every family names the WpfAgentInspector tool that replaces it. A family counts what a command
RUNS: `split` drops what the command only searches for, writes, names or sends as data. Its rules are the tables
QUIET, SHELLS, SCRIPTS, SILENT_CALLS and REMOTE. Run test_wpf_scan.py after any change.
"""
import collections
import datetime
import glob
import json
import os
import re
import sys

from window import Window

UI_SERVER = re.compile(r'^mcp__([^_].*?)__')
UI_SERVERS = ('wpf-agent-inspector', 'cua-driver', 'computer', 'windows', 'uia', 'flaui', 'ctrader-uia')
NOT_WPF = r'(?:msedge|chrome|firefox|dotnet|node|python\w*|py|pwsh|powershell|cmd|bash|explorer|notepad|code|msbuild)'
STARTS_OTHER = rf'''(?:[^|;\n]*\s-FilePath)?\s+(?:['"](?:[^'"\n]*[\\/])?|(?:[^\s'"|;]*[\\/])?){NOT_WPF}(?:\.exe)?(?![\w.-])'''
FAMILIES = (
    ('screen capture', re.compile(r'CopyFromScreen|PrintWindow|Graphics\]?::FromHwnd|ImageGrab|\bscreencapture\b|nircmd|RenderTargetBitmap', re.I), 'screenshot'),
    ('UI automation script', re.compile(r'System\.Windows\.Automation|AutomationElement|FlaUI|pywinauto|UIAutomationClient|WinAppDriver', re.I), 'get_tree / find_elements / interact'),
    ('synthetic input', re.compile(r'SendKeys|SendInput|keybd_event|mouse_event|SetCursorPos|AppActivate', re.I), 'send_input / interact'),
    ('window polling', re.compile(r'MainWindowHandle|MainWindowTitle|FindWindow|EnumWindows|GetWindowText', re.I), 'launch / wait_for'),
    ('app launch', re.compile(rf'Start-Process\b(?!{STARTS_OTHER})[^|;\n]{{0,160}}\.exe'
                              rf'|^\s*"?[A-Za-z]:(?!\S*[\\/]{NOT_WPF}\.exe)[^\s"]+\.exe"?\s*(&|$)', re.I | re.M), 'launch'),
    ('app kill', re.compile(r'Stop-Process|taskkill|\bkill\s+-9', re.I), 'detach kill=true'),
)
HARNESS = ('Base directory for this skill', 'Another Claude session', '<', '# /', 'This session is being continued',
           '[Request interrupted', 'Caveat:', 'Stop hook feedback')
UI_WORDS = re.compile(r"\b(screenshots?|the ui|on screen|layout|clipped|cut off|overlap|misaligned|not visible|"
                      r"still shows|polish(?:ed)?|ugly|spacing|padding|alignment|colou?r|theme|truncat\w*|"
                      r"doesn'?t (?:show|appear|look)|didn'?t (?:show|appear|check|verify)|verify the ui|live app|running app)\b", re.I)
ERROR_TEXT = re.compile(r'^\s*(ERROR\b|An error occurred|Timed out|No (window|element|screenshot)|Capture-bound|UIPI|Background delivery)'
                        r'|"ok":\s*false|step \d+ of \d+ failed', re.I)
# The reminder of `guard --post`: the opening words of SessionReminder.EditText. They live here and nowhere else.
REMINDER = 'WPF UI changed'
INSPECTOR = 'mcp__wpf-agent-inspector'
INSPECTOR_CALL = re.compile(r'wpf-agent-inspector(?:\.dll|\.exe)?["\']?\s+call\b')
REACH = 25
UI_FILE = re.compile(r'\.xaml(?:\.cs)?$', re.I)
WRITING_TOOL = re.compile(r'(?:^|_)(?:multi)?(?:edit|write|set|add|remove|replace)(?:_|$)', re.I)
NOISE = re.compile(r'\d+|0x[0-9a-f]+|[A-Za-z]:\\[^\s\'"]+|"[^"]{24,}"')

# What a command runs. A program in QUIET only searches, reads, writes text or sends data: its words and strings are
# dropped, and only `$(...)`, `(...)` and `$name` inside them still count. A string given to one of SHELLS is a command
# of its own, and so is one after RUN_FLAG, whatever the program is. A script given to one of SCRIPTS keeps its code and
# loses its string literals, unless it hands them to a shell and writes no file. SILENT_CALLS are methods, and COMPARES
# operators, whose strings are only data. A stored text (a variable, a heredoc, a here-string) runs when the same command
# later hands it to a RUNNER, or to a .ps1 as anything but a message (GUEST: a tool that runs it on another machine).
# A script written by one call and run by the next is not seen: the count is a floor.
QUIET = set('git gh glab grep egrep rg ag findstr select-string sls sed awk cat head tail less more wc find fd ls dir tree '
            'get-content gc get-childitem gci type test-path cp mv rm mkdir touch copy-item move-item remove-item new-item '
            'cd set-location push-location pushd diff cmp sort uniq jq echo printf tee write-output write-host write-error '
            'set-content add-content out-file tee-object dotnet terse terse-sharp wpf-agent-inspector'.split())
SHELLS = {'bash': 'Bash', 'sh': 'Bash', 'cmd': 'Bash', 'eval': 'Bash', 'powershell': 'PowerShell', 'pwsh': 'PowerShell',
          'iex': 'PowerShell', 'invoke-expression': 'PowerShell'}
SCRIPTS = {'python', 'python3', 'py', 'node'}
RUNNER = r'(?:python3?|py|node|bash|sh|pwsh|powershell|iex|Invoke-Expression|Add-Type)'
RUN_FLAG = r'-(?:Command|Script|ScriptBlock|Code)'
GUEST = r'\.ps1\b[^|]*\s-(?!Message|Body|Text|Content|Comment|Description|Title|Note)\w+'
# A command runs in a guest when it hands its text to another machine: a remoting program or parameter, or a runner (a .ps1,
# or a program held in a variable) in a command that also names a virtual machine. Anything else counts as the host.
MACHINE = r'(?<![A-Za-z])(?:vm|guest|lab|hyper-?v|virtual-?(?:box|machine)|sandbox)(?![A-Za-z])'
REMOTE = re.compile(rf'(?<![\w.-])(?:ssh|plink|vmrun|prlctl|VBoxManage)(?:\.exe)?\s|\s-(?:VMName|VMId|ComputerName|HostName|Session)\b'
                    rf'|\.ps1\b[\s\S]*{MACHINE}|{MACHINE}[\s\S]*\.ps1\b|^\s*(?:[&.]\s*)?\$\w*(?:vm|guest)\w*\s+[\w-]', re.I)
SILENT_CALLS = set('writealltext writealllines appendalltext replace contains indexof startswith endswith split match '
                   'matches ismatch'.split())
COMPARES = re.compile(r'-[ci]?(?:not)?(?:match|like|replace|split|contains|eq|ne|in)|--json', re.I)
BEFORE_PROGRAM = re.compile(r'[!.]|-.*|\d+[smh]?|\$.*|\[.*|[A-Za-z_]\w*=.*|=|(?:if|elseif|elif|else|then|while|until|do|try|'
                            r'finally|return|sudo|env|time|timeout|nohup|exec|xargs|call|start)', re.I | re.S)
ASSIGNED = re.compile(r'(?:\$(?:\w+:)?|\b)(\w+)\s*=\s*$')
STARTS_PROCESS = re.compile(r'\bsubprocess\.|\bPopen\(|\bos\.(?:system|popen|startfile)\(|\bchild_process\b')
SHELL_TEXT = re.compile(r'powershell|pwsh|taskkill|\bcmd\b|\.exe\b', re.I)
WRITES_FILE = re.compile(r"\.write\(|\.writelines\(|\.write_(?:text|bytes)\(|writeFile|\bopen\([^)\n]*,\s*(?:mode=)?['\"][wax]")
LITERAL = re.compile(r"""\#[^\n]*|[rbfu]{0,2}(?:\"\"\"[\s\S]*?\"\"\"|\'\'\'[\s\S]*?\'\'\'|"(?:\\.|[^"\\\n])*"|'(?:\\.|[^'\\\n])*')""", re.I)
FILE_NAME = re.compile(r'(?<![\w*.\\/:$~-])[\w*.\\/:$~-]+\.(?:cs|xaml|csproj|slnx?|props|targets|resx|md|txt|log|jsonl?|xml|html?|ya?ml|'
                       r'csv|py|js|ps1|psm1|sh|cmd|bat|png|jpe?g|bmp|gif)\b', re.I)
HEREDOC = re.compile(r"""(?P<before>[^\n]*)(?<!<)<<-?[ \t]*(?P<mark>['"]?)(?P<tag>\w+)(?P=mark)(?P<after>[^\n]*)\n"""
                     r"""(?P<body>[\s\S]*?)(?:^[ \t]*(?P=tag)[ \t]*(?=\r?$|\)))""", re.M)


def token(escape):
    return re.compile(rf"""(?P<here>@(?P<mark>['"])[ \t]*\r?\n(?P<body>[\s\S]*?)\n(?P=mark)@)|(?P<quote>['"])"""
                      rf"""|(?P<note><\#[\s\S]*?\#>|(?<![^\s;(){{}}])\#[^\n]*)|(?P<open>[({{])|(?P<close>[)}}])|(?P<end>[;|&\n])"""
                      rf"""|(?P<space>(?:[^\S\n]|{escape}\r?\n)+)|(?P<word>(?:{escape}.|[<>]&|@(?!['"])|[^\s'"(){{}};|&@{escape}])+)|.""")


TOKENS = {'Bash': token(r'\\'), 'PowerShell': token('`')}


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


def program(word):
    name = leaf(word.strip('\'"')).lower()
    return name[:-4] if name.endswith('.exe') else name


def script(code):
    """A Python or Node script without the text it only holds: its string literals, unless a shell runs them."""
    keeps = STARTS_PROCESS.search(code) and SHELL_TEXT.search(code) and not WRITES_FILE.search(code)
    return LITERAL.sub(lambda found: found.group() if keeps and found.group()[0] != '#' else "''", code)


def run_by(name, code):
    """The (host, guest) parts of a text that `name` runs."""
    name = name.lower()
    return split(code, SHELLS[name]) if name in SHELLS else (code if name == 'add-type' else script(code), '')


def away(parts):
    return '', '\n'.join(filter(None, parts))


def leaf(path):
    return re.split(r'[\\/]', path)[-1]


def runner_of(held, rest):
    """The program that later runs a stored text, and whether in a guest, followed through what it is copied to."""
    held = {held}
    for line in re.split(r'[\n;]|&&', rest):
        spot = '(?:' + '|'.join(map(re.escape, held)) + r')(?!\w)'
        if not re.search(spot, line, re.I):
            continue
        found = (re.search(rf'(?<![\w-])({RUNNER})(?:\s+-\w+(?:\s+[A-Za-z]\w*)?)*\s+(?:"?\$\(cygpath\s+-\w+\s+)?["\'(]*\S*{spot}', line, re.I)
                 or re.search(rf'{spot}["\')]*\s*\|\s*({RUNNER})\b', line, re.I))
        if found or re.search(rf'^\s*[&.]\s*["\']?\S*{spot}|\s["\']?{RUN_FLAG}["\']?[\s,]+["\'(]*{spot}|{GUEST}\s+["\'(]*{spot}', line, re.I):
            return found[1].lower() if found else 'pwsh', bool(REMOTE.search(line))
        copy = re.match(r'\s*(\$\w+)\s*=', line)
        if copy:
            held.add(copy[1])
        elif re.search(r'Set-Content|Out-File|::Write\w+\(|>', line, re.I):
            held |= set(re.findall(r'\$\w+', line)) | {leaf(name) for name in re.findall(r'[^\s"\'(),]+\.(?:ps1|py|js|sh|cmd)\b', line)}
    return '', False


def heredocs(command, scripts):
    """Drops every heredoc body, and hands over to `scripts` the ones an interpreter runs."""
    def body(found):
        words = re.split(r'[;&|(]', found['before'])[-1].split()
        name = next((program(word) for word in words if not BEFORE_PROGRAM.fullmatch(word)), '')
        piped = re.search(rf'\|\s*({RUNNER})\b', found['after'], re.I)
        written = re.search(r'>\s*["\']?([^\s"\'<>|;&]+)', found['before'] + found['after'])
        name, guest = ((piped[1].lower(), False) if piped else runner_of(leaf(written[1]), command[found.end():]) if written
                       else (name, False))
        if name in SHELLS or name in SCRIPTS:
            parts = run_by(name, found['body'])
            scripts.append((None, away(parts) if guest else parts))
        return found['before'] + found['after'] + '\n'
    return HEREDOC.sub(body, command)


def closing(text, start, quote, escape):
    """The index after the string that opens at `start`, and the `$(...)` commands inside a double-quoted one."""
    i, inner = start + 1, []
    while i < len(text) and text[i] != quote:
        if quote == '"' and text[i] == escape:
            i += 1
        elif quote == '"' and text.startswith('$(', i):
            depth, begin = 1, i + 2
            i += 1
            while depth and i + 1 < len(text):
                i += 1
                depth += (text[i] == '(') - (text[i] == ')')
            inner.append(text[begin:i])
        i += 1
    return i + 1, inner


class Frame:
    """One simple command: its program, whether its words are data, and the command it stands inside."""

    def __init__(self, parent, name='', quiet=False):
        self.parent, self.name, self.quiet, self.own = parent, name, quiet, []

    def guest(self):
        return bool(REMOTE.search(''.join(self.own))) or self.parent is not None and self.parent.guest()


class Reader:
    """Walks one command and keeps the words and strings that run, each with the simple command it belongs to."""

    def __init__(self, command, shell):
        self.shell, self.escape = shell, '\\' if shell == 'Bash' else '`'
        self.scripts, self.kept, self.owners = [], [], []
        self.text = heredocs(command, self.scripts) if shell == 'Bash' else command
        self.frames = [Frame(None)]
        self.word, self.dropped = '', False

    def read(self):
        at = 0
        while at < len(self.text):
            found = TOKENS[self.shell].match(self.text, at)
            kind, piece, at = found.lastgroup, found.group(), found.end()
            if kind == 'here':
                self.string(found['body'], piece, [], at)
            elif kind == 'quote':
                start = at - 1
                at, inner = closing(self.text, start, piece, self.escape)
                self.string(self.text[start + 1:at - 1], self.text[start:at], inner, at)
            elif kind != 'note':
                self.plain(kind, piece)
        away_from = {frame: frame.guest() for frame in {*self.owners, *(frame for frame, _ in self.scripts)} if frame}
        host = [''.join(' ' if away_from[frame] else text for text, frame in zip(self.kept, self.owners))]
        guest = [''.join(text if away_from[frame] else ' ' for text, frame in zip(self.kept, self.owners))]
        for frame, parts in self.scripts:
            here, there = away(parts) if frame and away_from[frame] else parts
            host.append(here)
            guest.append(there)
        return FILE_NAME.sub(' ', '\n'.join(host)), FILE_NAME.sub(' ', '\n'.join(guest))

    def keep(self, text):
        self.kept.append(text)
        self.owners.append(self.frames[-1])
        self.frames[-1].own.append(text)

    def run(self, parts):
        self.scripts.append((self.frames[-1], parts))

    def plain(self, kind, piece):
        if kind == 'word':
            self.name(piece)
            quiet = self.frames[-1].quiet and piece[0] != '$'
            self.keep(' ' if quiet else piece)
            self.word, self.dropped = piece, self.dropped and piece == ','
            return
        self.keep(piece)
        if kind == 'open':
            attached = self.kept[-2][-1:] not in ('', ' ', '\t', '\n', '(', '$') if len(self.kept) > 1 else False
            called = re.split(r'[.:]', self.word)[-1].lower() in SILENT_CALLS
            outer = self.frames[-1]
            self.frames.append(Frame(outer, 'call', called) if attached and piece == '(' else Frame(outer, '', attached and outer.quiet))
        elif kind == 'close' and len(self.frames) > 1:
            self.frames.pop()
        elif kind == 'end' and self.frames[-1].name != 'call':
            self.frames[-1] = Frame(self.frames[-1].parent)
        if kind != 'space':
            self.word, self.dropped = '', False

    def name(self, word):
        frame = self.frames[-1]
        if not frame.name and not BEFORE_PROGRAM.fullmatch(word):
            frame.name, frame.quiet = program(word), program(word) in QUIET or program(word) in SCRIPTS

    def string(self, body, whole, inner, at):
        """Decides one quoted string: a command of its own, data, or an argument of what runs."""
        assigned = not self.frames[-1].name and ASSIGNED.search(''.join(self.kept[-6:]))
        if not self.frames[-1].name and not assigned and '\n' not in body:
            self.name(whole)
        name, quiet = self.frames[-1].name, self.frames[-1].quiet
        self.frames[-1].own.append(whole)
        piped = re.match(rf'\s*\|\s*({RUNNER})\b', self.text[at:at + 80], re.I)
        runner, guest = (runner_of('$' + assigned[1], self.text[at:]) if assigned
                         else (piped[1], False) if piped and whole[0] == '@' else ('', False))
        if runner:
            self.run(away(run_by(runner, body)) if guest else run_by(runner, body))
        elif name in SHELLS or re.fullmatch(RUN_FLAG, self.word, re.I):
            body = re.sub(r'\\(["\\$`])', r'\1', body) if self.shell == 'Bash' else body
            self.run(split(body, SHELLS.get(name, 'PowerShell')))
        elif name in SCRIPTS and self.word in ('-c', '-e'):
            self.run((script(body), ''))
        elif quiet or assigned or self.dropped or COMPARES.fullmatch(self.word) or whole[0] == '@' and name != 'add-type':
            for part in inner:
                self.run(split(part, self.shell))
            self.keep("''")
            self.word, self.dropped = '', True
            return
        else:
            self.keep(whole)
        self.word, self.dropped = '', False


def split(command, shell='Bash'):
    """The parts of a command that run on the host and in a guest: what it only searches for, writes or names is left out."""
    return Reader(command, shell).read()


def places(command, shell):
    """Each family one command belongs to, with 'guest' when no part of it on the host does. The raw text is matched
    first, because most commands name none."""
    if not any(pattern.search(command) for _, pattern, _ in FAMILIES):
        return []
    host, guest = split(command, shell)
    return [(family, 'host' if pattern.search(host) else 'guest') for family, pattern, _ in FAMILIES
            if pattern.search(host) or pattern.search(guest)]


def ui_edit(name, arguments):
    """True for an edit tool that names a XAML file or its code-behind, also inside a list of edits or files."""
    if not isinstance(arguments, dict) or arguments.get('dryRun') or not WRITING_TOOL.search(name.split('__')[-1]):
        return False
    entries = [arguments, *(entry for key in ('edits', 'files') if isinstance(arguments.get(key), list)
                            for entry in arguments[key] if isinstance(entry, dict))]
    return any(UI_FILE.search(str(entry.get(key) or '')) for entry in entries for key in ('path', 'file_path', 'file', 'filePath'))


def inspects(name, arguments):
    command = str(arguments.get('command', '')) if name in ('Bash', 'PowerShell') and isinstance(arguments, dict) else ''
    return name.startswith(INSPECTOR) or bool(INSPECTOR_CALL.search(command))


class Reminders:
    """The guard's reminders of one transcript: was a UI file edited before, and did an inspector call follow?"""

    def __init__(self):
        self.edits, self.waiting = set(), []
        self.sent = self.unasked = self.followed = 0

    def call(self, use_id, name, arguments):
        if ui_edit(name, arguments):
            self.edits.add(use_id)
        if self.waiting and inspects(name, arguments):
            self.followed += len(self.waiting)
            self.waiting.clear()
        self.waiting = [left - 1 for left in self.waiting if left > 1]

    def failed(self, use_id):
        self.edits.discard(use_id)

    def read(self, body):
        if isinstance(body, dict) and body.get('type') == 'hook_additional_context' and REMINDER in json.dumps(body):
            self.sent += 1
            self.unasked += not self.edits
            self.waiting.append(REACH)


class Tally:
    def __init__(self):
        self.calls = collections.Counter()
        self.errors = collections.Counter()
        self.error_kinds = collections.defaultdict(collections.Counter)
        self.families = collections.Counter()
        self.guests = collections.Counter()
        self.reminders = collections.Counter()
        self.family_sessions = collections.defaultdict(set)
        self.samples = collections.defaultdict(list)
        self.interventions = []
        self.images = 0

    def tool(self, name, arguments, session):
        server = UI_SERVER.match(name)
        if server and any(key in server.group(1).lower() for key in UI_SERVERS):
            self.calls[name] += 1
        if name in ('Bash', 'PowerShell'):
            command = str((arguments or {}).get('command', ''))
            for family, place in places(command, name):
                self.families[family] += 1
                self.guests[family] += place == 'guest'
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


def scan(path, tally, window):
    """Feeds one transcript to the tally, and says whether any of it lies inside the window."""
    session = os.path.basename(path)[:8]
    names, reminders, inside = {}, Reminders(), False
    window.open()
    with open(path, encoding='utf-8', errors='ignore') as handle:
        for line in handle:
            try:
                record = json.loads(line)
            except ValueError:
                continue
            if not isinstance(record, dict):
                continue
            older = window.outside(record)
            inside = inside or not older
            if not older:
                reminders.read(record.get('attachment'))
            message = record.get('message')
            content = message.get('content') if isinstance(message, dict) else None
            if record.get('type') == 'assistant' and isinstance(content, list):
                for block in content:
                    if isinstance(block, dict) and block.get('type') == 'tool_use':
                        names[block.get('id')] = block.get('name', '')
                        reminders.call(block.get('id'), block.get('name', ''), block.get('input'))
                        if older:
                            window.uses.add(block.get('id'))
                            continue
                        tally.tool(block.get('name', ''), block.get('input'), session)
            elif record.get('type') == 'user':
                for block in content if isinstance(content, list) else []:
                    if isinstance(block, dict) and block.get('type') == 'tool_result' and block.get('tool_use_id') in names:
                        name = names.pop(block['tool_use_id'])
                        if block.get('is_error') or result_text(block).startswith('ERROR '):
                            reminders.failed(block['tool_use_id'])
                        if not older and name in tally.calls:
                            tally.result(name, block)
                if not older and os.sep + 'subagents' + os.sep not in path:
                    tally.prompt(content, session, record.get('isMeta'))
    tally.reminders.update(sent=reminders.sent, unasked=reminders.unasked, followed=reminders.followed)
    return inside


def report(tally, count, window):
    print(f'WPF LENS over {count} transcripts')
    print(f'outside window={len(window.uses)} calls in {window.records} records older than the window: not counted')
    print('\nA. UI tool calls (server tool: calls, errors)')
    for name, calls in tally.calls.most_common():
        print(f'  {name}: {calls} calls, {tally.errors[name]} errors')
        for kind, times in tally.error_kinds[name].most_common(2):
            print(f'      {times}x {kind}')
    print('\nB. Hand-rolled UI work in the shell (family: calls, sessions -> replacing tool; guest = handed to a VM or another machine)')
    for family, _, replacement in FAMILIES:
        count, guest = tally.families[family], tally.guests[family]
        print(f'  {family}: {count} calls, {len(tally.family_sessions[family])} sessions -> {replacement}  host={count - guest} guest={guest}')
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
          f' interventions={len(tally.interventions)} host={manual - sum(tally.guests.values())} guest={sum(tally.guests.values())}')
    sent, unasked, followed = (tally.reminders[key] for key in ('sent', 'unasked', 'followed'))
    print(f'   reminders sent={sent} with no UI edit seen before={unasked} followed by an inspector call within {REACH} calls={followed}'
          ' (an edit is seen when an edit tool names a .xaml or .xaml.cs file; one made in the shell is not)')


def main(argv):
    weeks, projects, roots = parse(argv)
    paths = transcripts(weeks, projects, roots)
    if not paths:
        print('no transcripts in the window')
        return 0
    tally = Tally()
    window = Window(0 if weeks <= 0 else datetime.datetime.now().timestamp() - weeks * 7 * 86400)
    report(tally, sum([scan(path, tally, window) for path in paths]), window)
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
