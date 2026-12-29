using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;
using NAudio.Wave;

namespace SingTune;
public partial class MainWindow
{
    static void CheckLocalization()
    {
        foreach(string tag in new[]{"zh","zh-CN","zh-TW","zh-HK","zh-SG","zh-MO","zh-Hans","zh-Hant"})
            if(Loc.Detect(CultureInfo.GetCultureInfo(tag))!=AppLanguage.Chinese)
                throw new Exception("Expected Chinese for "+tag);
        foreach(string tag in new[]{"en","en-US","en-GB","ja-JP","ko-KR","fr-FR","de-DE","es-ES","ru-RU"})
            if(Loc.Detect(CultureInfo.GetCultureInfo(tag))!=AppLanguage.English)
                throw new Exception("Expected English for "+tag);
        if(Loc.Detect(CultureInfo.InvariantCulture)!=AppLanguage.English)
            throw new Exception("Expected English for InvariantCulture");
        if(Loc.Parse("zh")!=AppLanguage.Chinese||Loc.Parse("en")!=AppLanguage.English||Loc.Parse("ja")!=null||Loc.Parse(null)!=null)
            throw new Exception("Loc.Parse mismatch");
        var probe=new Loc();
        probe.SetLanguage(AppLanguage.English);
        var hasCjk=new Regex(@"[\u4e00-\u9fff]");
        var sample=new Report
        {
            Duration=180,IsDuet=true,UsedSeparator=true,Sung=90,High=18,Longest=4.5,LongestAt=30,
            DenseAt=60,DenseSeconds=10.2,Phrase90=5.1,Leaps=4.2,PassaggioLeaps=1.8,Changes=1.5,
            Q25=55,Q75=67,Score=58,Quality="需留意",
            Warning="检测到疑似男女对唱。只计可辨认的男声，无法确认的重唱片段未计分。",
            Peak=new(70,62,62.6,.6,.95,.8,false),Bottom=new(48,12,12.5,.5,.9,.7,false),
            Diction=new(120,5.2,40,8.4,38,.25,.4,.6,2.1,1.5,.9,.7,1.4,3.2,65),
            Review=[new("疑似女声独唱",10,13,65,0),new("倍频修正",20,21,72,60),new("重唱中跟踪男声",50,53,62,62)],
            Metrics=[
                new("高音负担",15,26,"",60),
                new("高音密度",10,18,"",30),
                new("最高音",7,10,"A♯4 · 持续 0.60 秒，另参考第 99 百分位 A4",62),
                new("低音与跨度",8,12,"跨度 7 分（完整 22 半音，中间 98% 跨 18），低音 5 分（最低 C3，第 1 百分位 D3）。",12),
                new("旋律变化",6,12,"",25),
                new("长句负担",5,10,"0.25 秒气口分句，较长乐句纯发声约 5.1 秒（高音耗气加权 6.8），连续紧促段耗气 14.2。",15),
                new("吐字与节奏",6.6,12,"",40)
            ],
            Findings=[
                new("高音最集中的 15 秒","",60),
                new("旋律起伏","每秒约 1.5 次换音，每分钟约 1.8 次跨换声区大跳，重点跳跃 12 个半音。",25),
                new("长句与换气","较长乐句发声 5.5 秒（耗气加权 7.2），最长无从容气口连段耗气 14.2。",15)
            ]
        };
        string[] checks=[
            probe.WindowTitle,probe.Scope(sample),probe.ReportGrade(sample),probe.Quality(sample.Quality),
            probe.Warning(sample.Warning),probe.HeroTag(sample),probe.DictionSummary(sample.Diction!),
            probe.StatusText("分离主唱 · DirectML"),probe.StatusText("分离重唱声部 · CPU · 50%"),
            probe.ErrorText("不支持的文件格式"),probe.Artist("本地音频"),
            probe.SaveVoiceModeSessionOnly("记录库为只读"),
            ..sample.Review.Select(probe.ReviewClipRow),
            ..sample.Metrics.Select(m=>probe.MetricName(m.Name)+" "+probe.MetricDetail(sample,m)),
            ..sample.Findings.Select(f=>probe.FindingTitle(f.Title)+" "+probe.FindingText(sample,f))
        ];
        foreach(string text in checks)
            if(hasCjk.IsMatch(text))throw new Exception("Untranslated CJK text in English mode: "+text);
    }

