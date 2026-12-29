using System.Text.Json.Serialization;

namespace SingTune.Core;

public sealed record Note(int Key,double Start,double End,double Seconds,double Confidence, double Strength,bool Doubtful)
{
    public string Label=>Pitch.Name(Key);
    public double Middle=>(Start+End)*.5;
}
public sealed record Band(int Key,double Seconds,int Count);
public sealed record Metric(string Name, double Value, int Limit, string Detail, double? At);
public sealed record Finding(string Title,string Text,double Time);
public sealed class Report
{
    public const int Revision=8;
    [JsonInclude] internal int[] Nuclei {get;set;}=[];
    [JsonInclude] internal ScoringData? Evidence {get;set;}
    [JsonInclude] internal Report? FemalePart {get;set;}
    public bool FemaleVoice {get;init;}
    [JsonIgnore] public string Voice=>FemaleVoice?"女声":"男声";
    [JsonIgnore] public string Partner=>FemaleVoice?"男声":"女声";
    [JsonIgnore] public VocalProfile Profile {get;internal set;}=VocalProfile.Male;
    Report? original;
    internal Report Original=>original??this;

    // Project from the same immutable measurements on every switch. Only the
    // canonical report is written to disk, including after a path change.
    public Report For(VocalProfile profile)
    {
        var source=Original;
        if(source.Version!=Revision||profile.Mode==VoiceMode.Male)return source;
        var part=source.IsDuet&&profile.FemalePart
            ?source.FemalePart??throw new InvalidDataException("对唱缺少女声报告。"):source;
        var result=(Report)part.MemberwiseClone();
        result.original=source;
        result.FemalePart=null;
        result.Profile=profile;
        result.High=result.Above(profile.HighKey);
        result.UpdateDiction();
        if(result.Evidence!=null)Analyzer.Score(result,result.Evidence);
        return result;
    }
    internal void UpdateDiction()
    {
        if(Diction!=null)Diction=DictionMeter.WithRegister(Diction,Nuclei,Contour,Duration,Profile);
    }
    public int Version {get;init;}=Revision;
    public double Duration {get;init;}
    public bool IsDuet {get;set;}
    public bool UsedSeparator {get;set;}
    public double PartnerTime {get;set;}
    public double OverlapTime {get;set;}
    public double SecondTime {get;set;}
    public double InstrumentTime {get;set;}
    public double RepairedTime {get;set;}
    public double ConflictTime {get;set;}
    public ReviewClip[] Review {get;set;}=[];
    public string Scope=>IsDuet?"对唱 · "+Voice:"主旋律";
    public double Sung {get;set;}
    public int? Score {get;set;}
    public int? SustainedMinimum {get;set;}
    public string Grade=>Score switch {null=>"暂不评分",<20=>"较轻松",<40=>"较易",<60=>"中等",<80=>"较难",_=>"很难"};
    public string Quality {get;set;}="信息不足";
    public string Warning {get;set;}="";
    public Note? Peak {get;set;}
    public Note? Bottom {get;set;}
    public Note[] Doubts {get;set;}=[];
    public int Q25 {get;set;}
    public int Q75 {get;set;}
    public double High {get;set;}
    public double Ratio=>Sung>0?High/Sung:0;
    public double Longest {get;set;}
    public double LongestAt {get;set;}
    public double DenseAt {get;set;}
    public double DenseSeconds {get;set;}
    public double Phrase90 {get;set;}
    public double Leaps {get;set;}
    public double PassaggioLeaps {get;set;}
    public double Changes {get;set;}
    public double? ChestHighShare {get;set;}
    public double? SoftPassaggioShare {get;set;}
    public DictionStats? Diction {get;set;}
    public double Coverage=>Duration>0?Sung/Duration:0;
    public Band[] Bands {get;set;}=[];
    public Metric[] Metrics {get;set;}=[];
    public Finding[] Findings {get;set;}=[];
    // MIDI cents at 16 ms, zero denotes a gap. Negative values indicate doubtful detections.
    public short[] Contour {get;set;}=[];
    public double Above(int key)=>Bands.Where(b=>b.Key>=key).Sum(b=>b.Seconds);
    public string Range=>Bottom==null||Peak==null?"—":Bottom.Label+" – "+Peak.Label;
    public string Usual=>Q25==0?"—":Pitch.Name(Q25)+" – "+Pitch.Name(Q75);
}
public static class Pitch
{
    static readonly string[] Names=["C","C♯","D","D♯","E","F","F♯","G","G♯","A","A♯","B"];
    public static string Name(int note)=>note>0?Names[note%12]+(note/12-1):"—";
    public static double Hz(double key)=>440*Math.Pow(2,(key-69)/12);
    public static double Midi(double hz)=>69+12*Math.Log2(hz/440);
    public static string Time(double sec)=>$"{(int)Math.Max(0,sec)/60:00}:{(int)Math.Max(0,sec)%60:00}";
}
public static class Analyzer
{
    const double Step=Signal.Hop;
    static double Quantile(IEnumerable<double> values,double q)
    {
        var a=values.Order().ToArray();
        return a.Length==0?0:a[(int)Math.Round(q*(a.Length-1))];
    }
    static double Ramp(double value,double a,double b)=>Math.Clamp((value-a)/(b-a),0,1);
    // Nonlinear vocal load tailored to untrained adult male physiology:
    // starts rising at the first passaggio (D4/D#4/E4) to capture sustained
    // passaggio soaking, steepens across F4->A4, and tapers A#4->D5 (falsetto allowed).
    public static double PitchLoad(double midi)=>midi switch
    {
        <=61=>0,
        <=62=>.06*(midi-61),
        <=64=>.06+.20*(midi-62)/2,
        <=67=>.26+.39*(midi-64)/3,
        <=70=>.65+.25*(midi-67)/3,
        <=74=>.90+.10*(midi-70)/4,
        _=>1
    };
    static double PeakCurve(double midi)=>midi switch
    {
        <=63=>0,
        <=65=>.22*(midi-63)/2,
        <=69=>.22+.52*(midi-65)/4,
        <=72=>.74+.18*(midi-69)/3,
        <=76=>.92+.08*(midi-72)/4,
        _=>1
    };
    internal static double Reference(Signal s)=>Quantile(s.Level.Select(x=>(double)x),.9);
    public static Report Analyze(Signal signal,Action<List<Note>,int[]>? capture=null)
    {
        var result=AnalyzePart(signal,false,capture);
        if(result.IsDuet)result.FemalePart=AnalyzePart(signal,true,null);
        return result;
    }
    static Report AnalyzePart(Signal signal,bool female,Action<List<Note>,int[]>? capture)
    {
        int n=signal.Hz.Length;
        var curve=new short[n];
        var r=new Report {Duration=signal.Duration,Contour=curve,FemaleVoice=female,Profile=female?VocalProfile.Female:VocalProfile.Male};
        var raw=new double[n];
        double reference=Reference(signal);
        double floor=Math.Max(.0007,reference*.075);
        for(int i=0;i<n;i++)
            if(signal.Hz[i] is >60 and <1250 && signal.Confidence[i]>=.50 && signal.Level[i]>=floor && signal.Share[i]>.105)
                raw[i]=Pitch.Midi(signal.Hz[i]);
        var guard=new PitchGuard(signal,reference,raw,r);
        signal=guard.Selected;
        var filtered=new double[n];
        Span<double> buffer=stackalloc double[9];
        for(int i=0;i<n;i++)
        {
            if(raw[i]==0)continue;
            int k=0;
            for(int j=Math.Max(0,i-4);j<=Math.Min(i+4,n-1);j++)
                if(raw[j]!=0)buffer[k++]=raw[j];
            if(k<4) continue;
            buffer[..k].Sort();
            filtered[i]=buffer[k/2];
        }
        // Estimate the main register from loud, well-supported fragments. Do not coerce
        // notes into a male octave. Outliers are explicitly retained for audition.
        var main=Enumerable.Range(0,n).Where(i=>filtered[i]>0&&signal.Level[i]>reference*.22&&signal.Confidence[i]>.65).Select(i=>filtered[i]).ToArray();
        double upper=Quantile(main,.75),lower=Quantile(main,.25);
        var notes=new List<Note>();var suspects=new List<Note>();
        int[] centers=new int[n]; int a=0;
        while(a<n)
        {
            if(filtered[a]<=0){a++;continue;}
            int last=a,num=0;
            double sum=0,prob=0,vol=0,share=0,referenceKey=Math.Round(filtered[a]);
            for(int j=a;j<n&&j-last<=5;j++)
            {
                if(filtered[j]==0)continue;
                if(Math.Abs(filtered[j]-referenceKey)>.77 && num>0)break;
                last=j;num++;sum+=filtered[j];prob+=signal.Confidence[j];vol+=signal.Level[j];share+=signal.Share[j];
                referenceKey=.4*Math.Round(sum/num)+.6*(sum/num);
            }
            int key=(int)Math.Round(sum/num);
            double rel=vol/(num*Math.Max(.0001,reference));
            prob/=num;share/=num;
            double dist=Math.Max(key-upper,lower-key);
            bool strongUpper=key>upper && num>=52 && rel>=.53 && share>.50 && prob>=.90;
            bool odd=(dist>11.5 && !strongUpper) || (key>upper+9.0 && !strongUpper)
                || (dist>8.25 && (num<13||prob<.78||rel<.21||share<.23))
                || (dist>6&&(share<.175||rel<.13||prob<.59))
                || (key>upper+5 && rel<.20)
                || (key>=74&&(prob<.7||share<.22||rel<.19)) || (share<.15 && rel<.19);
            var flag=num>=4?guard.Suspect(a,last,key,upper,prob,rel,share):ActionKind.Kept;
            bool instrument=flag==ActionKind.Instrument;
            odd|=flag==ActionKind.Conflict;
            var ev=new Note(key,a*Step,(last+1)*Step,num*Step,prob,rel,odd);
            if(num>=4&&!instrument)
            {
                if(odd)suspects.Add(ev);else notes.Add(ev);
                for(int j=a;j<=last;j++)
                {
                    if(filtered[j]==0)continue;
                    curve[j]=(short)(Math.Round(Math.Clamp(raw[j],filtered[j]-1.3,filtered[j]+1.3)*100)*(odd?-1:1));
                    if(!odd) centers[j]=key;
                }
            }
            a=last+1;
        }
        guard.Summarize(r);
        // Brief but repeated notes can be genuine. A solitary flicker must not set an extremum.
        var durations=notes.GroupBy(v=>v.Key).ToDictionary(g=>g.Key,g=>g.Sum(v=>v.Seconds));
        var solid=notes.Where(v=>v.Confidence>=.62 && v.Strength>=.135 &&
            (v.Seconds>=.12||v.Seconds>=.09&&durations[v.Key]>.36) &&
            (durations[v.Key]>=.30 || (v.Key<upper+4 && v.Key>lower-5))).ToArray();
        if(solid.Length>0)
        {
            int max=solid.Max(v=>v.Key),min=solid.Min(v=>v.Key);
            var stray=notes.Where(x=>x.Key>max||x.Key<min).ToArray();
            foreach(var ev in stray)
            {
                for(int j=(int)Math.Round(ev.Start/Step);j<(int)Math.Round(ev.End/Step);j++){curve[j]=(short)-Math.Abs(curve[j]);centers[j]=0;}
                suspects.Add(ev with {Doubtful=true});
            }
            notes.RemoveAll(x=>x.Key>max||x.Key<min);
            bool ClearPeak(Note t)=>!guard.WeakFundamental(t)&&!(signal.VocalSamples is { } p&&AmbiguousPeak(p,t));
            var top=solid.Where(t=>t.Key==max).ToArray();
            var clearTop=top.Where(ClearPeak).ToArray();
            r.Peak=(clearTop.Length>0?clearTop:top).MaxBy(guard.PeakEvidence);
            r.Bottom=solid.Where(t=>t.Key==min).OrderByDescending(t=>t.Seconds*t.Confidence).First();
        }
        r.Doubts=suspects.Where(v=>v.Seconds>=.112&&v.Key>(r.Peak?.Key??0)).OrderByDescending(v=>v.Seconds*v.Confidence)
            .DistinctBy(v=>(int)(v.Start/3)).Take(5).OrderBy(v=>v.Start).ToArray();
        r.Sung=notes.Sum(v=>v.Seconds);
        r.Bands=notes.GroupBy(v=>v.Key).OrderBy(g=>g.Key).Select(g=>new Band(g.Key,g.Sum(x=>x.Seconds),g.Count())).ToArray();
        r.High=r.Above(r.Profile.HighKey);
        var distKeys=centers.Where(v=>v>0).Select(v=>(double)v).ToArray();
        r.Q25=(int)Quantile(distKeys,.25);r.Q75=(int)Quantile(distKeys,.75);
        double uncertainty=suspects.Sum(v=>v.Seconds)/Math.Max(.1,r.Sung);
        // A spoken passage can have detectable syllables but too little stable
        // melody for a song score. Keep the observation separate from that gate.
        int[] nuclei=[];
        if(reference>=.001)r.Diction=DictionMeter.Measure(signal,guard,curve,reference,out nuclei);
        r.Nuclei=nuclei;
        r.UpdateDiction();
        if(r.Peak==null||r.Sung<8||r.Coverage<.08||solid.Length<6||uncertainty>.35||reference<.001 ||
            Quantile(Enumerable.Range(0,n).Where(i=>centers[i]!=0).Select(i=>(double)signal.Share[i]),.5)<.19)
        {
            r.Warning=r.IsDuet?$"可辨认的{r.Voice}不足，未计入另一声部，暂不参加排名。":"可辨认的主唱不足，可能是间奏、伴奏或多声部重叠。保留检测结果，暂不参加排名。";
            if(r.Sung<2||solid.Length<3){r.Peak=null;r.Bottom=null;}
            return r;
        }
        r.Quality=uncertainty>.075||r.Coverage<.22||notes.Average(v=>v.Confidence)<.70?"需留意":"可参考";
        capture?.Invoke(notes,centers);
        if(r.Quality=="需留意")r.Warning="部分主唱不够清晰，建议回听高音与存疑位置。";
        r.Evidence=guard.Capture(notes,centers,r.Peak,reference);
        Score(r,r.Evidence);
        if(r.Peak.Key-r.Q75>=12 || guard.WeakFundamental(r.Peak) ||
            signal.VocalSamples is { } pcm && AmbiguousPeak(pcm,r.Peak))
        {
            r.Quality="需留意";
            r.Warning="最高音偏离常用音区或基频证据不够明确。请点击最高音回听，留意和声、乐器或倍频。";
        }
        if(r.IsDuet)
        {
            r.Quality="需留意";
            r.Warning=$"检测到疑似男女对唱。只计可辨认的{r.Voice}，无法确认的重唱片段未计分。";
        }
        return r;
    }

