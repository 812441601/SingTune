using SingTune.Core;
using System.Diagnostics;
using System.Text.Json;
using System.Runtime.InteropServices;
using System.IO.Compression;
using System.Globalization;
using System.Text;

Console.OutputEncoding = Encoding.UTF8;
CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("zh-CN");
if (args is ["selftest",..]){Tests.Run();return;}
if (args is ["modes",var sourceDb,var offlineDb,..])
{
    ModeChecks.Run(sourceDb,offlineDb,args.Length>3?args[3]:null);
    return;
}
if (args is ["seek",var manifest]){Tests.Seek(manifest);return;}
// Only refresh existing, content-matched items in a test copy of a library.
// Extra evaluation songs must not enter the portable library.
if(args is ["refresh",var runList,var captures,var target])
{
    using var db=new Library(target);
    var pending=db.Read().ToDictionary(s=>s.Path,StringComparer.OrdinalIgnoreCase);
    var updates=new List<Song>();
    var paths=File.ReadAllLines(runList);
    for(int i=0;i<paths.Length;i++)
    {
        if(!pending.Remove(paths[i],out var song))continue;
        using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(captures,$"{i:000}.json")));
        var row=doc.RootElement;
        var r=row.GetProperty("report").Deserialize<Report>()!;
        if(r.Version!=Report.Revision||r.Duration!=song.Report.Duration||
            row.GetProperty("title").GetString()!=Path.GetFileNameWithoutExtension(song.Path)||
            await Song.Identify(song.Path)!=song.Id)
            throw new InvalidDataException("Wrong recording or analysis version");
        updates.Add(song with {Saved=DateTime.UtcNow,Report=r});
    }
    if(pending.Count>0||db.InvalidRows>0||updates.Count==0)throw new InvalidDataException("Library mismatch");
    foreach(var song in updates)db.Save(song);
    Console.WriteLine($"{updates.Count} checked and saved");
    return;
}
if(args is ["capture",var manifestPath,var output,var shardArg,var countArg])
{
    int shard=int.Parse(shardArg),count=int.Parse(countArg);
    if(count<=0||shard<0||shard>=count)throw new ArgumentOutOfRangeException();
    Directory.CreateDirectory(output);
    var paths=File.ReadAllLines(manifestPath);
    using var e=new AudioEngine();
    for(int i=shard;i<paths.Length;i+=count)
    {
        var key=Path.Combine(output,i.ToString("000"));
        if(File.Exists(key+".json"))continue;
        var sw=Stopwatch.StartNew();
        try
        {
            var data=e.Extract(paths[i]);
            List<Note>? events=null;int[]? pitches=null;
            var report=Analyzer.Analyze(data,(notes,centers)=>{events=notes;pitches=centers;});
            var roles=data.Evidence!.Turns.Where(t=>t.Vector.Length>0).Select(t=>t.Role).Order().ToArray();
            double median=roles.Length>0?roles[roles.Length/2]:0;
            double fraction=roles.Length>0?(double)roles.Count(x=>x>.3)/roles.Length:0;
            var result=new{title=Path.GetFileNameWithoutExtension(paths[i]),events,pitches,report,median,fraction};
            File.WriteAllBytes(key+".tmp",JsonSerializer.SerializeToUtf8Bytes(result));
            File.Move(key+".tmp",key+".json");
            Console.WriteLine($"{i:000} {e.Device} {sw.Elapsed.TotalSeconds:F1}s {median:f2} {report.Score}");
        }
        catch(Exception ex){Console.WriteLine($"{i:000} {ex}");Environment.ExitCode=1;}
    }
    return;
}

if(args is ["evidence",var root])
{
    using var engine=new AudioEngine(false);
    foreach(string key in Directory.GetFiles(root,"*.pcm").Select(p=>p[..^4]).Order())
    {
        if(File.Exists(key+".features"))continue;
        var clock=Stopwatch.StartNew();
        using var zip=new GZipStream(File.OpenRead(key+".gz"),CompressionMode.Decompress);
        var data=JsonSerializer.Deserialize<Signal>(zip)! with {
            VocalSamples=MemoryMarshal.Cast<byte,float>(File.ReadAllBytes(key+".pcm")).ToArray()};
        var info=engine.WithEvidence(data).Evidence;
        using(var temp=File.Create(key+".part"))JsonSerializer.Serialize(temp,info);
        File.Move(key+".part",key+".features");
        Console.WriteLine($"{Path.GetFileName(key)} {clock.Elapsed.TotalSeconds:F2}s {info!.Turns.Length}");
    }
    return;
}

