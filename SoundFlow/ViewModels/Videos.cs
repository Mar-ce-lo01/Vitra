using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Threading;
using System.Diagnostics;

namespace SoundFlow
{
    public sealed partial class Shell
    {
        VideoLibrary videoLibrary;
        public double CardWidth {get;private set;}
        public double CardHeight {get{return Math.Round(CardWidth*9/16);}}
        public void SizeCards(double width)
        {
            CardWidth=Math.Max(170,Math.Floor(width/Math.Max(2,Math.Floor(width/278)))-15);
            Notify("CardWidth");Notify("CardHeight");
        }
        FileSystemWatcher videoWatcher;
        readonly DispatcherTimer videoRefresh=new DispatcherTimer { Interval=TimeSpan.FromSeconds(1.2) };
        CancellationTokenSource videoScan;
        string videoSearch="", videoOrder="Mais recentes", videoStatus="";
        bool onlyVideoFavorites;
        public VideoSession Cinema { get; private set; }
        public List<VideoItem> Videos { get; private set; }
        public List<VideoItem> VideoResults { get; private set; }
        public List<VideoItem> ContinueWatching { get; private set; }
        public VideoItem ChosenVideo { get; private set; }
        public bool HasResume { get { return ContinueWatching.Count>0; } }
        public bool HasVideos { get { return VideoResults.Count>0; } }
        public string[] VideoOrders { get { return new[]{"Mais recentes","Título","Duração","Resolução","Tamanho"}; } }
        public string VideoSearch { get { return videoSearch; } set { if(Change(ref videoSearch,value)) FilterVideos(); } }
        public string VideoOrder { get { return videoOrder; } set { if(Change(ref videoOrder,value)) FilterVideos(); } }
        public bool OnlyVideoFavorites { get { return onlyVideoFavorites; } set { if(Change(ref onlyVideoFavorites,value)) FilterVideos(); } }
        public string VideoStatus { get { return videoStatus; } set { Change(ref videoStatus,value); } }
        public ICommand RefreshVideos { get; private set; }
        public ICommand Watch { get; private set; }
        public ICommand VideoMenu { get; private set; }
        public ICommand StarVideo { get; private set; }
        public ICommand RestartVideo { get; private set; }
        public ICommand RevealVideo { get; private set; }
        public ICommand OpenVideo { get; private set; }
        public ICommand ControlVideo { get; private set; }
        public ICommand PlayJob { get; private set; }

