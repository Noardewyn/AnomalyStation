# Resolve leftovers.md conflicts: the status table takes the "done" side of each row; the results paragraphs are both kept.
import re,sys
p='docs/ai/specs/leftovers.md'; s=open(p).read()
def res(m):
    a,b=m.group(1),m.group(2)
    al,bl=a.splitlines(),b.splitlines()
    if al and al[0].startswith('| LO') and len(al)==len(bl):
        return '\n'.join(x if '**done**' in x else y for x,y in zip(al,bl))+'\n'
    return a.rstrip('\n')+'\n'+('' if b.startswith('\n') else '\n')+b
s,n=re.subn(r'<<<<<<< HEAD\n(.*?)=======\n(.*?)>>>>>>> [^\n]*\n',res,s,flags=re.S)
open(p,'w').write(s); print('blocks',n)
