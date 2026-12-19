using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Collections.Generic;
using SoundFlow;

static partial class Tests
{
    static int failures;
    static readonly string work = Path.GetFullPath(".build");
    static readonly string root = Path.Combine(work,"Teste música & 100% # " + Guid.NewGuid().ToString("N").Substring(0,6));
    static readonly string music = Path.Combine(root,"Músicas d'água");
    static readonly string sample = Path.Combine(music,"Série & água #1.mp3");
    static readonly Processes runner = new Processes();
    static readonly Tools tools = new Tools();
    static readonly CancellationToken none = CancellationToken.None;
    static void Check(bool ok,string text)
    {
        Console.WriteLine((ok ? "OK    " : "FALHA ") + text);
        if (!ok) failures++;
    }
    static void BoundClick(Button button)
    {
        if (button.Command == null || !button.Command.CanExecute(button.CommandParameter)) throw new Exception("Botão sem comando ativo: " + button.Name);
        button.Command.Execute(button.CommandParameter);
    }
    static async Task Render(MainWindow window,string name,int w = 1280,int h = 806)
    {
        var frame = (Grid)window.FindName("Frame");
        window.ResizeHeader(w);
        frame.Measure(new Size(w,h)); frame.Arrange(new Rect(0,0,w,h)); frame.UpdateLayout();
        await Task.Delay(260);
        frame.UpdateLayout();
        var image = new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        image.Render(frame);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using (var output = File.Create(Path.Combine(work,name + ".png"))) encoder.Save(output);
    }
    static async Task TestUi()
    {
        var view = new MainWindow();
        var model = (Shell)view.DataContext;
        await Render(view,"TelaInicial");
        var empty = Directory.CreateDirectory(Path.Combine(root,"Vazia")).FullName;
        await model.SwitchFolder(empty);
        await Render(view,"vazia");
        await model.ImportFiles(new[]{sample,sample});
        Check(model.Filtered.Count==1 && File.Exists(sample) && Directory.GetFiles(empty).Length==1 &&
              File.ReadAllBytes(sample).SequenceEqual(File.ReadAllBytes(Path.Combine(empty,Path.GetFileName(sample)))),
              "Importação local mantém o original e evita duplicatas");
        await model.SwitchFolder(music);
        await Render(view,"inicio");
        foreach (string name in new[] {"NavLibrary","NavVideo","NavDownloads","NavMixes","NavHistory","NavSettings","NavHome"})
        {
            var button = (Button)view.FindName(name);
            BoundClick(button);
            await Task.Delay(25);
            Check(model.Page == button.Content.ToString(),"Navegação · " + model.Page);
            await Render(view,name,940,602);
        }
        model.NewName = "Café + mar"; model.CreateMix.Execute(null);
        Check(model.HasMix,"Criar playlist");
        if (model.Filtered.Count > 0)
        {
            var t = model.Filtered.First();
            model.ChooseMix.Execute(t); model.Include.Execute(model.SelectedMix);
            Check(model.MixTracks.Count == 1, "Incluir faixa em playlist");
            model.Heart.Execute(t); model.Favorites = true; Check(model.Filtered.Count == 1,"Favoritos");
            model.Search = "impossível & filtro"; Check(model.Filtered.Count == 0,"Busca sem resultados");
            model.Search = "Canção"; Check(model.Filtered.Count == 1, "Busca com acentuação");
            model.Favorites = false; model.Search = ""; model.Filter = "MP3"; model.Order = "Título";
            model.Page = "Músicas"; await Render(view,"biblioteca");
            model.Enqueue.Execute(t); Check(model.HasQueue,"Adicionar à fila de reprodução");
            model.RemoveQueue.Execute(t); Check(!model.HasQueue,"Remover da fila de reprodução");
            model.Page = "Início";
            model.Volume = 0;
            model.PlayTrack.Execute(t);
            for (int i = 0; i < 100 && model.Opening; i++) await Task.Delay(100);
            await Task.Delay(720);
            Check(model.Playing && model.Position > .15 && model.Current == t,"Reprodução pelo comando vinculado à janela");
            model.PlayPause.Execute(null);
            Check(!model.Playing,"Pausar pelo comando do player");
            await Render(view,"player");
        }
        model.Format = "WAV"; model.Rate = 256; model.Volume = .31;
        view.Close();
        using (var db = new Store())
        {
            Check(db.Get("folder","") == music && db.Get("rate","") == "256" && db.Get("format","") == "WAV" && db.Get("volume","") == "0.31","Reabrir SQLite · pasta, formato, taxa e volume");
            Check(db.Cached().Values.Any(t => t.Favorite) && db.Members("Café + mar").Count == 1,"Reabrir SQLite · favoritos e playlists");
        }
    }

    static async Task Prepare()
    {
        Directory.CreateDirectory(music);
        Paths.Root = Directory.CreateDirectory(Path.Combine(root,"Dados")).FullName;
        tools.Detect();
        Check(tools.Ready, "Localizar yt-dlp, FFmpeg, FFprobe");
        if (!tools.Ready) throw new Exception("Testes de integração exigem as ferramentas no PATH.");
        var empty = new Tools(); empty.Detect(new[] {root});
        Check(!empty.Ready && empty.Yt == null && empty.FF == null && empty.Probe == null, "Dependências ausentes");
        await runner.Run(tools.FF,new[] { "-v","error","-f","lavfi","-i","sine=frequency=331:duration=6","-i",Path.GetFullPath("SoundFlow/Assets/Lago.png"),
            "-map","0:a","-map","1:v","-c:a","libmp3lame","-c:v","mjpeg","-vf","scale=300:100","-disposition:v","attached_pic",
            "-metadata","title=Canção de teste","-metadata","artist=Tom sintético","-metadata","album=Verificação","-n",sample },none);
        Check(File.Exists(sample),"Criar áudio sintético em caminho com espaços, &, %, #, apóstrofo e acentos");
    }
    static async Task Go(string mode)
    {
        if(mode=="phase3"){await PhaseThree();return;}
        if(mode=="phase1" || mode=="phase1-online"){await PhaseOne(mode=="phase1-online");return;}
        Console.WriteLine("Dados isolados: " + root);
        if (mode == "online") { await Online(); return; }
        await Prepare();
        if(mode=="phase5"){await PhaseFive();return;}
        if(mode=="transport"){await TransportTest();return;}
        if(mode=="test") Migration();
        if(mode=="video" || mode=="toggle"){await Video();return;}
        await TestUi();
        if (mode != "ui") {await Integration(mode); await Video();}
    }
    [STAThread] public static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args[0] == "resources")
        {
            var application = new App();
            application.InitializeComponent();
            Check(application.StartupUri.ToString() == "MainWindow.xaml" && application.TryFindResource("Mint") != null,
                "Inicializar App.xaml, tema e URI da janela do executável");
            return failures;
        }
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources = new ResourceDictionary { Source = new Uri("pack://application:,,,/Vitra;component/Theme.xaml") };
        app.DispatcherUnhandledException += (s,e) => { Console.WriteLine(e.Exception); failures++; e.Handled = true; app.Shutdown(); };
        app.Startup += async (s,e) =>
        {
            try { await Go(args[0]); }
            catch (Exception ex) { failures++; Console.WriteLine(ex); }
            finally { app.Shutdown(); }
        };
        app.Run();
        Console.WriteLine("Falhas: " + failures);
        return failures == 0 ? 0 : 1;
    }
}