        void SetupVideos()
        {
            SizeCards(920);
            Videos=new List<VideoItem>(); VideoResults=new List<VideoItem>(); ContinueWatching=new List<VideoItem>();
            videoLibrary=new VideoLibrary(db,Tools,new Processes());
            Cinema=new VideoSession(db,Tools);
            Cinema.Closed+=()=>{ FilterVideos();RefreshHistory(); };
            RefreshVideos=new Command(p=>ScanVideos(),Error);
            videoRefresh.Tick+=async (s,e)=>{ if(videoScan==null)await ScanVideos(); };
            OpenVideo=new Command(async p=>{
                var picker=new Microsoft.Win32.OpenFileDialog { Title="Abrir vídeo", Filter="Vídeo MP4|*.mp4" };
                if(picker.ShowDialog()==true) await OpenMedia(picker.FileName);
            },Error);
            Watch=Do(p=>WatchItem((VideoItem)p));
            PlayJob=new Command(p=>OpenMedia(((Job)p).Output),Error);
            VideoMenu=Do(p=>{ChosenVideo=(VideoItem)p;Notify("ChosenVideo");Overlay="Vídeo";});
            StarVideo=Do(p=>{ var item=(VideoItem)p; item.Favorite=!item.Favorite;db.StarVideo(item);FilterVideos(); });
            RestartVideo=Do(p=>{ var v=(VideoItem)p; v.Position=0; db.SavePosition(v); WatchItem(v); });
            RevealVideo=Do(p=>{ var v=(VideoItem)p;
                if(!File.Exists(v.FileName))throw new FileNotFoundException("Vídeo indisponível.");
                Process.Start(new ProcessStartInfo("explorer.exe","/select,"+Processes.Quote(v.FileName)){UseShellExecute=false}); Overlay="";
            });
            ControlVideo=Do(p=> {
                switch((string)p)
                {
                    case "back": Cinema.Close(); Page="Vídeos"; break;
                    case "play": Cinema.Toggle(); break;
                    case "mute": Cinema.Mute();break;
                    case "forward": Cinema.Seek(Cinema.Position+10); break;
                    case "rewind": Cinema.Seek(Cinema.Position-10);break;
                    case "up": Cinema.Volume+=.05;break;
                    case "down": Cinema.Volume-=.05;break;
                    case "captions":
                        var dlg=new Microsoft.Win32.OpenFileDialog {Title="Escolher legenda", Filter="Legendas|*.srt;*.vtt"};
                        if(dlg.ShowDialog()==true) Cinema.LoadCaptions(dlg.FileName);
                        break;
                    case "clear": Cinema.LoadCaptions(null);break;
                }
            });
        }
        public async Task OpenMedia(string path)
        {
            if(!File.Exists(path))throw new FileNotFoundException("O arquivo não está disponível.");
            if(!string.Equals(Path.GetExtension(path),".mp4",StringComparison.OrdinalIgnoreCase))
            { await OpenPaths(new[]{path});return; }
            var v=Videos.FirstOrDefault(x=>x.FileName.Equals(path,StringComparison.OrdinalIgnoreCase));
            if(v==null)
            {
                VideoItem old; db.Videos().TryGetValue(path,out old);
                v=await videoLibrary.Read(new FileInfo(path),old,life.Token);
            }
            WatchItem(v);
        }
        void WatchItem(VideoItem v)
        {
            if(Playing) PlayPause.Execute(null);
            Overlay=""; Page="Vídeos";
            Cinema.Volume=Math.Min(1,Cinema.Volume);
            Cinema.Load(v);
        }
        void FilterVideos()
        {
            var result=Videos.Where(v=>(!OnlyVideoFavorites || v.Favorite) &&
                (string.IsNullOrWhiteSpace(VideoSearch) || v.Title.IndexOf(VideoSearch.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0));
            switch(VideoOrder)
            {
                case "Título": result=result.OrderBy(v=>v.Title);break;
                case "Resolução": result=result.OrderByDescending(v=>v.Height);break;
                case "Duração": result=result.OrderByDescending(v=>v.Seconds);break;
                case "Tamanho": result=result.OrderByDescending(v=>v.Size);break;
                default: result=result.OrderByDescending(v=>v.Stamp);break;
            }
            VideoResults=result.ToList();
            ContinueWatching=VideoResults.Where(v=>v.CanResume).OrderByDescending(v=>v.LastSeen).Take(6).ToList();
            Notify("VideoResults"); Notify("HasVideos"); Notify("ContinueWatching"); Notify("HasResume");
        }
        void VideoChanged(object sender,FileSystemEventArgs e)
        {
            if(e.FullPath.IndexOf(@"\.soundflow-",StringComparison.OrdinalIgnoreCase)>=0)return;
            videoRefresh.Dispatcher.BeginInvoke(new Action(()=>{
                if(videoWatcher==sender) ScheduleVideoScan();
            }));
        }
        void ScheduleVideoScan()
        {
            // Coalesce watcher events and completed jobs without waiting for an empty queue.
            if(!life.IsCancellationRequested && !videoRefresh.IsEnabled) videoRefresh.Start();
        }
        public async Task ScanVideos()
        {
            if(life.IsCancellationRequested)return;
            videoRefresh.Stop();
            if(string.IsNullOrEmpty(VideoFolder))return;
            if(videoScan!=null)videoScan.Cancel();
            var own=videoScan=CancellationTokenSource.CreateLinkedTokenSource(life.Token);
            VideoStatus="Lendo vídeos…";
            try
            {
                if(videoWatcher!=null && videoWatcher.Path!=VideoFolder){videoWatcher.Dispose(); videoWatcher=null;}
                if(videoWatcher==null && Directory.Exists(VideoFolder))
                {
                    try
                    {
                        videoWatcher=new FileSystemWatcher(VideoFolder,"*.mp4") {IncludeSubdirectories=true,NotifyFilter=NotifyFilters.FileName|NotifyFilters.LastWrite};
                        videoWatcher.Created+=VideoChanged;videoWatcher.Deleted+=VideoChanged;videoWatcher.Changed+=VideoChanged;videoWatcher.Renamed+=VideoChanged;
                        videoWatcher.EnableRaisingEvents=true;
                    }
                    catch(Exception ex){Paths.Log(ex);}
                }
                var items=await videoLibrary.Scan(VideoFolder,own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(Cinema.Active)
                {
                    int index=items.FindIndex(x=>x.FileName==Cinema.Current.FileName);
                    if(index>=0) items[index]=Cinema.Current;
                }
                Videos=items;FilterVideos();Notify("Storage");LinkArtwork();
            }
            catch(OperationCanceledException) {}
            catch(Exception ex){Error(ex);}
            finally{if(own==videoScan){videoScan=null;VideoStatus="";}own.Dispose();}
        }
        void DisposeVideos()
        {
            videoRefresh.Stop(); if(videoWatcher!=null) videoWatcher.Dispose(); Cinema.Dispose();
        }
    }
}