    static void CheckPiano()
    {
        int whites=0;
        for(int key=21;key<=108;key++)
        {
            bool black="010100101010"[key%12]=='1';
            if(PianoKeyboard.IsBlack(key)!=black||PianoKeyboard.Center(key)!=whites+(black?0:.5))
                throw new Exception("Misplaced key "+key);
            if(!black)whites++;
        }
        if(whites!=52||PianoKeyboard.Center(60)!=23.5)throw new Exception("Keyboard span");
        var r=new Report{Duration=2,Contour=[2100,10800,2040,10900,0,-6600,6049,6051]};
        int?[] keys=[21,108,null,null,null,null,60,61,null];
        for(int i=0;i<keys.Length;i++)
            if(PianoMark.At(r,(i+.5)*Signal.Hop).Key!=keys[i])throw new Exception("Incorrect key at frame "+i);
        var peak=new Note(70,0,.2,.2,1,1,false);
        if(PianoMark.At(r,0,peak).Key!=70||PianoMark.At(r,0,peak with {Doubtful=true}).Key!=null||
            PianoMark.At(new Report{Duration=1},0).Key!=null||PianoMark.At(r,-1).Key!=null)
            throw new Exception("Note or missing pitch");
    }

    void CheckHeaderAndSidebarLayout(string stage)
    {
        var root=(FrameworkElement)Content;
        Rect Bounds(FrameworkElement e)=>new(e.TranslatePoint(new Point(),root),new Size(e.ActualWidth,e.ActualHeight));
        var help=Bounds(HelpButton);
        var lang=Bounds(LanguageSwitch);
        var folder=Bounds(ImportFolderButton);
        var files=Bounds(ImportFilesButton);
        var compare=Bounds(CompareButton);
        if(lang.Left<help.Right-0.5||lang.Right>root.ActualWidth+0.5)
            throw new Exception($"[{stage}] Language switch must sit to the right of scoring guide");
        if(rows.Count==0)
        {
            var first=Bounds(StartImport);
            var second=Bounds(StartFolder);
            if(Sidebar.IsVisible||!StartImport.IsVisible||!StartFolder.IsVisible||
               first.Right>second.Left||first.Top!=second.Top||second.Right>root.ActualWidth||
               Math.Max(first.Bottom,second.Bottom)>root.ActualHeight)
                throw new Exception($"[{stage}] Empty library import actions missing or overlapping");
            return;
        }
        if(!Sidebar.IsVisible||EmptyState.IsVisible)
            throw new Exception($"[{stage}] Missing library");
        if(folder.Bottom>compare.Top+0.5||files.Bottom>compare.Top+0.5)
            throw new Exception($"[{stage}] Import buttons must sit above CompareButton");
        if(files.Left<folder.Right-0.5||folder.Left<compare.Left-1||files.Right>compare.Right+1)
            throw new Exception($"[{stage}] Import buttons misaligned with sidebar compare button");
        foreach(var label in new[]{ImportFolderLabel,ImportFilesLabel})
        {
            var fmt=new FormattedText(label.Text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,
                new Typeface(label.FontFamily,label.FontStyle,label.FontWeight,label.FontStretch),
                label.FontSize,Brushes.Black,null,TextOptions.GetTextFormattingMode(label),
                VisualTreeHelper.GetDpi(label).PixelsPerDip);
            if(fmt.WidthIncludingTrailingWhitespace>label.ActualWidth+0.5)
                throw new Exception($"[{stage}] Truncated label '{label.Text}' ({fmt.WidthIncludingTrailingWhitespace:F1} > {label.ActualWidth:F1})");
        }
    }

