"""Runs scan.py over a synthetic corpus whose answers are known. Prints `0 failed` or the failures."""
import datetime
import json
import os
import re
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
clock = 0


def at():
    global clock
    clock += 10
    return f'2099-01-01T{clock // 3600:02d}:{clock // 60 % 60:02d}:{clock % 60:02d}Z'


def assistant(mid, blocks, output=100, read=1000):
    usage = {'input_tokens': 1, 'output_tokens': output, 'cache_read_input_tokens': read}
    return [{'type': 'assistant', 'timestamp': at(), 'message': {
        'id': mid, 'model': 'claude-test', 'usage': usage, 'content': [block]}} for block in blocks]


def call(use_id, name, **arguments):
    return {'type': 'tool_use', 'id': use_id, 'name': name, 'input': arguments}


def answer(use_id, text, error=False):
    return [{'type': 'user', 'timestamp': at(), 'message': {'content': [
        {'type': 'tool_result', 'tool_use_id': use_id, 'is_error': error, 'content': [{'type': 'text', 'text': text}]}]}}]


def prompt(text):
    return [{'type': 'user', 'timestamp': at(), 'message': {'content': text}}]


def attachment(**body):
    return [{'type': 'attachment', 'timestamp': at(), 'attachment': body}]


BODY = '\n'.join(f'public int MeasuredValue{n} => ComputeTotalAmount({n});' for n in range(10))
TERSE = 'mcp__terse-sharp__'
WPF = 'mcp__wpf-agent-inspector__'


def transcript():
    records = attachment(type='prompt_snapshot', systemPrompt=['x' * 400], tools=[
        {'name': 'NeverCalled', 'schema': {'name': 'NeverCalled', 'description': 'd' * 4000}}])
    records += attachment(type='instructions', files=[{'path': 'C:\\private\\CLAUDE.md', 'type': 'User', 'content': 'r' * 8000}])
    records += prompt('start')
    records += assistant('m1', [{'type': 'text', 'text': 'reading'}, call('u1', TERSE + 'read_text', path='src/A.cs')])
    records += answer('u1', BODY)
    records += assistant('m2', [call('u2', TERSE + 'read_text', path='src/A.cs', verbose=True)])
    records += answer('u2', BODY)
    records += assistant('m3', [call('u3', 'Bash', command='git status --short')])
    records += answer('u3', "PreToolUse:Bash hook error: TerseSharp guard: 'git status --short' is replaced", True)
    records += attachment(type='hook_additional_context', hookName='PreToolUse:Bash',
                          content=['Call this instead: changed_files'])
    records += assistant('m4', [call('u4', TERSE + 'changed_files')])
    records += answer('u4', '1 files')
    records += assistant('m5', [call('u5', TERSE + 'edit_text', path='src/A.cs', oldText=BODY, newText=BODY + '\n// TODO later')])
    records += answer('u5', 'A.cs  changedLines=1')
    records += prompt('thanks, next task')
    records += assistant('m6', [{'type': 'text', 'text': 'done'}])
    records += prompt('This session is being continued from before. Stop, wrong, try again, use wpf-agent-inspector')
    records += assistant('m7', [call('u6', TERSE + 'add_member', typeSymbolId='Ledger', declaration='int A;')])
    records += answer('u6', 'A.cs  changedLines=1')
    records += prompt('Base directory for this skill: somewhere')
    records += assistant('m8', [call('u7', TERSE + 'build'), call('u8', 'Push', files={'src/private/Ledger.cs': 'x' * 900})])
    records += answer('u7', 'build ok\nremedy: the compile gate refused it') + answer('u8', 'ok')
    records += assistant('m9', [call('u9', 'Grep', pattern='privateproject')])
    records += answer('u9', "TerseSharp guard: Grep on 'privateproject' is replaced", True)
    records += assistant('m10', [call('u10', TERSE + 'edit_text', edits=[
        {'path': 'README.md', 'newText': 'a\n' * 50}, {'path': 'src/B.cs', 'oldText': 'x', 'newText': 'int b;'}])])
    records += answer('u10', 'ERROR CompileRegression: rolled back')
    records += ODD
    return records


