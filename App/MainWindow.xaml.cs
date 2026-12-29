using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Microsoft.Win32;

namespace SingTune;

public sealed class SongRow(Song track) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public Song Track {get;private set;}=track;
    public string KeyLine=>Loc.Current.KeyLine(Track);
    public void Show(VocalProfile profile)
    {
        Track=Track with {Report=Track.Report.For(profile)};
        PropertyChanged?.Invoke(this,new(nameof(Track)));
        PropertyChanged?.Invoke(this,new(nameof(KeyLine)));
    }
    public void RefreshLocale()=>PropertyChanged?.Invoke(this,new(nameof(KeyLine)));
    bool marked;
    public bool Marked {get=>marked;set{marked=value;PropertyChanged?.Invoke(this,new(nameof(Marked)));}}
}
public partial class MainWindow:Window
{
    static Loc L=>Loc.Current;
    readonly ObservableCollection<SongRow> rows=[];
    readonly ICollectionView view;
    readonly Queue<string> work=new();
    readonly List<string> problems=[];
    int sort;
    Library? db;
    AudioEngine? engine;
    CancellationTokenSource? cancel;
    bool comparing,closing,shuttingDown,updatingLanguage;
    Func<string>? readOnlyReason;
    Action? refreshQueue;
    Song? current;
    PitchPlot? plot;
    // Reserve room for the song header, summary and piano before scrolling on short displays.
    double PlotHeight=>Math.Clamp(((FrameworkElement)Content).ActualHeight-608,142,234);
    public MainWindow(string[] args)
    {
        InitializeComponent();
        updatingLanguage=true;
        LanguageSwitch.IsChecked=L.IsEnglish;
        updatingLanguage=false;
        UpdateDbStatus();
        VersionLabel.Text="v"+typeof(MainWindow).Assembly.GetName().Version!.ToString(2);
        Width=Math.Min(Width,SystemParameters.WorkArea.Width-32);
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-28);
        MinWidth=Math.Min(MinWidth,SystemParameters.WorkArea.Width-12);
        MinHeight=Math.Min(MinHeight,SystemParameters.WorkArea.Height-12);
        view=CollectionViewSource.GetDefaultView(rows);
        view.Filter=Matches;
        Songs.ItemsSource=view;
        SizeChanged+=(_,_)=>{SideWidth.Width=new GridLength(Math.Clamp(ActualWidth*.247,270,346));};
        ((FrameworkElement)Content).SizeChanged+=(_,_)=>{if(plot!=null)plot.Height=PlotHeight;};
        timer.Tick+=Tick;
        Loaded+=(_,_)=>{
            try
            {
                db=new Library(Path.Combine(AppContext.BaseDirectory,"SingTune.db"));
                userRange=db.ReadRange();
                if(db.ReadVoiceMode() is {} savedMode)
                {
                    profile=savedMode;
                    RestoreModeTab();
                }
                if(db.ReadLanguage() is {} saved && Loc.Parse(saved) is {} savedLang)
                    ApplyLanguage(savedLang,false);
                else if(!db.ReadOnly)
                {
                    try{db.SaveLanguage(L.Code);}
                    catch{}
                }
                foreach(var song in db.Read())
                {
                    var row=new SongRow(song);
                    if(profile!=VocalProfile.Male)row.Show(profile);
                    rows.Add(row);
                }
                UpdateRangeHint();
                if(db.ReadOnly)ReadOnly(()=>L.DbReadOnlyReason);
                if(db.InvalidRows>0){int invalid=db.InvalidRows;Notice(()=>L.SkippedInvalidRows(invalid));}
            }
            catch(Exception ex){var msg=ex.Message;ReadOnly(()=>L.DbWriteFailed(msg));}
            Sort(0);Refresh();
            if(rows.Count>0)Songs.SelectedIndex=0;
            if(args.Length>0) _=Enqueue(args);
            RunQa();
        };
    }
    partial void RunQa();
    void SwitchLanguage(object sender,RoutedEventArgs e)
    {
        if(!IsLoaded||updatingLanguage)return;
        ApplyLanguage(LanguageSwitch.IsChecked==true?AppLanguage.English:AppLanguage.Chinese,true);
    }
    void ApplyLanguage(AppLanguage language,bool save)
    {
        updatingLanguage=true;
        try
        {
            LanguageSwitch.IsChecked=language==AppLanguage.English;
            L.SetLanguage(language);
            if(save&&db is {ReadOnly:false})
            {
                try{db.SaveLanguage(L.Code);}
                catch(Exception ex){var msg=ex.GetBaseException().Message;Notice(()=>L.SaveLanguageSessionOnly(msg));}
            }
            UpdateDbStatus();
            UpdateRangeHint();
            OrderLabel.Text=L.Order(sort);
            foreach(var row in rows)row.RefreshLocale();
            Refresh();
            if(Queue.Visibility==Visibility.Visible)refreshQueue?.Invoke();
            if(current!=null)
            {
                var mark=plot?.Piano.Selection;
                double offset=Scroller.VerticalOffset,pos=plot?.Position??-1;
                if(comparing)ShowComparison(true);
                else
                {
                    Details(current,true);
                    if(plot!=null)
                    {
                        plot.Position=pos;
                        if(mark is {} m)plot.Select(m);
                    }
                }
                Scroller.ScrollToVerticalOffset(offset);
            }
        }
        finally{updatingLanguage=false;}
    }
    void UpdateDbStatus()
    {
        if(readOnlyReason!=null)
        {
            StatusDot.Fill=Art.Brush("D77832");
            DbStatus.Text=L.DbTemporary;
            DbStatus.ToolTip=readOnlyReason();
        }
        else
        {
            StatusDot.Fill=Art.Brush("16A57D");
            DbStatus.Text=L.DbPortable;
            DbStatus.ToolTip=null;
        }
    }
    void ReadOnly(Func<string> reason)
    {
        readOnlyReason=reason;
        UpdateDbStatus();
        if(cancel==null) Notice(reason);
    }
    void Notice(Func<string> msg)
    {
        if(cancel!=null){problems.Add(msg());return;}
        refreshQueue=()=>{
            string text=msg();
            QueueCount.Text="";QueueText.Text=text;QueueText.ToolTip=text;QueueAction.Content=L.Close;
        };
        Queue.Visibility=Visibility.Visible;Progress.Visibility=Visibility.Collapsed;
        ErrorDetail.Visibility=Visibility.Collapsed;
        refreshQueue();
    }
    void Notice(string msg)=>Notice(()=>msg);
    void ImportFolder(object s,RoutedEventArgs e)
    {
        var d=new OpenFolderDialog {Title=L.SelectFolderTitle,Multiselect=true};
        if(d.ShowDialog(this)==true)_=Enqueue(d.FolderNames);
    }
    void ImportFiles(object s,RoutedEventArgs e)
    {
        var d=AudioDialog(true);if(d.ShowDialog(this)==true)_=Enqueue(d.FileNames);
    }
    static OpenFileDialog AudioDialog(bool many)=>new(){Multiselect=many,Filter=L.AudioFilterLabel+"|"+AudioFiles.Patterns,Title=many?L.AddSongs:L.RelocateDialogTitle};
    void DragFiles(object sender,DragEventArgs e)
    {
        bool accept=!Shade.IsVisible&&e.Data.GetDataPresent(DataFormats.FileDrop);
        DropOverlay.Visibility=accept?Visibility.Visible:Visibility.Collapsed;
        e.Effects=accept?DragDropEffects.Copy:DragDropEffects.None;
        e.Handled=true;
    }
    void LeaveFiles(object sender,DragEventArgs e)
    {
        DropOverlay.Visibility=Visibility.Collapsed;
    }
    void DropFiles(object sender,DragEventArgs e)
    {
        DropOverlay.Visibility=Visibility.Collapsed;
        if(!Shade.IsVisible&&e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            e.Handled=true;
            _=Enqueue(paths);
        }
    }
    bool Matches(object o)
    {
        var track=((SongRow)o).Track;
        var q=Query.Text.Trim();
        return track.Title.Contains(q,StringComparison.OrdinalIgnoreCase)
            ||track.Artist.Contains(q,StringComparison.OrdinalIgnoreCase)
            ||L.Artist(track.Artist).Contains(q,StringComparison.OrdinalIgnoreCase);
    }
    void Filter(object s,TextChangedEventArgs e)
    {
        if(view==null)return;
        Hint.Visibility=Query.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        ClearQuery.Visibility=Query.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
        view.Refresh();Refresh();
    }
    void ClearSearch(object s,RoutedEventArgs e){Query.Clear();Query.Focus();}
    void Pick(object sender,SelectionChangedEventArgs e)
    {
        if(!switching&&Songs.SelectedItem is SongRow r)Details(r.Track);
    }
    void Go(Song song,bool clearFilter=true)
    {
        if(clearFilter)Query.Clear();
        var row=rows.FirstOrDefault(x=>x.Track.Id==song.Id);
        if(row==null)return;
        if(!view.Contains(row)||Songs.SelectedItem==row)Details(row.Track);
        else Songs.SelectedItem=row; // Pick renders the newly selected song.
        if(Songs.SelectedItem==row)Songs.ScrollIntoView(row);
    }
    void Refresh()
    {
        var visible=view.Cast<SongRow>().ToArray();
        int n=rows.Count(r=>r.Marked);
        Count.Text=L.SongCount(visible.Length,rows.Count);
        Nothing.Visibility=view.IsEmpty?Visibility.Visible:Visibility.Collapsed;
        Nothing.Text=L.NothingLabel(rows.Count);
        EmptyState.Visibility=rows.Count==0?Visibility.Visible:Visibility.Collapsed;
        Sidebar.Visibility=Workspace.Visibility=rows.Count==0?Visibility.Collapsed:Visibility.Visible;
        CompareButton.IsEnabled=n>=2;
        CompareLabel.Text=L.CompareButtonLabel(n);
        SelectButton.Content=L.SelectAllLabel(n);
        SelectButton.IsEnabled=rows.Count>0;
    }
    void AllOrNone(object sender,RoutedEventArgs e)
    {
        if(rows.Any(r=>r.Marked)){foreach(var r in rows)r.Marked=false;}
        else foreach(SongRow row in view)row.Marked=true;
        Mark(sender,e);
    }
    void Mark(object sender,RoutedEventArgs e)
    {
        Refresh();
        if(comparing&&rows.Count(x=>x.Marked)>=2) ShowComparison();
        else if(comparing&&current!=null)Go(current,false);
    }
    void Sort(int i)
    {
        sort=i;OrderLabel.Text=L.Order(i);
        using(view.DeferRefresh())
        {
            view.SortDescriptions.Clear();
            view.SortDescriptions.Add(new("Track.Current",ListSortDirection.Descending));
            if(i!=0)view.SortDescriptions.Add(new("Track.HasScore",ListSortDirection.Descending));
            string key=i switch{1 or 2=>"RankScore",3=>"PeakKey",4=>"Report.Ratio",5=>"Title",6=>"Artist",_=>"Saved"};
            view.SortDescriptions.Add(new("Track."+key,i is 2 or 5 or 6?ListSortDirection.Ascending:ListSortDirection.Descending));
            view.SortDescriptions.Add(new("Track.Title",ListSortDirection.Ascending));
        }
    }
    static MenuItem Item(string label,Action click,bool enabled=true)
    {
        var item=new MenuItem{Header=label,IsEnabled=enabled};
        item.Click+=(_,_)=>click();return item;
    }
    void ChooseOrder(object s,RoutedEventArgs e)
    {
        var menu=Popup((Button)s);
        for(int i=0;i<L.OrderCount;i++)
        {
            int k=i;var item=Item(L.Order(i),()=>Sort(k));item.IsChecked=i==sort;menu.Items.Add(item);
        }
        menu.IsOpen=true;
    }
    ContextMenu Popup(FrameworkElement anchor)=>new(){PlacementTarget=anchor,Placement=PlacementMode.Bottom,
        HasDropShadow=false,FontFamily=FontFamily,FontSize=13};
    void Options(object sender,RoutedEventArgs e)
    {
        var menu=Popup((Button)sender);
        var checkedRows=rows.Where(x=>x.Marked).ToList();
        menu.Items.Add(Item(L.SelectVisible,()=>{foreach(SongRow row in view)row.Marked=true;Mark(sender,e);},!view.IsEmpty));
        menu.Items.Add(Item(L.ReanalyzeSelected,()=>_=Enqueue(checkedRows.Select(x=>x.Track.Path),true),checkedRows.Count>0&&cancel==null));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item(L.RemoveSelected,()=>Remove(checkedRows),checkedRows.Count>0&&cancel==null));
        menu.Items.Add(Item(L.ClearLibrary,()=>Remove(rows.ToList()),rows.Count>0&&cancel==null));
        menu.IsOpen=true;
    }
    void ContextSong(object sender,MouseButtonEventArgs e)
    {
        if(e.OriginalSource is not DependencyObject source || ItemsControl.ContainerFromElement(Songs,source) is not ListBoxItem item || item.DataContext is not SongRow row)return;
        var m=Popup(item);m.Placement=PlacementMode.MousePoint;
        m.Items.Add(Item(L.ViewReport,()=>Go(row.Track,false)));
        m.Items.Add(Item(L.RelocateOriginal,()=>_=Relink(row.Track),cancel==null));
        m.Items.Add(Item(L.Reanalyze,()=>_=Enqueue([row.Track.Path],true),cancel==null));
        m.Items.Add(Item(L.RemoveRecord,()=>Remove([row]),cancel==null));
        m.IsOpen=true;e.Handled=true;
    }
    void Remove(List<SongRow> list)
    {
        if(cancel!=null||list.Count==0)return;
        if(MessageBox.Show(this,L.RemoveConfirmBody(list.Count),L.RemoveConfirmTitle,MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
        try{db?.Remove(list.Select(x=>x.Track.Id));}
        catch(Exception ex){var msg=ex.Message;Notice(()=>L.RemoveFailed(msg));return;}
        StopPlayer();comparing=false;
        foreach(var it in list)rows.Remove(it);
        Query.Clear();Refresh();
        if(rows.Count>0){Songs.SelectedIndex=0;Details(((SongRow)Songs.SelectedItem).Track);}
        else{current=null;plot=null;Page.Children.Clear();}
    }
    SongRow Save(Song song)
    {
        try{if(db?.ReadOnly==false)db.Save(song);}
        catch(Exception ex){var msg=ex.Message;ReadOnly(()=>L.SaveFailed(msg));}
        var previous=rows.FirstOrDefault(x=>x.Track.Id==song.Id);
        var updated=new SongRow(song){Marked=previous?.Marked??false};
        updated.Show(profile);
        if(previous!=null)rows[rows.IndexOf(previous)]=updated;
        else rows.Add(updated);
        return updated;
    }
    async Task Enqueue(IEnumerable<string> source,bool force=false)
    {
        if(shuttingDown)return;
        if(cancel!=null){Notice(()=>L.QueueBusyNotice);QueueCount.Text=L.QueueBusyCount;return;}
        cancel=new();var token=cancel.Token;problems.Clear();
        int done=0,reused=0,failed=0,total=0;
        Query.Clear();
        refreshQueue=()=>{QueueText.Text=L.OrganizingFiles;QueueAction.Content=L.Cancel;};
        Queue.Visibility=Progress.Visibility=Visibility.Visible;Progress.Value=0;
        QueueText.ToolTip=null;QueueCount.Text="";QueueAction.IsEnabled=true;
        ErrorDetail.Visibility=Visibility.Collapsed;
        refreshQueue();
        try
        {
            var paths=source.ToArray();
            var warnings=new List<string>();
            var files=await Task.Run(()=>AudioFiles.Expand(paths,(p,msg)=>warnings.Add(p+" · "+L.ErrorText(msg)),token).ToArray(),token);
            problems.AddRange(warnings);total=files.Length;
            foreach(string file in files)work.Enqueue(file);
            while(work.TryDequeue(out string? file))
            {
                token.ThrowIfCancellationRequested();
                string name=Path.GetFileNameWithoutExtension(file);
                refreshQueue=()=>{QueueText.Text=L.CheckingFile(name);QueueAction.Content=L.Cancel;};
                refreshQueue();
                QueueCount.Text=$"{done+1} / {total}";
                try
                {
                    string id=await Song.Identify(file,token);
                    var existing=rows.FirstOrDefault(x=>x.Track.Id==id);
                    SongRow result;
                    if(!force&&existing!=null&&existing.Track.Current)
                    {
                        reused++;result=existing;
                        if(!StringComparer.OrdinalIgnoreCase.Equals(existing.Track.Path,file))
                        {
                            var (title,artist)=Song.Names(file);
                            result=Save(existing.Track with {Path=file,Title=title,Artist=artist});
                        }
                    }
                    else
                    {
                        int pos=done;
                        var status=new Progress<Status>(u=>{
                            if(cancel==null||pos!=done)return;
                            Progress.Value=(pos+u.Fraction)/total;
                            string rawStatus=u.Message;
                            refreshQueue=()=>{QueueText.Text=L.StatusText(rawStatus)+"  ·  "+name;QueueAction.Content=L.Cancel;};
                            refreshQueue();
                        });
                        var r=await Task.Run(()=>{
                            engine??=new AudioEngine();
                            var sig=engine.Extract(file,((IProgress<Status>)status).Report,token);
                            token.ThrowIfCancellationRequested();
                            return Analyzer.Analyze(sig);
                        },token);
                        var (title,artist)=Song.Names(file);
                        result=Save(new Song(id,file,title,artist,DateTime.UtcNow,r));
                    }
                    if(done==failed||current?.Id==id||Songs.SelectedItem==null&&!comparing)
                    {
                        Songs.SelectedItem=result;Songs.ScrollIntoView(result);
                        if(current!=result.Track||comparing)Details(result.Track);
                    }
                    if(done%5==4&&GC.GetTotalMemory(false)>420_000_000)
                        await Task.Run(()=>GC.Collect(2,GCCollectionMode.Aggressive,true,true));
                }
                catch(OperationCanceledException){throw;}
                catch(Exception ex){failed++;problems.Add(Path.GetFileName(file)+" · "+L.ErrorText(ex.GetBaseException().Message));}
                done++;Refresh();
            }
        }
        catch(OperationCanceledException){}
        catch(Exception ex){problems.Add(L.ErrorText(ex.Message));}
        finally
        {
            work.Clear();
            bool canceled=token.IsCancellationRequested;
            int finalDone=done,finalTotal=total,finalAdded=done-reused-failed,finalReused=reused,finalFailed=failed;
            string? device=engine?.Device;
            refreshQueue=()=>{
                QueueText.Text=canceled?L.QueueCanceled(finalDone,finalTotal):finalTotal==0?L.QueueNoAudio:L.QueueSummary(finalDone,finalAdded,finalReused,finalFailed);
                QueueCount.Text=db==null||db.ReadOnly?L.QueueTempResult:device??L.QueueLocalLibrary;
                QueueAction.Content=L.Close;
            };
            refreshQueue();
            QueueAction.IsEnabled=true;Progress.Visibility=Visibility.Collapsed;
            ErrorDetail.Visibility=problems.Count>0?Visibility.Visible:Visibility.Collapsed;
            cancel.Dispose();cancel=null;Refresh();
            if(closing)_=Dispatcher.BeginInvoke(Close);
        }
    }
    void CancelOrClose(object sender,RoutedEventArgs e)
    {
        if(cancel==null)Queue.Visibility=Visibility.Collapsed;
        else
        {
            cancel.Cancel();QueueAction.IsEnabled=false;
            refreshQueue=()=>{QueueText.Text=L.CancelingText;QueueAction.Content=L.Cancel;};
            refreshQueue();
        }
    }
    void ErrorInfo(object sender,RoutedEventArgs e)=>Dialog(L.ProcessingDetails,string.Join("\n\n",problems));
    void Keys(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Escape&&Keyboard.FocusedElement is ComboBox {IsDropDownOpen:true})return;
        if(e.Key==Key.Escape){if(Shade.IsVisible)CloseModal(sender,e);else if(comparing&&current!=null)Go(current,false);else StopPlayer();e.Handled=true;}
        else if(e.Key==Key.O&&Keyboard.Modifiers==ModifierKeys.Control&&!Shade.IsVisible){ImportFiles(sender,e);e.Handled=true;}
        else if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control&&!Shade.IsVisible&&Sidebar.IsVisible)
        {
            Query.Focus();Query.SelectAll();e.Handled=true;
        }
        else if(e.Key==Key.Space&&Query.IsKeyboardFocusWithin==false&&Keyboard.FocusedElement is not ButtonBase&&!Shade.IsVisible&&current!=null&&!comparing){PlayPause(sender,e);e.Handled=true;}
    }
    void ClosingWindow(object? sender,CancelEventArgs e)
    {
        if(shuttingDown)return;
        StopPlayer();
        if(cancel!=null){closing=true;cancel.Cancel();e.Cancel=true;return;}
        shuttingDown=true;engine?.Dispose();db?.Dispose();
    }
}
