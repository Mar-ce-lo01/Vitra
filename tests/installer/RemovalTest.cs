using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using SoundFlow;

// These three doubles are compiled only into this test, including its temporary
// child. They never resolve the user's real registration, desktop or app data.
static class Environment
{
    internal enum SpecialFolder {LocalApplicationData,DesktopDirectory,Programs}
    internal static string SystemDirectory {get{return System.Environment.SystemDirectory;}}
    internal static string Root
    {
        get
        {
            string root=System.Environment.GetEnvironmentVariable("VITRA_TEST_PROFILE");
            Guid id;
            if(string.IsNullOrEmpty(root) || !Path.GetFileName(root).StartsWith("removal-") ||
                !Guid.TryParseExact(Path.GetFileName(root).Substring(8),"N",out id) ||
                Path.GetFileName(Path.GetDirectoryName(root))!=".build")throw new Exception("Isolamento ausente");
            return root;
        }
    }
    internal static string GetFolderPath(SpecialFolder name){return Path.Combine(Root,name.ToString());}
    internal static string Trace {get{return Path.Combine(Root,"result.txt");}}
}
static class Registry
{
    static Registry(){}
    internal static string Name {get{return @"Software\VitraTest-"+Path.GetFileName(Environment.Root);}}
    internal static readonly RegistryKey CurrentUser=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Name);
}
static class MessageBox
{
    internal static void Show(string message,string title){File.AppendAllText(Environment.Trace,message+"\n");}
}

