using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using Microsoft.Win32;

static partial class Setup
{
    const string CloseFirst="O Vitra está em uso. Conclua ou pause os downloads e feche o aplicativo. "+
        "Se estiver na bandeja, clique com o botão direito no ícone do Vitra e escolha Sair. Depois tente novamente.";
    static void EnsureIdle()
    {
        ValidateLocation();
        if(!Ours || !LocalPath(Path.Combine(folder,Marker)))throw new IOException("Não foi possível confirmar a instalação local.");
        foreach(string name in new[]{"Vitra","SoundFlow","Vitra.Recovery"})
        foreach(var p in Process.GetProcessesByName(name))
        using(p)
        {
            try
            {
                if(Same(p.MainModule.FileName,Path.Combine(folder,name+".exe")))throw new IOException(CloseFirst);
            }
            catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        }
    }

    static void CheckFree(string file)
    {
        try
        {
            if(!LocalPath(file) || (File.GetAttributes(file)&FileAttributes.ReadOnly)!=0)
                throw new UnauthorizedAccessException();
            using(File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None)){}
        }
        catch(IOException){throw new IOException(CloseFirst+"\nArquivo indisponível: "+file);}
        catch(UnauthorizedAccessException){throw new IOException("Arquivo protegido. Verifique as permissões antes de continuar.\n"+file);}
    }
    static void RemoveEmpty(string dir)
    {
        if(Directory.Exists(dir) && LocalPath(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
    }
    static void Unregister()
    {
        using(var key=Registry.CurrentUser.OpenSubKey(Key))
            if(key==null || !Same(key.GetValue("InstallLocation") as string,folder))return;
        using(var key=Registry.CurrentUser.OpenSubKey(StartKey,true))
        {
            string command=key==null?null:key.GetValue("SoundFlow") as string;
            if(command!=null && new[]{target,Path.Combine(folder,"SoundFlow.exe")}.Any(path=>
                Same(command,path) || Same(command,"\""+path+"\"")))key.DeleteValue("SoundFlow",false);
        }
        Registry.CurrentUser.DeleteSubKeyTree(Key,false);
    }

    static void Uninstall(bool erase=false,MediaChoice[] selected=null)
    {
        EnsureIdle();
        var files=new InternalFiles(erase);
        string marker=Path.Combine(folder,Marker);
        var package=new List<string>();
        foreach(var pair in Files(folder))
        {
            string path=Path.Combine(folder,pair.Key);
            if(File.Exists(path) && LocalPath(path) && Digest(path)==pair.Value)package.Add(path);
        }
        if(selected==null)selected=new MediaChoice[0];
        foreach(var item in selected)
        {
            if(!item.Selected || !item.Unchanged())throw new IOException("Arquivo alterado. Revise a seleção novamente.\n"+item.Path);
            CheckFree(item.Path);
        }
        foreach(string file in package.Concat(files.Paths).Concat(new[]{marker}))CheckFree(file);
        EnsureIdle();
        // Move the running application's entry points out of the way before any deletion.
        // If Windows refuses a move, restore the earlier files and leave the profile untouched.
        var staged=new Dictionary<string,string>();
        try
        {
            foreach(string path in package.OrderBy(p=>Same(p,target)?0:1))
            {
                string temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".removing");
                File.Move(path,temp);
                staged.Add(path,temp);
            }
            EnsureIdle();
            foreach(var item in selected)
            {
                if(!item.Unchanged())throw new IOException("Arquivo alterado. Exclusão interrompida.\n"+item.Path);
                File.Delete(item.Path);
                if(item.Kind=="Transferência parcial")RemoveEmpty(Path.GetDirectoryName(item.Path));
            }
            foreach(string path in files.Paths)
            {
                if(!LocalPath(path))throw new IOException("Caminho redirecionado. Exclusão interrompida.");
                File.Delete(path);
            }
            foreach(string dir in files.EmptyAfter)RemoveEmpty(dir);
            foreach(string dir in new[]{Programs,Desktop})
                foreach(string name in new[]{"Vitra","SoundFlow"})Link(dir,name,false);
            if(!verifying)Unregister();
        }
        catch
        {
            foreach(var pair in staged)
                if(File.Exists(pair.Value) && !File.Exists(pair.Key))File.Move(pair.Value,pair.Key);
            throw;
        }
        foreach(string file in staged.Values)File.Delete(file);
        File.Delete(marker);
        RemoveEmpty(Path.Combine(folder,"tools"));
        RemoveEmpty(folder);
    }

    static Window RemovalView()
    {
        var view=(Window)XamlReader.Load(Assembly.GetExecutingAssembly().GetManifestResourceStream("Removal.xaml"));
        var details=(TextBlock)view.FindName("Details");
        var status=(TextBlock)view.FindName("Status");
        var erase=(CheckBox)view.FindName("EraseProfile");
        var browse=(Button)view.FindName("Browse");
        var media=(ListBox)view.FindName("Media");
        var next=(Button)view.FindName("Proceed");
        var cancel=(Button)view.FindName("Cancel");
        var options=(StackPanel)view.FindName("Options");
        var heading=(TextBlock)view.FindName("Heading");
        var choices=new List<MediaChoice>();
        bool busy=false,review=false;
        Action reset=()=>{
            review=false;
            heading.Text="Desinstalar Vitra";
            details.Text="O programa, os atalhos e as cópias de recuperação serão removidos. Por padrão, seus dados e arquivos serão mantidos.\n"+folder;
            next.Content="Continuar";cancel.Content="Cancelar";
            options.Visibility=Visibility.Visible;
            media.IsEnabled=true;media.ItemsSource=choices;
            media.Visibility=choices.Count==0?Visibility.Collapsed:Visibility.Visible;
            status.Text="";
        };
        reset();
        view.Closing+=(s,e)=>{if(busy)e.Cancel=true;};
        Action<bool> working=value=>{busy=value;next.IsEnabled=cancel.IsEnabled=options.IsEnabled=!value;};
        cancel.Click+=(s,e)=>{if(review)reset();else view.DialogResult=false;};
        browse.Click+=async(s,e)=>{
            working(true);status.Text="Consultando a biblioteca local…";
            try
            {
                choices=await Task.Run(()=>LibraryFiles());
                reset();
                status.Text=choices.Count==0?"Nenhum arquivo local disponível para seleção.":
                    "Marque somente o que deseja apagar. Pastas externas e arquivos não listados serão preservados.";
                browse.IsEnabled=false;
            }
            catch(Exception){status.Text="Não foi possível listar a biblioteca. Os arquivos de mídia serão preservados.";}
            finally{working(false);}
        };
        next.Click+=async(s,e)=>{
            var selected=choices.Where(x=>x.Selected).ToArray();
            bool profile=erase.IsChecked==true;
            if(!review)
            {
                review=true;
                options.Visibility=Visibility.Collapsed;
                heading.Text="Confirmar desinstalação";
                details.Text="Remover o Vitra desta pasta?\n"+folder+"\n\n"+(profile?
                    "O perfil local será apagado permanentemente, incluindo playlists, configurações e histórico.\n"+Profile:
                    "Seu perfil, suas playlists e suas preferências serão mantidos.");
                media.ItemsSource=selected;media.IsEnabled=false;
                media.Visibility=selected.Length>0?Visibility.Visible:Visibility.Collapsed;
                status.Text=selected.Length>0?"Atenção! "+selected.Length+" arquivo(s) acima serão apagados definitivamente, sem passar pela Lixeira. Isso pode incluir originais.":
                    "Nenhuma música, vídeo ou transferência parcial foi selecionada para exclusão.";
                cancel.Content="Voltar";next.Content=profile || selected.Length>0?"Desinstalar e apagar":"Desinstalar";
                cancel.Focus();
                return;
            }
            working(true);status.Text="Verificando arquivos e removendo o Vitra…";
            try
            {
                await Task.Run(()=>Uninstall(profile,selected));
                working(false);view.DialogResult=true;
            }
            catch(Exception ex){working(false);reset();status.Text=ex.Message;}
        };
        return view;
    }
    static bool ConfirmRemoval()
    {
        EnsureIdle();
        bool removed=RemovalView().ShowDialog()==true;
        if(removed)MessageBox.Show("Vitra removido. Arquivos não reconhecidos ou modificados foram preservados.","Vitra");
        return removed;
    }

#if UNINSTALL
    static int WindowsRemoval(string[] args)
    {
        string self=Assembly.GetExecutingAssembly().Location;
        folder=Locate();
        string installed=Path.Combine(folder,"Desinstalar.exe");
        if(args.Length==0)
        {
            if(!Same(installed,self))throw new IOException("Abra a desinstalação do Vitra em Aplicativos instalados do Windows.");
            EnsureIdle();
            string id=Guid.NewGuid().ToString("N");
            string path=Path.Combine(Path.GetTempPath(),"Vitra-"+id+".exe");
            File.Copy(self,path);
            try
            {
                var start=new ProcessStartInfo(path,"--remover "+Process.GetCurrentProcess().Id+" "+id)
                    {UseShellExecute=false,WorkingDirectory=Path.GetTempPath()};
                start.EnvironmentVariables["VITRA_UNINSTALL_ROOT"]=folder;
                using(Process.Start(start)){}
            }
            catch{File.Delete(path);throw;}
            return 0;
        }
        Guid token;int pid;
        if(args.Length!=3 || args[0]!="--remover" || !int.TryParse(args[1],out pid) ||
            !Guid.TryParseExact(args[2],"N",out token) ||
            !Same(self,Path.Combine(Path.GetTempPath(),"Vitra-"+token.ToString("N")+".exe")))return 2;
        CleanupAfterExit(token);
        try
        {
            using(var origin=Process.GetProcessById(pid))
                if(!origin.WaitForExit(5000))throw new IOException("O assistente ainda está em uso. Tente novamente.");
        }
        catch(ArgumentException){}
        if(!Same(folder,System.Environment.GetEnvironmentVariable("VITRA_UNINSTALL_ROOT")) ||
            !File.Exists(installed) || Digest(installed)!=Digest(self))throw new IOException("A instalação mudou. Inicie a remoção novamente.");
        return ConfirmRemoval()?0:2;
    }

    // Windows locks the temporary executable until exit. Only the generated GUID
    // and PID are passed to a fixed cleanup command, never a path or user text.
    static void CleanupAfterExit(Guid token)
    {
        string ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        const string command=@"$ErrorActionPreference='Stop'; $id=[guid]::ParseExact($env:VITRA_CLEANUP_ID,'N'); "+
            @"$file=[IO.Path]::Combine([IO.Path]::GetTempPath(),'Vitra-'+$id.ToString('N')+'.exe'); "+
            @"$p=Get-Process -Id ([int]$env:VITRA_CLEANUP_PID) -ErrorAction SilentlyContinue; "+
            @"if($p){if($p.Path -ne $file){exit 1}; $p.WaitForExit()}; Remove-Item -LiteralPath $file";
        var start=new ProcessStartInfo(ps,"-NoProfile -NonInteractive -Command \""+command+"\""){
            UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
        start.EnvironmentVariables["VITRA_CLEANUP_PID"]=Process.GetCurrentProcess().Id.ToString();
        start.EnvironmentVariables["VITRA_CLEANUP_ID"]=token.ToString("N");
        using(Process.Start(start)){}
    }
#endif
}
