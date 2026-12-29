"""Paired pitch audit. Uses local stems and a local FCPE model, no network."""
import csv, hashlib, sys
from pathlib import Path
import numpy as np
import onnxruntime as ort
import parselmouth as pm
from compare_versions import read

def midi(hz):
    return 69 + 12*np.log2(np.maximum(hz,1)/440)

def references(raw, size, model):
    # Compare at the nearest frame in each estimator.
    t=np.arange(size)*.016
    p=pm.Sound(raw,sampling_frequency=16000).to_pitch_ac(
        time_step=.016,pitch_floor=65,pitch_ceiling=1200,silence_threshold=.035)
    grid=np.clip(np.rint((t-p.xs()[0])/.016).astype(int),0,len(p.xs())-1)
    praat=midi(p.selected_array['frequency'][grid])
    sections=[]
    for j in range(0,len(raw),160000):
        clip=raw[max(0,j-8000):j+168000]
        f=model.run(None,{'audio':clip.reshape(1,-1)})[0].reshape(-1)
        sections.append(f[50 if j else 0:][:1000])
    fcpe=midi(np.concatenate(sections))
    return {'Praat':praat,'FCPE':fcpe[np.minimum(len(fcpe)-1,np.rint(t*100).astype(int))]}

def evaluate(a,b,ref):
    frames=np.arange(len(ref))*.016
    rows=[]
    for r in [a,b]:
        x=np.array(r['Contour'])/100
        m=(x>0)&(ref>0)
        p=r["Peak"]
        q=ref[(frames>=p['Start'])&(frames<p['End'])&(ref>0)]
        peak=float(np.median(q)) if q.size else None
        delta=abs(x-ref)
        rows.append([m.sum(), ((delta<=.50)&m).sum(), ((abs(delta-12)<.5)&m).sum(),
                     int(peak is not None and abs(peak-p['Key'])<=1), peak])
    m=(np.array(a['Contour'])>0)&(np.array(b['Contour'])>0)&(ref>0)
    common=[m.sum()]+[(abs(np.array(r['Contour'])[m]/100-ref[m])<=.50).sum() for r in [a,b]]
    return rows,common

def audit(old,new,listfile,folder,modelpath,output):
    opts=ort.SessionOptions()
    opts.intra_op_num_threads=4
    opts.add_session_config_entry("session.intra_op.allow_spinning","0")
    model=ort.InferenceSession(str(modelpath),opts,providers=['CPUExecutionProvider'])
    stats={'Praat':[],'FCPE':[]}
    out=[]
    if old.keys()!=new.keys():raise ValueError('Different libraries')
    for i,path in enumerate(listfile.read_text('utf-8-sig').splitlines()):
        src=Path(path)
        with src.open('rb') as f:
            key=hashlib.file_digest(f,'sha256').hexdigest().upper()
        a,b=old[key][1],new[key][1]
        if b['IsDuet']:continue  # Mixed vocals cannot validate which singer produced a note.
        clip=folder/f'{i:02d}.pcm'
        raw=np.fromfile(clip,'<f')
        assert len(raw)//256==len(a['Contour'])==len(b['Contour'])
        refs=references(raw,len(a['Contour']),model)
        row=[src.stem]
        for r in [a,b]:
            row.extend([r['Peak']['Label'],round(r['Peak']['Start'],3)])
        for name,y in refs.items():
            items,common=evaluate(a,b,y)
            stats[name].append(items[0][:-1]+items[1][:-1]+common)
            for r,detail in zip([a,b],items):
                row.append(round(abs(detail[-1]-r['Peak']['Key']),2) if detail[-1]!=None else '')
        out.append(row)
    with output.open('w',encoding='utf-8-sig',newline='') as f:
        w=csv.writer(f)
        w.writerow(['录音','原最高音','原起点(秒)','新最高音','新起点(秒)','Praat原偏差(半音)','Praat新偏差(半音)','FCPE原偏差(半音)','FCPE新偏差(半音)'])
        w.writerows(out)
    for label,data in stats.items():
        n,a,h,p,m,b,j,q,both,ca,cb=np.sum(data,axis=0)
        print(label,len(data),'joint (old, new)',n,m,'within 50 cents',a,a/n,b,b/m,
              'octave',h,h/n,j,j/m,'peaks',p,q,'common',both,ca,ca/both,cb,cb/both)
if __name__=='__main__':
    before,after,manifest,folder,modelpath,output=map(Path,sys.argv[1:])
    audit(read(before),read(after),manifest,folder,modelpath,output)
