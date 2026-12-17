using System;
using System.Windows;
using System.Reflection;
[assembly: AssemblyTitle("Vitra")]
[assembly: AssemblyProduct("Vitra")]
[assembly: AssemblyVersion("2.0.0.0")]
namespace SoundFlow
{
    public partial class App : Application
    {
        public App()
        {
            DispatcherUnhandledException += (s,e) => {
                Paths.Log(e.Exception);
                MessageBox.Show(e.Exception.GetBaseException().Message,"Vitra",MessageBoxButton.OK,MessageBoxImage.Error);
                e.Handled = true;
                if (MainWindow == null || !MainWindow.IsVisible) Shutdown(1);
            };
        }
    }
}
