using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Threading;
using System.Windows.Input;
using System.Threading.Tasks;

namespace SoundFlow
{
    public sealed partial class Shell
    {
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        readonly Random random = new Random();
        IPlayer player;
        public ObservableCollection<Track> Queue { get; private set; }
        int cursor = -1;
        bool playing, opening, loaded, shuffle;
        int repeat;
        double position, duration;
        double beforeMute = .65;
        Track current;
        public Track Current { get { return current; } private set { Change(ref current,value); Notify("HasCurrent"); Notify("NowTitle"); Notify("NowArtist"); Notify("PanelOpen"); Notify("PanelHint"); } }
        string panelPreference;
        public bool PanelOpen { get { return HasCurrent && panelPreference=="open"; } }
        public string PanelHint { get { return PanelOpen?"Recolher painel de reprodução":"Mostrar painel de reprodução"; } }
        public ICommand TogglePanel { get; private set; }
        void SetPanel(bool open)
        {
            panelPreference=open?"open":"closed";
            Notify("PanelOpen");Notify("PanelHint");
            db.Set("playerPanel",panelPreference);
        }
        public bool HasCurrent { get { return Current!=null; } }
        public string NowTitle { get { return Current == null ? "Nenhuma música" : Current.Title; } }
        public string NowArtist { get { return Current == null ? "Escolha uma faixa" : Current.Artist; } }
        public double Volume
        {
            get { return player.Volume; }
            set { player.Volume = Math.Max(0, Math.Min(1,value)); Notify(); Notify("VolumeIcon"); }
        }
        public string VolumeIcon { get { return Volume == 0 ? "\uE74F" : "\uE767"; } }
        public bool Playing
        {
            get { return playing; }
            private set
            {
                playing=value;Notify();Notify("PlayIcon");
                if(value && HasCurrent && panelPreference=="first")SetPanel(true);
            }
        }
        public bool Opening { get { return opening; } private set { if(Change(ref opening,value)){Notify("PlayIcon");CommandManager.InvalidateRequerySuggested();} } }
        public string PlayIcon { get { return Opening ? "\uE895" : Playing ? "\uE769" : "\uE768"; } }
        public double Position
        {
            get { return position; }
            set
            {
                if (!loaded) return;
                player.Position = Math.Max(0, Math.Min(Duration,value));
                Tick();
            }
        }
        public double SeekMaximum { get { return Math.Max(1,Duration); } }
        public bool CanSeek { get { return Duration > 0; } }
        public double Duration { get { return duration; } private set { duration = value; Notify(); Notify("Total"); Notify("SeekMaximum"); Notify("CanSeek"); } }
        public string Elapsed { get { return Display.Clock(position); } }
        public string Total { get { return Display.Clock(Duration); } }
        public bool Shuffle { get { return shuffle; } set { Change(ref shuffle,value); } }
        public bool Repeating { get { return repeat != 0; } }
        public string RepeatIcon { get { return repeat == 2 ? "\uE8ED" : "\uE8EE"; } }
        public string RepeatHint { get { return new[] { "Repetição desligada", "Repetir fila", "Repetir faixa" }[repeat]; } }
        public bool HasQueue { get { return Queue.Count > 0; } }
        public ICommand PlayPause { get; private set; }
        public ICommand Next { get; private set; }
        public ICommand Previous { get; private set; }
        public ICommand ToggleShuffle { get; private set; }
        public ICommand ToggleRepeat { get; private set; }
        public ICommand Mute { get; private set; }
        public ICommand PlayTrack { get; private set; }
        public ICommand Enqueue { get; private set; }
        public ICommand RemoveQueue { get; private set; }
        public ICommand PlayQueue { get; private set; }
        public ICommand PlayAll { get; private set; }
        public ICommand PlayMix { get; private set; }
        public ICommand OpenLocal { get; private set; }
        public ICommand ImportMusic { get; private set; }
        const string AudioFilter="Áudio|*.mp3;*.wav;*.m4a;*.opus;*.flac;*.ogg;*.aac;*.wma;*.aif;*.aiff";

