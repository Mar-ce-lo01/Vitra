using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SoundFlow;

static partial class Tests
{
    // Delay only the second local video. All media processing uses the real executables.
    sealed class PhaseRunner : IRunner
    {
        public string LocalSource;
        public readonly TaskCompletionSource<bool> Release=new TaskCompletionSource<bool>();
        public int Transfers;
        public bool InjectError;
        public async Task<string> Run(string exe,IEnumerable<string> args,CancellationToken token,
            Action<string> line=null,string working=null)
        {
            var argv=args.ToList();
            if(exe==tools.Yt)
            {
                if(argv.Last()=="https://example.org/second")await Release.Task;
                if(LocalSource!=null)
                {
                    argv.Insert(0,"--enable-file-urls");
                    argv[argv.Count-1]=new Uri(LocalSource).AbsoluteUri;
                }
                if(line!=null)
                {
                    Transfers++;
                    Check(Directory.Exists(working),"Pasta temporária criada antes de iniciar yt-dlp");
                    if(InjectError)
                    {
                        var failure=new IOException("HTTP Error 429 https://example.org/privado?token=teste Cookie: exemplo "+working);
                        failure.Data["ExitCode"]=1;
                        throw failure;
                    }
                }
            }
            string name=Path.GetFileNameWithoutExtension(exe);
            Console.WriteLine("Início · "+name);
            try
            {
                var result=await runner.Run(exe,argv,token,line,working);
                Console.WriteLine("Saída 0 · "+name);
                return result;
            }
            catch(Exception ex)
            {
                Console.WriteLine("Falha · "+name+" · "+ex.GetType().Name);
                throw;
            }
        }
    }

    static async Task CheckMovie(Shell vm,string path)
    {
        await vm.OpenMedia(path);
        for(int n=0;n<120 && vm.Cinema.Position<.15;n++)await Task.Delay(100);
        Check(vm.Cinema.Current.FileName==path && vm.Cinema.Playing && vm.Cinema.Position>.1,
            "Player interno abre o MP4 e o relógio avança");
        vm.Cinema.Close();
    }

    static Shell CreatePhaseShell(Store db,IRunner input)
    {
        return new Shell(db,tools,new Library(tools,db,runner),new Downloads(tools,input,db),new Player(tools,runner));
    }

