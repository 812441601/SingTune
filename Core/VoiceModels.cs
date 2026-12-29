using FftFlat;
using Microsoft.ML.OnnxRuntime;
namespace SingTune.Core;

// Temporary features, never serialized into the portable song library. Each event is
// centered at (i+1)*0.48 s. Timbre windows start at j*1.44 s and cover 1.92 s.
public sealed record AcousticEvent(float Vocal,float Music,float Instrument);
public sealed record Timbre(float Role,float[] Vector);
public sealed record VoiceEvidence(AcousticEvent[] Events,Timbre[] Turns);

internal sealed class VoiceModels:IDisposable
{
    const int Frames=192,Stride=144,Bands=80;
    readonly InferenceSession yam,ecapa,camp;
    readonly RunOptions run=new();
    public VoiceModels()
    {
        using var o=new SessionOptions {IntraOpNumThreads=Math.Clamp(Environment.ProcessorCount/3,1,4)};
        o.AddSessionConfigEntry("session.intra_op.allow_spinning","0");
        yam=new InferenceSession(AudioEngine.Data("yamnet"),o);
        ecapa=new InferenceSession(AudioEngine.Data("ec8"),o);
        camp=new InferenceSession(AudioEngine.Data("camp"),o);
    }
    public void Dispose(){yam.Dispose();ecapa.Dispose();camp.Dispose();run.Dispose();}
    AcousticEvent[] Events(float[] pcm,CancellationToken token)
    {
        const int stride=7680,chunk=20;
        var result=new List<AcousticEvent>();
        for(int off=0;off<pcm.Length;off+=stride*chunk)
        {
            token.ThrowIfCancellationRequested();
            int n=Math.Min(stride*(chunk+1),pcm.Length-off);
            using var input=OrtValue.CreateTensorValueFromMemory(OrtMemoryInfo.DefaultInstance,pcm.AsMemory(off,n),[n]);
            using var outputs=yam.Run(run,["waveform"],[input],["output_0"]);
            var s=outputs[0].GetTensorDataAsSpan<float>();
            for(int i=0;i<Math.Min(chunk,s.Length/521);i++)
            {
                var v=s.Slice(i*521,521);
                float vocal=Math.Max(Math.Max(v[0],2*v[24]),Math.Max(v[31],Math.Max(v[249],v[250])));
                float instrument=v[133];
                for(int t=134;t<=210;t++)instrument=Math.Max(instrument,v[t]);
                result.Add(new(vocal,v[132],instrument));
            }
        }
        return result.ToArray();
    }

