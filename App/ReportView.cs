using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using static SingTune.Art;

namespace SingTune;
public partial class MainWindow
{
    const string InkColor="1B1C32",Gray="646A82",Violet="5C43CD",Orange="AE531D",RuleColor="E7E8F2";
    static Thickness Gap(double t)=>new(0,t,0,0);
    static TextBlock Txt(string text,double size=14,string color=InkColor,bool bold=false)
        =>new(){Text=text,FontSize=size,Foreground=Brush(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    static TextBlock Para(string text,double size=13,string color=Gray)
    {
        var v=Txt(text,size,color);v.TextWrapping=TextWrapping.Wrap;v.LineHeight=size*1.65;return v;
    }
    static StackPanel Stack(params UIElement[] items)
    {
        var p=new StackPanel();foreach(var item in items)p.Children.Add(item);return p;
    }
    static StackPanel Line(params UIElement[] items)
    {
        var p=Stack(items);p.Orientation=Orientation.Horizontal;return p;
    }
    static DockPanel Header(UIElement left,UIElement right)
    {
        DockPanel.SetDock(right,Dock.Right);var d=new DockPanel();d.Children.Add(right);d.Children.Add(left);return d;
    }
    Border Card(UIElement child,double margin=15)=>new(){Style=(Style)FindResource("Card"),Child=child,Margin=Gap(margin)};
    Button Btn(string text,Action action,string cls="Ghost",string color=Violet)
    {
        var b=new Button{Content=Txt(text,13,color,true),Style=(Style)FindResource(cls),Height=30};
        b.Click+=(_,_)=>action();return b;
    }
    Button ListenButton(string text,Action action,bool onCover=false)
    {
        string color=onCover?"30205F":Violet;
        var b=Btn(text,action);
        var icon=IconText("\uF5B0",12,color);
        icon.Margin=new(0,0,7,0);
        b.Content=Line(icon,Txt(text,13,color,true));
        b.Background=Brush(onCover?"FFFFFF":"F0EDFF");
        AutomationProperties.SetName(b,text);
        return b;
    }
    static StackPanel Section(string icon,string title)
    {
        var glyph=IconText(icon,17,Violet);
        glyph.Margin=new(0,0,9,0);
        return Line(glyph,Txt(title,16,InkColor,true));
    }
    static Border Chip(string text,string fg,string bg)=>new(){Background=Brush(bg),CornerRadius=new(7),
        Margin=new Thickness(10,0,0,0),Padding=new(9,4,9,4),Child=Txt(text,12,fg,true),VerticalAlignment=VerticalAlignment.Center};
    static Border Dot(string c)=>new(){Background=Brush(c),Width=8,Height=8,CornerRadius=new(4),Margin=new(14,0,6,0)};
    static TextBlock IconText(string code,int size=15,string color=Gray)
    {
        var t=Txt(code,size,color);t.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");return t;
    }
    static Border Divider()=>new(){Height=1,Background=Brush(RuleColor),Margin=new(0,13,0,13)};
    static Border Meter(double fraction,string color)
    {
        var grid=new Grid();
        double part=Math.Clamp(fraction,0,1);
        grid.ColumnDefinitions.Add(new(){Width=new(part,GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new(){Width=new(1-part,GridUnitType.Star)});
        Add(grid,new Border{Background=Brush(color),CornerRadius=new(4)});
        return new Border{Height=7,CornerRadius=new(4),Background=Brush("EEEDF6"),Child=grid};
    }
    static Grid Pair(Border left,Border right)
    {
        var pair=new Grid();
        pair.ColumnDefinitions.Add(new());
        pair.ColumnDefinitions.Add(new());
        pair.RowDefinitions.Add(new(){Height=GridLength.Auto});
        pair.RowDefinitions.Add(new(){Height=GridLength.Auto});
        Grid.SetColumn(right,1);
        Add(pair,left);Add(pair,right);
        pair.SizeChanged+=(_,e)=>{
            if(!e.WidthChanged)return;
            bool narrow=e.NewSize.Width<690;
            Grid.SetColumnSpan(left,narrow?2:1);
            Grid.SetColumnSpan(right,narrow?2:1);
            Grid.SetColumn(right,narrow?0:1);
            Grid.SetRow(right,narrow?1:0);
            left.Margin=new(0,15,narrow?0:7,0);
            right.Margin=new(narrow?0:7,15,0,0);
        };
        return pair;
    }
    static void Add(Panel p,UIElement element,double top=0)
    {
        if(top!=0&&element is FrameworkElement fe)fe.Margin=Gap(top);p.Children.Add(element);
    }
    void Details(Song s,bool keepPosition=false)
    {
        if(!keepPosition){StopPlayer();Scroller.ScrollToTop();}
        comparing=false;current=s;Page.Children.Clear();
        Report r=s.Report;
        Add(Page,Overview(s));
        Note? Highlight(string name)=>name switch {"最高音"=>r.Peak,"低音与跨度"=>r.Bottom,_=>null};
        var chart=Stack();
        var hollow=Dot("FFFFFF");hollow.BorderBrush=Brush("9095AD");hollow.BorderThickness=new(1.5);
        var key=Line(Dot(Art.Lead),Txt(L.LegendLead,12,Gray),Dot(Art.High),Txt(L.LegendHigh(r.Profile.HighKey),12,Gray),hollow,Txt(L.LegendDoubt,12,Gray));
        Add(chart,Header(Section("\uE9D9",L.PitchContourTitle),key));
        plot=new(r,Preview){Height=PlotHeight};Add(chart,plot,6);
        Add(chart,plot.Piano,7);
        var hint=IconText("\uE7F6",14);hint.Margin=new(0,0,7,0);
        var bottom=Line(hint,Txt(L.ClickContourHint,12,Gray));
        var doubts=Btn(L.DoubtsButton(r.Doubts.Length),()=>ShowDoubts(r));
        if(r.Doubts.Length==0)doubts.Visibility=Visibility.Collapsed;
        var review=Btn(L.ReviewButton,()=>ShowReview(r));
        if(r.Review.Length==0&&!r.IsDuet)review.Visibility=Visibility.Collapsed;
        Add(chart,Header(bottom,Line(review,doubts)),3);
        var chartCard=Card(chart,14);chartCard.Padding=new(21,15,21,9);Add(Page,chartCard);
        var dist=Stack(Header(Section("\uE9D2",L.PitchDistributionTitle),Txt(L.BySungDuration,12,Gray)));
        Add(dist,new Distribution(r){Height=164},11);
        Add(dist,Header(Txt(L.UsualRangeLabel,13,Gray),Txt(r.Usual,14,Violet,true)),5);
        var heading=Header(Section("\uE9D5",L.DifficultyBreakdownTitle),Txt(L.ScoreOverLimit,12,Gray));
        heading.Margin=new Thickness(0,0,0,6);
        var split=Stack(heading);
        foreach(var m in r.Metrics)
        {
            var head=Txt(L.MetricName(m.Name),13);
            head.Width=L.IsEnglish?116:79;
            var tail=Txt($"{m.Value:F1} / {m.Limit}",12,Gray);
            tail.TextAlignment=TextAlignment.Right;
            tail.Width=68;
            var bar=Meter(m.Value/m.Limit,m.Name.StartsWith("高音")?"7055E0":"9B8BEA");
            var row=Header(bar,tail);row.Children.Insert(0,head);
            var detail=L.MetricDetail(r,m);
            if(m.At is double at&&(m.Value>0||m.Name=="吐字与节奏"))
            {
                var listen=Btn(head.Text,()=>Preview(at,at+3,Highlight(m.Name)));
                listen.Content=row;
                listen.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                listen.ToolTip=detail;
                listen.Padding=new(5,0,5,0);
                listen.Margin=new(-5,0,-5,0);
                AutomationProperties.SetName(listen,head.Text+" "+tail.Text+" "+L.AuditionTip);
                Add(split,listen);
            }
            else
            {
                row.Height=30;row.ToolTip=detail;
                Add(split,row);
            }
        }
        if(r.Metrics.Length==0)Add(split,Para(L.NoMetricsFallback),18);
        Add(Page,Pair(Card(dist),Card(split)));
        if(r.Diction is {} diction)Add(Page,DictionCard(diction,r.Score!=null,r.Version>=6,r.Profile.PassKey));
        else if(s.Current&&s.HasScore)Add(Page,Para(L.NoDictionFallback),10);
        if(r.Findings.Length>0)
        {
            var points=Stack(Header(Section("\uE8D6",L.KeyPassagesTitle),Txt(L.ClickTimeToAudition,12,Gray)));
            foreach(var f in r.Findings)
            {
                double length=f.Title switch {
                    "高音最集中的 15 秒"=>15,"最长连续高音"=>Math.Max(1,r.Longest),"密集吐字"=>3,
                    "最高音"=>r.Peak?.Seconds??1,"长句与停顿" or "长句与换气"=>Math.Max(5,r.Phrase90),_=>5};
                var play=ListenButton(Pitch.Time(f.Time),()=>Preview(f.Time,f.Time+length,Highlight(f.Title)));
                play.MinWidth=84;
                var text=Stack(Txt(L.FindingTitle(f.Title),14,InkColor,true),Para(L.FindingText(r,f)));
                text.Margin=new(17,0,0,0);
                var row=new DockPanel();
                row.Children.Add(play);row.Children.Add(text);
                Add(points,Divider());
                Add(points,row);
            }
            Add(Page,Card(points));
        }
        var ranges=Stack(Header(Section("\uE916",L.HighBandsTitle),Txt(L.HighBandsNote,12,Gray)));
        var bands=new UniformGrid{Rows=1};
        foreach(int keyNo in r.Profile.Bands)
        {
            var box=Stack(Txt(L.BandAndUp(keyNo),12,Gray));
            box.Margin=new(0,0,18,0);
            Add(box,Txt(L.ThresholdText(r,keyNo),16,InkColor,true),5);
            Add(box,Meter(r.Above(keyNo)/Math.Max(.01,r.Sung),Art.High),10);
            Add(bands,box);
        }
        Add(ranges,bands,16);Add(Page,Card(ranges));
        var footer=Para(L.ReportFooter(r,s),12,Gray);Add(Page,footer,14);
    }
    Border DictionCard(DictionStats d,bool scored,bool rev6,int passKey)
    {
        var listen=Line(ListenButton(L.DictionPeakBtn(d.Start),()=>Preview(d.Start,d.Start+3)));
        void Clip(string label,double start,double length)
        {
            var b=ListenButton(label,()=>Preview(start,start+length));
            b.Margin=new(7,0,0,0);
            Add(listen,b);
        }
        if(d.FastRun>0)Clip(L.DictionRunBtn(d.RunStart),d.RunStart,d.FastRun);
        if(rev6&&d.HighDictionStart is double hs&&d.HighPoints>0)Clip(L.DictionHighBtn(hs),hs,4);
        int totalLimit=rev6?12:4;
        var title=Line(Section("\uE720",L.DictionCardTitle),
            Chip(scored?$"{d.Points:F2} / {totalLimit}":L.ObservationOnly,Violet,"F0EDFF"));
        var top=Header(title,listen);
        top.SizeChanged+=(_,e)=>{
            if(!e.WidthChanged)return;
            var compact=e.NewSize.Width<682;
            DockPanel.SetDock(listen,compact?Dock.Bottom:Dock.Right);
            listen.Margin=Gap(compact?12:0);
        };
        var panel=Stack(top,Divider());
        var parts=new UniformGrid{Rows=1};
        void Part(string label,string value,double points,double limit,string hint)
        {
            var number=Txt(value,17,InkColor,true);number.Margin=new(0,5,0,4);
            var cell=Stack(Txt(label,12,Gray),number,Txt(scored?L.DictionPointsText(points,limit):L.Unscored,12,Violet));
            cell.ToolTip=hint;
            Add(parts,cell);
        }
        Part(L.DictionSpeedLabel,L.DictionSpeedVal(d.Rate),d.SpeedPoints,rev6?3.6:1.6,L.DictionSpeedHint);
        Part(L.DictionRunLabel,d.FastRun>0?L.SecondsValue(d.FastRun):L.DictionNone,d.RunPoints,rev6?2.4:1,L.DictionRunHint);
        Part(L.DictionRhythmLabel,d.FastRun==0?"—":L.DictionIntervalVal(d.IntervalChange),d.RhythmPoints,rev6?1.8:.8,L.DictionRhythmHint(d.Offbeat));
        Part(L.DictionBreathLabel,d.TightShare is double share?$"{share:P0}":L.Under4Seconds,d.BreathPoints,rev6?1.2:.6,L.DictionBreathHint);
        if(rev6)
            Part(L.DictionHighLabel,d.HighDictionRate>0?L.DictionHighVal(d.HighDictionRate):L.DictionNone,d.HighPoints,3.0,L.DictionHighHint(passKey));
        Add(panel,parts);
        Add(panel,Para(L.DictionFootnote,12,Gray),15);
        var card=Card(panel);card.Name="DictionPanel";return card;
    }
    void ShowDoubts(Report report)
    {
        Dialog(L.DoubtsTitle,L.DoubtsDesc);
        foreach(var d in report.Doubts)
        {
            var b=ListenButton(Pitch.Time(d.Start),()=>{Shade.Visibility=Visibility.Collapsed;Preview(d.Start,d.End,d);});
            Add(ModalBody,Header(Txt(L.DoubtRow(d),14,InkColor,true),b),12);
        }
    }
    void ShowReview(Report r)
    {
        Dialog(L.ReviewTitle,L.ReviewDesc);
        if(r.IsDuet)
        {
            Add(ModalBody,Txt(L.ReviewDuetHeader(r),15,InkColor,true),16);
            Add(ModalBody,Para(L.ReviewDuetDetail(r)),5);
        }
        Add(ModalBody,Para(L.ReviewCommonDetail(r)),10);
        Add(ModalBody,Divider());
        foreach(var clip in r.Review)
        {
            var b=ListenButton(Pitch.Time(clip.Start),()=>{Shade.Visibility=Visibility.Collapsed;Preview(clip.Start,clip.End);});
            Add(ModalBody,Header(Txt(L.ReviewClipRow(clip),13,InkColor,true),b),10);
        }
    }
}
