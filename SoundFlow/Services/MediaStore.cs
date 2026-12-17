using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace SoundFlow
{
    public sealed partial class Store
    {
        void ExtendSchema()
        {
            Query(@"CREATE TABLE IF NOT EXISTS videos(path TEXT PRIMARY KEY COLLATE NOCASE,title TEXT,seconds REAL,bytes INTEGER,
                 stamp INTEGER,art TEXT,width INTEGER,height INTEGER,favorite INTEGER DEFAULT 0,position REAL DEFAULT 0,lastseen INTEGER DEFAULT 0)");
            Query("CREATE TABLE IF NOT EXISTS transfers(ticket TEXT PRIMARY KEY,data TEXT NOT NULL)");
        }
        public Dictionary<string,VideoItem> Videos()
        {
            return Query("SELECT path,title,seconds,bytes,stamp,art,width,height,favorite,position,lastseen FROM videos")
                .ToDictionary(r=>r[0],r=>new VideoItem { FileName=r[0], Title=r[1], Seconds=Display.Number(r[2]), Size=long.Parse(r[3]),
                    Stamp=long.Parse(r[4]), Art=r[5], Width=int.Parse(r[6]), Height=int.Parse(r[7]), Favorite=r[8]=="1",
                    Position=Display.Number(r[9]), LastSeen=long.Parse(r[10]) },StringComparer.OrdinalIgnoreCase);
        }
        public void SaveVideo(VideoItem v)
        {
            Query(@"INSERT INTO videos(path,title,seconds,bytes,stamp,art,width,height) VALUES(?,?,?,?,?,?,?,?)
                ON CONFLICT(path) DO UPDATE SET title=excluded.title,seconds=excluded.seconds,bytes=excluded.bytes,
                stamp=excluded.stamp,art=excluded.art,width=excluded.width,height=excluded.height",
                v.FileName,v.Title,v.Seconds,v.Size,v.Stamp,v.Art,v.Width,v.Height);
        }
        public void SavePosition(VideoItem v)
        {
            Query("UPDATE videos SET position=?,lastseen=? WHERE path=?",v.Position,v.LastSeen,v.FileName);
        }
        public void StarVideo(VideoItem v) { Query("UPDATE videos SET favorite=? WHERE path=?",v.Favorite?1:0,v.FileName); }
        sealed class Saved
        {
            public string SourceId,Url,Title,Artist,Playlist,Format,Folder,State,Info,Output,Art;
            public int Index,Rate,Height,Actual;
            public double Seconds;
            public long Estimate;
            public bool Rename;
            public Saved() { }
        }
        public void SaveJob(Job j)
        {
            // Only protect a public, validated source address while the item may need resuming.
            var dto = new Saved { SourceId=Paths.Hash(j.Source.Key),Title=j.Source.Title,Artist=j.Source.Artist,Playlist=j.Source.Playlist,
                State=j.State,Info=Paths.Redact(j.Info),Output=j.Output,Format=j.Format,Art=j.Source.Art,Folder=j.Folder,
                Index=j.Source.Index,Rate=j.Rate,Height=j.Height,Actual=j.ActualHeight,Seconds=j.Source.Seconds,Estimate=j.Source.Estimate,Rename=j.Rename };
            if ((j.CanCancel || j.Retryable) && !string.IsNullOrEmpty(j.Source.Link))
            {
                try
                {
                    string value = Paths.Url(j.Source.Link);
                    if (!System.Text.RegularExpressions.Regex.IsMatch(value,@"(?i)[?&](password|pass|access_token|token|signature|api[_-]?key|auth|secret|cookie)="))
                        dto.Url=Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value + "\n" + j.Source.Key),null,DataProtectionScope.CurrentUser));
                }
                catch (CryptographicException ex) { Paths.Log(ex); }
            }
            Query("INSERT INTO transfers(ticket,data) VALUES(?,?) ON CONFLICT(ticket) DO UPDATE SET data=excluded.data",
                j.Ticket,new JavaScriptSerializer().Serialize(dto));
        }
        public void ForgetJob(Job j) { Query("DELETE FROM transfers WHERE ticket=?",j.Ticket); }
        public List<Job> RestoreJobs()
        {
            var result = new List<Job>();
            foreach (var row in Query("SELECT ticket,data FROM transfers ORDER BY rowid"))
            {
                try
                {
                    Guid guid;
                    if (!Guid.TryParseExact(row[0],"N",out guid)) continue;
                    var d = new JavaScriptSerializer().Deserialize<Saved>(row[1]);
                    var entry = new Entry { Title=d.Title,Artist=d.Artist,Playlist=d.Playlist,Index=d.Index,Key=d.SourceId,
                        Seconds=d.Seconds,Estimate=d.Estimate,Art=d.Art };
                    if (!string.IsNullOrEmpty(d.Url))
                    {
                        try
                        {
                            var pair = Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(d.Url),null,DataProtectionScope.CurrentUser)).Split('\n');
                            entry.Link=Paths.Url(pair[0]); entry.Key=pair[1];
                        }
                        catch (CryptographicException ex) { Paths.Log(ex); }
                    }
                    var job = new Job {Source=entry,Ticket=row[0],Format=d.Format,Folder=d.Folder,Rate=d.Rate,Height=d.Height,
                        ActualHeight=d.Actual,Output=d.Output,Info=d.Info,State=d.State,Rename=d.Rename};
                    if (job.Active) job.State="Pausado";
                    if ((job.Resumable || job.Retryable) && string.IsNullOrEmpty(entry.Link))
                    { job.State="Link necessário"; job.Info="Cole o endereço de novo para iniciar outra transferência."; }
                    result.Add(job);
                }
                catch (Exception ex) { Paths.Log(ex); }
            }
            return result;
        }
    }
}
