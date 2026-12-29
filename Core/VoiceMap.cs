namespace SingTune.Core;

// The role classifier was trained on speech. Use agreement with a second,
// independent timbre model and repeated coherent turns, never a pitch cutoff.
internal sealed class VoiceMap
{
    readonly AcousticEvent[] events;
    readonly double[] affinity,other;
    readonly float[]? leadCenter,secondCenter;
    public bool Duet {get;}
    public bool Available=>events.Length>0;
    public readonly record struct Local(double Vocal,double Music,double Instrument,double Lead,double Second);
    public readonly record struct StemCheck(bool Valid,double Lead,double Second,double Role);
    static double Dot(float[] a,float[] b)
    {
        if(a.Length!=b.Length)return 0;
        double x=0;
        for(int j=0;j<a.Length;j++)x+=a[j]*b[j];
        return x;
    }
    public VoiceMap(Signal signal,double reference,bool femalePart=false)
    {
        var turns=signal.Evidence?.Turns??[];
        events=signal.Evidence?.Events??[];
        int n=turns.Length;
        affinity=new double[n];other=new double[n];
        if(n==0||events.Length==0)return;
        var anchor=new List<int>();
        for(int i=0;i<n;i++)
        {
            int count=0;
            if(turns[i].Vector.Length==0)continue;
            for(int j=i*90;j<Math.Min(i*90+120,signal.Hz.Length);j++)
                if(signal.Confidence[j]>.55&&signal.Share[j]>.16&&signal.Level[j]>.18*reference)count++;
            if(count>=32 && events.Skip(i*3).Take(3).Sum(x=>x.Vocal)>.165)anchor.Add(i);
        }
        float[] Center(IEnumerable<int> indices)
        {
            var sum=new float[192];
            foreach(int i in indices)
                for(int j=0;j<sum.Length;j++)sum[j]+=turns[i].Vector[j];
            double mag=Math.Sqrt(Dot(sum,sum));
            if(mag>1e-5)for(int j=0;j<sum.Length;j++)sum[j]/=(float)mag;
            return sum;
        }
        var common=Center(anchor);
        if(anchor.Count>=12)
        {
            var mainAnchor=anchor.Where(i=>Dot(turns[i].Vector,common)>.48).ToArray();
            if(mainAnchor.Length*2>=anchor.Count)common=Center(mainAnchor);
        }
        for(int i=0;i<n;i++)affinity[i]=anchor.Count>=5?Dot(turns[i].Vector,common):.55;
        var a=anchor.Where(i=>turns[i].Role>.30).ToArray();
        var b=anchor.Where(i=>turns[i].Role< -1.30).ToArray();
        if(a.Length<5||b.Length<5)return;
        var male=Center(a);var female=Center(b);
        double Lead(int i)=>Dot(male,turns[i].Vector);
        double Second(int i)=>Dot(female,turns[i].Vector);
        for(int pass=0;pass<3;pass++)
        {
            var m=a.Where(i=>Lead(i)-Second(i)>.07).ToArray();
            var f=b.Where(i=>Second(i)-Lead(i)>.07).ToArray();
            if(m.Length<4||f.Length<4)return;
            male=Center(m);female=Center(f);
        }
        var sharpM=a.Where(i=>Lead(i)-Second(i)>.14).ToArray();
        var sharpF=b.Where(i=>Second(i)-Lead(i)>.14).ToArray();
        if(sharpM.Length>=5&&sharpF.Length>=5)
        {
            var sm=Center(sharpM);var sf=Center(sharpF);
            if(Dot(sm,sf)<Dot(male,female)){male=sm;female=sf;}
        }
        if(Dot(male,female)>.74)return;
        int[] core=new int[n];
        foreach(int i in anchor)
        {
            var m=Lead(i);var f=Second(i);
            if(m>.55&&m-f>.18&&turns[i].Role>-.30)core[i]=1;
            if(f>.55&&f-m>.18&&turns[i].Role<-.80)core[i]=-1;
        }
        // A run of three frames covers 4.8 s. Require multiple changes of singer
        // or two particularly long, separate blocks. A falsetto flourish is insufficient.
        int prev=0,prevEnd=-10,swaps=0,fast=0,maleCount=0,femaleCount=0,longM=0,longF=0;
        for(int i=0;i<n;)
        {
            int t=i++,part=core[t];
            if(part==0)continue;
            while(i<n&&core[i]==part)i++;
            if(i-t<3)continue;
            if(part>0){maleCount+=i-t;longM=Math.Max(longM,i-t);}
            else{femaleCount+=i-t;longF=Math.Max(longF,i-t);}
            if(prev==-part){swaps++;if(t-prevEnd<=4)fast++;}
            prev=part;prevEnd=i;
        }
        if(maleCount<6||femaleCount<6||!(swaps>=2&&fast>=2||longM>=8&&longF>=8&&swaps>0))
        {
            // A duet with separate solo verses and heavy chorus overlap can have brief
            // breath or phrasing gaps inside each singer's blocks and longer transitions
            // between turns. Group same-part core frames across up to 2 neutral frames
            // while still requiring distinct, role-consistent timbre clusters on both sides.
            int blockM=0,blockF=0,bestM=0,bestF=0,blockSwaps=0,prevBlock=0;
            for(int i=0;i<n;)
            {
                int part=core[i];
                if(part==0){i++;continue;}
                int count=1,last=i++;
                while(i<n&&i-last<=3)
                {
                    if(core[i]==-part)break;
                    if(core[i]==part){count++;last=i;}
                    i++;
                }
                if(count<4)continue;
                if(part>0){blockM+=count;bestM=Math.Max(bestM,count);}
                else{blockF+=count;bestF=Math.Max(bestF,count);}
                if(prevBlock==-part)blockSwaps++;
                prevBlock=part;
            }
            var tMale=anchor.Where(i=>Lead(i)>.55&&Lead(i)-Second(i)>.18).ToArray();
            var tFemale=anchor.Where(i=>Second(i)>.55&&Second(i)-Lead(i)>.18).ToArray();
            int runM=0,runF=0,bestRunM=0,bestRunF=0,runSwaps=0,prevRun=0;
            for(int i=0;i<n;)
            {
                int t=i++,part=core[t];
                if(part==0)continue;
                while(i<n&&core[i]==part)i++;
                if(i-t<2)continue;
                if(part>0){runM+=i-t;bestRunM=Math.Max(bestRunM,i-t);}
                else{runF+=i-t;bestRunF=Math.Max(bestRunF,i-t);}
                if(prevRun==-part)runSwaps++;
                prevRun=part;
            }
            bool coherentBlocks=blockM>=10&&blockF>=10&&bestM>=8&&bestF>=8&&blockSwaps>=2&&
                tMale.Length>=10&&tFemale.Length>=10&&
                tMale.Average(i=>turns[i].Role)>=.20&&tFemale.Average(i=>turns[i].Role)<=-.90&&
                tFemale.Count(i=>turns[i].Role>.30)*10<=tFemale.Length&&
                tMale.Count(i=>turns[i].Role<-1.30)*6<=tMale.Length;
            bool distinctAlternation=Dot(male,female)<=.56&&
                runM>=6&&runF>=6&&bestRunM>=3&&bestRunF>=3&&runSwaps>=3&&
                tMale.Length>=8&&tFemale.Length>=8&&
                tMale.Average(i=>turns[i].Role)>=.20&&tFemale.Average(i=>turns[i].Role)<=-.90&&
                tFemale.Count(i=>turns[i].Role>.30)*4<=tFemale.Length&&
                tMale.Count(i=>turns[i].Role<-1.30)*6<=tMale.Length&&
                anchor.Where(i=>core[i]==1).Average(i=>Lead(i)-Second(i))>=.25&&
                anchor.Where(i=>core[i]==-1).Average(i=>Second(i)-Lead(i))>=.25;
            if(coherentBlocks||distinctAlternation)swaps=coherentBlocks?blockSwaps:runSwaps;
            else
            {
            // The speech classifier can lose the same singer on high sustained
            // notes. Test a second, stricter pattern of repeated timbre changes.
            // Only the two original confident clusters can seed this pass.
            if(a.Length<8||b.Length<8)return;
            for(int pass=0;pass<10;pass++)
            {
                var m=anchor.Where(i=>Lead(i)-Second(i)>.09).ToArray();
                var f=anchor.Where(i=>Second(i)-Lead(i)>.09).ToArray();
                if(m.Length<12||f.Length<12)return;
                male=Center(m);female=Center(f);
            }
            if(Dot(male,female)>.68)return;
            Array.Clear(core);
            foreach(int i in anchor)
            {
                double m=Lead(i),f=Second(i);
                if(m>.50&&m-f>.14)core[i]=1;
                if(f>.50&&f-m>.14)core[i]=-1;
            }
            var maleFrames=anchor.Where(i=>core[i]==1).ToArray();
            var femaleFrames=anchor.Where(i=>core[i]==-1).ToArray();
            // This fallback recovers a male line occasionally labelled female.
            // The other cluster must be independently supported throughout:
            // two different registers of one singer can also alternate.
            if(maleFrames.Length<12||femaleFrames.Length<12)return;
            double mRole=maleFrames.Average(i=>turns[i].Role);
            double fRole=femaleFrames.Average(i=>turns[i].Role);
            if(fRole> -1.30||mRole-fRole<.45||maleFrames.Count(i=>turns[i].Role>.30)<4||
               femaleFrames.Count(i=>turns[i].Role< -1.30)*2<femaleFrames.Length)return;
            prev=swaps=0;
            for(int i=0;i<n;)
            {
                int start=i,part=core[i++];
                while(i<n&&core[i]==part)i++;
                if(part==0||i-start<4)continue;
                if(prev==-part)swaps++;
                prev=part;
            }
            if(swaps<3)return;
            }
        }
        // One spoken guest verse can sound like a change of singer, especially
        // with a high lead. Check melodic stability on BOTH sides of a short
        // turn sequence, independent of the absolute pitch of either singer.
        double Sustained(int part)
        {
            int total=0,supported=0;
            for(int i=0;i<n;i++)
            {
                if(core[i]!=part)continue;
                int last=Math.Min(i*90+105,signal.Hz.Length);
                for(int j=i*90+15;j<last;j++)
                {
                    if(signal.Confidence[j]<.55||signal.Level[j]<reference*.14||signal.Share[j]<.14||signal.Hz[j]<=0)continue;
                    total++;
                    int stable=0;
                    double pitch=Pitch.Midi(signal.Hz[j]);
                    for(int k=Math.Max(0,j-9);k<Math.Min(signal.Hz.Length,j+10);k++)
                        if(signal.Confidence[k]>.65&&signal.Hz[k]>0&&Math.Abs(Pitch.Midi(signal.Hz[k])-pitch)<.8)stable++;
                    if(stable>=13)supported++;
                }
            }
            return supported/(double)Math.Max(1,total);
        }
        if(swaps<=2)
        {
            double aRate=Sustained(1),bRate=Sustained(-1);
            if(Math.Min(aRate,bRate)<.22 && Math.Min(aRate,bRate)*2<Math.Max(aRate,bRate))return;
        }
        Duet=true;
        male=Center(anchor.Where(i=>core[i]==1));
        female=Center(anchor.Where(i=>core[i]==-1));
        leadCenter=femalePart?female:male;
        secondCenter=femalePart?male:female;
        for(int i=0;i<n;i++)
        {
            affinity[i]=femalePart?Second(i):Lead(i);
            other[i]=femalePart?Lead(i):Second(i);
        }
    }

