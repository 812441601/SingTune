using FftFlat;
using System.Numerics;

namespace SingTune.Core;

public sealed record ReviewClip(string Reason,double Start,double End,int Detected,int Accepted);
internal enum ActionKind : byte { Kept, Partner, Overlap, Instrument, Harmonic, UnderVoice, Conflict }
internal sealed class PitchGuard
{
    const double Hop=Signal.Hop;
    const int N=2048,Width=1024;
    static readonly double[] Window=Enumerable.Range(0,Width).Select(j=>.5-.5*Math.Cos(2*Math.PI*j/(Width-1))).ToArray();
    static readonly double[] Bias=MakeBias();
    static double[] MakeBias()
    {
        var a=new double[320];
        for(int j=0;j<a.Length;j++)for(int k=j;k<Width;k++)a[j]+=Window[k]*Window[k-j];
        return a.Select(x=>a[0]/x).ToArray();
    }

    // A candidate must account for the waveform period and for the positions of
    // spectral peaks. A low common divisor of two sung notes is not itself a note.
    readonly record struct Check(bool Valid,double Period,double Main,double Pure,double Higher,double Lower,double Second,double Brilliance);
    sealed class Spectrum
    {
        readonly RealFourierTransform transform=new(N);
        readonly double[] buf=new double[N+2],power=new double[N/2+1];
        const double Bin=16000d/N;
        double total;
        double Energy(double hz)
        {
            int c=(int)Math.Round(hz/Bin);
            if(c<2||c>=power.Length-2)return 0;
            return (power[c-2]+power[c-1]+power[c]+power[c+1]+power[c+2])/total;
        }
        public Check Inspect(float[] samples,int time,double midi,bool duet,double ceiling)
        {
            int start=time*256-Width/2;
            if(start<0||start+Width>samples.Length)return default;
            double mean=0;
            for(int j=0;j<Width;j++)mean+=samples[start+j];
            for(int j=0;j<Width;j++)buf[j]=Window[j]*(samples[start+j]-mean/Width);
            Array.Clear(buf,Width,buf.Length-Width);
            Span<Complex> v=transform.Forward(buf);
            total=1e-15;int top=1;
            for(int j=0;j<v.Length;j++)
            {
                double p=v[j].Real*v[j].Real+v[j].Imaginary*v[j].Imaginary;
                if(p>power[top]||j==1)top=j;
                v[j]=new Complex(p,0);power[j]=p;total+=p;
            }
            var corr=transform.Inverse(v);
            double hz=Pitch.Hz(midi);
            Span<double> ac=stackalloc double[5];
            ac.Clear();
            for(int k=1;k<=4 && hz/k>=62;k++)
            {
                double period=16000*k/hz;
                int last=(int)Math.Round(period*1.039);
                for(int lag=(int)Math.Round(period*.961);lag<=last;lag++)
                    ac[k]=Math.Max(ac[k],Bias[lag]*corr[lag]/Math.Max(1e-12,corr[0]));
            }
            int sub=0;
            double contender=0,best=0;
            for(int k=2;k<=4&&hz/k>=62;k++)
            {
                if(ac[k]<.62||ac[k]-ac[1]<.06)continue;
                contender=Math.Max(contender,ac[k]-ac[1]);
                double f=hz/k;int extra=0;double extraEnergy=0;
                for(int j=1;j<=9;j++)
                    if(j%k!=0&&(k!=4||j%2!=0))
                    {
                        double e=Energy(j*f);extraEnergy+=e;
                        if(e>.018)extra++;
                    }
                // Specifically require spectral energy that the upper candidate cannot explain.
                if(ac[k]>best+.026 && (Energy(f)>.022 || extra>=2&&extraEnergy>.11) &&
                    ac[k]-ac[1]>.105 && ac[k]>.68)
                {sub=k;best=ac[k];}
            }
            double second=0;
            if(duet && midi>ceiling-3)
            {
                // An overlapping voice needs its own spectral line AND an independent
                // overtone. Reject harmonics shared with the upper voice.
                double strength=0;
                for(int j=14;j<Math.Min(76,hz/Bin*.86);j++)
                {
                    if(power[j]<power[j-1]||power[j]<=power[j+1])continue;
                    double f=Bin*(j+.5*(power[j+1]-power[j-1])/(2*power[j]-power[j-1]-power[j+1]));
                    double key=Pitch.Midi(f);
                    if(key>ceiling+1||key<midi-15||Energy(f)<.047)continue;
                    double partial=0;
                    for(int k=2;k<=6;k++)
                    {
                        double hz2=f*k;
                        if(Math.Abs(hz2-Math.Round(hz2/hz)*hz)<Math.Max(32,hz2*.03))continue;
                        partial+=Energy(hz2);
                    }
                    double s=Math.Sqrt(partial*Energy(f));
                    if(partial>.026&&s>Math.Max(.062,strength)){strength=s;second=key;}
                }
            }
            double h1=Energy(hz),upperHarm=0;
            for(int k=2;k<=5&&hz*k<7500;k++)upperHarm+=Energy(hz*k);
            double brilliance=h1+upperHarm>1e-6?upperHarm/(h1+upperHarm):0;
            return new(true,ac[1],h1,Energy(Bin*top),contender,sub==0?0:midi-12*Math.Log2(sub),second,brilliance);
        }
    }

