#!/usr/bin/env python3
"""Lists the clicks tg handles but never names, the ones the action wheel can only show as "Use" (HintExtras.Clicks, DV694, DV764).

For every live type of the world (docs/ai/specs/generated/types-index.tsv, the translation tracker) and every click the wheel offers
without a held item, it finds the class whose tg code handles that click (the nearest one that defines the click's proc, below the
generic definitions HintExtras.Generic leaves out). A handler is then:
- named by tg: its type or an ancestor names the click's key in add_context / add_item_context, or with the bare-hands element
  (that name may hold only in some states);
- named by the port: a row of src/Core/Tg/Infrastructure/HintNames.cs or HintNames.AltClicks.cs;
- not ported: tg's proc there is not translated, so the click is refused and not offered;
- unnamed: everything else, listed with name candidates read from tg's code: the verb or item action it calls, the tgui window
  it opens, the examine hint that names the click, the balloon alerts and chat lines it shows.

    python3 tools/hints/unnamed-clicks.py            # rewrite docs/ai/research/unnamed-clicks.md
    python3 tools/hints/unnamed-clicks.py --stdout   # print it instead

Held-item clicks (attackby, item_interaction, a tool's act) are not listed: tg names most of them with its tool elements, and they
depend on the item held.
"""

import collections
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
INDEX = os.path.join(ROOT, 'docs', 'ai', 'specs', 'generated', 'types-index.tsv')
HINT_NAMES = os.path.join(ROOT, 'src', 'Core', 'Tg', 'Infrastructure', 'HintNames.cs')
HINT_NAMES_ALT = os.path.join(ROOT, 'src', 'Core', 'Tg', 'Infrastructure', 'HintNames.AltClicks.cs')
OUT = os.path.join(ROOT, 'docs', 'ai', 'research', 'unnamed-clicks.md')


def find_tg():
    # tg's clone sits next to the repository; a worktree under .claude/worktrees/ is deeper, so look up the tree
    d = ROOT
    while True:
        cand = os.path.join(os.path.dirname(d), 'tgstation')
        if os.path.isdir(cand):
            return cand
        parent = os.path.dirname(d)
        if parent == d:
            sys.exit('tgstation clone not found next to the repository')
        d = parent


TG = find_tg()

# the wheel's clicks without a held item (HintExtras.Clicks): label, tg's screentip key, the procs that handle it
CHORDS = [
    ('Left click', 'LMB', ('attack_hand', 'interact', 'ui_interact')),
    ('Right click', 'RMB', ('attack_hand_secondary', 'attack_self_secondary')),
    ('Ctrl-click', 'Ctrl-LMB', ('click_ctrl', 'item_ctrl_click')),
    ('Alt-click', 'Alt-LMB', ('click_alt',)),
    ('Alt+right click', 'Alt-RMB', ('click_alt_secondary',)),
    ('Ctrl+Shift-click', 'Ctrl-Shift-LMB', ('click_ctrl_shift',)),
]
KEY_DEFINES = {
    'LMB': 'SCREENTIP_CONTEXT_LMB', 'RMB': 'SCREENTIP_CONTEXT_RMB', 'Ctrl-LMB': 'SCREENTIP_CONTEXT_CTRL_LMB',
    'Alt-LMB': 'SCREENTIP_CONTEXT_ALT_LMB', 'Alt-RMB': 'SCREENTIP_CONTEXT_ALT_RMB', 'Ctrl-Shift-LMB': 'SCREENTIP_CONTEXT_CTRL_SHIFT_LMB',
}
# words an examine hint uses for each click
HINT_WORDS = {
    'LMB': None, 'RMB': r'right[- ]?click', 'Ctrl-LMB': r'ctrl[- ]?click', 'Alt-LMB': r'alt[- ]?click',
    'Alt-RMB': r'(?:alt[- ]?right|right[- ]?alt)[- ]?click', 'Ctrl-Shift-LMB': r'ctrl[- ]?shift[- ]?click',
}
# HintExtras.Generic: a handler defined only there is what tg does for any such thing
GENERIC = {'/atom', '/atom/movable', '/obj', '/obj/item', '/obj/machinery', '/obj/structure', '/turf', '/mob', '/mob/living',
           '/mob/living/carbon', '/mob/living/carbon/human'}