    static async Task PhaseOne(bool online)
    {
        Paths.Root=Directory.CreateDirectory(Path.Combine(root,"Perfil")).FullName;
        tools.Detect();
        var input=new PhaseRunner();
        string videos=Path.Combine(root,"Vídeos escolhidos");
        if(!online)
        {
            input.LocalSource=Path.Combine(root,"Mídia própria.mp4");
            await runner.Run(tools.FF,new[]{"-v","error","-f","lavfi","-i","testsrc2=size=320x180:rate=12:duration=8",
                "-f","lavfi","-i","sine=frequency=440:duration=8","-c:v","libx264","-pix_fmt","yuv420p","-c:a","aac","-n",input.LocalSource},none);
        }
        string audioPath,videoPath;
        using(var db=new Store())
        {
            Directory.CreateDirectory(music); Directory.CreateDirectory(videos);
            db.Set("folder",music); db.Set("videoFolder",videos);
            db.Set("volume",0);db.Set("videoVolume",0);
            using(var vm=CreatePhaseShell(db,input))
            {
                if(online)await vm.Initialize();
                else await vm.SwitchVideoFolder(videos);
                Console.WriteLine("MP3 · pasta inicial existe = "+Directory.Exists(music));
                vm.Format="MP3";vm.Rate=320;vm.Link=online?url:"https://example.org/audio";
                await vm.InspectAsync();
                vm.AddJobs();
                var audio=vm.Jobs.Single();
                await vm.Pending;
                Console.WriteLine("MP3 · primeira tentativa = "+audio.State+" · chamadas de transferência = "+input.Transfers);
                Check(audio.State=="Concluído" && input.Transfers==1 && audio.Rate==320 &&
                    audio.Folder==music && File.Exists(audio.Output) && Path.GetDirectoryName(audio.Output)==music,
                    "MP3 na primeira tentativa no destino configurado");
                audioPath=audio.Output;
                if(File.Exists(audioPath))
                {
                    await vm.OpenMedia(audioPath);
                    for(int i=0;i<120 && vm.Position<.15;i++)await Task.Delay(100);
                    Check(vm.Playing && vm.Position>.1,"MP3 reproduzido no Vitra");
                    if(vm.Playing)vm.PlayPause.Execute(null);
                }

                vm.IsVideo=true;
                vm.Link=online?"https://media.w3.org/2010/05/sintel/trailer.mp4":"https://example.org/first";
                await vm.InspectAsync();
                if(!online)vm.Entries.Add(new Entry{Title="Segundo",Key="second",Link="https://example.org/second"});
                vm.AddJobs();
                vm.Page="Vídeos";
                var first=vm.Jobs.First(j=>j.Video);
                for(int i=0;i<900 && first.Active;i++)await Task.Delay(100);
                videoPath=first.Output;
                Check(first.State=="Concluído" && first.Folder==videos && File.Exists(videoPath) &&
                    Path.GetDirectoryName(videoPath)==videos,"Destino MP4, caminho final e arquivo real coincidem");
                if(!online)
                {
                    for(int i=0;i<80 && !vm.VideoResults.Any(v=>v.FileName==videoPath);i++)await Task.Delay(100);
                    bool indexed=db.Videos().ContainsKey(videoPath);
                    bool listed=vm.VideoResults.Any(v=>v.FileName==videoPath);
                    Console.WriteLine("Fila ativa = "+vm.Busy+" · índice = "+indexed+" · lista = "+listed);
                    Check(vm.Busy && indexed && listed,"MP4 visível antes do fim da fila");
                    input.Release.TrySetResult(true);
                }
                await vm.Pending;
                Check(vm.VideoResults.Count(v=>v.FileName==videoPath)==1,"MP4 na lista sem reiniciar ou duplicar");
                await CheckMovie(vm,videoPath);
                foreach(var folder in new[]{music,Directory.CreateDirectory(Path.Combine(root,"Externa")).FullName})
                {
                    string path=Path.Combine(folder,"Fora.mp4");
                    File.Copy(videoPath,path);
                    File.Copy(videoPath,Path.Combine(folder,"Vizinho.mp4"));
                    await CheckMovie(vm,path);
                    await vm.Rescan();
                    Check(File.Exists(path) && !db.Cached().ContainsKey(path) && !vm.VideoResults.Any(v=>v.FileName==path)
                        && !db.Videos().ContainsKey(Path.Combine(folder,"Vizinho.mp4")),
                        "MP4 externo preservado, sem cadastro musical nem varredura da pasta");
                }
            }
        }
        using(var db=new Store())
        using(var vm=CreatePhaseShell(db,input))
        {
            await vm.Initialize();
            Check(vm.VideoFolder==videos && vm.Folder==music && vm.Filtered.Count==1 &&
                vm.Filtered.Single().FileName==audioPath && vm.VideoResults.Count==(online?1:2) &&
                vm.VideoResults.Count(v=>v.FileName==videoPath)==1,"Reabertura preserva os destinos e os itens sem duplicação");
            if(!online)await CheckDiagnostic(vm,db,input);
        }
    }

    // A controlled fault tests redaction and manual retry, not the reported intermittent failure.
    static async Task CheckDiagnostic(Shell vm,Store db,PhaseRunner input)
    {
        vm.Format="MP3";vm.Rate=320;vm.Link="https://example.org/diagnostic";
        await vm.InspectAsync();
        vm.Entries[0].Title="Diagnóstico";vm.Entries[0].Key="diagnostic";
        int before=input.Transfers;
        input.InjectError=true;
        vm.AddJobs();await vm.Pending;
        var job=vm.Jobs.Last();
        var log=File.ReadAllText(Path.Combine(Paths.Root,"Logs","soundflow.log"));
        var recorded=db.RestoreJobs().Last().Info;
        Check(job.State=="Erro" && input.Transfers==before+1 && job.Info.Contains("Transferência (yt-dlp)") &&
            job.Info.Contains("Limite de solicitações") && job.Info.Contains("saída 1") && recorded==job.Info &&
            log.Contains(job.Info) && !new[]{"example.org","token=","Cookie:",root}.Any(x=>(log+job.Info).Contains(x)),
            "Falha injetada · etapa e código sem dados privados nem nova tentativa automática");
        var link=job.Source.Link;
        input.InjectError=false;
        vm.Retry.Execute(job);await vm.Pending;
        Check(job.State=="Concluído" && input.Transfers==before+2 && job.Source.Link==link &&
            job.Rate==320 && job.Folder==music && File.Exists(job.Output),"Reinício explícito da falha injetada mantém os parâmetros");
    }
}
