using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using Microsoft.Win32;

#if UNINSTALL
[assembly: AssemblyTitle("Desinstalar Vitra")]
#else
[assembly: AssemblyTitle("Instalar ou atualizar Vitra")]
#endif

static partial class Setup
{
    static string step, recovery;
    static Action<string,int?> report;
    const string Retry="Feche o Vitra, confira o espaço e a permissão de gravação e tente novamente.";
    static void Stage(string name,string action=Retry)
    {
        step=name;
        recovery=action;
        if(report!=null)report(name,null);
    }
    static void Transfer(Stream input,Stream output,long total)
    {
        var buffer=new byte[81920];
        long done=0;
        int count,last=-1;
        while((count=input.Read(buffer,0,buffer.Length))>0)
        {
            output.Write(buffer,0,count);
            done+=count;
            if(total<=0)continue;
            if(done>total)throw new InvalidDataException("Tamanho recebido acima do esperado.");
            int percent=(int)(100.0*done/total);
            if(report!=null && percent!=last)report(step,percent);
            last=percent;
        }
        if(total>=0 && done!=total)throw new InvalidDataException("O arquivo recebido está incompleto.");
    }
    const string Marker="soundflow.install";
    const string Key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\SoundFlow";
    const string StartKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static readonly string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static string folder;
    static bool verifying;
    static string target { get{return Path.Combine(folder,"Vitra.exe");} }
    static bool Ours { get{return File.Exists(Path.Combine(folder,Marker));} }
    static readonly string[] Allowed = {"SoundFlow.exe","SoundFlow.exe.config","Vitra.exe","Vitra.exe.config",
        "README.md","TESTES.md","LICENCAS.md","Desinstalar.exe","Vitra.Recovery.exe",@"tools\ffmpeg.exe",@"tools\ffprobe.exe",@"tools\yt-dlp.exe",
        @"tools\yt-LICENSE.txt",@"tools\yt-THIRD_PARTY_LICENSES.txt",@"tools\ffmpeg-LICENSE.txt",@"tools\ffmpeg-README.txt"};
    static string Locate()
    {
        string old=Path.Combine(local,"Programs","SoundFlow");
        string newer=Path.Combine(local,"Programs","Vitra");
        string registered=null;
        using (var key=Registry.CurrentUser.OpenSubKey(Key)) if(key!=null)registered=key.GetValue("InstallLocation") as string;
        return Choose(registered,old,newer);
    }
    static string Choose(string registered,string old,string newer)
    {
        foreach(string dir in new[]{registered,old,newer})
            if(!string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir,Marker)))return Path.GetFullPath(dir);
        return newer;
    }
    static string Digest(string path)
    {
        using(var input=File.OpenRead(path))
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(input));
    }
    static Dictionary<string,string> Files(string root)
    {
        var own=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        if(!File.Exists(Path.Combine(root,Marker)))return own;
        foreach(string line in File.ReadAllLines(Path.Combine(root,Marker)))
        {
            var values=line.Split('|');
            if(values.Length==2 && Allowed.Contains(values[0]))own[values[0]]=values[1];
        }
        return own;
    }
    static void Extract(string destination)
    {
        Directory.CreateDirectory(destination);
        var manifest=new StringBuilder();
        using(var embedded=Assembly.GetExecutingAssembly().GetManifestResourceStream("Vitra.zip"))
        using(var archive=new ZipArchive(embedded,ZipArchiveMode.Read))
        {
            foreach(var entry in archive.Entries)
            {
                string name=entry.FullName.Replace('/','\\');
                if(!Allowed.Contains(name))throw new InvalidDataException("Conteúdo inesperado no pacote.");
                Stage("Extraindo "+Path.GetFileName(name));
                string path=Path.Combine(destination,name);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using(var source=entry.Open())
                using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write))Transfer(source,output,entry.Length);
                Stage("Verificando "+Path.GetFileName(name));
                manifest.AppendLine(name+"|"+Digest(path));
            }
        }
#if PUBLIC
        DownloadTools(destination,manifest);
