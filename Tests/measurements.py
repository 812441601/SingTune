"""Save non-audio summary metrics only, with no file locations or pitch sequences."""
import csv, json, sys
from pathlib import Path

root=Path(sys.argv[1])
with Path(sys.argv[2]).open('w',encoding='utf-8-sig',newline='') as stream:
    writer=csv.writer(stream)
    writer.writerow(['分组','序号','录音','时长（秒）','参考分','提示','最低音','最高音','高点时间（秒）',
                     '有效演唱（秒）','F4及以上（秒）','F4及以上占比','最长连续高音（秒）',
                     '高音负担','高音密度','最高音分','低音与跨度','旋律变化','长句负担',
                     '与Praat共同有声帧数','共同有声帧音高一致率','高点处与Praat差异（半音）',
                     '共同有声帧F4及以上占比差异（百分点）'])
    for folder,label in [('dev','开发'),('test','检验')]:
        rows=json.loads((root/folder/'summary.json').read_text('utf-8'))
        estimates={row['id']:row for row in json.loads((root/folder/'agreement.json').read_text('utf-8'))}
        for song in rows:
            match=estimates[song['i']]
            peak=song['Peak'] or {}
            bottom=song['Bottom'] or {}
            name=song['title']
            if name.startswith(('=','+','-','@')):name="'"+name
            writer.writerow([label,song['i'],name,round(song['Duration'],1),song['Score'],song['Quality'],
                             bottom.get('Label'),peak.get('Label'),round(peak['Start'],2) if peak else None,
                             round(song['Sung'],1),round(song['High'],1),f"{song['Ratio']:.1%}",round(song['Longest'],1),
                             *([round(m['Value'],2) for m in song['Metrics']] or ['']*6),match['joint'],
                             f"{match['close']/match['joint']:.2%}" if match['joint'] else None,match['peak_error'],
                             round(match['ratio_delta'],2) if match['ratio_delta'] is not None else None])