    // The two encoders expect different filter shapes, window functions and
    // pre-emphasis conventions. Both expect per-segment temporal mean removal.
    static (int Bin,double W)[][] FilterBank(bool kaldi)
    {
        var result=new (int,double)[Bands][];
        double low=Math.Log(1+20d/700),high=Math.Log(1+(kaldi?8000d:7600d)/700);
        double Center(int i){var m=low+i*(high-low)/(Bands+1);return kaldi?m:700*(Math.Exp(m)-1);}
        for(int k=0;k<Bands;k++)
        {
            var f=new List<(int,double)>();
            var a=Center(k);var b=Center(k+1);var c=Center(k+2);
            for(int j=1;j<256;j++){
                double hz=j*16000d/512;
                double x=kaldi?Math.Log(1+hz/700):hz;
                double w=Math.Min((x-a)/(b-a),(c-x)/(c-b));
                if(w>0)f.Add((j,w));
            }
            result[k]=f.ToArray();
        }
        return result;
    }
    static readonly (int Bin,double W)[][] Kaldi=FilterBank(true),Mel=FilterBank(false);
    static readonly double[] Povey=Enumerable.Range(0,400).Select(i=>Math.Pow(.5-.5*Math.Cos(2*Math.PI*i/399),.85)).ToArray();
    static readonly double[] Hamming=Enumerable.Range(0,400).Select(i=>.54-.46*Math.Cos(2*Math.PI*i/400)).ToArray();
    static void Spectrum(float[] x,int pos,bool kaldi,float[] dst,RealFourierTransform fft,double[] buf, double[] power)
    {
        int first=pos*160;
        double mean=0;
        if(kaldi){for(int k=0;k<400;k++)mean+=x[first+k];mean/=400;}
        for(int k=0;k<400;k++)
        {
            int i=kaldi?first+k:Math.Abs(first+k-200);
            int prev=kaldi&&k==0?i:Math.Abs(i-1);
            buf[k]=(x[i]-.97*x[prev]-.03*mean)*(kaldi?Povey[k]:Hamming[k]);
        }
        Array.Clear(buf,400,buf.Length-400);
        var bins=fft.Forward(buf);
        for(int k=0;k<256;k++)power[k]=bins[k].Real*bins[k].Real+bins[k].Imaginary*bins[k].Imaginary;
        var bank=kaldi?Kaldi:Mel;
        for(int k=0;k<Bands;k++)
        {
            double sum=0;
            foreach(var (bin,w) in bank[k])sum+=w*power[bin];
            dst[pos*Bands+k]=(float)Math.Log(kaldi?Math.Max(sum,1.1921e-7):sum+1e-6);
        }
    }
    static void CopyWindow(float[] src, int index,Span<float> dst,bool transpose)
    {
        int first=index*Stride*Bands;
        for(int k=0;k<Bands;k++){
            double sum=0;
            for(int j=0;j<Frames;j++)sum+=src[first+j*Bands+k];
            float mu=(float)(sum/Frames);
            for(int j=0;j<Frames;j++)dst[transpose?k*Frames+j:j*Bands+k]=src[first+j*Bands+k]-mu;
        }
    }
    public VoiceEvidence Run(Signal s,Action<Status>? progress,CancellationToken token)
    {
        float[] x=s.VocalSamples!;
        var events=Events(x,token);
        return new(events,Turns(s,progress,token));
    }
    public Timbre[] Turns(Signal s,Action<Status>? progress,CancellationToken token,float minShare=.10f)
    {
        float[] x=s.VocalSamples!;
        int n=(x.Length/160-197)/Stride+1;
        if(n<1||x.Length<196*160)return [];
        int total=Stride*(n-1)+Frames;
        var mel=new float[total*Bands];var kaldi=new float[mel.Length];
        var policy=new ParallelOptions {MaxDegreeOfParallelism=Math.Min(5,Environment.ProcessorCount),CancellationToken=token};
        Parallel.For(0,total,policy,()=> (fft:new RealFourierTransform(512),buf:new double[514],power:new double[256]),
            (j,_,local)=>{
                Spectrum(x,j,false,mel,local.fft,local.buf,local.power);
                Spectrum(x,j,true,kaldi,local.fft,local.buf,local.power);
                return local;
            },_=>{});
        var turns=new Timbre[n];
        var eligible=new List<int>();
        for(int j=0;j<n;j++)
        {
            int voiced=0;
            for(int k=j*90;k<Math.Min(j*90+120,s.Hz.Length);k++)
                if(s.Confidence[k]>.48&&s.Share[k]>minShare&&s.Level[k]>.0005)voiced++;
            if(voiced>=8)eligible.Add(j);
            else turns[j]=new(0,[]);
        }
        var input=new float[Frames*Bands];
        var batch=new float[8*input.Length];
        for(int i=0;i<eligible.Count;i+=8)
        {
            int count=Math.Min(8,eligible.Count-i);
            for(int k=0;k<count;k++)
            {
                token.ThrowIfCancellationRequested();
                int t=eligible[i+k];
                CopyWindow(mel,t,input,true);
                CopyWindow(kaldi,t,batch.AsSpan(k*input.Length,input.Length),false);
                using var a=OrtValue.CreateTensorValueFromMemory(input,[1,Bands,Frames]);
                using var o=ecapa.Run(run,["feats"],[a],["logits"]);
                var f=o[0].GetTensorDataAsSpan<float>();
                turns[t]=new((f[0]-f[1])*.5f,new float[192]);
            }
            using var b=OrtValue.CreateTensorValueFromMemory(OrtMemoryInfo.DefaultInstance,batch.AsMemory(0,count*input.Length),[count,Frames,Bands]);
            using var outp=camp.Run(run,["x"],[b],["embedding"]);
            var vectors=outp[0].GetTensorDataAsSpan<float>();
            for(int k=0;k<count;k++)
            {
                var v=turns[eligible[i+k]].Vector;
                vectors.Slice(k*v.Length,v.Length).CopyTo(v);
                double len=Math.Sqrt(v.Sum(x=>(double)x*x));
                if(len>0)for(int l=0;l<v.Length;l++)v[l]/=(float)len;
            }
            progress?.Invoke(new(.82+.15*(i+count)/eligible.Count,"辨识轮唱与重叠声部"));
        }
        return turns;
    }
}
