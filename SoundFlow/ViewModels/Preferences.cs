using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
namespace SoundFlow
{
    public sealed partial class Shell
    {
        const string startupPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
        string videoFolder,videoVersion="",audioFormat="MP3",closeMode,duplicateMode;
        int height,parallel,speedLimit,defaultRate,defaultHeight;
        int? priorHeight;
        bool remember,toTray,notifications,startup;
        public string VideoFolder { get { return videoFolder; } private set { if(Change(ref videoFolder,value)) {db.Set("videoFolder",value);Notify("Destination");Notify("Storage");} } }
        public bool IsVideo { get { return Format=="MP4"; } set { if(value) Format="MP4"; } }
        public bool IsAudio { get { return !IsVideo; } set { if(value && IsVideo) Format=AudioFormat; } }
        public string Destination { get { return IsVideo?VideoFolder:Folder; } }
        public string AudioFormat { get {return audioFormat;} set { if(!AudioFormats.Contains(value))return; audioFormat=value; Notify(); db.Set("audioFormat",value); if(!IsVideo)Format=value; Notify("AudioLabel"); } }
        public string[] AudioFormats { get {return new[]{"MP3","M4A","WAV","FLAC","OPUS"};} }
        public string AudioLabel { get {return "Áudio ("+AudioFormat+")";} }
        public string QualityLabel { get {return IsVideo ? "Qualidade do vídeo" : "Qualidade do áudio";} }
        public QualityOption[] VideoChoices {get;private set;}
        public QualityOption[] AudioChoices {get;private set;}
        public QualityOption[] Choices {get;private set;}
        public int? QualityValue
        {
            get {return Quality==null ? (int?)null : Quality.Value;}
            set {if(value.HasValue)Quality=Choices.FirstOrDefault(q=>q.Value==value.Value);}
        }
        public QualityOption Quality
        {
            get { return Choices.FirstOrDefault(q=>q.Value==(IsVideo?height:Rate))??Choices.FirstOrDefault(); }
            set
            {
                if(value==null || !Choices.Contains(value))return;
                if(IsVideo && height!=value.Value){priorHeight=null;height=value.Value;if(Remember)db.Set("height",height);}
                else if(Mp3)Rate=value.Value;
                UpdateEstimates();
                Notify();Notify("QualityValue");
            }
        }
        public QualityOption DefaultRate
        {
            get {return AudioChoices.FirstOrDefault(q=>q.Value==defaultRate);}
            set {if(value==null)return; defaultRate=value.Value;db.Set("defaultRate",defaultRate);Rate=defaultRate;Notify();Notify("Quality");Notify("QualityValue");}
        }
        public QualityOption DefaultHeight
        {
            get {return VideoChoices.FirstOrDefault(q=>q.Value==defaultHeight);}
            set {if(value==null)return; defaultHeight=height=value.Value;db.Set("defaultHeight",height); db.Set("height",height);Notify();UpdateChoices();}
        }
        public bool Remember {get{return remember;}set{if(Change(ref remember,value)){db.Set("remember",value?1:0); if(!value){height=defaultHeight;Rate=defaultRate;UpdateChoices();} }}}
        public bool CanPickQuality {get{return IsVideo || Mp3;}}
        void FormatChanged()
        {
            if(!IsVideo && AudioFormat!=Format)AudioFormat=Format;
            Notify("Mp3");Notify("IsVideo");Notify("IsAudio");Notify("Destination");Notify("QualityLabel");Notify("CanPickQuality");
            UpdateChoices();
        }
        void UpdateChoices()
        {
            if(Overlay!="Prévia" && priorHeight.HasValue){height=priorHeight.Value;priorHeight=null;}
            if(!IsVideo) Choices=Mp3 ? AudioChoices:new[]{ new QualityOption{Label=Format=="WAV"?"PCM 16 bits":Format=="FLAC"?"Sem perdas":Format=="M4A"?"192 kbps":"160 kbps",Value=-1}};
            else
            {
                int[] allowed=Overlay=="Prévia" && Entries!=null && Entries.Count==1 ? Entries[0].Heights : null;
                if(allowed!=null && allowed.Length>0 && allowed.All(x=>x>0))
                {
                    Choices=allowed.Distinct().OrderBy(x=>x).Concat(new[]{0}).Select(QualityOption.Video).ToArray();
                    if(height>0 && !allowed.Contains(height))
                    {
                        int requested=height;
                        priorHeight=requested;
                        height=allowed.Where(h=>h<=height).DefaultIfEmpty(allowed.Min()).Max();
                        Message("A fonte não oferece "+requested+"p. Selecionamos "+height+"p para conferência.");
                    }
                }
                else
                {
                    Choices=VideoChoices;
                    if(!Choices.Any(q=>q.Value==height))height=defaultHeight;
                }
            }
            Notify("Choices"); Notify("Quality");Notify("QualityValue");
            UpdateEstimates();
        }
        void UpdateEstimates()
        {
            if(Overlay!="Prévia" || Entries==null)return;
            foreach(var entry in Entries)entry.PreviewSize(Format,Rate,height);
        }
        public int[] ParallelChoices {get{return new[]{1,2,3,4};}}
        public int Parallel {get{return parallel;}set {if(value>=1 && value<=4 && Change(ref parallel,value)){db.Set("parallel",value);WakePump();}}}
        public int[] Limits {get{return new[]{0,128,256,512,1024,2048,4096,8192,16384};}}
        public int SpeedLimit {get{return speedLimit;}set{if(value>=0 && Change(ref speedLimit,value))db.Set("limit",value);}}
        public string[] DuplicateModes {get{return new[]{"Ignorar existentes","Criar cópia numerada"};}}
        public string Duplicates {get{return duplicateMode;}set{if(value!=null && Change(ref duplicateMode,value))db.Set("duplicate",value);}}
        public string[] CloseModes {get{return new[]{"Encerrar","Minimizar para a bandeja","Perguntar"};}}
        public string CloseMode {get{return closeMode;}set{if(value!=null && Change(ref closeMode,value))db.Set("close",value);}}
        public bool ToTray {get{return toTray;}set{if(Change(ref toTray,value))db.Set("tray",value?1:0);}}
        public bool Notifications {get{return notifications;}set{if(Change(ref notifications,value))db.Set("notifications",value?1:0);}}
        public bool Startup
        {
            get{return startup;}
            set{
                if(value==startup)return;
                try
                {
                    using(var key=Registry.CurrentUser.CreateSubKey(startupPath))
                    {
                        if(value) key.SetValue("SoundFlow","\""+System.Reflection.Assembly.GetExecutingAssembly().Location+"\"");
                        else key.DeleteValue("SoundFlow",false);
                    }
                    startup=value;Notify();
                }
                catch(Exception ex){Error(ex);Notify();}
            }
        }
        public string Versions {get{return videoVersion;}private set{Change(ref videoVersion,value);}}
        public string Storage {get{return "Músicas   "+SizeText(all.Values.Sum(t=>t.Size))+"     ·     Vídeos   "+SizeText(Videos==null?0:Videos.Sum(v=>v.Size))+
                "\nLivre em músicas   "+Free(Folder)+"     ·     Livre em vídeos   "+Free(VideoFolder);}}
        static string SizeText(long value){return value==0?"0 B":Display.Bytes(value);}
        static string Free(string path)
        {
            try{return SizeText(new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace);}catch{return "indisponível";}
        }
        public ICommand PickVideoFolder {get;private set;}
        public ICommand PickDestination {get;private set;}
        public ICommand ClearCache {get;private set;}
        public ICommand About {get;private set;}
        public ICommand CheckUpdates {get;private set;}
        public event Action<string> Completed;

