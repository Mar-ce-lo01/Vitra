using System;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SoundFlow;

static partial class Tests
{
    const string url = "https://upload.wikimedia.org/wikipedia/commons/c/c8/Example.ogg";
    static async Task Online()
    {
        Paths.Root = Directory.CreateDirectory(Path.Combine(root,"Dados")).FullName;
        string bundled=Path.GetFullPath("dist/tools");
        if(Directory.Exists(bundled))tools.Detect(new[]{bundled});
        else tools.Detect();
        Console.WriteLine("FFmpeg verificado · "+tools.FF);
        using (var db = new Store())
        {
            var d = new Downloads(tools,runner,db);
            Console.WriteLine("Versões online · "+await tools.Versions(none));
            try
            {
                var songs = await d.Inspect(url,false,none);
            Check(songs.Count == 1,"Consulta HTTPS · Example.ogg (JesseW, Wikimedia Commons, CC BY-SA 3.0)");
            var job = new Job { Source = songs[0], Folder = music, Format = "MP3", Rate = 192, State = "Baixando" };
            var result = await d.Download(job,new Progress<Action>(a => a()));
            Check(result == "Concluído" && File.Exists(job.Output),"Transferência HTTPS com conversão MP3");
            }
            catch(Exception ex){ Check(false,ex.Message); }
            var films=await d.Inspect("https://media.w3.org/2010/05/sintel/trailer.mp4",false,none);
            Check(films.Count==1,"Consulta HTTPS MP4 · trailer Sintel, Blender Foundation CC BY 3.0");
            var movie=new Job {Source=films[0],Folder=Path.Combine(root,"Filmes"),Format="MP4",Height=1080,State="Baixando"};
            var state=await d.Download(movie,new Progress<Action>(a=>a()));
            Check(state=="Concluído" && movie.ActualHeight>0 && File.Exists(movie.Output),"Download HTTPS MP4 · "+movie.ActualHeight+"p");
        }
    }
    // Only the test assembly can substitute a generated, controlled file for a remote link.
    sealed class LocalInput : IRunner
    {
        readonly string feed;
        public LocalInput()
        {
            feed = Path.Combine(root, "playlist.xml");
            var xml = new System.Text.StringBuilder("<rss version=\"2.0\"><channel><title>Férias / teste</title><link>https://example.org/</link><description>Ensaios</description>");
            foreach (string k in new[] {"A","B","C"})
            {
                string path = Path.Combine(root, "Faixa " + k + ".mp3");
                File.Copy(sample,path);
                xml.Append("<item><title>Áudio " + k + "</title><enclosure url=\"" + System.Security.SecurityElement.Escape(new Uri(path).AbsoluteUri) + "\" type=\"audio/mpeg\" length=\"" + new FileInfo(path).Length + "\"/></item>");
            }
            File.WriteAllText(feed,xml.Append("</channel></rss>").ToString());
        }
        public int reports;
        public bool unavailable;
        public Task<string> Run(string exe,IEnumerable<string> args,CancellationToken token,Action<string> line=null,string working=null)
        {
            if (exe != tools.Yt) return runner.Run(exe,args,token,line,working);
            var argv = args.ToList();
            argv.Insert(0,"--enable-file-urls");
            argv[argv.Count-1] = new Uri(unavailable ? Path.Combine(root,"ausente.mp3") : argv.Last() == "https://example.org/playlist" ? feed : sample).AbsoluteUri;
            Action<string> callback = null;
            if (line != null) callback = s => { if (s.StartsWith("SF|")) reports++; line(s); };
            return runner.Run(exe,argv,token,callback,working);
        }
    }

