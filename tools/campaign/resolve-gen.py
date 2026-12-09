#!/usr/bin/env python3
"""--intersect FILE: each conflict block keeps the lines both sides keep (removals on both sides win); a one-line vs one-line
block keeps ours. --sorted-union FILE: each block becomes the sorted union of both sides (tsv rows keyed by path)."""
import sys
mode, files = sys.argv[1], sys.argv[2:]
for f in files:
    lines = open(f, encoding='utf-8').read().split('\n')
    out, i, n = [], 0, 0
    while i < len(lines):
        if lines[i].startswith('<<<<<<< '):
            j = i + 1; ours = []
            while not lines[j].startswith('======='): ours.append(lines[j]); j += 1
            j += 1; theirs = []
            while not lines[j].startswith('>>>>>>> '): theirs.append(lines[j]); j += 1
            if mode == '--intersect':
                if len(ours) == 1 and len(theirs) == 1: out += ours
                else: out += [l for l in ours if l in theirs]
            else:
                out += sorted(set(ours) | set(theirs))
            i = j + 1; n += 1
        else:
            out.append(lines[i]); i += 1
    open(f, 'w', encoding='utf-8').write('\n'.join(out)); print(f, n)