ODD = [['not', 'an', 'object'], {'type': 'attachment', 'attachment': 'text'},
       {'type': 'attachment', 'attachment': {'type': 'prompt_snapshot', 'tools': ['name']}},
       {'type': 'attachment', 'attachment': {'type': 'instructions', 'files': ['name']}},
       {'type': 'attachment', 'attachment': {'type': 'skill_listing', 'isInitial': [], 'content': 'x'}},
       {'type': 'attachment', 'attachment': {'type': 'hook_additional_context', 'content': [{'a': 1}]}},
       {'type': 'attachment', 'attachment': {'type': 'mcp_instructions_delta', 'addedNames': ['a'], 'addedBlocks': [None]}},
       {'type': 'assistant', 'message': {'id': 'odd', 'content': [{'type': 'text', 'text': None},
        {'type': 'tool_use', 'id': 'odd1', 'name': 'edit_text', 'input': {'edits': True}},
        {'type': 'tool_use', 'id': 'odd2', 'name': 'Bash', 'input': 'text'}]}}]


def check(output):
    expected = {
        'usage is billed once per message': 'billed once per message = 10 messages',
        'output tokens are not summed per split record': 'out= 1,000 ',
        'guard denials are classified': "'guard-denied': 2",
        'the denials of one guard carry its name': 'guard denials=2 (TerseSharp=2) ',
        'the denied command is named by its verb': 'git status x1',
        'the suggested call was taken': 'offered=1 taken=100%',
        'an uncalled schema is listed': 'NeverCalled',
        'a rules file is named by its type and base name': 'rules file User CLAUDE.md sessions=1 2,000 tok each',
        'a re-read is text delivered again': 'again=50%',
        'retyped text is echo': 'edit_text.oldText 2x 520 ch echo=98%',
        'only the unverified edit cycle is counted, across harness turns': 'after the last code edit: 1 of 2',
        'a compaction summary is not an intervention': 'interventions=0',
        'two calls of one message are one gap': 'p90=20000ms n=9\n',
        'odd records are skipped and counted': 'unexpected shape, skipped: 5 ',
        'a denied target is never a label': 'other x1',
        'a rejected edit and a README are not code written': 'code lines written=12 ',
        'a placeholder is counted': 'placeholder left behind 1',
    }
    failures = [name for name, text in expected.items() if text not in output]
    if 'remedy -> gate' in output:
        failures.append('the words "compile gate" were read as advice to call gate')
    if 'private' in output:
        failures.append('a path from the corpus was printed')
    return failures


CHECKS = 'Assert.Equal(1, total);\n' * 3
EDIT = ('edit_text', {'path': 'src/A.cs', 'oldText': 'int a;', 'newText': 'int b;'})
ADD = ('add_member', {'typeSymbolId': 'Ledger', 'declaration': 'int c;'})
RUN = ('run_tests', {'project': 'UnitTests'})
CYCLES = [[[EDIT], [ADD], [RUN]]] * 3 + [[[EDIT, RUN]]]
LISTABLE = (('workspace_status', 'guard'), ('gate', 'path'), ('xaml_validate', 'path'), ('resx_set', 'key'),
            ('delete_symbol', 'symbolId'))
SINGLES = [[(tool, {})] for tool in ('rerun_failed', 'workspace_status', 'gate') for _ in range(2)]
SINGLES += [[(tool, {key: f'item{n}'})] for tool, key in LISTABLE for n in range(2)]
WEAKENING = ('edit_text', {'path': 'tests/LedgerTests.cs', 'oldText': CHECKS, 'newText': 'CheckLedger();'})
ASSERTIONS = [[WEAKENING], [('add_member', {'typeSymbolId': 'LedgerTests', 'declaration': CHECKS})],
              [WEAKENING], [('replace_symbol', {'symbolId': 'LedgerTests.Other', 'declaration': CHECKS})]]


def session(name, turns):
    """turns: one list of messages per user turn, one list of (tool, arguments) per message."""
    records = []
    for t, messages in enumerate(turns):
        records += prompt('next')
        for m, uses in enumerate(messages):
            mid = f'{name}-{t}-{m}'
            records += assistant(mid, [call(f'{mid}-{n}', TERSE + tool, **arguments) for n, (tool, arguments) in enumerate(uses)])
            for n in range(len(uses)):
                records += answer(f'{mid}-{n}', 'A.cs  changedLines=1')
    return records