#endif
        Stage("Conferindo arquivos do pacote","Obtenha outra cópia do instalador e tente novamente.");
        File.WriteAllText(Path.Combine(destination,Marker),manifest.ToString());
        foreach(var name in Allowed.Where(n=>!n.StartsWith("SoundFlow.")))
            if(!File.Exists(Path.Combine(destination,name)))throw new InvalidDataException("Faltou "+name);
    }
#if PUBLIC
    static void DownloadTools(string destination,StringBuilder manifest)
    {
        string tools=Directory.CreateDirectory(Path.Combine(destination,"tools")).FullName;
        System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
        using(var client=new System.Net.WebClient())
        {
            client.Headers["User-Agent"]=VitraVersion.UserAgent;
            Action<string,string,string> fetch=(url,file,hash)=>{
                string cache=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"cache-teste",file);
                string path=Path.Combine(tools,file);
                bool cached=verifying && File.Exists(cache);
                Stage((cached?"Copiando ":"Baixando ")+(file=="github.zip"?"FFmpeg e FFprobe":file),
                    "Confira a conexão e o espaço disponível e tente novamente.");
                using(var source=cached?File.OpenRead(cache):client.OpenRead(url))
                using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write))
                {
                    long size;
                    if(cached)size=source.Length;
                    else if(!long.TryParse(client.ResponseHeaders["Content-Length"],out size))size=-1;
                    Transfer(source,output,size);
                }
                Stage("Verificando "+file,"Confira a conexão e tente novamente com um instalador oficial.");
                if(!Digest(path).Replace("-","").Equals(hash,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Falha de integridade em "+file);
            };
            fetch("https://github.com/yt-dlp/yt-dlp/releases/download/2026.12.12/yt-dlp.exe","yt-dlp.exe","4ecf269cf8d492df9a1e5c8b52658a2b531bb18cb7739045229707fa3d8c76b6");
            const string docs="https://raw.githubusercontent.com/yt-dlp/yt-dlp/2026.12.12/";
            fetch(docs+"LICENSE","yt-LICENSE.txt","7E12E5DF4BAE12CB21581BA157CED20E1986A0508DD10D0E8A4AB9A4CF94E85C");
            fetch(docs+"THIRD_PARTY_LICENSES.txt","yt-THIRD_PARTY_LICENSES.txt","510233B06AB5222B087D3384AC82EE3F369FDE9991FB71E08175D88B72383584");
            fetch("https://github.com/GyanD/codexffmpeg/releases/download/9.1/ffmpeg-9.1-essentials_build.zip","github.zip","b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd");
        }
        string zip=Path.Combine(tools,"github.zip");
        using(var input=File.OpenRead(zip))
        using(var archive=new ZipArchive(input,ZipArchiveMode.Read))
        foreach(string item in new[]{"ffmpeg.exe","ffprobe.exe","README.txt","LICENSE"})
        {
            string name=item=="README.txt"?"ffmpeg-README.txt":item=="LICENSE"?"ffmpeg-LICENSE.txt":item;
            Stage("Extraindo "+name);
            var entry=archive.Entries.First(f=>f.Name==item);
            using(var source=entry.Open())
            using(var output=new FileStream(Path.Combine(tools,name),FileMode.CreateNew))Transfer(source,output,entry.Length);
        }
        Stage("Verificando ferramentas de mídia");
        File.Delete(zip);
        foreach(string file in Directory.GetFiles(tools))
            manifest.AppendLine(@"tools\"+Path.GetFileName(file)+"|"+Digest(file));
    }