ATOM_ROOTS = ('/obj/', '/mob/', '/turf/')


def read_index():
    types, procs = {}, collections.defaultdict(dict)
    with open(INDEX, encoding='utf-8') as f:
        for line in f:
            if line.startswith('#'):
                continue
            cols = line.rstrip('\n').split('\t')
            if cols[0] == 'type':
                types[cols[1]] = {'parent': cols[2], 'where': cols[3], 'state': cols[4], 'class': cols[5]}
            elif cols[0] == 'proc':
                procs[cols[1]][cols[2]] = {'where': cols[3], 'translated': cols[5] == 'yes', 'kind': cols[7]}
    return types, procs


_files = {}


def source(rel):
    if rel not in _files:
        try:
            with open(os.path.join(TG, rel), encoding='utf-8', errors='replace') as f:
                _files[rel] = f.read().split('\n')
        except OSError:
            _files[rel] = []
    return _files[rel]


def body(where):
    """The lines of the proc or type defined at file:line: the definition and every line indented deeper than it."""
    rel, _, num = where.rpartition(':')
    if not num.isdigit():
        return []  # a type with no definition of its own ("implied by a subtype's path")
    lines = source(rel)
    i = int(num) - 1
    if i < 0 or i >= len(lines):
        return []
    while i > 0 and lines[i][:1] in ('\t', ' ') and not re.match(r'\s*\w+\(', lines[i]):
        i -= 1  # a type's row points at its first var: the block starts at the path above it
    indent = len(lines[i]) - len(lines[i].lstrip('\t '))
    out = [lines[i]]
    for line in lines[i + 1:]:
        if line.strip() and len(line) - len(line.lstrip('\t ')) <= indent:
            break
        out.append(line)
    return out


def chain(path, types):
    while path in types:
        yield path
        path = types[path]['parent']


STRING = re.compile(r'"((?:[^"\\]|\\.)*)"')


def clean(text):
    """A DM string as a player reads it: embedded expressions shortened to [..], macros and spans dropped."""
    text = re.sub(r'\[[^\]]*\]', '[..]', text)
    text = re.sub(r'\\(?:the|The|a|an|improper|proper|n)\b ?', '', text)
    return text.strip()


def candidates(handler, proc, key, types, procs):
    """Name candidates for the click from tg's code: verbs, item actions, tgui windows, examine hints, feedback text."""
    found = []
    where = procs[handler][proc]['where']
    text = body(where)
    joined = '\n'.join(l for l in text if not l.strip().startswith('//'))
    # a verb (or any proc with set name) the handler calls, found up the chain
    for call in dict.fromkeys(re.findall(r'\b(\w+)\(', '\n'.join(text[1:]))):  # not the definition line itself
        for anc in chain(handler, types):
            if call in procs.get(anc, {}):
                verb = '\n'.join(body(procs[anc][call]['where']))
                name = re.search(r'set\s+name\s*=\s*"([^"]+)"', verb)
                if name:
                    found.append(f'verb "{name.group(1)}"')
                elif call not in ('parent', 'to_chat', 'balloon_alert', 'ui_interact', 'can_interact', 'add_fingerprint'):
                    found.append(f'calls `{call}`')
                break
    # the item action buttons the type has (its actions_types), by name
    for anc in chain(handler, types):
        block = '\n'.join(body(types[anc]['where']))
        acts = re.search(r'actions_types\s*=\s*list\(([^)]*)\)', block)
        if acts:
            for act in re.findall(r'(/datum/action/[\w/]+)', acts.group(1)):
                if act in types:
                    name = re.search(r'^\s*name\s*=\s*"([^"]+)"', '\n'.join(body(types[act]['where'])), re.M)
                    if name:
                        found.append(f'action "{name.group(1)}"')
            break
    # the tgui window it opens
    for window in re.findall(r'new\(\s*user\s*,\s*src\s*,\s*"(\w+)"', joined):
        found.append(f'window {window}')
    if proc in ('interact', 'ui_interact', 'attack_hand') and not any(c.startswith('window') for c in found):
        for anc in chain(handler, types):
            if 'ui_interact' in procs.get(anc, {}):
                for window in re.findall(r'new\(\s*user\s*,\s*src\s*,\s*"(\w+)"', '\n'.join(body(procs[anc]['ui_interact']['where']))):
                    found.append(f'window {window}')
                break
    # an examine hint of the handler's type that names this click
    if HINT_WORDS[key]:
        for anc in chain(handler, types):
            for exam in ('examine', 'examine_more'):
                if exam in procs.get(anc, {}):
                    for s in STRING.findall('\n'.join(body(procs[anc][exam]['where']))):
                        m = re.search(HINT_WORDS[key] + r'(?:"\)\])?\s*(?:on (?:it|[^,.]+?) )?to (.+)', s, re.I)
                        if m:
                            found.append(f'examine "{clean(m.group(1))}"')
            if any(c.startswith('examine') for c in found):
                break
    # what it tells the player
    for m in re.finditer(r'balloon_alert(?:_to_viewers)?\([^,]+,\s*"((?:[^"\\]|\\.)*)"', joined):
        found.append(f'alert "{clean(m.group(1))}"')
    for m in re.finditer(r'to_chat\([^,]+,\s*span_\w+\("((?:[^"\\]|\\.)*)"', joined):
        found.append(f'chat "{clean(m.group(1))}"')
    out = []
    for c in found:
        if c not in out:
            out.append(c)
    return out[:6]