def check_habits(output):
    expected = {
        'an edit and its verification share one message': r'x add_member -> run_tests .*\[same message\]',
        'two edits stay ordered': r'x edit_text -> add_member .*\[ordered\]',
        'both forms of edit then verification are counted': r'two messages=15 one message=5\n',
        'only assertions never re-added are lost': r'removing more assertions than they add=2 never re-added later=1 ',
        'guards= is a missed list': r' workspace_status 2 calls guards= unused',
        'gate paths= is a missed list': r' gate 2 calls paths= unused',
        'xaml_validate paths= is a missed list': r' xaml_validate 2 calls paths= unused',
        'resx_set files= is a missed list': r' resx_set 2 calls files= unused',
        'delete_symbol symbolIds= is a missed list': r' delete_symbol 2 calls symbolIds= unused',
    }
    failures = [name for name, pattern in expected.items() if not re.search(pattern, output)]
    if re.search(r' rerun_failed \d+ calls', output):
        failures.append('a replay of the failure list was read as a missed tests=')
    return failures


def counters():
    records = prompt('counters')
    for n in range(2):
        records += assistant(f'k-cf{n}', [call(f'k-cf{n}-0', TERSE + 'changed_files')]) + answer(f'k-cf{n}-0', '1 files')
    records += assistant('k-edit', [call('k-edit-0', TERSE + 'edit_text', path='src/A.cs', oldText='int a;', newText='int b;')])
    records += answer('k-edit-0', 'A.cs  changedLines=1')
    records += assistant('k-cf2', [call('k-cf2-0', TERSE + 'changed_files')]) + answer('k-cf2-0', '1 files')
    records += attachment(type='edited_text_file', filename='src/A.cs')
    records += assistant('k-cf3', [call('k-cf3-0', TERSE + 'changed_files')]) + answer('k-cf3-0', '1 files')
    records += assistant('k-find', [call(f'k-find-{n}', TERSE + 'find_files', glob=f'*.{n}') for n in range(3)])
    for n in range(3):
        records += answer(f'k-find-{n}', '1 files')
    for n, project in enumerate(('UnitTests', 'E2ETests', 'E2ETests')):
        records += assistant(f'k-run{n}', [call(f'k-run{n}-0', TERSE + 'run_tests', project=project)])
        records += answer(f'k-run{n}-0', 'run_tests PASSED')
    records += assistant('k-ask', [call('k-ask-0', 'AskUserQuestion', questions=['which one?'])])
    records += answer('k-ask-0', 'the first one')
    return records


def check_counters(output):
    expected = {
        'a call repeated after a write or a watcher event is no duplicate': r'\n  changed_files +4x [^\n]*dup=1(?!\d)',
        'concurrent calls of one message cost the longest of them': r'\n  find_files +3x [^\n]*tot= +0\.5m',
        'a verification re-run is split by its arguments': r'same arguments n=1 [^\n]*different arguments n=1(?!\d)',
    }
    failures = [name for name, pattern in expected.items() if not re.search(pattern, output)]
    ranked = output.partition('== tools ranked by TOTAL WALL TIME')[2].split('\n==')[0]
    if 'find_files' not in ranked or 'AskUserQuestion' in ranked:
        failures.append('a human answer was ranked as tool wall time')
    return failures


DENIAL = 'PreToolUse:Bash hook error: '
REFUSED = (DENIAL + "TerseSharp guard: 'git diff' is replaced", DENIAL + 'WpfAgentInspector guard: this command captures the screen',
           DENIAL + 'WpfAgentInspector strict guard: this command captures the screen', DENIAL + 'Memory files need another tool')
OLD_CODE = 'public bool Ready() => total != null && Load().Result;'
UI_STEPS = (('get_tree', {}, 'e1 Button'), ('interact', {'element': 'e1'}, 'ok'), ('get_tree', {}, 'e1 Button'),
            ('interact', {'element': 'e1'}, 'ok'), ('get_layout', {'element': 'e7'}, '10x10'),
            ('app_info', {}, 'net11'), ('app_info', {}, 'net11'))


