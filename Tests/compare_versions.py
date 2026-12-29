"""Compare local SingTune snapshots, matching exact recordings by content ID."""
from pathlib import Path
import csv, gzip, html, json, sqlite3, sys, math

def read(path):
    db = sqlite3.connect(path.resolve().as_uri() + '?mode=ro', uri=True)
    try:
        assert db.execute('pragma integrity_check').fetchone() == ('ok',)
        return {id: (Path(name).stem, json.loads(gzip.decompress(blob)))
                for id, name, blob in db.execute('select id,path,data from entries')}
    finally:
        db.close()

def rank(data, score):
    return 1 + sum(r['Score'] > score for _,r in data.values())

def clock(time):
    return f'{int(time)//60:02}:{time%60:05.2f}'

def alternate_ranks(rows, weights):
    # Fixed audio and the new scoring inputs, sensitivity to budgets only.
    scores=[]
    for row in rows:
        r=row[6]
        total=sum(m['Value']*w/m['Limit'] for m,w in zip(r['Metrics'],weights,strict=True))
        scores.append(max(math.floor(total+.5),r.get('SustainedMinimum') or 0))
    return [1+sum(k>s for k in scores) for s in scores]

def check_weights(a,b,legacy):
    # A different report revision must never conceal a change in the measured signal.
    ignore={'Version','Score','Grade','SustainedMinimum','Metrics','Findings'}
    measured=lambda r:{k:v for k,v in r.items() if k not in ignore}
    assert measured(a)==measured(b), 'Measured values changed'
    assert legacy['Version']==2 and legacy['Score'] is not None
    assert [m['Limit'] for m in legacy['Metrics']]==[30,20,10,10,20,10]
    total=0
    for original,previous,current in zip(legacy['Metrics'],a['Metrics'],b['Metrics'],strict=True):
        assert original['Name']==previous['Name']==current['Name']
        assert original['Limit']==current['Limit'] and previous['At']==current['At']
        expected=previous['Value'] / previous['Limit'] * original['Limit']
        assert abs(current['Value']-expected)<1e-9
        total+=expected
    load=sum(band['Seconds']*min(1,max(0,(band['Key']-62)/11)) for band in a['Bands'])
    floor=math.floor(100*load/a['Sung']*min(1,load/30)+.5)
    rounded=math.floor(total+.5)
    assert b['Score']==max(rounded,floor)
    assert b.get('SustainedMinimum')==(floor if floor>rounded else None)

def compare(old, new, legacy=None):
    if old.keys() != new.keys():
        raise ValueError('The two libraries must contain the same recordings')
    if legacy is not None and legacy.keys()!=new.keys():
        raise ValueError('The 1.1 library must contain the same recordings')
    rows = []
    for id, (name, b) in new.items():
        a = old[id][1]
        artist, _, title = name.partition(' - ')
        if (a['Version'],b['Version']) not in [(1,2),(2,3),(3,4)] or None in (a['Score'],b['Score']):
            raise ValueError(f'Expected two consecutive scored revisions for {name}')
        first=None
        if b['Version']==4:
            if legacy is None:
                raise ValueError('Pass the 1.1 library as the fourth argument')
            original=legacy[id][1]
            check_weights(a,b,original)
            first=(rank(legacy,original['Score']),original['Score'])
        r0, r1 = rank(old, a['Score']), rank(new, b['Score'])
        diff = {q['Name']:q['Value']-p['Value'] for p,q in zip(a['Metrics'],b['Metrics'],strict=True)}
        major = max(diff,key=lambda k:abs(diff[k]))
        rows.append((r1, -b['Score'], r0, title, artist, a, b, diff, major, first))
    return sorted(rows, key=lambda x:x[:5])