    static async Task Audio(Track t)
    {
        using (var player = new Player(tools,runner))
        {
            player.Volume = 0;
            var open = new TaskCompletionSource<bool>();
            player.Opened += () => open.TrySetResult(true);
            player.Failed += ex => { Console.WriteLine(ex); open.TrySetResult(false); };
            player.Load(t);
            var first = await Task.WhenAny(open.Task,Task.Delay(13000));
            if (first != open.Task || !open.Task.Result) { Check(false,"MediaPlayer abrir " + t.Format); return; }
            player.Play(); await Task.Delay(950);
            double elapsed = player.Position;
            player.Pause(); await Task.Delay(300);
            double paused = player.Position;
            player.Position = 3; await Task.Delay(350);
            Console.WriteLine(t.Format + " duração=" + player.Duration + " posição=" + elapsed + " pausa=" + paused + " busca=" + player.Position);
            Check(elapsed > .15 && player.Duration >= 5.9,"MediaPlayer reproduzir " + t.Format + " (volume da instância em zero)");
            Check(Math.Abs(paused - elapsed) < .35 && Math.Abs(player.Position - 3) < .5,"Pausa e avanço " + t.Format);
        }
    }
    static async Task Integration(string mode)
    {
        using (var db = new Store())
        {
            var track = db.Cached()[sample];
            Check(track.Artist == "Tom sintético" && track.Album == "Verificação" && track.Seconds > 5 && track.Size > 0 && File.Exists(track.Art),"Metadados, duração, tamanho e capa reais");
            await Audio(track);
            var token = new CancellationTokenSource();
            var proc = runner.Run(tools.FF,new[] {"-v","error","-re","-f","lavfi","-i","sine=duration=40","-f","null","-"},token.Token);
            await Task.Delay(900);
            var sw = Stopwatch.StartNew(); token.Cancel();
            try { await proc; Check(false,"Cancelar processo FFmpeg"); }
            catch (OperationCanceledException) { Check(sw.ElapsedMilliseconds < 5000,"Cancelar processo FFmpeg em " + sw.ElapsedMilliseconds + " ms"); }
            var input = new LocalInput();
            var d = new Downloads(tools,input,db);
            foreach (var bad in new[] { "file:///c:/bad","javascript:hello","https://user:pwd@host.org/a","--exec cmd","http://a/\"\nwhoami" })
            {
                try { Paths.Url(bad); Check(false,"URL inválida"); }
                catch (ArgumentException) { Check(true,"Bloquear URL inválida ou credenciais"); }
            }
            Check(Paths.Clean("..\\CON: ?.mp3").IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && Paths.Clean("NUL.mp3") == "_NUL.mp3","Nomes reservados e caracteres inválidos");
            var entries = await d.Inspect("https://example.org/a?x=1&y=2",false,none);
            Check(entries.Count == 1 && entries[0].Title.Contains("água"),"Consulta real yt-dlp com fonte sintética local");
            var job = new Job { Source = entries[0], Folder = Path.Combine(root,"Baixadas & músicas"), Format = "MP3", Rate = 320, State = "Baixando" };
            var progress = new Progress<Action>(a => a());
            string state = await d.Download(job,progress);
            Check(state == "Concluído" && File.Exists(job.Output) && input.reports > 0,"Transferência pelo yt-dlp, progresso real, conversão e FFprobe");
            var modified = File.GetLastWriteTimeUtc(job.Output);
            Check(await d.Download(job,progress) == "Já existe" && modified == File.GetLastWriteTimeUtc(job.Output),"Preservar arquivo existente ao repetir URL");
            foreach (var fmt in new[] { "MP3","M4A","WAV","FLAC","OPUS" })
            {
                foreach (var rate in fmt == "MP3" ? new[] {128,192,256,320,0} : new[] {192})
                {
                    string path = Path.Combine(root,"cópia " + rate + "." + fmt.ToLowerInvariant());
                    await d.ConvertAudio(sample,path,track.Art,fmt,rate,null,entries[0],none);
                    var data = Json.Parse(await runner.Run(tools.Probe,new[] { "-v","error","-of","json","-show_entries","stream=codec_name,bit_rate,codec_type,duration:stream_disposition=attached_pic",path },none));
                    var a = data.Items("streams").First(x => x.Text("codec_type") == "audio");
                    var codec = a.Text("codec_name");
                    bool ok = codec == (fmt == "WAV" ? "pcm_s16le" : fmt == "M4A" ? "aac" : fmt.ToLowerInvariant()) && Display.Number(a.Text("duration")) >= 5.9;
                    if (fmt == "MP3" && rate>0) ok &= a.Text("bit_rate") == (rate * 1000).ToString();
                    if (fmt != "WAV") ok &= data.Items("streams").Any(x => x.Text("codec_type") == "video");
                    Check(ok,"Converter e sondar " + fmt + (fmt == "MP3" ? " " + QualityOption.Audio(rate).Short : "") + " · " + codec);
                    if (fmt == "OPUS") await Audio(new Track { FileName = path });
                }
            }

            using (var model = new Shell(db,tools,new Library(tools,db,runner),d,new Player(tools,runner)))
            {
                model.Link = "https://example.org/playlist";
                await model.InspectAsync();
                var preview = new MainWindow();
                preview.DataContext = model;
                await Render(preview,"previa",940,602);
                preview.Close();
                Check(model.Playlist && model.Entries.Count == 3 && model.Overlay == "Prévia" && model.Entries[2].Title == "Áudio C", "Playlist local RSS · leitura pelo yt-dlp e prévia");
                model.SelectAll.Execute("nenhuma");
                Check(model.Entries.All(e => !e.Selected),"Desmarcar todas");
                model.SelectAll.Execute("todas");
                model.Entries[1].Selected = false;
                model.AddJobs();
                Check(model.Jobs.Count == 2,"Seleção parcial e inclusão de vários downloads");
                model.Cancel.Execute(model.Jobs[1]);
                await model.Pending;
                Check(model.Jobs[0].State == "Concluído" && model.Jobs[1].State == "Cancelado","Concluir primeiro e cancelar segundo da fila");
                model.Retry.Execute(model.Jobs[1]);
                await model.Pending;
                foreach (var j in model.Jobs) Console.WriteLine(j.State + " " + j.Info);
                Check(model.Jobs.All(j => j.State == "Concluído" && File.Exists(j.Output)) && model.Mixes.Any(m => m.Name == "Férias _ teste" && m.Count == 2),"Tentar novamente e criar subpasta/playlist");
                Check(model.Filtered.Count == 3 && model.History.Count >= 2,"Biblioteca recursiva e histórico de downloads");
                model.Link = "https://example.org/playlist";
                await model.InspectAsync();
                model.AddJobs(); await model.Pending;
                Check(model.Jobs.Count == 5 && model.Jobs.Count(j => j.State == "Já existe") == 2 && model.Filtered.Count == 4, "Playlist completa sem repetir os dois arquivos já salvos");
                model.Page = "Início";
                var outro = new MainWindow(); outro.DataContext = model;
                await Render(outro,"completa"); outro.Close();
                model.Link = "https://example.org/track";
                await model.InspectAsync();
                input.unavailable = true; model.AddJobs(); await model.Pending;
                var failed = model.Jobs.Last();
                Check(failed.State == "Erro" && failed.Retryable && failed.Info.Length > 0,"Exibir erro real do yt-dlp com origem indisponível");
                input.unavailable = false;
                model.Retry.Execute(failed); await model.Pending;
                Check(failed.State == "Concluído" && File.Exists(failed.Output),"Recuperar item com falha após restaurar a origem");
                var external = Path.Combine(music,"importada #2.mp3");
                File.Copy(sample,external);
                for (int i=0; i<100 && !model.Filtered.Any(t => t.FileName == external); i++) await Task.Delay(100);
                Check(model.Filtered.Any(t => t.FileName == external),"Atualização automática ao adicionar arquivo local");
                model.Volume = 0;
                await model.OpenPaths(new[] { sample, external });
                for (int i=0;i<100 && model.Opening;i++) await Task.Delay(100);
                Check(model.Queue.Count == 2 && model.Playing && model.Current.FileName == sample, "Abrir duas músicas e iniciar a fila");
                model.Next.Execute(null);
                Check(model.Current.FileName == external,"Próxima faixa");
                model.Previous.Execute(null);
                Check(model.Current.FileName == sample,"Faixa anterior");
                model.ToggleRepeat.Execute(null); model.ToggleShuffle.Execute(null);
                Check(model.Repeating && model.Shuffle,"Ativar repetição e aleatório");
                model.Mute.Execute(null); Check(model.Volume > 0,"Restaurar volume da instância"); model.Volume = 0;
            }
            string checkFile = Path.Combine(root,"hash");
            File.WriteAllText(checkFile,"artigo");
            Tools.Verify(checkFile,Paths.Hash("artigo") + "  yt-dlp.exe",true);
            try { Tools.Verify(checkFile,new string('0',64),false); Check(false,"Verificação SHA-256"); }
            catch (InvalidDataException) { Check(true,"Validar e rejeitar SHA-256"); }
        }
    }
}
