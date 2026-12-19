using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using SoundFlow;

static partial class Tests
{
    sealed class VideoInput : IRunner
    {
        public string FileName,Feed;
        public int Reports,Active,Maximum;
        public async Task<string> Run(string exe,IEnumerable<string> args,CancellationToken token,Action<string> line=null,string working=null)
        {
            if(exe!=tools.Yt) return await runner.Run(exe,args,token,line,working);
            var argv=args.ToList();argv.Insert(0,"--enable-file-urls");
            argv[argv.Count-1]=new Uri(argv.Last()=="https://example.org/playlist.mp4"?Feed:FileName).AbsoluteUri;
            if(line==null)return await runner.Run(exe,argv,token,null,working);
            Maximum=Math.Max(Maximum,Interlocked.Increment(ref Active));
            try
            {
                return await runner.Run(exe,argv,token,s=>{if(s.StartsWith("SF|"))Interlocked.Increment(ref Reports);line(s);},working);
            }
            finally { Interlocked.Decrement(ref Active); }
        }
    }
    static async Task Video()
    {
        string movie=Path.Combine(root,"Noite & verão #1.mp4");
        string folder=Path.Combine(root,"Vídeos personalizados #1");
        await runner.Run(tools.FF,new[]{"-nostdin","-v","error","-f","lavfi","-i","testsrc2=size=640x360:rate=15:duration=18",
            "-f","lavfi","-i","sine=frequency=330:duration=18","-c:v","libx264","-pix_fmt","yuv420p","-preset","veryfast","-c:a","aac","-shortest","-n",movie},none);
        var input=new VideoInput{FileName=movie,Feed=Path.Combine(root,"Videos.xml")};
        var feed=new System.Text.StringBuilder("<rss version=\"2.0\"><channel><title>Descobertas</title><link>https://example.org/</link><description>Vídeos do teste</description>");
        for(int n=1;n<=2;n++)
        {
            string file=Path.Combine(root,"Noite "+n+".mp4");
            File.Copy(movie,file);
            feed.Append("<item><title>Teste de vídeo "+n+"</title><enclosure url=\""+System.Security.SecurityElement.Escape(new Uri(file).AbsoluteUri)+"\" type=\"video/mp4\" length=\""+new FileInfo(file).Length+"\"/></item>");
        }
        File.WriteAllText(input.Feed,feed.Append("</channel></rss>").ToString());
        var ui=new MainWindow();
        var uiShell=(Shell)ui.DataContext;
        uiShell.AudioFormat="MP3";
        var mp4=(RadioButton)ui.FindName("ChooseMP4");
        await Render(ui,"boas-vindas");
        mp4.SetCurrentValue(RadioButton.IsCheckedProperty,true);await Task.Delay(120);
        var quality=(ComboBox)ui.FindName("QualityPicker");
        Console.WriteLine("Formato "+uiShell.Format+" | quantidade "+uiShell.Choices.Count()+" | seleção "+quality.SelectedItem);
        Check(uiShell.IsVideo && uiShell.Quality.Value==1080 && uiShell.Choices.Count()==7 && quality.SelectedItem!=null && ((QualityOption)quality.SelectedItem).Value==1080,"Seleção vinculada de MP4 e preferência 1080p");
        await Render(ui,"Inicio-Vitra",1270,794);
        quality.SetCurrentValue(ComboBox.SelectedIndexProperty,2);
        await Task.Delay(60);
        Check(uiShell.Quality.Value==720,"Seletor altera o limite do download para 720p");
        quality.SetCurrentValue(ComboBox.SelectedIndexProperty,3);
        ((RadioButton)ui.FindName("ChooseAudio")).SetCurrentValue(RadioButton.IsCheckedProperty,true);
        await Task.Delay(60); Check(!uiShell.IsVideo && uiShell.Choices.Any(q=>q.Value==320),"Alternar de vídeo para opções de áudio");
        await Render(ui,"compacta",940,600);
        ui.Close();
        if (Environment.GetCommandLineArgs().Contains("toggle")) return;
        using(var db=new Store())
        {
            var d=new Downloads(tools,input,db);
            var test=new MainWindow();
            using(var vm=new Shell(db,tools,new Library(tools,db,runner),d,new Player(tools,runner)))
            {
                test.DataContext=vm;
                Directory.CreateDirectory(folder); await vm.SwitchVideoFolder(folder); vm.IsVideo=true; vm.Parallel=2;
                vm.Link="https://example.org/video.mp4";
                await vm.InspectAsync();
                Check(vm.Entries.Count==1 && vm.IsVideo && vm.Destination==folder,"Consulta de vídeo real com mídia sintética do próprio teste");
                var preview=Downloads.Parse(@"{""title"":""teste"",""formats"":[{""height"":360},{""height"":720},{""height"":1080,""has_drm"":true}]}","https://example.org/")[0];
                Check(preview.Heights.SequenceEqual(new[]{360,720}),"Resoluções por conteúdo, ignorando variantes marcadas com DRM");
                vm.Entries[0].Heights=preview.Heights;
                vm.Format="MP3";vm.Format="MP4";
                Check(vm.Quality.Value==720 && vm.Choices.Count()==3,"Filtrar resolução pela fonte na prévia de MP4");
                vm.CloseOverlay.Execute(null);
                Check(vm.Quality.Value==1080 && vm.Choices.Count()==7,"Restaurar preferência ao sair da prévia");
                vm.Link="https://example.org/playlist.mp4";
                await vm.InspectAsync();
                Check(vm.Entries.Count==2 && vm.Entries.All(e=>e.Selected && e.Playlist=="Descobertas"),"Leitura de playlist RSS real de vídeos com yt-dlp");
                vm.AddJobs();
                var first=vm.Jobs.First(j=>j.Source.Title=="Teste de vídeo 1");
                var second=vm.Jobs.First(j=>j.Source.Title=="Teste de vídeo 2");
                for(int n=0;n<250 && input.Reports==0;n++) await Task.Delay(100);
                await vm.Pending;
                Console.WriteLine(first.State+" | "+first.Info+" | "+second.State+" | "+second.Info);
                Check(input.Maximum==2 && first.State=="Concluído" && second.State=="Concluído","Dois itens MP4 em paralelo com FFmpeg e FFprobe");
                Check(first.ActualHeight==360 && first.Fallback.Length>0,"Resolução inferior informada sem ampliação");
                Check(vm.Videos.Count==2 && vm.Videos.All(v=>v.Height==360 && v.Width==640 && v.Seconds>17 && File.Exists(v.Art)),"Biblioteca MP4, duração, resolução e miniaturas 16:9");
                vm.Page="Início";await Render(test,"recentes-vitra");
                vm.Page="Vídeos";await Render(test,"galeria");
                var v1=vm.Videos.First();
                vm.StarVideo.Execute(v1); vm.OnlyVideoFavorites=true;
                Check(vm.VideoResults.Count==1,"Filtro de favoritos de vídeo");
                vm.OnlyVideoFavorites=false;vm.VideoSearch="inexistente";Check(!vm.HasVideos,"Pesquisa de vídeos");vm.VideoSearch="";
                vm.Cinema.Volume=0;vm.Watch.Execute(v1);
                for(int n=0;n<180 && !vm.Cinema.Playing;n++)await Task.Delay(100);
                await Task.Delay(900);
                Console.WriteLine("Vídeo "+vm.Cinema.Status+" tempo "+vm.Cinema.TimeText);
                Check(vm.Cinema.Playing && vm.Cinema.Surface!=null && vm.Cinema.Position>.1,"Abrir vídeo offline no player e avançar o relógio");
                vm.ControlVideo.Execute("play");
                vm.Cinema.Seek(1.1);vm.ControlVideo.Execute("forward");Check(!vm.Cinema.Playing && vm.Cinema.Position>10,"Pausar e avançar 10 s");
                vm.ControlVideo.Execute("rewind");Check(vm.Cinema.Position<2,"Retroceder 10 s");
                vm.Cinema.Speed=1.5;
                vm.ControlVideo.Execute("up");Check(vm.Cinema.Speed==1.5 && vm.Cinema.Volume>0,"Velocidade e volume do vídeo");
                vm.ControlVideo.Execute("mute");Check(vm.Cinema.Volume==0,"Silenciar vídeo");
                var sub=Path.Combine(root,"legenda.srt");
                File.WriteAllText(sub,"1\n00:00:02,000 --> 00:00:08,000\nLegenda de verificação\n");
                vm.Cinema.LoadCaptions(sub);vm.Cinema.Seek(5);
                Check(vm.Cinema.HasCaption && vm.Cinema.Caption=="Legenda de verificação","SRT local sincronizado com busca");
                await Render(test,"cinema");
                string vtt=Path.Combine(root,"legenda.vtt");
                File.WriteAllText(vtt,"WEBVTT\n\n00:02.000 --> 00:08.000\nAmanhecer\n");
                vm.Cinema.LoadCaptions(vtt);vm.Cinema.Seek(5);
                Check(vm.Cinema.Caption=="Amanhecer","WebVTT local em português");
                vm.ControlVideo.Execute("back");
                Check(!vm.Cinema.Active && vm.HasResume,"Voltar à biblioteca e continuar assistindo");
                await Render(test,"continuar");
                vm.Link="https://example.org/slow.mp4";await vm.InspectAsync();
                vm.Entries[0].Title="Pausa"; vm.Entries[0].Key="pause-test";
                vm.SpeedLimit=128; input.Reports=0; vm.AddJobs();
                var paused=vm.Jobs.Last();
                for(int n=0;n<180 && input.Reports<2;n++)await Task.Delay(100);
                vm.PauseJob.Execute(paused); await vm.Pending;
                Check(paused.State=="Pausado" && Directory.GetFiles(folder,"*.part",SearchOption.AllDirectories).Any(),"Pausa real durante transferência preserva arquivo parcial");
                db.Set("limit",0);
            }
            test.Close();
        }
        using(var db=new Store())
        using(var vm=new Shell(db,tools,new Library(tools,db,runner),new Downloads(tools,input,db),new Player(tools,runner)))
        {
            await vm.ScanVideos();
            Check(vm.VideoFolder==folder && vm.ContinueWatching.Count==1 && vm.ContinueWatching[0].Favorite && vm.Parallel==2,"Persistência de pasta, favoritos, limite e progresso em SQLite");
            var item=vm.ContinueWatching.First();
            vm.Cinema.Volume=0;vm.Watch.Execute(item);
            for(int n=0;n<150 && !vm.Cinema.Playing;n++)await Task.Delay(100);
            await Task.Delay(450);
            Check(vm.Cinema.Playing && vm.Cinema.Position>=4.5,"Retomar player do ponto salvo após reabrir");
            vm.Cinema.Close();
            var paused=vm.Jobs.Last();
            Check(paused.Resumable && paused.Source.Link!=null,"Recuperar a fila após reabertura");
            vm.ResumeJob.Execute(paused);
            await vm.Pending;
            Console.WriteLine("Retomada "+paused.State+" "+paused.Info);
            Check(paused.State=="Concluído" && File.Exists(paused.Output),"Continuar item interrompido até validação do MP4");
        }
    }
}
