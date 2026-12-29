"""Select the test songs by name only. Never copy audio into the repository."""
from pathlib import Path
import random,sys,json,re
root=Path(sys.argv[1]); target=Path(sys.argv[2]); target.mkdir(exist_ok=True,parents=True)
files=sorted(root.rglob('*.mp3'))
groups={}
for path in files:
    title=re.sub(r'[(（].*?[)）]','', path.stem.split(' - ')[-1]).strip()
    groups.setdefault(title,[]).append(path)
live=[k for k,g in groups.items() if any('live' in p.stem.lower() for p in g)]
normal=[k for k in groups if k not in live]
r=random.Random(20261227)
held=set(r.sample(live, min(4,len(live)))+r.sample(normal,min(17,len(normal))))
for part,cond in [('dev',False),('test',True)]:
    group=[str(path) for k,paths in groups.items() if (k in held)==cond for path in paths]
    (target/f'{part}.txt').write_text('\n'.join(group),encoding='utf-8')
    print(part,len(group),sum('live' in it.lower() for it in group))