    partial void RunQa()
    {
        var folder=Environment.GetEnvironmentVariable("SINGTUNE_SHOTS");
        if(string.IsNullOrEmpty(folder))return;
        ShowInTaskbar=false;Left=-8000;Top=-8000;
        async Task SaveScreen(string name,FrameworkElement? target=null)
        {
            await Dispatcher.InvokeAsync(UpdateLayout,DispatcherPriority.ApplicationIdle);
            await Task.Delay(80);
            var element=target??(FrameworkElement)Content;
            var shot=new RenderTargetBitmap((int)element.ActualWidth,(int)element.ActualHeight,96,96,PixelFormats.Pbgra32);
            if(target==null)shot.Render(element);
            else
            {
                // Render in the card's own coordinates, independent of the scroll offset.
                var visual=new DrawingVisual();
                using(var dc=visual.RenderOpen())
                    dc.DrawRectangle(new VisualBrush(element),null,new Rect(element.RenderSize));
                shot.Render(visual);
            }
            var p=new PngBitmapEncoder();p.Frames.Add(BitmapFrame.Create(shot));
            using var file=File.Create(Path.Combine(folder,name+".png"));p.Save(file);
        }
        Dispatcher.BeginInvoke(async ()=>{
            try {
                Directory.CreateDirectory(folder);
                CheckLocalization();
                CheckPiano();
                var initialLang=L.Language;
                if(LanguageSwitch.IsChecked!=(initialLang==AppLanguage.English))
                    throw new Exception("Language switch did not match active language");
                if(db is {ReadOnly:false} && db.ReadLanguage()!=L.Code)
                    throw new Exception("Initial detected language was not persisted");
                var expectedInitial=db?.ReadVoiceMode()??VocalProfile.Male;
                var expectedTab=expectedInitial.Mode switch {VoiceMode.Male=>MaleMode,VoiceMode.Female=>FemaleMode,_=>CustomMode};
                if(profile!=expectedInitial||expectedTab.IsChecked!=true||Shade.IsVisible)
                    throw new Exception("Initial mode");
                if(rows.Any(r=>r.Track.Current&&r.Track.Report.Profile!=profile))
                    throw new Exception("Initial rows did not match restored mode");
                if(Environment.GetEnvironmentVariable("SINGTUNE_VERIFY_RESTORE") is {Length:>0} expectSpec)
                {
                    var parts=expectSpec.Split(':');
                    string actualMode=profile.Mode switch
                    {
                        VoiceMode.Male=>"male",
                        VoiceMode.Female=>"female",
                        _=>profile.FemalePart?"custom_female":"custom_male"
                    };
                    if(parts.Length!=2||L.Code!=parts[0]||actualMode!=parts[1])
                        throw new Exception($"Restore mismatch: expected {expectSpec}, got {L.Code}:{actualMode}");
                    File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS");
                    return;
                }
                if(rows.Count==0)
                {
                    await SaveScreen("empty");
                    CheckHeaderAndSidebarLayout("empty");
                    LanguageSwitch.IsChecked=!L.IsEnglish;
                    await SaveScreen(L.IsEnglish?"empty-en":"empty-zh");
                    CheckHeaderAndSidebarLayout(L.IsEnglish?"empty-en":"empty-zh");
                    if(L.Language==initialLang||Title!=L.WindowTitle)throw new Exception("Empty-state language switch");
                    LanguageSwitch.IsChecked=initialLang==AppLanguage.English;
                    double originalWidth=Width,originalHeight=Height;
                    Width=960;Height=630;
                    await SaveScreen("empty-small");
                    CheckHeaderAndSidebarLayout("empty-small");
                    DropOverlay.Visibility=Visibility.Visible;
                    await SaveScreen("drop");
                    DropOverlay.Visibility=Visibility.Collapsed;
                    Width=originalWidth;Height=originalHeight;
                }
                Button ModalButton(int index)=>(Button)((StackPanel)ModalBody.Children[^1]).Children[index];
                void OpenCustomEditor()
                {
                    if(CustomMode.IsChecked!=true)CustomMode.IsChecked=true;
                    CustomMode.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    if(!Shade.IsVisible)throw new Exception("Clicking custom mode did not open range editor");
                }
                void ApplyCustom()
                {
                    OpenCustomEditor();
                    ModalButton(1).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                FemaleMode.IsChecked=true;
                if(profile!=VocalProfile.Female)throw new Exception("Female tab");
                if(db is {ReadOnly:false} && db.ReadVoiceMode()!=VocalProfile.Female)
                    throw new Exception("Female mode not persisted");
                OpenCustomEditor();
                if(FemaleMode.IsChecked!=true)throw new Exception("Custom editor state");
                var fields=(System.Windows.Controls.Primitives.UniformGrid)ModalBody.Children[1];
                ComboBox Field(int i)=>(ComboBox)((StackPanel)fields.Children[i]).Children[1];
                var apply=ModalButton(1);
                Field(0).SelectedIndex=Field(1).SelectedIndex;
                if(apply.IsEnabled)throw new Exception("Invalid range accepted");
                await SaveScreen("range-invalid");
                Field(0).SelectedIndex=43-21;Field(1).SelectedIndex=69-21;
                if(!apply.IsEnabled)throw new Exception("Valid range rejected");
                await SaveScreen("range");
                var firstRange=System.Diagnostics.Stopwatch.StartNew();
                apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Dispatcher.InvokeAsync(UpdateLayout,DispatcherPriority.ApplicationIdle);
                File.WriteAllText(Path.Combine(folder,"first-range-ms.txt"),firstRange.Elapsed.TotalMilliseconds.ToString("F2"));
                if(Shade.IsVisible||profile!=VocalProfile.Custom(43,69,true)||CustomMode.IsChecked!=true)
                    throw new Exception("Applying range did not inherit female voice");
                if(db is {ReadOnly:false} && db.ReadVoiceMode()!=VocalProfile.Custom(43,69,true))
                    throw new Exception("Custom female mode not persisted");
                OpenCustomEditor();
                ModalButton(0).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(Shade.IsVisible||profile.Mode!=VoiceMode.Custom||CustomMode.IsChecked!=true)
                    throw new Exception("Cancel custom editor while in custom mode");
                MaleMode.IsChecked=true;
                if(db is {ReadOnly:false} && db.ReadVoiceMode()!=VocalProfile.Male)
                    throw new Exception("Male mode not persisted");
                OpenCustomEditor();
                if(MaleMode.IsChecked!=true)throw new Exception("Male tab lost while editor open");
                ModalButton(0).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(Shade.IsVisible||profile!=VocalProfile.Male||MaleMode.IsChecked!=true)
                    throw new Exception("Cancel custom editor while in male mode");
                ApplyCustom();
                if(Shade.IsVisible||profile!=VocalProfile.Custom(43,69,false)||CustomMode.IsChecked!=true)
                    throw new Exception("Custom did not inherit male voice");
                if(db is {ReadOnly:false} && db.ReadVoiceMode()!=VocalProfile.Custom(43,69,false))
                    throw new Exception("Custom male mode not persisted");
                MaleMode.IsChecked=true;
                if(rows.Count>0)
                {
                    var item=rows.FirstOrDefault(r=>r.Track.Report.IsDuet)??rows[0];
                    Go(item.Track);
                    await SaveScreen("report");
                    CheckHeaderAndSidebarLayout("report");
                    if(rows.FirstOrDefault(x=>x.Track.Current&&!x.Track.Report.IsDuet&&x.Track.HasScore) is {} solo)
                    {
                        Go(solo.Track);
                        await SaveScreen("solo");
                        Go(item.Track);
                    }
                    var normalWidth=Width;
                    var normalHeight=Height;
                    Width=1840;Height=1050;
                    await SaveScreen("wide");
                    CheckHeaderAndSidebarLayout("wide");
                    Width=normalWidth;Height=normalHeight;
                    var initial=rows.Select(r=>r.Track.ScoreText).ToArray();
                    item.Marked=true;
                    Sort(1);Query.Text=item.Track.Artist;
                    await SaveScreen("filter");
                    var samples=new List<double>();
                    for(int pass=0;pass<10;pass++)
                    foreach(var tab in new[]{CustomMode,FemaleMode,CustomMode,MaleMode})
                    {
                        var sw=System.Diagnostics.Stopwatch.StartNew();
                        if(tab==CustomMode)ApplyCustom();
                        else tab.IsChecked=true;
                        await Dispatcher.InvokeAsync(UpdateLayout,DispatcherPriority.ApplicationIdle);
                        samples.Add(sw.Elapsed.TotalMilliseconds);
                        if(Shade.IsVisible||Songs.SelectedItem!=item||current!=item.Track||!item.Marked||
                           Query.Text!=item.Track.Artist||sort!=1||engine!=null||
                           rows.Any(r=>r.Track.Current&&(r.Track.Report.Profile!=profile||
                             r.Track.Report.FemaleVoice!=(profile.FemalePart&&r.Track.Report.IsDuet))))
                            throw new Exception("Switch lost selection, filter or role");
                        var order=view.Cast<SongRow>().Select(x=>x.Track.RankScore).ToArray();
                        if(!order.SequenceEqual(order.OrderDescending()))throw new Exception("Stale score sort");
                    }
                    if(!rows.Select(r=>r.Track.ScoreText).SequenceEqual(initial))throw new Exception("Rank did not restore");
                    File.WriteAllLines(Path.Combine(folder,"switch-ms.txt"),samples.Select(ms=>ms.ToString("F2")));
                    item.Marked=false;Query.Clear();
                    FemaleMode.IsChecked=true;
                    await SaveScreen("female");
                    ApplyCustom();
                    await SaveScreen("custom");
                    MaleMode.IsChecked=true;
                    if(item.Track.Report is {Peak:{} peak} report)
                    {
                        var chart=plot??throw new Exception("Pitch plot missing");
                        chart.Select(PianoMark.At(report,peak.Start,peak));
                        int first=Math.Clamp((int)((peak.Start-2)/Signal.Hop),0,report.Contour.Length);
                        int frame=Array.FindIndex(report.Contour,first,v=>v>0&&PianoMark.NearestKey(v)!=peak.Key);
                        if(frame>=0)chart.Position=(frame+.5)*Signal.Hop;
                        await SaveScreen("piano",(FrameworkElement)((FrameworkElement)chart.Parent).Parent);
                        chart.Position=-1;chart.Select(null);
                    }
                    if(item.Track.Report.Review.Length>0)
                    {
                        ShowReview(item.Track.Report);await SaveScreen("review");
                        if(ModalBody.Children.Count<3)throw new Exception("Review clips missing");
                        Shade.Visibility=Visibility.Collapsed;
                    }
                    foreach(int i in Enumerable.Range(0,7)) Sort(i);
                    Sort(1);Query.Text=item.Track.Artist;Refresh();
                    if(view.IsEmpty) throw new Exception("Search regression");
                    Query.Clear();
                    var group=rows.Where(r=>r.Track.Title is "听妈妈的话" or "稻香" or "蒲公英的约定").ToArray();
                    foreach(var t in group)t.Marked=true;
                    if(group.Length<2)foreach(var t in rows.Take(3))t.Marked=true;
                    Refresh();ShowComparison();
                    await SaveScreen("compare");
                    FemaleMode.IsChecked=true;
                    if(!comparing||rows.Count(t=>t.Marked)<2)throw new Exception("Mode left comparison");
                    await SaveScreen("compare-female");
                    MaleMode.IsChecked=true;
                    if(rows.Count>8)
                    {
                        foreach(var t in rows)t.Marked=true;
                        Refresh();ShowComparison();
                        await SaveScreen("comparison-table");
                        static IEnumerable<Button> Buttons(DependencyObject node)
                        {
                            if(node is Button b)yield return b;
                            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
                                foreach(var c in Buttons(VisualTreeHelper.GetChild(node,i)))yield return c;
                        }
                        var move=Buttons(Page).Single(b=>b.Name=="NextColumnButton");
                        if(!move.IsVisible||!move.IsEnabled)
                            throw new Exception("Missing horizontal navigation for large comparison");
                        move.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        await Dispatcher.InvokeAsync(UpdateLayout,DispatcherPriority.ApplicationIdle);
                        if(Math.Abs(comparisonOffset-1)>.02)throw new Exception($"Comparison offset: {comparisonOffset}");
                        FemaleMode.IsChecked=true;
                        await Dispatcher.InvokeAsync(UpdateLayout,DispatcherPriority.ApplicationIdle);
                        if(Math.Abs(comparisonOffset-1)>.02)throw new Exception("Profile switch lost comparison columns");
                        MaleMode.IsChecked=true;
                        await Dispatcher.InvokeAsync(UpdateLayout,DispatcherPriority.ApplicationIdle);
                        var previous=Buttons(Page).Single(b=>b.Name=="PreviousColumnButton");
                        previous.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        await Dispatcher.InvokeAsync(UpdateLayout,DispatcherPriority.ApplicationIdle);
                        if(comparisonOffset>.02)throw new Exception("Previous comparison column");
                        Scroller.ScrollToEnd();await SaveScreen("all");
                        var next=Buttons(Page).Single(b=>b.Name=="NextGroupButton");
                        int pages=1;
                        while(next.IsEnabled&&pages<=rows.Count)
                        {
                            next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));pages++;
                        }
                        if(pages!=(rows.Count+7)/8)throw new Exception("Graph pagination");
                        FemaleMode.IsChecked=true;ApplyCustom();MaleMode.IsChecked=true;
                        if(comparisonPage!=pages-1||!comparing)throw new Exception("Mode reset comparison page");
                        await SaveScreen("last");
                        foreach(var t in rows)t.Marked=group.Contains(t);
                        Refresh();
                    }
                    Go(item.Track);Help(this,new());await SaveScreen("help");Shade.Visibility=Visibility.Collapsed;
                    Scroller.ScrollToEnd();await SaveScreen("detail");Scroller.ScrollToTop();
                    var dense=rows.Where(x=>x.Track.Current&&x.Track.Report.Diction!=null)
                        .MaxBy(x=>x.Track.Report.Diction!.Points);
                    if(dense!=null)
                    {
                        Go(dense.Track);
                        await Dispatcher.InvokeAsync(UpdateLayout,DispatcherPriority.ApplicationIdle);
                        var card=Page.Children.OfType<Border>().FirstOrDefault(x=>x.Name=="DictionPanel")
                            ??throw new Exception("Diction card missing");
                        Scroller.ScrollToVerticalOffset(Math.Max(0,card.TranslatePoint(new Point(),Page).Y-320));
                        await SaveScreen("diction");
                        Go(item.Track);Scroller.ScrollToTop();
                    }
                    var fullW=Width;var fullH=Height;
                    Width=960;Height=630;await SaveScreen("small");
                    CheckHeaderAndSidebarLayout("small");
                    // Exercise bilingual switching across report, piano, comparison, range editor, help and small window.
                    Width=fullW;Height=fullH;
                    LanguageSwitch.IsChecked=true;
                    await Dispatcher.InvokeAsync(UpdateLayout,DispatcherPriority.ApplicationIdle);
                    if(!L.IsEnglish||Title!=L.WindowTitle||(string)MaleMode.Content!="Male"||
                       (string)FemaleMode.Content!="Female"||(string)CustomMode.Content!="Custom"||
                       (db is {ReadOnly:false} && db.ReadLanguage()!="en"))
                        throw new Exception("Switch to English failed");
                    Go(item.Track);
                    await SaveScreen("report-en");
                    CheckHeaderAndSidebarLayout("report-en");
                    if(dense!=null)
                    {
                        Go(dense.Track);
                        Scroller.ScrollToEnd();
                        await SaveScreen("detail-en");
                        Go(item.Track);Scroller.ScrollToTop();
                    }
                    if(item.Track.Report is {Peak:{} enPeak} enReport && plot is {} enChart)
                    {
                        enChart.Select(PianoMark.At(enReport,enPeak.Start,enPeak));
                        int first=Math.Clamp((int)((enPeak.Start-2)/Signal.Hop),0,enReport.Contour.Length);
                        int frame=Array.FindIndex(enReport.Contour,first,v=>v>0&&PianoMark.NearestKey(v)!=enPeak.Key);
                        if(frame>=0)enChart.Position=(frame+.5)*Signal.Hop;
                        await SaveScreen("piano-en",(FrameworkElement)((FrameworkElement)enChart.Parent).Parent);
                        enChart.Position=-1;enChart.Select(null);
                    }
                    OpenCustomEditor();await SaveScreen("range-en");Shade.Visibility=Visibility.Collapsed;
                    Help(this,new());await SaveScreen("help-en");Shade.Visibility=Visibility.Collapsed;
                    if(rows.Count>=2)
                    {
                        foreach(var t in rows.Take(3))t.Marked=true;
                        Refresh();ShowComparison();
                        await SaveScreen("compare-en");
                        foreach(var t in rows)t.Marked=false;
                        Refresh();Go(item.Track);
                    }
                    Width=960;Height=630;await SaveScreen("small-en");
                    CheckHeaderAndSidebarLayout("small-en");
                    if(dense!=null)
                    {
                        Go(dense.Track);
                        await Dispatcher.InvokeAsync(UpdateLayout,DispatcherPriority.ApplicationIdle);
                        var card=Page.Children.OfType<Border>().Single(x=>x.Name=="DictionPanel");
                        Scroller.ScrollToVerticalOffset(card.TranslatePoint(new Point(),Page).Y-40);
                        await SaveScreen("diction-small-en");
                        Go(item.Track);
                    }
                    LanguageSwitch.IsChecked=false;
                    await Dispatcher.InvokeAsync(UpdateLayout,DispatcherPriority.ApplicationIdle);
                    if(L.IsEnglish||Title!=L.WindowTitle||(string)MaleMode.Content!="男声"||
                       (db is {ReadOnly:false} && db.ReadLanguage()!="zh"))
                        throw new Exception("Switch back to Chinese failed");
                    LanguageSwitch.IsChecked=initialLang==AppLanguage.English;
                    if(Environment.GetEnvironmentVariable("SINGTUNE_TEST_BATCH")=="1")
                    {
                        string bad=Path.Combine(folder,Guid.NewGuid()+".mp3");
                        try
                        {
                            File.WriteAllBytes(bad,[1,2,3]);
                            await Enqueue([bad,item.Track.Path,item.Track.Path,Path.Combine(folder,"missing.mp3")]);
                            string expectReuse=L.IsEnglish?"Reused 1":"复用 1",expectFail=L.IsEnglish?"Failed 2":"失败 2";
                            if(!QueueText.Text.Contains(expectReuse)||problems.Count!=2||!QueueText.Text.Contains(expectFail))throw new Exception(QueueText.Text);
                            await SaveScreen("queue-complete");
                        }
                        finally{File.Delete(bad);}
                        var expected=item.Track.Report.Score;
                        var running=Enqueue([item.Track.Path],true);
                        FemaleMode.IsChecked=true;
                        await SaveScreen("queue-working");
                        await running;
                        if(problems.Count!=0||current?.Report.Profile!=VocalProfile.Female||
                            current.Report.Score!=item.Track.Report.Score)throw new Exception("Mode changed during import");
                        MaleMode.IsChecked=true;
                        if(current?.Report.Score!=expected)throw new Exception("Single/batch score mismatch");
                        var q=Enqueue([item.Track.Path],true);CancelOrClose(this,new());await q;
                        if(!QueueText.Text.Contains(L.IsEnglish?"Canceled":"已取消"))throw new Exception("Cancel regression");
                    }
                    if(Environment.GetEnvironmentVariable("SINGTUNE_TEST_PLAY")=="1")
                    {
                        // Exercise WaveOut and competing seeks without sounding music or changing device volume.
                        string wav=Path.Combine(folder,Guid.NewGuid()+".wav");
                        try
                        {
                            using(var silence=new WaveFileWriter(wav,new WaveFormat(44100,16,2)))
                                silence.Write(new byte[44100*4*5],0,44100*4*5);
                            var testReport=new Report{Duration=5,Bottom=new(60,0,1,1,1,1,false),
                                Peak=new(61,2,3,1,1,1,false),Contour=new short[313]};
                            Array.Fill(testReport.Contour,(short)6000,0,80);
                            Array.Fill(testReport.Contour,(short)6100,125,62);
                            var song=new Song(await Song.Identify(wav),wav,"静音测试","QA",DateTime.UtcNow,testReport);
                            Details(song);
                            await Dispatcher.InvokeAsync(UpdateLayout,DispatcherPriority.ApplicationIdle);
                            var graph=plot??throw new Exception("Missing graph");
                            var piano=graph.Piano;
                            await PlayFrom(song,0,4,false);await Task.Delay(220);
                            if(output?.PlaybackState!=PlaybackState.Playing||Seek.Value<=0)throw new Exception("WaveOut: "+QueueText.Text);
                            graph.ListenAt(new Point(graph.X(2.25),graph.ActualHeight-10));
                            await Task.Delay(150);
                            if(Math.Abs(origin-.25)>.001||piano.Selection?.Key!=61||piano.Playing?.Key!=60)
                                throw new Exception("Pre-roll overwrote selection");
                            PlayPause(this,new());
                            if(output.PlaybackState!=PlaybackState.Paused)throw new Exception("Pause");
                            var paused=piano.Playing;
                            FemaleMode.IsChecked=true;MaleMode.IsChecked=true;
                            if(output?.PlaybackState!=PlaybackState.Paused||plot?.Piano.Playing!=paused||plot.Piano.Selection?.Key!=61)
                                throw new Exception("Switch interrupted playback or lost selected key");
                            LanguageSwitch.IsChecked=!L.IsEnglish;
                            if(output?.PlaybackState!=PlaybackState.Paused||plot?.Piano.Playing!=paused||plot.Piano.Selection?.Key!=61)
                                throw new Exception("Language switch interrupted playback or lost selected key");
                            LanguageSwitch.IsChecked=initialLang==AppLanguage.English;
                            graph=plot;piano=graph.Piano;
                            await SaveScreen("piano-small");
                            if(piano.Playing!=paused||piano.TranslatePoint(new Point(0,piano.ActualHeight),Scroller).Y>Scroller.ViewportHeight+1)
                                throw new Exception("Paused key or keyboard visibility");
                            PlayPause(this,new());
                            graph.ListenAt(new Point(graph.X(testReport.Peak.Middle),10));
                            if(piano.Selection is not {Key:61,Time:2})throw new Exception("Peak flag selection");
                            await PlayFrom(song,1,4,false);await PlayFrom(song,2,4,false);
                            if(output?.PlaybackState!=PlaybackState.Playing||origin!=2)throw new Exception("Restart snippet");
                            if(piano.Selection?.Key!=61||piano.Playing?.Key!=61)throw new Exception("Coincident keys");
                            await SaveScreen("piano-same");
                            Seek.Value=3;await Task.Delay(100);
                            if(playing!=song||origin!=3)throw new Exception("Drag seek");
                            if(piano.Selection?.Key!=61||piano.Playing is not {Key:null})throw new Exception("Playback gap");
                            graph.ListenAt(new Point(graph.X(3.5),graph.ActualHeight-10));
                            if(piano.Selection is not {Key:null}||piano.Playing is not {Key:null})throw new Exception("Selected gap");
                            await SaveScreen("piano-gap");
                            Preview(0,1,testReport.Bottom);await Task.Delay(100);
                            if(output?.PlaybackState!=PlaybackState.Playing||Math.Abs(stopAt-testReport.Duration)>.001)
                                throw new Exception("Preview did not continue to track end");
                            await PlayFrom(song,0,.2,false);await Task.Delay(700);
                            if(output!=null||piano.Playing!=null||piano.Selection?.Key!=60)throw new Exception("Auto stop");
                            Details(item.Track);
                            if(plot?.Piano.Selection!=null||plot?.Piano.Playing!=null)throw new Exception("Stale keyboard on song change");
                        }
                        finally{StopPlayer();File.Delete(wav);}
                    }
                }
                File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS");
            }
            catch(Exception e){File.WriteAllText(Path.Combine(folder,"result.txt"),e.ToString());}
            finally{Close();}
        });
    }
}
