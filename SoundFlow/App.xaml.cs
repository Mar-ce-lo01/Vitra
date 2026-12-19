using System;
using System.Windows;
using System.Reflection;
[assembly: AssemblyTitle("Vitra")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Testes")]
namespace SoundFlow
{
    public partial class App : Application
    {
        internal static string Trial;
        internal static bool Restored;
        protected override void OnStartup(StartupEventArgs e)
        {
            var recovery=new Recovery(AppDomain.CurrentDomain.BaseDirectory);
            if(recovery.Installed && recovery.Pending)
            {
                Guid token;
                if(e.Args.Length!=2 || e.Args[0]!="--vitra-trial" || !Guid.TryParseExact(e.Args[1],"N",out token))
                {
                    recovery.ResumePending();
                    Shutdown();return;
                }
                Trial=e.Args[1];
            }
            Restored=e.Args.Length==1 && e.Args[0]=="--vitra-restored";
            base.OnStartup(e);
        }
        public App()
        {
            DispatcherUnhandledException += (s,e) => {
                Paths.Log(e.Exception);
                if(Trial!=null){e.Handled=true;Shutdown(1);return;}
                MessageBox.Show(e.Exception.GetBaseException().Message,"Vitra",MessageBoxButton.OK,MessageBoxImage.Error);
                e.Handled = true;
                if (MainWindow == null || !MainWindow.IsVisible) Shutdown(1);
            };
        }
    }
}
