// Compiled into Vitra and its independent recovery executable. Only the application
// binary and its installation manifest participate in a protocol 1 transaction.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace SoundFlow
{
    internal sealed class Recovery
    {
        internal const long Limit=32L*1024*1024;
        internal const string Helper="Vitra.Recovery.exe", Marker="soundflow.install";
        internal readonly string Root,State,Exe;
        readonly string marker,helper;
        internal Recovery(string root)
        {
            Root=Path.GetFullPath(root).TrimEnd('\\');
            State=Root+".vitra-recovery";
            Exe=Path.Combine(Root,"Vitra.exe");
            marker=Path.Combine(Root,Marker);helper=Path.Combine(Root,Helper);
        }
        internal static string Hash(string file)
        {
            using(var sha=SHA256.Create())
            using(var input=File.OpenRead(file))return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
        }
        internal static Version VersionOf(string file)
        {
            var info=AssemblyName.GetAssemblyName(file);
            if(info.Name!="Vitra" || info.ProcessorArchitecture!=ProcessorArchitecture.Amd64 || info.Version.Revision!=0)
                throw new InvalidDataException("É necessário o Vitra para Windows x64.");
            return new Version(info.Version.ToString(3));
        }
        internal string Contract(Version version)
        {
            return "Vitra|"+version+"|win-x64|sqlite-1|tools-1|recovery-1|"+Hash(Exe+".config");
        }
        static void Local(string path)
        {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("Não é permitido redirecionar arquivos da atualização.");
        }
        static void Require(bool ok)
        {
            if(!ok)throw new InvalidDataException("Integridade ou compatibilidade não confirmada. Use o instalador oficial.");
        }
        internal bool Installed {get{return File.Exists(marker) && File.Exists(helper);}}
        internal bool Pending {get{return File.Exists(Path.Combine(State,"pending"));}}
        internal void CheckInstall()
        {
            if(!Installed)throw new IOException("Atualize primeiro pelo instalador completo com suporte à recuperação.");
            Local(Root);Local(marker);Local(Path.Combine(Root,"tools"));
            var lines=File.ReadAllLines(marker);
            foreach(var name in new[]{"Vitra.exe","Vitra.exe.config",Helper,@"tools\yt-dlp.exe",@"tools\ffmpeg.exe",@"tools\ffprobe.exe"})
            {
                string file=Path.Combine(Root,name);
                Local(file);
                var line=lines.Single(l=>l.StartsWith(name+"|",StringComparison.Ordinal));
                Require(line.Substring(name.Length+1).Replace("-","")==Hash(file));
            }
            VersionOf(Exe);
            if(Pending)throw new IOException("Conclua a recuperação pendente antes de atualizar.");
        }
        internal void Space(long amount)
        {
            long available=new DriveInfo(Path.GetPathRoot(Root)).AvailableFreeSpace;
            if(available-new FileInfo(Exe).Length*2-16*1024*1024<amount)
                throw new IOException("Espaço insuficiente para atualizar e manter a cópia de recuperação.");
        }
        internal string NewStage()
        {
            Directory.CreateDirectory(State);Local(State);
            string dir=Path.Combine(State,Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);Local(dir);
            return dir;
        }
        string Stage(string id)
        {
            Guid guid;
            Require(Guid.TryParseExact(id,"N",out guid));
            string dir=Path.Combine(State,id);
            Local(State);Local(dir);
            return dir;
        }
        static void Atomic(string path,byte[] data)
        {
            string temp=path+"."+Guid.NewGuid().ToString("N");
            using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)){f.Write(data,0,data.Length);f.Flush(true);}
            if(File.Exists(path)){Local(path);File.Replace(temp,path,null);}
            else File.Move(temp,path);
        }
        void Seal(string path,string data)
        {
            Atomic(path,ProtectedData.Protect(Encoding.UTF8.GetBytes(data),Encoding.UTF8.GetBytes(path.ToLowerInvariant()),DataProtectionScope.CurrentUser));
        }
        string Open(string path)
        {
            Local(path);
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),Encoding.UTF8.GetBytes(path.ToLowerInvariant()),DataProtectionScope.CurrentUser));
        }
        internal void Log(string message)
        {
            try
            {
                Directory.CreateDirectory(State);Local(State);
                string file=Path.Combine(State,"update.log");
                if(File.Exists(file))Local(file);
                File.AppendAllText(file,DateTime.UtcNow.ToString("o")+" "+message+Environment.NewLine);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        // Bind a backup to the actual schema. Never copy, overwrite or migrate a user's database.
        [DllImport("winsqlite3.dll")] static extern int sqlite3_open_v2(byte[] path,out IntPtr db,int flags,IntPtr vfs);
        [DllImport("winsqlite3.dll")] static extern int sqlite3_close(IntPtr db);
        [DllImport("winsqlite3.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int n,out IntPtr stmt,IntPtr tail);
        [DllImport("winsqlite3.dll")] static extern int sqlite3_step(IntPtr stmt);
        [DllImport("winsqlite3.dll")] static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport("winsqlite3.dll")] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int i);
        string Schema()
        {
            string home=File.Exists(Path.Combine(Root,"portable.flag"))?Path.Combine(Root,"Dados"):
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SoundFlow");
            string path=Path.Combine(home,"soundflow.sqlite");
            IntPtr db=IntPtr.Zero;
            try
            {
                Require(sqlite3_open_v2(Encoding.UTF8.GetBytes(path+"\0"),out db,1,IntPtr.Zero)==0);
                var text=new StringBuilder();
                foreach(string sql in new[]{"PRAGMA user_version","SELECT sql FROM sqlite_master WHERE sql IS NOT NULL ORDER BY name"})
                {
                    IntPtr stmt;
                    Require(sqlite3_prepare16_v2(db,sql,-1,out stmt,IntPtr.Zero)==0);
                    try
                    {
                        int code;
                        while((code=sqlite3_step(stmt))==100)text.AppendLine(Marshal.PtrToStringUni(sqlite3_column_text16(stmt,0)));
                        Require(code==101);
                    }finally{sqlite3_finalize(stmt);}
                }
                using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString())));
            }finally{if(db!=IntPtr.Zero)sqlite3_close(db);}
        }
        static readonly string[] Parts={"previous.bin","previous.install","candidate.bin","candidate.install"};
        internal string Prepare(string dir,bool restore,string expectedDigest)
        {
            CheckInstall();
            string id=Path.GetFileName(dir);
            Require(Stage(id)==dir);
            string candidate=Path.Combine(dir,Parts[2]);
            var version=VersionOf(candidate);
            Require(restore?version<VersionOf(Exe):version>VersionOf(Exe));
            Space(new FileInfo(candidate).Length);
            File.Copy(Exe,Path.Combine(dir,Parts[0]));
            File.Copy(marker,Path.Combine(dir,Parts[1]));
            var lines=File.ReadAllLines(marker);
            string digest=Hash(candidate);
            Require(digest==expectedDigest);
            lines[Array.FindIndex(lines,l=>l.StartsWith("Vitra.exe|"))]="Vitra.exe|"+
                string.Join("-",Enumerable.Range(0,32).Select(i=>digest.Substring(i*2,2)));
            File.WriteAllLines(Path.Combine(dir,Parts[3]),lines);
            Seal(Path.Combine(dir,"receipt"),string.Join("\n",Parts.Select(p=>Hash(Path.Combine(dir,p))))+
                "\n"+Schema()+"\n"+Contract(version)+"\n"+(restore?"restore":"update")+"\n"+Hash(helper));
            Require(Validate(id,true)[2]==expectedDigest);
            return id;
        }
        string[] Validate(string id,bool applying)
        {
            string dir=Stage(id);
            string[] values=Open(Path.Combine(dir,"receipt")).Split('\n');
            Require(values.Length==8 && values[4]==Schema());
            for(int i=0;i<(applying?4:2);i++)
            {
                string path=Path.Combine(dir,Parts[i]);Local(path);Require(Hash(path)==values[i]);
            }
            VersionOf(Path.Combine(dir,Parts[0]));
            if(applying)
            {
                Local(helper);
                Require(Hash(helper)==values[7]);
                Require(values[5]==Contract(VersionOf(Path.Combine(dir,Parts[2]))));
                Require(Hash(Exe)==values[0] && Hash(marker)==values[1]);
            }
            return values;
        }
        internal string Previous()
        {
            string id=Open(Path.Combine(State,"backup"));
            var values=Validate(id,false);
            Require(values[6]=="update" && values[2]==Hash(Exe) && values[3]==Hash(marker) &&
                values[5]==Contract(VersionOf(Exe)));
            return Path.Combine(Stage(id),Parts[0]);
        }
        internal bool CanRestore()
        {
            try{return !Pending && File.Exists(Path.Combine(State,"backup")) && File.Exists(Previous());}
            catch(Exception){return false;}
        }
        internal string PrepareRestore()
        {
            CheckInstall();
            string source=Previous();
            Space(new FileInfo(source).Length*2);
            string dir=NewStage();
            File.Copy(source,Path.Combine(dir,Parts[2]));
            return Prepare(dir,true,Hash(Previous()));
        }
        internal void Start(string id)
        {
            Validate(id,true);
            Run(helper,"--apply "+id+" "+Process.GetCurrentProcess().Id);
        }
        internal void ResumePending()
        {
            // The manifest can be between versions after an interruption. Use the
            // protected receipt from before the swap to authenticate the helper.
            Local(Root);Local(State);Local(helper);
            string id=Open(Path.Combine(State,"pending"));
            string[] receipt=Open(Path.Combine(Stage(id),"receipt")).Split('\n');
            Require(receipt.Length==8 && Hash(helper)==receipt[7]);
            Run(helper,"");
        }
        Process Run(string file,string args)
        {
            return Process.Start(new ProcessStartInfo(file,args){UseShellExecute=false,WorkingDirectory=Root});
        }
        internal void Recover(string reason)
        {
            string pending=Path.Combine(State,"pending");
            if(!Pending)return;
            string id=Open(pending);
            var values=Validate(id,false);
            string dir=Stage(id);
            Log("Recuperação "+id+" "+reason);
            foreach(string file in new[]{Exe,marker})
            {
                int i=file==Exe?0:1;
                if(File.Exists(file))
                {
                    string hash=Hash(file);
                    if(hash==values[i])continue;
                    if(hash!=values[i+2])File.Copy(file,Path.Combine(dir,Guid.NewGuid().ToString("N")+".damaged"));
                }
                Atomic(file,File.ReadAllBytes(Path.Combine(dir,Parts[i])));
                Require(Hash(file)==values[i]);
            }
            Seal(Path.Combine(State,"blocked"),values[5]);
            File.Delete(pending);
            Log("Versão anterior restaurada.");
        }
        internal bool Blocked(Version version)
        {
            string file=Path.Combine(State,"blocked");
            return File.Exists(file) && Open(file)==Contract(version);
        }
        internal void Apply(string id,Action afterSwap,Func<bool> health)
        {
            CheckInstall();
            string dir=Stage(id);
            var values=Validate(id,true);
            Space(new FileInfo(Path.Combine(dir,Parts[2])).Length);
            string pending=Path.Combine(State,"pending");
            Log("Iniciando "+id+" "+values[6]+" "+values[5]);
            Seal(pending,id);
            Atomic(Exe,File.ReadAllBytes(Path.Combine(dir,Parts[2])));
            if(afterSwap!=null)afterSwap();
            Atomic(marker,File.ReadAllBytes(Path.Combine(dir,Parts[3])));
            Require(Hash(Exe)==values[2] && Hash(marker)==values[3]);
            if(!health())throw new IOException("A nova versão não confirmou a inicialização.");
            Require(Schema()==values[4]);
            if(values[6]=="restore")Seal(Path.Combine(State,"blocked"),Contract(VersionOf(Path.Combine(dir,Parts[0]))));
            else Seal(Path.Combine(State,"backup"),id);
            File.Delete(pending);
            Log("Concluído "+id);
            try
            {
                using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\SoundFlow",true))
                    if(key!=null && string.Equals(key.GetValue("InstallLocation") as string,Root,StringComparison.OrdinalIgnoreCase))
                        key.SetValue("DisplayVersion",VersionOf(Exe).ToString());
            }catch(Exception ex){Log(ex.GetType().Name);}
        }
    }
}
