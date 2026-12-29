"""Compare 1.4 (Revision 5) vs vocology-calibrated (Revision 6) on the same recordings."""
from pathlib import Path
import csv, html, sys
from compare_versions import clock, rank, read

def verify(a, b):
    assert (a['Version'], b['Version']) == (5, 6), (a['Version'], b['Version'])
    assert a['Score'] is not None and b['Score'] is not None
    # Pitch tracking, voice selection, and peak/bottom detection must stay identical.
    invariant = ('Duration', 'IsDuet', 'UsedSeparator', 'PartnerTime', 'OverlapTime',
                 'SecondTime', 'InstrumentTime', 'RepairedTime', 'ConflictTime',
                 'Sung', 'Peak', 'Bottom', 'Q25', 'Q75', 'High', 'Longest', 'LongestAt',
                 'Bands', 'Contour', 'Quality', 'Warning')
    for k in invariant:
        assert a.get(k) == b.get(k), f'Invariant {k} changed'
    assert [m['Limit'] for m in a['Metrics']] == [30, 20, 10, 10, 18, 8, 4]
    assert [m['Limit'] for m in b['Metrics']] == [26, 18, 10, 12, 12, 10, 12]
    assert sum(m['Limit'] for m in b['Metrics']) == 100
    assert all(0 <= m['Value'] <= m['Limit'] + 1e-9 for m in b['Metrics'])
    return sum(m['Value'] for m in a['Metrics']), sum(m['Value'] for m in b['Metrics'])

def sign(x, arrow=False):
    if not x: return '<span class="muted">—</span>'
    text = ('↑' if x > 0 else '↓') + str(abs(x)) if arrow else f'{x:+d}'
    return f'<span class="{"up" if x > 0 else "down"}">{text}</span>'

