#!/usr/bin/env python3
"""Recount the leftovers plan against the code (run from a checkout's root): the inventory (docs/ai/specs/leftovers-inventory.tsv)
drops the items whose Dm.Deferred site, live-partial.txt row or not-translated.md row is gone, and takes in the new ones
(Dm.Deferred sites, live-partial rows, not-translated.md rows of sections 259 and later), classed by the milestone their register
row names; what it cannot class is listed for a person to class by hand. Then leftovers.md's section 2 counts and section 4's
group tables are generated again. Review the diff before committing: the classing is by keywords."""
import re,json,subprocess,collections,sys
INV='docs/ai/specs/leftovers-inventory.tsv'; PLAN='docs/ai/specs/leftovers.md'
raw=open(INV,encoding='utf-8').read().split('\n')
head=[l for l in raw if l.startswith('#')]; rows=[l.split('\t') for l in raw if l and not l.startswith('#')]
NCOL=len(rows[0])
# current registers
out=subprocess.run(['grep','-rnoE',r'Dm\.Deferred\("[^"]+", "[^"]{0,250}','src/Core/Tg','--include=*.cs'],capture_output=True,text=True).stdout
dm={}
for line in out.splitlines():
    f,ln,rest=line.split(':',2)
    if '/Generated/' in f: continue
    w,why=rest[len('Dm.Deferred("'):].split('", "',1)
    dm.setdefault(w,(f+':'+ln,why))
lptext=open('docs/ai/specs/live-partial.txt',encoding='utf-8').read()
ntl=open('docs/ai/specs/not-translated.md',encoding='utf-8').read(); nt=ntl
TOK=r'[\w./-]+\.dm(?::[\d-]+)?'
def site_of(toks):
    for t in toks:
        for c in (t,'code/'+t):
            if c in dm: return c
            for w in dm:
                if w.endswith('/'+t) or w==t: return w
    return None
kept=[];gone=[]
for r in rows:
    src,where,cls=r[0],r[2],r[3]
    if cls=='X': alive=True
    elif src=='Dm.Deferred': alive= where in dm
    elif src.startswith('live-partial'):
        t=where.split(); alive=bool(re.search(r'^\S*'+re.escape(t[0])+r'\S*\s+'+re.escape(t[-1])+r'\b',lptext,re.M))
    elif src.startswith('not-translated'):
        toks=re.findall(TOK,where)
        if cls=='A' and 'fat_sucker' in where: alive=True
        elif cls=='SITE': alive= bool(site_of(toks or [where.strip('` ')]))
        elif toks: alive=any(t in nt for t in toks)
        else: alive=(where.strip() in nt) if where.strip() else True
    else: alive=True
    (kept if alive else gone).append(r)
# new items
invtext='\n'.join('\t'.join(r) for r in kept)
def newrow(src,idx,where,cls,owner,theme,note,port):
    r=[src,idx,where,cls,owner,theme,note,port,'']; return r[:NCOL]+['']*(NCOL-len(r))
TODO="?: to classify (new since the last recount)"
def dmclass(w,why):
    if w.startswith('inert guard'): return ('X',"the inert guard's dynamic Deferred (D132, DV27): a mechanism")
    return ('B',TODO)
added=[]
for w,(port,why) in dm.items():
    if w in invtext: continue
    c,o=dmclass(w,why); added.append(newrow('Dm.Deferred','',w,c,o,'','new since the plan: '+why[:120],port))
for l in lptext.split('\n'):
    if not l.strip() or l.startswith('#'): continue
    k=' '.join(l.split()[:2])
    if k in invtext: continue
    added.append(newrow('live-partial','',k,'B','4: antag: blob (the minions, B5)','','new since the plan: '+' '.join(l.split()[2:])[:120],'src/Core/Tg/Generated/LivePartial'))
def ntclass(sec,cell,what,ms):
    m=(ms+' '+what).lower(); toks=re.findall(TOK,cell)
    if site_of(toks): return ('SITE','the register row of a current Dm.Deferred site')
    for k,o in [('achievement','2: interface: achievements'),('heretic','4: antag: heretic'),('personalit','3: personalities'),
                ('quirk','3: quirks'),('persistence','3: round: persistence between rounds'),('trophies','3: round: persistence between rounds'),
                ('wizard','4: antag: wizard'),('blob','4: antag: blob'),("stat panel","2: tg's stat panel"),
                ('keybinding',"2: interface: tg's keybinding datums"),('pathfinding maps',"2: admin: the path debugger's path maps"),
                ('away mission','3: offstation: the away missions'),('ctf','4: the CTF minigame')]:
        if k in m and not re.search(r'\bnone\b|\bnever\b',ms.lower()): return ('B',o)
    if re.search(r'\bnone\b|\bnever\b|\btgs\b|computer id|icon filters|^c:|\bc: ',ms.lower()): return ('C','a seam, BYOND-only or never: '+ms[:80])
    if 'vv' in m: return ('B','2: admin VV')
    return ('B',TODO)
