#!/usr/bin/env python3
"""Resolve every conflict block of the given files additively.
--theirs-first: theirs before ours (CHANGELOG lines). Checklist rows "- [ ] Name" / "- [x] Name (gaps X)" that name the
same item on both sides become the ticked one (both sides' ticks kept, in ours' order)."""
import re, sys
args = sys.argv[1:]
theirs_first = '--theirs-first' in args
files = [a for a in args if not a.startswith('--')]
item = re.compile(r'^- \[( |x)\] (.+?)(?: \(gaps [^)]*\))?\s*$')
def merge(ours, theirs):
    oi = [item.match(l) for l in ours]; ti = [item.match(l) for l in theirs]
    if all(oi) and all(ti) and ours and theirs:
        ticked = {}
        for m, l in list(zip(ti, theirs)) + list(zip(oi, ours)):
            if m.group(1) == 'x': ticked[m.group(2)] = l
        out, seen = [], set()
        for m, l in list(zip(oi, ours)) + list(zip(ti, theirs)):
            name = m.group(2)
            if name in seen: continue
            seen.add(name); out.append(ticked.get(name, l))
        return out
    return (theirs + ours) if theirs_first else (ours + [l for l in theirs if l not in ours])
for f in files:
    lines = open(f, encoding='utf-8').read().split('\n')
    out, i, n = [], 0, 0
    while i < len(lines):
        if lines[i].startswith('<<<<<<< '):
            j = i + 1; ours = []
            while not lines[j].startswith('======='): ours.append(lines[j]); j += 1
            j += 1; theirs = []
            while not lines[j].startswith('>>>>>>> '): theirs.append(lines[j]); j += 1
            out += merge(ours, theirs); i = j + 1; n += 1
        else:
            out.append(lines[i]); i += 1
    open(f, 'w', encoding='utf-8').write('\n'.join(out))
    print(f, n, 'blocks')
