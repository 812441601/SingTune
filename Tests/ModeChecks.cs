using SingTune.Core;
using System.Diagnostics;

static class ModeChecks
{
    static Song[] Read(string path,bool readOnly=false)
    {
        if(!File.Exists(path))throw new FileNotFoundException(path);
        using var lib=new Library(path);
        var songs=lib.Read().OrderBy(s=>s.Id).ToArray();
        if(lib.InvalidRows!=0||songs.Length==0||readOnly&&!lib.ReadOnly)
            throw new InvalidDataException("Unexpected test library");
        return songs;
    }

    // Compare only like-for-like measurements. Presentation text and report
    // versions may differ across releases. Don't count abstentions as ties.
    static void Match(Report x,Report y,string title)
    {
        if(x.IsDuet!=y.IsDuet||x.FemaleVoice!=y.FemaleVoice||x.Score!=y.Score||
           x.Peak!=y.Peak||x.Bottom!=y.Bottom||x.Sung!=y.Sung||x.High!=y.High||
           x.Longest!=y.Longest||x.Diction!=y.Diction||x.SustainedMinimum!=y.SustainedMinimum||
           !x.Contour.SequenceEqual(y.Contour)||!x.Bands.SequenceEqual(y.Bands)||
           x.Metrics.Length!=y.Metrics.Length||x.Metrics.Zip(y.Metrics).Any(pair=>
             pair.First.Limit!=pair.Second.Limit||Math.Abs(pair.First.Value-pair.Second.Value)>1e-8))
            throw new InvalidDataException("Measurement mismatch: "+title);
    }

    public static void Run(string source,string output,string? baseline)
    {
        var songs=Read(source);
        if(songs.Any(x=>!x.Current)||File.Exists(output))throw new InvalidOperationException("Use current reports and a new output path");
        if(baseline!=null)
        {
            var old=Read(baseline);
            if(!old.Select(s=>s.Id).SequenceEqual(songs.Select(s=>s.Id)))throw new InvalidDataException("Different recordings");
            for(int i=0;i<songs.Length;i++)Match(old[i].Report,songs[i].Report,songs[i].Title);
            Console.WriteLine($"Baseline matched {songs.Length} songs, {songs.Sum(x=>x.Report.Metrics.Length)} metrics.");
        }
        var missing=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        using(var db=new Library(output))
        {
            foreach(var song in songs)
                db.Save(song with {Path=Path.Combine(missing,song.Id,Path.GetFileName(song.Path)),
                    Report=song.Report.For(VocalProfile.Female)});
        }
        File.SetAttributes(output,FileAttributes.ReadOnly);
        Song[] loaded;
        try{loaded=Read(output,true);}
        finally{File.SetAttributes(output,FileAttributes.Normal);}
        if(!songs.Select(s=>s.Id).SequenceEqual(loaded.Select(s=>s.Id))||loaded.Any(s=>File.Exists(s.Path)))
            throw new InvalidDataException("Offline fixture mismatch");
        var reports=loaded.Select(s=>s.Report).ToArray();
        var profiles=new[]{VocalProfile.Male,VocalProfile.Custom(43,69,false),VocalProfile.Female,
            VocalProfile.Custom(43,69,true),VocalProfile.Male};
        foreach(var profile in profiles)
        {
            var watch=Stopwatch.StartNew();
            for(int i=0;i<reports.Length;i++)reports[i]=reports[i].For(profile);
            watch.Stop();
            for(int i=0;i<songs.Length;i++)
            {
                var actual=reports[i];
                var expected=songs[i].Report.For(profile);
                Match(expected,actual,songs[i].Title);
                if(actual.FemaleVoice!=(actual.IsDuet&&profile.FemalePart)||
                    actual.Score is <0 or >100||actual.High!=actual.Above(profile.HighKey)||
                    actual.Metrics.Any(m=>!double.IsFinite(m.Value)||m.Value<0||m.Value>m.Limit+1e-8))
                    throw new InvalidDataException("Invalid profile result: "+songs[i].Title);
                if(actual.IsDuet||profile.Mode==VoiceMode.Female)
                    Console.WriteLine($"{songs[i].Title} {actual.Scope} {actual.ScoreText()} {actual.Range} {actual.Sung:F2}s");
            }
            var scores=reports.Where(r=>r.Score!=null).Select(r=>r.Score!.Value).ToArray();
            Console.WriteLine($"{profile.Name} ({profile.Part}) {scores.Length}/{reports.Length} rated, mean {scores.DefaultIfEmpty().Average():F2}, {watch.Elapsed.TotalMilliseconds:F1} ms");
        }
    }
    static string ScoreText(this Report r)=>r.Score?.ToString()??"—";
}
