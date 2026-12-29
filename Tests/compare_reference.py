"""Offline external sanity check. No queries or uploads of local track names."""
import csv, json, sys
from pathlib import Path
from statistics import mean
root=Path(sys.argv[1])
lookup={('五月天','倔强'):'mayday-jue-jiang',('五月天','我不愿让你一个人'):'mayday-wo-bu-yuan-rang-ni-yi-ge-ren',
('五月天','如果我们不曾相遇'):'mayday-ru-guo-wo-men-bu-ceng-xiang-yu',('五月天','温柔'):'mayday-wen-rou',
('五月天','突然好想你'):'mayday-tu-ran-hao-xiang-ni',('周杰伦','七里香'):'jay-chou-qi-li-xiang',
('周杰伦','稻香'):'jay-chou-dao-xiang',('周杰伦','花海'):'jay-chou-hua-hai',('周杰伦','蒲公英的约定'):'jay-chou-pu-gong-ying-de-yue-ding',
('李克勤','红日'):'li-ke-qin-hong-ri',('王力宏','唯一'):'leehom-wang-wei-yi'}
refs={v['url'].rstrip('/').split('/')[-1]:v for v in csv.DictReader(open(sys.argv[2],encoding='utf-8-sig'))}
def key(label):
    return 12*(int(label[-1])+1)+'C C# D D# E F F# G G# A A# B'.split().index(label[:-1].replace('♯','#'))
matches=[]
for group in ('dev','test'):
    rows=json.loads((root/group/'summary.json').read_text('utf-8'))
    for song in rows:
        r=refs.get(lookup.get(tuple(song['title'].split(' - ',1))))
        if not r:continue
        print(group,song['title'],song['Score'],song['Peak']['Label'],r['highest_note'],r['difficulty'],r['url'],
              round(song['Peak']['Start'],1),r['highest_note_at_seconds'],song['Q25'],song['Q75'],r['most_used_low'],r['most_used_high'])
        matches.append(dict(group=group,name=song['title'],score=song['Score'],peak=song['Peak']['Key'],reference=key(r['highest_note']),
          external=['Easy','Medium','Hard'].index(r['difficulty']),metrics=[m['Value'] for m in song['Metrics']]))
def compare(rows,detail=True,near=False):
    pairs=[(a,b) for a in rows for b in rows if a['external']>b['external']]
    if near:pairs=[(a,b) for a,b in pairs if abs(a['peak']-b['peak'])<=1]
    if detail:print('N',len(rows),'within semitone',sum(abs(d['peak']-d['reference'])<=1 for d in rows),'eligible pairs',len(pairs),'near',near)
    if not pairs:return
    def agreement(fn):
        return mean(1. if fn(a)>fn(b) else .5 if fn(a)==fn(b) else 0. for a,b in pairs)
    values=[agreement(fn) for fn in [lambda a:a['score'],lambda a:a['peak'],
        lambda a:int(sum(a['metrics'])-a['metrics'][0]+.5),lambda a:int(sum(a['metrics'])-a['metrics'][1]+.5)]]
    if detail:print('score/peak/without load/without density',*[round(v,4) for v in values])
    return values
compare([v for v in matches if v['group']=='dev'])
compare([v for v in matches if v['group']=='test'])
compare(matches)
compare(matches,near=True)
for group in ('dev','all'):
    rows=[v for v in matches if group=='all' or v['group']==group]
    for drop in rows:
        result=compare([v for v in rows if v!=drop],False)
        if result:print(group,'exclude',drop['name'],*[round(v,4) for v in result])