        void SetupPreferences()
        {
            videoFolder=db.Get("videoFolder",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Videos","Videos"));
            audioFormat=db.Get("audioFormat",IsVideo?"MP3":format);
            if(!AudioFormats.Contains(audioFormat)) audioFormat="MP3";
            AudioChoices=Rates.Select(QualityOption.Audio).ToArray();
            VideoChoices=new[]{360,480,720,1080,1440,2160,0}.Select(QualityOption.Video).ToArray();
            remember=db.Get("remember","1")=="1";
            defaultRate=(int)Display.Number(db.Get("defaultRate",rate.ToString()));
            defaultHeight=(int)Display.Number(db.Get("defaultHeight","1080"));
            height=Remember?(int)Display.Number(db.Get("height",defaultHeight.ToString())):defaultHeight;
            if(!Remember)rate=defaultRate;
            parallel=Math.Max(1,Math.Min(4,(int)Display.Number(db.Get("parallel","1"))));
            speedLimit=(int)Display.Number(db.Get("limit","0"));
            duplicateMode=db.Get("duplicate",DuplicateModes[0]); closeMode=db.Get("close",CloseModes[0]);
            toTray=db.Get("tray","0")=="1"; notifications=db.Get("notifications","1")=="1";
            try {using(var key=Registry.CurrentUser.OpenSubKey(startupPath))startup=key!=null && key.GetValue("SoundFlow")!=null;} catch(Exception ex){Paths.Log(ex);}
            UpdateChoices();
            PickVideoFolder=new Command(async p=>{
                var dir=FolderPicker.Pick();
                if(dir!=null)await SwitchVideoFolder(dir);
            },Error);
            PickDestination=Do(p=>(IsVideo?PickVideoFolder:PickFolder).Execute(null));
            ClearCache=new Command(async p=>{
                long bytes=0;
                foreach(string name in new[]{"Capas","Miniaturas","Reproducao"})
                {
                    var dir=new DirectoryInfo(Paths.Sub(name));
                    if((dir.Attributes&FileAttributes.ReparsePoint)!=0) continue;
                    foreach(var f in dir.GetFiles())
                    {
                        if(!System.Text.RegularExpressions.Regex.IsMatch(f.Name, name=="Reproducao"?@"(?i)^[0-9a-f]{32}\.(mp4|wav)$":@"(?i)^[0-9a-f]{64}\.jpg$"))continue;
                        try{long n=f.Length;f.Delete();bytes+=n;}catch(IOException){}
                    }
                }
                Message("Cache limpo · "+SizeText(bytes)+" removidos. As capas serão recriadas ao atualizar.");
                await Task.Yield();
            },Error,()=>!Busy && !Cinema.Active && !Playing && !Opening && scan==null && videoScan==null);
            About=Do(p=>{ string f=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LICENCAS.md");
                if(!File.Exists(f))f=Path.GetFullPath("LICENCAS.md");
                ComponentText=File.ReadAllText(f);Notify("ComponentText");Overlay="Licenças";});
            CheckUpdates=new Command(async p=>{
                ToolState="Consultando os distribuidores…";
                try {ToolState=await Tools.CompareReleases(life.Token);}
                catch(Exception ex){ToolState="Não foi possível verificar agora. Confira a conexão.";Paths.Log(ex);}
            },Error,()=>!Busy);
        }
        public string ComponentText {get;private set;}
        public async Task SwitchVideoFolder(string dir)
        {
            VideoFolder=Directory.CreateDirectory(Path.GetFullPath(dir)).FullName;
            await ScanVideos();
        }
        public async Task ReadVersions()
        {
            Versions=await Tools.Versions(life.Token);
        }
        public async Task Initialize()
        {
            foreach(var dir in new[]{Folder,VideoFolder})
                try{Directory.CreateDirectory(dir);} catch(Exception ex){Error(ex);}
            await Task.WhenAll(Rescan(),ScanVideos(),ReadVersions());
        }
        void LinkArtwork()
        {
            if(Jobs==null || Videos==null)return;
            foreach(var job in Jobs.Where(j=>!string.IsNullOrEmpty(j.Output)))
            {
                Track track;
                var video=Videos.FirstOrDefault(v=>v.FileName==job.Output);
                if(video!=null)job.Source.Art=video.Art;
                else if(all.TryGetValue(job.Output,out track)) job.Source.Art=track.Art;
            }
        }
    }
}