    // Check the strongest candidate against the periods of lower fundamentals.
    // A competing periodicity is a reason to listen, not proof of an octave error.
    internal static bool AmbiguousPeak(float[] samples,Note peak)
    {
        double period=16000/Pitch.Hz(peak.Key);
        Span<double> sums=stackalloc double[3];sums.Clear();
        int count=0;
        for(int i=(int)Math.Round(peak.Start*16000);i<peak.End*16000;i+=256)
        {
            if(i<512||i+512>samples.Length)continue;
            count++;
            for(int mult=1;mult<=3;mult++)
            {
                double best=0;
                for(int lag=(int)Math.Round(period*mult*.955);lag<=Math.Round(period*mult*1.045);lag++)
                {
                    double aa=0,bb=0,ab=0;
                    for(int j=i-512;j+lag<i+512;j++)
                    {
                        double a=samples[j],b=samples[j+lag];
                        aa+=a*a;bb+=b*b;ab+=a*b;
                    }
                    best=Math.Max(best,ab/Math.Sqrt(aa*bb+1e-18));
                }
                sums[mult-1]+=best;
            }
        }
        double competitor=Math.Max(sums[1],sums[2]);
        double floor=peak.Confidence>=.85&&competitor<=sums[0]?.55:.70;
        return count>0&&(sums[0]<floor*count || competitor-sums[0]>.05*count);
    }

