using NAudio.Wave;
using static SingTune.Art;

namespace SingTune;
public partial class MainWindow
{
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(60)};
    MediaFoundationReader? reader;
    WaveOutEvent? output;
    double stopAt,origin;
    bool updating;
    Song? playing;
    void Preview(double start,double end,Note? note=null)
    {
        if(current==null)return;
        // Keep the clicked instant independent of pre-roll, seeks and playback failures.
        plot?.Select(PianoMark.At(current.Report,start,note));
        _=PlayFrom(current,Math.Max(0,start-2),current.Report.Duration,false);
    }
    async Task<bool> Relink(Song song)
    {
        var d=AudioDialog(false);if(d.ShowDialog(this)!=true)return false;
        try
        {
            if(await Song.Identify(d.FileName)!=song.Id){Notice(()=>L.RelinkMismatch);return false;}
            var linked=song with {Path=d.FileName};
            var selected=current?.Id==song.Id?plot?.Piano.Selection:null;
            Save(linked);Go(linked);plot?.Select(selected);return true;
        }
        catch(Exception ex){var msg=ex.Message;Notice(()=>L.RelinkFailed(msg));return false;}
    }
    string? verifiedPath,verifiedId;
    DateTime verifiedTime;
    long playVersion;
    async Task PlayFrom(Song song,double start,double end,bool full)
    {
        StopPlayer();
        long version=playVersion;
        try
        {
            if(!File.Exists(song.Path))
            {
                if(MessageBox.Show(this,L.MissingAudioBody,L.MissingAudioTitle,MessageBoxButton.YesNo,MessageBoxImage.Information)!=MessageBoxResult.Yes)return;
                if(!await Relink(song))return;
                song=current!;version=playVersion;
            }
            DateTime modified=File.GetLastWriteTimeUtc(song.Path);
            if(verifiedId!=song.Id||verifiedPath!=song.Path||verifiedTime!=modified)
            {
                string id=await Song.Identify(song.Path);
                if(version!=playVersion||shuttingDown)return;
                if(id!=song.Id){Notice(()=>L.AudioChangedNotice);return;}
                verifiedPath=song.Path;verifiedTime=modified;verifiedId=id;
            }
            reader=new MediaFoundationReader(song.Path);
            origin=Math.Max(0,Math.Min(start,song.Report.Duration-.05));
            reader.CurrentTime=TimeSpan.FromSeconds(origin);
            stopAt=Math.Min(song.Report.Duration,end);
            output=new WaveOutEvent{DesiredLatency=100,NumberOfBuffers=3};
            output.Init(reader);
            playing=song;updating=true;
            Seek.Maximum=song.Report.Duration;Seek.Value=origin;updating=false;
            CurrentTime.Text=Pitch.Time(origin);EndTime.Text=Pitch.Time(song.Report.Duration);
            NowPlaying.Text=song.Title;
            output.Play();PauseIcon.Text="\uE769";PlayerBar.Visibility=Visibility.Visible;timer.Start();
            if(plot!=null)
            {
                plot.Position=origin;
                if((!full||start==0)&&plot.Parent is FrameworkElement chart)chart.BringIntoView();
            }
        }
        catch(Exception ex){StopPlayer();var msg=ex.GetBaseException().Message;Notice(()=>L.PlaybackFailed(msg));}
    }
    void SeekChanged(object sender,RoutedPropertyChangedEventArgs<double> e)
    {
        if(updating||reader==null||playing==null||output==null)return;
        var s=playing;double pos=e.NewValue;
        _=PlayFrom(s,pos,s.Report.Duration,true);
    }
    void Tick(object? sender,EventArgs e)
    {
        if(output==null||reader==null||output.PlaybackState==PlaybackState.Paused)return;
        try
        {
            var seconds=origin+output.GetPosition()/(double)reader.WaveFormat.AverageBytesPerSecond;
            if(output.PlaybackState==PlaybackState.Stopped||seconds>=stopAt){StopPlayer();return;}
            if(plot!=null)plot.Position=seconds;
            CurrentTime.Text=Pitch.Time(seconds);updating=true;Seek.Value=seconds;updating=false;
        }
        catch{StopPlayer();}
    }
    void PlayPause(object sender,RoutedEventArgs e)
    {
        if(output==null){if(current!=null)_=PlayFrom(current,0,current.Report.Duration,true);return;}
        if(output.PlaybackState==PlaybackState.Playing){output.Pause();PauseIcon.Text="\uE768";}
        else{output.Play();PauseIcon.Text="\uE769";}
    }
    void Stop(object sender,RoutedEventArgs e)=>StopPlayer();
    void StopPlayer()
    {
        playVersion++;timer.Stop();
        if(plot!=null)plot.Position=-1;
        PlayerBar.Visibility=Visibility.Collapsed;
        var old=output;output=null;playing=null;
        try{old?.Stop();}finally{old?.Dispose();reader?.Dispose();reader=null;}
    }
    void Dialog(string title,string text)
    {
        ModalTitle.Text=title;ModalBody.Children.Clear();
        Add(ModalBody,Para(text,14,"52566E"));Shade.Visibility=Visibility.Visible;ModalScroll.ScrollToTop();
        ModalClose.Focus();
    }
    void Help(object sender,RoutedEventArgs e)
    {
        Dialog(L.HelpTitle,L.HelpIntro(profile));
        Add(ModalBody,Txt(L.ScoreScale,15,InkColor,true),17);
        var scale=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};
        for(int low=0;low<100;low+=20)
        {
            var colors=ScoreColor.Palette(low);
            var range=Txt($"{low}–{(low==80?100:low+19)}",15,colors.Text,true);
            var label=Txt(L.ScoreGrade(low),12,colors.Text);
            range.TextAlignment=label.TextAlignment=TextAlignment.Center;
            label.Margin=Gap(2);
            Add(scale,new Border{Child=Stack(range,label),Background=Brush(colors.Fill),
                CornerRadius=new(9),Padding=new(0,9,0,9),Margin=new(0,0,6,0)});
        }
        Add(ModalBody,scale,11);
        Add(ModalBody,Para(L.ScoreGuide),8);
        foreach(var (name,content) in L.HelpSections(profile))
        {
            Add(ModalBody,Divider());
            Add(ModalBody,Txt(name,15,InkColor,true));Add(ModalBody,Para(content),6);
        }
        var l=Btn(L.ViewLicenses,Licenses);l.HorizontalAlignment=HorizontalAlignment.Left;Add(ModalBody,l,12);
    }
    void Licenses()
    {
        Dialog(L.LicensesTitle,L.LicensesDesc);
        foreach(var a in new[]{typeof(Report).Assembly,typeof(MainWindow).Assembly})
            foreach(string key in a.GetManifestResourceNames().Where(k=>k.StartsWith("LICENSE-",StringComparison.Ordinal)).Order())
            {
                string name=Path.GetFileNameWithoutExtension(key)[8..];
                var button=Btn(name,()=>{
                    using var sr=new StreamReader(a.GetManifestResourceStream(key)!);
                    ModalTitle.Text=name;ModalBody.Children.Clear();
                    var back=Btn(L.AllLicensesBack,Licenses);back.HorizontalAlignment=HorizontalAlignment.Left;Add(ModalBody,back);
                    Add(ModalBody,new TextBox{Text=sr.ReadToEnd(),IsReadOnly=true,Height=Math.Min(420,ActualHeight*.55),
                        VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
                        BorderThickness=new(0),FontSize=12,TextWrapping=TextWrapping.Wrap},8);
                    ModalScroll.ScrollToTop();
                });
                button.HorizontalAlignment=HorizontalAlignment.Left;Add(ModalBody,button,4);
            }
    }
    void DismissShade(object sender,MouseButtonEventArgs e){if(e.OriginalSource==Shade)Shade.Visibility=Visibility.Collapsed;}
    void CloseModal(object sender,RoutedEventArgs e)=>Shade.Visibility=Visibility.Collapsed;
}
