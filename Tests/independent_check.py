"""Cross-check locally extracted vocal audio with Praat. This is not manual annotation."""
from pathlib import Path
import json,sys
import numpy as np
import parselmouth as pm

root=Path(sys.argv[1])
rows=json.loads((root/'summary.json').read_text('utf-8'))
stats=[]
for row in rows:
    stem=root/f"{row['i']:02d}"
    raw=np.fromfile(stem.with_suffix('.pcm'),'<f')
    curve=np.fromfile(stem.with_suffix('.curve'),'<i2')/100
    clip=np.arange(len(curve))*.016
    # Use all available frames, not just examples that passed a quality test.
    p=pm.Sound(raw,sampling_frequency=16000).to_pitch_ac(time_step=.016,pitch_floor=65,pitch_ceiling=1200,silence_threshold=.035)
    times=p.xs()
    f=p.selected_array['frequency']
    reference=f[np.clip(np.rint((clip-times[0])/.016).astype(int),0,len(f)-1)]
    joint=(curve>0)&(reference>0)
    notes=69+12*np.log2(np.maximum(reference,1)/440)
    delta=abs(notes-curve)
    peak=row['Peak']
    mask=(clip>=peak['Start'])&(clip<peak['End'])&(reference>0) if peak else np.zeros(len(clip),bool)
    peak_error=round(abs(float(np.median(notes[mask]))-peak['Key']),2) if np.any(mask) else None
    ratio_delta=100*abs(float((notes[joint]>=64.5).mean())-float((curve[joint]>=64.5).mean())) if joint.any() else None
    stats.append(dict(id=row['i'],live='live' in row['title'].lower(),joint=int(joint.sum()),emitted=int((curve>0).sum()),
             reference=int((reference>0).sum()),close=int(np.count_nonzero(joint&(delta<=.5))),
             octave=int(np.count_nonzero(joint&(abs(delta-12)<.5))),peak_error=peak_error,ratio_delta=ratio_delta))
(root/'agreement.json').write_text(json.dumps(stats))
for tag,subset in [('all',stats),('live',[v for v in stats if v['live']]),('other',[v for v in stats if not v['live']])]:
    sums={k:sum(v[k] for v in subset) for k in ['joint','emitted','reference','close','octave']}
    print(tag,len(subset),sums,'agree',round(sums['close']/sums['joint'],4),'peak agreement',sum(v['peak_error']!=None and v['peak_error']<=1 for v in subset))
    print('  median abs. F4+ share delta (joint frames, percentage points)',round(float(np.median([v['ratio_delta'] for v in subset if v['ratio_delta'] is not None])),2))
print('peak error',[(v['id'],v['peak_error']) for v in stats])
