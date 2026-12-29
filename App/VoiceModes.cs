using static SingTune.Art;

namespace SingTune;

public partial class MainWindow
{
    VocalProfile profile=VocalProfile.Male;
    (int Low,int High)? userRange;
    bool switching;

    void UpdateRangeHint()
    {
        string range=userRange is {} p?$"{Pitch.Name(p.Low)} – {Pitch.Name(p.High)}":L.RangeNotSet;
        CustomMode.ToolTip=L.CustomModeTip(range,profile.FemalePart);
    }

    void RestoreModeTab()
    {
        switching=true;
        try
        {
            var tab=profile.Mode switch {VoiceMode.Male=>MaleMode,VoiceMode.Female=>FemaleMode,_=>CustomMode};
            tab.IsChecked=true;
        }
        finally{switching=false;}
    }

    void ChooseMode(object sender,RoutedEventArgs e)
    {
        if(!IsLoaded||switching)return;
        if(sender==CustomMode)
        {
            // Keep the active tab selected until two valid endpoints are saved.
            RestoreModeTab();
            ShowRangeEditor(sender,e);
            return;
        }
        ApplyProfile(sender==MaleMode?VocalProfile.Male:VocalProfile.Female);
    }

    void ClickCustomMode(object sender,RoutedEventArgs e)
    {
        if(!IsLoaded||switching||Shade.IsVisible)return;
        ShowRangeEditor(sender,e);
    }

    void ApplyProfile(VocalProfile next)
    {
        if(next==profile)return;
        var selected=Songs.SelectedItem as SongRow;
        var old=current;
        var mark=plot?.Piano.Selection;
        double offset=Scroller.VerticalOffset,pos=plot?.Position??-1;
        switching=true;
        try
        {
            profile=next;
            if(db is {ReadOnly:false})
            {
                try{db.SaveVoiceMode(next);}
                catch(Exception ex)
                {
                    var msg=ex.GetBaseException().Message;
                    Notice(()=>next.Mode==VoiceMode.Custom?L.SaveRangeSessionOnly(msg):L.SaveVoiceModeSessionOnly(msg));
                }
            }
            var tab=next.Mode switch {VoiceMode.Male=>MaleMode,VoiceMode.Female=>FemaleMode,_=>CustomMode};
            tab.IsChecked=true;
            UpdateRangeHint();
            foreach(var row in rows)row.Show(next);
            view.Refresh();
            if(selected!=null&&view.Contains(selected))
            {
                Songs.SelectedItem=selected;
                Songs.ScrollIntoView(selected);
            }
            if(old!=null)
            {
                current=rows.FirstOrDefault(row=>row.Track.Id==old.Id)?.Track
                    ??old with {Report=old.Report.For(next)};
                if(playing?.Id==old.Id)playing=current;
                if(comparing)ShowComparison(true);
                else
                {
                    Details(current,true);
                    if(plot!=null)
                    {
                        plot.Position=pos;
                        if(mark is {} m)plot.Select(old.Report.FemaleVoice==current.Report.FemaleVoice
                            ?m:PianoMark.At(current.Report,m.Time));
                    }
                }
                Scroller.ScrollToVerticalOffset(offset);
            }
            Refresh();
        }
        finally{switching=false;}
    }

    void ShowRangeEditor(object sender,RoutedEventArgs e)
    {
        Dialog(L.CustomRangeTitle,L.CustomRangeDesc);
        var range=userRange??(profile.Low,profile.High);
        var names=Enumerable.Range(21,88).Select(Pitch.Name).ToArray();
        ComboBox Picker(string name,int key)
        {
            var box=new ComboBox{ItemsSource=names,SelectedIndex=key-21,Height=42,
                FontSize=16,Margin=new Thickness(0,7,0,0),MaxDropDownHeight=220};
            System.Windows.Automation.AutomationProperties.SetName(box,name);
            return box;
        }
        var low=Picker(L.LowestNote,range.Low);
        var high=Picker(L.HighestNote,range.High);
        var columns=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};
        var left=Stack(Txt(L.LowestNote,13,InkColor,true),low);
        left.Margin=new Thickness(0,0,10,0);
        var right=Stack(Txt(L.HighestNote,13,InkColor,true),high);
        right.Margin=new Thickness(10,0,0,0);
        columns.Children.Add(left);columns.Children.Add(right);
        Add(ModalBody,columns,20);
        var preview=new PianoKeyboard();
        Add(ModalBody,preview,22);
        var status=Para("");
        Add(ModalBody,status,12);
        var save=Btn(L.SaveAndApply,()=>{
            var next=VocalProfile.Custom(low.SelectedIndex+21,high.SelectedIndex+21,profile.FemalePart);
            userRange=(next.Low,next.High);
            Shade.Visibility=Visibility.Collapsed;
            ApplyProfile(next);
            CustomMode.Focus();
        },"Primary","FFFFFF");
        save.Height=36;
        var cancelButton=Btn(L.Cancel,()=>Shade.Visibility=Visibility.Collapsed,"Ghost",Gray);
        cancelButton.Margin=new Thickness(0,0,12,0);
        var actions=Line(cancelButton,save);
        actions.HorizontalAlignment=HorizontalAlignment.Right;
        Add(ModalBody,actions,22);
        void Validate()
        {
            int span=high.SelectedIndex-low.SelectedIndex;
            save.IsEnabled=low.SelectedIndex>=0&&span>0;
            preview.PreviewRange(save.IsEnabled?low.SelectedIndex+21:0,save.IsEnabled?high.SelectedIndex+21:0);
            status.Foreground=Brush(save.IsEnabled?Violet:Orange);
            status.Text=save.IsEnabled
                ?L.RangeStatus(span,profile.FemalePart,db is {ReadOnly:false})
                :L.RangeInvalid;
        }
        low.SelectionChanged+=(_,_)=>Validate();
        high.SelectionChanged+=(_,_)=>Validate();
        Validate();
        low.Focus();
    }
}