EMPTY_HAND = re.compile(r'isnull\(\s*held_item\s*\)|!\s*held_item\b|held_item\s*==\s*null')


def indent_of(line):
    return len(line) - len(line.lstrip('\t '))


def hand_of(lines, at):
    """Whether tg's add_context line at index `at` names its key for an empty hand ('empty'), only with an item held ('held'),
    or with no test of the hand ('any'): read from the conditions around it and the early returns before it."""
    level = indent_of(lines[at])
    for j in range(at - 1, 0, -1):
        line = lines[j].strip()
        if not line or line.startswith('//'):
            continue
        ind = indent_of(lines[j])
        if ind < level:
            level = ind
            if line.startswith(('if', 'else if')) and 'held_item' in line:
                return 'empty' if EMPTY_HAND.search(line) else 'held'
            if line.startswith('else'):
                for k in range(j - 1, 0, -1):
                    if indent_of(lines[k]) == ind and lines[k].strip().startswith('if'):
                        if EMPTY_HAND.search(lines[k]):
                            return 'held'
                        break
        elif ind == level and line.startswith('if') and 'held_item' in line:
            # an early return at this level: `if(isnull(held_item)) ... return` leaves only a held item after it, `if(held_item) ...
            # return` only an empty hand; a test of what is held leaves either
            block = [line] + [l for l in lines[j + 1:at] if indent_of(l) > ind]
            if any('return' in l for l in block):
                if EMPTY_HAND.search(line):
                    return 'held'
                if re.match(r'if\s*\(\s*(?:held_item|!\s*isnull\(\s*held_item\s*\))\s*\)', line):
                    return 'empty'
    return 'any'


def named_by_tg(path, key, types, procs):
    """'empty' or 'any' where tg names the click with the hand empty, 'held' where only with an item held, None where never."""
    define = KEY_DEFINES[key]
    held = None
    for anc in chain(path, types):
        for proc in ('add_context', 'add_item_context'):
            if proc not in procs.get(anc, {}):
                continue
            lines = body(procs[anc][proc]['where'])
            for i, line in enumerate(lines):
                if define + ']' in line.replace(' ', '') or define + ']=' in line.replace(' ', ''):
                    hand = 'held' if proc == 'add_item_context' else hand_of(lines, i)
                    if hand != 'held':
                        return hand
                    held = 'held'
        if 'Initialize' in procs.get(anc, {}):
            init = '\n'.join(body(procs[anc]['Initialize']['where']))
            if 'contextual_screentip_bare_hands' in init:
                arg = {'LMB': 'lmb_text', 'RMB': 'rmb_text'}.get(key)
                if arg and arg in init:
                    return 'empty'
    return held


def port_names(types):
    by_class = {t['class']: p for p, t in types.items()}
    rows = set()
    with open(HINT_NAMES, encoding='utf-8') as f:
        for cls, proc in re.findall(r'\(typeof\((\w+)\),\s*"(\w+)"', f.read()):
            if cls in by_class:
                rows.add((by_class[cls], proc))
    with open(HINT_NAMES_ALT, encoding='utf-8') as f:  # its Alt<T>(...) rows name T's click_alt
        for cls in re.findall(r'\bAlt<(\w+)>\(', f.read()):
            if cls in by_class:
                rows.add((by_class[cls], 'click_alt'))
    return rows


