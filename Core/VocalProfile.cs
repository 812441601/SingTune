namespace SingTune.Core;

public enum VoiceMode { Male, Female, Custom }

// The reference scale is used only for evaluating register-dependent effort.
// Recorded pitches, pitch intervals, frame times and keyboard positions never move.
public sealed record VocalProfile
{
    public VoiceMode Mode {get;}
    public bool FemalePart {get;}
    public int Low {get;}
    public int High {get;}
    public static VocalProfile Male {get;}=new(VoiceMode.Male,false,43,73);
    // Trial preset: count high notes from A#4 and low-register load below G3.
    // These are scoring anchors, not limits on detection or a singer's range.
    public static VocalProfile Female {get;}=new(VoiceMode.Female,true,48,78);
    public static VocalProfile Custom(int low,int high,bool femalePart)=>
        new(VoiceMode.Custom,femalePart,low,high);
    public string Name=>Mode switch {
        VoiceMode.Male=>"男声",VoiceMode.Female=>"女声",_=>$"{Pitch.Name(Low)} – {Pitch.Name(High)}"};
    public string Part=>FemalePart?"女声":"男声";
    public int HighKey {get;}
    public int PassKey=>Math.Min(HighKey-1,Threshold(63));
    public int[] Bands=>new[]{HighKey,Threshold(67),Threshold(69)}.Distinct().ToArray();
    VocalProfile(VoiceMode mode,bool femalePart,int low,int high)
    {
        if(low<21||high>108||low>=high)throw new ArgumentOutOfRangeException(nameof(low),"请选择从低到高的两个钢琴键。");
        Mode=mode;FemalePart=femalePart;Low=low;High=high;
        HighKey=Threshold(65);
    }

    // G2 and C#5 bracket the reference load curves near their extremes.
    // Interpolate inside the chosen range and keep charging beyond either limit.
    int Threshold(int reference)=>Low+((reference-43)*(High-Low)+29)/30;
    internal double Register(double key)=>key<=Low?43+key-Low:
        key>=High?73+key-High:43+(key-Low)*30/(High-Low);
    internal double Load(double key)=>Analyzer.PitchLoad(Register(key));
}

// Per-voice evidence required for scoring after the original recording is gone.
// Strength is a frame's closure proxy, with -1 indicating no reliable measurement.
internal sealed record ScoringData(Note[] Notes,byte[] Centers,double[] Strength,double PeakStrength);
