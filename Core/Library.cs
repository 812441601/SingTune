using Microsoft.Data.Sqlite;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace SingTune.Core;

public sealed record Song(string Id,string Path,string Title,string Artist,DateTime Saved,Report Report)
{
    public static (string Title,string Artist) Names(string path)
    {
        string name=System.IO.Path.GetFileNameWithoutExtension(path);
        var parts=name.Split(" - ",2,StringSplitOptions.TrimEntries);
        return parts.Length==2?(parts[1],parts[0]):(name,"本地音频");
    }
    public static async Task<string> Identify(string path,CancellationToken token=default)
    {
        await using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan|FileOptions.Asynchronous);
        return Convert.ToHexString(await SHA256.HashDataAsync(f,token));
    }
    public bool Current=>Report.Version==Report.Revision;
    public string ScoreText=>Report.Score?.ToString()??"—";
    public bool HasScore=>Report.Score.HasValue;
    public int RankScore=>Report.Score??-1;
    public string PeakText=>Report.Peak?.Label??"—";
    public int PeakKey=>Report.Peak?.Key??0;
    public string Duration=>Pitch.Time(Report.Duration);
    public string HighText=>Report.Sung>0?$"{100*Report.Ratio:F1}%":"—";
    public string Grade=>Current?Report.Grade:"待更新";
    public string ResultTime=>Saved.ToLocalTime().ToString("MM/dd HH:mm");
    public string KeyLine=>Artist+"  ·  "+Duration;
}

