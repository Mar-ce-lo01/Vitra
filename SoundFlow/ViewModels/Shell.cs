using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using System.Diagnostics;

namespace SoundFlow
{
    public sealed partial class Shell : Observable, IDisposable
    {
        readonly Store db;
        readonly ILibrary library;
        readonly IDownloads downloads;
        readonly DispatcherTimer hide = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        readonly CancellationTokenSource life = new CancellationTokenSource();
        CancellationTokenSource scan;
        FileSystemWatcher watcher;
        readonly DispatcherTimer pendingRefresh = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1250) };
        Dictionary<string, Track> all = new Dictionary<string, Track>(StringComparer.OrdinalIgnoreCase);
        public Tools Tools { get; private set; }
        public string[] Formats { get; private set; }
        public int[] Rates { get; private set; }
        public string[] Orders { get; private set; }
        public string[] Filters { get; private set; }
        public List<Track> Recent { get; private set; }
        public List<Track> Filtered { get; private set; }
        public List<Track> MixTracks { get; private set; }
        public List<Mix> Mixes { get; private set; }
        public List<EventItem> History { get; private set; }
        public bool HasHistory { get { return History.Count != 0; } }
        public bool HasTracks { get { return Filtered.Count != 0; } }
        public bool HasRecent { get { return Recent.Count != 0; } }
        public bool HasMix { get { return selectedMix != null; } }
        public bool HasMixTracks { get { return MixTracks.Count != 0; } }
        public bool HasNotice { get { return !string.IsNullOrEmpty(notice); } }
        public bool HasOverlay { get { return Overlay != ""; } }
        public bool IsError { get; private set; }
        public string DataPath { get { return Paths.Root; } }
        string page = "Início", overlay = "", notice, folder, search = "", order, filter, format, scanLabel = "", newName = "";
        int rate;
        bool favorites;
        Mix selectedMix;
        public string Page { get { return page; } set { if (Change(ref page,value)) { if(value=="Vídeos" && Videos.Count==0) RefreshVideos.Execute(null); Overlay = ""; Notice = ""; CommandManager.InvalidateRequerySuggested(); } } }
        public string Overlay
        {
            get { return overlay; }
            set
            {
                bool preview = overlay == "Prévia";
                if(!Change(ref overlay,value))return;
                Notify("HasOverlay");
                if(preview)UpdateChoices();
            }
        }
        public string Notice { get { return notice; } private set { Change(ref notice,value); Notify("HasNotice"); } }
        public string Folder { get { return folder; } private set { if (Change(ref folder,value)) {db.Set("folder",value); DestinationChanged();} } }
        public string Format { get { return format; } set { if (Formats.Contains(value) && Change(ref format,value)) { db.Set("format",value); FormatChanged(); } } }
        public bool Mp3 { get { return Format == "MP3"; } }
        public int Rate { get { return rate; } set { if (Rates.Contains(value) && Change(ref rate,value)) { if(Remember)db.Set("rate",value); Notify("Quality"); } } }
        public string Search { get { return search; } set { if (Change(ref search,value)) ApplyFilter(); } }
        public string Order { get { return order; } set { if (Change(ref order,value)) ApplyFilter(); } }
        public string Filter { get { return filter; } set { if (Change(ref filter,value)) ApplyFilter(); } }
        public bool Favorites { get { return favorites; } set { if (Change(ref favorites,value)) ApplyFilter(); } }
        public string ScanLabel { get { return scanLabel; } set { Change(ref scanLabel,value); } }
        public string CountLabel { get { return Filtered.Count == 1 ? "1 faixa" : Filtered.Count + " faixas"; } }
        public Mix SelectedMix { get { return selectedMix; } set { if (Change(ref selectedMix,value)) FetchMix(); } }
        public string NewName { get { return newName; } set { Change(ref newName,value); } }
        public Track ToAdd { get; private set; }
        public string MixHint { get; private set; }

        public ICommand Go { get; private set; }
        public ICommand CloseOverlay { get; private set; }
        public ICommand Dismiss { get; private set; }
        public ICommand PickFolder { get; private set; }
        public ICommand Explore { get; private set; }
        public ICommand Refresh { get; private set; }
        public ICommand Heart { get; private set; }
        public ICommand PlayHistory { get; private set; }
        public ICommand CreateMix { get; private set; }
        public ICommand RemoveMix { get; private set; }
        public ICommand ChooseMix { get; private set; }
        public ICommand Include { get; private set; }
        public ICommand Exclude { get; private set; }
        public ICommand TrackActions { get; private set; }
        public ICommand ShowQueue { get; private set; }
        public ICommand Reveal { get; private set; }
        public ICommand ResetFilters { get; private set; }

        Command Do(Action<object> action, Func<bool> enabled = null)
        {
            return new Command(p => { action(p); return Task.FromResult(0); },Error,enabled);
        }
        public Shell(Store db, Tools tools, ILibrary library, IDownloads downloads, IPlayer player)
        {
            this.db = db; Tools = tools; this.library = library; this.downloads = downloads;
            Formats = new[] { "MP3","M4A","WAV","FLAC","OPUS","MP4" };
            Rates = new[] { 128,192,256,320,0 };
            Orders = new[] { "Mais recentes","Título","Artista","Álbum","Duração","Tamanho" };
            Filters = new[] { "Todos os formatos","MP3","M4A","WAV","FLAC","OPUS","OGG","AAC","WMA","AIF","AIFF" };
            order = Orders[0]; filter = Filters[0];
            folder = db.Get("folder",Paths.DefaultMusic());
            format = db.Get("format","MP3");
            if (!Formats.Contains(format)) format = "MP3";
            rate = (int)Display.Number(db.Get("rate","320"));
            if (!Rates.Contains(rate)) rate = 320;
            Filtered = new List<Track>(); Recent = new List<Track>(); MixTracks = new List<Track>();
            hide.Tick += (s,e) => { Notice = ""; hide.Stop(); };
            pendingRefresh.Tick += async (s,e) =>
            {
                if (running || scan != null) return;
                pendingRefresh.Stop();
                await Rescan();
            };
            SetupPreferences();
            SetupPlayer(player);
            SetupVideos();
            SetupDownloads();
            SetupUpdates();
            Go = Do(p => Page = (string)p);
            CloseOverlay = Do(p => Overlay = "",()=>Overlay!="Guia");
            Dismiss = Do(p => Notice = "");
            ShowQueue = Do(p => Overlay = "Fila");
            Refresh = new Command(p => Rescan(),Error);
            ResetFilters = Do(p => { Search = ""; Filter = Filters[0]; Favorites = false; });
            Explore = Do(p => {
                var path = p as string ?? Folder;
                if (!Directory.Exists(path)) throw new DirectoryNotFoundException("Pasta não encontrada.");
                Process.Start(new ProcessStartInfo("explorer.exe",Processes.Quote(path)) { UseShellExecute = false });
            });
            Reveal = Do(p => {
                string path = ((Track)p).FileName;
                if (!File.Exists(path)) throw new FileNotFoundException("Arquivo não encontrado.");
                Process.Start(new ProcessStartInfo("explorer.exe","/select," + Processes.Quote(path)) { UseShellExecute = false });
                Overlay = "";
            });
            Heart = Do(p =>
            {
                var track = p as Track ?? Current;
                if (track == null) return;
                track.Favorite = !track.Favorite;
                if (Overlay == "Opções") { Overlay = ""; Message(track.Favorite ? "Adicionada às favoritas." : "Removida das favoritas."); }
                db.Favorite(track);
                foreach (var t in all.Values.Concat(Queue).Concat(MixTracks).Where(t => string.Equals(t.FileName,track.FileName,StringComparison.OrdinalIgnoreCase))) t.Favorite = track.Favorite;
                ApplyFilter();
            }, () => true);
            PlayHistory = new Command(p => OpenMedia(((EventItem)p).FileName),Error);
            CreateMix = Do(p =>
            {
                string name = NewName.Trim();
                if (name.Length == 0) throw new ArgumentException("Dê um nome à playlist.");
                db.Create(name); NewName = "";
                if (Overlay == "Adicionar") AddTrack(name); else RefreshMixes(name);
            });
            RemoveMix = Do(p =>
            {
                if (MessageBox.Show("Remover a playlist “" + SelectedMix.Name + "”? Os arquivos de áudio serão mantidos.",
                    "Vitra",MessageBoxButton.YesNo,MessageBoxImage.Question) == MessageBoxResult.Yes)
                { db.DeleteMix(SelectedMix.Name); RefreshMixes(); }
            }, () => HasMix);
            Exclude = Do(p => { db.Exclude(SelectedMix.Name,((Track)p).FileName); RefreshMixes(SelectedMix.Name); Overlay = ""; });
            TrackActions = Do(p => { ToAdd = (Track)p; Notify("ToAdd"); Overlay = "Opções"; });
            ChooseMix = Do(p => { ToAdd = (Track)p; Notify("ToAdd"); NewName = ""; Overlay = "Adicionar"; });
            Include = Do(p => AddTrack(((Mix)p).Name));
            RefreshMixes();
            RefreshHistory();
        }
        public async Task SwitchFolder(string path)
        {
            if (!Directory.Exists(path)) throw new DirectoryNotFoundException("Pasta não encontrada.");
            Folder = Path.GetFullPath(path);
            ResetFilters.Execute(null);
            await Rescan();
        }

        void AddTrack(string name)
        {
            db.Include(name,ToAdd.FileName);
            RefreshMixes(name);
            Overlay = ""; Message("Faixa incluída em “" + name + "”.");
        }
        void RefreshMixes(string name = null)
        {
            string previous = name ?? (SelectedMix == null ? "" : SelectedMix.Name);
            Mixes = db.Mixes(); Notify("Mixes");
            SelectedMix = Mixes.FirstOrDefault(m => string.Equals(m.Name,previous,StringComparison.OrdinalIgnoreCase)) ?? Mixes.FirstOrDefault();
            if (SelectedMix == null) FetchMix();
        }
        void FetchMix()
        {
            var paths = HasMix ? db.Members(SelectedMix.Name) : new List<string>();
            var cache = paths.Any(p => !all.ContainsKey(p)) ? db.Cached() : all;
            MixTracks = paths.Where(p => cache.ContainsKey(p) && File.Exists(p)).Select(p => all.ContainsKey(p) ? all[p] : cache[p]).ToList();
            MixHint = !HasMix ? "Crie sua primeira playlist acima." : (paths.Count > MixTracks.Count
                ? (paths.Count - MixTracks.Count) + " faixa(s) fora da biblioteca ou indisponíveis."
                : (paths.Count == 0 ? "Na biblioteca, use o botão + para adicionar faixas." : ""));
            Notify("MixHint"); Notify("MixTracks"); Notify("HasMix"); Notify("HasMixTracks");
            CommandManager.InvalidateRequerySuggested();
        }
        void RefreshHistory()
        {
            History = db.History(); Notify("History"); Notify("HasHistory");
            var recent = History.Select(h => h.FileName).Where(p => p != null && all.ContainsKey(p)).Select(p => all[p]);
            Recent = recent.Concat(all.Values.OrderByDescending(t => t.Added)).Distinct().Take(3).ToList();
            Notify("Recent"); Notify("HasRecent");
        }
        void ObserveFolder()
        {
            if (watcher != null && watcher.Path == Folder && Directory.Exists(Folder)) return;
            if (watcher != null) { watcher.Dispose(); watcher = null; }
            if (!Directory.Exists(Folder)) return;
            try
            {
                watcher = new FileSystemWatcher(Folder) {
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.DirectoryName,
                    IncludeSubdirectories = true
                };
                watcher.Created += FileChanged; watcher.Deleted += FileChanged;
                watcher.Changed += FileChanged; watcher.Renamed += FileChanged;
                watcher.EnableRaisingEvents = true;
            }
            catch (Exception ex) { Paths.Log(ex); if (watcher != null) watcher.Dispose(); watcher = null; }
        }
        void FileChanged(object sender,FileSystemEventArgs e)
        {
            if (e.FullPath.StartsWith(Paths.Root + Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)
                || e.FullPath.IndexOf(@"\.soundflow-",StringComparison.OrdinalIgnoreCase) >= 0) return;
            var rename = e as RenamedEventArgs;
            if (!Library.Supported(e.FullPath) && (rename == null || !Library.Supported(rename.OldFullPath))
                && (e.ChangeType == WatcherChangeTypes.Changed || Path.HasExtension(e.FullPath))) return;
            pendingRefresh.Dispatcher.BeginInvoke(new Action(() => {
                if (life.IsCancellationRequested || sender != watcher || running) return;
                pendingRefresh.Stop(); pendingRefresh.Start();
            }));
        }
        public async Task Rescan()
        {
            if (life.IsCancellationRequested || string.IsNullOrEmpty(Folder)) return;
            if (scan != null) scan.Cancel();
            var own = scan = CancellationTokenSource.CreateLinkedTokenSource(life.Token);
            ScanLabel = "Lendo biblioteca…";
            try
            {
                ObserveFolder();
                if (!Directory.Exists(Folder) && !HasFolderWarning) Message("A pasta de músicas não foi encontrada. Escolha uma pasta disponível.",true);
                var result = await library.Scan(Folder, own.Token, new Progress<int>(n => { if (scan == own) ScanLabel = "Lendo biblioteca · " + n; }));
                if (scan != own || own.IsCancellationRequested) return;
                all = result.ToDictionary(t => t.FileName,StringComparer.OrdinalIgnoreCase);
                ApplyFilter(); RefreshHistory(); RefreshMixes(); Notify("Storage"); LinkArtwork();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Error(ex); }
            finally { if (scan == own) { ScanLabel = ""; scan = null; } own.Dispose(); }
        }

        void ApplyFilter()
        {
            IEnumerable<Track> tracks = all.Values;
            if (Favorites) tracks = tracks.Where(t => t.Favorite);
            if (Filter != Filters[0]) tracks = tracks.Where(t => t.Format == Filter);
            if (!string.IsNullOrWhiteSpace(Search))
                tracks = tracks.Where(t => (t.Title + " " + t.Byline).IndexOf(Search.Trim(),StringComparison.CurrentCultureIgnoreCase) >= 0);
            switch (Order)
            {
                case "Título": tracks = tracks.OrderBy(t => t.Title); break;
                case "Artista": tracks = tracks.OrderBy(t => t.Artist); break;
                case "Álbum": tracks = tracks.OrderBy(t => t.Album); break;
                case "Duração": tracks = tracks.OrderByDescending(t => t.Seconds); break;
                case "Tamanho": tracks = tracks.OrderByDescending(t => t.Size); break;
                default: tracks = tracks.OrderByDescending(t => t.Added); break;
            }
            Filtered = tracks.ToList();
            Notify("Filtered"); Notify("HasTracks"); Notify("CountLabel");
            CommandManager.InvalidateRequerySuggested();
        }
        public void Error(Exception ex)
        {
            Paths.Log(ex);
            Message(Paths.Short(FriendlyError(ex), 500),true);
        }
        static string FriendlyError(Exception ex, bool safeOnly=false)
        {
            var msg = Paths.Redact(ex.GetBaseException().Message);
            var text = msg.ToLowerInvariant();
            if(ex is UnauthorizedAccessException || text.Contains("permission denied") || text.Contains("access is denied"))
                return "Não foi possível gravar o arquivo. Confira as permissões ou escolha outra pasta de destino.";
            if (text.Contains("failed to resolve") || text.Contains("getaddrinfo") || text.Contains("connection refused") || text.Contains("name resolution"))
                return "Não foi possível acessar a fonte. Confira a conexão e o endereço do link.";
            if (text.Contains("timed out") || text.Contains("timeout")) return "A fonte demorou para responder. Tente novamente.";
            if (text.Contains("unsupported url")) return "Este endereço não é compatível com o yt-dlp. Confira o link ou atualize a ferramenta.";
            if (text.Contains("drm") || text.Contains("sign in") || text.Contains("private video") || text.Contains("403: forbidden"))
                return "A fonte restringiu o acesso. Use um link público com autorização para download.";
            if (text.Contains("no space left") || text.Contains("disk full")) return "Não há espaço livre suficiente na pasta de destino.";
            // Tool output can contain signed links, credentials, account names and absolute paths.
            if(!safeOnly)return msg;
            if(text.Contains("espaço insuficiente"))return "Espaço insuficiente no destino.";
            if(text.Contains("requested format is not available"))return "Formato indisponível na fonte.";
            if(text.Contains("http error 429"))return "Limite de solicitações da fonte atingido.";
            if(text.Contains("http error 404"))return "Conteúdo não encontrado na fonte.";
            if(text.Contains("invalid data found") || ex is InvalidDataException)return "Mídia inválida ou incompleta.";
            if(ex is FileNotFoundException || ex is DirectoryNotFoundException || text.Contains("no such file or directory"))
                return "Arquivo ou pasta não encontrado.";
            if(ex is PathTooLongException)return "Caminho longo demais.";
            if(ex is System.ComponentModel.Win32Exception)return "Falha ao iniciar o processo.";
            return "Falha na etapa indicada.";
        }
        public void Message(string value,bool error = false)
        {
            ClearFolderWarning(); hide.Stop(); IsError = error; Notify("IsError"); Notice = value; hide.Start();
        }

        public void Dispose()
        {
            SuspendJobs();
            updateTimer.Stop();
            life.Cancel();
            DisposeVideos();
            pendingRefresh.Stop();
            if (watcher != null) watcher.Dispose();

            timer.Stop(); hide.Stop(); db.Set("volume",Volume);
            player.Dispose();
        }
    }
}