def servers(use_terse=True, use_wpf=True):
    """One read alone in its message per server, every guard once, one hook that is no guard, and a UI walk."""
    records = prompt('servers')
    if use_terse:
        records += assistant('v-t', [call('v-t-0', TERSE + 'list_projects')]) + answer('v-t-0', '3 projects')
        for n, project in enumerate(('UnitTests', 'E2ETests')):
            records += assistant(f'v-l{n}', [call(f'v-l{n}-0', TERSE + 'list_tests', project=project)]) + answer(f'v-l{n}-0', 'LedgerTests')
        for n in range(2):
            records += assistant(f'v-b{n}', [call(f'v-b{n}-0', TERSE + 'list_tests')]) + answer(f'v-b{n}-0', 'LedgerTests')
            records += prompt('next')
    for n, (tool, arguments, text) in enumerate(UI_STEPS if use_wpf else ()):
        records += assistant(f'v-w{n}', [call(f'v-w{n}-0', WPF + tool, **arguments)]) + answer(f'v-w{n}-0', text)
    if use_terse and use_wpf:
        records += assistant('v-old', [call('v-old-0', TERSE + 'add_member', typeSymbolId='Ledger', declaration=OLD_CODE)])
        records += answer('v-old-0', 'A.cs  changedLines=1')
    for n, text in enumerate(REFUSED if use_terse and use_wpf else ()):
        records += assistant(f'v-d{n}', [call(f'v-d{n}-0', 'Bash', command=f'step{n}')]) + answer(f'v-d{n}-0', text, True)
    return records


def check_servers(output):
    expected = {
        'a read of either server is a single read': r'single-read next message multi-call [^\n]*n=6(?!\d)',
        'each guard is counted by its name': r'guard denials=3 \(WpfAgentInspector=2, TerseSharp=1\)',
        'a hook that is no guard keeps its class': r"'guard-denied': 3, [^\n]*'hook-denied': 1(?!\d)",
        'list_tests projects= is a missed list, a bare one is not': r' list_tests 2 calls projects= unused',
        'a repeated click and the read after it are no duplicates': r'\n  interact +2x [^\n]*dup=0(?!\d)',
        'the tree read again after a click is no duplicate': r'\n  get_tree +2x [^\n]*dup=0(?!\d)',
        'the same read with nothing between is a duplicate': r'\n  app_info +2x [^\n]*dup=1(?!\d)',
    }
    failures = [name for name, pattern in expected.items() if not re.search(pattern, output)]
    pairs = output.partition('== UNSPENT PARALLELISM')[2].split('\n==')[0]
    if 'interact' in pairs:
        failures.append('a UI read around a UI action was advice to parallelise')
    return failures


def older(records):
    """The same records a year ago, or without a time when they are too old to have one."""
    return [{**record, 'timestamp': '2001-01-01T00:00:00Z'} if 'timestamp' in record else record for record in records]


YIELDS = (('Resumed after 40 minutes: something arrived; it follows this line.', '<task-notification><summary>Background command "x" done</summary>'),
          ('Resumed after 2 seconds: something arrived; it follows this line.', '<agent-message from="a">hi</agent-message>'),
          ('Resumed after 9 minutes: nothing has reported yet; 2 background tasks still running.', None),
          ('Resumed at once: an earlier call to this tool in this reply already waited.', None))


