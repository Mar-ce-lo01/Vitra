using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using SoundFlow;

static partial class Tests
{
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string type,string caption);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern int GetDlgCtrlID(IntPtr hwnd);
    delegate bool Visit(IntPtr child,IntPtr state);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,Visit callback,IntPtr state);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder name,int size);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr hwnd,uint msg,IntPtr w,string text);
    static async Task ExercisePicker(MainWindow view,Button button,string title,string path=null)
    {
        new WindowInteropHelper(view).EnsureHandle();
        int pid=System.Diagnostics.Process.GetCurrentProcess().Id;
        var cancel=Task.Run(async ()=>{
            for(int i=0;i<150;i++)
            {
                await Task.Delay(100);
                var hwnd=IntPtr.Zero;
                while((hwnd=FindWindowEx(IntPtr.Zero,hwnd,"#32770",title))!=IntPtr.Zero)
                {
                    uint owner;
                    GetWindowThreadProcessId(hwnd,out owner);
                    if(owner!=pid)continue;
                    if(path==null)return PostMessage(hwnd,0x10,IntPtr.Zero,IntPtr.Zero);
                    await Task.Delay(400);
                    IntPtr edit=IntPtr.Zero,ok=IntPtr.Zero;
                    EnumChildWindows(hwnd,(child,state)=>{
                        var type=new System.Text.StringBuilder(128);
                        GetClassName(child,type,type.Capacity);
                        if(type.ToString()=="Edit" && GetDlgCtrlID(child)==1152)edit=child;
                        if(type.ToString()=="Button" && GetDlgCtrlID(child)==1)ok=child;
                        return true;
                    },IntPtr.Zero);
                    if(edit!=IntPtr.Zero && ok!=IntPtr.Zero)
                    {
                        SendMessage(edit,12,IntPtr.Zero,path);
                        await Task.Delay(200);
                        PostMessage(ok,0xF5,IntPtr.Zero,IntPtr.Zero);
                        await Task.Delay(1200);
                        if(GetWindowThreadProcessId(hwnd,out owner)==0 || owner!=pid || !IsWindowVisible(hwnd))return true;
                    }
                    PostMessage(hwnd,0x10,IntPtr.Zero,IntPtr.Zero);
                    return false;
                }
            }
            return false;
        });
        BoundClick(button);
        Check(await cancel,(path==null?"Cancelar":"Confirmar")+" diálogo nativo · "+title);
    }
    static async Task PhaseThree()
    {
        tools.Detect();
        Paths.Root=Directory.CreateDirectory(Path.Combine(root,"Novo")).FullName;
        var view=new MainWindow();
        var vm=(Shell)view.DataContext;
        await vm.Initialize();
        await Render(view,"fase3-guia",940,595);
        var next=(Button)view.FindName("GuideNextButton");
        var back=(Button)view.FindName("GuideBackButton");
        Check(vm.Overlay=="Guia" && vm.GuideFolders && !vm.GuideBack.CanExecute(null) &&
            vm.Folder=="" && vm.VideoFolder=="","Guia inicial sem destinos predefinidos");
        BoundClick(next);Check(vm.GuideText.Contains("Colar") && vm.GuideText.Contains("MP4"),"Link e formato");
        BoundClick(back);Check(vm.GuideFolders,"Voltar à escolha das pastas");
        BoundClick(next);BoundClick(next);Check(vm.GuideText.Contains("Playlist"),"Conteúdo individual e playlist");
        BoundClick(next);Check(vm.NextText=="Concluir" && vm.GuideText.Contains("Configurações"),"Configurações e conclusão");
        BoundClick(next);Check(!vm.HasOverlay,"Concluir fecha o guia");
        string url="https://example.org/sem-transferencia";
        vm.Link=url;
        await vm.InspectAsync();
        Check(vm.DestinationLabel=="Salvar músicas em" && vm.DestinationAction=="Escolher pasta de músicas" &&
            vm.Notice=="Escolha uma pasta para salvar este áudio." && vm.HasFolderWarning && !vm.HasJobs,"MP3 sem destino bloqueado");
        await Render(view,"fase3-aviso",940,595);
        await ExercisePicker(view,(Button)view.FindName("FixFolderButton"),"Escolher pasta de músicas");
        Check(vm.Folder=="" && vm.Link==url && vm.HasFolderWarning,"Cancelar pelo aviso preserva o estado");
        vm.IsVideo=true;
        await vm.InspectAsync();
        Check(vm.DestinationLabel=="Salvar vídeos em" && vm.DestinationAction=="Escolher pasta de vídeos" &&
            vm.Notice=="Escolha uma pasta para salvar este vídeo." && !vm.HasJobs,"MP4 sem destino bloqueado");
        string videos=Directory.CreateDirectory(Path.Combine(root,"Meus vídeos")).FullName;
        Directory.CreateDirectory(music);
        await ExercisePicker(view,(Button)view.FindName("FixFolderButton"),"Escolher pasta de vídeos",videos);
        Check(vm.VideoFolder==videos && !vm.HasFolderWarning,"Corrigir destino pelo aviso");
        vm.IsAudio=true;
        await ExercisePicker(view,(Button)view.FindName("DestinationButton"),"Escolher pasta de músicas",music);
        Check(vm.Destination==music && vm.DestinationAction=="Alterar pasta","MP3 usa a pasta de músicas");
        vm.IsVideo=true;
        await Render(view,"fase3-video",940,595);
        Check(vm.Destination==videos && vm.Link==url,"MP4 usa seu destino e preserva o link");
        await ExercisePicker(view,(Button)view.FindName("DestinationButton"),"Escolher pasta de vídeos");
        Check(vm.VideoFolder==videos && vm.Link==url,"Cancelar alteração mantém o caminho");
        vm.IsAudio=true;
        Check(vm.Destination==music && vm.Link==url && vm.VideoFolder==videos,"MP3 → MP4 → MP3 preserva destinos e link");
        view.Close();
        using(var db=new Store())
        using(var shell=CreatePhaseShell(db,new PhaseRunner()))
        {
            await shell.Initialize();
            Check(!shell.HasOverlay && shell.Folder==music && shell.VideoFolder==videos,"Reabrir sem repetir o guia");
            var denied=Directory.CreateDirectory(Path.Combine(root,"Somente leitura"));
            await shell.SwitchFolder(denied.FullName);
            var acl=denied.GetAccessControl();
            var original=denied.GetAccessControl();
            acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.WorldSid,null),FileSystemRights.CreateFiles,AccessControlType.Deny));
            denied.SetAccessControl(acl);
            try
            {
                shell.Link=url;
                await shell.InspectAsync();
                Check(shell.HasFolderWarning && shell.Notice.Contains("gravar") && !shell.HasJobs &&
                    !shell.Inspecting && shell.Link==url && !denied.EnumerateFiles().Any(),"Sem permissão real de escrita, sem transferência");
            }
            finally{denied.SetAccessControl(original);}
            await shell.SwitchFolder(music);
            shell.IsVideo=true;
            shell.Entries.Add(new Entry{Selected=true,Title="Teste",Link=url,Key="teste-fase3"});
            shell.Overlay="Prévia";
            Directory.Delete(videos);
            shell.AddJobs();
            Check(!shell.HasJobs && shell.HasFolderWarning && shell.Link==url && shell.Overlay=="Prévia" &&
                !Directory.Exists(videos),"Destino removido após prévia impede a fila");
            Directory.CreateDirectory(videos);
            shell.IsAudio=true;
            string offline=Directory.CreateDirectory(Path.Combine(root,"Desconectada")).FullName;
            await shell.SwitchFolder(offline);
            Directory.Delete(offline);
            var job=new Job {Source=shell.Entries.Single(),Folder=offline,Format="MP3",State="Pausado"};
            shell.Jobs.Add(job);
            shell.ResumeJob.Execute(job);
            await shell.Pending;
            Check(job.Retryable && shell.HasFolderWarning && !Directory.Exists(offline),
                "Retomada com pasta ausente mantém o seletor disponível e não recria o destino");
        }
        Paths.Root=Directory.CreateDirectory(Path.Combine(root,"Anterior")).FullName;
        var old=Assembly.LoadFile(Path.Combine(work,"distribuicao-anterior","Vitra-2.exe"));
        old.GetType("SoundFlow.Paths").GetField("Root").SetValue(null,Paths.Root);
        var store=old.GetType("SoundFlow.Store");
        using(var instance=(IDisposable)Activator.CreateInstance(store))
        {
            store.GetMethod("Set").Invoke(instance,new object[]{"folder",music});
            store.GetMethod("Set").Invoke(instance,new object[]{"videoFolder",videos});
            store.GetMethod("Set").Invoke(instance,new object[]{"rate","256"});
            store.GetMethod("Include").Invoke(instance,new object[]{"Anterior","original.mp3"});
        }
        using(var db=new Store())
        using(var shell=CreatePhaseShell(db,new PhaseRunner()))
        {
            await shell.Initialize();
            Check(!shell.HasOverlay && shell.Folder==music && shell.VideoFolder==videos && shell.Rate==256 &&
                db.Members("Anterior").Single()=="original.mp3","Perfil real 2.0 mantém preferências e playlist sem guia");
        }
    }
}