#endif
    static void ValidateLocation()
    {
        if(File.Exists(Path.Combine(folder+".vitra-recovery","pending")))
            throw new IOException("Há uma atualização pendente. Conclua a recuperação do Vitra antes de continuar.");
        foreach (string d in new[]{folder,Path.Combine(folder,"tools")})
            if(Directory.Exists(d) && (File.GetAttributes(d)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Escolha uma pasta local sem redirecionamento.");
        if(Directory.Exists(folder) && !Ours && Directory.EnumerateFileSystemEntries(folder).Any())
            throw new IOException("Escolha uma pasta vazia. Nenhum arquivo foi alterado.");
        if(Ours && !Files(folder).Keys.Any(n=>n=="Vitra.exe" || n=="SoundFlow.exe"))
            throw new InvalidDataException("Não foi possível confirmar a identidade da instalação.");
    }
    static void Install()
    {
        Stage("Verificando a pasta de instalação");
        ValidateLocation();
        var old=Files(folder);
        string stage=folder+".vitra-"+Guid.NewGuid().ToString("N");
        string undo=stage+"-backup";
        var published=new List<string>();
        var moved=new List<string>();
        try
        {
            Stage("Preparando arquivos");
            Extract(stage);
            Stage("Verificando a instalação existente");
            var archive=Files(stage);
            foreach(var name in old.Keys.Union(archive.Keys))
            {
                var path=Path.Combine(folder,name);
                if(File.Exists(path) && (!old.ContainsKey(name)||Digest(path)!=old[name]))
                    throw new IOException("Há um arquivo modificado que deve ser preservado. Mova-o antes de atualizar.\n"+path);
            }
            bool created=!Directory.Exists(folder);
            try
            {
                Stage("Instalando o Vitra");
                Directory.CreateDirectory(folder);
                Directory.CreateDirectory(Path.Combine(folder,"tools"));
                foreach(var name in old.Keys.Concat(new[]{Marker}))
                {
                    string file=Path.Combine(folder,name);
                    if(!File.Exists(file))continue;
                    string back=Path.Combine(undo,name);
                    Directory.CreateDirectory(Path.GetDirectoryName(back));
                    File.Move(file,back);moved.Add(name);
                }
                foreach(var name in archive.Keys.Concat(new[]{Marker}))
                {
                    File.Move(Path.Combine(stage,name),Path.Combine(folder,name));published.Add(name);
                }
                if(!verifying){Stage("Registrando o Vitra no Windows");Register();}
            }
            catch
            {
                foreach(var name in published)
                {
                    string file=Path.Combine(folder,name);
                    if(File.Exists(file))File.Move(file,Path.Combine(stage,name));
                }
                foreach(var name in moved)File.Move(Path.Combine(undo,name),Path.Combine(folder,name));
                if(old.Count==0)
                    foreach(var dir in new[]{Path.Combine(folder,"tools"),created?folder:null})
                        if(Directory.Exists(dir)&&!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
                throw;
            }
            Stage("Finalizando a instalação");
            if(Directory.Exists(undo))Directory.Delete(undo,true);
        }
        finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
    }
    static void Register()
    {
        using(var key=Registry.CurrentUser.CreateSubKey(Key))
        {
            key.SetValue("DisplayName","Vitra");
            key.SetValue("DisplayVersion",VitraVersion.Number);
            key.SetValue("InstallLocation",folder);
            key.SetValue("Publisher","Vitra");
            key.SetValue("DisplayIcon",target+",0");
            key.SetValue("UninstallString","\""+Path.Combine(folder,"Desinstalar.exe")+"\"");
            key.SetValue("NoModify",1,RegistryValueKind.DWord);key.SetValue("NoRepair",1,RegistryValueKind.DWord);
            key.SetValue("EstimatedSize",(int)(Files(folder).Keys.Sum(k=>new FileInfo(Path.Combine(folder,k)).Length)/1024),RegistryValueKind.DWord);
        }
        using(var key=Registry.CurrentUser.OpenSubKey(StartKey,true))
            if(key!=null && key.GetValue("SoundFlow")!=null)key.SetValue("SoundFlow","\""+target+"\"");
    }
    static string Programs {get{return verifying?Path.Combine(Path.GetDirectoryName(folder),"menu"):Environment.GetFolderPath(Environment.SpecialFolder.Programs);}}
    static string Desktop {get{return verifying?Path.Combine(Path.GetDirectoryName(folder),"desktop"):Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);}}
    static void Link(string dir,string name,bool create)
    {
        if(string.IsNullOrEmpty(dir))return;
        if(create)Directory.CreateDirectory(dir);
        string file=Path.Combine(dir,name+".lnk");
        if(!create && !File.Exists(file))return;
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(file);
        string expected=Path.Combine(folder,name+".exe");
        if(File.Exists(file) && !string.Equals((string)link.TargetPath,expected,StringComparison.OrdinalIgnoreCase))return;
        if(!create){ File.Delete(file);return; }
        link.TargetPath=expected;link.WorkingDirectory=folder;link.Description=name;link.IconLocation=expected+",0";link.Save();
    }
    static void Links(bool desktop)
    {
        Link(Programs,"Vitra",true);Link(Desktop,"Vitra",desktop);
        Link(Programs,"SoundFlow",false); Link(Desktop,"SoundFlow",false);
    }
    static Window LoadView()
    {
        var view=(Window)XamlReader.Load(Assembly.GetExecutingAssembly().GetManifestResourceStream("Setup.xaml"));
        ((TextBlock)view.FindName("VersionLabel")).Text="Vitra "+VitraVersion.Number;
        return view;
    }
    static int Verify()
    {
        verifying=true;
        string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"verificacao-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var view=LoadView();
            if(view.FindName("InstallButton")==null||view.FindName("BrowseButton")==null)throw new Exception("XAML inválido");
            view.Close();
            folder=Path.Combine(root,"perfil com espaço","Programs","SoundFlow");
            Directory.CreateDirectory(folder);
            string legacy=Path.Combine(folder,"SoundFlow.exe");
            string personal=Path.Combine(folder,"pessoal.mp4");
            File.WriteAllText(personal,"Sentinela de preservação");
            string previous=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"anterior.exe");
            if(File.Exists(previous))File.Copy(previous,legacy);
            else File.WriteAllText(legacy,"Versão anterior");
            var legacyFiles=new List<string>{"SoundFlow.exe|"+Digest(legacy)};
            foreach(string name in new[]{"SoundFlow.exe.config","README.md","LICENCAS.md","TESTES.md"})
            {
                string original=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"anterior",name);
                if(!File.Exists(original))continue;
                string installed=Path.Combine(folder,name);
                File.Copy(original,installed);
                legacyFiles.Add(name+"|"+Digest(installed));
            }
            File.WriteAllLines(Path.Combine(folder,Marker),legacyFiles);
            var alternative=Path.Combine(root,"perfil com espaço","Programs","Vitra");
            if(Choose(null,folder,alternative)!=folder)throw new IOException("Caminho da instalação antiga não reconhecido.");
            Link(Programs,"SoundFlow",true);
            Install(); Links(true);
            if(File.Exists(legacy) || File.Exists(legacy+".config") || Directory.Exists(alternative) || File.Exists(Path.Combine(Programs,"SoundFlow.lnk")) || !File.Exists(Path.Combine(Programs,"Vitra.lnk")) ||
                !File.Exists(Path.Combine(Desktop,"Vitra.lnk")) || !File.Exists(target))throw new IOException("Falha na atualização ou nos atalhos.");
            foreach(var file in new[]{target,Path.Combine(folder,"Vitra.Recovery.exe"),Path.Combine(folder,"Desinstalar.exe")})
                if(AssemblyName.GetAssemblyName(file).Version!=Assembly.GetExecutingAssembly().GetName().Version)
                    throw new IOException("Versão incorreta em "+Path.GetFileName(file));
            File.WriteAllLines(Path.Combine(root,"instalados.txt"),File.ReadAllLines(Path.Combine(folder,Marker)));
            Uninstall();
            if(File.Exists(target)||File.Exists(Path.Combine(Programs,"Vitra.lnk"))||File.Exists(Path.Combine(Desktop,"Vitra.lnk"))||
                !File.Exists(personal) || Ours)throw new IOException("Falha na preservação ou remoção.");
            folder=Path.Combine(root,"instalação nova");
            Install();Links(false);
            if(Choose(folder,null,alternative)!=folder)throw new IOException("Pasta personalizada não localizada.");
            if(!File.Exists(target) || File.Exists(Path.Combine(Desktop,"Vitra.lnk")))throw new IOException("Falha na instalação nova.");
            Uninstall();
            if(Directory.Exists(folder))throw new IOException("Arquivos do pacote remanescentes.");
            File.WriteAllText(Path.Combine(root,"resultado.txt"),"Atualização, atalhos, remoção, preservação e nova instalação OK.");
            return 0;
        }
        catch(Exception ex){ File.WriteAllText(Path.Combine(root,"erro.txt"),ex.ToString());return 1; }
    }
    static void Launch()
    {
        using(var process=Process.Start(new ProcessStartInfo(target){WorkingDirectory=folder,UseShellExecute=false}))
            if(process==null)throw new IOException("O Windows não iniciou o Vitra.");
    }
    static void Bind(Window window,Action launch)
    {
        var pathLabel=(TextBlock)window.FindName("PathLabel");
        var status=(TextBlock)window.FindName("Status");
        var desktop=(CheckBox)window.FindName("Desktop");
        var browse=(Button)window.FindName("BrowseButton");
        var install=(Button)window.FindName("InstallButton");
        var remove=(Button)window.FindName("RemoveButton");
        var cancel=(Button)window.FindName("CancelButton");
        bool busy=false;
        pathLabel.Text=folder;
        if(Ours)
        {
            browse.IsEnabled=false;
            status.Text="Instalação detectada. Sua biblioteca e suas preferências serão mantidas.";
            install.Content="Atualizar";
        }
        else remove.Visibility=Visibility.Collapsed;
        browse.Click+=(s,e)=>{
            using(var dlg=new System.Windows.Forms.FolderBrowserDialog {Description="Escolha a pasta que receberá o Vitra"})
            {
                if(dlg.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
                folder=Path.Combine(dlg.SelectedPath,"Vitra"); pathLabel.Text=folder;
            }
        };
        window.Closing+=(s,e)=>{if(busy)e.Cancel=true;};
        cancel.Click+=(s,e)=>window.Close();
        remove.Click+=(s,e)=>{try{if(ConfirmRemoval())window.Close();}catch(Exception ex){MessageBox.Show(ex.Message,"Vitra");}};
        var bar=(ProgressBar)window.FindName("Activity");
        var mint=status.Foreground;
        report=(name,percent)=>window.Dispatcher.Invoke(new Action(()=>{
            status.Text=name+(percent.HasValue?" · "+percent.Value+"%":"…");
            bar.IsIndeterminate=!percent.HasValue;
            bar.Value=percent.GetValueOrDefault();
        }));
        install.Click+=async(s,e)=>{
            if(busy)return;
            busy=true;
            bool putOnDesktop=desktop.IsChecked==true;
            window.IsEnabled=false;
            status.Foreground=mint;
            bar.Visibility=Visibility.Visible;
            try
            {
                await Task.Run((Action)Install);
                Stage("Criando atalhos","Confira as permissões do menu Iniciar e da área de trabalho e tente novamente.");
                Links(putOnDesktop);
                Stage("Abrindo o Vitra","A instalação terminou. Abra o Vitra pelo menu Iniciar.");
                launch();
            }
            catch(Exception ex)
            {
                bar.IsIndeterminate=false;
                bar.Visibility=Visibility.Collapsed;
                status.Foreground=System.Windows.Media.Brushes.LightSalmon;
                status.Text=step+" — "+ex.Message+"\n"+recovery;
                if(Ours)
                {
                    browse.IsEnabled=false;
                    install.Content="Atualizar";
                    remove.Visibility=Visibility.Visible;
                }
                busy=false;
                window.IsEnabled=true;
                return;
            }
            busy=false;
            window.Close();
        };
    }
    [STAThread] public static int Main(string[] args)
    {
        try
        {
#if UNINSTALL
            return WindowsRemoval(args);
#else
            if(args.Length==1 && args[0]=="--verificar")return Verify();
            folder=Locate();
            var app=new Application();
            var window=LoadView();
            Bind(window,Launch);
            return app.Run(window);
#endif
        }
        catch(Exception ex){MessageBox.Show(ex.Message,"Vitra");return 1;}
    }
}