sec=None
for l in ntl.split('\n'):
    mm=re.match(r'## (\d+)\. ',l)
    if mm: sec=int(mm.group(1)); hdr=True; continue
    if not(sec and sec>=259 and l.startswith('| ') and not l.startswith('| ---')): continue
    if hdr: hdr=False; continue
    c=[x.strip() for x in l.strip().strip('|').split('|')]
    toks=re.findall(TOK,c[0])
    if (toks and any(t in invtext for t in toks)) or c[0][:80] in invtext: continue
    cl,o=ntclass(sec,c[0],c[1] if len(c)>1 else '',c[3] if len(c)>3 else '')
    if cl=='D': continue
    added.append(newrow('not-translated s%d'%sec,'',c[0][:80],cl,o,'','new since the plan: '+(c[1] if len(c)>1 else '')[:120],c[4] if len(c)>4 else ''))
final=kept+added
open(INV,'w',encoding='utf-8').write('\n'.join(head+['\t'.join(r) for r in final])+'\n')
# section 2's table
cnt=collections.defaultdict(collections.Counter)
for r in final:
    s=r[0]; k='dm' if s=='Dm.Deferred' else 'lp' if s.startswith('live-partial') else 'nt' if s.startswith('not-translated') else 'inert'
    cnt[k][r[3]]+=1
CL=['A','B','C','D','SITE','X']; names={'dm':'`Dm.Deferred` sites','lp':'`live-partial.txt` rows','nt':'`not-translated.md` rows','inert':"inert types of PORT-CHECKLIST rows, D356's items"}
tot=collections.Counter(); lines=[]
for k in ['dm','lp','nt','inert']:
    v=cnt[k]; tot+=v; lines.append('| '+names[k]+' | '+' | '.join(str(v[x]) for x in CL)+' | '+str(sum(v.values()))+' |')
lines.append('| All | '+' | '.join(str(tot[x]) for x in CL)+' | '+str(sum(tot.values()))+' |')
p=open(PLAN,encoding='utf-8').read()
a=p.index('| `Dm.Deferred` sites |'); b=p.index('\n\n',a); p=p[:a]+'\n'.join(lines)+p[b:]
# section 4's tables
def grp(r):
    m=re.match(r'\s*(\d)(?:/\d)?: (.*)',r[4]); return (m.group(1),m.group(2)) if m and r[3]=='B' else (None,None)
B=collections.defaultdict(list)
for r in final:
    g,o=grp(r)
    if g: B[g].append((o,r))
def ex(rs):
    w=[]
    for r in rs:
        x=r[2][:40]
        if x not in w: w.append(x)
    return '; '.join(w[:4])+(' ...' if len(w)>4 else '')
def table(g,old_systems):
    rs=B[g]; buckets=collections.OrderedDict((s,[]) for s in old_systems); rest=[]
    for o,r in rs:
        s=max([s for s in old_systems if o==s or o.startswith(s+' (') or o.startswith(s+';') or o.startswith(s+',')],key=len,default=None)
        if s is None:
            s=re.sub(r' \(.*','',o).strip()
            buckets.setdefault(s,[])
        buckets[s].append(r)
    out=[]; one=[]
    for s,v in sorted(buckets.items(),key=lambda kv:-len(kv[1])):
        if len(v)>=2: out.append('| %s | %d | %s |'%(s,len(v),ex(v)))
        else: one+=v
    by=collections.OrderedDict()
    for r in one:
        w=re.split(r'[:; (]',re.sub(r'^\s*\d(?:/\d)?: ','',r[4]).strip(),maxsplit=1)[0] or 'other'
        w='antag' if w.startswith('antag') else w
        w='other' if w in ('the','a','an') else w
        by.setdefault(w,[]).append(r)
    left=[]
    for w,v in sorted(by.items(),key=lambda kv:-len(kv[1])):
        if len(v)>=3 and w!='other': out.append('| %s: one item each | %d | %s |'%(w,len(v),ex(v)))
        else: left+=v
    if left: out.append('| one item each | %d | %s |'%(len(left),ex(left)))
    return out,len(rs)
for g in ['2','3','4']:
    h=re.search(r'### Group %s: [^\n]*\((\d+) items[^)\n]*\)'%g,p)
    t0=p.index('| System | Items | Examples |',h.end()); t1=p.index('\n\n',t0)
    old=[l.split('|')[1].strip() for l in p[t0:t1].split('\n')[2:] if l.startswith('|')]
    old=[s for s in old if s!='one item each']
    body,n=table(g,old)
    p=p[:t0]+'| System | Items | Examples |\n|---|---|---|\n'+'\n'.join(body)+p[t1:]
    p=p[:h.start(1)]+str(n)+p[h.end(1):]
open(PLAN,'w',encoding='utf-8').write(p)
print('kept',len(kept),'gone',len(gone),'added',len(added)); print(lines[-1])
if 0: print(collections.Counter((r[3],r[4].split(':')[0] if r[3]=='B' else '') for r in added))
todo=[r for r in final if r[4]==TODO]
if todo:
    print(len(todo),'new items to classify by hand (class and owner columns of the inventory):')
    for r in todo: print('  ',r[0],'|',r[2][:90],'|',r[6][:90])