    // Use the same effort proxy for all singers, evaluated in the selected register.
    static double Effort(double key,double chest)
    {
        if(chest<0||key<64)return 1;
        double belt=.06*Ramp(chest,.65,1);
        double soft=.14*Ramp(.55-chest,0,.55);
        double pass=1+Ramp(key,63,66)*(belt+soft);
        double upper=1+Ramp(key,70,72)*(.20*chest-.14);
        if(key<=69)return pass;
        if(key>=71)return upper;
        double bridge=.5*pass+.5*(1+.20*chest-.14);
        return key<=70?pass+(bridge-pass)*(key-69):bridge+(upper-bridge)*(key-70);
    }

    internal static void Score(Report r,ScoringData data)
    {
        var profile=r.Profile;
        var notes=data.Notes;
        var key=data.Centers;
        int highKey=profile.HighKey;
        r.Longest=r.LongestAt=r.DenseAt=r.DenseSeconds=0;
        r.SustainedMinimum=null;
        int highCount=0,passCount=0,softCount=0;
        double chestSum=0;
        var counts=new int[128];
        var frameLoads=new double[key.Length];
        double weighted=0,maxWindow=0,window=0,held=0;
        int last=-100,from=0,actual=0,win=(int)Math.Round(15/Step);
        for(int i=0;i<key.Length;i++)
        {
            double pitch=profile.Register(key[i]),chest=data.Strength[i];
            if(key[i]>0)
            {
                counts[key[i]]++;
                if(chest>=0&&key[i]>=highKey){highCount++;chestSum+=chest;}
                if(chest>=0&&pitch is >=64 and <=69){passCount++;if(chest<.48)softCount++;}
            }
            double load=key[i]>0?PitchLoad(pitch)*Effort(pitch,chest)*Step:0;
            frameLoads[i]=load;
            weighted+=load;window+=load;
            if(key[i]>=highKey)actual++;
            if(i>=win)
            {
                window-=frameLoads[i-win];
                if(key[i-win]>=highKey)actual--;
            }
            if(window>maxWindow)
            {
                maxWindow=window;r.DenseAt=Math.Max(0,i-win+1)*Step;
                r.DenseSeconds=actual*Step;
            }
            if(key[i]>=highKey)
            {
                if((i-last-1)*Step>.12){held=0;from=i;}
                held+=Step;last=i;
                if(held>r.Longest){r.Longest=held;r.LongestAt=from*Step;}
            }
            else if(key[i]>0)last=-100;
        }
        r.ChestHighShare=highCount>=12?chestSum/highCount:null;
        r.SoftPassaggioShare=passCount>=18?softCount/(double)passCount:null;

        // Split phrases at 0.25 s (realistic pop catch-breath threshold) and weight
        // phonation by pitch load to reflect increased subglottal air expenditure.
        // Also track uninterrupted breath chains lacking a 0.65 s full-breath pause.
        var phrases=new List<(double Start,double Duration,double Effort,double Elapsed)>();
        double start=notes[0].Start,prevEnd=0,voice=0,phraseEffort=0,leapTime=0,bestLeapScore=0;
        double chainEffort=0,maxChainEffort=0,chainStart=notes[0].Start,bestChainStart=notes[0].Start;
        int leaps=0,passaggioLeaps=0,changes=0,biggest=0;
        double weightedLeaps=0,weightedChanges=0;
        Note? stable=null;
        foreach(var note in notes)
        {
            double gap=voice>0?note.Start-prevEnd:0;
            if(voice>0&&gap>=.25)
            {
                phrases.Add((start,voice,phraseEffort,prevEnd-start));
                start=note.Start;voice=0;phraseEffort=0;stable=null;
                if(gap>=.65)
                {
                    if(chainEffort>maxChainEffort){maxChainEffort=chainEffort;bestChainStart=chainStart;}
                    chainEffort=0;chainStart=note.Start;
                }
            }
            double noteEffort=note.Seconds*(1+.85*profile.Load(note.Key));
            voice+=note.Seconds;
            phraseEffort+=noteEffort;
            chainEffort+=noteEffort;
            if(note.Seconds>=.112)
            {
                if(stable!=null&&note.Start-stable.End<.4)
                {
                    int delta=Math.Abs(stable.Key-note.Key);
                    if(delta>0)
                    {
                        int hi=Math.Max(stable.Key,note.Key);
                        changes++;
                        weightedChanges+=.45+1.15*profile.Load(hi);
                    }
                    if(delta<=16||Math.Min(stable.Seconds,note.Seconds)>=.224)
                    {
                        if(delta>=7)
                        {
                            int hi=Math.Max(stable.Key,note.Key);
                            leaps++;
                            double stepW=.55+.90*Ramp(delta,6,12);
                            double regW=profile.Register(hi)<=63?.35:.65+1.15*profile.Load(hi);
                            bool upPassaggio=profile.Register(stable.Key)<=63&&note.Key>=highKey;
                            bool downPassaggio=stable.Key>=highKey&&profile.Register(note.Key)<=63;
                            if(upPassaggio||downPassaggio)passaggioLeaps++;
                            double dirW=upPassaggio?1.35:downPassaggio?1.10:1.0;
                            double score=stepW*regW*dirW;
                            weightedLeaps+=score;
                            if(score>bestLeapScore||(score==bestLeapScore&&delta>biggest))
                            {
                                bestLeapScore=score;biggest=delta;leapTime=stable.Start;
                            }
                        }
                    }
                }
                stable=note;
            }
            prevEnd=note.End;
        }
        phrases.Add((start,voice,phraseEffort,prevEnd-start));
        if(chainEffort>maxChainEffort){maxChainEffort=chainEffort;bestChainStart=chainStart;}
        r.Leaps=leaps*60/r.Sung;
        r.PassaggioLeaps=passaggioLeaps*60/r.Sung;
        r.Changes=changes/r.Sung;
        r.Phrase90=Quantile(phrases.Select(p=>p.Duration),.9);
        double phraseEffort90=Quantile(phrases.Select(p=>p.Effort),.9);
        var longest=phrases.MaxBy(p=>p.Effort);
        var peak=r.Peak!;
        var bottom=r.Bottom!;
        int total=counts.Sum();
        double Percentile(double p)
        {
            int index=(int)Math.Round(p*(total-1));
            for(int i=0;i<counts.Length;i++)if((index-=counts[i])<0)return i;
            throw new InvalidDataException("无法读取音高分布。");
        }
        double p01=Percentile(.01),p99=Percentile(.99);
        double central90=Percentile(.95)-Percentile(.05);
        double span=peak.Key-bottom.Key;
        double active=notes[^1].End-notes[0].Start;
        double mean=weighted/r.Sung;
        double excess=maxWindow-.65*weighted/active*Math.Min(15,active);

        double loadIndex=.70*Ramp(mean,0,.40)+.30*Math.Min(1,Math.Log(1+weighted/8)/Math.Log(8));
        double density=.58*Ramp(excess,0,7)+.42*Ramp(r.Longest,0,6);
        double peakVal=Math.Min(1,PeakCurve(profile.Register(peak.Key))*(profile.Register(peak.Key)>=71?data.PeakStrength:1));
        double ceiling=.65*peakVal+.35*profile.Load(p99);
        double breadth=.55*Ramp(span,11,25)+.28*Ramp(p99-p01,9,22)+.17*Ramp(central90,8,20);
        double depth=.55*Ramp(50-profile.Register(bottom.Key),0,8)+.45*Ramp(52-profile.Register(p01),0,8);
        double weightedLeapRate=weightedLeaps*60/r.Sung;
        double weightedChangeRate=weightedChanges/r.Sung;
        double movement=.65*Ramp(weightedLeapRate,0,14)+.35*Ramp(weightedChangeRate,.7,2.6);
        double breathIndex=.70*Ramp(phraseEffort90,2.2,8.8)+.30*Ramp(maxChainEffort,6,26);
        double breathAt=Ramp(maxChainEffort,6,26)>Ramp(phraseEffort90,2.2,8.8)?bestChainStart:longest.Start;
        string chestNote=r.SoftPassaggioShare is >=.35
            ?$" 换声区约 {r.SoftPassaggioShare.Value:P0} 偏轻声弱混，对声带精细闭合要求高。"
            :r.ChestHighShare is double cs?$" 高音区强闭合比例约 {cs:P0}。":"";
        double? dictionAt=r.Diction==null?null:(r.Diction.HighPoints>r.Diction.SpeedPoints&&r.Diction.HighDictionStart is double hs?hs:r.Diction.Start);
        // Vocology-calibrated budgets (Revision 6):
        // High register 54 (26 + 18 + 10), Range & low 12 (7 + 5),
        // Register-weighted melody 12, Breath & phrase 10, Diction & rhythm 12.
        static Metric Part(string name,int limit,double fraction,string detail,double at)=>
            new(name,limit*fraction,limit,detail,at);
        r.Metrics=[
            Part("高音负担",26,loadIndex,$"{Pitch.Name(highKey)} 及以上 {r.High:F1} 秒（占 {r.Ratio:P1}），{Pitch.Name(profile.PassKey)} 及以上 {r.Above(profile.PassKey):F1} 秒。按换声区非线性负荷与强唱/弱混控制加权。{chestNote}",r.DenseAt),
            Part("高音密度",18,density,$"考虑相对全曲更集中的 15 秒，连续高音最长 {r.Longest:F1} 秒",r.Longest>0?r.LongestAt:r.DenseAt),
            Part("最高音",10,ceiling,$"{peak.Label} · 持续 {peak.Seconds:F2} 秒，另参考第 99 百分位 {Pitch.Name((int)p99)}",peak.Start),
            Part("低音与跨度",12,(7*breadth+5*depth)/12,$"跨度 7 分（完整 {span:F0} 半音，中间 98% 跨 {p99-p01:F0}），低音 5 分（最低 {bottom.Label}，第 1 百分位 {Pitch.Name((int)p01)}）。",bottom.Start),
            Part("旋律变化",12,movement,$"每分钟 {r.Leaps:F1} 次大跳（其中跨换声区 {r.PassaggioLeaps:F1} 次），每秒 {r.Changes:F1} 次换音，按音区加权。",leapTime),
            Part("长句负担",10,breathIndex,$"0.25 秒气口分句，较长乐句纯发声约 {r.Phrase90:F1} 秒（高音耗气加权 {phraseEffort90:F1}），连续紧促段耗气 {maxChainEffort:F1}。",breathAt),
            new("吐字与节奏",r.Diction?.Points??0,12,r.Diction?.Summary??"可靠的发音线索不足，本项未加分。",dictionAt)];
        // A narrow melody sung entirely in the extreme upper register can still
        // be demanding. Apply a minimum, never an additive second charge.
        double sum=r.Metrics.Sum(m=>m.Value);
        double sustained=100*Math.Min(1,mean)*Math.Min(1,weighted/30);
        if(Math.Round(sustained,MidpointRounding.AwayFromZero)>Math.Round(sum,MidpointRounding.AwayFromZero))
            r.SustainedMinimum=(int)Math.Round(sustained,MidpointRounding.AwayFromZero);
        r.Score=(int)Math.Round(Math.Max(sum,sustained),MidpointRounding.AwayFromZero);
        var findings=new List<Finding>();
        foreach(var m in r.Metrics.OrderByDescending(m=>m.Value).Where(x=>x.Value>=1))
        {
            var f=m.Name switch{
                "高音负担"=>new Finding("高音最集中的 15 秒",$"这个片段中有 {r.DenseSeconds:F1} 秒达到 {Pitch.Name(highKey)} 或更高。全曲高音占比 {r.Ratio:P1}。{chestNote}",r.DenseAt),
                "高音密度"=>new Finding("最长连续高音",$"在 {Pitch.Name(highKey)} 及以上连续演唱 {r.Longest:F1} 秒，留意这段的持续发声。",r.LongestAt),
                "旋律变化"=>new Finding("旋律起伏",$"每秒约 {r.Changes:F1} 次换音，每分钟约 {r.PassaggioLeaps:F1} 次跨换声区大跳，重点跳跃 {biggest} 个半音。",leapTime),
                "低音与跨度"=>new Finding("低音与跨度",$"最低可信音 {bottom.Label}，到最高音跨 {peak.Key-bottom.Key} 个半音。",bottom.Start),
                "长句负担"=>new Finding("长句与换气",$"较长乐句发声 {longest.Duration:F1} 秒（耗气加权 {longest.Effort:F1}），最长无从容气口连段耗气 {maxChainEffort:F1}。",breathAt),
                "吐字与节奏"=>new Finding("密集吐字",r.Diction!.Summary,dictionAt??r.Diction.Start),
                _=>new Finding("最高音",$"最高可信音 {peak.Label}，这次持续约 {peak.Seconds:F2} 秒。",peak.Start)
            };
            if(findings.All(x=>Math.Abs(x.Time-f.Time)>1.2)) findings.Add(f);
        }
        r.Findings=findings.Take(3).ToArray();
    }
}