    readonly Check[] checks;
    readonly VoiceMap voices;
    readonly Signal? opposite;
    readonly ActionKind[] actions;
    readonly double[] original;
    readonly double[] clean;
    public Signal Selected {get;}
    public PitchGuard(Signal signal, double reference,double[] raw,Report report)
    {
        Selected=signal;
        voices=new(signal,reference,report.FemaleVoice);report.IsDuet=voices.Duet;
        int n=raw.Length;
        original=(double[])raw.Clone();clean=raw;
        checks=new Check[n];actions=new ActionKind[n];
        if(signal.VocalSamples is not {} pcm)return;
        double ceiling=0;
        var stem=report.FemaleVoice?signal.FemaleTrack:signal.MaleTrack;
        opposite=report.FemaleVoice?signal.MaleTrack:signal.FemaleTrack;
        if(voices.Duet&&stem?.VocalSamples!=null)
        {
            report.UsedSeparator=true;
            var audio=(float[])pcm.Clone();
            var confidence=(float[])signal.Confidence.Clone();
            var level=(float[])signal.Level.Clone();
            var share=(float[])signal.Share.Clone();
            var stemTurns=stem.Evidence?.Turns;
            for(int j=0;j<n;j++)
            {
                var local=voices.At(j);
                double advantage=local.Lead-local.Second;
                double ratio=stem.Level[j]/Math.Max(.0001,signal.Level[j]);
                bool verifiedOverlap=false;
                if(opposite!=null&&stemTurns!=null&&(advantage<-.16&&local.Second>.52||advantage<-.20||local.Lead<.28)&&
                    local.Lead>=.18&&stem.Confidence[j]>=.60&&stem.Hz[j] is >=62 and <=1150&&
                    stem.Level[j]>=Math.Max(.0007,reference*.07)&&stem.Share[j]>=.06&&
                    ratio>=(stem.Confidence[j]>.75?.26:.32)&&stem.Level[j]>=opposite.Level[j]*.75)
                {
                    var sv=voices.StemAt(stemTurns,j);
                    double stemAdv=sv.Lead-sv.Second;
                    bool roleAligned=report.FemaleVoice?sv.Role<-.30:sv.Role>-.30;
                    verifiedOverlap=sv.Valid&&sv.Lead>=.35&&stemAdv>=-.17&&
                        (stemAdv>=advantage+.12 || advantage>=-.22&&roleAligned);
                }
                if(!verifiedOverlap&&advantage<-.16&&local.Second>.52){if(raw[j]>0)Set(j,ActionKind.Partner);continue;}
                if(local.Lead>.53&&advantage>.205)continue;
                if(!verifiedOverlap&&(local.Lead<.28 || advantage<-.20 || stem.Confidence[j]<.53 ||
                    stem.Hz[j] is <62 or >1150 || stem.Level[j]<Math.Max(.0007,reference*.061) ||
                    ratio<(advantage<-.08?.51:stem.Confidence[j]>.7?.25:.32) || stem.Share[j]<.06))
                {
                    if(raw[j]>0)Set(j,ActionKind.Overlap);
                    continue;
                }
                var key=Pitch.Midi(stem.Hz[j]);
                if(original[j]==0)original[j]=key;
                Set(j,ActionKind.UnderVoice,key);
                confidence[j]=stem.Confidence[j];level[j]=stem.Level[j];share[j]=stem.Share[j];
                Array.Copy(stem.VocalSamples,j*256,audio,j*256,256);
            }
            pcm=audio;
            Selected=signal with {Confidence=confidence,Level=level,Share=share,VocalSamples=audio};
        }
        if(voices.Duet&&!report.UsedSeparator)
        {
            var keys=new List<double>();
            for(int i=0;i<n;i++)
            {
                var local=voices.At(i);
                if(raw[i]>0&&local.Lead>.56&&local.Lead-local.Second>.20&&signal.Confidence[i]>.68)keys.Add(raw[i]);
            }
            keys.Sort();
            ceiling=keys.Count>0?keys[(int)((keys.Count-1)*.94)]+3:65;
        }
        Parallel.For(0,n,new ParallelOptions{MaxDegreeOfParallelism=Math.Min(Environment.ProcessorCount,5)},
            ()=>new Spectrum(),(i,_,s)=>{
                if(raw[i]>0)checks[i]=s.Inspect(pcm,i,raw[i],voices.Duet&&!report.UsedSeparator,ceiling);
                return s;
            },_=>{});
        for(int i=0;i<n;i++)
        {
            double key=raw[i];if(key==0)continue;
            var local=voices.At(i);var check=checks[i];
            double advantage=local.Lead-local.Second;
            if(voices.Duet && actions[i]!=ActionKind.UnderVoice && advantage<-.15 && local.Second>.52)
            {
                Set(i,ActionKind.Partner);continue;
            }
            bool background=local.Vocal<.044 && (local.Music>.20||local.Instrument>.08||local.Lead<.25);
            if(voices.Available && (background&&(check.Pure>.62||local.Lead<.37||signal.Share[i]<.24) ||
                local.Vocal<.025&&local.Music>.17&&local.Lead<.49 ||
                local.Vocal<.095&&local.Lead<.26&&check.Pure>.68))
            {
                Set(i,ActionKind.Instrument);continue;
            }
            if(voices.Duet && !report.UsedSeparator && (advantage<.14 || local.Lead<.53))
            {
                // Abstain on unassignable overlap instead of crediting the louder upper part.
                if(report.FemaleVoice || local.Lead<.37 || advantage<-.14)
                {
                    Set(i,ActionKind.Overlap);continue;
                }
                if(check.Second>0 && check.Second<=ceiling+1 && Support(i,check.Second,true)>=5)
                {
                    Set(i,ActionKind.UnderVoice,check.Second);continue;
                }
                if(key>ceiling || advantage<-.07 || (advantage<.025&&key>ceiling-2))
                {
                    Set(i,ActionKind.Overlap);continue;
                }
            }
            if(check.Lower>0&&Support(i,check.Lower,false)>=7&&Continuous(i,check.Lower))
                Set(i,ActionKind.Harmonic,check.Lower);
        }
    }
    // Short subharmonics in rough or doubled singing create false 12-semitone
    // leaps. Require a sustained alternative, or a continuation of the melody.
    bool Continuous(int i,double key)
    {
        int sustained=0,nearby=0;
        for(int j=Math.Max(0,i-17);j<=Math.Min(i+17,checks.Length-1);j++)
        {
            if(Math.Abs(checks[j].Lower-key)<1.05)sustained++;
            if(Math.Abs(original[j]-key)<.85)nearby++;
        }
        return sustained>=17 || nearby>=5;
    }
    bool OctaveContext(int first,int last,int key)
    {
        int count=0;
        for(int j=Math.Max(0,first-24);j<=Math.Min(last+24,original.Length-1);j++)
            if((j<first||j>last)&&Math.Abs(original[j]-(key-12))<.8)count++;
        return count>=9;
    }
    bool DifferentSource(int center)
    {
        // A sustained change of timbre can indicate a melodic instrumental
        // interlude even when an event classifier calls the instrument singing.
        int weak=0,consecutive=0;
        for(int j=-3;j<=3;j++)
        {
            double lead=voices.At(Math.Max(0,center+j*90)).Lead;
            if(lead>.05&&lead<.415){weak++;consecutive++;}
            else consecutive=0;
            if(consecutive>=3)return true;
        }
        return weak>=5;
    }
    int Support(int i,double key,bool simultaneous)
    {
        int count=0;
        for(int j=Math.Max(0,i-5);j<=Math.Min(checks.Length-1,i+5);j++)
        {
            var f=checks[j];
            double k=simultaneous?f.Second:f.Lower;
            if(Math.Abs(k-key)<.72 || Math.Abs(original[j]-key)<.65)count++;
        }
        return count;
    }
    void Set(int i,ActionKind action,double pitch=0){actions[i]=action;clean[i]=pitch;}

