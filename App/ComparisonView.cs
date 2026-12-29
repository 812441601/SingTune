using System.Windows.Automation;
using static SingTune.Art;

namespace SingTune;
public partial class MainWindow
{
    void Compare(object sender,RoutedEventArgs e)=>ShowComparison();
    int comparisonPage;
    double comparisonOffset;
    void ShowComparison(bool keepPosition=false)
    {
        var items=rows.Where(v=>v.Marked).Select(v=>v.Track).ToList();
        if(items.Count<2)return;
        if(items.Any(x=>!x.Current)){Notice(()=>L.ReanalyzeBeforeCompare);return;}
        items=items.OrderByDescending(s=>s.RankScore).ThenBy(s=>s.Title).ToList();
        if(!keepPosition){StopPlayer();Scroller.ScrollToTop();comparisonPage=0;comparisonOffset=0;}
        current??=items[0];comparing=true;plot=null;Songs.SelectedIndex=-1;
        Page.Children.Clear();
        var back=Btn(L.BackToSong,()=>{if(current!=null)Go(current);});
        var arrow=IconText("\uE72B",14,"FFFFFF");arrow.Margin=new(0,0,8,0);
        back.Content=Line(arrow,Txt(L.BackToSong,13,"FFFFFF",true));
        back.Background=Brush("35FFFFFF");
        back.Height=34;
        var heading=Line(Txt(L.ComparisonTitle,23,"FFFFFF",true),Chip(L.SongCount(items.Count,items.Count),"FFFFFF","32FFFFFF"));
        var intro=Stack(Cover(Header(heading,back),90));
        var scorable=items.Where(s=>s.RankScore>=0).ToArray();
        if(scorable.Length>=2)
        {
            var a=scorable[0];var b=scorable[^1];
            var diff=new (string name,double v)[a.Report.Metrics.Length];
            for(int i=0;i<diff.Length;i++)diff[i]=(a.Report.Metrics[i].Name,a.Report.Metrics[i].Value-b.Report.Metrics[i].Value);
            var major=diff.MaxBy(d=>d.v);
            var note=L.ComparisonSummary(a,b,major.name,major.v);
            Add(intro,new Border{Child=Para(note,14,"353450"),Padding=new(22,13,22,13)});
        }
        if(scorable.Length<items.Count)
            Add(intro,new Border{Child=Para(L.UnratedComparisonNote,13,Orange),Padding=new(22,10,22,10),
                Background=Brush("FFF6EC"),CornerRadius=new(0,0,16,16)});
        var summary=Card(intro,0);
        summary.Padding=new(0);
        Add(Page,summary);
        var table=new Grid();
        var fixedColumn=new Grid{Width=L.IsEnglish?144:116,VerticalAlignment=VerticalAlignment.Top};
        for(int k=0;k<items.Count;k++)table.ColumnDefinitions.Add(new());
        void Cell(int col,int row,FrameworkElement value)
        {
            value.Margin=new Thickness(10,0,9,0);Grid.SetRow(value,row);
            if(col==0)fixedColumn.Children.Add(value);
            else {Grid.SetColumn(value,col-1);table.Children.Add(value);}
        }
        var levels=profile.Bands;
        string[] labels=L.ComparisonRowLabels(levels);
        for(int i=0;i<labels.Length;i++)
        {
            var height=new GridLength(i==0?46:i==1?64:35);
            table.RowDefinitions.Add(new(){Height=height});
            fixedColumn.RowDefinitions.Add(new(){Height=height});
            if(i%2==1)
            {
                var bg=new Border{Background=Brush(i==1?"F3F2FC":"F7F8FC"),CornerRadius=new(0,8,8,0)};
                var labelBg=new Border{Background=bg.Background,CornerRadius=new(8,0,0,8)};
                Grid.SetColumnSpan(bg,items.Count);Grid.SetRow(bg,i);table.Children.Add(bg);
                Grid.SetRow(labelBg,i);fixedColumn.Children.Add(labelBg);
            }
            Cell(0,i,Txt(labels[i],13,i==1?InkColor:Gray,i==1));
        }
        for(int i=0;i<items.Count;i++)
        {
            var s=items[i];var r=s.Report;string c=Art.Colors[i%Art.Colors.Length];
            int rank=1+items.Count(x=>x.RankScore>s.RankScore);
            var name=Btn(s.Title,()=>Go(s));
            name.ToolTip=s.Title+" · "+L.Artist(s.Artist);
            AutomationProperties.SetName(name,name.ToolTip.ToString());
            var songLabel=new DockPanel();
            var number=Txt(s.HasScore?rank.ToString():"—",12,"FFFFFF",true);
            number.HorizontalAlignment=HorizontalAlignment.Center;
            Add(songLabel,new Border{Child=number,Background=Brush(c),Height=22,MinWidth=22,CornerRadius=new(7),
                Margin=new(0,0,8,0),Padding=new(3,0,3,0)});
            Add(songLabel,Txt(s.Title,14,InkColor,true));
            name.Content=songLabel;
            name.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            name.Padding=new(0);
            var grade=Txt(L.Grade(s),12,Gray);grade.Margin=new(9,4,0,0);
            var score=Stack(Line(Txt(s.ScoreText,21,c,true),grade));
            score.VerticalAlignment=VerticalAlignment.Center;
            if(s.HasScore)Add(score,Meter(s.RankScore/100d,c),6);
            Cell(i+1,0,name);Cell(i+1,1,score);
            var d=r.Diction;
            int dictionLimit=r.Metrics.Length>6?r.Metrics[6].Limit:12;
            string[] vals=[L.Scope(r),s.PeakText,r.Bottom?.Label??"—",r.Usual,..levels.Select(k=>L.ThresholdText(r,k)),
                r.Score==null?"—":L.SecondsValue(r.Longest),r.Score==null?"—":L.LeapsPerMinute(r.Leaps),r.Score==null?"—":L.SecondsValue(r.Phrase90),
                d!=null&&s.HasScore?$"{d.Points:F2} / {dictionLimit}":"—",d!=null?L.DictionSpeedVal(d.Rate):"—",
                d!=null?L.SecondsValue(d.FastRun):"—",d?.FastRun>0?$"{d.IntervalChange:P0}":"—",
                d?.TightShare is double tight?$"{tight:P0}":"—",L.SecondsValue(r.Sung),L.Quality(r.Quality)];
            for(int j=0;j<vals.Length;j++)Cell(i+1,j+2,Txt(vals[j],13));
        }
        Add(Page,ComparisonTable(fixedColumn,table,items.Count,comparisonOffset));
        var charts=Stack(Header(Section("\uE9D2",L.PitchDistributionTitle),Txt(L.DistributionShareNote,12,Gray)));
        var graph=Stack();Add(charts,graph);
        int page=Math.Min(comparisonPage,(items.Count-1)/8);
        var source=items.Select(s=>s.Report).ToArray();
        var indicator=Txt("",12,Gray);
        Button prev=null!,next=null!;
        prev=Btn(L.PrevGroup,()=>{page--;DrawGroup();});
        next=Btn(L.NextGroup,()=>{page++;DrawGroup();});
        next.Name="NextGroupButton";
        void DrawGroup()
        {
            comparisonPage=page;
            graph.Children.Clear();var legend=new WrapPanel();int start=page*8;
            for(int i=start;i<Math.Min(start+8,items.Count);i++)
            {
                var sn=items[i];var color=Art.Colors[i%Art.Colors.Length];
                int rank=1+items.Count(x=>x.RankScore>sn.RankScore);
                var label=Txt(sn.HasScore?$"{rank}  {sn.Title}":sn.Title,12,color);label.MaxWidth=190;label.ToolTip=sn.Title;
                var dot=Dot(color);dot.Margin=new(0,0,6,0);
                var entry=Line(dot,label);entry.Margin=new(0,3,17,3);
                Add(legend,entry);
            }
            Add(graph,legend,12);Add(graph,new Distribution(source,start),12);
            indicator.Text=L.PageIndicator(start+1,Math.Min(start+8,items.Count),items.Count);
            prev.IsEnabled=start>0;next.IsEnabled=start+8<items.Count;
        }
        DrawGroup();
        if(items.Count>8)Add(charts,Header(indicator,Line(prev,next)),8);
        Add(Page,Card(charts));
    }
    Border ComparisonTable(Grid labels,Grid table,int count,double offset)
    {
        var scroll=new ScrollViewer{Content=table,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        var grid=new DockPanel();
        grid.Children.Add(labels);
        grid.Children.Add(scroll);

        // Snap the navigation buttons to whole songs. Leave the scrollbar available for free scrolling.
        double column=0;
        Button Arrow(int step,string glyph,string label)
        {
            var b=Btn(label,()=>{
                double index=Math.Round(scroll.HorizontalOffset/column);
                scroll.ScrollToHorizontalOffset((index+step)*column);
            });
            b.Content=IconText(glyph,12,Violet);
            b.Name=step<0?"PreviousColumnButton":"NextColumnButton";
            b.Width=30;b.Padding=new(0);
            b.Background=Brush("EFECFF");
            b.Margin=new(7,0,0,0);
            b.ToolTip=label;
            AutomationProperties.SetName(b,label);
            return b;
        }
        var left=Arrow(-1,"\uE76B",L.PreviousColumn);
        var right=Arrow(1,"\uE76C",L.NextColumn);
        var navigation=Line(Txt(L.ClickSongForDetails,12,Gray),left,right);
        scroll.SizeChanged+=(_,e)=>{
            if(!e.WidthChanged||scroll.ActualWidth<1)return;
            int visible=Math.Clamp((int)(scroll.ActualWidth/146),1,count);
            double index=column>0?scroll.HorizontalOffset/column:offset;
            column=scroll.ActualWidth/visible;
            table.Width=column*count;
            left.Visibility=right.Visibility=visible==count?Visibility.Collapsed:Visibility.Visible;
            scroll.ScrollToHorizontalOffset(index*column);
        };
        scroll.ScrollChanged+=(_,_)=>{
            if(column<=0)return;
            comparisonOffset=scroll.HorizontalOffset/column;
            left.IsEnabled=scroll.HorizontalOffset>.5;
            right.IsEnabled=scroll.HorizontalOffset<scroll.ScrollableWidth-.5;
        };
        var stack=Stack(Header(Section("\uE80A",L.MetricComparisonTitle),navigation));
        Add(stack,grid,8);
        return Card(stack);
    }
}
