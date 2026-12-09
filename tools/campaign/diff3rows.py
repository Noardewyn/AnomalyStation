# Resolve diff3 conflict hunks row by row: keep ours, drop what theirs removed from base, insert what theirs added
# (after its nearest kept neighbour). Flags hunks where a base row was changed on both sides.
import sys
from collections import Counter
def resolve(path, dry=False):
    L=open(path,encoding='utf-8').read().split('\n')
    out=[]; i=0; n=0; flags=[]
    while i<len(L):
        if not L[i].startswith('<<<<<<< '): out.append(L[i]); i+=1; continue
        n+=1; i+=1; O=[]; B=[]; T=[]
        while not L[i].startswith('||||||| '): O.append(L[i]); i+=1
        i+=1
        while L[i]!='=======': B.append(L[i]); i+=1
        i+=1
        while not L[i].startswith('>>>>>>> '): T.append(L[i]); i+=1
        i+=1
        Bc=Counter(B); Tc=Counter(T); Oc=Counter(O)
        rem=Bc-Tc; add=Tc-Bc; orem=Bc-Oc
        both=rem & orem
        if both and add: flags.append((n,list(both.elements())[:3],list(add.elements())[:3]))
        res=[]; remleft=rem.copy()
        for o in O:
            if remleft[o]>0: remleft[o]-=1; continue
            res.append(o)
        addleft=add.copy(); last=None
        for t in T:
            if addleft[t]>0:
                addleft[t]-=1
                pos = (len(res) if last is None and False else (res.index(last)+1 if last in res else 0))
                res.insert(pos,t); last=t
            elif t in res: last=t
        out.extend(res)
    if not dry: open(path,'w',encoding='utf-8').write('\n'.join(out))
    return n,flags
for p in sys.argv[1:]:
    n,flags=resolve(p)
    print(p,'hunks',n,'flagged',len(flags))
    for f in flags: print('  FLAG hunk',f[0],'\n    both-changed:',[x[:140] for x in f[1]],'\n    theirs added:',[x[:140] for x in f[2]])