    // Preserve only the combination of harmonic brightness and relative level
    // needed by the scorer. The waveform and the timbre vectors stay transient.
    public ScoringData Capture(List<Note> notes,int[] centers,Note peak,double reference)
    {
        var keys=Array.ConvertAll(centers,k=>checked((byte)k));
        var strength=new double[keys.Length];
        Array.Fill(strength,-1);
        double peakStrength=0,inv=1/Math.Max(.0001,reference);
        int count=0,start=(int)Math.Round(peak.Start/Hop),end=(int)Math.Round(peak.End/Hop);
        for(int i=0;i<keys.Length;i++)
        {
            if(!checks[i].Valid)continue;
            double brightness=.65*Math.Clamp((checks[i].Brilliance-.20)/.52,0,1);
            double Proxy(double level)=>brightness+.35*Math.Clamp((level-.25)/.65,0,1);
            if(keys[i]>0)strength[i]=Proxy(Selected.Level[i]*inv);
            if(i>=start&&i<end&&clean[i]>0)
            {
                peakStrength+=.90+.12*Proxy(peak.Strength);
                count++;
            }
        }
        return new(notes.ToArray(),keys,strength,count>=2?peakStrength/count:1);
    }

    // Short spoken vowels need not survive note segmentation. For duets keep the
    // stricter accepted-note mask so an excluded singer cannot supply syllables.
    public bool VocalSupport(int i,short pitch)
    {
        if(pitch<0||actions[i] is ActionKind.Instrument or ActionKind.Partner or ActionKind.Overlap or ActionKind.Conflict)return false;
        if(voices.Duet&&pitch==0)return false;
        if(!voices.Available)return pitch>0;
        var local=voices.At(i);
        return local.Vocal>=.075 || pitch>0&&local.Vocal>=.04&&local.Lead>.42&&local.Instrument<.12;
    }