        void SetupPlayer(IPlayer audio)
        {
            player = audio;
            panelPreference=db.Get("playerPanel","closed");
            TogglePanel=Do(p=>SetPanel(!PanelOpen),()=>HasCurrent);
            Volume = Display.Number(db.Get("volume","0.65"));
            Queue = new ObservableCollection<Track>();
            Queue.CollectionChanged += (s,e) => Notify("HasQueue");
            player.Opened += () => {
                try
                {
                    loaded = true; Opening = false;
                    if (player.Duration > 0) Duration = player.Duration;
                    if(resumeAt>0){Position=resumeAt;resumeAt=0;}
                    if (Cinema==null || !Cinema.Active) { player.Play(); Playing = true; }
                    db.Record("Reproduzida",Current.Title,Current.FileName);
                    RefreshHistory();
                }
                catch (Exception ex) { Error(ex); }
            };
            player.Ended += () => { try { Step(1,true); } catch (Exception ex) { Error(ex); } };
            player.Failed += ex => { Opening = false; Playing = loaded = false; Error(ex); };
            timer.Tick += (s,e) => { if (Playing) Tick(); };
            timer.Start();
            ToggleShuffle = Do(p => Shuffle = !Shuffle);
            ToggleRepeat = Do(p => { repeat = (repeat + 1) % 3; Notify("RepeatIcon"); Notify("Repeating"); Notify("RepeatHint"); });
            Mute = Do(p => { if (Volume > 0) { beforeMute = Volume; Volume = 0; } else Volume = beforeMute; });
            PlayPause = Do(p =>
            {
                if (!loaded)
                {
                    if (Current != null) Start(Current);
                    else if (HasQueue) PlayAt(0);
                    else if (Filtered.Count > 0) PlaySet(Filtered,Filtered[0]);
                    else OpenFiles();
                }
                else if (Playing) { player.Pause(); Playing = false; }
                else { player.Play(); Playing = true; }
            }, () => !Opening);
            Next = Do(p => Step(1,false), () => HasQueue);
            Previous = Do(p => Step(-1,false), () => HasQueue);
            PlayTrack = Do(p =>
            {
                var t = (Track)p;
                if (Page == "Playlists") PlaySet(MixTracks,t);
                else if (Page == "Início") PlaySet(Recent,t);
                else PlaySet(Filtered,t);
            });
            PlayAll = Do(p => PlaySet(Filtered, Filtered.FirstOrDefault()), () => Filtered.Count > 0);
            PlayMix = Do(p => PlaySet(MixTracks, MixTracks.FirstOrDefault()), () => MixTracks.Count > 0);
            PlayQueue = Do(p => PlayAt(Queue.IndexOf((Track)p)));
            Enqueue = Do(p => {
                var track = (Track)p;
                if (!Queue.Contains(track)) Queue.Add(track);
                Overlay = ""; Message("Na fila de reprodução · " + track.Title);
            });
            RemoveQueue = Do(p =>
            {
                int index = Queue.IndexOf((Track)p);
                if (index < 0) return;
                Queue.RemoveAt(index);
                if (index == cursor)
                {
                    player.Dispose(); loaded = false; Playing = Opening = false; Current = null;
                    position = Duration = 0; Notify("Elapsed"); Notify("Position");
                    if (HasQueue) PlayAt(Math.Min(index, Queue.Count-1)); else cursor = -1;
                }
                else if (index < cursor) cursor--;
            });
            OpenLocal = Do(p => OpenFiles());
            ImportMusic = new Command(async p=>{
                var dialog=new Microsoft.Win32.OpenFileDialog {
                    Title="Copiar músicas para a biblioteca", Multiselect=true, Filter=AudioFilter };
                if(dialog.ShowDialog()==true)await ImportFiles(dialog.FileNames);
            },Error);
        }

