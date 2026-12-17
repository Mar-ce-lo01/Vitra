using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;

namespace SoundFlow
{
    public interface IPlayer : IDisposable
    {
        event Action Opened;
        event Action Ended;
        event Action<Exception> Failed;
        void Load(Track track);
        void Pause();
        void Play();
        double Volume { get; set; }
        double Position { get; set; }
        double Duration { get; }
    }

    // WPF uses the Windows multimedia engine. For unrecognized codecs, decode a private temporary WAV.
    public sealed class Player : IPlayer
    {
        public event Action Opened;
        public event Action Ended;
        public event Action<Exception> Failed;
        readonly Tools tools;
        readonly IRunner runner;
        MediaPlayer media;
        Track current;
        CancellationTokenSource pending;
        string temporary;
        double volume = .7;
        public double Volume { get { return volume; } set { volume = value; if (media != null) media.Volume = value; } }
        public double Position { get { return media == null ? 0 : media.Position.TotalSeconds; }
            set { if (media != null) media.Position = TimeSpan.FromSeconds(value); } }
        public double Duration { get { return media != null && media.NaturalDuration.HasTimeSpan ? media.NaturalDuration.TimeSpan.TotalSeconds : 0; } }
        public Player(Tools tools, IRunner runner) { this.tools = tools; this.runner = runner; }
        public void Load(Track track)
        {
            Dispose();
            current = track;
            if (!File.Exists(track.FileName)) throw new FileNotFoundException("Arquivo indisponível. Atualize a biblioteca.");
            pending = new CancellationTokenSource();
            if ((track.Format == "OPUS" || track.Format == "OGG") && tools.FF != null) Decode();
            else Open(track.FileName);
        }
        void Open(string path)
        {
            var audio = new MediaPlayer { Volume = volume };
            media = audio;
            audio.MediaOpened += (s,e) => { if (audio == media && Opened != null) Opened(); };
            audio.MediaEnded += (s,e) => { if (audio == media && Ended != null) Ended(); };
            audio.MediaFailed += (s,e) =>
            {
                if (media != audio) return;
                if (temporary == null && tools.FF != null) Decode();
                else if (Failed != null) Failed(e.ErrorException ?? new IOException("O Windows não reconheceu este áudio."));
            };
            audio.Open(new Uri(path, UriKind.Absolute));
        }
        async void Decode()
        {
            var token = pending.Token;
            string path = null;
            try
            {
                if (media != null) { var previous = media; media = null; previous.Close(); }
                path = temporary = Path.Combine(Paths.Sub("Reproducao"), Guid.NewGuid().ToString("N") + ".wav");
                await runner.Run(tools.FF, new[] { "-nostdin","-v","error","-protocol_whitelist","file,pipe","-i",current.FileName,
                    "-map","0:a:0","-ac","2","-ar","44100","-c:a","pcm_s16le","-n",path }, token);
                token.ThrowIfCancellationRequested();
                Open(path);
            }
            catch (OperationCanceledException) { Paths.RemoveTemp(path); }
            catch (Exception ex) { Paths.RemoveTemp(path); if (!token.IsCancellationRequested && Failed != null) Failed(ex); }
        }
        public void Play() { if (media != null) media.Play(); }
        public void Pause() { if (media != null) media.Pause(); }
        public void Dispose()
        {
            if (pending != null) { pending.Cancel(); pending.Dispose(); pending = null; }
            if (media != null) { var old = media; media = null; old.Close(); }
            Paths.RemoveTemp(temporary);
            temporary = null;
        }
    }
}
