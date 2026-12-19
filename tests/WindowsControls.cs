using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Controls;
using SoundFlow;
using Windows.Media;
static partial class Tests
{
    static async Task TransportTest()
    {
        using(var db=new Store())
        {
            db.Set("folder",music);
            db.Set("videoFolder",Directory.CreateDirectory(Path.Combine(root,"Vídeos locais")).FullName);
            db.Set("volume",0);
            db.Set("notifications",0);
        }
        var view=new MainWindow{ShowInTaskbar=false, ShowActivated=false, Opacity=0, Left=8, Top=8};
        var model=(Shell)view.DataContext;
        // Exercise Loaded and WinRT against a real HWND without opening a visible desktop window.
        var handle=new WindowInteropHelper(view).EnsureHandle();
        view.ApplyTemplate();
        view.Measure(new Size(view.Width,view.Height));
        view.Arrange(new Rect(0,0,view.Width,view.Height));
        view.UpdateLayout();
        view.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        for(int n=0;n<200 && (!model.HasTracks || string.IsNullOrEmpty(model.Versions));n++)await Task.Delay(100);
        Check(model.HasTracks && Directory.Exists(model.VideoFolder) && model.Versions.Contains("FFmpeg"),
            "Inicialização da janela, indexação de músicas, pasta de vídeos e versões das ferramentas");
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var owner=view.GetType().GetField("mediaControls",flags).GetValue(view);
        if(owner==null)throw new Exception("A sessão de mídia do Windows está indisponível.");
        var field=owner.GetType().GetField("controls",flags);
        var handler=owner.GetType().GetMethod("Handle",flags);
        var controls=field.GetValue(owner) as SystemMediaTransportControls;
        model.PlayTrack.Execute(model.Filtered.First());
        for(int n=0;n<100 && !model.Playing;n++)await Task.Delay(100);
        Check(controls!=null && controls.IsEnabled && controls.PlaybackStatus==MediaPlaybackStatus.Playing &&
            controls.DisplayUpdater.MusicProperties.Title==model.NowTitle,
            "Painel de mídia do Windows ligado à janela e sincronizado com a faixa");
        model.Page="Vídeos";
        handler.Invoke(owner,new object[]{SystemMediaTransportControlsButton.Pause});
        Check(!model.Playing && controls.PlaybackStatus==MediaPlaybackStatus.Paused,"Pausa no manipulador dos controles do Windows em outra aba");
        handler.Invoke(owner,new object[]{SystemMediaTransportControlsButton.Play});
        Check(model.Playing && controls.PlaybackStatus==MediaPlaybackStatus.Playing,"Retomada pelo manipulador de mídia do Windows");
        var sampleVideo=Path.Combine(root,"Filme de verificação.mp4");
        await runner.Run(tools.FF,new[]{"-v","error","-f","lavfi","-i","testsrc2=size=320x180:rate=12:duration=20","-c:v","libx264","-pix_fmt","yuv420p","-n",sampleVideo},none);
        await model.OpenMedia(sampleVideo);
        for(int n=0;n<100 && !model.Cinema.Playing;n++)await Task.Delay(100);
        Check(model.Cinema.Playing && !model.Playing && controls.DisplayUpdater.Type==MediaPlaybackType.Video &&
            controls.DisplayUpdater.VideoProperties.Title==model.Cinema.Current.Title,"Troca do painel para o vídeo e pausa do áudio");
        Action<Key> press=key=>view.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,HwndSource.FromHwnd(handle),Environment.TickCount,key){RoutedEvent=Keyboard.PreviewKeyDownEvent});
        var theater=(Grid)view.FindName("Theater");
        double originalWidth=view.Width;
        press(Key.F);await Task.Delay(200);
        Check(Grid.GetRow(theater)==0 && view.WindowStyle==WindowStyle.None && view.ResizeMode==ResizeMode.NoResize,
            "F ativa a tela cheia na janela de verificação");
        press(Key.Escape);await Task.Delay(200);
        Check(Grid.GetRow(theater)==1 && view.ResizeMode==ResizeMode.CanResize && Math.Abs(view.Width-originalWidth)<3,"Esc restaura a janela");
        press(Key.Space);press(Key.Right);
        Check(!model.Cinema.Playing && model.Cinema.Position>=10,"Atalhos de pausa e avanço");
        press(Key.Left);press(Key.Up);press(Key.Up);press(Key.Down);
        Check(model.Cinema.Position<5 && model.Cinema.Volume>0,"Atalhos de retorno e volume");
        press(Key.M);Check(model.Cinema.Volume==0,"Tecla M silencia");
        press(Key.Space);
        await Task.Delay(3500);
        Check(((Grid)view.FindName("MovieControls")).Visibility==Visibility.Hidden,"Ocultar os controles depois de 3 s");
        press(Key.Escape);
        Check(!model.Cinema.Active && model.Page=="Vídeos","Esc retorna à biblioteca de vídeos");
        string broken=Path.Combine(root,"incompleto.mp4");
        File.WriteAllText(broken,"Exemplo propositalmente inválido");
        await model.OpenMedia(broken);
        for(int n=0;n<150 && !model.Cinema.Status.Contains("Falha") && !model.Cinema.Status.Contains("Não foi");n++)await Task.Delay(100);
        Check(!model.Cinema.Playing && (model.Cinema.Status.Contains("Falha") || model.Cinema.Status.Contains("Não foi")),"Mensagem do player para MP4 inválido");
        model.Cinema.Close();
        view.Close();
    }
}
