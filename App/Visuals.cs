using System.Globalization;
using System.Windows.Data;

namespace SingTune;
public sealed class ScoreColor : IValueConverter
{
    internal static (string Text,string Fill) Palette(int score)=>score switch
    {
        <0=>("62687D","ECEEF5"),
        <20=>("087361","DDF6EC"),
        <40=>("156682","DBF2FA"),
        <60=>("5435B6","E8E3FF"),
        <80=>("AB5016","FFEAD8"),
        _=>("B52A56","FFE5EE")
    };
    public object Convert(object value,Type type,object parameter,CultureInfo culture)
    {
        var palette=Palette((int)value);
        return Art.Brush(parameter==null?palette.Text:palette.Fill);
    }
    public object ConvertBack(object value,Type type,object parameter,CultureInfo culture)=>throw new NotSupportedException();
}
public static class Art
{
    public const string Lead="694DE3",High="E97832";
    public static readonly string[] Colors=["6044C5","087C71","B8531F","B53A76","2568BB","886209","8442A9","247D9A"];
    static readonly Dictionary<string,SolidColorBrush> Cache=[];
    public static SolidColorBrush Brush(string hex)
    {
        if(!Cache.TryGetValue(hex,out var b))
        {
            b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));b.Freeze();Cache[hex]=b;
        }
        return b;
    }
    public static void Text(DrawingContext dc,Visual visual,string text,double x,double y,int size,string color,bool bold=false,double align=0)
    {
        var face=new Typeface(new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI"),FontStyles.Normal,bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal);
        var ft=new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,face,size,Brush(color),VisualTreeHelper.GetDpi(visual).PixelsPerDip);
        dc.DrawText(ft,new Point(x-ft.Width*align,y-ft.Height/2));
    }
    public static double MeasureWidth(Visual visual,string text,int size,bool bold=false)
    {
        var face=new Typeface(new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI"),FontStyles.Normal,bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal);
        var ft=new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,face,size,Brushes.Black,VisualTreeHelper.GetDpi(visual).PixelsPerDip);
        return ft.Width;
    }
}
public sealed class ScoreRing(int? score):FrameworkElement
{
    protected override void OnRender(DrawingContext dc)
    {
        var center=new Point(ActualWidth/2,ActualHeight/2);
        double radius=Math.Min(ActualWidth,ActualHeight)/2-5;
        dc.DrawEllipse(Art.Brush("47120D36"),new Pen(Art.Brush("41FFFFFF"),6),center,radius,radius);
        if(score>0)
        {
            var g=new StreamGeometry();
            double a=Math.Min(score.Value,99.99)*Math.PI/50;
            using(var ctx=g.Open())
            {
                ctx.BeginFigure(new Point(center.X,center.Y-radius),false,false);
                ctx.ArcTo(new(center.X+Math.Sin(a)*radius,center.Y-Math.Cos(a)*radius),
                    new Size(radius,radius),0,a>Math.PI,SweepDirection.Clockwise,true,false);
            }
            var stroke=new LinearGradientBrush(Art.Brush("FFDCAB").Color,Art.Brush("FF977E").Color,90);
            dc.DrawGeometry(null,new Pen(stroke,6){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},g);
        }
        Art.Text(dc,this,score?.ToString()??"—",center.X,center.Y-9,33,"FFFFFF",true,.5);
        Art.Text(dc,this,Loc.Current.ScoreRingLabel,center.X,center.Y+17,11,"F0EBFF",false,.5);
    }
}
public sealed class PitchPlot:FrameworkElement
{
    readonly Report report;
    readonly Action<double,double,Note?> listen;
    readonly VisualCollection children;
    readonly DrawingVisual baseLayer=new(),topLayer=new();
    readonly List<(Point pt,Note note)> flags=[];
    const double l=41,t=25,b=26;
    double w,h;
    int min,max;
    double hover=-1,cursor=-1;
    internal PianoKeyboard Piano {get;}
    public double Position
    {
        get=>cursor;
        set
        {
            cursor=value;
            Piano.Play(value<0?null:PianoMark.At(report,value));
            Overlay();
        }
    }
    internal void Select(PianoMark? mark)
    {
        Piano.Select(mark);
        Overlay();
    }
    public PitchPlot(Report r,Action<double,double,Note?> click)
    {
        report=r;listen=click;Cursor=Cursors.Hand;
        Piano=new(r);
        children=new VisualCollection(this){baseLayer,topLayer};
        SizeChanged+=(_,_)=>Redraw();
        MouseMove+=(_,e)=>{hover=e.GetPosition(this).X;Overlay();};
        MouseLeave+=(_,_)=>{hover=-1;Overlay();};
        MouseLeftButtonDown+=(_,e)=>ListenAt(e.GetPosition(this));
    }
    internal void ListenAt(Point pos)
    {
        foreach(var m in flags)
            if((pos-m.pt).Length<12){listen(m.note.Start,m.note.End,m.note);return;}
        var sec=At(pos.X);listen(sec,sec+.4,null);
    }
    protected override int VisualChildrenCount=>children.Count;
    protected override Visual GetVisualChild(int index)=>children[index];
    double At(double x)=>Math.Clamp((x-l)/Math.Max(1,w),0,1)*report.Duration;
    internal double X(double sec)=>l+w*sec/Math.Max(.01,report.Duration);
    double Y(double key)=>t+h*(max-key)/(max-min);
    void Redraw()
    {
        using var dc=baseLayer.RenderOpen();
        w=ActualWidth-l-12;h=ActualHeight-t-b;
        if(w<90||h<30)return;
        flags.Clear();
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
        var peak=report.Peak;
        double dataTop=Math.Max(peak?.Key??69,report.Doubts.Select(v=>Math.Min((peak?.Key??69)+7,v.Key)).DefaultIfEmpty(0).Max());
        max=(int)Math.Ceiling((dataTop+1)/6)*6;
        min=(int)Math.Floor(((report.Bottom?.Key??48)-1)/6.0)*6;
        if(max-min<18)min=max-18;
        double threshold=Math.Clamp(Y(report.Profile.HighKey),t,t+h);
        var hotZone=new LinearGradientBrush(Art.Brush("FFF1E4").Color,Art.Brush("FFFAF5").Color,90);
        dc.DrawRoundedRectangle(hotZone,null,new Rect(l,t,w,threshold-t),5,5);
        bool showThreshold=max>report.Profile.HighKey&&min<report.Profile.HighKey;
        var gridPen=new Pen(Art.Brush("E6E7F0"),1);
        for(int i=min;i<=max;i++)
        {
            if(i%12!=0 && !(i%12==5&&max-min<=36))continue;
            if(showThreshold&&Math.Abs(Y(i)-threshold)<14)continue;
            dc.DrawLine(gridPen,new(l,Y(i)),new(l+w,Y(i)));
            Art.Text(dc,this,Pitch.Name(i),l-10,Y(i),11,"646A82",false,1);
        }
        if(showThreshold)
        {
            dc.DrawLine(new Pen(Art.Brush("F2B389"),1){DashStyle=DashStyles.Dash},new(l,threshold),new(l+w,threshold));
            Art.Text(dc,this,Pitch.Name(report.Profile.HighKey),l-10,threshold,11,"A64A14",true,1);
        }
        double step=new[]{5,10,15,20,30,45,60,90,120,180,240,300,600,1200,3600}.FirstOrDefault(v=>v>=report.Duration*65/w,3600);
        var guide=new Pen(Art.Brush("DADCEBEB"),1){DashStyle=DashStyles.Dot};
        for(double sec=0;sec<report.Duration;sec+=step)
        {
            if(w-(X(sec)-l)<42)break;
            dc.DrawLine(guide,new(X(sec),t),new(X(sec),t+h));
            Art.Text(dc,this,Pitch.Time(sec),X(sec),t+h+16,11,"646A82",false,.5);
        }
        Art.Text(dc,this,Pitch.Time(report.Duration),l+w,t+h+16,11,"646A82",false,.8);
        // Keep the polyline broken across rests and changes of voice. Thin long contours in screen space.
        var g=new StreamGeometry();var hot=new StreamGeometry();
        using(var normal=g.Open())using(var top=hot.Open())
        {
            bool moved=true;double last=0;Point p=default;
            for(int i=0;i<report.Contour.Length;i++)
            {
                double val=report.Contour[i]*.01;
                if(val<=0){moved=true;continue;}
                var pt=new Point(X(i*Signal.Hop),Math.Clamp(Y(val),t,t+h));
                if(moved||Math.Abs(last-val)>5.5){normal.BeginFigure(pt,false,false);top.BeginFigure(pt,false,false);moved=false;}
                else
                {
                    if(pt.X-p.X<.65&&Math.Abs(pt.Y-p.Y)<2)continue;
                    if(val>=report.Profile.HighKey-.5){top.LineTo(pt,true,false);normal.BeginFigure(pt,false,false);}
                    else{normal.LineTo(pt,true,false);top.BeginFigure(pt,false,false);}
                }
                last=val;p=pt;
            }
        }
        foreach(var (geometry,color) in new[]{(g,Art.Lead),(hot,Art.High)})
            dc.DrawGeometry(null,new Pen(Art.Brush(color),2){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},geometry);
        foreach(var d in report.Doubts)
        {
            var center=new Point(X(d.Middle),Math.Max(t+3,Y(d.Key)));
            dc.DrawEllipse(Brushes.White,new Pen(Art.Brush("9498AE"),1.5),center,3.5,3.5);
            flags.Add((center,d));
        }
        if(peak!=null)
        {
            Point pt=new(X(peak.Middle),Y(peak.Key));var amber=Art.Brush("BA5019");
            dc.DrawLine(new Pen(Art.Brush("D97B41"),1){DashStyle=DashStyles.Dash},new(pt.X,t-3),pt);
            dc.DrawEllipse(Art.Brush("2EE97832"),null,pt,8,8);
            dc.DrawEllipse(Art.Brush(Art.High),new Pen(Brushes.White,1.8),pt,4.8,4.8);
            var cx=Math.Clamp(pt.X,l+40,l+w-40);
            dc.DrawRoundedRectangle(amber,null,new Rect(cx-40,0,80,22),7,7);
            Art.Text(dc,this,$"{peak.Label}   {Pitch.Time(peak.Start)}",cx,11,12,"FFFFFF",true,.5);
            flags.Add((pt,peak));
            for(int offset=-32;offset<=32;offset+=8)flags.Add((new Point(cx+offset,11),peak));
        }
        Overlay();
    }
    void Overlay()
    {
        using var dc=topLayer.RenderOpen();
        if(w<90||h<10)return;
        if(cursor>=0)dc.DrawLine(new Pen(Art.Brush("0BA381"),2),new(X(cursor),t),new(X(cursor),t+h));
        if(Piano.Selection is {} mark)
        {
            double x=X(mark.Time);
            dc.DrawLine(new Pen(Art.Brush("DD6B26"),1.6){DashStyle=DashStyles.Dash},new(x,t),new(x,t+h));
        }
        if(hover<l||hover>l+w)return;
        var s=At(hover);
        int value=PianoMark.Sample(report,s);
        string name=value==0?"":(value<0?"  ? ":"  ")+Pitch.Name(PianoMark.NearestKey(value));
        dc.DrawLine(new Pen(Art.Brush("564790"),1),new(hover,t),new(hover,t+h));
        double cx=Math.Clamp(hover,l+42,l+w-42);
        dc.DrawRoundedRectangle(Art.Brush("2D2945"),null,new Rect(cx-42,0,84,22),6,6);
        Art.Text(dc,this,Pitch.Time(s)+name,cx,11,12,"FFFFFF",true,.5);
        if(value!=0)dc.DrawEllipse(Art.Brush("5943C4"),new Pen(Brushes.White,1.7),new Point(hover,Math.Clamp(Y(Math.Abs(value)*.01),t,t+h)),4,4);
    }
}

