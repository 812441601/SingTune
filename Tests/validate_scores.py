"""Compare the 1.1 and 1.2 batches. No audio, pitch contour or file path in exports.
Read a previous onkey.fm comparison from the committed CSV to repeat without
the original capture folder. The degree of agreement is not human accuracy.
"""
import csv, json, math, sys
from pathlib import Path
from statistics import mean, correlation
from collections import defaultdict

root=Path(sys.argv[1])
output=Path(sys.argv[2])
metadata={c['title']:c for c in json.loads((root/'cohort.json').read_text('utf8'))}
assert len(metadata)==len(json.loads((root/'cohort.json').read_text('utf8')))
level={'Easy':0,'Medium':1,'Hard':2}

def batches(folder):
    rows={}
    for path in sorted((root/folder).glob("*.json")):
        d=json.loads(path.read_text("utf8"))
        name=d['title']
        assert name not in rows and name in metadata
        rows[name]=d['report']
    return rows

def ok(a,b):
    return a['Score'] is not None and b['Score'] is not None and a['IsDuet']==b['IsDuet']

def pairs(names,rank):
    return [(u,v) for u in names for v in names if rank(u)>rank(v)]

def summary(tag,names,rank,versions,detail=False):
    each=pairs(names,rank)
    if not each:return
    print(tag,len(names),'songs',len(each),'pairs')
    for data in versions:
        def points(x,y):
            a,b=data[x]['Score'],data[y]['Score']
            if a is None or b is None:return .5
            return 1 if a>b else 0 if a<b else .5
        scores=[points(x,y) for x,y in each]
        print(' wins, ties, %',scores.count(1),scores.count(.5),round(mean(scores)*100,2))
        if detail:
            by_artist=defaultdict(list)
            for x,y in each:
                key=tuple(sorted([metadata[t]['artist'] for t in [x,y]]))
                by_artist[key].append(points(x,y))
            print(' balanced by artist pair',len(by_artist),round(mean(map(mean,by_artist.values()))*100,2))
            for artist in sorted({metadata[x]['artist'] for x in names}):
                vals=[points(x,y) for x,y in each if artist not in (metadata[x]['artist'],metadata[y]['artist'])]
                if vals:print('  drop',artist,len(vals),round(100*mean(vals),2))

metric_names=['高音负担','高音密度','最高音','低音与跨度','旋律变化','长句负担']
def previous(path):
    rows={}
    with path.open(encoding="utf-8-sig",newline='') as f:
        for r in csv.DictReader(f):
            row=dict(Score=int(r['旧分']) if r['旧分'] else None,IsDuet=r['旧判对唱']=='是')
            if r.get('旧高音负担'):
                row['Metrics']=[dict(Name=n,Value=float(r['旧'+n])) for n in metric_names]
            rows[r['录音']]=row
    return rows

a=previous(Path(sys.argv[3])) if len(sys.argv)>3 else batches('captured')
if len(sys.argv)>4:
    for name,row in previous(Path(sys.argv[4])).items():
        if name in a:
            assert all(a[name][k]==v for k,v in row.items()), 'Conflicting 1.1 comparison values'
        else:
            a[name]=row
b=batches('run')
if (root/'forum').is_dir():
    b.update(batches('forum'))
