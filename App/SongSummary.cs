using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using static SingTune.Art;

namespace SingTune;

public partial class MainWindow
{
    // Keep the artwork separate from the text so the image can crop freely on resize.
    Border Cover(UIElement content, double height)
    {
        var shade=new LinearGradientBrush(new GradientStopCollection {
            new(Brush("B2110E36").Color,0),new(Brush("78110E36").Color,.26),
            new(Brush("00110E36").Color,.46),new(Brush("00100C32").Color,.56),
            new(Brush("73100C32").Color,.77),new(Brush("AF100C32").Color,1)
        },0);
        var corners=new CornerRadius(16,16,0,0);
        var banner=new Border {
            Background=(ImageBrush)FindResource("Cover"),CornerRadius=corners,Height=height,
            Child=new Border{Background=shade,CornerRadius=corners,Padding=new(25,0,26,0),Child=content}
        };
        banner.SizeChanged+=(_,e)=>{
            if(e.WidthChanged)banner.Height=Math.Max(height,e.NewSize.Width/8.8);
        };
        return banner;
    }

    Border Overview(Song song)
    {
        var r=song.Report;
        var title=Txt(song.Title,27,"FFFFFF",true);
        title.ToolTip=song.Path;
        var extension=Path.GetExtension(song.Path).Trim('.').ToUpperInvariant();
        var byline=Txt($"{L.Artist(song.Artist)}    ·    {song.Duration}    ·    {extension}",13,"E3E1FC");
        byline.Margin=Gap(4);
        byline.ToolTip=byline.Text;
        title.HorizontalAlignment=byline.HorizontalAlignment=HorizontalAlignment.Left;

        var play=ListenButton(L.PlayOriginal,()=>_=PlayFrom(song,0,r.Duration,true),true);
        play.Height=33;
        play.Padding=new(13,0,13,0);
        var tag=Txt(L.HeroTag(r),12,"FFFFFF");
        tag.ToolTip=tag.Text;
        var actions=new DockPanel{Margin=Gap(14)};
        actions.Children.Add(play);
        actions.Children.Add(new Border{
            Background=Brush("A616113A"),BorderBrush=Brush("3DFFFFFF"),BorderThickness=new(1),
            Padding=new(10,5,10,5),Margin=new(10,0,0,0),CornerRadius=new(8),Child=tag,
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center
        });
        var info=Stack(title,byline,actions);
        info.VerticalAlignment=VerticalAlignment.Center;

        var ring=new ScoreRing(r.Score){Width=98,Height=98};
        AutomationProperties.SetName(ring,L.ScoreRingLabel+" "+song.ScoreText);
        var trial=Txt(L.TrialRating,12,"DAD7F4");
        trial.Margin=Gap(5);
        var grade=Stack(Txt(L.Grade(song),21,"FFFFFF",true),trial);
        grade.VerticalAlignment=VerticalAlignment.Center;
        grade.Margin=new(15,0,0,0);
        var score=Line(ring,grade);
        score.Margin=new Thickness(12,0,0,0);
        var banner=Cover(Header(info,score),144);
        banner.SizeChanged+=(_,e)=>{
            if(e.WidthChanged)title.MaxWidth=byline.MaxWidth=Math.Max(180,e.NewSize.Width*.45-25);
        };
        var body=Stack(banner);

        var stats=new UniformGrid{Rows=1,Margin=new(8,9,8,9)};
        void Stat(string icon,string name,string value,string hint,Action? click)
        {
            var glyph=IconText(icon,14,Violet);
            glyph.Margin=new(0,0,7,0);
            var label=Line(glyph,Txt(name,12,Gray));
            var number=Txt(value,23,InkColor,true);
            number.Margin=new(0,2,0,3);
            var group=Stack(label,number,Txt(hint,12,Gray));
            group.VerticalAlignment=VerticalAlignment.Center;
            var cell=new Border{Height=80};
            if(stats.Children.Count!=0)
            {
                cell.BorderBrush=Brush(RuleColor);
                cell.BorderThickness=new(1,0,0,0);
            }
            var pad=new Thickness(13,0,4,0);
            if(click!=null)
            {
                var b=Btn(name,click);
                b.Content=group;
                b.Height=80;
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                b.FontWeight=FontWeights.Normal;
                b.Margin=new(3,0,3,0);
                b.Padding=pad;
                b.ToolTip=L.AuditionTip;
                AutomationProperties.SetName(b,$"{name} {value}  {hint}  {L.AuditionTip}");
                cell.Child=b;
            }
            else
            {
                group.Margin=new Thickness(pad.Left+3,0,0,0);
                cell.Child=group;
            }
            stats.Children.Add(cell);
        }

        var peak=r.Peak;
        var low=r.Bottom;
        Stat("\uE74A",L.PeakNoteLabel,song.PeakText,peak==null?L.NoReliablePeak:L.PeakHint(peak),
            peak==null?null:()=>Preview(peak.Start,peak.End,peak));
        Stat("\uE8AB",L.VocalRangeLabel,r.Range,peak==null||low==null?L.Unavailable:L.SpanSemitones(peak.Key-low.Key),
            low==null?null:()=>Preview(low.Start,low.End,low));
        Stat("\uEB05",L.HighShareLabel,song.HighText,L.HighShareHint(r.Profile.HighKey,r.High),
            r.High>0&&r.Score!=null?()=>Preview(r.DenseAt,r.DenseAt+15):null);
        Stat("\uE916",L.LongestHighLabel,r.Score!=null?L.SecondsValue(r.Longest):"—",
            r.Longest>0?L.FromTime(r.LongestAt):r.Score==null?L.LowData:L.NotDetected,
            r.Longest>0?()=>Preview(r.LongestAt,r.LongestAt+r.Longest):null);
        Add(body,stats);

        var notes=new List<string>();
        if(!song.Current)notes.Add(L.OldRevisionBanner);
        if(r.Warning!="")notes.Add(L.Warning(r.Warning));
        if(r.SustainedMinimum is int floor)notes.Add(L.SustainedFloorBanner(floor,r.Metrics.Sum(m=>m.Value)));
        if(notes.Count>0)
        {
            var icon=IconText("\uE946",15,"B55B19");
            icon.Margin=new(0,0,9,0);
            var row=new DockPanel();
            row.Children.Add(icon);
            row.Children.Add(Para(string.Join("\n",notes),12.5,"854818"));
            Add(body,new Border{Background=Brush("FFF6EC"),Padding=new(23,7,22,7),CornerRadius=new(0,0,16,16),Child=row});
        }
        var overview=Card(body,0);
        overview.Padding=new(0);
        return overview;
    }
}
