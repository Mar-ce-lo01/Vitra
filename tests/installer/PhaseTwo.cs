using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

static partial class Setup
{
    static void Check(bool ok,string label)
    {
        if(!ok)throw new Exception(label);
        Console.WriteLine("OK   "+label);
    }

    // Only start the installed binary with a dedicated portable profile.
    static void StartIsolated()
    {
        File.WriteAllText(Path.Combine(folder,"portable.flag"),"1");
        SoundFlow.Paths.Root=Path.Combine(folder,"Dados");
        using(var db=new SoundFlow.Store())
        {
            db.Set("folder",Directory.CreateDirectory(Path.Combine(folder,"Audio")).FullName);
            db.Set("videoFolder",Directory.CreateDirectory(Path.Combine(folder,"Video")).FullName);
            db.Set("close","Encerrar");
        }
        Launch();
        for(int i=0;i<150;i++)
        {
            System.Threading.Thread.Sleep(100);
            var copies=Process.GetProcessesByName("Vitra").Where(p=>{
                try{return string.Equals(p.MainModule.FileName,target,StringComparison.OrdinalIgnoreCase);}
                catch(System.ComponentModel.Win32Exception){return false;}
                catch(InvalidOperationException){return false;}
            }).ToArray();
            if(copies.Length==0 || copies[0].MainWindowHandle==IntPtr.Zero)continue;
            using(var process=copies.Single())
            {
                System.Threading.Thread.Sleep(5000);
                Check(process.Handle!=IntPtr.Zero && process.Responding && process.CloseMainWindow() &&
                    process.WaitForExit(15000) && process.ExitCode==0,
                    "Uma janela real do Vitra com perfil isolado, encerrada normalmente");
                return;
            }
        }
        throw new Exception("O Vitra isolado não abriu.");
    }

    static void Click(string failure=null,bool open=false)
    {
        var view=LoadView();
        Check(((TextBlock)view.FindName("VersionLabel")).Text=="Vitra 3.0.0","Versão no assistente");
        int starts=0;
        bool closed=false,activity=false,measured=false,installing=false;
        view.Closed+=(s,e)=>closed=true;
        Bind(view,()=>{
            if(!File.Exists(target))throw new IOException("Executável ausente");
            starts++;
            if(open)StartIsolated();
        });
        var button=(Button)view.FindName("InstallButton");
        var status=(TextBlock)view.FindName("Status");
        var bar=(ProgressBar)view.FindName("Activity");
        Check((string)button.Content==(Ours?"Atualizar":"Instalar"),"Ação inicial · "+button.Content);
        var update=report;
        report=(name,percent)=>{
            update(name,percent);
            view.Dispatcher.Invoke(new Action(()=>{
                if(bar.Visibility!=Visibility.Visible || view.IsEnabled || !status.Text.StartsWith(name))
                    throw new Exception("Estado da janela durante a instalação");
                if(!percent.HasValue && bar.IsIndeterminate && !status.Text.Contains("%"))activity=true;
                if(percent>0 && percent<100 && !bar.IsIndeterminate && bar.Value==percent && status.Text.Contains("%"))measured=true;
                if(name=="Instalando o Vitra")installing=true;
            }));
        };
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var frame=new DispatcherFrame();
        var timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(20) };
        var deadline=DateTime.UtcNow.AddMinutes(3);
        timer.Tick+=(s,e)=>{if(closed || view.IsEnabled || DateTime.UtcNow>=deadline)frame.Continue=false;};
        timer.Start();
        Dispatcher.PushFrame(frame);
        timer.Stop();
        report=null;
        if(failure==null)
        {
            Check(closed && starts==1,"Fechamento e uma chamada de abertura após clique duplo · "+status.Text);
            Check(activity && measured && installing,"Atividade, porcentagem medida e etapa de instalação");
        }
        else
        {
            Check(!closed && view.IsEnabled && starts==0 && bar.Visibility==Visibility.Collapsed &&
                status.Text.StartsWith(failure+" — ") && status.Text.EndsWith(recovery),
                "Falha sem abertura, com orientação · "+failure);
            view.Close();
        }
    }

    static void Previous(string installer)
    {
        Directory.CreateDirectory(folder);
        var lines=new System.Collections.Generic.List<string>();
        using(var stream=Assembly.LoadFile(installer).GetManifestResourceStream("Vitra.zip"))
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))
        foreach(var item in zip.Entries)
        {
            string name=item.FullName.Replace('/','\\');
            if(!Allowed.Contains(name))throw new InvalidDataException(name);
            string path=Path.Combine(folder,name);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using(var input=item.Open())
            using(var output=File.Create(path))input.CopyTo(output);
            lines.Add(name+"|"+Digest(path));
        }
#if PUBLIC
        var tools=new System.Text.StringBuilder();
        DownloadTools(folder,tools);
        lines.AddRange(tools.ToString().Split(new[]{Environment.NewLine},StringSplitOptions.RemoveEmptyEntries));
        var verified=File.ReadAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"manifesto-2.txt"));
        Check(verified.OrderBy(s=>s).SequenceEqual(lines.OrderBy(s=>s)),"Conteúdo idêntico ao instalado pelo pacote público 2.0.0");