public sealed class Library : IDisposable
{
    readonly SqliteConnection connection;
    public bool ReadOnly {get;private set;}
    public int InvalidRows {get;private set;}
    public Library(string path)
    {
        static SqliteConnection Connect(string path,bool readOnly)
        {
            var db = new SqliteConnection(new SqliteConnectionStringBuilder {
                DataSource=path,Mode=readOnly?SqliteOpenMode.ReadOnly:SqliteOpenMode.ReadWriteCreate,
                Pooling=false,DefaultTimeout=3}.ToString());
            try{db.Open();return db;}catch{db.Dispose();throw;}
        }
        try
        {
            connection=Connect(path,false);
            // SQLite may silently downgrade a read/write open to read-only when the
            // database already exists. CREATE IF NOT EXISTS won't expose that case.
            if(SQLitePCL.raw.sqlite3_db_readonly(connection.Handle!, "main")==1)
            {
                ReadOnly=true;
                return;
            }
            using var cmd=connection.CreateCommand();
            cmd.CommandText="PRAGMA journal_mode=DELETE; CREATE TABLE IF NOT EXISTS entries (id TEXT PRIMARY KEY, path TEXT NOT NULL, saved INTEGER NOT NULL, data BLOB NOT NULL);";
            cmd.ExecuteNonQuery();
        }
        catch
        {
            connection?.Dispose();
            if(!File.Exists(path))throw;
            connection=Connect(path,true);ReadOnly=true;
        }
    }
    public List<Song> Read()
    {
        var songs=new List<Song>();
        using var cmd=connection.CreateCommand();cmd.CommandText="SELECT id,path,saved,data FROM entries ORDER BY saved DESC";
        using var rdr=cmd.ExecuteReader();
        while(rdr.Read())
        {
            try
            {
                using var data=new MemoryStream((byte[])rdr["data"],false);
                using var unzip=new GZipStream(data,CompressionMode.Decompress);
                var report=JsonSerializer.Deserialize<Report>(unzip)??throw new InvalidDataException();
                var path=rdr.GetString(1);
                var (title,artist)=Song.Names(path);
                songs.Add(new(rdr.GetString(0),path,title,artist,new DateTime(rdr.GetInt64(2),DateTimeKind.Utc),report));
            }
            catch(Exception ex) when(ex is InvalidDataException or JsonException or ArgumentException or InvalidCastException) {InvalidRows++;}
        }
        return songs;
    }
    public void Save(Song song)
    {
        if(ReadOnly)throw new UnauthorizedAccessException("记录库为只读");
        using var buf=new MemoryStream();
        using(var zip=new GZipStream(buf,CompressionLevel.Fastest)) JsonSerializer.Serialize(zip,song.Report.Original);
        using var cmd=connection.CreateCommand();
        cmd.CommandText="INSERT OR REPLACE INTO entries(id,path,saved,data) VALUES ($id,$path,$saved,$data)";
        cmd.Parameters.AddWithValue("$id",song.Id);cmd.Parameters.AddWithValue("$path",song.Path);
        cmd.Parameters.AddWithValue("$saved",song.Saved.ToUniversalTime().Ticks);
        cmd.Parameters.AddWithValue("$data",buf.ToArray());
        cmd.ExecuteNonQuery();
    }
    public (int Low,int High)? ReadRange()
    {
        using var cmd=connection.CreateCommand();
        cmd.CommandText="SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='vocal_range'";
        if((long)cmd.ExecuteScalar()! == 0)return null;
        cmd.CommandText="SELECT low,high FROM vocal_range WHERE id=1";
        using var row=cmd.ExecuteReader();
        if(!row.Read())return null;
        int low=row.GetInt32(0),high=row.GetInt32(1);
        return low>=21&&high<=108&&low<high?(low,high):null;
    }
    public void SaveRange(VocalProfile profile)
    {
        if(ReadOnly)throw new UnauthorizedAccessException("记录库为只读");
        using var cmd=connection.CreateCommand();
        cmd.CommandText="CREATE TABLE IF NOT EXISTS vocal_range (id INTEGER PRIMARY KEY, low INTEGER, high INTEGER);"
            +"INSERT OR REPLACE INTO vocal_range VALUES(1,$low,$high)";
        cmd.Parameters.AddWithValue("$low",profile.Low);
        cmd.Parameters.AddWithValue("$high",profile.High);
        cmd.ExecuteNonQuery();
    }
    public string? ReadLanguage()
    {
        using var cmd=connection.CreateCommand();
        cmd.CommandText="SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='app_settings'";
        if((long)cmd.ExecuteScalar()! == 0)return null;
        cmd.CommandText="SELECT value FROM app_settings WHERE key='language'";
        return cmd.ExecuteScalar() is string raw && raw is "zh" or "en" ? raw : null;
    }
    public void SaveLanguage(string language)
    {
        if(ReadOnly)throw new UnauthorizedAccessException("记录库为只读");
        if(language is not ("zh" or "en"))throw new ArgumentOutOfRangeException(nameof(language));
        using var cmd=connection.CreateCommand();
        cmd.CommandText="CREATE TABLE IF NOT EXISTS app_settings (key TEXT PRIMARY KEY, value TEXT NOT NULL);"
            +"INSERT OR REPLACE INTO app_settings(key,value) VALUES('language',$value)";
        cmd.Parameters.AddWithValue("$value",language);
        cmd.ExecuteNonQuery();
    }
    public VocalProfile? ReadVoiceMode()
    {
        using var cmd=connection.CreateCommand();
        cmd.CommandText="SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='app_settings'";
        if((long)cmd.ExecuteScalar()! == 0)return null;
        cmd.CommandText="SELECT value FROM app_settings WHERE key='voice_mode'";
        return cmd.ExecuteScalar() is string raw ? raw switch
        {
            "male"=>VocalProfile.Male,
            "female"=>VocalProfile.Female,
            "custom_male"=>ReadRange() is {} r?VocalProfile.Custom(r.Low,r.High,false):VocalProfile.Male,
            "custom_female"=>ReadRange() is {} r?VocalProfile.Custom(r.Low,r.High,true):VocalProfile.Female,
            _=>null
        } : null;
    }
    public void SaveVoiceMode(VocalProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if(ReadOnly)throw new UnauthorizedAccessException("记录库为只读");
        string value=profile.Mode switch
        {
            VoiceMode.Male=>"male",
            VoiceMode.Female=>"female",
            _=>profile.FemalePart?"custom_female":"custom_male"
        };
        using var tx=connection.BeginTransaction();
        using var cmd=connection.CreateCommand();
        cmd.Transaction=tx;
        if(profile.Mode==VoiceMode.Custom)
        {
            cmd.CommandText="CREATE TABLE IF NOT EXISTS vocal_range (id INTEGER PRIMARY KEY, low INTEGER, high INTEGER);"
                +"INSERT OR REPLACE INTO vocal_range VALUES(1,$low,$high);"
                +"CREATE TABLE IF NOT EXISTS app_settings (key TEXT PRIMARY KEY, value TEXT NOT NULL);"
                +"INSERT OR REPLACE INTO app_settings(key,value) VALUES('voice_mode',$value)";
            cmd.Parameters.AddWithValue("$low",profile.Low);
            cmd.Parameters.AddWithValue("$high",profile.High);
        }
        else
        {
            cmd.CommandText="CREATE TABLE IF NOT EXISTS app_settings (key TEXT PRIMARY KEY, value TEXT NOT NULL);"
                +"INSERT OR REPLACE INTO app_settings(key,value) VALUES('voice_mode',$value)";
        }
        cmd.Parameters.AddWithValue("$value",value);
        cmd.ExecuteNonQuery();
        tx.Commit();
    }
    public void Remove(IEnumerable<string> ids)
    {
        using var tx=connection.BeginTransaction();
        using var cmd=connection.CreateCommand();cmd.Transaction=tx;cmd.CommandText="DELETE FROM entries WHERE id=$id";
        var p=cmd.Parameters.Add("$id",SqliteType.Text);
        foreach(var id in ids){p.Value=id;cmd.ExecuteNonQuery();}tx.Commit();
    }
    public void Dispose()=>connection.Dispose();
}

public static class AudioFiles
{
    public const string Patterns="*.mp3;*.wav;*.flac;*.m4a;*.wma;*.aac";
    public static IEnumerable<string> Expand(IEnumerable<string> paths,Action<string,string> onError,CancellationToken token)
    {
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var exts=Patterns.Split(';').Select(v=>v.TrimStart('*')).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var pending=new Stack<string>(paths.Reverse());
        while(pending.TryPop(out var path))
        {
            token.ThrowIfCancellationRequested();
            var full=Path.GetFullPath(path);
            if(!seen.Add(full))continue;
            if(Directory.Exists(full))
            {
                try
                {
                    foreach(string child in Directory.GetFileSystemEntries(full).OrderDescending(StringComparer.OrdinalIgnoreCase))
                    {
                        var attr=File.GetAttributes(child);
                        if(attr.HasFlag(FileAttributes.Directory))
                        {
                            if(!attr.HasFlag(FileAttributes.ReparsePoint))pending.Push(child);
                        }else if(exts.Contains(Path.GetExtension(child)))pending.Push(child);
                    }
                }
                catch(Exception ex) when (ex is UnauthorizedAccessException or IOException){onError(full,ex.Message);}
            }
            else if(exts.Contains(Path.GetExtension(path)))yield return full;
            else onError(full,"不支持的文件格式");
        }
    }
}
