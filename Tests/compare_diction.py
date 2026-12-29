"""Verify the 1.3 → 1.4 change against the same recordings and export a local comparison."""
from pathlib import Path
import csv, html, math, sys
from compare_versions import clock, rank, read

def verify(a,b):
    assert (a['Version'],b['Version'])==(4,5)
    assert a['Score'] is not None and b['Score'] is not None
    skip={'Version','Diction','Score','Grade','SustainedMinimum','Metrics','Findings'}
    measured=lambda r:{k:v for k,v in r.items() if k not in skip}
    assert measured(a)==measured(b), 'Pitch, melody, phrase or voice selection changed'
    assert [m['Limit'] for m in b['Metrics']]==[30,20,10,10,18,8,4]
    total=0
    for m,n in zip(a['Metrics'],b['Metrics'][:6],strict=True):
        expected=m['Value']*n['Limit']/m['Limit']
        assert m['Name']==n['Name'] and m['At']==n['At'] and abs(expected-n['Value'])<1e-9
        total+=expected
    flow=b.get('Diction')
    added=b['Metrics'][6]['Value']
    if flow:
        assert 0<=flow['Start']<=b['Duration']-3+1e-6
        assert b['Metrics'][6]['At']==flow['Start']
        pieces=[flow[key+'Points'] for key in ('Speed','Run','Rhythm','Breath')]
        assert all(0<=x<=limit+1e-9 for x,limit in zip(pieces,(1.6,1,.8,.6)))
        assert abs(added-sum(pieces))<1e-9 and abs(added-flow['Points'])<1e-9
    else:
        assert added==0
    burden=sum(e['Seconds']*min(1,max(0,(e['Key']-62)/11)) for e in a['Bands'])
    minimum=math.floor(100*burden/a['Sung']*min(1,burden/30)+.5)
    rounded=math.floor(total+added+.5)
    assert b['Score']==max(minimum,rounded) and b.get('SustainedMinimum')==(minimum if minimum>rounded else None)
    return total,added

def sign(x,arrow=False):
    if not x:return '<span class="muted">—</span>'
    text=('↑' if x>0 else '↓')+str(abs(x)) if arrow else f'{x:+d}'
    return f'<span class="{"up" if x>0 else "down"}">{text}</span>'

