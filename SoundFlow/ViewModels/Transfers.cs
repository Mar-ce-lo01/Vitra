using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace SoundFlow
{
    public sealed partial class Shell
    {
        string link = "", previewTitle, toolState;
        bool playlist, inspecting, busyTools, running;
        CancellationTokenSource inspection, installation;
        public string Link
        {
            get { return link; }
            set
            {
                if (!Change(ref link,value)) return;
                if (value != null && (value.IndexOf("list=",StringComparison.OrdinalIgnoreCase) >= 0 || value.IndexOf("/playlist",StringComparison.OrdinalIgnoreCase) >= 0 || value.Contains("/sets/"))) Playlist = true;
            }
        }
        public bool Playlist { get { return playlist; } set { if (Change(ref playlist,value)) Notify("Single"); } }
        public bool Single { get { return !Playlist; } set { if (value) Playlist = false; } }
        public bool Inspecting { get { return inspecting; } private set { Change(ref inspecting,value); Notify("InspectText"); Notify("Busy"); } }
        public string InspectText { get { return Inspecting ? "Cancelar" : "Baixar"; } }
        public string ToolState { get { return toolState; } private set { Change(ref toolState,value); } }
        public bool BusyTools { get { return busyTools; } private set { Change(ref busyTools,value); Notify("Busy"); } }
        public bool Busy { get { return Inspecting || running || BusyTools; } }
        public List<Entry> Entries { get; private set; }
        public ObservableCollection<Job> Jobs { get; private set; }
        public string PreviewTitle { get { return previewTitle; } private set { Change(ref previewTitle,value); } }
        public string SelectedLabel { get { return Entries.Count(x => x.Selected) + " de " + Entries.Count + (Entries.Count == 1 ? " item" : " itens"); } }
        public bool HasJobs { get { return Jobs.Count != 0; } }
        public ICommand Paste { get; private set; }
        public ICommand Inspect { get; private set; }
        public ICommand SelectAll { get; private set; }
        public ICommand Confirm { get; private set; }
        public ICommand Cancel { get; private set; }
        public ICommand Retry { get; private set; }
        public ICommand ClearFinished { get; private set; }
        public ICommand Detect { get; private set; }
        public ICommand Install { get; private set; }
        public ICommand CancelInstall { get; private set; }
        public ICommand PauseJob { get; private set; }
        public ICommand ResumeJob { get; private set; }
        public List<Job> LatestJobs {get{return Jobs.Reverse().Take(3).ToList();}}
        public List<Job> SortedJobs {get{return Jobs.Reverse().ToList();}}
        public ICommand CancelAll { get; private set; }
        public Task Pending { get; private set; }

        void SetupDownloads()
        {
            Jobs = new ObservableCollection<Job>(db.RestoreJobs());
            Entries = new List<Entry>();
            Pending = Task.FromResult(0);
            Jobs.CollectionChanged += (s,e) => { Notify("HasJobs"); Notify("LatestJobs"); Notify("SortedJobs"); };
            Paste = Do(p => { if (Clipboard.ContainsText()) Link = Clipboard.GetText().Trim(); else Message("Copie um link para a área de transferência.",true); });
            Inspect = new Command(p => InspectAsync(),Error, () => !BusyTools);
            SelectAll = Do(p => {
                foreach (var entry in Entries) { entry.PropertyChanged -= SelectionChanged; entry.Selected = (string)p == "todas"; entry.PropertyChanged += SelectionChanged; }
                Notify("SelectedLabel");
            });
            Confirm = Do(p => AddJobs());
            Cancel = Do(p => StopJob((Job)p));
            CancelAll = Do(p => { foreach (var job in Jobs.Where(x => x.Active).ToList()) StopJob(job); }, () => Jobs.Any(j => j.Active));
            Retry = Do(p=>Resume((Job)p),()=>!BusyTools);
            ResumeJob = Do(p=>Resume((Job)p),()=>!BusyTools);
            PauseJob = Do(p=>Pause((Job)p));
            ClearFinished = Do(p => {
                foreach (var job in Jobs.Where(j => !j.CanCancel).ToList()) { db.ForgetJob(job); Downloads.CleanStage(job); Jobs.Remove(job); job.Stop.Dispose(); }
            },() => Jobs.Any(j => !j.CanCancel));
            Detect = new Command(async p =>
            {
                Tools.Detect();
                ToolState = Tools.Ready ? "Ferramentas encontradas." : "Instale os componentes ausentes para baixar e converter.";
                await Task.WhenAll(Rescan(),ScanVideos(),ReadVersions());
            }, Error, () => !Busy);
            Install = new Command(async p =>
            {
                bool yt = (string)p == "yt";
                string prompt = yt ? "Baixar a versão estável do yt-dlp pelo GitHub oficial?" : "Baixar o pacote FFmpeg Essentials do Gyan.dev, indicado pelo projeto FFmpeg?";
                if (MessageBox.Show(prompt + "\n\nO Vitra verificará o SHA-256 e instalará uma cópia privada, sem alterar o PATH.",
                    "Ferramentas do Vitra",MessageBoxButton.OKCancel,MessageBoxImage.Information) != MessageBoxResult.OK) return;
                BusyTools = true; installation = CancellationTokenSource.CreateLinkedTokenSource(life.Token);
                ToolState = "Conectando…";
                try
                {
                    await Tools.Install(yt,new Progress<string>(s => { if (BusyTools) ToolState = s; }),installation.Token);
                    Tools.Detect(); ToolState = "Instalação verificada e concluída.";
                    await Task.WhenAll(Rescan(),ScanVideos(),ReadVersions());
                }
                catch (OperationCanceledException) { ToolState = "Instalação cancelada."; }
                catch (Exception ex) { ToolState = "Falha na instalação. Verifique a conexão e tente de novo."; Error(ex); }
                finally { BusyTools = false; installation.Dispose(); installation = null; CommandManager.InvalidateRequerySuggested(); }
            }, Error, () => !Busy);
            CancelInstall = Do(p => { if (installation != null) installation.Cancel(); });
        }
        void StopJob(Job job)
        {
            if (!job.CanCancel) return;
            job.PauseRequested=false;
            if(job.State=="Na fila" || job.Resumable)
            {
                job.State="Cancelado"; job.Info=""; Downloads.CleanStage(job); db.SaveJob(job);
            }
            else {job.Info="Cancelando…";job.Stop.Cancel();}
        }
        void Pause(Job job)
        {
            if(!job.Active)return;
            job.PauseRequested=true;
            if(job.State=="Na fila"){job.State="Pausado";db.SaveJob(job);}
            else {job.Info="Pausando…";job.Stop.Cancel();}
        }
        void Resume(Job job)
        {
            if(!(job.Retryable || job.Resumable) || Jobs.Any(j=>j.Active && j.Id==job.Id))return;
            job.Stop.Dispose(); job.Stop=new CancellationTokenSource();job.PauseRequested=false;
            job.State="Na fila";job.Info="";job.Progress=-1;job.SpeedLimit=SpeedLimit;
            db.SaveJob(job); BeginPump();
        }
        void SuspendJobs()
        {
            foreach(var job in Jobs.Where(j=>j.Active).ToList())
            {
                job.PauseRequested=true;job.Stop.Cancel();job.State="Pausado";db.SaveJob(job);
            }
        }
        async void FetchPreview(Entry item)
        {
            try{await Downloads.FetchArt(item,life.Token);}catch(OperationCanceledException){}
        }
        void SelectionChanged(object s, System.ComponentModel.PropertyChangedEventArgs e) { if(e.PropertyName=="Selected")Notify("SelectedLabel"); }
        public async Task InspectAsync()
        {
            if (Inspecting) { inspection.Cancel(); return; }
            if(!ValidateFolder(IsVideo,Destination))return;
            string url = Paths.Url(Link);
            if (!Tools.Ready) { Page = "Configurações"; Message("Instale as ferramentas ausentes antes de baixar.",true); return; }
            inspection = CancellationTokenSource.CreateLinkedTokenSource(life.Token);
            Inspecting = true;
            Notice = "";
            try
            {
                var entries = await downloads.Inspect(url, Playlist, inspection.Token);
                inspection.Token.ThrowIfCancellationRequested();
                if (url != Paths.Url(Link)) { Message("O link mudou. Consulte o novo endereço antes de baixar."); return; }
                Entries = entries;
                foreach (var entry in Entries) entry.PropertyChanged += SelectionChanged;
                foreach (var entry in Entries.Take(60)) FetchPreview(entry);
                PreviewTitle = string.IsNullOrEmpty(entries[0].Playlist) ? (IsVideo?"Conferir vídeo":"Conferir música") : entries[0].Playlist;
                Notify("Entries"); Notify("SelectedLabel"); Overlay = "Prévia"; UpdateChoices();
                CommandManager.InvalidateRequerySuggested();
            }
            catch (OperationCanceledException) { Message("Consulta cancelada."); }
            catch (Exception ex)
            {
                if(!Mp3)throw;
                throw Mp3Failure("Consulta (yt-dlp)",ex);
            }
            finally { Inspecting = false; inspection.Dispose(); inspection = null; CommandManager.InvalidateRequerySuggested(); }
        }

        public void AddJobs()
        {
            if (!Entries.Any(e => e.Selected)) { Message("Selecione pelo menos um item.",true); return; }
            if(!ValidateFolder(IsVideo,Destination))return;
            int count = 0;
            var ids = new HashSet<string>(Jobs.Where(j => j.Active).Select(j => j.Id));
            foreach (var e in Entries.Where(e => e.Selected))
            {
                var job = new Job { Source=e, Format=Format, Rate=Rate, Height=height, SpeedLimit=SpeedLimit, Rename=Duplicates==DuplicateModes[1],
                    Folder = string.IsNullOrEmpty(e.Playlist) ? Destination : Path.Combine(Destination,Paths.Clean(e.Playlist,65)) };
                if (!ids.Add(job.Id)) continue;
                db.SaveJob(job); Jobs.Add(job); count++;
            }
            Overlay = ""; Page = "Downloads"; Link = ""; Playlist = false;
            if(!Remember){rate=defaultRate;height=defaultHeight;}
            UpdateChoices();
            if (count == 0) Message("Os itens selecionados já estão na fila.");
            BeginPump();
        }
        TaskCompletionSource<bool> wake;
        void WakePump() { var w=wake; if(w!=null){wake=null;w.TrySetResult(true);} }
        void BeginPump() { if(!running)Pending=Pump();else WakePump(); }
        static IOException Mp3Failure(string step, Exception ex)
        {
            var exit=ex.Data["ExitCode"];
            string code=exit is int ? "saída "+(int)exit : ex.GetType().Name+" 0x"+ex.HResult.ToString("X8");
            return new IOException("MP3 · "+step+" · "+FriendlyError(ex,true)+" ("+code+")");
        }
        async Task ProcessJob(Job job)
        {
            job.DownloadStep="Fila";
            job.State="Analisando"; job.Info="Consultando a fonte…";
            try
            {
                job.DownloadStep="Pasta de destino";
                var parent=string.IsNullOrEmpty(job.Source.Playlist)?job.Folder:Path.GetDirectoryName(job.Folder);
                if(!ValidateFolder(job.Video,parent,job) ||
                    (parent!=job.Folder && Directory.Exists(job.Folder) && !ValidateFolder(job.Video,job.Folder,job)))
                    throw new IOException(Notice);
                if(string.IsNullOrEmpty(job.Source.Art))FetchPreview(job.Source);
                var progress = new Progress<Action>(change => { if (job.Active && !job.Stop.IsCancellationRequested) change(); });
                string state=await downloads.Download(job,progress);
                if(life.IsCancellationRequested)return;
                job.DownloadStep="Registro local";
                job.State=state;
                if(job.Video && job.Playable) ScheduleVideoScan();
                job.Info=job.Fallback.Length>0 ? job.Fallback : (state=="Concluído" ? "" : job.Output);
                if(state=="Concluído")
                {
                    db.Record(job.Video?"Vídeo baixado":"Baixada",job.Source.Title,job.Output);
                    if(!job.Video && !string.IsNullOrWhiteSpace(job.Source.Playlist))db.Include(job.Source.Playlist,job.Output);
                    if(Notifications && Completed!=null)Completed(job.Source.Title);
                }
            }
            catch(OperationCanceledException)
            {
                job.State=job.PauseRequested?"Pausado":"Cancelado";
                job.Info=job.PauseRequested?"O servidor pode exigir que a transferência recomece.":"";
            }
            catch(Exception ex)
            {
                var failure=job.Format=="MP3" ? Mp3Failure(job.DownloadStep,ex) : ex;
                Paths.Log(failure);job.State="Erro";job.Info=FriendlyError(failure);
                if(!life.IsCancellationRequested)db.Record("Falha no download",job.Source.Title,"");
            }
            if(life.IsCancellationRequested)return;
            db.SaveJob(job);RefreshHistory();CommandManager.InvalidateRequerySuggested();
        }
        async Task Pump()
        {
            running=true;Notify("Busy");
            var workers=new List<Task>();
            bool video=false;
            try
            {
                while(!life.IsCancellationRequested)
                {
                    while(workers.Count<Parallel)
                    {
                        var next=Jobs.FirstOrDefault(j=>j.State=="Na fila");
                        if(next==null)break;
                        video|=next.Video;
                        workers.Add(ProcessJob(next));
                    }
                    if(workers.Count==0)break;
                    wake=new TaskCompletionSource<bool>();
                    var done=await Task.WhenAny(workers.Concat(new Task[]{wake.Task}));
                    if(workers.Remove(done))await done;
                }
            }
            catch(Exception ex){Error(ex);}
            finally{wake=null;running=false;Notify("Busy");CommandManager.InvalidateRequerySuggested();}
            if(!life.IsCancellationRequested)
            {
                if(video)await Task.WhenAll(Rescan(),ScanVideos());else await Rescan();
            }
        }
    }
}
