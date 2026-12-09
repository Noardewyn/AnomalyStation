# List PORT-CHECKLIST lines whose first 45 characters repeat (union doubles after a pick).
from collections import defaultdict
L=open('docs/ai/PORT-CHECKLIST.md').read().split('\n'); d=defaultdict(list)
for i,l in enumerate(L,1):
    if len(l)>30 and not l.startswith('|---'): d[l[:45]].append(i)
for k,v in d.items():
    if len(v)>1: print(v,k)
