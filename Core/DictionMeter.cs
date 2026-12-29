using FftFlat;

namespace SingTune.Core;

// Pitch-independent measurements are shared by every profile for this voice.
public sealed record DictionStats(int Nuclei,double Rate,double Start,double FastRun,double RunStart,
    double IntervalChange,double? Offbeat,double? TightShare,double SpeedPoints,double RunPoints,
    double RhythmPoints,double BreathPoints,double HighPoints=0,double HighDictionRate=0,double? HighDictionStart=null)
{
    public double Points=>SpeedPoints+RunPoints+RhythmPoints+BreathPoints+HighPoints;
    public string Summary=>HighPoints>=.5
        ?$"最密 3 秒约 {Rate:F1} 音节/秒，换声/高音区连续吐字峰值约 {HighDictionRate:F1} 音节/秒。"
        :$"最密的 3 秒约 {Rate:F1} 音节/秒，连续密集吐字最长 {FastRun:F1} 秒。";
}

internal static class DictionMeter
{
    const double Step=Signal.Hop;
    const int N=512,Hop=256;
    static readonly double[] Hann=Enumerable.Range(0,N).Select(i=>.5-.5*Math.Cos(2*Math.PI*i/(N-1))).ToArray();
    static readonly int[] Edges=[4,12,21,32,48,65,91,130,190];
    static readonly double[] Weights=[.5,1,1,1,1,.9,.7,.1];
    static double Ramp(double x,double lo,double hi)=>Math.Clamp((x-lo)/(hi-lo),0,1);

    // Smoothed vowel-band envelope. Compare the spectral shape on either side of a
    // shallow dip to avoid counting repeated amplitude modulation of a held vowel.
    static List<int> Nuclei(Signal signal,PitchGuard guard,short[] contour,double reference,bool[] active)
    {
        var audio=signal.VocalSamples!;
        int n=contour.Length;
        var fft=new RealFourierTransform(N);
        var input=new double[N+2];
        var envelope=new double[n];
        var shape=new double[n*8];
        var support=new bool[n];
        for(int i=0;i<n;i++)
        {
            if(!guard.VocalSupport(i,contour[i]))continue;
            active[i]=signal.Level[i]>=reference*.065 && signal.Share[i]>=.075;
            support[i]=active[i]&&signal.Level[i]>=reference*.09&&signal.Share[i]>=.09&&
                signal.Confidence[i]>=.40&&(contour[i]>0||signal.Hz[i] is >65 and <1050);
        }
        for(int i=1;i<n-1;i++)
        {
            int offset=i*Hop-Hop/2;
            for(int j=0;j<N;j++)input[j]=audio[offset+j]*Hann[j];
            var v=fft.Forward(input);
            double sum=0,total=1e-15;
            for(int b=0;b<8;b++)
            {
                double power=0;
                for(int k=Edges[b];k<Edges[b+1];k++)
                    power+=v[k].Real*v[k].Real+v[k].Imaginary*v[k].Imaginary;
                total+=power;sum+=Weights[b]*power;
                shape[i*8+b]=Math.Sqrt(power);
            }
            double norm=1/Math.Sqrt(total);
            for(int b=0;b<8;b++)shape[i*8+b]*=norm;
            envelope[i]=Math.Sqrt(sum);
        }
        var db=new double[n];
        for(int i=1;i<n-1;i++)
            db[i]=20*Math.Log10(1e-5+.25*(envelope[i-1]+2*envelope[i]+envelope[i+1]));
        var peaks=new List<int>();
        for(int i=2;i<n-2;i++)
        {
            if(db[i]<db[i-1]||db[i]<=db[i+1]||!(support[i-1]||support[i]||support[i+1]))continue;
            double before=db[i],after=db[i];
            for(int k=Math.Max(1,i-8);k<i;k++)before=Math.Min(before,db[k]);
            for(int k=i+1;k<=Math.Min(n-2,i+8);k++)after=Math.Min(after,db[k]);
            if(db[i]-Math.Max(before,after)<2.5)continue;
            peaks.Add(i);
        }
        // At most one nucleus in 80 ms. Resolve close peaks by strength first.
        var blocked=new bool[n];
        var candidates=new List<int>();
        foreach(int p in peaks.OrderByDescending(p=>db[p]))
        {
            if(blocked[p])continue;
            candidates.Add(p);
            for(int k=Math.Max(0,p-4);k<=Math.Min(n-1,p+4);k++)blocked[k]=true;
        }
        candidates.Sort();
        var result=new List<int>();
        foreach(int p in candidates)
        {
            if(result.Count>0)
            {
                int a=result[^1];
                double valley=db[a],similar=0;
                for(int k=a+1;k<=p;k++)valley=Math.Min(valley,db[k]);
                for(int b=0;b<8;b++)similar+=shape[a*8+b]*shape[p*8+b];
                double dip=Math.Min(db[a],db[p])-valley;
                if(dip<1.6 || dip<4.5&&similar>.957 || dip<7&&similar>.99)
                {
                    if(db[p]>db[a])result[^1]=p;
                    continue;
                }
            }
            result.Add(p);
        }
        return result;
    }