        public async Task ImportFiles(string[] paths)
        {
            if(!ValidateFolder(false,Folder))return;
            string folder=Path.GetFullPath(Folder).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
            var token=life.Token;
            int copied=0,failed=0;
            await Task.Run(async ()=>{
                Directory.CreateDirectory(folder);
                foreach(string file in paths)
                {
                    token.ThrowIfCancellationRequested();
                    string destination=Path.Combine(folder,Path.GetFileName(file));
                    if(!Library.Supported(file) || Path.GetFullPath(file).StartsWith(folder,StringComparison.OrdinalIgnoreCase) || File.Exists(destination))continue;
                    string stage=Path.Combine(folder,Guid.NewGuid().ToString("N")+".importando");
                    bool created=false;
                    try
                    {
                        using(var input=File.OpenRead(file))
                        using(var output=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
                        {
                            created=true;
                            await input.CopyToAsync(output,81920,token).ConfigureAwait(false);
                        }
                        token.ThrowIfCancellationRequested();
                        File.Move(stage,destination);
                        created=false;
                        copied++;
                    }
                    catch(OperationCanceledException){throw;}
                    catch(Exception ex){failed++;Paths.Log(ex);}
                    finally{if(created)Paths.RemoveTemp(stage);}
                }
            },token);
            if(token.IsCancellationRequested)return;
            await Rescan();
            Message("Importadas · "+copied+"     Já existentes ou ignoradas · "+(paths.Length-copied-failed)+
                (failed>0?"     Falhas · "+failed:""),failed>0);
        }

        async void OpenFiles()
        {
            try
            {
                var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Reproduzir músicas locais", Multiselect = true,
                    Filter = AudioFilter };
                if (dialog.ShowDialog() != true) return;
                await OpenPaths(dialog.FileNames);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Error(ex); }
        }
        public async Task OpenPaths(IEnumerable<string> paths)
        {
            var list = paths.ToList();
            if (list.Count == 0) return;
            Track t;
            if (!all.TryGetValue(list[0],out t)) t = await library.Read(list[0],life.Token);
            if (life.IsCancellationRequested) return;
            PlaySet(new[] {t},t);
            foreach (var file in list.Skip(1))
            {
                Track item;
                if (!all.TryGetValue(file,out item)) item = await library.Read(file,life.Token);
                if (life.IsCancellationRequested || !Queue.Contains(t)) break;
                Queue.Add(item);
            }
        }
        Track Resolve(string path)
        {
            Track track;
            if (all.TryGetValue(path,out track)) return track;
            if (db.Cached().TryGetValue(path, out track)) return track;
            var f = new FileInfo(path);
            track = new Track { FileName = path, Title = Path.GetFileNameWithoutExtension(path), Artist = "Arquivo local", Added = DateTime.Now, Size = f.Length };
            db.Save(track);
            return track;
        }
        public void PlaySet(IEnumerable<Track> tracks, Track start)
        {
            if (start == null) return;
            var list = tracks.ToList();
            Queue.Clear();
            foreach (var track in list) Queue.Add(track);
            PlayAt(Math.Max(0,Queue.IndexOf(start)));
        }
        void PlayAt(int index)
        {
            if (index < 0 || index >= Queue.Count) return;
            cursor = index;
            Start(Queue[index]);
        }
        void Start(Track t)
        {
            if(Current!=t)resumeAt=0;
            if (Cinema!=null && Cinema.Active) Cinema.Close();
            Current = t;
            Playing = loaded = false;
            Opening = true;
            Duration = t.Seconds;
            position = 0; Notify("Position"); Notify("Elapsed");
            try { player.Load(t); }
            catch { Opening = false; throw; }
        }
        void Tick()
        {
            position = player.Position;
            Notify("Position"); Notify("Elapsed");
        }
        void Step(int direction,bool ended)
        {
            if (Queue.Count == 0) return;
            if (ended && repeat == 2) { PlayAt(cursor); return; }
            if (direction < 0 && position > 4 && loaded) { Position = 0; return; }
            int index = cursor + direction;
            if (Shuffle && Queue.Count > 1) index = (cursor + random.Next(1, Queue.Count)) % Queue.Count;
            if (index >= Queue.Count && ended && repeat == 0)
            {
                player.Pause(); Position = 0; Playing = false; return;
            }
            PlayAt((index + Queue.Count) % Queue.Count);
        }
    }
}