    public StemCheck StemAt(Timbre[]? turns,int frame)
    {
        if(turns==null||turns.Length==0||leadCenter==null||secondCenter==null)return default;
        double x=Math.Clamp((frame-60)/90d,0,turns.Length-1);
        int l=(int)x,h=Math.Min(l+1,turns.Length-1);
        bool lv=turns[l].Vector.Length>0,hv=turns[h].Vector.Length>0;
        if(!lv&&!hv)return default;
        double lL=lv?Dot(leadCenter,turns[l].Vector):0,lS=lv?Dot(secondCenter,turns[l].Vector):0,lR=turns[l].Role;
        double hL=hv?Dot(leadCenter,turns[h].Vector):0,hS=hv?Dot(secondCenter,turns[h].Vector):0,hR=turns[h].Role;
        if(lv&&!hv)return new(true,lL,lS,lR);
        if(!lv&&hv)return new(true,hL,hS,hR);
        if(l==h)return new(true,lL,lS,lR);
        double wl=h-x,wh=x-l;
        return new(true,lL*wl+hL*wh,lS*wl+hS*wh,lR*wl+hR*wh);
    }

    public Local At(int frame)
    {
        if(!Available)return new(1,0,0,1,0);
        // Average sound-event scores locally. A low singing score alone is not a veto.
        int k=Math.Clamp((frame+15)/30-1,0,events.Length-1);
        var a=events[Math.Max(0,k-1)];var b=events[k];var c=events[Math.Min(events.Length-1,k+1)];
        double x=Math.Clamp((frame-60)/90d,0,Math.Max(0,affinity.Length-1));
        int l=(int)x,h=Math.Min(l+1,affinity.Length-1);
        double Interpolate(double[] array,double fallback)=>array.Length==0?fallback:array[l]*(h-x)+array[h]*(x-l)+(h==l?array[l]:0);
        return new((a.Vocal+2*b.Vocal+c.Vocal)/4,(a.Music+2*b.Music+c.Music)/4,
            (a.Instrument+2*b.Instrument+c.Instrument)/4,Interpolate(affinity,.55),Interpolate(other,0));
    }
}