def make(old,new,folder):
    if not old or old.keys()!=new.keys(): raise ValueError('Expected two matching libraries')
    folder.mkdir(exist_ok=True,parents=True)
    rows=[];body=[]
    for key,(song,b) in sorted(new.items(),key=lambda item:(-item[1][1]['Score'],item[1][0])):
        a=old[key][1]
        subtotal,points=verify(a,b)
        prev,now=rank(old,a['Score']),rank(new,b['Score'])
        artist,_,title=song.partition(' - ')
        d=b.get('Diction') or {}
        speed=d.get('Rate',0)
        length=d.get('FastRun',0)
        first=clock(d['Start']) if d else '—'
        long_at=clock(d['RunStart']) if length else '—'
        parts=[('最快吐字','Speed',1.6),('连续快段','Run',1),('节奏变化','Rhythm',.8),('换气余量','Breath',.6)]
        ratio=lambda key:round(100*d[key],2) if d.get(key) is not None else ''
        delta=b['Score']-a['Score']
        up=prev-now
        result={'新版排名':now,'原排名':prev,'名次上升':up,'歌曲':title,'歌手':artist,'评分声部':b['Scope'],
                '原分':a['Score'],'新版分':b['Score'],'分数变化':delta,'吐字与节奏(4)':round(points,3),
                '最密3秒估计音节/秒':round(speed,2) if d else '','最密起点':first,'连续快段(秒)':round(length,2),
                '最长快段起点':long_at,'间隔差(%)':ratio('IntervalChange') if length else '',
                '跨拍比例(%)':ratio('Offbeat'),'少停顿窗口(%)':ratio('TightShare'),
                **{name+'得分':round(d[tag+'Points'],3) if d else '' for name,tag,_ in parts},
                '原六项未取整':round(sum(m['Value'] for m in a['Metrics']),3),'调权后六项未取整':round(subtotal,3),
                '七项合计':round(subtotal+points,3),'持续高音最低分':b['SustainedMinimum'] or '',
                '最高音':b['Peak']['Label'],'F4及以上(秒)':round(b['High'],2),'可信度':b['Quality']}
        for m,n in zip(a['Metrics'],b['Metrics'][:6]):
            result[m['Name']+'旧分']=round(m['Value'],3)
            result[n['Name']+'新分']=round(n['Value'],3)
        rows.append(result)
        detail=''.join(f'<div>{name}<br><strong>{d[tag+"Points"]:.2f}</strong> / {limit}</div>' for name,tag,limit in parts) if d else ''
        for m,n in zip(a['Metrics'][4:],b['Metrics'][4:6]):
            detail+=f'<div>{m["Name"]}<br><strong>{m["Value"]:.1f} → {n["Value"]:.1f}</strong></div>'
        explanation=(f'最密 3 秒从 {first} 开始　·　最长快段从 {long_at} 开始　·　最高音 {b["Peak"]["Label"]}　·　F4 及以上 {b["High"]:.1f} 秒'
                     f'<br>原六项调整后 {subtotal:.2f} 分　＋　吐字与节奏 {points:.2f} 分　→　综合 {b["Score"]} 分')
        if b['SustainedMinimum']:explanation+='（触发持续高音最低分）'
        if not d:explanation+='　·　音节证据不足'
        flag='<em>对唱男声</em>' if b['IsDuet'] else ''
        body.append(f'''<tbody data-rank="{now}" data-old="{prev}" data-up="{up}" data-delta="{delta}" data-high="{b["High"]}" data-duet="{int(b["IsDuet"])}" data-flow="{-points}" data-rate="{-speed}" data-run="{-length}" data-fast="{int(speed>=5)}">
<tr><td class="rank">{now}</td><td>{prev}</td><td>{sign(up,True)}</td><td class="song"><button type="button" aria-expanded="false">{html.escape(title)} {flag}<small>{html.escape(artist)}</small></button></td>
<td><small>{a["Score"]}</small> → <b>{b["Score"]}</b></td><td>{sign(delta)}</td><td class="rank">{format(points,'.2f') if d else '—'}</td><td>{format(speed,'.1f') if d else '—'}</td><td>{format(length,'.1f') if length else '—'}</td><td>{first}</td></tr>
<tr hidden><td colspan="10" class="detail">{explanation}<div class="parts">{detail}</div></td></tr></tbody>''')
    with (folder/'ranking-v5.csv').open('w',encoding='utf-8-sig',newline='') as f:
        w=csv.DictWriter(f,fieldnames=rows[0].keys())
        w.writeheader();w.writerows(rows)
    page=Path(__file__).with_name('comparison.template.html').read_text('utf8')
    values=dict(VERSION='1.3 → 1.4',STEM='ranking-v5',REPORT='validation-v5.md',TOTAL=len(rows),
        LEFT=f'排名上升<b>{sum(r["名次上升"]>0 for r in rows)}',RIGHT=f'排名下降<b>{sum(r["名次上升"]<0 for r in rows)}',
        LASTSTAT='最快达到 5 音节/秒',LARGE=sum((r['最密3秒估计音节/秒'] or 0)>=5 for r in rows),
        FILTER='<option value="moved">名次变化</option><option value="fast">最快 ≥ 5 音节/秒</option>',
        SORT='<option value="flow">吐字与节奏得分最高</option><option value="rate">吐字最快</option><option value="run">快段最长</option><option value="gain">加分最多</option>',
        COL7='吐字与节奏 / 4',COL8='最快音节 / 秒',COL9='最长快段 / 秒',COL10='最密起点',
        EXPAND='点击歌名查看分项和回听时间',ROWS='\n'.join(body),
        NOTE='1.4 从旋律和长句各调出 2 分。新项估算最密 3 秒的音节、连续快段、节奏与换气余量。可在应用中回听。')
    for k,v in values.items():page=page.replace('@@'+k+'@@',str(v))
    assert '@@' not in page
    (folder/'ranking-v5.html').write_text(page,encoding='utf8')
    print(len(rows),'matched recordings, verified old metrics, new components and total scores')

if __name__=='__main__':
    a,b,out=map(Path,sys.argv[1:])
    make(read(a),read(b),out)