def spanning():
    """A session that began before the window: rules, a schema, a read and a search are older than it, then it waits."""
    global clock
    records = older(attachment(type='instructions', files=[{'path': 'CLAUDE.md', 'type': 'User', 'content': 'r' * 8000}])
                    + attachment(type='prompt_snapshot', tools=[{'name': TERSE + 'read_text', 'schema': {'description': 'd' * 4000}}])
                    + prompt('start') + assistant('w0', [call('w0-0', TERSE + 'read_text', path='src/A.cs')], read=500)
                    + answer('w0-0', BODY) + [{'type': 'mode'}]
                    + assistant('w1', [call('w1-0', TERSE + 'find_files', glob='*.cs')], read=500))
    records += answer('w1-0', 'ERROR BadGlob: no')
    records += prompt('stop, that is wrong') + assistant('w2', [call('w2-0', TERSE + 'read_text', path='src/B.cs')], read=3000)
    records += answer('w2-0', BODY)
    records += assistant('w-y', [call(f'w-y{n}', 'Yield') for n in range(len(YIELDS))], read=0)
    clock += 3600
    for n, (text, arrived) in enumerate(YIELDS):
        records += answer(f'w-y{n}', text)
        records += attachment(type='queued_command', prompt=arrived) if arrived else []
    records += assistant('w-g', [call('w-g-0', 'GetTask', taskId='b1')], read=0)
    records += answer('w-g-0', '<tool_use_error>Error: No such tool available: GetTask.</tool_use_error>', True)
    return records


def check_window(output):
    expected = {
        'older calls are counted apart': r'\noutside window=19 calls in 44 records [^\n]*\(76% of the calls read, 86% of the cache reads\)',
        'only the calls of the window are calls': r' transcripts=1 records=16 [^\n]* calls=6 [^\n]*outsidecalls=19\n',
        'a result inside the window finds its older call': r" BadGlob +1 +find_files=1\n",
        'a prompt that follows older work is a follow-up': r'user turns after turn 1 *1 interventions=1 ',
        'the rules file sent before the window is still carried': r'rules file User CLAUDE\.md sessions=1 2,000 tok each 600 BIE',
        'a tool called before the window is not called unused': r'total 0 BIE over 0 tools',
        'text delivered before the window is delivered again': r'\n  read_text once=\d+ tok carried=[^\n]* again=100%',
        'waits have a line of their own': r'\n  waits 1\.0h: Yield 4x 1\.0h refused=0, GetTask 1x 0\.0h refused=1\n',
        'a wait is named by what ended it': r'Yield ended by: Background command 1x 1\.0h, agent-message 1x 0\.0h, nothing had reported yet 1x 0\.0h, second wait in one message 1x 0\.0h\n',
        'a tool the harness does not have is labelled': r"'no-such-tool': 1(?!\d)",
        'a wait is not tool time': r'\ntool wall time *0\.0 h ',
        'a repeated wait is no duplicate': r'\nREDUNDANT call share *0\.0% \(0 of 6;',
    }
    failures = [name for name, pattern in expected.items() if not re.search(pattern, output)]
    ranked = output.partition('== tools ranked by TOTAL WALL TIME')[2].split('\n==')[0]
    fused = output.partition('== chains')[2].partition('== one target')[0] + output.partition('== SEQUENCES')[2].partition('== QUALITY')[0]
    if 'Yield' in ranked + fused or 'GetTask' in ranked + fused:
        failures.append('a wait was ranked as tool time or offered for fusion')
    return failures


SINGLE_READ = 'SINGLE-READ next message multi-call'


def rows(output):
    """How many rows follow each `== header` line."""
    found = {}
    for part in re.split(r'\n(?===)', '\n' + output)[1:]:
        title, _, body = part.partition('\n')
        if '=' in title[3:].split('(')[0] or title.startswith(('== SECTION', '== TREND')):
            continue
        found[re.split(r': | \(|, ', title[3:])[0].strip()] = len([line for line in body.split('\n') if line.strip()])
    return found


def silent(*outputs):
    """The sections that print a header and no row in every run: a counter whose filter matches nothing looks like this."""
    best = {}
    for output in outputs:
        for title, count in rows(output).items():
            best[title] = max(count, best.get(title, 0))
    return [title for title, count in best.items() if not count]