def make(old, new, folder):
    if not old or old.keys() != new.keys():
        raise ValueError('Expected two matching libraries')
    folder.mkdir(exist_ok=True, parents=True)
    rows = []
    body = []
    for key, (song, b) in sorted(new.items(), key=lambda item: (-item[1][1]['Score'], item[1][0])):
        a = old[key][1]
        old_sum, new_sum = verify(a, b)
        prev, now = rank(old, a['Score']), rank(new, b['Score'])
        artist, _, title = song.partition(' - ')
        delta = b['Score'] - a['Score']
        up = prev - now
        old_m = {m['Name']: m['Value'] for m in a['Metrics']}
        new_m = {m['Name']: m['Value'] for m in b['Metrics']}
        old_high = old_m['高音负担'] + old_m['高音密度'] + old_m['最高音']
        new_high = new_m['高音负担'] + new_m['高音密度'] + new_m['最高音']
        diffs = {m['Name']: new_m[m['Name']] - old_m[m['Name']] for m in b['Metrics']}
        major = max(diffs, key=lambda k: abs(diffs[k]))
        d = b.get('Diction') or {}
        chest = b.get('ChestHighShare')
        soft = b.get('SoftPassaggioShare')
        d4_plus = sum(band['Seconds'] for band in b['Bands'] if band['Key'] >= 62)
        entry = {
            '新版排名': now, '原排名': prev, '名次上升': up,
            '歌曲': title, '歌手': artist, '评分声部': b['Scope'],
            '原分(1.4)': a['Score'], '新版分': b['Score'], '分数变化': delta,
            '最高音': b['Peak']['Label'], '最低音': b['Bottom']['Label'], '音域': b['Range'],
            'F4及以上(秒)': round(b['High'], 2),
            'D4及以上占比(%)': round(100 * d4_plus / max(0.01, b['Sung']), 1),
            '高音强闭合(%)': round(100 * chest, 1) if chest is not None else '',
            '换声弱混(%)': round(100 * soft, 1) if soft is not None else '',
            '跨换声大跳/分': round(b.get('PassaggioLeaps', 0), 2),
            '总大跳/分': round(b['Leaps'], 2),
            '长句0.25s(秒)': round(b['Phrase90'], 2),
            '原长句0.4s(秒)': round(a['Phrase90'], 2),
            '最快音节/秒': round(d['Rate'], 2) if d else '',
            '高音连续咬字(字/秒)': round(d.get('HighDictionRate', 0), 2) if d else '',
            '高音咬字加分(3)': round(d.get('HighPoints', 0), 2) if d else '',
            '旧高音三项(60)': round(old_high, 2), '新高音三项(54)': round(new_high, 2),
            '变化最大分项': major,
            '原七项未取整': round(old_sum, 2), '新七项未取整': round(new_sum, 2),
            '持续高音最低分': b.get('SustainedMinimum') or '',
            '可信度': b['Quality'],
        }
        for m, n in zip(a['Metrics'], b['Metrics'], strict=True):
            entry[f"{m['Name']}旧({m['Limit']})"] = round(m['Value'], 2)
            entry[f"{n['Name']}新({n['Limit']})"] = round(n['Value'], 2)
            entry[f"{n['Name']}差"] = round(n['Value'] - m['Value'], 2)
        rows.append(entry)

        detail = ''.join(
            f'<div>{html.escape(n["Name"])}<br><strong>{n["Value"]-m["Value"]:+.1f}</strong>'
            f'<br><small>{m["Value"]:.1f}/{m["Limit"]} → {n["Value"]:.1f}/{n["Limit"]}</small></div>'
            for m, n in zip(a['Metrics'], b['Metrics'], strict=True)
        )
        chest_txt = f' · 换声弱混 {soft:.0%}' if soft is not None and soft >= 0.35 else (f' · 高音强闭合 {chest:.0%}' if chest is not None else '')
        hd_txt = f' · 高音连续咬字 {d.get("HighDictionRate",0):.1f} 字/秒 ({d.get("HighPoints",0):.2f}/3)' if d.get('HighPoints', 0) > 0 else ''
        explanation = (
            f'音域 {b["Range"]} · 最高音 {b["Peak"]["Label"]} ({clock(b["Peak"]["Start"])}) · '
            f'F4+ {b["High"]:.1f}s / D4+ {100*d4_plus/max(0.01,b["Sung"]):.0f}%{chest_txt}{hd_txt}'
            f'<br>1.4 合计 {old_sum:.2f} → 新版合计 {new_sum:.2f} 分'
        )
        if b.get('SustainedMinimum'):
            explanation += f'（触发持续高音保底 {b["SustainedMinimum"]}）'
        flag = '<em>对唱男声</em>' if b['IsDuet'] else ''
        body.append(
            f'<tbody data-rank="{now}" data-old="{prev}" data-up="{up}" data-delta="{delta}" '
            f'data-high="{b["High"]:.3f}" data-duet="{int(b["IsDuet"])}" data-spread="{abs(up)}">'
            f'<tr><td class="rank">{now}</td><td>{prev}</td><td>{sign(up, True)}</td>'
            f'<td class="song"><button type="button" aria-expanded="false">{html.escape(title)} {flag}'
            f'<small>{html.escape(artist)}</small></button></td>'
            f'<td><small>{a["Score"]}</small> → <b>{b["Score"]}</b></td><td>{sign(delta)}</td>'
            f'<td>{b["Range"]}</td><td>{b["High"]:.1f}</td>'
            f'<td>{new_high:.1f} / 54</td><td class="major">{html.escape(major)} {diffs[major]:+.1f}</td></tr>'
            f'<tr hidden><td colspan="10" class="detail">{explanation}<div class="parts" style="grid-template-columns:repeat(7,1fr)">{detail}</div></td></tr></tbody>'
        )

    with (folder / 'ranking-v6.csv').open('w', encoding='utf-8-sig', newline='') as f:
        w = csv.DictWriter(f, fieldnames=rows[0].keys())
        w.writeheader()
        w.writerows(rows)

    page = Path(__file__).with_name('comparison.template.html').read_text('utf8')
    moved = sum(r['名次上升'] != 0 for r in rows)
    values = dict(
        VERSION='1.4 → 声乐校准版 (Rev 6)',
        STEM='ranking-v6',
        REPORT='validation-v5.md',
        TOTAL=len(rows),
        LEFT=f'排名上升<b>{sum(r["名次上升"] > 0 for r in rows)}',
        RIGHT=f'排名下降<b>{sum(r["名次上升"] < 0 for r in rows)}',
        LASTSTAT='名次发生变化',
        LARGE=moved,
        FILTER='<option value="moved">名次变化</option><option value="large">分差 ≥ 10</option><option value="spread">名次波动 ≥ 10</option>',
        SORT='<option value="gain">加分最多</option><option value="spread">名次波动最大</option>',
        COL7='主唱音域',
        COL8='F4+ / 秒',
        COL9='新高音三项',
        COL10='变化最大分项',
        EXPAND='点击歌名展开七项明细',
        ROWS='\n'.join(body),
        NOTE='新权重：高音 54（负担 26 / 密度 18 / 最高音 10，含 D4/D♯4/E4 换声浸泡与换声弱混 U 型控制曲线）、低音与跨度 12（跨度 7 / 低音 5）、音区加权旋律变化 12、0.25s 气口与高音耗气长句 10、吐字与节奏 12（含独立 3 分换声/高音区连续吐字）。',
    )
    for k, v in values.items():
        page = page.replace('@@' + k + '@@', str(v))
    assert '@@' not in page
    (folder / 'ranking-v6.html').write_text(page, encoding='utf8')
    print(f'{len(rows)} matched recordings verified. Moved: {moved}, Up: {sum(r["名次上升"]>0 for r in rows)}, Down: {sum(r["名次上升"]<0 for r in rows)}, Same: {sum(r["名次上升"]==0 for r in rows)}')

if __name__ == '__main__':
    a, b, out = map(Path, sys.argv[1:])
    make(read(a), read(b), out)