#endif
        File.WriteAllLines(Path.Combine(folder,Marker),lines);
        Links(true);
        Check(AssemblyName.GetAssemblyName(target).Version.ToString()=="2.0.0.0","Pacote anterior do Vitra 2.0");
    }

    // Run the original store code from a separate copy so the installer can replace the executable.
    static void SeedPrevious()
    {
        string copy=Path.Combine(Path.GetDirectoryName(folder),"Vitra-2.exe");
        File.Copy(target,copy);
        var old=Assembly.LoadFile(copy);
        old.GetType("SoundFlow.Paths").GetField("Root").SetValue(null,SoundFlow.Paths.Root);
        var store=old.GetType("SoundFlow.Store");
        using(var db=(IDisposable)Activator.CreateInstance(store))
        {
            Action<string,object[]> call=(name,args)=>store.GetMethod(name).Invoke(db,args);
            call("Set",new object[]{"folder",Path.Combine(folder,"Audio")});
            call("Set",new object[]{"videoFolder",Path.Combine(folder,"Video")});
            call("Set",new object[]{"rate",256});
            call("Set",new object[]{"close","Encerrar"});
            var track=old.GetType("SoundFlow.Track");
            object song=Activator.CreateInstance(track);
            track.GetProperty("FileName").SetValue(song,"teste.mp3");
            track.GetProperty("Title").SetValue(song,"Teste");
            track.GetProperty("Favorite").SetValue(song,true);
            call("Save",new[]{song});call("Favorite",new[]{song});
            call("Include",new object[]{"Mix","teste.mp3"});
            call("Record",new object[]{"Teste","Teste","teste.mp3"});
            var video=old.GetType("SoundFlow.VideoItem");
            object movie=Activator.CreateInstance(video);
            video.GetProperty("FileName").SetValue(movie,"pessoal.mp4");
            video.GetField("Seconds").SetValue(movie,90.0);
            video.GetProperty("Favorite").SetValue(movie,true);
            video.GetProperty("Position").SetValue(movie,42.0);
            call("SaveVideo",new[]{movie});call("SavePosition",new[]{movie});call("StarVideo",new[]{movie});
        }
    }

    public static int Test(string previous)
    {
        verifying=true;
        var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
        var root=AppDomain.CurrentDomain.BaseDirectory;
        report=(name,value)=>{if(value.HasValue)throw new Exception("Porcentagem sem tamanho");};
        Stage("Teste");
        Transfer(new MemoryStream(new byte[256]),Stream.Null,-1);
        report=null;
        Check(true,"Transferência sem tamanho não produz porcentagem");
        folder=Path.Combine(root,"nova","Vitra");
        Click(open:true);
        Check(Files(folder).All(p=>Digest(Path.Combine(folder,p.Key))==p.Value),"Instalação limpa íntegra");
        Uninstall();

        folder=Path.Combine(root,"atualização","Vitra");
        Previous(previous);
        string original=Digest(target),marker=Path.Combine(folder,Marker),oldMarker=Digest(marker);
        string personal=Path.Combine(folder,"pessoal.mp4");
        File.WriteAllText(personal,"preservar");
        SoundFlow.Paths.Root=Path.Combine(folder,"Dados");
        SeedPrevious();
        string data=Path.Combine(SoundFlow.Paths.Root,"soundflow.sqlite"),before=Digest(data);
        using(File.Open(marker,FileMode.Open,FileAccess.Read,FileShare.Read))
            Click("Instalando o Vitra");
        Check(Digest(marker)==oldMarker && Files(folder).All(p=>Digest(Path.Combine(folder,p.Key))==p.Value),
            "Bloqueio durante a substituição restaura todos os arquivos 2.0");
        Check(before==Digest(data),"Reversão mantém o banco 2.0 intacto");
        var alternative=Path.Combine(root,"alternativa");
        folder=Choose(folder,null,alternative);
        Click();
        Check(Digest(target)!=original && !Directory.Exists(alternative) &&
            Directory.GetFiles(Path.GetDirectoryName(folder),Marker,SearchOption.AllDirectories).Length==1 &&
            Directory.GetFiles(Programs,"*.lnk").Length==1 && Directory.GetFiles(Desktop,"*.lnk").Length==1,
            "Atualização no lugar, um manifesto e um atalho por pasta");
        Check(before==Digest(data) && File.ReadAllText(personal)=="preservar","Banco e arquivo pessoal idênticos");
        Check(AssemblyName.GetAssemblyName(target).Version.ToString()=="3.0.0.0","Executável atualizado para 3.0.0");
        using(var db=new SoundFlow.Store())
        {
            Check(db.Get("folder","")==Path.Combine(folder,"Audio") && db.Get("videoFolder","")==Path.Combine(folder,"Video") &&
                db.Get("rate","")=="256" && db.Get("guide","")!="pending","Pastas e qualidade originais sem repetir o guia");
            Check(db.Cached()["teste.mp3"].Favorite && db.Members("Mix").Single()=="teste.mp3" &&
                db.History().Count==1,"Biblioteca de áudio, favorito, playlist e histórico");
            var video=db.Videos()["pessoal.mp4"];
            Check(video.Favorite && video.CanResume && video.Position==42,"Biblioteca de vídeo, favorito e posição");
        }
        StartIsolated();
        var pending=Path.Combine(Directory.CreateDirectory(folder+".vitra-recovery").FullName,"pending");
        File.WriteAllText(pending,"teste");
        Click("Verificando a pasta de instalação");
        File.Delete(pending);
        Uninstall();
        Check(File.Exists(data) && File.ReadAllText(personal)=="preservar","Remoção mantém banco e mídia");
        folder=Path.Combine(root,"atalhos","Vitra");
        Directory.CreateDirectory(Path.GetDirectoryName(folder));
        File.WriteAllText(Desktop,"bloqueado");
        Click("Criando atalhos");
        Check(Ours && File.Exists(target),"Instalação reconhecida após erro nos atalhos");
        Uninstall();
        return 0;
    }
}

static class PhaseTwo
{
    [STAThread] public static int Main(string[] args)
    {
        try{return Setup.Test(args[0]);}
        catch(Exception error){Console.Error.WriteLine(error);return 1;}
    }
}
