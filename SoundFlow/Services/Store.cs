using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace SoundFlow
{
    // Windows ships the SQLite C API. Keep all values bound and serialize use of the connection.
    public sealed partial class Store : IDisposable
    {
        const string Lib = "winsqlite3.dll";
        [DllImport(Lib, CharSet = CharSet.Unicode, ExactSpelling = true)] static extern int sqlite3_open16(string path, out IntPtr db);
        [DllImport(Lib)] static extern int sqlite3_close(IntPtr db);
        [DllImport(Lib)] static extern IntPtr sqlite3_errmsg16(IntPtr db);
        [DllImport(Lib)] static extern int sqlite3_busy_timeout(IntPtr db, int ms);
        [DllImport(Lib, CharSet = CharSet.Unicode, ExactSpelling = true)] static extern int sqlite3_prepare16_v2(IntPtr db, string sql, int len, out IntPtr statement, IntPtr tail);
        [DllImport(Lib, CharSet = CharSet.Unicode, ExactSpelling = true)] static extern int sqlite3_bind_text16(IntPtr st, int i, string value, int len, IntPtr destroy);
        [DllImport(Lib)] static extern int sqlite3_step(IntPtr st);
        [DllImport(Lib)] static extern int sqlite3_finalize(IntPtr st);
        [DllImport(Lib)] static extern int sqlite3_column_count(IntPtr st);
        [DllImport(Lib)] static extern IntPtr sqlite3_column_text16(IntPtr st, int i);
        readonly object gate = new object();
        IntPtr db;

        public Store()
        {
            string file=Path.Combine(Paths.Sub(""), "soundflow.sqlite");
            bool fresh=!File.Exists(file);
            Check(sqlite3_open16(file, out db));
            sqlite3_busy_timeout(db, 4000);
            Query("PRAGMA journal_mode=WAL");
            ExtendSchema();
            Query("CREATE TABLE IF NOT EXISTS settings(k TEXT PRIMARY KEY,v TEXT)");
            // Existing profiles without explicit destinations retain their 2.0 defaults.
            if(fresh) Query("INSERT OR IGNORE INTO settings VALUES('guide','pending'),('folder',''),('videoFolder',''),('playerPanel','first')");
            Query("CREATE TABLE IF NOT EXISTS tracks(path TEXT PRIMARY KEY COLLATE NOCASE,title TEXT,artist TEXT,album TEXT,seconds REAL,bytes INTEGER,modified INTEGER,added INTEGER,art TEXT,probed INTEGER,favorite INTEGER DEFAULT 0)");
            Query("CREATE TABLE IF NOT EXISTS events(id INTEGER PRIMARY KEY, kind TEXT,title TEXT,path TEXT,stamp TEXT)");
            Query("CREATE TABLE IF NOT EXISTS copies(k TEXT PRIMARY KEY,path TEXT)");
            Query("CREATE TABLE IF NOT EXISTS mixes(name TEXT PRIMARY KEY COLLATE NOCASE)");
            Query("CREATE TABLE IF NOT EXISTS members(name TEXT COLLATE NOCASE,path TEXT COLLATE NOCASE,UNIQUE(name,path))");
        }
        void Check(int code)
        {
            if (code != 0) throw new IOException("SQLite · " + Marshal.PtrToStringUni(sqlite3_errmsg16(db)));
        }
        List<string[]> Query(string sql, params object[] values)
        {
            lock (gate)
            {
                if (db == IntPtr.Zero) throw new ObjectDisposedException("Store");
                IntPtr st;
                Check(sqlite3_prepare16_v2(db, sql, -1, out st, IntPtr.Zero));
                try
                {
                    for (int i = 0; i < values.Length; ++i)
                        Check(sqlite3_bind_text16(st, i + 1, Convert.ToString(values[i], CultureInfo.InvariantCulture) ?? "", -1, new IntPtr(-1)));
                    var rows = new List<string[]>();
                    int code;
                    while ((code = sqlite3_step(st)) == 100)
                    {
                        var row = new string[sqlite3_column_count(st)];
                        for (int j = 0; j < row.Length; j++) row[j] = Marshal.PtrToStringUni(sqlite3_column_text16(st, j)) ?? "";
                        rows.Add(row);
                    }
                    if (code != 101) Check(code);
                    return rows;
                }
                finally { sqlite3_finalize(st); }
            }
        }
        public string Get(string key, string fallback)
        {
            var row = Query("SELECT v FROM settings WHERE k=?", key).FirstOrDefault();
            return row == null ? fallback : row[0];
        }
        public void Set(string key, object value) { Query("INSERT OR REPLACE INTO settings VALUES(?,?)", key, value); }
        public void Save(Track t)
        {
            Query(@"INSERT INTO tracks(path,title,artist,album,seconds,bytes,modified,added,art,probed)
                VALUES(?,?,?,?,?,?,?,?,?,?) ON CONFLICT(path) DO UPDATE SET title=excluded.title,artist=excluded.artist,
                album=excluded.album,seconds=excluded.seconds,bytes=excluded.bytes,modified=excluded.modified,
                art=excluded.art,probed=excluded.probed", t.FileName, t.Title, t.Artist, t.Album, t.Seconds, t.Size, t.Modified, t.Added.Ticks, t.Art, t.Probed ? 1 : 0);
        }
        public Dictionary<string, Track> Cached()
        {
            var cache = new Dictionary<string, Track>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in Query("SELECT path,title,artist,album,seconds,bytes,modified,added,art,probed,favorite FROM tracks"))
                cache[r[0]] = new Track { FileName = r[0], Title = r[1], Artist = r[2], Album = r[3], Seconds = Display.Number(r[4]),
                    Size = long.Parse(r[5]), Modified = long.Parse(r[6]), Added = new DateTime(long.Parse(r[7])), Art = r[8], Probed = r[9] == "1", Favorite = r[10] == "1" };
            return cache;
        }
        public void Favorite(Track t) { Query("UPDATE tracks SET favorite=? WHERE path=?", t.Favorite ? 1 : 0, t.FileName); }
        public void Record(string action, string title, string path)
        {
            Query("INSERT INTO events(kind,title,path,stamp) VALUES(?,?,?,?)", action, title, path, DateTime.Now.ToString("dd/MM/yyyy  HH:mm"));
        }
        public List<EventItem> History()
        {
            return Query("SELECT kind,title,path,stamp FROM events ORDER BY id DESC LIMIT 500")
                .Select(r => new EventItem { Title = r[1], Detail = r[0] + "   ·   " + r[3], FileName = r[2] }).ToList();
        }
        public string Copy(string key)
        {
            var row = Query("SELECT path FROM copies WHERE k=?", key).FirstOrDefault();
            return row == null ? null : row[0];
        }
        public void Remember(string key, string path) { Query("INSERT OR REPLACE INTO copies VALUES(?,?)", key, path); }
        public List<Mix> Mixes()
        {
            return Query("SELECT m.name,count(t.path) FROM mixes m LEFT JOIN members t ON m.name=t.name GROUP BY m.name ORDER BY m.name")
                .Select(r => new Mix { Name = r[0], Count = int.Parse(r[1]) }).ToList();
        }
        public List<string> Members(string name) { return Query("SELECT path FROM members WHERE name=? ORDER BY rowid",name).Select(r => r[0]).ToList(); }
        public void Create(string name) { Query("INSERT OR IGNORE INTO mixes VALUES(?)", name); }
        public void Include(string name,string path) { Create(name); Query("INSERT OR IGNORE INTO members VALUES(?,?)",name,path); }
        public void Exclude(string name,string path) { Query("DELETE FROM members WHERE name=? AND path=?",name,path); }
        public void DeleteMix(string name) { Query("DELETE FROM members WHERE name=?",name); Query("DELETE FROM mixes WHERE name=?",name); }
        public void Dispose()
        {
            lock (gate) { if (db != IntPtr.Zero) sqlite3_close(db); db = IntPtr.Zero; }
        }
    }
}