    // Choose the clearest example of the same highest note for playback.
    // Extra duration has diminishing value when independent periods compete.
    public double PeakEvidence(Note note)
    {
        double evidence=0;int n=0;
        for(int i=(int)Math.Round(note.Start/Hop);i<(int)Math.Round(note.End/Hop);i++)
        {
            if(clean[i]<=0||!checks[i].Valid)continue;
            var c=checks[i];
            evidence+=Math.Clamp(c.Period-1.6*c.Higher,.1,1);
            n++;
        }
        if(n<3)return note.Seconds*note.Confidence;
        return note.Confidence*Math.Pow(evidence/n,3)*Math.Min(note.Seconds,.28);
    }

    // A missing fundamental is possible in genuine singing. Warn the listener
    // when the period is also weak, without forcing the note down an octave.
    public bool WeakFundamental(Note note)
    {
        double main=0,period=0;
        int count=0;
        for(int i=(int)Math.Round(note.Start/Hop);i<(int)Math.Round(note.End/Hop);i++)
        {
            if(clean[i]<=0||!checks[i].Valid||actions[i]==ActionKind.Harmonic)continue;
            main+=checks[i].Main;period+=checks[i].Period;count++;
        }
        return count>=4&&main/count<.025&&period/count<.85;
    }

    // Near a handoff both masks can briefly trace the incoming singer. A weak,
    // isolated leap away from the departing line is not evidence of a unison.
    bool LeakedAttack(int first,int last,int key)
    {
        if(!voices.Duet||opposite==null||last-first>=10)return false;
        var next=voices.At(last+60);
        if(next.Second-next.Lead<.18)return false;
        int different=0,nearby=0,shared=0;
        for(int j=Math.Max(0,first-35);j<first;j++)
        {
            if(clean[j]<=0)continue;
            if(Math.Abs(clean[j]-key)>7)different++;
            else nearby++;
        }
        if(different<8||nearby>different)return false;
        for(int j=first;j<=last;j++)
            if(clean[j]>0&&opposite.Hz[j]>0&&opposite.Confidence[j]>.65&&
                Math.Abs(Pitch.Midi(opposite.Hz[j])-clean[j])<.4)shared++;
        return shared*2>last-first+1;
    }