static partial class Setup
{
    static Setup(){}
    static void Check(bool ok,string text)
    {
        if(!ok)throw new Exception(text);
        Console.WriteLine("OK "+text);
    }
    static string Command()
    {
        using(var key=Registry.CurrentUser.OpenSubKey(Key))
            return key==null?null:(string)key.GetValue("UninstallString");
    }
    static void InstallTest()
    {
        verifying=true;
        Install();
        verifying=false;
        string exe=Path.Combine(folder,"Desinstalar.exe");
        File.Copy(Assembly.GetExecutingAssembly().Location,exe,true);
        var lines=File.ReadAllLines(Path.Combine(folder,Marker));
        int index=Array.FindIndex(lines,l=>l.StartsWith("Desinstalar.exe|"));
        lines[index]="Desinstalar.exe|"+Digest(exe);
        File.WriteAllLines(Path.Combine(folder,Marker),lines);
        Register();Links(true);
        using(var start=Registry.CurrentUser.CreateSubKey(StartKey))start.SetValue("SoundFlow","\""+target+"\"");
        Check(Command()=="\""+exe+"\"" && File.Exists(Path.Combine(Desktop,"Vitra.lnk")),"Comando de remoção registrado e atalhos em pastas isoladas");
    }
    static void Execute(string mode,string expected)
    {
        File.WriteAllText(Environment.Trace,"");
        var start=new ProcessStartInfo(Command().Trim('"')) {UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Environment.Root};
        start.EnvironmentVariables["VITRA_TEST_ACTION"]=mode;
        using(var process=Process.Start(start))
            if(!process.WaitForExit(15000))throw new Exception("Tempo limite no comando de desinstalação");
        string trace="";
        for(int i=0;i<600;i++)
        {
            Thread.Sleep(100);
            trace=File.ReadAllText(Environment.Trace);
            if(trace.Length>0 && Directory.GetFiles(Path.GetTempPath(),"Vitra-*.exe").Length==0)break;
        }
        Check(trace.Contains(expected) && !trace.Contains("FALHA"),mode+" · "+trace.Trim());
        Check(!Directory.GetFiles(Path.GetTempPath(),"Vitra-*.exe").Any(),"Sem cópia temporária do desinstalador");
    }
    static void CheckGuide(bool expected)
    {
        Paths.Root=Profile;
        using(var db=new Store())
        {
            var tools=new Tools();var runner=new Processes();
            using(var vm=new Shell(db,tools,new Library(tools,db,runner),new Downloads(tools,runner,db),new Player(tools,runner)))
            {
                var task=vm.Initialize();
                var frame=new DispatcherFrame();
                task.ContinueWith(t=>frame.Continue=false);
                if(!task.IsCompleted)Dispatcher.PushFrame(frame);
                task.GetAwaiter().GetResult();
                Check((vm.Overlay=="Guia")==expected,expected?"Perfil novo mostra o guia":"Reinstalação com dados não repete o guia");
                if(expected)for(int i=0;i<4;i++)vm.GuideNext.Execute(null);
                Check(db.Get("guide","")=="done" && !vm.HasOverlay,"Guia concluído");
            }
        }
    }
    static void OpenTest()
    {
        string portable=Path.Combine(folder,"portable.flag");
        File.WriteAllText(portable,"test");
        Paths.Root=Path.Combine(folder,"Dados");
        using(var db=new Store()){db.Set("guide","done");db.Set("close","Encerrar");}
        using(var app=Process.Start(new ProcessStartInfo(target){UseShellExecute=false,WorkingDirectory=folder}))
        {
            try
            {
                app.WaitForInputIdle(10000);Thread.Sleep(4500);
                Check(!app.HasExited && app.Responding,"Aplicativo aberto com perfil descartável");
                Execute("aberto","escolha Sair");
                Check(!app.HasExited && Ours && Command()!=null && Files(folder).All(p=>Digest(Path.Combine(folder,p.Key))==p.Value),
                    "Tentativa com Vitra aberto preserva o processo, o registro e todos os arquivos");
            }
            finally
            {
                for(int i=0;i<3 && !app.HasExited;i++){app.Refresh();app.CloseMainWindow();app.WaitForExit(6000);}
                Check(app.HasExited,"Encerramento normal antes de tentar de novo");
            }
        }
        File.Delete(portable);
        Directory.Move(Path.Combine(folder,"Dados"),Path.Combine(Environment.Root,"perfil-portatil-do-ensaio"));
    }
    internal static void Lifecycle()
    {
        folder=Path.Combine(local,"Programs","Vitra");
        InstallTest();
        OpenTest();
        CheckGuide(true);
        string dbfile=Path.Combine(Profile,"soundflow.sqlite");
        string external=Directory.CreateDirectory(Path.Combine(Environment.Root,"Biblioteca & fotos")).FullName;
        string music=Path.Combine(external,"baixada.mp3"),video=Path.Combine(external,"incluído.mp4");
        string original=Path.Combine(external,"original.mp3"),other=Path.Combine(external,"outra.txt");
        string outside=Path.Combine(Environment.Root,"originais","arquivo.mp3");
        File.WriteAllText(outside,"externo");
        foreach(var f in new[]{music,video,original,other})File.WriteAllText(f,"pessoal");
        string partial;
        using(var db=new Store())
        {
            db.Set("folder",external);db.Set("rate",256);
            db.Remember("baixada",music);db.Save(new Track{FileName=original,Title="Original"});
            db.Remember("junction",Path.Combine(Environment.Root,"atalho","arquivo.mp3"));
            db.SaveVideo(new VideoItem{FileName=video,Title="Vídeo"});
            db.Include("Mix",music);
            var job=new Job{Source=new Entry{Title="Pausado",Key="key"},Folder=external,State="Pausado",Format="MP3"};
            db.SaveJob(job);
            partial=Path.Combine(Directory.CreateDirectory(Path.Combine(external,".soundflow-"+job.Ticket)).FullName,"source.ogg.part");
            File.WriteAllText(partial,"partial");
        }
        string cache=Path.Combine(Paths.Sub("Capas"),new string('a',64)+".jpg");
        string unknown=Path.Combine(Paths.Sub("Capas"),"minha imagem.jpg");
        string tool=Path.Combine(Paths.Sub("Ferramentas"),"yt-dlp.exe");
        string log=Path.Combine(Paths.Sub("Logs"),"soundflow.log");
        foreach(var f in new[]{cache,unknown,tool,log})File.WriteAllText(f,"test");
        string backup=Path.Combine(Directory.CreateDirectory(Path.Combine(RecoveryPath,Guid.NewGuid().ToString("N"))).FullName,"previous.bin");
        File.WriteAllText(backup,"test");
        string before=Digest(dbfile);
        Check(LibraryFiles().Count==4 && File.ReadAllText(outside)=="externo","Lista de exclusão ignora junção para diretório externo");
        using(File.Open(dbfile,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
        {
            bool refused=false;
            try{Uninstall(true);}catch(IOException){refused=true;}
            Check(refused && Ours && File.Exists(target) && File.Exists(cache),"Banco ocupado impede exclusão parcial");
        }
        Execute("cancelar","Cancelado");
        Check(Ours && Command()!=null && Digest(dbfile)==before && File.Exists(music),"Voltar e cancelar preservam programa e dados");
        Execute("manter","Vitra removido");
        Check(!Ours && !Directory.Exists(folder) && !Directory.Exists(RecoveryPath) && Command()==null &&
            !File.Exists(Path.Combine(Desktop,"Vitra.lnk")) && !File.Exists(Path.Combine(Programs,"Vitra.lnk")),
            "Programa, recuperação, registro e atalhos removidos");
        using(var key=Registry.CurrentUser.OpenSubKey(StartKey))Check(key.GetValue("SoundFlow")==null,"Início automático removido");
        Check(Digest(dbfile)==before && File.Exists(cache) && File.Exists(original) && File.Exists(partial),"Padrão mantém banco, cache, arquivos e parciais");
        InstallTest();
        using(var db=new Store())Check(db.Get("rate","")=="256" && db.Members("Mix").Single()==music,"Preferências e playlist restauradas");
        // Keep the mock library out of the real media scanners.
        using(var db=new Store())db.Set("folder","");
        CheckGuide(false);
        var stale=LibraryFiles().Single(i=>i.Path==original);stale.Selected=true;
        File.AppendAllText(original," modificado");
        bool rejected=false;
        try{Uninstall(true,new[]{stale});}catch(IOException){rejected=true;}
        Check(rejected && Ours && File.Exists(original),"Arquivo alterado depois da seleção impede a remoção");
        Execute("limpar","Vitra removido");
        Check(!File.Exists(dbfile) && !File.Exists(cache) && !File.Exists(log) && !File.Exists(tool) && File.Exists(unknown),
            "Perfil, cache, log e ferramentas privados removidos sem tocar no arquivo desconhecido");
        Check(!File.Exists(music) && !File.Exists(video) && !File.Exists(partial) && File.Exists(original) && File.Exists(other) && File.Exists(outside),
            "Somente mídia e parcial selecionados foram apagados");
        InstallTest();CheckGuide(true);
        using(var db=new Store())db.Remember("outra-copia",original);
        Execute("perfil","Vitra removido");
        Check(!File.Exists(dbfile) && File.Exists(original) && File.Exists(other),"Limpar apenas o perfil preserva arquivos externos");
    }
}

class RemovalTest
{
    static CheckBox FindBox(DependencyObject parent)
    {
        if(parent is CheckBox)return (CheckBox)parent;
        for(int n=0;n<VisualTreeHelper.GetChildrenCount(parent);n++)
        {
            var box=FindBox(VisualTreeHelper.GetChild(parent,n));
            if(box!=null)return box;
        }
        return null;
    }
    static void Click(Window window,string name)
    {
        ((Button)window.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static void Drive()
    {
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
        int step=0;
        timer.Tick+=(s,e)=>{
            var view=Application.Current.Windows.OfType<Window>().FirstOrDefault();
            if(view==null || !((Button)view.FindName("Proceed")).IsEnabled)return;
            string mode=System.Environment.GetEnvironmentVariable("VITRA_TEST_ACTION");
            var erase=(CheckBox)view.FindName("EraseProfile");
            var list=(ListBox)view.FindName("Media");
            try
            {
                if(step==0)
                {
                    if(erase.IsChecked!=false || list.Items.Count!=0)throw new Exception("Padrão destrutivo");
                    erase.IsChecked=mode!="manter";
                    if(mode=="limpar"){step=1;Click(view,"Browse");return;}
                }
                if(step==1)
                {
                    if(list.Items.Count!=4)throw new Exception("Lista inesperada: "+list.Items.Count+" "+((TextBlock)view.FindName("Status")).Text);
                    foreach(Setup.MediaChoice item in list.Items)
                    {
                        if(item.Selected)throw new Exception("Item pré-selecionado");
                        list.ScrollIntoView(item);list.UpdateLayout();
                        var box=FindBox(list.ItemContainerGenerator.ContainerFromItem(item));
                        bool selected=Path.GetFileName(item.Path)!="original.mp3";
                        box.SetCurrentValue(CheckBox.IsCheckedProperty,selected);
                        if(item.Selected!=selected)throw new Exception("Seleção visual não sincronizou");
                    }
                }
                if(step<2){step=2;Click(view,"Proceed");return;}
                if(step==2)
                {
                    if(mode=="cancelar")
                    {
                        Click(view,"Cancel");Click(view,"Cancel");MessageBox.Show("Cancelado","");return;
                    }
                    if(mode=="limpar" && (list.Items.Count!=3 || !((TextBlock)view.FindName("Status")).Text.Contains("Lixeira")))
                        throw new Exception("Faltou revisão");
                    step=3;Click(view,"Proceed");return;
                }
                throw new Exception(((TextBlock)view.FindName("Status")).Text);
            }
            catch(Exception ex){MessageBox.Show("FALHA "+ex,"");view.Close();}
        };
        timer.Start();
    }
    [STAThread] static int Main(string[] args)
    {
        bool run=args.Length==1 && args[0]=="run";
        if(run)
        {
            System.Environment.SetEnvironmentVariable("VITRA_TEST_PROFILE",AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'));
            foreach(string name in new[]{"TEMP","TMP"})System.Environment.SetEnvironmentVariable(name,Directory.CreateDirectory(Path.Combine(Environment.Root,"temp")).FullName);
        }
        try
        {
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
            if(run){Setup.Lifecycle();return 0;}
            Drive();return Setup.Main(args);
        }
        catch(Exception ex){Console.Error.WriteLine(ex);if(!run)MessageBox.Show("FALHA "+ex,"");return 1;}
        finally
        {
            if(run)
            {
                Registry.CurrentUser.Dispose();
                Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(Registry.Name,false);
            }
        }
    }
}