def make(rows, dest):
    dest.mkdir(exist_ok=True, parents=True)
    body = []
    out = []
    esc = html.escape
    version=rows[0][6]['Version']
    updated=version>=3
    reweighted=version==4
    stem=f'ranking-v{version}' if updated else 'ranking'
    if version==3:
        high=alternate_ranks(rows,[24,16,10,22,20,8])
        wide=alternate_ranks(rows,[18,10,8,34,24,6])
    for idx,(rank1,_,rank0,title,artist,a,b,diff,major,first) in enumerate(rows):
        up = rank0-rank1
        delta = b['Score']-a['Score']
        p,q = a['Peak'], b['Peak']
        entry = {'新版排名':rank1,'原排名':rank0,'名次上升':up,'歌曲':title,'歌手':artist,'评分声部':b['Scope'],
                 '原分':a['Score'],'新版分':b['Score'],'分数变化':delta,'原最高音':p['Label'],'新版最高音':q['Label'],
                 '原峰值起点(秒)':round(p['Start'],3),'新版峰值起点(秒)':round(q['Start'],3)}
        for key,label in [('High','F4及以上(秒)'),('Ratio','高音占比(%)'),('Longest','最长连续高音(秒)'),('Sung','有效演唱(秒)')]:
            for prefix,r in [('原',a),('新版',b)]:
                entry[prefix+label]=round(r[key]*(100 if key=='Ratio' else 1),2)
        entry.update({'变化最大分项':major, **{k+'分差':round(v,2) for k,v in diff.items()},'新版可信度':b['Quality']})
        if reweighted:
            entry.update({'1.1 排名':first[0],'1.1 得分':first[1]})
        elif updated:
            lo,hi=min(high[idx],wide[idx],rank1),max(high[idx],wide[idx],rank1)
            entry.update({'偏重高音时名次':high[idx],'偏重跨度时名次':wide[idx],'名次波动':hi-lo})
        if updated:
            entry.update({'新版音域':b['Range'],'原长句(秒)':round(a['Phrase90'],2),'新长句发声(秒)':round(b['Phrase90'],2),
                          '原大跳/分钟':round(a['Leaps'],2),'新大跳/分钟':round(b['Leaps'],2)})
            for m,n in zip(a['Metrics'],b['Metrics']):
                entry[m['Name']+'旧分']=round(m['Value'],2)
                entry[m['Name']+'新分']=round(n['Value'],2)
        out.append(entry)
        def change(x,arrow=False):
            s = ('↑' if x>0 else '↓')+str(abs(x)) if arrow else f'{x:+d}'
            return f'<span class="{"up" if x>0 else "down"}">{s}</span>' if x else '<span class="muted">—</span>'
        def pair(x,y):
            return f'<small>{x}</small> → <b>{y}</b>'
        flag = '<em>对唱男声</em>' if b['IsDuet'] else ''
        info = (f"最高音起点 {clock(p['Start'])} → {clock(q['Start'])}　·　有效演唱 {a['Sung']:.1f} → {b['Sung']:.1f} 秒"
                f"　·　最长连续高音 {a['Longest']:.1f} → {b['Longest']:.1f} 秒　·　{b['Quality']}")
        detail = ''.join(f'<div>{esc(k)}<br><strong>{v:+.1f}</strong></div>' for k,v in diff.items())
        if updated:
            detail=''.join(f'<div>{m["Name"]}<br><strong>{n["Value"]-m["Value"]:+.1f}</strong><br><small>{m["Value"]:.1f} / {m["Limit"]} → {n["Value"]:.1f} / {n["Limit"]}</small></div>' for m,n in zip(a['Metrics'],b['Metrics']))
        if reweighted:
            info=(f"1.1 第 {first[0]} 名 · {first[1]} 分　→　1.2 第 {rank0} 名 · {a['Score']} 分　→　1.3 第 {rank1} 名 · {b['Score']} 分"
                  f"<br>最高音 {q['Label']} · {clock(q['Start'])}　·　连续高音最长 {b['Longest']:.1f} 秒　·　{b['Quality']}　·　下方为 1.2 → 1.3 分项变化及得分 / 上限")
            tail=f'第 {first[0]} 名 · {first[1]} 分'
            col9=f"{b['Ratio']:.1%}"
        elif updated:
            info+=f"　·　原长句 {a['Phrase90']:.1f} 秒，新长句发声 {b['Phrase90']:.1f} 秒<br>偏重高音时第 {high[idx]} 名　·　默认第 {rank1} 名　·　偏重跨度时第 {wide[idx]} 名　·　下方数字为分项变化和新旧得分 / 上限"
            tail=f'{lo}–{hi}' if lo!=hi else str(lo)
            col9=pair(format(a['Leaps'],'.1f'),format(b['Leaps'],'.1f'))
        else:
            tail=f'{esc(major)} {diff[major]:+.1f}'
            col9=pair(format(a['Ratio'],'.1%'),format(b['Ratio'],'.1%'))
        body.append(f'''<tbody data-rank="{rank1}" data-old="{rank0}" data-up="{up}" data-delta="{delta}" data-high="{b['High']:.3f}" data-change="{int(p['Key']!=q['Key'])}" data-duet="{int(b['IsDuet'])}" data-spread="{hi-lo if version==3 else 0}">
<tr><td class="rank">{rank1}</td><td>{rank0}</td><td>{change(up, True)}</td>
<td class="song"><button type="button" aria-expanded="false">{esc(title)} {flag}<small>{esc(artist)}</small></button></td>
<td>{pair(a['Score'],b['Score'])}</td><td>{change(delta)}</td><td>{b['Range'] if updated else pair(p['Label'],q['Label'])}</td>
<td>{format(b['High'],'.1f') if updated else pair(format(a['High'],'.1f'),format(b['High'],'.1f'))}</td>
<td>{col9}</td>
<td class="major">{tail}</td></tr>
<tr hidden><td colspan="10" class="detail">{info}<div class="parts">{detail}</div></td></tr></tbody>''')
    with (dest/(stem+'.csv')).open('w',encoding='utf-8-sig',newline='') as f:
        w = csv.DictWriter(f,fieldnames=out[0].keys())
        w.writeheader()
        w.writerows(out)
    template=Path(__file__).with_name('comparison.template.html').read_text('utf8')
    options={
        'VERSION':('1.0 → 1.1','1.1 → 1.2'),
        'STEM':('ranking',stem),
        'REPORT':('validation-v2.md','validation-v3.md'),
        'LEFT':('按对唱男声计分<b>@@DUET@@',f'排名上升<b>{sum(r[0]<r[2] for r in rows)}'),
        'RIGHT':('最高音发生变化<b>@@PEAK@@',f'排名下降<b>{sum(r[0]>r[2] for r in rows)}'),
        'FILTER':('<option value="change">最高音变化</option>','<option value="moved">名次变化</option><option value="spread">权重波动 ≥ 10 名</option>'),
        'SORT':('','<option value="gain">加分最多</option><option value="spread">对权重最敏感</option>'),
        'COL7':('最高音','新版音域'),
        'COL9':('高音占比','大跳 / 分钟'),
        'COL10':('变化最大分项','三套权重名次'),
        'NOTE':('点击歌名可查看峰值时间，在 SingTune 中回听。','新版仅计稳定的大跳，长句只计发声时间。末列显示偏重高音、默认、偏重跨度三套权重下的最好和最末名次，点击歌名展开。')
    }
    settings={k:choices[int(updated)] for k,choices in options.items()}
    if reweighted:
        settings.update(VERSION='1.2 → 1.3',REPORT='validation-v4.md',COL9='高音占比',COL10='1.1 排名与得分',
                        FILTER='<option value="moved">名次变化</option>',SORT='<option value="gain">加分最多</option>',
                        NOTE='1.3 使用 1.1 的权重与 1.2 的测量方法。升降以 1.2 为基准，末列列出 1.1 的实际记录。')
    settings.update(LASTSTAT='分差达到 10 分',COL8='F4 及以上 / 秒',EXPAND='点击歌名展开六项分差')
    settings['FILTER']+='<option value="large">分差 ≥ 10</option>'
    for key,value in settings.items():
        template=template.replace('@@'+key+'@@',value)
    stats=[len(rows),sum(t[6]['IsDuet'] for t in rows),sum(t[6]['Peak']['Key']!=t[5]['Peak']['Key'] for t in rows),sum(abs(t[6]['Score']-t[5]['Score'])>=10 for t in rows)]
    for title,value in zip(['TOTAL','DUET','PEAK','LARGE'],stats):
        template=template.replace('@@'+title+'@@',str(value))
    (dest/(stem+'.html')).write_text(template.replace('@@ROWS@@','\n'.join(body)),encoding='utf8')
    print('rows, duets, peak changes, score changes >= 10',stats)

if __name__=='__main__':
    a,b,dest,*legacy = map(Path,sys.argv[1:])
    make(compare(read(a),read(b),read(legacy[0]) if legacy else None), dest)
