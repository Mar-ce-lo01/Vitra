using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using SoundFlow;
[assembly: System.Reflection.AssemblyTitle("Recuperação do Vitra")]

static class RecoveryHost
{
    static readonly Recovery app=new Recovery(AppDomain.CurrentDomain.BaseDirectory);
    static void Wait(int pid,int timeout)
    {
        try
        {
            using(var parent=Process.GetProcessById(pid))
                if(!parent.WaitForExit(timeout))throw new IOException("O Vitra ainda está em uso.");
        }
        catch(ArgumentException){}
    }
    static Process Start(string file,string args)
    {
        return Process.Start(new ProcessStartInfo(file,args){WorkingDirectory=app.Root,UseShellExecute=false});
    }
    static bool Boot()
    {
        string token=Guid.NewGuid().ToString("N");
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,"Local\\Vitra-"+token))
        using(var child=Start(app.Exe,"--vitra-trial "+token))
        {
            for(int i=0;i<900;i++)
            {
                if(child.HasExited)return false;
                if(ready.WaitOne(100))return !child.WaitForExit(1200);
            }
            child.CloseMainWindow();
            if(!child.WaitForExit(5000)){child.Kill();child.WaitForExit();}
            return false;
        }
    }
    static void Restore(string reason)
    {
        app.Recover(reason);
        MessageBox.Show(reason+"\nA versão anterior foi restaurada. O registro está na pasta de recuperação.","Vitra");
        Start(app.Exe,"--vitra-restored");
    }
    [STAThread] static int Main(string[] args)
    {
        try
        {
            bool watcher=args.Length==2 && args[0]=="--watch";
            bool automatic=args.Length==3 && args[0]=="--apply";
            if(watcher)Wait(int.Parse(args[1]),-1);
            if(automatic)Wait(int.Parse(args[2]),30000);
            if(!watcher && !automatic && args.Length!=0)return 2;
            Directory.CreateDirectory(app.State);
            using(var gate=new FileStream(Path.Combine(app.State,"lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
            {
                if(app.Pending)
                {
                    // A trial exits on its own when the commit acknowledgement never arrives.
                    for(int i=0;i<150;i++)
                    {
                        try{using(File.Open(app.Exe,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}break;}
                        catch(FileNotFoundException){break;}
                        catch(IOException){Thread.Sleep(100);}
                    }
                    Restore("A atualização foi interrompida.");return 0;
                }
                if(watcher)return 0;
                if(!automatic && (!app.CanRestore() || MessageBox.Show("Restaurar a versão anterior do Vitra?",
                    "Vitra",MessageBoxButtons.YesNo)!=DialogResult.Yes))
                {
                    if(!app.CanRestore())MessageBox.Show("Nenhuma cópia compatível disponível.","Vitra");
                    return 0;
                }
                string id=automatic?args[1]:app.PrepareRestore();
                using(var watch=Start(Path.Combine(app.Root,Recovery.Helper),"--watch "+Process.GetCurrentProcess().Id))
                {
                    try{app.Apply(id,null,Boot);}
                    catch(Exception ex)
                    {
                        app.Log(ex.ToString());
                        if(!app.Pending)throw;
                        Restore("Não foi possível concluir a troca. "+ex.Message);
                        return 1;
                    }
                }
            }
            return 0;
        }
        catch(Exception ex)
        {
            app.Log(ex.ToString());
            MessageBox.Show("O Vitra não pôde concluir o procedimento. "+ex.Message+
                "\nFeche o aplicativo e execute Vitra.Recovery.exe na pasta de instalação.","Recuperação do Vitra");
            return 1;
        }
    }
}
