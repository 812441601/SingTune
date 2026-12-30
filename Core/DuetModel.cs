using FftFlat;
using System.Numerics;
using Microsoft.ML.OnnxRuntime;

namespace SingTune.Core;

// Applied only to stereo recordings with independent evidence of alternating
// voices. Both masks share one inference pass over the same overlapping phrases.
internal sealed class DuetModel:IDisposable
{
    const int Frames=400,Size=2048,Hop=441,Bins=1025,OutBins=384,Block=Hop*Frames,
        Step=320*Hop,Fade=Block-Step;
    static readonly double[] Window=Enumerable.Range(0,Size).Select(j=>.5-.5*Math.Cos(2*Math.PI*j/Size)).ToArray();
    readonly float[] input=new float[Frames*Bins*4], male=new float[Frames*OutBins*4], female=new float[Frames*OutBins*4];
    readonly RunOptions options=new();
    readonly RealFourierTransform fft=new(Size);
    readonly double[] buffer=new double[Size+2],tmp=new double[Block+Size],weight=new double[Block+Size];
    readonly Complex[] spectrum=new Complex[Bins];
    InferenceSession session=null!;
    bool gpu;
    public DuetModel(bool preferGpu)
    {
        if(preferGpu)
        {
            try{Open(true);return;}
            catch(Exception ex)when(ex is OnnxRuntimeException or DllNotFoundException or EntryPointNotFoundException){session?.Dispose();}
        }
        Open(false);
    }
    void Open(bool dml)
    {
        using var config=new SessionOptions{EnableMemoryPattern=!dml,IntraOpNumThreads=dml?1:Math.Clamp(Environment.ProcessorCount/2,1,8),
            ExecutionMode=ExecutionMode.ORT_SEQUENTIAL};
        config.AddSessionConfigEntry("session.intra_op.allow_spinning","0");
        if(dml)config.AppendExecutionProvider_DML(int.TryParse(Environment.GetEnvironmentVariable("SINGTUNE_GPU"),out int id)?id:0);
        session=new InferenceSession(AudioEngine.Data("duet"),config);
        gpu=dml;
    }
    void Infer()
    {
        using var x=OrtValue.CreateTensorValueFromMemory(input,[Frames,Bins*4]);
        using var m=OrtValue.CreateTensorValueFromMemory(male,[Frames,OutBins*4]);
        using var f=OrtValue.CreateTensorValueFromMemory(female,[Frames,OutBins*4]);
        session.Run(options,["spec"],[x],["male","female"],[m,f]);
        if(Array.Exists(male,v=>!float.IsFinite(v))||Array.Exists(female,v=>!float.IsFinite(v)))
            throw new InvalidDataException("声部分离模型输出异常");
    }
    void Transform(List<float> mid,List<float> side,int start)
    {
        for(int j=0;j<Frames;j++)
        for(int ch=0;ch<2;ch++)
        {
            int index=start+j*Hop-Size/2,sign=ch==0?1:-1;
            for(int k=0;k<Size;k++,index++)
                buffer[k]=(uint)index<mid.Count?(mid[index]+sign*side[index])*Window[k]:0;
            var f=fft.Forward(buffer);
            for(int k=0,i=j*Bins*4+ch*2;k<Bins;k++,i+=4)
            {
                input[i]=(float)f[k].Real;input[i+1]=(float)f[k].Imaginary;
            }
        }
    }
    void Mask(float[] output)
    {
        Array.Clear(tmp);Array.Clear(weight);
        for(int j=0;j<Frames;j++)
        {
            Array.Clear(spectrum);
            for(int k=1,ix=(j*Bins+1)*4,im=(j*OutBins+1)*4;k<OutBins;k++,ix+=4,im+=4)
            {
                var left=new Complex(input[ix],input[ix+1])*new Complex(output[im],output[im+1]);
                var right=new Complex(input[ix+2],input[ix+3])*new Complex(output[im+2],output[im+3]);
                spectrum[k]=(left+right)*.5;
            }
            var samples=fft.Inverse(spectrum);
            for(int k=0;k<Size;k++)
            {
                tmp[j*Hop+k]+=samples[k]*Window[k];
                weight[j*Hop+k]+=Window[k]*Window[k];
            }
        }
    }
    public (List<float>,List<float>) Separate(List<float> mid,List<float> side,VoiceMap map,Action<Status>? progress,CancellationToken token)
    {
        var men=new float[mid.Count];
        var women=new float[mid.Count];
        for(int start=0;start<mid.Count;start+=Step)
        {
            token.ThrowIfCancellationRequested();
            int keep=Math.Min(Block,mid.Count-start);
            bool needMask=false;
            for(int p=0;p<keep;p+=4410)
            {
                var local=map.At((int)((start+p)/(44100*Signal.Hop)));
                if(local.Lead>.28&&local.Second>.28&&Math.Abs(local.Lead-local.Second)<.30 ||
                   local.Lead>.22&&local.Second>.52 || local.Second>.22&&local.Lead>.52)
                {needMask=true;break;}
            }
            if(needMask)
            {
                Transform(mid,side,start);
                try{Infer();}
                catch(Exception ex) when(gpu && (ex is OnnxRuntimeException or InvalidDataException))
                {
                    session.Dispose();Open(false);Infer();
                }
            }
            void Blend(float[] mask,float[] result)
            {
                if(needMask)Mask(mask);
                for(int p=0;p<keep;p++)
                {
                    int k=p+Size/2;
                    float sample=needMask?(float)(tmp[k]/Math.Max(weight[k],1e-8)):0;
                    float alpha=start==0?1:Math.Min(1,p/(float)Fade);
                    result[start+p]+=alpha*(sample-result[start+p]);
                }
            }
            Blend(male,men);
            Blend(female,women);
            double frac=Math.Min(1,(start+keep)/(double)mid.Count);
            progress?.Invoke(new(.97+.025*frac,$"分离重唱声部 · {(gpu?"DirectML":"CPU")} · {frac:P0}"));
            if(keep<Block)break;
        }
        return (new(men),new(women));
    }
    public void Dispose(){session.Dispose();options.Dispose();}
}