    public static DictionStats? Measure(Signal signal,PitchGuard guard,short[] contour,double reference,out int[] nuclei)
    {
        nuclei=[];
        if(signal.VocalSamples is not { } audio||audio.Length<contour.Length*Hop)return null;
        var active=new bool[contour.Length];
        var p=Nuclei(signal,guard,contour,reference,active);
        if(p.Count<6)return null;
        // Densest 3 seconds. Select a genuine cluster, not isolated high-speed pairs.
        int most=0,peak=0;
        for(int left=0,right=0;left<p.Count;left++)
        {
            while(right<p.Count&&(p[right]-p[left])*Step<3)right++;
            if(right-left>most){most=right-left;peak=left;}
        }
        double rate=most/3d;
        double start=Math.Clamp(Math.Max(p[peak]*Step-.07,p[peak+most-1]*Step+.008-3),0,Math.Max(0,signal.Duration-3));

        // Nine nuclei in two seconds. Link only uninterrupted, overlapping
        // groups. Rest gaps are measured independently on the accepted voice.
        var runs=new List<(int A,int B)>();
        int first=0;
        for(int j=1;j<p.Count;j++)
        {
            if((p[j]-p[j-1])*Step>=.48)first=j;
            if(j-first<8||(p[j]-p[j-8])*Step>=2)continue;
            if(runs.Count>0&&runs[^1].B>=j-8)runs[^1]=(runs[^1].A,j);
            else runs.Add((j-8,j));
        }
        double longest=0,runStart=0;
        int windows=0,tight=0,intervals=0;
        double change=0;
        var quiet=new int[active.Length+1];
        for(int i=0,space=0;i<active.Length;i++)
        {
            space=active[i]?0:space+1;
            quiet[i+1]=quiet[i]+(space>=13?1:0);
        }
        foreach(var (a,b) in runs)
        {
            double duration=(p[b]-p[a])*Step;
            if(duration>longest){longest=duration;runStart=Math.Max(0,p[a]*Step-.07);}
            for(int j=a+2;j<=b;j++)
            {
                int u=p[j-1]-p[j-2],v=p[j]-p[j-1];
                // Adjacent relative interval contrast with a 32 ms tolerance.
                change+=Math.Min(1,2d*Math.Max(0,Math.Abs(u-v)-2)/(u+v));
                intervals++;
            }
            // Count 4 s stretches of rapid delivery with no 208 ms break.
            for(int i=p[a];i+250<=p[b];i+=31)
            {
                windows++;
                if(quiet[i+250]==quiet[i+12])tight++;
            }
        }
        change/=Math.Max(1,intervals);
        double? gaps=windows==0?null:tight/(double)windows;
        double? sync=runs.Count==0?null:BeatContrast(signal.Pulse,p,peak,most);
        double speed=Ramp(rate,10d/3,7);
        double sustain=Ramp(longest,1,12);
        double timing=.70*Ramp(change,.08,.46)+.30*Ramp(sync??0,.05,.52);
        double rhythm=timing*Ramp(intervals,0,22);
        double breath=(gaps??0)*Ramp(longest,3,9);
        nuclei=p.ToArray();
        return new(p.Count,rate,start,longest,runStart,change,sync,gaps,
            3.6*speed,2.4*sustain,1.8*rhythm,1.2*breath);
    }