if(args is ["extract",var list,var dir,..])
{
    Directory.CreateDirectory(dir);
    var time=Stopwatch.StartNew();
    using var e=new AudioEngine();
    Console.WriteLine($"Engine {e.Device} {time.Elapsed.TotalSeconds:F1}s");
    var inputs=File.ReadAllLines(list);
    int failures=0;
    for(int i=0;i<inputs.Length;i++)
    {
        var file=inputs[i];
        string key=Path.Combine(dir,i.ToString("00"));
        if(File.Exists(key+".gz"))continue;
        var watch=Stopwatch.StartNew();
        try
        {
            var data=e.Extract(file,null,default,args.Contains("--audit") ? samples=>{
                using var dst=File.Create(key+".pcm");dst.Write(MemoryMarshal.AsBytes(samples.AsSpan()));
            }:null);
            using(var zip=new GZipStream(File.Create(key+".tmp"),CompressionLevel.Fastest))
                JsonSerializer.Serialize(zip,data);
            if(!args.Contains("--audit"))
                File.WriteAllBytes(key+".result",JsonSerializer.SerializeToUtf8Bytes(Analyzer.Analyze(data)));
            if(args.Contains("--audit")&&data.Evidence!=null)
            {
                File.WriteAllBytes(key+".features",JsonSerializer.SerializeToUtf8Bytes(data.Evidence));
                foreach(var (stem,part) in new[]{(data.MaleTrack,".male"),(data.FemaleTrack,".female")})
                    if(stem!=null)
                    {
                        File.WriteAllBytes(key+part,JsonSerializer.SerializeToUtf8Bytes(stem));
                        if(stem.Evidence!=null)File.WriteAllBytes(key+part+".features",JsonSerializer.SerializeToUtf8Bytes(stem.Evidence));
                        using var dst=File.Create(key+part+".raw");
                        dst.Write(MemoryMarshal.AsBytes(stem.VocalSamples!.AsSpan()));
                    }
            }
            File.Move(key+".tmp",key+".gz",true);
            Console.WriteLine($"{i:00} {e.Device} {watch.Elapsed.TotalSeconds:f2}s {data.Duration:f1}s {Process.GetCurrentProcess().PeakWorkingSet64/1048576}MB {Path.GetFileName(file)}");
        }
        catch(Exception ex){Console.WriteLine(ex.ToString());if(++failures>=3) break;}
    }
    return;
}
if(args is ["report",var input,var folder,..])
{
    using var library=args.Length==4 ? new Library(args[3]):null;
    var files=File.ReadAllLines(input);
    var rows=new List<object>();
    for(int i=0;i<files.Length;i++)
    {
        string key=Path.Combine(folder,i.ToString("00"));
        if(!File.Exists(key+".gz"))continue;
        using var zip=new GZipStream(File.OpenRead(key+".gz"),CompressionMode.Decompress);
        Signal s=JsonSerializer.Deserialize<Signal>(zip)!;
        if(File.Exists(key+".pcm"))
            s=s with {VocalSamples=MemoryMarshal.Cast<byte,float>(File.ReadAllBytes(key+".pcm")).ToArray()};
        if(File.Exists(key+".features"))
            s=s with {Evidence=JsonSerializer.Deserialize<VoiceEvidence>(File.ReadAllBytes(key+".features"))};
        Signal? Stem(string part)=>!File.Exists(key+part)?null:
            JsonSerializer.Deserialize<Signal>(File.ReadAllBytes(key+part))! with {
                VocalSamples=MemoryMarshal.Cast<byte,float>(File.ReadAllBytes(key+part+".raw")).ToArray(),
                Evidence=File.Exists(key+part+".features")?JsonSerializer.Deserialize<VoiceEvidence>(File.ReadAllBytes(key+part+".features")):null};
        s=s with {MaleTrack=Stem(".male"),FemaleTrack=Stem(".female")};
        Report r;
        if(s.Evidence!=null&&s.VocalSamples!=null)r=Analyzer.Analyze(s);
        else if(File.Exists(key+".result"))r=JsonSerializer.Deserialize<Report>(File.ReadAllBytes(key+".result"))!;
        else throw new InvalidDataException("Missing analysis evidence. Run extract again in an empty folder.");
        if(r.Version!=Report.Revision)throw new InvalidDataException("Stale analysis. Run extract again.");
        var title=Path.GetFileNameWithoutExtension(files[i]);
        if(library!=null) {
            var (track,artist)=Song.Names(files[i]);
            library.Save(new Song(await Song.Identify(files[i]),files[i],track,artist,DateTime.UtcNow,r));
        }
        Console.WriteLine($"{i:00} {r.Score,2} {r.Range,10} {r.Peak?.Start,6:F1} {r.Peak?.Seconds,5:F2} {r.Sung,4:F0}s {r.High,4:F1}s {r.Longest,3:F1}s {r.Leaps,4:F1} {r.Phrase90,4:F1} {r.Doubts.Length} {title}");
        rows.Add(new {i,title,r.Duration,r.Sung,r.Score,r.Quality,r.Peak,r.Bottom,r.High,r.Ratio,r.Longest,r.Leaps,r.Changes,r.Phrase90,r.Metrics,r.Diction,r.Q25,r.Q75,Doubts=r.Doubts.Length});
        using var dst=File.Create(key+".curve");dst.Write(MemoryMarshal.AsBytes(r.Contour.AsSpan()));
    }
    File.WriteAllText(Path.Combine(folder,"summary.json"),JsonSerializer.Serialize(rows));
    return;
}
throw new ArgumentException("See docs/validation.md");
