"""Optional conversion for the Sucial CC BY-NC-SA 4.0 model.
Requires a local Music-Source-Separation-Training checkout on PYTHONPATH, its
dependencies, PyTorch and ONNX. Pass a folder containing the original weights
and configuration as chorus.ckpt and chorus.yaml. Does not ship in the app.
See docs/models.md and Models/LICENSE-Duet.txt.
"""
import sys, hashlib
from pathlib import Path
root=Path(sys.argv[1])
with (root/'chorus.ckpt').open('rb') as source:
    if hashlib.file_digest(source,'sha256').hexdigest().upper()!='123C00786BDBC6BD462DDDB35CD21FD6AE99AB8319F93F63A8ABC1012E593D94':
        raise ValueError('Unexpected source checkpoint')
import torch, numpy as np, yaml
from models.bs_roformer import bs_roformer
BSRoformer=bs_roformer.BSRoformer
cfg=yaml.safe_load((root/'chorus.yaml').read_text().replace('!!python/tuple',''))['model']
for k,v in cfg.items():
    if isinstance(v,list):cfg[k]=tuple(v)
model=BSRoformer(**cfg)
s=torch.load(root/'chorus.ckpt',map_location='cpu',weights_only=True)
model.load_state_dict(s)
import onnx
model.eval()
frames=400
class Duet(torch.nn.Module):
    def __init__(self,m):
        super().__init__()
        self.bands=m.band_split
        self.blocks=m.layers
        self.norm=m.final_norm
        self.male,self.female=m.mask_estimators
    def forward(self,stft):
        x=self.bands(stft)
        for time,freq in self.blocks:
            x=time(x.transpose(0,1)).transpose(0,1)
            x=freq(x)
        x=self.norm(x)
        return self.male(x), self.female(x)
net=Duet(model).eval()
def norm(self,x):
    return x*torch.rsqrt((x*x).sum(dim=-1,keepdim=True)+1e-12)*(self.scale*self.gamma)
bs_roformer.RMSNorm.forward=norm
def attention(self,x):
    x=self.norm(x)
    n,t,d=x.shape
    q,k,v=self.to_qkv(x).reshape(n,t,3,8,64).permute(2,0,3,1,4).unbind(0)
    def rotate(tensor):
        pairs=tensor.reshape(n,tensor.shape[1],t,32,2)
        b=torch.stack((-pairs[...,1],pairs[...,0]),dim=-1).flatten(3)
        return tensor*self.rc+b*self.rs
    a=torch.softmax(rotate(q) @ rotate(k).transpose(2,3)*.125,dim=-1)
    z=(a@v).transpose(1,2)*torch.sigmoid(self.to_gates(x)).unsqueeze(-1)
    return self.to_out(z.reshape(n,t,512))
for block in net.blocks:
    for layer,n in zip(block,[frames,len(cfg['freqs_per_bands'])]):
        att=layer.layers[0][0]
        a=torch.zeros(1,1,n,64)
        a[...,::2]=1
        z=att.rotary_embed.rotate_queries_or_keys(a)
        att.register_buffer('rc',z[...,::2].repeat_interleave(2,dim=-1).detach())
        att.register_buffer('rs',z[...,1::2].repeat_interleave(2,dim=-1).detach())
bs_roformer.Attention.forward=attention
with torch.no_grad():
    x=torch.randn(frames,4100)
    torch.set_num_threads(10)
    torch.onnx.export(net,x,root/'duet-full.onnx',opset_version=18,dynamo=False,input_names=['spec'],output_names=['male','female'],do_constant_folding=True)
from onnx import numpy_helper as nh,helper as oh
g=onnx.load(root/'duet-full.onnx')
casts=[]
for w in g.graph.initializer:
    a=nh.to_array(w)
    if a.dtype==np.float32 and a.size>=4096:
        name=w.name
        w.CopyFrom(nh.from_array(a.astype(np.float16),name+'_half'))
        casts.append(oh.make_node('Cast',[w.name],[name],to=1))
nodes=list(g.graph.node)
del g.graph.node[:]
g.graph.node.extend(casts+nodes)
g.doc_string="Sucial CC BY-NC-SA 4.0 male and female masks, 4 s spectral segments and float16 parameter storage."
onnx.checker.check_model(g)
onnx.save(g,root/'duet.onnx')
print((root/'duet.onnx').stat().st_size)