    public static DictionStats WithRegister(DictionStats stats,IReadOnlyList<int> p,
        short[] contour,double duration,VocalProfile profile)
    {
        var nucleusMidi=new double[p.Count];
        var nucleusLoad=new double[p.Count];
        for(int j=0;j<p.Count;j++)
        {
            int best=0;
            for(int k=Math.Max(0,p[j]-2);k<=Math.Min(contour.Length-1,p[j]+2);k++)
                if(contour[k]>best)best=contour[k];
            if(best>0)
            {
                nucleusMidi[j]=profile.Register(best*.01);
                nucleusLoad[j]=Analyzer.PitchLoad(nucleusMidi[j]);
            }
        }
        // Only count nuclei in the reference passaggio/high zone that belong
        // to continuous delivery (adjacent syllable within 0.65 s).
        var highChain=new bool[p.Count];
        double totalHighLoad=0;
        for(int j=0;j<p.Count;j++)
        {
            if(nucleusMidi[j]<62.5)continue;
            bool linked=(j>0&&(p[j]-p[j-1])*Step<.65&&nucleusMidi[j-1]>=61.5)||
                        (j+1<p.Count&&(p[j+1]-p[j])*Step<.65&&nucleusMidi[j+1]>=61.5);
            if(linked){highChain[j]=true;totalHighLoad+=nucleusLoad[j];}
        }
        double bestHighLoad=0,bestHighRate=0;
        double? highStart=null;
        for(int left=0,right=0;left<p.Count;left++)
        {
            if(!highChain[left])continue;
            while(right<p.Count&&(p[right]-p[left])*Step<4)right++;
            int count=0;double sumLoad=0;
            for(int j=left;j<right;j++)
                if(highChain[j]){count++;sumLoad+=nucleusLoad[j];}
            // Require at least 6 connected passaggio/high syllables within 4 s.
            if(count>=6&&sumLoad>bestHighLoad)
            {
                bestHighLoad=sumLoad;
                bestHighRate=count/4d;
                highStart=Math.Clamp(p[left]*Step-.07,0,Math.Max(0,duration-4));
            }
        }
        double highDiction=.70*Ramp(bestHighLoad,1.1,6.5)+.30*Ramp(totalHighLoad,3.5,32);
        return stats with {HighPoints=3.0*highDiction,HighDictionRate=bestHighRate,HighDictionStart=highStart};
    }

    // Align a local pulse grid against accompaniment attacks only. Require both
    // regular recurrence and coverage. A weak estimate contributes no bonus.
    static double? BeatContrast(float[]? flux,List<int> p,int first,int count)
    {
        if(flux==null||count<10)return null;
        const double hop=Signal.PulseHop;
        int center=(int)Math.Round((p[first]*Step+1.5)/hop)-2;
        int left=Math.Max(1,center-340),right=Math.Min(flux.Length-1,center+340);
        if(right-left<300)return null;
        var sorted=flux[left..right];
        Array.Sort(sorted);
        double median=sorted[sorted.Length/2],top=sorted[(int)(sorted.Length*.98)];
        if(top<1||top<median*1.6)return null;
        var attack=new double[right-left];
        for(int k=left;k<right;k++)
            if(flux[k]>=flux[k-1]&&flux[k]>flux[k+1])
                attack[k-left]=Math.Clamp((flux[k]-median)/(top-median),0,1.5);
        double best=0,phase=0,period=0;
        // 70–180 BPM. Search at sub-frame precision to avoid drift.
        for(double beat=60/180d/hop;beat<=60/70d/hop;beat+=.125)
        {
            for(int origin=0;origin<beat;origin++)
            {
                double weight=0;
                int total=0,hits=0;
                for(double q=origin;q<attack.Length;q+=beat)
                {
                    double strength=0;
                    for(int i=Math.Max(0,(int)q-2);i<=Math.Min(attack.Length-1,(int)q+3);i++)
                        strength=Math.Max(strength,attack[i]*Math.Max(0,1-Math.Abs(i-q)/2.6));
                    total++;weight+=strength;
                    if(strength>.38)hits++;
                }
                if(hits<.62*total||weight<.54*total)continue;
                // When every other pulse fits equally well, prefer the grid
                // explaining more observed attacks over a half-time alias.
                double score=weight/total*Math.Pow(20/beat,.25);
                if(score>best){best=score;period=beat*hop;phase=(left+2+origin)*hop;}
            }
        }
        if(period==0)return null;
        // 4096-sample analysis frame is centered two hops after its start.
        // Estimate attacks shortly before the vowel peaks. Count beat crossings
        // with an offbeat attack and no new attack close to the pulse.
        int totalBeats=0,crossed=0;
        double start=p[first]*Step-.05,end=p[first+count-1]*Step-.05;
        int index=first;
        for(double b=phase+Math.Ceiling((start-phase)/period)*period;b<=end;b+=period)
        {
            while(index<first+count&&p[index]*Step-.05<b)index++;
            if(index==first||index==first+count)continue;
            double before=b-(p[index-1]*Step-.05),after=p[index]*Step-.05-b;
            totalBeats++;
            if(before>.16*period&&before<.70*period&&after>.14*period&&before+after<.48)crossed++;
        }
        return totalBeats>=3?crossed/(double)totalBeats:null;
    }
}