with tempfile.TemporaryDirectory() as root:
    folder = os.path.join(root, 'projects', 'sample')
    os.makedirs(folder)
    with open(os.path.join(folder, 'one.jsonl'), 'w', encoding='utf-8') as handle:
        handle.writelines(json.dumps(record) + '\n' for record in transcript())
    command = [sys.executable, '-B', os.path.join(HERE, 'scan.py'), '1', '--root', os.path.join(root, 'projects')]
    first = subprocess.run(command, capture_output=True, text=True, encoding='utf-8', timeout=60)
    second = subprocess.run(command, capture_output=True, text=True, encoding='utf-8', timeout=60)
    broken = check(first.stdout) if first.returncode == 0 else [first.stderr[-1500:]]
    if '== TREND against' in first.stdout or '== TREND against' not in second.stdout:
        broken.append('the second run compares itself with the first')
    if 'NOT COMPARABLE' in second.stdout or 'the two windows share 7.0 days' not in second.stdout:
        broken.append('a run by the same rules is comparable, and says how far the windows overlap')
    store = os.path.join(root, 'mine-sessions-history.jsonl')
    with open(store, 'w', encoding='utf-8') as handle:
        handle.write(json.dumps({'at': datetime.datetime.now().isoformat(timespec='seconds'), 'weeks': 1.0, 'calls': 900}) + '\n')
    changed = subprocess.run(command, capture_output=True, text=True, encoding='utf-8', timeout=60)
    if 'NOT COMPARABLE' not in changed.stdout:
        broken.append('the first trend after a change of the counting rules is marked')
    habits = os.path.join(root, 'habits')
    for n in range(5):
        os.makedirs(os.path.join(habits, f'sample{n}'))
        with open(os.path.join(habits, f'sample{n}', f'{n}.jsonl'), 'w', encoding='utf-8') as handle:
            handle.writelines(json.dumps(record) + '\n'
                              for record in session(f's{n}', CYCLES + ([SINGLES, ASSERTIONS] if n == 0 else [])))
    third = subprocess.run(command[:-1] + [habits, '--no-history'], capture_output=True, text=True, encoding='utf-8', timeout=60)
    broken += check_habits(third.stdout) if third.returncode == 0 else [third.stderr[-1500:]]
    counted = os.path.join(root, 'counters')
    os.makedirs(os.path.join(counted, 'sample'))
    with open(os.path.join(counted, 'sample', 'one.jsonl'), 'w', encoding='utf-8') as handle:
        handle.writelines(json.dumps(record) + '\n' for record in counters())
    fourth = subprocess.run(command[:-1] + [counted, '--no-history'], capture_output=True, text=True, encoding='utf-8', timeout=60)
    broken += check_counters(fourth.stdout) if fourth.returncode == 0 else [fourth.stderr[-1500:]]
    windowed = os.path.join(root, 'windowed')
    os.makedirs(os.path.join(windowed, 'sample'))
    for name, records in (('one', spanning()), ('old', older(servers()))):
        with open(os.path.join(windowed, 'sample', f'{name}.jsonl'), 'w', encoding='utf-8') as handle:
            handle.writelines(json.dumps(record) + '\n' for record in records)
    fifth = subprocess.run(command[:-1] + [windowed, '--no-history'], capture_output=True, text=True, encoding='utf-8', timeout=60)
    broken += check_window(fifth.stdout) if fifth.returncode == 0 else [fifth.stderr[-1500:]]
    outputs = [first.stdout, second.stdout, third.stdout, fourth.stdout, fifth.stdout]
    for name, kinds in (('both', {}), ('terse', {'use_wpf': False}), ('wpf', {'use_terse': False})):
        place = os.path.join(root, 'servers', name)
        os.makedirs(os.path.join(place, 'sample'))
        with open(os.path.join(place, 'sample', 'one.jsonl'), 'w', encoding='utf-8') as handle:
            handle.writelines(json.dumps(record) + '\n' for record in servers(**kinds))
        run = subprocess.run(command[:-1] + [place, '--no-history'], capture_output=True, text=True, encoding='utf-8', timeout=60)
        if run.returncode:
            broken.append(run.stderr[-1500:])
        broken += check_servers(run.stdout) if name == 'both' else []
        if SINGLE_READ in silent(run.stdout):
            broken.append(f'{SINGLE_READ} printed its header and no row for the {name} fixture')
        outputs.append(run.stdout)
    broken += [f'{title} printed its header and no row in every run' for title in silent(*outputs)]
    for name in broken:
        print('FAILED', name)
    print(f'{len(broken)} failed')
    if broken and '--show' in sys.argv:
        print(first.stdout + fifth.stdout)
sys.exit(bool(broken))
