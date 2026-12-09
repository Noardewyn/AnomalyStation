# usage: cklrows.py <commit>: the train's PORT-CHECKLIST with only <commit>'s changed "- [" rows applied (counts left to the refresh)
import subprocess, sys, difflib
c=sys.argv[1]; f='docs/ai/PORT-CHECKLIST.md'
g=lambda r: subprocess.run(['git','show',f'{r}:{f}'],capture_output=True,text=True).stdout.split('\n')
head,pick,base=g(sys.argv[2] if len(sys.argv)>2 else 'HEAD'),g(c),g(c+'^')
out=head[:]; n=0; miss=[]
for tag,i1,i2,j1,j2 in difflib.SequenceMatcher(a=base,b=pick,autojunk=False).get_opcodes():
    if tag=='equal': continue
    olds=[l for l in base[i1:i2] if l.startswith(('- [','| '))]; news=[l for l in pick[j1:j2] if l.startswith(('- [','| '))]
    for o,nw in zip(olds,news):
        if o.startswith('- [') and o in out: out[out.index(o)]=nw; n+=1
        elif o.startswith('- ['): miss.append(o[:100])
print('rows applied',n); [print('NOT FOUND:',m) for m in miss]
open(f,'w').write('\n'.join(out))
