using System.Numerics;
using SingTune.Core;
using NAudio.Wave;
static class Tests
{
    static int passed=0;
    static void Expect(bool ok,string msg)
    {
        if(!ok)throw new InvalidOperationException(msg);
        passed++;Console.WriteLine("PASS  "+msg);
    }
    static void GuardChecks()
    {
        const int turns=32,frames=turns*90;
        var scores=Enumerable.Repeat(.97f,frames).ToArray();
        var freq=Enumerable.Repeat(440f,frames).ToArray();
        var pcm=new float[frames*256];
        var confidence=Enumerable.Range(0,frames).Select(j=>j%360<352?.97f:0f).ToArray();
        var s=new Signal(frames*Signal.Hop,freq,confidence,scores,scores){VocalSamples=pcm};
        for(int i=0;i<pcm.Length;i++)pcm[i]=(float)(.44*Math.Sin(2*Math.PI*440*i/16000));
        var high=Analyzer.Analyze(s);
        Expect(high.Peak?.Key==69&&high.RepairedTime==0,"unambiguous high note stays high");
        for(int i=0;i<pcm.Length;i++)pcm[i]+=(float)(.25*Math.Sin(2*Math.PI*220*i/16000));
        var octave=Analyzer.Analyze(s);
        Expect(octave.Peak?.Key==57&&octave.RepairedTime>43,"persistent second harmonic with lower fundamental");
        for(int i=0;i<pcm.Length;i++)pcm[i]=(float)(.44*Math.Sin(2*Math.PI*440*i/16000));
        var instrument=Analyzer.Analyze(s with {Evidence=new([new(0,1,1)],[])});
        Expect(instrument.Score==null&&instrument.InstrumentTime>44,"instrumental residual without vocal evidence");
        Timbre Voice(int index,float logit)
        {
            var vec=new float[192];vec[index]=1;
            return new(logit,vec);
        }
        var events=Enumerable.Repeat(new AcousticEvent(1,0,0),3*turns).ToArray();
        var chorus=Enumerable.Range(0,turns).Select(i=>i/8%2==0?Voice(0,2):Voice(1,-2)).ToArray();
        var solo=chorus.Select(x=>Voice(0,x.Role)).ToArray();
        var one=Analyzer.Analyze(s with {Evidence=new(events,solo)});
        Expect(!one.IsDuet&&one.Peak?.Key==69,"alternating classifier without timbre change is still solo");
        // The synthetic male role sings the higher test tone.
        for(int i=0;i<frames;i++)if(i/720%2!=0)
        {
            freq[i]=220;
            for(int j=256*i;j<256*i+256;j++)pcm[j]=(float)(.44*Math.Sin(2*Math.PI*220*j/16000));
        }
        var duet=Analyzer.Analyze(s with {Evidence=new(events,chorus)});
        Expect(duet.IsDuet&&!duet.UsedSeparator&&duet.Peak?.Key==69&&duet.PartnerTime>18&&duet.Sung>16,"alternating roles with higher male part");
        var woman=duet.For(VocalProfile.Female);
        Expect(woman.FemaleVoice&&woman.Peak?.Key==57&&woman.PartnerTime>18&&woman.Sung>16,
            "female part selected independently of pitch order");
        Expect(Enumerable.Range(0,frames).Where(i=>i%720 is >120 and <600).All(i=>
            (i/720%2==0?woman:duet).Contour[i]<=0),"no other-singer notes in solo turns");
        Expect(duet.For(VocalProfile.Custom(38,74,true)).Contour.SequenceEqual(woman.Contour)&&
            woman.For(VocalProfile.Custom(38,74,false)).Contour.SequenceEqual(duet.Contour),
            "same custom limits, different duet parts");
        Expect(woman.For(VocalProfile.Male)==duet,"round trip keeps original duet");
        var interrupted=Enumerable.Range(0,turns).Select(i=>i/8%2==0?
            Voice(0,i%2==0?2:-.6f):Voice(1,-2)).ToArray();
        Expect(Analyzer.Analyze(s with {Evidence=new(events,interrupted)}).IsDuet,
            "repeated timbre blocks recover an intermittently labelled part");
        var registers=Enumerable.Range(0,turns).Select(i=>i/8%2==0?
            Voice(0,i%2==0?2:-.6f):Voice(1,i%2==0?-1.6f:.2f)).ToArray();
        Expect(!Analyzer.Analyze(s with {Evidence=new(events,registers)}).IsDuet,
            "alternating timbres require sustained independent role evidence");
        var separated=Analyzer.Analyze(s with {Evidence=new(events,chorus),MaleTrack=s});
        Expect(separated.UsedSeparator&&separated.PartnerTime>18&&separated.Review.Length>0,"stereo route and review clips");
        var partner=(float[])pcm.Clone();
        for(int j=0;j<frames;j++)
        {
            if(j/720%2==0||j%720<120||j%720>=600)continue;
            for(int k=j*256;k<(j+1)*256;k++)partner[k]*=j%10<6?1f:.03f;
        }
        var alternating=Analyzer.Analyze(s with {Evidence=new(events,chorus),VocalSamples=partner});
        var both=Analyzer.Analyze(s with {Evidence=new(events,solo),VocalSamples=partner});
        Expect(alternating.IsDuet&&alternating.Diction==duet.Diction&&both.Diction?.Rate>5,
            "fast syllables from the other singer excluded");
        Expect(alternating.For(VocalProfile.Female).Diction?.Rate>5,"female receives her own fast syllables");
        var guest=Enumerable.Range(0,turns).Select(i=>i is >=10 and <21?Voice(0,2):Voice(1,-2)).ToArray();
        for(int j=0;j<frames;j++)
        {
            freq[j]=j is >=900 and <1890?(float)Pitch.Hz(49+(j/3)%5*2):440f;
            for(int k=j*256;k<(j+1)*256;k++)pcm[k]=(float)(.42*Math.Sin(2*Math.PI*freq[j]*k/16000));
        }
        Expect(!Analyzer.Analyze(s with {Evidence=new(events,guest)}).IsDuet,"short sequence of alternating speech and high sung lead");
        {
            const int nTurns=48,nFrames=nTurns*90;
            var fHz=Enumerable.Repeat(330f,nFrames).ToArray();
            var fConf=Enumerable.Range(0,nFrames).Select(j=>j%360<352?.96f:0f).ToArray();
            var fLvl=Enumerable.Repeat(.95f,nFrames).ToArray();
            var fPcm=new float[nFrames*256];
            for(int i=0;i<fPcm.Length;i++)fPcm[i]=(float)(.42*Math.Sin(2*Math.PI*330*i/16000));
            Timbre Blend(float a,float b,float logit)
            {
                var vec=new float[192];
                float norm=MathF.Sqrt(a*a+b*b);
                vec[0]=a/norm;vec[1]=b/norm;
                return new(logit,vec);
            }
            var ev2=Enumerable.Repeat(new AcousticEvent(1,0,0),3*nTurns).ToArray();
            var sig2=new Signal(nFrames*Signal.Hop,fHz,fConf,fLvl,fLvl){VocalSamples=fPcm};
            // Separate solo blocks with brief 1-frame pauses + long transition + heavy female-dominated overlap chorus.
            var ballad=new Timbre[nTurns];
            for(int i=0;i<nTurns;i++)
                ballad[i]=i switch
                {
                    3 or 7 or 19 or 23 or 30 => Blend(1,1,0),
                    <=10 => Voice(0,1.4f),
                    <=15 => Blend(1,1,-0.2f),
                    <=27 => Voice(1,-1.8f),
                    <=32 => Voice(0,1.2f),
                    _ => Blend(.35f,.85f,i%2==0?-1.5f:-0.4f)
                };
            var balladReport=Analyzer.Analyze(sig2 with {Evidence=new(ev2,ballad)});
            Expect(balladReport.IsDuet,"gapped solo blocks with female-dominated overlap chorus trigger duet");
            var fakeSolo=ballad.Select((t,i)=>i>=16&&i<=27&&i%3==0?Voice(1,.6f):
                i>=33?Blend(.35f,.85f,i%2==0?.5f:-.3f):t).ToArray();
            Expect(!Analyzer.Analyze(sig2 with {Evidence=new(ev2,fakeSolo)}).IsDuet,
                "gapped alternating timbres with mixed male roles stay solo");
            // Stem speaker verification rescues true male overlap (turns 35..39) while rejecting leaked female solo (turns 40..44).
            var stemTurns=Enumerable.Range(0,nTurns).Select(i=>i switch
            {
                >=35 and <=39 => Blend(.65f,.50f,-.4f),
                >=40 and <=44 => Blend(.25f,.96f,-1.8f),
                _ => ballad[i]
            }).ToArray();
            var maleStem=sig2 with {Level=Enumerable.Repeat(.50f,nFrames).ToArray(),Evidence=new([],stemTurns)};
            var femaleStem=sig2 with {Level=Enumerable.Repeat(.40f,nFrames).ToArray(),Evidence=new([],ballad)};
            var verified=Analyzer.Analyze(sig2 with {Evidence=new(ev2,ballad),MaleTrack=maleStem,FemaleTrack=femaleStem});
            int rescued=Enumerable.Range(36*90,3*90).Count(j=>verified.Contour[j]>0);
            int leaked=Enumerable.Range(41*90,3*90).Count(j=>verified.Contour[j]>0);
            Expect(verified.IsDuet&&verified.UsedSeparator&&rescued>180&&leaked==0,
                "stem speaker verification recovers dominated overlap without solo bleed");
            // Confirmed note-level instrumental break does not degrade vocal quality to 需留意.
            var instEv=ev2.Select((e,k)=>k>=30&&k<54?new AcousticEvent(.06f,.25f,.12f):e).ToArray();
            var instTurns=Enumerable.Range(0,nTurns).Select(i=>i>=10&&i<18?Voice(1,0):Voice(0,1.4f)).ToArray();
            var withBreak=Analyzer.Analyze(sig2 with {Evidence=new(instEv,instTurns)});
            Expect(withBreak.InstrumentTime>8&&withBreak.Quality=="可参考"&&withBreak.Doubts.Length==0,
                "confirmed note-level instrumental break excluded from vocal uncertainty");
            // When highest note occurs both noisily and cleanly, prefer the clean occurrence.
            var pkHz=(float[])fHz.Clone();
            var pkPcm=(float[])fPcm.Clone();
            var rng=new Random(7);
            for(int j=100;j<130;j++)
            {
                pkHz[j]=440f;
                for(int k=j*256;k<(j+1)*256;k++)
                    pkPcm[k]=(float)(.16*Math.Sin(2*Math.PI*440*k/16000)+.30*Math.Sin(2*Math.PI*220*k/16000)+.10*(rng.NextDouble()*2-1));
            }
            for(int j=500;j<522;j++)
            {
                pkHz[j]=440f;
                for(int k=j*256;k<(j+1)*256;k++)
                    pkPcm[k]=(float)(.42*Math.Sin(2*Math.PI*440*k/16000));
            }
            var cleanPeak=Analyzer.Analyze(sig2 with {Hz=pkHz,VocalSamples=pkPcm});
            Expect(cleanPeak.Peak?.Key==69&&cleanPeak.Peak.Start>7&&cleanPeak.Quality=="可参考",
                "highest note selection prefers clear occurrence over ambiguous peak");
            // Exact 7680-point Prime-Factor FFT matches direct DFT and stereo round-trip.
            var fft=new Fft7680();
            var raw=new Complex[Fft7680.Length];
            for(int i=0;i<raw.Length;i++)raw[i]=new(rng.NextDouble()*2-1,rng.NextDouble()*2-1);
            var orig=(Complex[])raw.Clone();
            fft.Forward(raw);
            double dftErr=0;
            foreach(int k in new[]{0,1,15,512,1234,3071,3840,7679})
            {
                Complex sum=0;
                for(int i=0;i<orig.Length;i++)
                {
                    double a=-2*Math.PI*k*i/orig.Length;
                    sum+=orig[i]*new Complex(Math.Cos(a),Math.Sin(a));
                }
                dftErr=Math.Max(dftErr,(raw[k]-sum).Magnitude);
            }
            fft.Inverse(raw);
            double rtErr=0;
            for(int i=0;i<orig.Length;i++)rtErr=Math.Max(rtErr,(raw[i]-orig[i]).Magnitude);
            Expect(dftErr<1e-9&&rtErr<1e-11,$"Fft7680 DFT err {dftErr:E1}, round-trip {rtErr:E1}");
            // Anti-periodic false 3x harmonic (negative autocorrelation at reported pitch) must not bypass Suspect.
            var antiHz=(float[])fHz.Clone();
            var antiPcm=(float[])fPcm.Clone();
            for(int j=600;j<622;j++)
            {
                antiHz[j]=493.88f;
                for(int k=j*256;k<(j+1)*256;k++)
                    antiPcm[k]=(float)(.42*Math.Sin(2*Math.PI*164.63*k/16000));
            }
            var antiRep=Analyzer.Analyze(sig2 with {Hz=antiHz,VocalSamples=antiPcm});
            Expect(antiRep.Peak?.Key==64&&antiRep.Quality=="可参考",
                "anti-periodic false harmonic rejected instead of bypassing Suspect");
            // Melodic instrument interlude that mimics singing in YAMNet is pruned from solo common centroid.
            var erhuHz=(float[])fHz.Clone();
            var erhuPcm=(float[])fPcm.Clone();
            for(int j=18*90;j<28*90;j++)
            {
                erhuHz[j]=493.88f;
                for(int k=j*256;k<(j+1)*256;k++)
                    erhuPcm[k]=(float)(.42*Math.Sin(2*Math.PI*493.88*k/16000));
            }
            var erhuTurns=Enumerable.Range(0,nTurns).Select(i=>i is >=18 and <28?Blend(.25f,.97f,0):Voice(0,1.4f)).ToArray();
            var erhuRep=Analyzer.Analyze(sig2 with {Hz=erhuHz,VocalSamples=erhuPcm,Evidence=new(ev2,erhuTurns)});
            Expect(erhuRep.Peak?.Key==64&&erhuRep.InstrumentTime>12&&erhuRep.Quality=="可参考",
                "solo centroid refinement isolates melodic instrumental interlude");
        }
    }
    static void DictionChecks()
    {
        // Periodic vowel-like envelopes at a single unchanging pitch, no note changes.
        static Report Delivery(int[] steps,int stop=1000,int phase=0,bool rests=false,
            bool beat=false,bool instrumental=false,bool tremolo=false,double gain=.35,double hz=200)
        {
            const int n=1120;
            var envelope=Enumerable.Repeat(tremolo?.65:.016,n).ToArray();
            for(int p=26+phase,i=0;p<stop;p+=steps[i++%steps.Length])
            {
                if(rests&&i%20 is 18 or 19)continue;
                for(int j=-3;j<=3;j++)envelope[p+j]+=(tremolo?.35:1)*(.5+.5*Math.Cos(j*Math.PI/4));
            }
            var pcm=new float[256*n];
            var level=new float[n];var confidence=new float[n];
            var freq=Enumerable.Repeat((float)hz,n).ToArray();
            for(int i=0;i<n;i++)
            {
                double a=gain*envelope[i];
                level[i]=(float)(a*.707);
                confidence[i]=envelope[i]>.05?.96f:0;
                for(int k=256*i;k<256*i+256;k++)pcm[k]=(float)(a*Math.Sin(2*Math.PI*hz*k/16000));
            }
            var pulse=new float[(int)(n*Signal.Hop/Signal.PulseHop)];
            if(beat)for(int i=26;i<n;i+=24)
            {
                int k=(int)Math.Round((i*Signal.Hop-.05)/Signal.PulseHop)-2;
                pulse[k]=10;pulse[k+1]=4;
            }
            var s=new Signal(n*Signal.Hop,freq,confidence,level,Enumerable.Repeat(.9f,n).ToArray()){
                Pulse=pulse,VocalSamples=pcm,Evidence=instrumental?new([new(0,1,1)],[]):null};
            return Analyzer.Analyze(s);
        }
        var fast=Delivery([12]);var slow=Delivery([28]);
        var f=fast.Diction!;var s=slow.Diction!;
        Expect(fast.Peak?.Key==slow.Peak?.Key&&fast.Changes==0&&s.Points==0&&f.Points>5,"same pitch, different syllable rates");
        Expect(f.Nuclei==82&&s.Nuclei==35&&f.Rate is >5 and <5.5,"known constant-pitch onset counts");
        Expect(f.FastRun>14&&f.RunPoints>Delivery([12],225).Diction!.RunPoints,"sustained fast delivery exceeds a brief burst");
        Expect(Delivery([8,16]).Diction!.RhythmPoints>f.RhythmPoints&&f.Offbeat==null,"interval contrast without accompaniment");
        var on=Delivery([12],beat:true).Diction!;var off=Delivery([12],beat:true,phase:6).Diction!;
        Expect(on.Offbeat==0&&off.Offbeat>.65&&off.RhythmPoints>on.RhythmPoints,"stable accompaniment and offbeat displacement");
        var rest=Delivery([12],rests:true).Diction!;
        Expect(f.BreathPoints>rest.BreathPoints&&f.TightShare==1,"room for short breathing breaks");
        Expect(Delivery([12],tremolo:true).Diction==null,"vowel tremolo is not rapid articulation");
        var drums=Delivery([12],instrumental:true,beat:true);
        Expect(drums.Diction==null&&drums.Score==null,"accompaniment alone never earns diction points");
        Expect(Delivery([12],gain:.09).Diction==f,"gain-independent diction");
        var highFast=Delivery([12],hz:440).Diction!;
        Expect(f.HighPoints==0&&highFast.HighPoints>2.5&&highFast.Points>f.Points,"fast delivery in high register earns coupling bonus");
        var nonRapHigh=Delivery([20],hz:349.23).Diction!;
        var nonRapLow=Delivery([20],hz:200).Diction!;
        Expect(nonRapLow.Points==0&&nonRapHigh.SpeedPoints==0&&nonRapHigh.RunPoints==0&&nonRapHigh.HighPoints>1.2,
            "non-rap continuous high/passaggio articulation earns independent credit");
        Expect(fast.Metrics[6].Value==f.Points&&f.Points<=12&&fast.Metrics[6].At==f.Start,"bounded diction and audition marker");
    }
    public static void Run()
    {
        const int n=10000;
        static Report Check(Func<int,int> key,int pad=0)
        {
            var hz=new float[n+pad];var mask=new float[n+pad];
            for(int i=0;i<n;i++) {int v=key(i);if(v<=0)continue;hz[i+pad]=(float)Pitch.Hz(v);mask[i+pad]=.95f;}
            return Analyzer.Analyze(new Signal(hz.Length*.016,hz,mask,mask,mask));
        }
        var quiet=Check(_=>0);
        Expect(quiet.Peak==null&&quiet.Score==null,"silence");
        static int Regular(int i)=>i%100<80?56:0;
        static int Dispersed(int i)=>i%1500<62&&i<9000?69:Regular(i);
        var a=Check(Dispersed);var b=Check(i=>i is >=500 and <872 ?69:Regular(i));
        var female=a.For(VocalProfile.Female);
        Expect(VocalProfile.Female.Bands.SequenceEqual([70,72,74])&&
            VocalProfile.Custom(107,108,false).Bands.SequenceEqual([108]),"register bands stay inside the keyboard");
        Expect(female.High==0&&a.High>0&&female.Peak==a.Peak&&female.Range==a.Range&&
            female.Contour.SequenceEqual(a.Contour)&&female.Metrics[3].Value>=a.Metrics[3].Value,
            "female thresholds do not transpose the melody");
        var same=a.For(VocalProfile.Custom(43,73,true));
        Expect(same.Metrics.SequenceEqual(a.Metrics)&&same.Score==a.Score,"custom limits match reference");
        var below=a.For(VocalProfile.Custom(43,64,false));
        Expect(below.Peak==a.Peak&&below.Score>a.Score&&below.High>0&&below.Metrics[0].Value>a.Metrics[0].Value,
            "notes above custom range remain visible and add load");
        Expect(a.For(VocalProfile.Custom(58,73,false)).Metrics[3].Value>a.Metrics[3].Value,
            "raising the lower limit adds depth load");
        Expect(quiet.For(VocalProfile.Female).Score==null&&quiet.For(VocalProfile.Custom(21,22,true)).Score==null,
            "no rating when data are insufficient");
        foreach(var (lo,hi) in new[]{(60,60),(61,60),(20,60),(60,109)})
        {
            try{VocalProfile.Custom(lo,hi,false);throw new Exception("Invalid range accepted");}
            catch(ArgumentOutOfRangeException){Expect(true,$"reject invalid range {lo}..{hi}");}
        }
        Expect(a.Peak?.Key==69&&b.Peak?.Key==69,"stable highest pitch");
        Expect(Math.Abs(a.High-b.High)<.04&&a.Longest<b.Longest&&a.Score<b.Score,"same high duration, different concentration");
        Expect(Check(i=>i==3?81:Dispersed(i)).Peak?.Key==69,"one-frame spike");
        Expect(Check(Dispersed,800).Score==a.Score,"silent intro");
        Expect(Math.Abs(a.Bands.Sum(d=>d.Seconds)-a.Sung)<1e-6,"duration conservation");
        Expect(a.Metrics.Sum(m=>m.Limit)==100&&a.Metrics.All(m=>m.Value>=0&&m.Value<=m.Limit),"bounded score");
        Expect(a.Metrics.Select(m=>m.Limit).SequenceEqual([26,18,10,12,12,10,12]),"vocology-calibrated budgets sum to 100");
        var breaks=Check(i=>i%500>=450||i%50>=35?0:57);
        Expect(Math.Abs(breaks.Phrase90-9*35*.016)<.02,"intra-phrase gaps excluded from phonation");
        Expect(Math.Abs(breaks.Metrics[5].Value-7*(9*35*.016-2.2)/6.6)<1e-6,"0.25s catch-breath threshold and single-phrase effort");
        var highBreaks=Check(i=>i%500>=450||i%50>=35?0:69);
        Expect(highBreaks.Metrics[5].Value>breaks.Metrics[5].Value,"high-register phrases carry higher breath load than mid-register");
        var tightChain=Check(i=>i%170>=150?0:67);
        Expect(tightChain.Phrase90<2.5&&tightChain.Metrics[5].Value>2,"rapid breath chain without 0.65s recovery earns breath load");
        var small=Check(i=>i%200<80?58:i%200<160?65:0);
        var wide=Check(i=>i%200<80?47:i%200<160?65:0);
        Expect(wide.Peak?.Key==small.Peak?.Key&&wide.Metrics[3].Value>small.Metrics[3].Value,"wider range at same peak");
        double breadth=.55*7/14+.28*9/13+.17*10/12;
        double depth=.55*3/8+.45*5/8;
        Expect(Math.Abs(wide.Metrics[3].Value-(7*breadth+5*depth))<1e-6,"range and low depth split 7 to 5");
        var lowRange=Check(i=>i%200<80?45:i%200<160?57:0);
        var midRange=Check(i=>i%200<80?52:i%200<160?64:0);
        Expect(lowRange.Metrics[3].Value>midRange.Metrics[3].Value+1.5,"low male register depth earns clear credit");
        var flicker=Check(i=>i%200<6?68:i%200<165?56:0);
        var steady=Check(i=>i%200<50?68:i%200<165?56:0);
        Expect(flicker.Leaps==0&&steady.Leaps>0,"short pitch artifacts do not create scored leaps");
        var lowLeap=Check(i=>i%600<250?48:i%600<500?57:0);
        var passLeap=Check(i=>i%600<250?60:i%600<500?69:0);
        Expect(Math.Abs(lowLeap.Leaps-passLeap.Leaps)<.5&&lowLeap.PassaggioLeaps==0&&passLeap.PassaggioLeaps>5&&
            passLeap.Metrics[4].Value>lowLeap.Metrics[4].Value*2,"passaggio leaps outweigh low-register leaps of same interval");
        Expect(Analyzer.PitchLoad(61)==0&&Analyzer.PitchLoad(63)>=.15&&
            Analyzer.PitchLoad(69)-Analyzer.PitchLoad(65)>Analyzer.PitchLoad(64)-Analyzer.PitchLoad(62)&&
            Analyzer.PitchLoad(69)-Analyzer.PitchLoad(65)>Analyzer.PitchLoad(74)-Analyzer.PitchLoad(70),"passaggio soaking start and nonlinear cliff between F4 and A4");
        // Verify two distinct vocology regimes:
        // 1) In extreme upper register (C5, falsetto allowed), heavy belting > light falsetto.
        // 2) In passaggio (G4), soft light-mix control is NOT discounted below moderate phonation.
        {
            const int fCount=2400;
            static Report ToneMix(double highHz,double highAmp,bool richHigh)
            {
                var fHz=new float[fCount];
                var fConf=Enumerable.Range(0,fCount).Select(j=>j%120<96?.96f:0f).ToArray();
                var fShare=Enumerable.Repeat(.95f,fCount).ToArray();
                var pcm=new float[fCount*256];var lvl=new float[fCount];
                for(int i=0;i<fCount;i++)
                {
                    int phase=i%240;
                    bool highPart=phase>=180;
                    double hz=highPart?highHz:(phase<120?220:311.13);
                    fHz[i]=(float)hz;
                    double amp=highPart?highAmp:.40;
                    lvl[i]=(float)amp;
                    for(int k=0;k<256;k++)
                    {
                        double t=(i*256+k)/16000d;
                        pcm[i*256+k]=(float)(amp*(highPart&&!richHigh
                            ?Math.Sin(2*Math.PI*hz*t)
                            :(.35*Math.Sin(2*Math.PI*hz*t)+.45*Math.Sin(4*Math.PI*hz*t)+.35*Math.Sin(6*Math.PI*hz*t)+.20*Math.Sin(8*Math.PI*hz*t))));
                    }
                }
                return Analyzer.Analyze(new Signal(fCount*Signal.Hop,fHz,fConf,lvl,fShare){VocalSamples=pcm});
            }
            var c5Belt=ToneMix(523.25,.45,true);
            var c5Falsetto=ToneMix(523.25,.12,false);
            Expect(c5Belt.ChestHighShare>c5Falsetto.ChestHighShare+.4&&c5Belt.Metrics[0].Value>c5Falsetto.Metrics[0].Value+1.0,
                "extreme upper register belting outweighs light falsetto at C5");
            var g4Soft=ToneMix(392.00,.14,false);
            var g4Mid=ToneMix(392.00,.32,true);
            Expect(g4Soft.SoftPassaggioShare>.8&&g4Soft.Metrics[0].Value>g4Mid.Metrics[0].Value,
                "passaggio soft light-mix control is not discounted at G4");
        }
        var high=Check(i=>i%100<80?69:0);
        Expect(high is {Score:>=70,SustainedMinimum:>=70}&&high.Score==high.SustainedMinimum,"narrow sustained high melody");
        var longer=Check(i=>i%100<80?70:0);
        Expect(longer.Score>high.Score&&longer.Score<=100,"increasing upper register load");
        Expect(Enumerable.Range(1,Report.Revision-1).All(v=>!new Song("x","x","x","x",DateTime.UtcNow,new Report{Version=v}).Current),"old reports excluded from current comparisons");
        Expect(Pitch.Name(69)=="A4"&&Pitch.Name(60)=="C4","pitch convention");
        GuardChecks();
        DictionChecks();
        using(var detector=new AudioEngine(false))
        {
            foreach(int midi in new[]{40,48,57,64,69,76})
            {
                double hz=Pitch.Hz(midi);
                var audio=Enumerable.Range(0,32000).Select(i=>(float)(.27*Math.Sin(2*Math.PI*i*hz/16000))).ToArray();
                var p=detector.Track(audio,audio);
                var errors=p.Hz.Skip(15).Take(90).Select(h=>Math.Abs(Pitch.Midi(h)-midi)*100).Order().ToArray();
                Expect(errors[45]<25,$"{Pitch.Name(midi)} isolated tone {errors[45]:F2} cents");
            }
            foreach(bool vibrato in new[]{false,true})
            {
                double phase=0;
                double Key(double t)=>vibrato?60+.4*Math.Sin(2*Math.PI*5*t):48+6*t;
                var wave=Enumerable.Range(0,48000).Select(i=>{
                    phase+=2*Math.PI*Pitch.Hz(Key(i/16000d))/16000;
                    return (float)(.25*Math.Sin(phase));
                }).ToArray();
                var p=detector.Track(wave,wave);
                var errors=Enumerable.Range(12,160).Select(i=>100*Math.Abs(Pitch.Midi(p.Hz[i])-Key(i*Signal.Hop))).Order().ToArray();
                Expect(errors[80]<25&&errors[^1]<600,$"{(vibrato?"vibrato":"glide")} median {errors[80]:F2} cents, max {errors[^1]:F2}");
            }
        }
        var dir=Path.Combine(Path.GetTempPath(),"SingTune."+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        var file=Path.Combine(dir,"单曲.db");var copy=Path.Combine(dir,"迁移.db");
        try
        {
            using(var lib=new Library(file))
            {
                Expect(lib.ReadLanguage()==null,"fresh library has no saved language");
                Expect(lib.ReadVoiceMode()==null,"fresh library has no saved voice mode");
                var item=new Song("one","X:/歌手 - 曲目.mp3","曲目","歌手",DateTime.UtcNow,a);
                lib.Save(item);lib.Save(item with {Report=female});
                lib.SaveVoiceMode(VocalProfile.Female);
                Expect(lib.ReadVoiceMode()==VocalProfile.Female,"save and read female voice mode");
                lib.SaveVoiceMode(VocalProfile.Custom(45,72,true));
                Expect(lib.ReadVoiceMode()==VocalProfile.Custom(45,72,true)&&lib.ReadRange()==(45,72),"save and read custom female voice mode");
                lib.SaveVoiceMode(VocalProfile.Male);
                Expect(lib.ReadVoiceMode()==VocalProfile.Male&&lib.ReadRange()==(45,72),"save male voice mode while preserving range");
                lib.SaveVoiceMode(VocalProfile.Custom(45,72,false));
                Expect(lib.ReadVoiceMode()==VocalProfile.Custom(45,72,false),"save and read custom male voice mode");
                lib.SaveLanguage("en");
                Expect(lib.ReadLanguage()=="en","save and read English language preference");
                lib.SaveLanguage("zh");
                Expect(lib.ReadLanguage()=="zh","update saved language to Chinese");
                lib.SaveLanguage("en");
                try{lib.SaveLanguage("fr");throw new Exception("Invalid language accepted");}
                catch(ArgumentOutOfRangeException){Expect(true,"reject unsupported language code");}
                Expect(lib.Read().Count==1,"idempotent write");
            }
            Expect(Directory.GetFiles(dir).Length==1,"database portable after close");File.Copy(file,copy);
            File.SetAttributes(copy,FileAttributes.ReadOnly);
            try
            {
                using var readOnly=new Library(copy);
                Expect(readOnly.ReadOnly&&readOnly.Read().Count==1,"read-only history");
                Expect(readOnly.ReadLanguage()=="en","read-only library preserves saved language");
                try{readOnly.SaveLanguage("zh");throw new Exception("Read-only language write accepted");}
                catch(UnauthorizedAccessException){Expect(true,"read-only library rejects language write");}
                Expect(readOnly.ReadVoiceMode()==VocalProfile.Custom(45,72,false),"read-only library preserves saved voice mode");
                try{readOnly.SaveVoiceMode(VocalProfile.Female);throw new Exception("Read-only voice mode write accepted");}
                catch(UnauthorizedAccessException){Expect(true,"read-only library rejects voice mode write");}
                var stored=readOnly.Read().Single().Report;
                Expect(readOnly.ReadRange()==(45,72)&&stored.Score==a.Score&&
                    stored.For(VocalProfile.Female).Metrics.SequenceEqual(female.Metrics)&&
                    stored.For(VocalProfile.Custom(43,64,false)).Metrics.SequenceEqual(below.Metrics),
                    "read-only rescore and saved range with missing source file");
            }
            finally{File.SetAttributes(copy,FileAttributes.Normal);}
            using(var lib=new Library(copy))
            {
                var x=lib.Read().Single();Expect(x.Report.Contour.SequenceEqual(a.Contour)&&x.Report.Score==a.Score&&x.Title=="曲目","offline migration");
                lib.Remove(["one"]);Expect(lib.Read().Count==0,"remove records");
            }
            var nested=Directory.CreateDirectory(Path.Combine(dir,"另一个版本")).FullName;
            var original=Path.Combine(dir,"同名.mp3");var version=Path.Combine(nested,"同名.mp3");
            try
            {
                File.WriteAllBytes(original,[1,2,3]);File.WriteAllBytes(version,[1,2,4]);
                var files=AudioFiles.Expand([original,dir],(_,error)=>throw new Exception(error),default);
                Expect(files.Count()==2 && Song.Identify(original).Result!=Song.Identify(version).Result,"recursive discovery, duplicate and same-name versions");
            }
            finally{File.Delete(original);File.Delete(version);Directory.Delete(nested);}
        }finally{File.Delete(file);File.Delete(copy);if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);}
        Console.WriteLine(passed+" passed.");
    }
    public static void Seek(string manifest)
    {
        // Compare a short amplitude envelope after a real seek to a continuous decode.
        static double[] Envelope(MediaFoundationReader src,int frames)
        {
            int count=src.WaveFormat.SampleRate/100*src.WaveFormat.Channels;
            var buf=new byte[count*2];var a=new List<double>(frames);
            for(int i=0;i<frames;i++)
            {
                if(src.Read(buf,0,buf.Length)!=buf.Length)break;
                double energy=0;
                for(int k=0;k<buf.Length;k+=8) {var value=(double)BitConverter.ToInt16(buf,k);energy+=value*value;}
                a.Add(Math.Log(1+energy));
            }
            return a.ToArray();
        }
        var diff=new List<double>();int fail=0;
        foreach(string file in File.ReadAllLines(manifest))
        {
            using var reader=new MediaFoundationReader(file);
            var reference=Envelope(reader,(int)Math.Ceiling(reader.TotalTime.TotalSeconds*100)+100);
            using var target=new MediaFoundationReader(file);
            foreach(double frac in new[]{.1,.5,.88})
            {
                int pos=(int)(reference.Length*frac);
                target.CurrentTime=TimeSpan.FromSeconds(pos*.01);
                var small=Envelope(target,160);
                if(small.Length<160){fail++;continue;}
                double err=double.MaxValue;int shift=0;
                for(int j=Math.Max(0,pos-400);j<Math.Min(pos+401,reference.Length-160);j++)
                {
                    double sum=0;
                    for(int k=12;k<small.Length;k++){double d=small[k]-reference[j+k];sum+=d*d;}
                    if(sum<err){err=sum;shift=j-pos;}
                }
                diff.Add(Math.Abs(shift*.01));
                if(Math.Abs(shift)>25)Console.WriteLine(Path.GetFileNameWithoutExtension(file)+"  "+frac+" offset "+shift*.01);
            }
        }
        diff.Sort();Console.WriteLine($"seek n={diff.Count}, missing={fail}, failures={diff.Count(x=>x>.25)}, median={diff[diff.Count/2]:F2}s, max={diff.Max():F2}s");
    }
}
