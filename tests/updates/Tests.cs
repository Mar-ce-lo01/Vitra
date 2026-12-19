using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using SoundFlow;

static class Tests
{
    static string root=AppDomain.CurrentDomain.BaseDirectory;
    static Recovery app=new Recovery(Path.Combine(root,"installed"));
    static string marker=Path.Combine(app.Root,Recovery.Marker);
    static string helper=Path.Combine(app.Root,Recovery.Helper);
    static string zip=Path.Combine(root,Release.Package);
    static int count;
    static void Ok(bool pass,string title)
    {
        if(!pass)throw new Exception(title);
        Console.WriteLine("OK "+(++count)+" "+title);
    }
    static void Manifest()
    {
        File.WriteAllLines(marker,new[]{"Vitra.exe","Vitra.exe.config",Recovery.Helper,
            @"tools\yt-dlp.exe",@"tools\ffmpeg.exe",@"tools\ffprobe.exe"}.Select(name=>{
                var hash=Recovery.Hash(Path.Combine(app.Root,name));
                return name+"|"+string.Join("-",Enumerable.Range(0,32).Select(i=>hash.Substring(2*i,2)));
            }));
    }
    static string Row(string version,long size)
    {
        string url=Release.History+"/download/v"+version+"/";
        return "{\"tag_name\":\"v"+version+"\",\"body\":\"Novidades\",\"draft\":false,\"prerelease\":false,\"assets\":["+
            string.Join(",",new[]{Release.Package,Release.Checks}.Select(name=>"{\"name\":\""+name+"\",\"size\":"+size+
                ",\"state\":\"uploaded\",\"browser_download_url\":\""+url+name+"\"}"))+"]}";
    }
    sealed class Source:HttpMessageHandler
    {
        internal string fault="";
        internal int downloads;
        internal byte[] bytes=File.ReadAllBytes(zip);
        internal string sum=Recovery.Hash(zip);
        internal string version="3.0.0";
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            string url=request.RequestUri.AbsoluteUri;
            var response=new HttpResponseMessage(HttpStatusCode.OK);
            if(url.StartsWith("https://api.github.com/repos/Mar-ce-lo01/Vitra/releases?"))
                response.Content=new StringContent("["+Row(version,bytes.Length)+"]");
            else if(url.EndsWith(Release.Checks))response.Content=new StringContent((fault=="sha"?new string('0',64):sum)+"  "+Release.Package);
            else if(url.EndsWith(Release.Package))
            {
                downloads++;
                if(fault=="redirect"){response.StatusCode=HttpStatusCode.Redirect;response.Headers.Location=new Uri("https://example.org/file");}
                else if(fault=="cut")response.Content=new ByteArrayContent(bytes.Take(50).ToArray());
                else if(fault=="bytes")response.Content=new ByteArrayContent(new byte[bytes.Length]);
                else response.Content=new ByteArrayContent(bytes);
            }
            else throw new Exception("unexpected request");
            return Task.FromResult(response);
        }
    }
    static async Task Reject(Func<Task> action,string label)
    {
        string before=Recovery.Hash(app.Exe);
        try{await action();}
        catch(Exception ex)
        {
            Ok(before==Recovery.Hash(app.Exe) && !app.Pending,label+" · "+ex.GetType().Name);
            return;
        }
        throw new Exception(label);
    }
    static string Stage(string version)
    {
        string dir=app.NewStage();
        File.Copy(Path.Combine(root,version,"Vitra.exe"),Path.Combine(dir,"candidate.bin"));
        return app.Prepare(dir,false,Recovery.Hash(Path.Combine(dir,"candidate.bin")));
    }
    static Process Spawn(string file,string args)
    {
        return Process.Start(new ProcessStartInfo(file,args){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=app.Root});
    }
    static async Task WaitProcess(Process p,int code)
    {
        using(p)
        {
            var handle=p.Handle;
            for(int i=0;i<600 && !p.HasExited;i++)
            {
                p.Refresh();
                if(p.MainWindowHandle!=IntPtr.Zero)p.CloseMainWindow();
                await Task.Delay(100);
            }
            if(!p.HasExited || p.ExitCode!=code)throw new Exception("processo inesperado "+p.Id);
        }
    }
    static async Task CloseTrial()
    {
        for(int i=0;i<100;i++)
        {
            foreach(var p in Process.GetProcessesByName("Vitra"))
            {
                try
                {
                    if(!app.Exe.Equals(p.MainModule.FileName,StringComparison.OrdinalIgnoreCase) || p.MainWindowHandle==IntPtr.Zero)continue;
                    await WaitProcess(p,0);
                    return;
                }
                catch(InvalidOperationException){}
            }
            await Task.Delay(100);
        }
        throw new Exception("janela isolada ausente");
    }
    static async Task Verify(bool online)
    {
        File.WriteAllText(Path.Combine(app.Root,"portable.flag"),"1");
        Paths.Root=Directory.CreateDirectory(Path.Combine(app.Root,"Dados")).FullName;
        string personal=Path.Combine(app.Root,"minha música.mp3");
        File.WriteAllText(personal,"personal");
        using(var db=new Store())
        {
            db.Set("folder",Directory.CreateDirectory(Path.Combine(root,"music")).FullName);
            db.Set("videoFolder",Directory.CreateDirectory(Path.Combine(root,"videos")).FullName);
            db.Set("close","Encerrar");db.Set("guide","done");db.Set("rate",256);
            var t=new Track{FileName=personal,Favorite=true,Title="Preservar"};
            db.Save(t);db.Favorite(t);db.Include("Lista",personal);db.Record("Teste","Teste",personal);
        }
        string stable=Row("2.0.0",123);
        var r=Release.Latest("["+stable+","+Row("3.1.0-beta",1)+","+Row("9.0.0",1).Replace("\"draft\":false","\"draft\":true")+
            ","+Row("7.0.0",1).Replace("\"prerelease\":false","\"prerelease\":true")+","+Row("1.0.0",1)+"]");
        Ok(r.Version.ToString()=="2.0.0" && r.Compatible,"Somente versões estáveis");
        Ok(!Release.Latest("["+stable.Replace("Mar-ce-lo01","outro")+"]").Compatible,"Origem incorreta");
        if(online)using(var live=new ReleaseClient())
        {
            var result=await live.Check(CancellationToken.None);
            Ok(result.Version>=new Version("2.0.0"),"Consulta oficial · "+result.Version);
        }
        File.Copy(Path.Combine(root,"2.9.0","Vitra.exe"),app.Exe,true);
        Manifest();app.CheckInstall();
        await Reject(()=>Task.Run(()=>Recovery.VersionOf(Path.Combine(root,"3.3.0","Vitra.exe"))),"Recusar arquitetura x86");
        await Reject(()=>Task.Run(()=>app.Space(long.MaxValue)),"Espaço insuficiente");
        foreach(string fault in new[]{"cut","sha","bytes","redirect","zip","metadata"})
        {
            var src=new Source{fault=fault};
            if(fault=="zip")
            {
                src.bytes=new byte[100];
                File.WriteAllBytes(Path.Combine(root,"bad"),src.bytes);src.sum=Recovery.Hash(Path.Combine(root,"bad"));
            }
            if(fault=="metadata")src.version="3.3.0";
            using(var client=new ReleaseClient(src))
                await Reject(async ()=>{await client.Download(await client.Check(CancellationToken.None),app,x=>{},CancellationToken.None);},fault);
        }
        string id;
        double progress=0;
        using(var client=new ReleaseClient(new Source()))
            id=await client.Download(await client.Check(CancellationToken.None),app,x=>progress=x,CancellationToken.None);
        Ok(progress==100,"Download e verificação de pacote real");
        var original=Recovery.Hash(app.Exe);
        try{app.Apply(id,()=>{throw new IOException("falha após a troca");},()=>true);}
        catch(IOException){app.Recover("falha injetada");}
        Ok(!app.Pending && Recovery.Hash(app.Exe)==original,"Restauração após troca parcial");
        await WaitProcess(Spawn(Path.Combine(root,"Testes.exe"),"crash "+id),42);
        Ok(app.Pending && Recovery.Hash(app.Exe)!=original,"Processo encerrado no meio da troca");
        byte[] helperBytes=File.ReadAllBytes(helper);
        File.WriteAllText(helper,"corrompido");
        bool denied=false;
        try{app.ResumePending();}
        catch(InvalidDataException){denied=true;}
        finally{File.WriteAllBytes(helper,helperBytes);}
        Ok(denied && app.Pending,"Auxiliar alterado recusado antes de iniciar a recuperação");
        await WaitProcess(Spawn(helper,"--watch 2147483647"),0);
        Ok(!app.Pending && Recovery.Hash(app.Exe)==original,"Recuperação independente da interface");
        await WaitProcess(Spawn(helper,"--apply "+id+" 2147483647"),0);
        Ok(app.CanRestore() && Recovery.Hash(app.Exe)==Recovery.Hash(Path.Combine(root,"Vitra.exe")) &&
            Directory.GetFiles(app.Root,"Vitra.exe",SearchOption.AllDirectories).Length==1,"Atualização e confirmação de inicialização real");
        await CloseTrial();
        string restore=app.PrepareRestore();
        app.Apply(restore,null,()=>true);
        Ok(Recovery.Hash(app.Exe)==original && !app.Pending,"Restauração manual para a versão anterior");
        await WaitProcess(Spawn(helper,"--apply "+id+" 2147483647"),0);
        await CloseTrial();
        string backup=app.Previous();
        byte[] originalCopy=File.ReadAllBytes(backup);
        File.WriteAllText(backup,"dano");
        Ok(!app.CanRestore(),"Backup danificado indisponível");
        File.WriteAllBytes(backup,originalCopy);
        Ok(app.CanRestore(),"Backup íntegro e compatível disponível");
        string current=Recovery.Hash(app.Exe);
        var failure=Stage("3.1.0");
        await WaitProcess(Spawn(helper,"--apply "+failure+" 2147483647"),1);
        Ok(!app.Pending && current==Recovery.Hash(app.Exe) && app.Blocked(new Version("3.1.0")),
            "Executável que encerra sem confirmar restaura versão funcional");
        await CloseTrial();
        using(var db=new Store())
        {
            Ok(db.Get("rate","")=="256" && db.Cached()[personal].Favorite && db.History().Count==1 &&
                db.Members("Lista").Single()==personal && File.ReadAllText(personal)=="personal","Dados após reiniciar");
            await Ui(db);
        }
        using(var db=new Store())
        {
            Ok(db.Get("automaticUpdates","")=="1","Preferência persistida");
            typeof(Store).GetMethod("Query",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                .Invoke(db,new object[]{"PRAGMA user_version=99",new string[0]});
        }
        Ok(!app.CanRestore(),"Bloqueio de restauração com dados incompatíveis");
    }
    static async Task Ui(Store db)
    {
        var tools=new Tools();tools.Detect(new[]{Path.Combine(app.Root,"tools")});
        var runner=new Processes();
        using(var vm=new Shell(db,tools,new Library(tools,db,runner),new Downloads(tools,runner,db),new Player(tools,runner)))
        {
            vm.recovery=app;
            var src=new Source();
            vm.Connect=()=>new ReleaseClient(src);
            await vm.Update(true,false,false);
            Ok(!vm.Available && vm.UpdateText.Contains("atualizado"),"Sem atualização");
            src.version="3.2.0";
            await vm.Update(true,false,false);
            Ok(vm.Available && vm.ReleaseNotes=="Novidades" && src.downloads==0,"Consulta manual sem download");
            vm.ConfirmUpdate=s=>false;
            await vm.Update(false,false,false);
            Ok(src.downloads==0,"Recusa manual");
            vm.ConfirmUpdate=s=>true;
            await vm.Update(false,false,false);
            Ok(src.downloads==1 && !app.Pending && vm.UpdateText.Contains("incompatíveis"),"Modo manual rejeita contrato inválido");
            await vm.Update(true,true,false);
            Ok(src.downloads==1,"Automático desligado");
            vm.Automatic=true;
            while(vm.Updating)await Task.Delay(100);
            Ok(src.downloads==2,"Automático ligado");
            string path=Path.Combine(root,"available.zip");
            using(var pack=ZipFile.Open(path,ZipArchiveMode.Create))
            {
                pack.CreateEntryFromFile(Path.Combine(root,src.version,"Vitra.exe"),"Vitra.exe");
                using(var writer=new StreamWriter(pack.CreateEntry("compatibility.txt").Open()))
                    writer.WriteLine(app.Contract(new Version(src.version)));
            }
            src.sum=Recovery.Hash(path);
            src.bytes=File.ReadAllBytes(path);
            int ready=0,closed=0;
            vm.StartRecovery=id=>{if(File.Exists(Path.Combine(app.State,id,"previous.bin")))ready++;};
            vm.CloseForUpdate=()=>closed++;
            await vm.Update(true,false,false);
            await vm.Update(false,false,false);
            Ok(ready==1 && closed==1,"Confirmação manual prepara backup e solicita a troca");
            vm.Jobs.Add(new Job{State="Baixando"});
            var automatic=vm.Update(true,true,false);
            for(int n=0;n<300 && vm.Updating && !vm.UpdateText.StartsWith("Aguardando");n++)await Task.Delay(100);
            await Task.Delay(600);
            Ok(vm.InUse && ready==1 && !automatic.IsCompleted && vm.UpdateText.StartsWith("Aguardando"),"Aguardando a fila");
            vm.Jobs.Clear();
            typeof(Shell).GetProperty("Playing").SetValue(vm,true,null);
            await Task.Delay(600);
            Ok(vm.InUse && ready==1 && !automatic.IsCompleted,"Aguardando música em reprodução");
            typeof(Shell).GetProperty("Playing").SetValue(vm,false,null);
            typeof(VideoSession).GetField("current",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)
                .SetValue(vm.Cinema,new VideoItem());
            await Task.Delay(600);
            Ok(vm.InUse && ready==1 && !automatic.IsCompleted,"Aguardando vídeo aberto");
            typeof(VideoSession).GetField("current",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)
                .SetValue(vm.Cinema,null);
            await automatic;
            Ok(!vm.InUse && ready==2 && closed==2,"Troca automática solicitada ao liberar a sessão");
            vm.Page="Configurações";vm.Link="https://example.org/privado";vm.SaveSession();vm.Page="Início";vm.Link="";vm.RestoreSession();
            Ok(vm.Page=="Configurações" && vm.Link.EndsWith("privado") && !db.Get("updateSession","").Contains("privado"),"Sessão protegida");
        }
    }
    [STAThread] static int Main(string[] args)
    {
        if(args[0]=="crash"){app.Apply(args[1],()=>Environment.Exit(42),()=>false);return 1;}
        var wpf=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        int result=1;
        wpf.Startup+=async (s,e)=>{
            try{await Verify(bool.Parse(args[0]));result=0;}
            catch(Exception ex){Console.WriteLine(ex);}
            finally{wpf.Shutdown();}
        };
        wpf.Run();return result;
    }
}
