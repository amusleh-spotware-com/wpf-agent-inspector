"""What both scans leave out of the work they count: records older than the window, and time spent waiting.

A transcript that is still being written holds every record since its session began, so picking files by their write
time is not enough: Window judges each record. Waits holds the tools that only wait for something else to finish.
"""
import collections
import datetime
import json
import re

WAITS = {'Yield', 'GetTask', 'ReadNotifications'}
NOTICE = re.compile(r'<summary>\s*(Background command|MCP task|Agent|Monitor)\b')
ANSWERS = (('nothing has reported', 'nothing had reported yet'), ('none of your background work', 'nothing was running'),
           ('earlier call to this tool', 'second wait in one message'))
MESSAGE = re.compile(r'<(agent-message|cross-session-message)\b')


def stamp(record):
    raw = record.get('timestamp')
    if not isinstance(raw, str):
        return None
    try:
        return datetime.datetime.fromisoformat(raw.replace('Z', '+00:00')).timestamp()
    except ValueError:
        return None


class Window:
    """Says which records are older than the cutoff, and counts them. A record without a time has the one before it."""

    def __init__(self, cutoff):
        self.cutoff, self.at = cutoff, None
        self.records, self.uses, self.cache = 0, set(), {}

    def open(self):
        self.at = None

    def outside(self, record):
        self.at = stamp(record) or self.at
        older = self.at is not None and self.at < self.cutoff
        self.records += older
        return older


class Waits:
    """Time the agent asked to wait, and the first thing that ended each wait. Waits of one message overlap, and count once."""

    def __init__(self):
        self.calls, self.ms = collections.Counter(), collections.Counter()
        self.causes, self.cause_ms = collections.Counter(), collections.Counter()
        self.open()

    def open(self):
        self.due, self.spent = None, {}

    def answered(self, tool, mid, text, ms):
        ms, self.spent[mid] = max(ms - self.spent.get(mid, 0.0), 0.0), max(ms, self.spent.get(mid, 0.0))
        self.calls[tool] += 1
        self.ms[tool] += ms
        if tool != 'Yield':
            return
        if 'something arrived' in text:
            self.due = ms
        else:
            self.ended(next((cause for words, cause in ANSWERS if words in text), 'another answer'), ms)

    def ended(self, cause, ms):
        self.causes[cause] += 1
        self.cause_ms[cause] += ms
        self.due = None

    def follows(self, record):
        """Reads what the harness put after a wait that something ended."""
        if self.due is None:
            return
        body, message = record.get('attachment'), record.get('message')
        content = message.get('content') if isinstance(message, dict) else None
        if isinstance(body, dict) and body.get('type') == 'queued_command':
            text = json.dumps(body, ensure_ascii=False)
        elif record.get('type') == 'user':
            text = content if isinstance(content, str) else ' '.join(
                str(block.get('text')) for block in content or [] if isinstance(block, dict) and block.get('type') == 'text')
        else:
            text = ''
        if not text and record.get('type') != 'assistant':
            return
        found = NOTICE.search(text) or MESSAGE.search(text)
        self.ended(found.group(1) if found else 'anything else', self.due)
