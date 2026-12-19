using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

static partial class Setup
{
    static string Profile { get { return File.Exists(Path.Combine(folder,"portable.flag"))
        ? Path.Combine(folder,"Dados") : Path.Combine(local,"SoundFlow"); } }
    static string RecoveryPath { get { return folder+".vitra-recovery"; } }
    static bool Same(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}

    // Never follow a junction, including a redirected ancestor of a selected file.
    static bool LocalPath(string path)
    {
        if(string.IsNullOrEmpty(path) || !Regex.IsMatch(path,@"^[a-zA-Z]:\\") || path.IndexOf(':',2)>=0 ||
            !Same(Path.GetFullPath(path),path))return false;
        var type=new DriveInfo(path.Substring(0,3)).DriveType;
        if(type!=DriveType.Fixed && type!=DriveType.Removable)return false;
        string current=Path.GetPathRoot(path);
        foreach(string part in path.Substring(current.Length).Split('\\'))
        {
            current=Path.Combine(current,part);
            if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)return false;
        }
        return true;
    }

    // Only recognized internal files. No recursive deletion of a profile or destination.
    sealed class InternalFiles
    {
        internal readonly List<string> Paths=new List<string>();
        internal readonly List<string> EmptyAfter=new List<string>();
        internal void Add(string dir,string pattern,string stagePattern=null)
        {
            if(!Directory.Exists(dir))return;
            if(!LocalPath(dir))throw new IOException("Pasta redirecionada ou não local. Remoção interrompida.\n"+dir);
            if(stagePattern!=null)
                foreach(string sub in Directory.GetDirectories(dir))
                    if(Regex.IsMatch(Path.GetFileName(sub),@"\A[0-9a-fA-F]{32}\z"))Add(sub,stagePattern);
            var known=new Regex(@"\A(?:"+pattern+@")\z",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
            foreach(var f in Directory.GetFiles(dir))
            {
                if(!known.IsMatch(Path.GetFileName(f)))continue;
                if(!LocalPath(f))throw new IOException("Arquivo redirecionado. Remoção interrompida.\n"+f);
                Paths.Add(f);
            }
            EmptyAfter.Add(dir);
        }
        internal InternalFiles(bool erase)
        {
            Add(RecoveryPath,@"(?:backup|blocked|lock|update\.log)(?:\.[a-f0-9]{32})?",
                @"(?:previous|candidate)\.(?:install|bin)|download\.tmp|receipt(?:\.[a-f0-9]{32})?");
            if(!erase)return;
            foreach(string cache in new[]{"Miniaturas","Capas"})
                Add(Path.Combine(Profile,cache),@"[a-f0-9]{64}\.jpg");
            Add(Path.Combine(Profile,"Reproducao"),@"[a-f0-9]{32}\.(?:wav|mp4)");
            Add(Path.Combine(Profile,"Logs"),@"soundflow\.log");
            Add(Path.Combine(Profile,"Ferramentas"),@"(?:ffmpeg|ffprobe|yt-dlp)\.exe",
                @"(?:ffmpeg|ffprobe|yt-dlp)\.exe|ffmpeg\.zip");
            Add(Profile,@"soundflow\.sqlite(?:-wal|-shm|-journal)?");
        }
    }

    public sealed class MediaChoice
    {
        public string Path {get;set;}
        public string Kind {get;set;}
        public bool Selected {get;set;}
        internal long Length,Modified;
        internal bool Unchanged()
        {
            var info=new FileInfo(Path);
            return info.Exists && LocalPath(Path) && info.Length==Length && info.LastWriteTimeUtc.Ticks==Modified;
        }
    }

    // Read the existing index without creating a database or initializing a new profile.
    [DllImport("winsqlite3.dll")] static extern int sqlite3_open_v2(byte[] name,out IntPtr db,int flags,IntPtr vfs);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_close(IntPtr db);
    [DllImport("winsqlite3.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int bytes,out IntPtr stmt,IntPtr tail);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_step(IntPtr stmt);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport("winsqlite3.dll")] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int column);
    static void Rows(IntPtr db,string sql,Action<string,string> row)
    {
        IntPtr stmt;
        if(sqlite3_prepare16_v2(db,sql,-1,out stmt,IntPtr.Zero)!=0)
            throw new IOException("Não foi possível consultar o índice local.");
        try
        {
            int code;
            while((code=sqlite3_step(stmt))==100)
                row(Marshal.PtrToStringUni(sqlite3_column_text16(stmt,0)),Marshal.PtrToStringUni(sqlite3_column_text16(stmt,1)));
            if(code!=101)throw new IOException("Índice indisponível. Feche o Vitra e tente novamente.");
        }
        finally{sqlite3_finalize(stmt);}
    }

    static List<MediaChoice> LibraryFiles()
    {
        var found=new Dictionary<string,MediaChoice>(StringComparer.OrdinalIgnoreCase);
        string database=Path.Combine(Profile,"soundflow.sqlite");
        if(!File.Exists(database))return new List<MediaChoice>();
        if(!LocalPath(database))throw new IOException("O banco está em uma pasta redirecionada.");
        Action<string,string> add=(path,kind)=>{
            if(string.IsNullOrEmpty(path) || found.ContainsKey(path))return;
            try
            {
                if(!LocalPath(path) || !File.Exists(path))return;
                var info=new FileInfo(path);
                found.Add(path,new MediaChoice{Path=path,Kind=kind,Length=info.Length,Modified=info.LastWriteTimeUtc.Ticks});
            }
            catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(NotSupportedException){}
        };
        IntPtr db=IntPtr.Zero;
        try
        {
            if(sqlite3_open_v2(Encoding.UTF8.GetBytes(database+"\0"),out db,1,IntPtr.Zero)!=0)
                throw new IOException("Não foi possível abrir a biblioteca para leitura.");
            var tables=new HashSet<string>();
            Rows(db,"SELECT name,NULL FROM sqlite_master WHERE type='table'",(name,unused)=>tables.Add(name));
            foreach(string table in new[]{"copies","tracks","videos"})
            {
                if(!tables.Contains(table))continue;
                Rows(db,"SELECT path,NULL FROM "+table,(path,unused)=>{
                    if(path!=null && Regex.IsMatch(path,@"(?i)\.(mp3|mp4|m4a|wav|opus|ogg|flac|wma|aac|aif|aiff)\z"))
                        add(path,table=="copies"?"Download registrado":"Biblioteca · pode ser um original");
                });
            }
            if(tables.Contains("transfers"))Rows(db,"SELECT ticket,data FROM transfers",(ticket,json)=>{
                Guid id;
                if(!Guid.TryParseExact(ticket,"N",out id) || string.IsNullOrEmpty(json))return;
                object value;
                var item=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
                if(item==null || !item.TryGetValue("Folder",out value) || !(value is string))return;
                string dir=Path.Combine((string)value,".soundflow-"+id.ToString("N"));
                if(!Directory.Exists(dir) || !LocalPath(dir))return;
                foreach(string file in Directory.GetFiles(dir))
                    if(Regex.IsMatch(Path.GetFileName(file),@"\A(source|final)\.[a-zA-Z0-9._-]+\z"))
                        add(file,"Transferência parcial");
            });
        }
        finally{if(db!=IntPtr.Zero)sqlite3_close(db);}
        return found.Values.OrderBy(x=>x.Kind).ThenBy(x=>x.Path).ToList();
    }
}