public sealed class Distribution : FrameworkElement
{
    readonly Report[] reports,all;
    readonly ToolTip tip=new(){Placement=System.Windows.Controls.Primitives.PlacementMode.Mouse,StaysOpen=true};
    int min,max;double stride;
    public Distribution(Report r):this([r],0){}
    public Distribution(Report[] r,int start)
    {
        all=r;reports=r.Skip(start).Take(8).ToArray();Height=166;ClipToBounds=true;
        min=Math.Min(48,all.Select(x=>x.Bottom?.Key??48).Min());
        max=Math.Max(69,all.Select(x=>x.Peak?.Key??69).Max());
        MouseMove+=(_,e)=>{
            int key=min+(int)((e.GetPosition(this).X-2)/stride);
            if(key<min||key>max)return;
            var items=reports.Select((rep,i)=>{
                var v=rep.Bands.FirstOrDefault(v=>v.Key==key);
                string prefix=all.Length>1?(start+i+1)+"  ":"";
                return Loc.Current.DistributionTipRow(prefix,v?.Seconds??0,(v?.Seconds??0)/Math.Max(.01,rep.Sung),v?.Count??0);
            });
            tip.Content=Pitch.Name(key)+"  ·  "+$"{Pitch.Hz(key):F1} Hz\n"+string.Join("\n",items);
            tip.PlacementTarget=this;tip.IsOpen=true;
        };
        MouseLeave+=(_,_)=>tip.IsOpen=false;Unloaded+=(_,_)=>tip.IsOpen=false;
    }
    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
        var h=ActualHeight-28;
        double top=all.SelectMany(r=>r.Bands.Select(b=>b.Seconds/Math.Max(r.Sung,.01))).DefaultIfEmpty(.1).Max();
        top=Math.Max(.02,top);
        stride=Math.Max(1,(ActualWidth-4)/(max-min+1));
        for(int j=0;j<=3;j++)
        {
            double y=8+(h-8)*j/3;
            dc.DrawLine(new Pen(Art.Brush("EBEBF2"),1),new Point(0,y),new Point(ActualWidth,y));
        }
        int span=(int)Math.Max(1,Math.Ceiling(31/stride));
        double last=-100;
        for(int k=min;k<=max;k++)
        {
            double x=2+(k-min)*stride;
            if(k%span==0&&x-last>=28&&x>1&&x<ActualWidth-15)
            {
                Art.Text(dc,this,Pitch.Name(k),x+stride/2,h+15,11,"74788F",false,.5);last=x;
            }
            for(int i=0;i<reports.Length;i++)
            {
                var r=reports[i];
                var band=r.Bands.FirstOrDefault(v=>v.Key==k);
                if(band==null)continue;
                double bar=Math.Max(1,(h-8)*band.Seconds/Math.Max(.01,r.Sung)/top);
                double size=stride*.78/reports.Length;
                var color=all.Length==1?(k>=r.Profile.HighKey?Art.High:Art.Lead):Art.Colors[i%Art.Colors.Length];
                dc.DrawRoundedRectangle(Art.Brush(color),null,new Rect(x+stride*.11+i*size,h-bar,Math.Max(.6,size-.5),bar),Math.Min(3,size/3),Math.Min(3,size/3));
            }
        }
    }
}