def area(where):
    parts = where.split('/')
    return '/'.join(parts[1:3]) if len(parts) > 3 else parts[0]


def main():
    types, procs = read_index()
    ported_names = port_names(types)
    handlers = {}  # (handler path, proc) -> info
    for path, t in types.items():
        if t['state'] != 'live' or not path.startswith(ATOM_ROOTS):
            continue
        for label, key, chord_procs in CHORDS:
            for anc in chain(path, types):
                defined = [p for p in chord_procs if p in procs.get(anc, {})]
                if defined:
                    break
            else:
                continue
            if anc in GENERIC:
                continue
            for proc in defined:
                info = handlers.setdefault((anc, proc), {'label': label, 'key': key, 'live': set()})
                info['live'].add(path)
    groups = collections.defaultdict(list)
    for (handler, proc), info in sorted(handlers.items()):
        p = procs[handler][proc]
        if not p['translated']:
            status = 'not ported'
        elif (handler, proc) in ported_names:
            status = 'named by the port'
        else:
            hand = named_by_tg(handler, info['key'], types, procs)
            status = 'unnamed' if hand in (None, 'held') else 'named by tg'
            info['held'] = hand == 'held'
        groups[status].append((handler, proc, info, p['where']))

    out = ['# Unnamed clicks: the inventory', '',
           'Generated by `tools/hints/unnamed-clicks.py` from the translation tracker and tg\'s code; do not edit, rerun it. The clicks',
           'tg handles on live types without a held item that the action wheel offers (`HintExtras.Clicks`), by the class whose tg code',
           'handles them. "Unnamed" ones show on the wheel as "Use" with their chord until they get a name (`HintNames`, DV764).', '']
    total = sum(len(v) for v in groups.values())
    out.append(f'{total} handlers: ' + ', '.join(f'{len(groups[s])} {s}' for s in ('unnamed', 'named by tg', 'named by the port', 'not ported')) + '.')
    by_label = collections.Counter(info['label'] for _, _, info, _ in groups['unnamed'])
    out.append('Unnamed by click: ' + ', '.join(f'{label} {by_label[label]}' for label, _, _ in CHORDS) + '.')
    out += ['', 'Candidates come from the handler\'s tg code: `verb`/`action` the name of a verb or item action it uses, `window` the tgui',
            'interface it opens, `examine` the text after "to" in an examine hint naming the click, `alert`/`chat` what it tells the player,',
            '`calls` a proc it calls. "Named by tg" is a name tg\'s add_context gives the click with the hand empty, maybe only in some',
            'states; a name it gives only with an item in hand leaves the click unnamed here.', '']
    out += ['## Unnamed', '']
    by_area = collections.defaultdict(list)
    for row in groups['unnamed']:
        by_area[area(row[3])].append(row)
    for a in sorted(by_area):
        out += [f'### {a} ({len(by_area[a])})', '', '| Handler | Click | tg | Live types | Candidates |', '|---|---|---|---|---|']
        for handler, proc, info, where in by_area[a]:
            notes = ['tg names it only with an item in hand'] if info.get('held') else []
            cands = '; '.join(notes + candidates(handler, proc, info['key'], types, procs)).replace('|', '\\|') or '-'
            out.append(f'| `{handler}` | {info["label"]} (`{proc}`) | `{where}` | {len(info["live"])} | {cands} |')
        out.append('')
    for status in ('named by the port', 'named by tg', 'not ported'):
        out += [f'## {status.capitalize()} ({len(groups[status])})', '']
        out += [f'- `{h}` {info["label"]} (`{p}`, `{w}`)' for h, p, info, w in groups[status]]
        out.append('')
    text = '\n'.join(out)
    if '--stdout' in sys.argv:
        sys.stdout.write(text)
    else:
        with open(OUT, 'w', encoding='utf-8', newline='\n') as f:
            f.write(text)
        print(f'{OUT}: {total} handlers, ' + ', '.join(f'{len(groups[s])} {s}' for s in groups))


if __name__ == '__main__':
    main()