labeled=[k for k,c in metadata.items() if c['ref']]
assert all(k in a and k in b for k in labeled)
assert not {metadata[k]['artist'] for k in labeled if metadata[k]['group']=='train'} & {metadata[k]['artist'] for k in labeled if metadata[k]['group']=='holdout'}
rating=lambda k:level[metadata[k]['ref']['difficulty']]
for groups in [('train',),('holdout',),('target',),('train','holdout'),('train','holdout','target')]:
    all_rows=[k for k in labeled if metadata[k]['group'] in groups]
    common=[k for k in all_rows if ok(a[k],b[k])]
    summary(groups,common,rating,[a,b],groups==('holdout',))
    if groups==('holdout',):
        for lo,hi in [(0,1),(1,2),(0,2)]:
            summary(('holdout',lo,hi),[k for k in common if rating(k) in (lo,hi)],rating,[a,b])
    if groups in [('holdout',),('train','holdout')]:
        summary((groups,'Han characters in artist or title'),
                [k for k in common if any('\u4e00'<=ch<='\u9fff' for ch in k)],rating,[a,b])
    if groups==('train',):
        comparison=pairs(common,rating)
        def correct(fn):
            return round(100*mean(1 if fn(i)>fn(j) else .5 if fn(i)==fn(j) else 0 for i,j in comparison),2)
        if 'Metrics' in a[common[0]]:
            for basis in (a,b):
                print('load-density correlation',correlation(*[[basis[i]['Metrics'][k]['Value'] for i in common] for k in (0,1)]))
            for k,m in enumerate(a[common[0]]['Metrics']):
                print('without',m['Name'],correct(lambda i:math.floor(.5+sum(
                    x['Value'] for n,x in enumerate(a[i]['Metrics']) if n!=k))))
        for weights in [(30,20,10,10,20,10),(24,16,10,22,20,8),(22,14,9,26,22,7),
                        (20,12,8,30,24,6),(18,10,8,34,24,6),(14,8,8,40,24,6),(10,5,5,50,24,6)]:
            def weighted(i):
                return math.floor(.5+sum(m['Value']*w/m['Limit'] for m,w in zip(b[i]['Metrics'],weights,strict=True)))
            print('budget sensitivity',weights,correct(weighted))
    if groups==('train','holdout'):
        summary("Missing treated as ties, include role changes",all_rows,rating,[a,b])
        summary("Only same scope, exclude five uncertain display/edition matches",
                [k for k in common if k not in ('Maroon 5&Wiz Khalifa - Payphone','will.i.am&Justin Bieber - That Power',
                 'Beyond - 海阔天空','Mark Ronson,Bruno Mars - Uptown Funk','陈奕迅 - K歌之王粤语')],rating,[a,b])

# Fan tiers are an independent source of opinions. Do not combine with onkey tags.
# https://m.hupu.com/bbs/53916870.html  (T0 -> 4, T4 -> 0, main tier only)
jay={"发如雪":4,"搁浅":4,"不能说的秘密":3,"花海":3,"七里香":2,"给我一首歌的时间":2,"蒲公英的约定":1,"我不配":1,"彩虹":1,"烟花易冷":1,"红尘客栈":1,"甜甜的":1,"安静":1,"东风破":0,"稻香":0,"青花瓷":0,"听妈妈的话":0}
matches={'周杰伦 - '+s:r for s,r in jay.items()}
if all(k in b and k in a for k in matches):
    summary('Forum, including scope changes',matches,matches.get,[a,b])
    summary('Forum, matched scope',[k for k in matches if ok(a[k],b[k])],matches.get,[a,b])
    with output.with_name('forum-v3.csv').open('w',encoding='utf-8-sig',newline='') as f:
        w=csv.writer(f)
        w.writerow(['录音','旧分','新分','旧判对唱','新判对唱','同口径可比','论坛主档','参考页面'])
        for k,value in matches.items():
            w.writerow([k,a[k]['Score'],b[k]['Score'],'是' if a[k]['IsDuet'] else '否','是' if b[k]['IsDuet'] else '否',
                '是' if ok(a[k],b[k]) else '否',f'T{4-value}','https://m.hupu.com/bbs/53916870.html'])

with output.open('w',encoding='utf-8-sig',newline='') as f:
    w=csv.writer(f)
    w.writerow(['组别','录音','歌手组','旧分','新分','旧判对唱','新判对唱','同口径可比','外部分档','匹配来源 CC BY 4.0']+
               [prefix+n for prefix in ['旧','新'] for n in metric_names])
    for k in labeled:
        c=metadata[k]
        yes=lambda x:'是' if x else '否'
        values=[]
        for report in [a[k],b[k]]:
            metrics={m['Name']:float(m['Value']) for m in report.get('Metrics',[])}
            values.extend(metrics.get(n) for n in metric_names)
        w.writerow([{'train':'开发','holdout':'独立检验','target':'原曲库'}[c['group']],k,c['artist'],
                    a[k]['Score'],b[k]['Score'],yes(a[k]['IsDuet']),yes(b[k]['IsDuet']),yes(ok(a[k],b[k])),
                    c['ref']['difficulty'],c['ref']['url']]+values)
