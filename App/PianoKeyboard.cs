namespace SingTune;

// Time is still meaningful during rests. Never carry a neighbouring pitch across a gap.
internal readonly record struct PianoMark(double Time,int? Key)
{
    internal static int Sample(Report report,double time)
    {
        if(!(time>=0&&time<report.Duration))return 0;
        int i=(int)(time/Signal.Hop);
        return (uint)i<(uint)report.Contour.Length?report.Contour[i]:0;
    }

    internal static int NearestKey(int cents)=>(int)Math.Round(Math.Abs(cents)*.01);

    internal static PianoMark At(Report report,double time,Note? note=null)
    {
        // A clicked note label refers to the whole stable note, even if its attack slides.
        int key=note==null?NearestKey(Math.Max(0,Sample(report,time))):note.Doubtful?0:note.Key;
        return new(time,PianoKeyboard.IsKey(key)?key:null);
    }
}

internal sealed class PianoKeyboard : FrameworkElement
{
    const int First=21,Last=108,WhiteCount=52;
    const double Top=50,WhiteHeight=60,BlackHeight=37;
    const string Orange="D7611D",Green="058669",Blue="3269AD",Gray="646A82";
    static readonly Brush Ivory=Shading("F1F3FA","FFFFFF"),Ebony=Shading("36364E","18182C");
    static readonly Brush SelectedWhite=Shading("C0B3FF","EDE9FF"),SelectedBlack=Shading("775FED","4C33B9");
    static readonly Typeface KeyNumberFace=new(new FontFamily("Segoe UI Variable Small, Segoe UI Variable Text, Segoe UI"),
        FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
    static readonly Pen Rim=new(Brushes.White,1.5);
    readonly bool preview;
    int? lower,upper;
    internal PianoMark? Selection {get;private set;}
    internal PianoMark? Playing {get;private set;}

    internal PianoKeyboard(Report report)
    {
        lower=report.Bottom?.Key;
        upper=report.Peak?.Key;
        Height=132;
        ClipToBounds=true;
    }

    // The range editor uses the same keys and coordinates, without playback controls.
    internal PianoKeyboard()
    {
        preview=true;
        Height=WhiteHeight+23;
        ClipToBounds=true;
    }

    internal void PreviewRange(int low,int high)
    {
        lower=low;
        upper=high;
        InvalidateVisual();
    }

    internal void Select(PianoMark? mark)
    {
        Selection=mark;
        InvalidateVisual();
    }

    internal void Play(PianoMark? mark)
    {
        // The playhead moves every tick, but only a change of key or displayed second needs paint.
        if(Playing?.Key!=mark?.Key||(int?)Playing?.Time!=(int?)mark?.Time)
            InvalidateVisual();
        Playing=mark;
    }

    internal static bool IsKey(int key)=>key is >=First and <=Last;
    internal static bool IsBlack(int key)=>key%12 is 1 or 3 or 6 or 8 or 10;

    // C1 (MIDI 24) follows two white keys, A0 and B0. Black keys straddle a seam.
    internal static double Center(int key)
    {
        ReadOnlySpan<double> octave=[.5,1,1.5,2,2.5,3.5,4,4.5,5,5.5,6,6.5];
        return (key/12-2)*7+2+octave[key%12];
    }

    static Brush Shading(string top,string bottom)
    {
        var fill=new LinearGradientBrush(Art.Brush(top).Color,Art.Brush(bottom).Color,90);
        fill.Freeze();
        return fill;
    }

    static void Diamond(DrawingContext dc,double x,double y,double size,Pen? edge=null)
    {
        dc.PushTransform(new RotateTransform(45,x,y));
        dc.DrawRoundedRectangle(Art.Brush(Orange),edge,new Rect(x-size/2,y-size/2,size,size),1,1);
        dc.Pop();
    }

    static string Label(string name,PianoMark? mark)
    {
        if(mark is not {} point)return name;
        string time=Pitch.Time(point.Time);
        return point.Key is int key?$"{name}  {time}  ·  {Loc.Current.PianoKeyNumber(key-First+1)}":$"{name}  {time}";
    }

    void DrawKeyText(DrawingContext dc,string text,double cx,double cy,double maxWidth,double size,Brush brush,double dpi,TextFormattingMode mode)
    {
        var ft=new FormattedText(text,System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
            KeyNumberFace,size,brush,null,mode,dpi);
        double scale=ft.Width>maxWidth?Math.Max(.5,maxWidth/ft.Width):1;
        if(scale<1)dc.PushTransform(new ScaleTransform(scale,1,cx,cy));
        dc.DrawText(ft,new Point(cx-ft.Width/2,cy-ft.Height/2));
        if(scale<1)dc.Pop();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w=ActualWidth,unit=(w-2)/WhiteCount;
        if(w<240)return;
        var l=Loc.Current;
        double X(int key)=>1+unit*Center(key);
        int? selected=Selection?.Key,live=Playing?.Key;
        var band=Art.Brush("94C0FF");
        if(!preview)
        {
            dc.DrawRoundedRectangle(band,null,new Rect(0,8,18,7),3,3);
            Art.Text(dc,this,l.VocalRangeLabel,25,11,13,"313450",true);
            string selText=Label(l.PianoSelected,Selection),playText=Label(l.PianoPlaying,Playing);
            double playSlot=Art.MeasureWidth(this,playText,12)+14;
            double selSlot=Art.MeasureWidth(this,selText,12)+40;
            double right=w-playSlot,left=right-selSlot;
            Diamond(dc,left,11,7);
            Art.Text(dc,this,selText,left+12,11,12,Gray);
            dc.DrawEllipse(Art.Brush(Green),null,new Point(right,11),4.5,4.5);
            Art.Text(dc,this,playText,right+12,11,12,Gray);
        }
        if(!preview&&lower is int low&&upper is int high&&IsKey(low)&&IsKey(high)&&low<=high)
        {
            double a=X(low),b=X(high);
            dc.DrawRoundedRectangle(band,null,new Rect(a-2,41,b-a+4,5),2,2);
            foreach(double end in new[]{a,b})dc.DrawEllipse(Art.Brush(Blue),null,new(end,43.5),3.5,3.5);
            // Keep labels outside the bracket even for very small intervals.
            double split=Math.Clamp((a+b)/2,85,w-85);
            Art.Text(dc,this,l.PianoLowestPrefix+Pitch.Name(low),Math.Clamp(a+5,76,split-5),30,12,Blue,true,1);
            Art.Text(dc,this,l.PianoHighestPrefix+Pitch.Name(high),Math.Clamp(b-5,split+5,w-76),30,12,Blue,true);
        }

        double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var mode=TextOptions.GetTextFormattingMode(this);
        var whiteNum=Art.Brush("646A82");
        var blackNum=Art.Brush("C5C8DB");
        var activeNum=Art.Brush("FFFFFF");
        double whiteSize=Math.Clamp(unit*.57,7,9);
        if(preview)dc.PushTransform(new TranslateTransform(0,-Top));
        bool InRange(int key)=>preview&&lower<upper&&key>=lower&&key<=upper;
        dc.DrawRoundedRectangle(Art.Brush("A4A8BE"),null,new Rect(0,Top,w,WhiteHeight),4,4);
        for(int key=First;key<=Last;key++)
        {
            if(IsBlack(key))continue;
            double x=Math.Round(X(key)-unit/2),end=Math.Round(X(key)+unit/2);
            double kw=end-x-1;
            var fill=key==live?Art.Brush(Green):key==selected?Art.Brush(Orange):InRange(key)?SelectedWhite:Ivory;
            dc.DrawRoundedRectangle(fill,null,new Rect(x,Top,kw,WhiteHeight-1),2,2);
            dc.DrawRectangle(Art.Brush("160F1331"),null,new Rect(x,Top+WhiteHeight-4,kw,3));
            if(key!=live&&(!preview||key%12==0))
                DrawKeyText(dc,Pitch.Name(key),x+kw/2,Top+WhiteHeight-9,Math.Max(1,kw-1.2),whiteSize,key==selected?activeNum:whiteNum,dpi,mode);
        }
        double blackWidth=unit*.65;
        double blackSize=Math.Clamp(blackWidth*.74,6.0,8.0);
        for(int key=First;key<=Last;key++)
        {
            if(!IsBlack(key))continue;
            double x=X(key)-blackWidth/2;
            var fill=key==live?Art.Brush(Green):key==selected?Art.Brush(Orange):InRange(key)?SelectedBlack:Ebony;
            dc.DrawRoundedRectangle(fill,null,new Rect(x,Top,blackWidth,BlackHeight),1.6,1.6);
            dc.DrawRectangle(Art.Brush("2AFFFFFF"),null,new Rect(x+1,Top+BlackHeight-5,blackWidth-2,3));
            if(key!=live&&!preview)
            {
                string name=Pitch.Name(key);
                var brush=key==selected?activeNum:blackNum;
                DrawKeyText(dc,name[..^1],X(key),Top+BlackHeight-16.5,Math.Max(1,blackWidth-1.0),blackSize,brush,dpi,mode);
                DrawKeyText(dc,name[^1..],X(key),Top+BlackHeight-9.0,Math.Max(1,blackWidth-1.2),blackSize,brush,dpi,mode);
            }
        }
        dc.DrawRectangle(Art.Brush("34364A"),null,new Rect(0,Top,w,2));
        if(selected is int pin)Diamond(dc,X(pin),Top+(IsBlack(pin)?9:43),7.5,Rim);
        if(live is int dot)dc.DrawEllipse(Art.Brush(Green),Rim,new Point(X(dot),Top+(IsBlack(dot)?27:54)),4.2,4.2);
        Art.Text(dc,this,l.PianoLow,0,123,12,Gray);
        dc.DrawRectangle(Art.Brush("8B91AA"),null,new Rect(X(60)-.5,Top+WhiteHeight,1,5));
        Art.Text(dc,this,l.PianoMiddleC,X(60),123,12,Gray,true,.5);
        Art.Text(dc,this,l.PianoHigh,w,123,12,Gray,false,1);
        if(preview)dc.Pop();
    }
}
