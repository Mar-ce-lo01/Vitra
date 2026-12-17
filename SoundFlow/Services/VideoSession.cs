using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace SoundFlow
{
    public sealed class VideoSession : Observable, IDisposable
    {
        readonly Store db;
        readonly Tools tools;
        readonly DispatcherTimer tick = new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(180) };
        MediaPlayer media;
        VideoItem current;
        CancellationTokenSource prepare;
        string temporary, status="", caption="";
        DateTime lastSave;
        bool playing,ready;
        double volume,oldVolume=.6,speed=1,position;
        public VideoItem Current { get { return current; } }
        public bool Active { get { return current!=null; } }
        public bool Playing { get { return playing; } private set { playing=value; Notify();Notify("PlayIcon"); } }
        public string PlayIcon { get { return Playing?"\uE769":"\uE768"; } }
        public string VolumeIcon { get { return volume>0?"\uE767":"\uE74F"; } }
        public DrawingImage Surface { get; private set; }
        public string Status { get { return status; } private set { Change(ref status,value); } }
        public string Caption { get { return caption; } private set { Change(ref caption,value); Notify("HasCaption"); } }
        public bool HasCaption { get { return !string.IsNullOrEmpty(caption); } }
        public double Duration { get { return current==null?1:Math.Max(1,current.Seconds); } }
        public string TimeText { get { return Display.Clock(position)+" / "+Display.Clock(Duration); } }
        public double Position { get { return position; } set { Seek(value); } }
        public double Volume { get { return volume; } set { volume=Math.Max(0,Math.Min(1,value)); if(media!=null) media.Volume=volume; Notify(); Notify("VolumeIcon"); } }
        public double[] Speeds { get { return new[]{.5,.75,1,1.25,1.5,1.75,2}; } }
        public double Speed { get { return speed; } set { if(value<=0)return; speed=value; if(media!=null && ready) media.SpeedRatio=value; Notify(); } }
        public event Action Closed;
        public VideoSession(Store db,Tools tools)
        {
            this.db=db; this.tools=tools;
            volume=Display.Number(db.Get("videoVolume",db.Get("volume","0.65")));
            tick.Tick+=(s,e)=> {
                if(!ready || media==null)return;
                if(Playing) Update(media.Position.TotalSeconds);
                if ((DateTime.UtcNow-lastSave).TotalSeconds>3 && Playing) Save();
            };
        }
        public void Load(VideoItem video)
        {
            Close();
            if(!File.Exists(video.FileName)) throw new IOException("Vídeo não encontrado. Atualize a biblioteca.");
            current=video; position=video.CanResume?video.Position:0;
            prepare=new CancellationTokenSource();
            Status="Abrindo vídeo…";
            Notify(""); Start(video.FileName);
        }
        void Start(string path)
        {
            var m=media=new MediaPlayer { Volume=volume, ScrubbingEnabled=true };
            m.MediaOpened+=(s,e)=>{
                if(m!=media)return;
                if(!m.HasVideo || m.NaturalVideoWidth<=0){ Fallback(); return; }
                ready=true;
                if(m.NaturalDuration.HasTimeSpan) current.Seconds=m.NaturalDuration.TimeSpan.TotalSeconds;
                Surface=new DrawingImage(new VideoDrawing { Player=m,Rect=new Rect(0,0,m.NaturalVideoWidth,m.NaturalVideoHeight) });
                Notify("Surface");Notify("Duration");Notify("TimeText");
                m.SpeedRatio=speed;
                if (position>0) m.Position=TimeSpan.FromSeconds(position);
                Status=""; m.Play(); Playing=true; tick.Start();
                db.Record("Assistido",current.Title,current.FileName);
                lastSave=DateTime.UtcNow;
            };
            m.MediaFailed+=(s,e)=>{ if(m==media){ if(e.ErrorException!=null)Paths.Log(e.ErrorException); Fallback(); } };
            m.MediaEnded+=(s,e)=>{ if(m==media){ Playing=false;m.Pause();Seek(0);Save(); } };
            m.Open(new Uri(path,UriKind.Absolute));
        }
        async void Fallback()
        {
            var token=prepare.Token;
            ready=false; Playing=false;
            if(media!=null){ var m=media;media=null;m.Close(); }
            if (temporary!=null || tools.FF==null){ Status="Não foi possível reproduzir o vídeo. Verifique o arquivo.";return; }
            Status="Preparando um formato compatível com o Windows…";
            string target=temporary=Path.Combine(Paths.Sub("Reproducao"),Guid.NewGuid().ToString("N")+".mp4");
            try
            {
                await new Processes().Run(tools.FF,new[]{"-v","error","-nostdin","-protocol_whitelist","file,pipe","-i",current.FileName,
                    "-map","0:V:0","-map","0:a:0?","-vf","pad=ceil(iw/2)*2:ceil(ih/2)*2","-c:v","libx264","-threads","4",
                    "-pix_fmt","yuv420p","-preset","veryfast","-crf","20","-c:a","aac","-n",target},token);
                token.ThrowIfCancellationRequested(); Start(target);
            }
            catch(Exception ex) { Paths.RemoveTemp(target); if(!token.IsCancellationRequested){ Paths.Log(ex);Status="Falha ao abrir. Confira o arquivo e o espaço disponível."; } }
        }
        public void Toggle()
        {
            if(!ready)return;
            if(Playing){ media.Pause();Playing=false;Update(media.Position.TotalSeconds);Save(); }
            else { media.Play();Playing=true; }
        }
        public void Mute() { if(volume>0){oldVolume=volume;Volume=0;}else Volume=oldVolume; }
        public void Seek(double value)
        {
            if(!ready || double.IsNaN(value))return;
            value=Math.Min(Duration,Math.Max(0,value));
            media.Position=TimeSpan.FromSeconds(value); Update(value);
        }
        void Update(double value)
        {
            position=value; Notify("Position"); Notify("TimeText");
            var cue=cues.FirstOrDefault(c=>c.Start<=value && value<c.End);
            Caption=cue==null?"":cue.Text;
        }
        void Save()
        {
            if(!ready || current==null)return;
            current.Position=position>=Duration-.45?0:position;
            current.LastSeen=DateTime.UtcNow.Ticks;
            db.SavePosition(current); lastSave=DateTime.UtcNow;
        }
        public void Close()
        {
            if(!Active)return;
            tick.Stop(); Save(); ready=false; Playing=false;
            prepare.Cancel(); prepare.Dispose();
            if(media!=null){var m=media; media=null;m.Close();}
            db.Set("videoVolume",Volume);
            Paths.RemoveTemp(temporary);temporary=null;Surface=null; current=null;position=0;Status="";
            cues.Clear(); Caption="";Notify("");
            if(Closed!=null)Closed();
        }
        public void Dispose(){ Close(); }
        sealed class Cue { public double Start,End; public string Text; }
        readonly List<Cue> cues=new List<Cue>();
        public void LoadCaptions(string file)
        {
            cues.Clear(); Caption="";
            if(string.IsNullOrEmpty(file))return;
            if(new FileInfo(file).Length>8388608) throw new IOException("Legenda maior que 8 MB.");
            string text;
            try { text=File.ReadAllText(file,new UTF8Encoding(false,true)); }
            catch(DecoderFallbackException) { text=File.ReadAllText(file,Encoding.GetEncoding(1252)); }
            foreach (var block in Regex.Split(text.Replace("\r",""),@"\n[ \t]*\n"))
            {
                var match=Regex.Match(block,@"(?m)^((?:\d+:)?\d\d:\d\d[,.]\d+)\s*-->\s*((?:\d+:)?\d\d:\d\d[,.]\d+)[^\n]*\n([\s\S]+)");
                if (!match.Success) continue;
                var start=ParseTime(match.Groups[1].Value);
                var end=ParseTime(match.Groups[2].Value);
                if (end>start) cues.Add(new Cue{ Start=start,End=end,Text=Regex.Replace(match.Groups[3].Value.Trim(),"<[^>]*>","") });
            }
            if(cues.Count==0) throw new InvalidDataException("Nenhuma legenda SRT ou WebVTT válida.");
            Update(position);
        }
        static double ParseTime(string value)
        {
            double sum=0;
            foreach(var part in value.Replace(',','.').Split(':')) sum=sum*60+Display.Number(part);
            return sum;
        }
    }
}
