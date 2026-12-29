"""Reproduce the 2026-12 local sample selection without transferring audio.
Arguments: scratch folder with reference.csv, source directory, 1.1 snapshot.
Manual inclusions and exclusions apply only to this evaluation collection.
"""
import sys,csv,re,json,sqlite3,unicodedata,collections
from pathlib import Path
from opencc import OpenCC
oc=OpenCC('t2s')
root=Path(sys.argv[1])
source=Path(sys.argv[2])
with sqlite3.connect(Path(sys.argv[3]).resolve().as_uri()+'?mode=ro',uri=True) as db:
    v2={Path(row[0]) for row in db.execute('select path from entries')}
ys=[p for p in source.rglob('*') if p.is_file() and p.suffix.lower() in ['.flac','.wav','.mp3']]
with (root/'reference.csv').open(encoding='utf-8-sig') as f:
    ref=list(csv.DictReader(f))
def clean(s):return re.sub(r'[\W_]+','',oc.convert(unicodedata.normalize('NFKC',s)).casefold())
def pairs(s):
 v=re.sub(r'^\d\d ', '',s).split(' - ',1)
 return tuple(v) if len(v)==2 else ('',s)
men=set(s.casefold() for s in "周杰伦|陈奕迅|五月天|伍佰 And China Blue|李克勤|古巨基|王力宏|小虎队|张国荣|张学友|张敬轩|张杰|方大同|林宥嘉|林俊杰|林志炫|梁汉文|洪卓立|罗大佑|至上励合|苏打绿|萧敬腾|许嵩|谭咏麟|郑中基|陈势安|陈小春|陈百强|飞轮海|黎明|吴克群|刘德华|周传雄|周柏豪|李荣浩|王杰|庞龙|Air Supply|Asher Book|Backstreet Boys|Beyond|Bruno Mars|Chris Medina|Coldplay|Colton Dixon|Darin Zanyar|Eagles|Jesse Mccartney|John Barrowman|Justin Bieber|MIKA|Mark Ronson,Bruno Mars|Maroon 5|Michael Jackson|Michael Jackson&Justin Bieber|Nick Jonas|OneRepublic|Owl City|Tank|The Buggles|Westlife|Wiz Khalifa&Charlie Puth|Yellow Tricycle|Maroon 5&Wiz Khalifa|will.i.am&Justin Bieber|Far East Movement&Justin Bieber".split('|'))
def name(p):
 if p.stem=='林宥嘉-想自由':return ('林宥嘉','想自由')
 return pairs(p.stem)
male=[p for p in ys if name(p)[0].casefold() in men]

def norm_title(t):
 t=re.sub(r'^(?:02\.|[0-9]+ - )','',t)
 t=re.sub(r'\(电影.*?\)|\.mp3$|粤语$','',t)
 return clean(t)
def ma(p):return (clean(name(p)[0]),norm_title(name(p)[1]))
def keys(r):
 a=r['artist']
 t=re.sub(r'\s*\([^\)]*\)\s*$','',r['title'])
 for s in [a,*re.split(r'[()]',a)]:
  if s: yield clean(s),norm_title(t)
idx=collections.defaultdict(list)
for r in ref:
 for k in set(keys(r)):idx[k].append(r)
orig={ma(f) for f in v2}
exclude=['All I Want For Christmas Is You','Moves Like Jagger','The Saltwater Room','雨的印记','Slave 2 The Rhythm','Lollipop','Video Killed The Radio Star']
group={}
for p in sorted(male,key=lambda p:({'.flac':0,'.wav':1,'.mp3':2}[p.suffix.lower()],str(p))):
 if name(p)[1] in exclude or 'live)' in p.stem.lower() or ma(p) in orig:continue
 group.setdefault(ma(p),p)

alias={'Maroon 5&Wiz Khalifa - Payphone':'maroon-5-payphone','will.i.am&Justin Bieber - That Power':'will-i-am-thatpower','Mark Ronson,Bruno Mars - Uptown Funk':'mark-ronson-ft-bruno-mars-uptown-funk','梁汉文 - 七友':'edmond-leung-qi-you','李荣浩 - 喜剧之王':'ronghao-li-xi-ju-zhi-wang','伍佰 And China Blue - 挪威的森林':'wu-bai-nuo-wei-de-sen-lin','Beyond - 海阔天空':'beyond-hai-kuo-tian-kong','郑中基 - 无赖':'ronald-cheng-wu-lai','陈小春 - 独家记忆':'jordan-chan-du-jia-ji-yi'}
for k,p in group.items():
 if p.stem in alias: idx[k]=[r for r in ref if r['url'].split('/')[-2]==alias[p.stem]]
def artist(f):
 a=name(f)[0]
 if 'Justin Bieber' in a:return 'justinbieber'
 if 'Bruno Mars' in a:return 'brunomars'
 if 'Maroon 5' in a:return 'maroon5'
 return clean(a)
def held(f):
 return artist(f) in {'陈奕迅','michaeljackson','brunomars','苏打绿','beyond','ronghaoli','李荣浩'}
def groupType(f):
 if f in v2:return 'target'
 if not idx[ma(f)]:return 'stress'
 return 'holdout' if held(f) else 'train'
candidates=[p for k,p in group.items() if k not in {(a,b.replace("live","")) for a,b in orig}]
matched=[f for f in candidates if idx[ma(f)]]
work=sorted(candidates,key=lambda f:({'train':0,'holdout':2,'stress':3}[groupType(f)],str(f)))+sorted(v2,key=str)

assert all(len(idx[ma(p)])<=1 for p in work), 'Ambiguous title. Inspect the revised reference table.'
titles=[dict(title=p.stem,artist=artist(p),group=groupType(p),ref=idx[ma(p)][0] if idx[ma(p)] else None) for p in work]
repeat=[p for p in work if groupType(p)!='stress' or p.stem in [
    '周杰伦 - 发如雪','至上励合 - Darling','周杰伦 - 我不配','周杰伦 - 搁浅',
    '周杰伦 - 红尘客栈','周杰伦 - 给我一首歌的时间']]
for out,paths in [('list.txt',work),('repeat.txt',repeat)]:
    (root/out).write_text('\n'.join(map(str,paths)),'utf8')
(root/'cohort.json').write_text(json.dumps(titles,ensure_ascii=False),'utf8')
print(len(ys),'files,',len(male),'potential male leads,',collections.Counter(groupType(p) for p in work))
