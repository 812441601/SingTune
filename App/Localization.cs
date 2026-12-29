using System.ComponentModel;
using System.Globalization;
using System.Text.RegularExpressions;

namespace SingTune;

public enum AppLanguage { Chinese, English }

public sealed partial class Loc : INotifyPropertyChanged
{
    public static Loc Current {get;}=new();
    public event PropertyChangedEventHandler? PropertyChanged;

    public AppLanguage Language {get;private set;}=Detect();
    public bool IsEnglish=>Language==AppLanguage.English;
    public string Code=>IsEnglish?"en":"zh";

    public static bool IsChineseCulture(CultureInfo? culture)
    {
        for(var c=culture;c!=null&&!Equals(c,CultureInfo.InvariantCulture);c=c.Parent)
        {
            if(c.TwoLetterISOLanguageName.Equals("zh",StringComparison.OrdinalIgnoreCase)||
               c.Name.Equals("zh",StringComparison.OrdinalIgnoreCase)||
               c.Name.StartsWith("zh-",StringComparison.OrdinalIgnoreCase)||
               c.Name.Equals("yue",StringComparison.OrdinalIgnoreCase)||
               c.Name.StartsWith("yue-",StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static AppLanguage Detect(CultureInfo? uiCulture=null)
    {
        var culture=uiCulture??CultureInfo.CurrentUICulture;
        if(uiCulture==null&&Equals(culture,CultureInfo.InvariantCulture))
            culture=CultureInfo.InstalledUICulture;
        return IsChineseCulture(culture)?AppLanguage.Chinese:AppLanguage.English;
    }

    public static AppLanguage? Parse(string? code)=>code switch
    {
        "zh"=>AppLanguage.Chinese,
        "en"=>AppLanguage.English,
        _=>null
    };

    public bool SetLanguage(AppLanguage language)
    {
        if(Language==language)return false;
        Language=language;
        PropertyChanged?.Invoke(this,new(null));
        return true;
    }

    string T(string zh,string en)=>IsEnglish?en:zh;

    // Window & Header
    public string WindowTitle=>T("SingTune  ·  翻唱难度分析","SingTune  ·  Cover Difficulty Analyzer");
    public string StartupErrorTitle=>T("SingTune · 启动失败","SingTune · Startup Failed");
    public string ModeLabel=>T("评分模式","Voice profile");
    public string ModeMale=>T("男声","Male");
    public string ModeFemale=>T("女声","Female");
    public string ModeCustom=>T("自定义音域","Custom");
    public string LanguageSwitchName=>T("切换界面语言（中文 / English）","Switch UI language (中文 / English)");
    public string LanguageSwitchTip=>T("切换为英文界面","Switch to Chinese UI");
    public string ScoringGuide=>T("评分说明","Scoring");
    public string ScoringGuideTip=>T("查看评分规则与说明","View scoring guide and methodology");
    public string ImportFolder=>T("导入文件夹","Import Folder");
    public string AddSongs=>T("添加歌曲","Add Songs");
    public string AddSongsTip=>T("选择一首或多首歌曲    Ctrl + O","Select one or more songs    Ctrl + O");

    // Sidebar
    public string LibraryTitle=>T("歌曲库","Library");
    public string SearchHint=>T("搜索歌曲或歌手","Search songs or artists");
    public string ClearSearchLabel=>T("清空搜索","Clear search");
    public string ManageSongsTip=>T("管理歌曲","Manage songs");
    public string SelectCompareTip=>T("选中对比","Select to compare");
    public string ComparePlaceholder=>T("选择至少 2 首进行对比","Select at least 2 songs");
    public string DbPortable=>T("本地离线  ·  便携模式","Offline  ·  Portable");
    public string DbTemporary=>T("临时模式 · 无法保存","Temporary  ·  Read-only");
    public string DbReadOnlyReason=>T("数据库为只读，新增结果仅本次有效。","Database is read-only. New results apply to this session only.");
    public string DbWriteFailed(string msg)=>T("数据库无法写入，新增结果仅本次有效。"+msg,"Database cannot be written. New results apply to this session only. "+msg);
    public string SkippedInvalidRows(int count)=>T($"已跳过 {count} 条无法读取的历史记录。",$"Skipped {count} unreadable record{(count==1?"":"s")}.");
    public string Order(int i)=>i switch
    {
        1=>T("难度从高到低","Hardest First"),
        2=>T("难度从低到高","Easiest First"),
        3=>T("最高音从高到低","Highest Peak"),
        4=>T("高音占比从高到低","Most High Notes"),
        5=>T("按曲名","By Title"),
        6=>T("按歌手","By Artist"),
        _=>T("最近添加","Recently Added")
    };
    public int OrderCount=>7;
    public string SongCount(int visible,int total)=>IsEnglish
        ?(visible==total?$"{total} {(total==1?"song":"songs")}":$"{visible}/{total}")
        :(visible==total?$"{total} 首":$"{visible}/{total} 首");
    public string NothingLabel(int total)=>total==0?T("暂无分析记录","No analyzed songs yet"):T("未找到这首歌","No matching songs");
    public string CompareButtonLabel(int marked)=>marked==0
        ?T("勾选歌曲进行对比","Select songs to compare")
        :T($"对比已选歌曲  ·  {marked}",$"Compare Selected  ·  {marked}");
    public string SelectAllLabel(int marked)=>marked>0?T($"清除选择 ({marked})",$"Clear ({marked})"):T("全选","Select All");

    // Empty state
    public string DropSongsHere=>T("把歌曲拖到这里","Drop your songs here");
    public string DropSubtitle=>T("查看主唱音域，回听高音片段，比较歌曲的翻唱难度。","Explore vocal ranges, listen back to high notes and compare songs.");
    public string DropReady=>T("松开以导入歌曲","Drop to import songs");
    public string ChooseSongs=>T("选择歌曲","Add Songs");

    // Player & Queue bar
    public string PlayPauseTip=>T("暂停或继续","Play or pause");
    public string StopPlaybackTip=>T("停止播放","Stop playback");
    public string SeekTip=>T("播放进度","Playback position");
    public string Cancel=>T("取消","Cancel");
    public string Close=>T("关闭","Close");
    public string ViewDetails=>T("查看详情","Details");
    public string ProcessingDetails=>T("处理详情","Processing Details");
    public string LoadingText=>T("正在读取…","Loading…");
    public string OrganizingFiles=>T("正在整理文件…","Scanning files…");
    public string CheckingFile(string name)=>T("核对文件  ·  "+name,"Checking file  ·  "+name);
    public string QueueBusyNotice=>T("还有歌曲在分析，请在本批完成后再添加。","Analysis is still running. Please wait for the current batch to finish.");
    public string QueueBusyCount=>T("正在分析，请稍后添加","Busy analyzing…");
    public string CancelingText=>T("正在取消，已完成的记录会保留…","Canceling; completed records will be kept…");
    public string QueueCanceled(int done,int total)=>T($"已取消 · 已处理 {done} / {total} 首",$"Canceled · Processed {done} / {total}");
    public string QueueNoAudio=>T("没有找到可分析的音频","No supported audio files found");
    public string QueueSummary(int done,int added,int reused,int failed)=>T(
        $"已处理 {done} 首   ·   新分析 {added}   ·   复用 {reused}   ·   失败 {failed}",
        $"Processed {done}   ·   New {added}   ·   Reused {reused}   ·   Failed {failed}");
    public string QueueTempResult=>T("本次临时结果","Session only");
    public string QueueLocalLibrary=>T("本地记录","Local library");

    // Menus & Dialogs
    public string SelectVisible=>T("选中当前列表","Select visible");
    public string ReanalyzeSelected=>T("重新分析选中歌曲","Re-analyze selected");
    public string RemoveSelected=>T("移除所选记录","Remove selected");
    public string ClearLibrary=>T("清空历史记录","Clear library");
    public string ViewReport=>T("查看分析","View report");
    public string RelocateOriginal=>T("重新定位原曲","Relocate audio file");
    public string Reanalyze=>T("重新分析","Re-analyze");
    public string RemoveRecord=>T("移除记录","Remove");
    public string RemoveConfirmTitle=>T("移除分析记录","Remove Records");
    public string RemoveConfirmBody(int count)=>T(
        $"从歌曲库移除 {count} 条分析记录？原始音频将保留。",
        $"Remove {count} analysis record{(count==1?"":"s")} from the library? Original audio files will not be deleted.");
    public string RemoveFailed(string msg)=>T("无法移除记录 · "+ErrorText(msg),"Failed to remove records · "+ErrorText(msg));
    public string SaveFailed(string msg)=>T("保存分析失败 · "+ErrorText(msg),"Failed to save analysis · "+ErrorText(msg));
    public string SelectFolderTitle=>T("选择包含歌曲的文件夹","Select Folders Containing Songs");
    public string AudioFilterLabel=>T("本地音频","Audio Files");
    public string RelocateDialogTitle=>T("重新定位原录音","Relocate Original Recording");
    public string RelinkMismatch=>T("所选文件与原录音内容不同。请使用「添加歌曲」分析其他版本。","The selected file does not match the original recording. Use \"Add Songs\" to analyze another version.");
    public string RelinkFailed(string msg)=>T("无法关联原曲 · "+ErrorText(msg),"Failed to relink audio · "+ErrorText(msg));
    public string MissingAudioTitle=>T("找不到原曲","Audio File Not Found");
    public string MissingAudioBody=>T("原曲已移动或暂时不可用。是否重新定位这份录音？","The original audio file was moved or is unavailable. Locate this recording?");
    public string AudioChangedNotice=>T("原文件已变化，请重新分析或右键重新定位原曲。","The audio file has changed. Please re-analyze or right-click to relocate it.");
    public string PlaybackFailed(string msg)=>T("播放失败 · "+ErrorText(msg),"Playback failed · "+ErrorText(msg));
    public string ReanalyzeBeforeCompare=>T("请先重新分析旧版记录，再进行对比。","Please re-analyze older records before comparing.");
    public string SaveRangeSessionOnly(string msg)=>T("自定义音域仅本次有效 · "+ErrorText(msg),"Custom range applies to this session only · "+ErrorText(msg));
    public string SaveVoiceModeSessionOnly(string msg)=>T("声部设置仅本次有效 · "+ErrorText(msg),"Voice mode preference applies to this session only · "+ErrorText(msg));
    public string SaveLanguageSessionOnly(string msg)=>T("语言设置仅本次有效 · "+ErrorText(msg),"Language preference applies to this session only · "+ErrorText(msg));

    // Custom vocal range editor & hints
    public string RangeNotSet=>T("尚未设置","Not set");
    public string CustomModeTip(string range,bool femalePart)=>T(
        $"{range}   ·   点击设置   ·   对唱沿用{PartName(femalePart)}部",
        $"{range}   ·   Click to set   ·   Duets follow {PartName(femalePart)} part");
    public string CustomRangeTitle=>T("自定义音域","Custom Vocal Range");
    public string CustomRangeDesc=>T(
        "选择能稳定唱出的最低音和最高音，用于估算舒适区和换声区。歌曲保持原调。",
        "Choose the lowest and highest notes you can sing reliably to estimate your comfort zone and passaggio. Songs stay in their original key.");
    public string LowestNote=>T("最低音","Lowest Note");
    public string HighestNote=>T("最高音","Highest Note");
    public string SaveAndApply=>T("保存并应用","Save & Apply");
    public string RangeInvalid=>T("最低音必须低于最高音。","Lowest note must be lower than highest note.");
    public string RangeStatus(int span,bool femalePart,bool writable)=>T(
        $"跨度 {span} 个半音   ·   对唱沿用{PartName(femalePart)}部"+(writable?"":"   ·   仅本次有效"),
        $"Span: {span} semitones   ·   Duets follow {PartName(femalePart)} part"+(writable?"":"   ·   Session only"));

    // Core data presentation helpers
    public string Artist(string artist)=>IsEnglish&&artist=="本地音频"?"Local Audio":artist;
    public string KeyLine(Song s)=>$"{Artist(s.Artist)}  ·  {s.Duration}";
    public string VoiceName(bool female)=>female?T("女声","female"):T("男声","male");
    public string VoiceTitle(bool female)=>female?T("女声","Female"):T("男声","Male");
    public string PartName(bool female)=>female?T("女声","female"):T("男声","male");
    public string ProfileName(VocalProfile p)=>p.Mode switch
    {
        VoiceMode.Male=>T("男声","Male"),
        VoiceMode.Female=>T("女声","Female"),
        _=>$"{Pitch.Name(p.Low)} – {Pitch.Name(p.High)}"
    };
    public string Scope(Report r)=>r.IsDuet
        ?T("对唱 · "+VoiceTitle(r.FemaleVoice),"Duet · "+VoiceTitle(r.FemaleVoice))
        :T("主旋律","Lead Vocal");
    public string Grade(Song s)=>s.Current?ReportGrade(s.Report):T("待更新","Outdated");
    public string ReportGrade(Report r)=>ScoreGrade(r.Score);
    public string ScoreGrade(int? score)=>score switch
    {
        null=>T("暂不评分","Unrated"),
        <20=>T("较轻松","Very Easy"),
        <40=>T("较易","Easy"),
        <60=>T("中等","Moderate"),
        <80=>T("较难","Hard"),
        _=>T("很难","Very Hard")
    };
    public string Quality(string quality)=>!IsEnglish?quality:quality switch
    {
        "可参考"=>"Reliable",
        "需留意"=>"Check",
        "信息不足"=>"Low Data",
        _=>quality
    };
    public string Warning(string warning)=>!IsEnglish||string.IsNullOrEmpty(warning)?warning:warning switch
    {
        "可辨认的男声不足，未计入另一声部，暂不参加排名。"=>
            "Insufficient identifiable male vocal. The other part was excluded; unrated for now.",
        "可辨认的女声不足，未计入另一声部，暂不参加排名。"=>
            "Insufficient identifiable female vocal. The other part was excluded; unrated for now.",
        "可辨认的主唱不足，可能是间奏、伴奏或多声部重叠。保留检测结果，暂不参加排名。"=>
            "Insufficient identifiable lead vocal (possible instrumental, backing, or heavy overlap). Results kept, unrated for now.",
        "部分主唱不够清晰，建议回听高音与存疑位置。"=>
            "Parts of the lead vocal are unclear. Audition high notes and doubtful spots.",
        "最高音偏离常用音区或基频证据不够明确。请点击最高音回听，留意和声、乐器或倍频。"=>
            "Peak note deviates from the usual range or lacks clear fundamental evidence. Click to audition and check for harmonies, instruments, or octave errors.",
        "检测到疑似男女对唱。只计可辨认的男声，无法确认的重唱片段未计分。"=>
            "Possible male/female duet detected. Only identifiable male vocals are scored; unassignable overlaps are excluded.",
        "检测到疑似男女对唱。只计可辨认的女声，无法确认的重唱片段未计分。"=>
            "Possible male/female duet detected. Only identifiable female vocals are scored; unassignable overlaps are excluded.",
        _=>warning
    };

    // Report page
    public string TrialRating=>T("试验性评分","Trial Rating");
    public string ScoreRingLabel=>T("难度指数","Difficulty");
    public string PlayOriginal=>T("播放原曲","Play Original");
    public string HeroTag(Report r)
    {
        string mode=r.Profile.Mode==VoiceMode.Custom
            ?ProfileName(r.Profile)
            :r.IsDuet?T("原调","Original Key"):T(r.Profile.Name+"原调",ProfileName(r.Profile)+" · Original Key");
        return (r.IsDuet?Scope(r)+"  ·  ":"")+mode+"  ·  "+Quality(r.Quality);
    }
    public string OldRevisionBanner=>T(
        "此记录使用旧版评分规则。右键歌曲重新分析后可加入对比。",
        "This record uses an older scoring revision. Right-click the song to re-analyze before comparing.");
    public string SustainedFloorBanner(int floor,double sum)=>T(
        $"全曲持续处于高音区，按高音负担设置最低分 {floor}。各项合计 {sum:F1} 分，取两者较高值。",
        $"Vocals stay continuously in the upper register; a sustained-load floor of {floor} applies (components sum to {sum:F1}; higher value used).");
    public string AuditionTip=>T("回听相关片段","Click to audition");
    public string PeakNoteLabel=>T("最高音","Peak Note");
    public string NoReliablePeak=>T("暂无可信高音","No reliable peak");
    public string PeakHint(Note peak)=>T($"{Pitch.Time(peak.Start)}  ·  {peak.Seconds:F2} 秒",$"{Pitch.Time(peak.Start)}  ·  {peak.Seconds:F2} s");
    public string VocalRangeLabel=>T("主唱音域","Vocal Range");
    public string Unavailable=>T("无法确定","Unavailable");
    public string SpanSemitones(int n)=>T($"跨度 {n} 个半音",$"{n} semitones");
    public string HighShareLabel=>T("高音占比","High Share");
    public string HighShareHint(int key,double sec)=>T($"{Pitch.Name(key)} 及以上  ·  {sec:F1} 秒",$"{Pitch.Name(key)}+  ·  {sec:F1} s");
    public string LongestHighLabel=>T("最长连续高音","Longest High Run");
    public string SecondsValue(double s)=>T($"{s:F1} 秒",$"{s:F1} s");
    public string FromTime(double sec)=>T(Pitch.Time(sec)+" 起","from "+Pitch.Time(sec));
    public string LowData=>T("信息不足","Low data");
    public string NotDetected=>T("未检测到","None");

    // Pitch Contour & Piano
    public string PitchContourTitle=>T("音高走势","Pitch Contour");
    public string LegendLead=>T("主唱","Lead");
    public string LegendHigh(int key)=>T(Pitch.Name(key)+" 及以上",Pitch.Name(key)+"+");
    public string LegendDoubt=>T("存疑","Doubtful");
    public string ClickContourHint=>T("点击曲线回听原曲","Click the contour to listen");
    public string DoubtsButton(int n)=>T($"存疑片段  {n}",$"Doubtful  {n}");
    public string ReviewButton=>T("声部与纠错","Parts & Review");
    public string PianoSelected=>T("选中","Selected");
    public string PianoPlaying=>T("回听","Playing");
    public string PianoKeyNumber(int n)=>T($"第 {n} 键",$"Key {n}");
    public string PianoLowestPrefix=>T("最低音  ","Low  ");
    public string PianoHighestPrefix=>T("最高音  ","High  ");
    public string PianoLow=>T("低音","Low");
    public string PianoMiddleC=>T("中央 C","Middle C");
    public string PianoHigh=>T("高音","High");

    // Distribution & Breakdown
    public string PitchDistributionTitle=>T("音高分布","Pitch Distribution");
    public string BySungDuration=>T("按演唱时长","By sung duration");
    public string UsualRangeLabel=>T("常用音区","Usual Range");
    public string DistributionTipRow(string prefix,double sec,double ratio,int count)=>T(
        $"{prefix}{sec:F1} 秒   {ratio:P1}   {count} 次",
        $"{prefix}{sec:F1} s   {ratio:P1}   {count} {(count==1?"time":"times")}");
    public string DifficultyBreakdownTitle=>T("难度拆解","Difficulty Breakdown");
    public string ScoreOverLimit=>T("得分 / 上限","Score / Max");
    public string NoMetricsFallback=>T("有效主唱不足，未计算分项。","Insufficient lead vocals to compute breakdown.");
    public string NoDictionFallback=>T("人声中的音节线索不足，吐字与节奏未加分。","Insufficient vocal syllable cues; no diction & rhythm points added.");
    public string MetricName(string canonical)=>!IsEnglish?canonical:canonical switch
    {
        "高音负担"=>"High Load",
        "高音密度"=>"High Density",
        "最高音"=>"Peak Note",
        "低音与跨度"=>"Low & Range",
        "旋律变化"=>"Pitch Motion",
        "长句负担"=>"Phrase Load",
        "吐字与节奏"=>"Diction & Rhythm",
        _=>canonical
    };

    string ChestNoteEn(Report r)=>r.SoftPassaggioShare is >=.35
        ?$" About {r.SoftPassaggioShare.Value:P0} of the passaggio uses soft/light mix, demanding fine vocal-fold control."
        :r.ChestHighShare is double cs?$" Strong upper-register closure share: ~{cs:P0}.":"";

    public string DictionSummary(DictionStats d)=>!IsEnglish?d.Summary
        :d.HighPoints>=.5
            ?$"Densest 3 s: ~{d.Rate:F1} syl/s; peak continuous passaggio/high articulation: ~{d.HighDictionRate:F1} syl/s."
            :$"Densest 3 s: ~{d.Rate:F1} syl/s; longest dense diction run: {d.FastRun:F1} s.";

    public string MetricDetail(Report r,Metric m)
    {
        if(!IsEnglish)return m.Detail;
        var profile=r.Profile;
        switch(m.Name)
        {
            case "高音负担":
                return $"{Pitch.Name(profile.HighKey)}+ for {r.High:F1} s ({r.Ratio:P1}), {Pitch.Name(profile.PassKey)}+ for {r.Above(profile.PassKey):F1} s. Weighted by nonlinear passaggio load and belt/mix control.{ChestNoteEn(r)}";
            case "高音密度":
                return $"Measures the densest 15 s relative to the song; longest continuous high run: {r.Longest:F1} s.";
            case "最高音":
                if(r.Peak is {} pk)
                {
                    var p99=P99Regex().Match(m.Detail);
                    string p99Text=p99.Success?p99.Groups[1].Value:Pitch.Name(r.Q75);
                    return $"{pk.Label} · held {pk.Seconds:F2} s; 99th percentile: {p99Text}.";
                }
                return m.Detail;
            case "低音与跨度":
                if(r.Bottom is {} bt && r.Peak is {} top)
                {
                    int span=top.Key-bt.Key;
                    var mid=Mid98Regex().Match(m.Detail);
                    var p01=P01Regex().Match(m.Detail);
                    string midText=mid.Success?$"{mid.Groups[1].Value} st":"—";
                    string p01Text=p01.Success?p01.Groups[1].Value:bt.Label;
                    return $"Range (7 pts): full {span} st, central 98% {midText}. Low register (5 pts): lowest {bt.Label}, 1st percentile {p01Text}.";
                }
                return m.Detail;
            case "旋律变化":
                return $"{r.Leaps:F1} leaps/min ({r.PassaggioLeaps:F1} across passaggio), {r.Changes:F1} pitch changes/s, register-weighted.";
            case "长句负担":
            {
                var pm=PhraseMetricRegex().Match(m.Detail);
                if(pm.Success)
                    return $"Phrases split at 0.25 s pauses; long-phrase phonation ~{r.Phrase90:F1} s (pitch-weighted {pm.Groups[1].Value}), tight chain load {pm.Groups[2].Value}.";
                return $"Phrases split at 0.25 s pauses; long-phrase phonation ~{r.Phrase90:F1} s.";
            }
            case "吐字与节奏":
                return r.Diction is {} d?DictionSummary(d):"Insufficient reliable syllable cues; no points added.";
            default:
                return m.Detail;
        }
    }

    // Diction card
    public string DictionCardTitle=>T("吐字与节奏","Diction & Rhythm");
    public string ObservationOnly=>T("仅供观察","Observation only");
    public string DictionPeakBtn(double t)=>T($"最密 3 秒   {Pitch.Time(t)}",$"Peak 3s  {Pitch.Time(t)}");
    public string DictionRunBtn(double t)=>T($"最长快段   {Pitch.Time(t)}",$"Fast Run  {Pitch.Time(t)}");
    public string DictionHighBtn(double t)=>T($"高音咬字   {Pitch.Time(t)}",$"High Zone  {Pitch.Time(t)}");
    public string DictionPointsText(double pts,double limit)=>T($"{pts:F2} / {limit:F1} 分",$"{pts:F2} / {limit:F1} pts");
    public string Unscored=>T("未计分","Unscored");
    public string DictionSpeedLabel=>T("最快吐字","Peak Speed");
    public string DictionSpeedVal(double rate)=>T($"{rate:F1} 音节/秒",$"{rate:F1} syl/s");
    public string DictionSpeedHint=>T("最密集的 3 秒内，按人声能量峰估算音节数。","Estimated syllable rate in the densest 3 s window from vocal energy peaks.");
    public string DictionRunLabel=>T("连续密集吐字","Fast Run");
    public string DictionNone=>T("未检出","None");
    public string DictionRunHint=>T("2 秒内至少 9 个音节，遇到较长停顿时分段。","At least 9 syllables within 2 s, split at longer pauses.");
    public string DictionRhythmLabel=>T("节奏变化","Rhythm");
    public string DictionIntervalVal(double v)=>T($"间隔差 {v:P0}",$"Gap Δ {v:P0}");
    public string DictionRhythmHint(double? offbeat)=>offbeat is double ratio
        ?T($"相邻发音间隔变化与跨拍情况。最密片段约 {ratio:P0} 的拍点被跨过。",$@"Adjacent syllable-interval variation and syncopation. About {ratio:P0} of beats crossed in the densest passage.")
        :T("没有可靠拍点，仅参考相邻发音间隔变化。","No reliable beat grid; based on adjacent syllable-interval variation only.");
    public string DictionBreathLabel=>T("4 秒内无明显停顿","No Pause (4s)");
    public string Under4Seconds=>T("不足 4 秒","Under 4 s");
    public string DictionBreathHint=>T("密集段中没有约 0.21 秒停顿的 4 秒窗口占比。","Share of 4 s fast windows lacking an ~0.21 s breathing pause.");
    public string DictionHighLabel=>T("换声/高音吐字","High Diction");
    public string DictionHighVal(double rate)=>T($"{rate:F1} 字/秒",$"{rate:F1} syl/s");
    public string DictionHighHint(int passKey)=>T(
        $"在 {Pitch.Name(passKey)} 及以上换声/高音区连续吐字的峰值 4 秒密度与全曲累计负荷（不要求达到说唱速度）。",
        $"Peak 4 s density and total load of continuous articulation at {Pitch.Name(passKey)} and above (passaggio/high register; rap speed not required).");
    public string DictionFootnote=>T(
        "音节数为声学估计，连读可能漏计，转音可能多计。停顿至少约 0.21 秒才视作一次可能的换气机会。",
        "Syllable counts are acoustic estimates; slurs may undercount and melismas may overcount. Pauses of at least ~0.21 s count as potential breath opportunities.");

    // Key passages (Findings)
    public string KeyPassagesTitle=>T("重点乐句","Key Passages");
    public string ClickTimeToAudition=>T("点击时间回听","Click time to audition");
    public string FindingTitle(string canonical)=>!IsEnglish?canonical:canonical switch
    {
        "高音最集中的 15 秒"=>"Densest 15s of High Notes",
        "最长连续高音"=>"Longest Continuous High Run",
        "旋律起伏"=>"Melodic Movement",
        "低音与跨度"=>"Low Register & Range",
        "长句与换气" or "长句与停顿"=>"Long Phrases & Breathing",
        "密集吐字"=>"Dense Diction",
        "最高音"=>"Peak Note",
        _=>canonical
    };
    public string FindingText(Report r,Finding f)
    {
        if(!IsEnglish)return f.Text;
        switch(f.Title)
        {
            case "高音最集中的 15 秒":
                return $"{r.DenseSeconds:F1} s at {Pitch.Name(r.Profile.HighKey)} or higher in this window. Overall high-note share: {r.Ratio:P1}.{ChestNoteEn(r)}";
            case "最长连续高音":
                return $"Continuous singing at {Pitch.Name(r.Profile.HighKey)} or higher for {r.Longest:F1} s; watch vocal endurance here.";
            case "旋律起伏":
            {
                var lm=LeapFindingRegex().Match(f.Text);
                string leapText=lm.Success?$", key leap of {lm.Groups[1].Value} semitones":"";
                return $"~{r.Changes:F1} pitch changes/s, ~{r.PassaggioLeaps:F1} passaggio leaps/min{leapText}.";
            }
            case "低音与跨度":
                return r.Bottom is {} bt && r.Peak is {} pk
                    ?$"Lowest reliable note {bt.Label}, spanning {pk.Key-bt.Key} semitones to the peak."
                    :f.Text;
            case "长句与换气":
            case "长句与停顿":
            {
                var fm=PhraseFindingRegex().Match(f.Text);
                return fm.Success
                    ?$"Long phrase phonation {fm.Groups[1].Value} s (weighted effort {fm.Groups[2].Value}); longest tight breath chain load {fm.Groups[3].Value}."
                    :$"Long phrase phonation ~{r.Phrase90:F1} s.";
            }
            case "密集吐字":
                return r.Diction is {} d?DictionSummary(d):f.Text;
            case "最高音":
                return r.Peak is {} peak
                    ?$"Highest reliable note {peak.Label}, held for ~{peak.Seconds:F2} s."
                    :f.Text;
            default:
                return f.Text;
        }
    }

    // High bands & Footer
    public string HighBandsTitle=>T("高音时长与占比","High-Note Duration & Share");
    public string HighBandsNote=>T("各档相互包含","Cumulative thresholds");
    public string BandAndUp(int key)=>T(Pitch.Name(key)+" 及以上",Pitch.Name(key)+" & up");
    public string ThresholdText(Report r,int key)=>r.Sung>0
        ?T($"{r.Above(key):F1} 秒  ·  {100*r.Above(key)/r.Sung:F1}%",$"{r.Above(key):F1} s  ·  {100*r.Above(key)/r.Sung:F1}%")
        :"—";
    public string ReportFooter(Report r,Song s)=>T(
        $"有效主唱 {r.Sung:F1} 秒    ·    {s.ResultTime} 分析",
        $"Effective vocal {r.Sung:F1} s    ·    Analyzed {s.ResultTime}");

    // Doubts & Review modals
    public string DoubtsTitle=>T("存疑的高音","Doubtful High Notes");
    public string DoubtsDesc=>T(
        "这些位置可能有和声、乐器或短时误判。下列峰值不计入主唱最高音，最多列出 5 处。",
        "These spots may contain harmonies, instruments, or brief glitches. Excluded from lead peak (up to 5 shown).");
    public string DoubtRow(Note d)=>T($"{d.Label}   ·   {d.Seconds:F2} 秒",$"{d.Label}   ·   {d.Seconds:F2} s");
    public string ReviewTitle=>T("声部与纠错","Parts & Review");
    public string ReviewDesc=>T(
        "点击时间回听原曲。这里按原因各选最多两处，统计时长按逐帧筛查计算，之后还会过滤短音和不稳定音。",
        "Click a timestamp to audition. Up to two clips per category are listed; durations come from frame-level screening before filtering brief or unstable notes.");
    public string ReviewDuetHeader(Report r)=>Scope(r)+(r.UsedSeparator?T(" · 立体声分离"," · Stereo separation"):T(" · 单声道估计"," · Mono estimate"));
    public string ReviewDuetDetail(Report r)=>T(
        $"疑似{r.Partner}独唱 {r.PartnerTime:F1} 秒，无法归属 {r.OverlapTime:F1} 秒。重唱中另跟踪到 {r.SecondTime:F1} 秒{r.Voice}候选。部分同音合唱仍可能漏计或混入另一声部。",
        $"Likely {VoiceName(!r.FemaleVoice)} solo: {r.PartnerTime:F1} s; unassignable overlap: {r.OverlapTime:F1} s. Additional {r.SecondTime:F1} s of {VoiceName(r.FemaleVoice)} candidates tracked in overlap. Unison passages may still be missed or mixed.");
    public string ReviewCommonDetail(Report r)=>T(
        $"疑似乐器 {r.InstrumentTime:F1} 秒，和声或基频存疑 {r.ConflictTime:F1} 秒，修正倍频 {r.RepairedTime:F1} 秒。",
        $"Likely instrument: {r.InstrumentTime:F1} s; harmony or pitch conflict: {r.ConflictTime:F1} s; octave repairs: {r.RepairedTime:F1} s.");
    public string ReviewReason(string reason)=>!IsEnglish?reason:reason switch
    {
        "疑似男声独唱"=>"Likely male solo",
        "疑似女声独唱"=>"Likely female solo",
        "疑似乐器残留"=>"Likely instrument bleed",
        "倍频修正"=>"Octave repair",
        "重唱中跟踪男声"=>"Male tracked in overlap",
        "重唱中跟踪女声"=>"Female tracked in overlap",
        "声部难以区分"=>"Unassignable overlap",
        "疑似和声或倍频"=>"Likely harmony or octave error",
        _=>reason
    };
    public string ReviewClipRow(ReviewClip clip)=>T(
        $"{clip.Reason}   ·   {(clip.Accepted>0?"重新估计":"排除")}   ·   {clip.End-clip.Start:F2} 秒",
        $"{ReviewReason(clip.Reason)}   ·   {(clip.Accepted>0?"Re-estimated":"Excluded")}   ·   {clip.End-clip.Start:F2} s");

    // Comparison page
    public string BackToSong=>T("返回单曲","Back to Song");
    public string ComparisonTitle=>T("歌曲对比","Song Comparison");
    public string ComparisonSummary(Song a,Song b,string majorCanonical,double majorDiff)
    {
        string note;
        if(a.RankScore==b.RankScore)
            note=T("这些歌曲综合分相同，可按高音持续时间和旋律变化比较各自的难点。",
                   "These songs share the same overall score. Compare high-note duration and pitch motion to see where each is demanding.");
        else if(a.Report.SustainedMinimum!=null||b.Report.SustainedMinimum!=null)
            note=T($"《{a.Title}》比《{b.Title}》高 {a.RankScore-b.RankScore} 分。其中有歌曲因持续高音触发最低分，详见单曲报告。",
                   $"\"{a.Title}\" scores {a.RankScore-b.RankScore} pts higher than \"{b.Title}\". At least one song triggered the sustained-high-register floor; see individual reports.");
        else
            note=T($"《{a.Title}》比《{b.Title}》高 {a.RankScore-b.RankScore} 分。差距最大的是{majorCanonical}（相差 {majorDiff:F1} 分）。两首歌的高音占比分别为 {a.HighText} 和 {b.HighText}。",
                   $"\"{a.Title}\" scores {a.RankScore-b.RankScore} pts higher than \"{b.Title}\". Largest gap: {MetricName(majorCanonical)} (+{majorDiff:F1} pts). High-note shares: {a.HighText} vs {b.HighText}.");
        if(a.RankScore-b.RankScore<5)
            note+=T(" 分数接近，建议回听难点。"," Scores are close; audition key passages to decide.");
        return note;
    }
    public string UnratedComparisonNote=>T(
        "有效主唱不足的歌曲仅展示可用数据，不参加难度排名。",
        "Songs with insufficient lead vocals display available stats only and are excluded from ranking.");
    public string MetricComparisonTitle=>T("逐项比较","Metric Comparison");
    public string ClickSongForDetails=>T("点击歌曲查看详情","Click a song for details");
    public string PreviousColumn=>T("向左查看歌曲","Scroll songs left");
    public string NextColumn=>T("向右查看歌曲","Scroll songs right");
    public string[] ComparisonRowLabels(int[] levels)=>
    [
        T("歌曲","Song"),
        T("难度指数","Difficulty"),
        T("分析声部","Vocal Part"),
        T("最高音","Peak Note"),
        T("最低音","Lowest Note"),
        T("常用音区","Usual Range"),
        ..levels.Select(BandAndUp),
        T("最长连续高音","Longest High Run"),
        T("旋律大跳","Melody Leaps"),
        T("长句发声时长","Long Phrases"),
        T("吐字与节奏","Diction & Rhythm"),
        T("最快吐字估计","Peak Syllable Rate"),
        T("连续密集吐字","Fast Diction Run"),
        T("节奏间隔差","Rhythm Contrast"),
        T("4 秒无明显停顿","No Pause (4s)"),
        T("有效演唱","Effective Vocal"),
        T("结果可信度","Reliability")
    ];
    public string LeapsPerMinute(double v)=>T($"{v:F1} 次 / 分钟",$"{v:F1} / min");
    public string DistributionShareNote=>T("每个音占有效演唱时间的比例","Share of effective singing time per note");
    public string PrevGroup=>T("‹  上一组","‹  Previous");
    public string NextGroup=>T("下一组  ›","Next  ›");
    public string PageIndicator(int start,int end,int total)=>T($"第 {start}–{end} 首   /   共 {total} 首",$"Songs {start}–{end}   /   {total} total");

    // Help & Licenses modal
    public string HelpTitle=>T("如何理解这份报告","How to Read This Report");
    public string HelpIntro(VocalProfile profile)
    {
        string mode=profile.Mode==VoiceMode.Custom
            ?T("自定义音域 "+profile.Name,"Custom Range "+ProfileName(profile))
            :T(profile.Name+"预设",ProfileName(profile)+" preset");
        return T(
            $"当前使用{mode}，按原调、原音区估计完整翻唱难度，允许合理使用假声。自定义模式依据最低音和最高音估算舒适区和换声区，不改变原曲音高。",
            $"Using the {mode}. Estimates full-cover difficulty in the original key and register, allowing reasonable falsetto. Custom mode estimates comfort and passaggio zones from your lowest and highest notes without transposing the song.");
    }
    public string ScoreScale=>T("试验性评分  ·  0 至 100","Trial Score  ·  0 to 100");
    public string ScoreGuide=>T("分数越高，翻唱难度越大。几分的差距不代表明显的能力差异。",
        "Higher scores indicate harder songs. Small gaps of a few points do not imply a major skill difference.");
    public (string Title,string Body)[] HelpSections(VocalProfile profile)
    {
        string high=Pitch.Name(profile.HighKey),pass=Pitch.Name(profile.PassKey);
        return
        [
            (T("高音负担 26 分  ·  高音密度 18 分","High Load 26 pts  ·  High Density 18 pts"),
             T($"当前从 {high} 起统计高音，负担在接近换声区时已经开始增加。结合强弱声、最集中 15 秒和最长连续高音估算难度。持续处于极高音区时设有最低分。",
               $"High notes are counted from {high} upward, while load starts rising near the passaggio. Combines chest/mix strength, the densest 15 s window, and the longest continuous high run. Sustained singing in the extreme upper register triggers a floor score.")),
            (T("最高音 10 分  ·  低音与跨度 12 分","Peak Note 10 pts  ·  Low & Range 12 pts"),
             T("最高音结合可信峰值和第 99 百分位。跨度占 7 分，按实际半音数计算。低音占 5 分，按当前音域评估。超出自定义范围的音仍会计分。",
               "Peak Note combines the reliable peak with the 99th percentile. Range (7 pts) uses actual semitone span; Low Register (5 pts) is evaluated against the active profile. Notes outside a custom range still count toward difficulty.")),
            (T("旋律变化 12 分  ·  长句负担 10 分","Pitch Motion 12 pts  ·  Phrase Load 10 pts"),
             T("换音和大跳按所在音区及是否跨越换声区加权。停顿约 0.25 秒分句，根据音高和连续发声时长估算换气压力。",
               "Pitch changes and leaps are weighted by register and passaggio crossings. Phrases split at ~0.25 s pauses; breath pressure combines pitch load and sustained phonation.")),
            (T("吐字与节奏 12 分","Diction & Rhythm 12 pts"),
             T($"最快吐字 3.6 分，持续快唱 2.4 分，节奏变化 1.8 分，换气余量 1.2 分。另有 3 分看 {pass} 附近及更高音区的连续吐字。",
               $"Peak speed 3.6 pts, sustained fast run 2.4 pts, rhythm contrast 1.8 pts, breath margin 1.2 pts, plus 3 pts for continuous articulation near {pass} and above.")),
            (T("男女对唱","Male / Female Duets"),
             T($"识别出男女对唱时，当前只计可辨认的{profile.Part}部。自定义沿用上一次选择的声部。无法分清的重唱可能漏计。独唱和未识别出男女轮唱的录音分析主旋律。回听播放原录音。",
               $"When a male/female duet is detected, only the identifiable {PartName(profile.FemalePart)} part is scored. Custom mode follows the most recently chosen voice part. Unassignable overlaps may be omitted. Solos and undetected duets analyze the lead melody. Playback always plays the original audio.")),
            (T("识别局限","Detection Limitations"),
             T("现场、合唱、假声和乐器独奏可能造成误判。点击最高音、声部与纠错或存疑片段回听原曲。主唱证据不足时暂不排名。",
               "Live crowds, backing choirs, falsetto, and melodic solos can cause errors. Click the peak note, Parts & Review, or Doubtful spots to audition. Songs lacking enough lead-vocal evidence remain unrated.")),
            (T("便携模式与本地数据","Portable Mode & Local Data"),
             T("记录包含原曲路径、各声部的音符、发声特征、音节时间和统计，不保存完整音频。正常退出后将 SingTune.exe 和 SingTune.db 一起复制。原曲位置改变后可右键重新定位。删除库中记录不会删除歌曲。Ctrl+O 添加歌曲，空格播放或暂停，Esc 停止或返回。",
               "Records store file paths, per-voice notes, vocal features, syllable timings, and stats—never raw audio. Copy SingTune.exe and SingTune.db together after closing normally. Right-click to relocate moved files; removing a record never deletes your audio. Shortcuts: Ctrl+O add songs, Space play/pause, Esc stop or go back.")),
            (T("分析方法与版权","Models & Licensing"),
             T("使用 MDX-Net (Kim Vocal 2)、SwiftF0、YAMNet、ECAPA、CAM++ 和 Sucial 的男女声分离模型。内置改编版重唱分离模型按 CC BY-NC-SA 4.0 授权，仅限非商业使用。三种模式均未经过大规模试唱标定。",
               "Powered by MDX-Net (Kim Vocal 2), SwiftF0, YAMNet, ECAPA, CAM++, and an adapted Sucial duet separation model. The bundled duet model is licensed under CC BY-NC-SA 4.0 for non-commercial use only. None of the three profiles have been calibrated via large-scale singing trials."))
        ];
    }
    public string ViewLicenses=>T("查看第三方许可","Third-Party Licenses");
    public string LicensesTitle=>T("第三方许可","Third-Party Licenses");
    public string LicensesDesc=>T("选择组件查看原始许可文本和第三方声明。","Select a component to view its original license text and third-party notices.");
    public string AllLicensesBack=>T("‹  所有许可","‹  All Licenses");

    // Core progress & error text mapping
    public string StatusText(string message)
    {
        if(!IsEnglish)return message;
        if(message=="读取音频")return "Decoding audio";
        if(message.StartsWith("分离主唱 · ",StringComparison.Ordinal))return "Separating vocals · "+message[7..];
        if(message=="跟踪人声音高")return "Tracking vocal pitch";
        if(message=="核对声部与伴奏")return "Checking vocals & backing";
        if(message=="辨识轮唱与重叠声部")return "Identifying alternating & overlapping parts";
        if(message=="疑似对唱 · 正在加载重唱分离模型")return "Possible duet · Loading duet model";
        if(message.StartsWith("分离重唱声部 · ",StringComparison.Ordinal))return "Separating duet parts · "+message[9..];
        return message;
    }

    public string ErrorText(string message)=>!IsEnglish?message:message switch
    {
        "不支持的文件格式"=>"Unsupported file format",
        "请选择单声道或立体声音频"=>"Please choose mono or stereo audio",
        "音频过短或无法解码"=>"Audio is too short or could not be decoded",
        "记录库为只读"=>"Library database is read-only",
        "声部分离模型输出异常"=>"Duet separation model returned invalid output",
        "缺少人声音频"=>"Missing vocal audio",
        "请选择从低到高的两个钢琴键。"=>"Choose two piano keys from low to high.",
        "对唱缺少女声报告。"=>"Missing female vocal report for duet.",
        "无法读取音高分布。"=>"Unable to read pitch distribution.",
        _=>message
    };

    [GeneratedRegex(@"第 99 百分位 ([^\s，。]+)")]
    private static partial Regex P99Regex();
    [GeneratedRegex(@"中间 98% 跨 (\d+)")]
    private static partial Regex Mid98Regex();
    [GeneratedRegex(@"第 1 百分位 ([^）\s]+)")]
    private static partial Regex P01Regex();
    [GeneratedRegex(@"加权 ([0-9.,]+).*?耗气 ([0-9.,]+)")]
    private static partial Regex PhraseMetricRegex();
    [GeneratedRegex(@"重点跳跃 (\d+) 个半音")]
    private static partial Regex LeapFindingRegex();
    [GeneratedRegex(@"发声 ([0-9.,]+) 秒（耗气加权 ([0-9.,]+)），最长无从容气口连段耗气 ([0-9.,]+)")]
    private static partial Regex PhraseFindingRegex();
}