    // Check a whole event here to avoid splitting syllables at brief noisy frames.
    public ActionKind Suspect(int first,int last,int key,double upper,double confidence,double strength,double share)
    {
        int count=0;
        double periodic=0,pure=0,conflict=0,main=0;
        for(int i=first;i<=last;i++)
        {
            if(actions[i] is not (ActionKind.Kept or ActionKind.UnderVoice)||clean[i]==0||!checks[i].Valid)continue;
            var c=checks[i];
            periodic+=c.Period;pure+=c.Pure;main+=c.Main;
            if(c.Higher>.08)conflict++;
            count++;
        }
        if(count<3)return ActionKind.Kept;
        periodic/=count;pure/=count;main/=count;conflict/=count;
        var v=voices.At((first+last)/2);
        bool high=key>=upper+3 || key>=69;
        ActionKind flag;
        if(voices.Available && ((v.Vocal<.085&&v.Music>.2&&v.Lead<.38) ||
           (high && !voices.Duet && v.Lead<.415 && DifferentSource((first+last)/2)) ||
           (high && v.Vocal<.035 && v.Music>.12 && v.Lead<.5) ||
           (high && v.Vocal<.065 && v.Instrument>.08 && v.Lead<.52) ||
           (pure>.73&&v.Vocal<.125&&v.Lead<.40) ||
           (high && (v.Vocal<.05 && v.Lead<.40 || v.Lead<.22 && v.Music>.14)) ||
           (high && pure>.79 && (v.Lead<.34 || v.Vocal<.055))))
            flag=ActionKind.Instrument;
        else if(strength<.3&&LeakedAttack(first,last,key))flag=ActionKind.Conflict;
        else if(high && (conflict>.46 || periodic<.61 ||
                    (last-first<28 && OctaveContext(first,last,key) && (main<.025 || conflict>.12)) ||
                    periodic<.72&&
                    (main<.12||confidence<.77||strength<.39||share<.33)))
            flag=ActionKind.Conflict;
        else return ActionKind.Kept;
        for(int i=first;i<=last;i++)if(clean[i]>0)actions[i]=flag;
        return flag;
    }

    public void Summarize(Report report)
    {
        var clips=new List<ReviewClip>();var counts=new int[7];
        for(int i=0;i<actions.Length;)
        {
            var action=actions[i];if(action==ActionKind.Kept){i++;continue;}
            int a=i,end=i,frames=0;double sum=0,pitch=0;
            for(;i<actions.Length&&i-end<=5;i++)
            {
                if(actions[i]!=action)
                {
                    if(actions[i]!=ActionKind.Kept||original[i]>0)break;
                    continue;
                }
                counts[(int)action]++;frames++;end=i;
                sum+=original[i];pitch+=clean[i];
            }
            if(frames<7)continue;
            string reason=action switch {
                ActionKind.Partner=>$"疑似{report.Partner}独唱",ActionKind.Instrument=>"疑似乐器残留",
                ActionKind.Harmonic=>"倍频修正",ActionKind.UnderVoice=>$"重唱中跟踪{report.Voice}",
                ActionKind.Overlap=>"声部难以区分",_=>"疑似和声或倍频"};
            clips.Add(new(reason,a*Hop,(end+1)*Hop,(int)Math.Round(sum/frames),
                action is ActionKind.Harmonic or ActionKind.UnderVoice?(int)Math.Round(pitch/frames):0));
        }
        report.PartnerTime=counts[(int)ActionKind.Partner]*Hop;
        report.OverlapTime=counts[(int)ActionKind.Overlap]*Hop;
        report.InstrumentTime=counts[(int)ActionKind.Instrument]*Hop;
        report.RepairedTime=counts[(int)ActionKind.Harmonic]*Hop;
        report.SecondTime=counts[(int)ActionKind.UnderVoice]*Hop;
        report.ConflictTime=counts[(int)ActionKind.Conflict]*Hop;
        report.Review=clips.GroupBy(x=>x.Reason)
            .SelectMany(g=>g.OrderByDescending(x=>(x.End-x.Start)*Math.Pow(2,(x.Detected-60)/6d)).Take(2))
            .OrderBy(x=>x.Start).ToArray();
    }
}
