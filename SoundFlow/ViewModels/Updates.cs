using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace SoundFlow
{
    public sealed partial class Shell
    {
        internal Recovery recovery=new Recovery(AppDomain.CurrentDomain.BaseDirectory);
        readonly DispatcherTimer updateTimer=new DispatcherTimer{Interval=TimeSpan.FromHours(6)};
        Release latest;
        bool automatic,updating;
        int? percent;
        string updateText="Consulte as versões estáveis do Vitra.";
        public string InstalledVersion {get{return typeof(Shell).Assembly.GetName().Version.ToString(3);}}
        public string LatestVersion {get{return latest==null?"Não consultada":latest.Version.ToString();}}
        public string ReleaseNotes {get{return latest==null?"":latest.Notes;}}
        public bool HasNews {get{return !string.IsNullOrWhiteSpace(ReleaseNotes);}}
        public string UpdateText {get{return updateText;}private set{Change(ref updateText,value);}}
        public bool Updating {get{return updating;}private set{Change(ref updating,value);CommandManager.InvalidateRequerySuggested();}}
        public bool Measuring {get{return !percent.HasValue;}}
        public int UpdateProgress {get{return percent.GetValueOrDefault();}}
        public bool Available {get{return latest!=null && latest.Version>new Version(InstalledVersion) && latest.Compatible && recovery.Installed;}}
        public bool RestoreAvailable {get;private set;}
        public bool Automatic
        {
            get{return automatic;}
            set
            {
                if(!Change(ref automatic,value))return;
                db.Set("automaticUpdates",value?1:0);
                if(value && !Updating)CheckVitra.Execute(true);
            }
        }
        public ICommand CheckVitra {get;private set;}
        public ICommand InstallVitra {get;private set;}
        public ICommand RestoreVitra {get;private set;}
        public ICommand ReleaseHistory {get;private set;}
        internal Action CloseForUpdate;
        internal Action<string> StartRecovery;
        internal Func<ReleaseClient> Connect=()=>new ReleaseClient();
        internal Func<string,bool> ConfirmUpdate=text=>MessageBox.Show(text,"Vitra",MessageBoxButton.YesNo,
            MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
        internal bool InUse {get{return Busy || Playing || Opening || Cinema.Active || HasOverlay ||
            scan!=null || videoScan!=null || Jobs.Any(j=>j.Active);}}

        void SetupUpdates()
        {
            automatic=db.Get("automaticUpdates","0")=="1";
            StartRecovery=id=>recovery.Start(id);
            CheckVitra=new Command(p=>Update(true,p is bool && (bool)p,false),Error,()=>!Updating);
            InstallVitra=new Command(p=>Update(false,false,false),Error,()=>!Updating && Available);
            RestoreVitra=new Command(p=>Update(false,false,true),Error,()=>!Updating && RestoreAvailable);
            ReleaseHistory=Do(p=>Process.Start(new ProcessStartInfo(Release.History){UseShellExecute=true}));
            updateTimer.Tick+=(s,e)=>{if(Automatic && !Updating)CheckVitra.Execute(true);};
        }
        internal async Task StartUpdates(bool restarted)
        {
            RestoreAvailable=await Task.Run(()=>recovery.CanRestore());
            if(life.IsCancellationRequested)return;
            Notify("RestoreAvailable");CommandManager.InvalidateRequerySuggested();
            updateTimer.Start();
            if(Automatic && !restarted)CheckVitra.Execute(true);
        }
        void Report(int? value,string text)
        {
            percent=value;Notify("UpdateProgress");Notify("Measuring");
            UpdateText=text+(value.HasValue?" · "+value+"%":"");
        }
        internal async Task Update(bool check,bool auto,bool restore)
        {
            if(Updating || (auto && !Automatic))return;
            Updating=true;
            try
            {
                string id;
                using(var client=Connect())
                using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(life.Token))
                {
                    timeout.CancelAfter(TimeSpan.FromMinutes(5));
                    if(check)
                    {
                        Report(null,"Consultando o GitHub…");
                        latest=null;
                        try{latest=await client.Check(timeout.Token);}
                        finally{foreach(var name in new[]{"LatestVersion","ReleaseNotes","HasNews","Available"})Notify(name);}
                        if(latest.Version<=new Version(InstalledVersion)){UpdateText="O Vitra está atualizado.";return;}
                        if(!Available){UpdateText="Versão disponível sem pacote compatível. Consulte o histórico de versões.";return;}
                        UpdateText="Vitra "+LatestVersion+" disponível.";
                        if(!auto || !Automatic)return;
                        if(recovery.Blocked(latest.Version)){UpdateText="Atualização automática suspensa para esta versão após restauração.";return;}
                    }
                    if(!restore && !Available)return;
                    if(!auto && !ConfirmUpdate((restore?"Restaurar a versão anterior":"Baixar e instalar o Vitra "+LatestVersion)+
                        "? O Vitra será reiniciado quando os downloads e a reprodução terminarem."))return;
                    if(!Tools.Ready)throw new IOException("Verifique as ferramentas de mídia antes de atualizar.");
                    if(restore)
                    {
                        Report(null,"Verificando a cópia anterior e preparando a restauração…");
                        id=await Task.Run(()=>recovery.PrepareRestore(),life.Token);
                    }
                    else
                    {
                        Report(null,"Verificando instalação e espaço disponível…");
                        var progress=new Progress<double>(value=>{
                            if(!Updating)return;
                            if(value>=100)Report(null,"Conferindo SHA-256 e preparando a cópia de recuperação…");
                            else Report((int)value,"Baixando o Vitra");
                        });
                        id=await Task.Run(()=>client.Download(latest,recovery,((IProgress<double>)progress).Report,timeout.Token),timeout.Token);
                    }
                }
                Report(null,"Aguardando downloads, reprodução e janelas abertas. Feche o player de vídeo para continuar.");
                while(InUse && (!auto || Automatic))await Task.Delay(500,life.Token);
                life.Token.ThrowIfCancellationRequested();
                if(auto && !Automatic){UpdateText="Instalação automática cancelada.";return;}
                if(CloseForUpdate==null)throw new IOException("A janela do Vitra está indisponível.");
                Report(null,"Reiniciando o Vitra…");
                SaveSession();
                StartRecovery(id);
                CloseForUpdate();
            }
            catch(Exception ex)
            {
                if(life.IsCancellationRequested)return;
                Paths.Log(ex);
                UpdateText=ex is IOException || ex is InvalidDataException?ex.Message:
                    "Não foi possível concluir a atualização. Confira a conexão e tente novamente.";
            }
            finally{Updating=false;}
        }

        // Local, one-use handoff. URLs and media paths are protected for the Windows user.
        internal sealed class UpdateSession
        {
            public string Page,Link,Current;
            public string[] Queue;
            public double Position;
            public bool Playlist,Shuffle;
            public int Repeat;
        }
        double resumeAt;
        internal void SaveSession()
        {
            var data=new UpdateSession{Page=Page,Link=Link,Playlist=Playlist,Shuffle=Shuffle,Repeat=repeat,
                Current=Current==null?null:Current.FileName,Position=Position,Queue=Queue.Select(t=>t.FileName).ToArray()};
            var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(data));
            db.Set("updateSession",Convert.ToBase64String(ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser)));
        }
        internal void RestoreSession()
        {
            string saved=db.Get("updateSession","");
            if(saved=="")return;
            var bytes=ProtectedData.Unprotect(Convert.FromBase64String(saved),null,DataProtectionScope.CurrentUser);
            var data=new JavaScriptSerializer().Deserialize<UpdateSession>(Encoding.UTF8.GetString(bytes));
            Page=data.Page;Link=data.Link;Playlist=data.Playlist;Shuffle=data.Shuffle;repeat=data.Repeat;
            Notify("RepeatIcon");Notify("Repeating");Notify("RepeatHint");
            foreach(var path in data.Queue.Where(File.Exists))Queue.Add(Resolve(path));
            Current=Queue.FirstOrDefault(t=>t.FileName==data.Current);
            if(Current!=null)
            {
                cursor=Queue.IndexOf(Current);Duration=Current.Seconds;resumeAt=position=data.Position;
                Notify("Position");Notify("Elapsed");
            }
        }
    }
}
