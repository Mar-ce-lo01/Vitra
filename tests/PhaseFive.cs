using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using SoundFlow;

static partial class Tests
{
    static async Task WaitForMusic(Shell vm)
    {
        for(int i=0;i<120 && (vm.Opening || !vm.Playing || vm.Position<=.1);i++)await Task.Delay(100);
        if(!vm.Playing || vm.Position<=.1)throw new Exception("O áudio não avançou.");
    }
    static async Task PhaseFive()
    {
        string file=Path.Combine(music,"Noite sem capa.mp3");
        await runner.Run(tools.FF,new[]{"-v","error","-f","lavfi","-i","anullsrc=r=44100:cl=stereo",
            "-t","55","-metadata","title=Noite de verão","-metadata","artist=Som de teste","-n",file},none);
        var window=new MainWindow();
        var vm=(Shell)window.DataContext;
        Func<string,Button> button=name=>(Button)window.FindName(name);
        Func<string,Slider> slider=name=>(Slider)window.FindName(name);
        Action<string> click=name=>BoundClick(button(name));
        var toggle=button("PanelToggle");
        var panel=(Border)window.FindName("NowPanel");
        vm.Volume=0;
        await vm.SwitchFolder(music);
        vm.Page="Músicas";
        var first=vm.Filtered.Single(t=>t.FileName==sample);
        var second=vm.Filtered.Single(t=>t.FileName==file);
        var tracks=new[]{first,second};
        Check(!vm.PanelOpen && !vm.HasCurrent,"Perfil novo inicia sem painel");
        vm.PlaySet(tracks,first);
        await WaitForMusic(vm);
        await Render(window,"fase5-musicas",1380,795);
        using(var db=new Store())Check(db.Get("playerPanel","")=="open","Primeira abertura registrada sem ação manual");
        Check(vm.PanelOpen && panel.Visibility==Visibility.Visible && File.Exists(first.Art) &&
            ((ContentControl)window.FindName("PanelArt")).Content==first,"Primeira reprodução abre o painel com a capa");
        Check((string)toggle.ToolTip=="Recolher painel de reprodução" &&
            AutomationProperties.GetName(toggle)==vm.PanelHint,"Nome acessível e dica para recolher");
        Check(button("PlayButton").IsEnabled && button("PanelPlay").IsEnabled,"Controles habilitados após abrir o arquivo");
        click("PanelPlay");
        Check(!vm.Playing && Equals(button("PlayButton").Content,vm.PlayIcon),"Pausa no painel refletida na barra");
        click("PlayButton");
        Check(vm.Playing && Equals(button("PanelPlay").Content,vm.PlayIcon),"Reprodução na barra refletida no painel");
        click("BarNext");await WaitForMusic(vm);
        Check(vm.Current==second && ((TextBlock)window.FindName("PanelTitle")).Text==second.Title &&
            ((TextBlock)window.FindName("PanelArtist")).Text==second.Artist,"Avançar pela barra atualiza título e artista");
        await Render(window,"fase5-sem-capa");
        Check(!File.Exists(second.Art) && ((ContentControl)window.FindName("BarArt")).Content==second &&
            ((ContentControl)window.FindName("PanelArt")).Content==second,"Faixa sem capa nos dois controles");
        click("PlayButton");
        Check(!vm.Playing && Equals(button("PanelPlay").Content,vm.PlayIcon),"Pausa pela barra");
        slider("PanelSeek").SetCurrentValue(Slider.ValueProperty,12.0);
        await Task.Delay(100);
        Check(Math.Abs(slider("Seek").Value-12)<.4 && Math.Abs(slider("Seek").Maximum-vm.Duration)<.01,
            "Posição do painel para a barra e duração");
        slider("Seek").SetCurrentValue(Slider.ValueProperty,20.0);
        await Task.Delay(100);
        // Windows may report a different decoded length than the nominal MP3 input duration.
        Func<string,string> label=name=>((TextBlock)window.FindName(name)).Text;
        Console.WriteLine("Relógios · "+vm.Elapsed+" / "+vm.Total+" · "+vm.Duration+" s");
        Check(Math.Abs(slider("PanelSeek").Value-20)<.4 && Math.Abs(vm.Duration-55)<2 &&
            label("PanelElapsed")==label("BarElapsed") && label("BarElapsed")==Display.Clock(vm.Position) &&
            label("PanelTotal")==label("BarTotal") && label("BarTotal")==Display.Clock(vm.Duration),
            "Posição da barra para o painel e relógios");
        slider("BarVolume").SetCurrentValue(Slider.ValueProperty,.38);
        Check(Math.Abs(slider("PanelVolume").Value-.38)<.001,"Volume da barra para o painel");
        slider("PanelVolume").SetCurrentValue(Slider.ValueProperty,.64);
        Check(Math.Abs(slider("BarVolume").Value-.64)<.001,"Volume do painel para a barra");
        click("PanelMute");Check(vm.Volume==0 && slider("BarVolume").Value==0,"Silenciar no painel");
        click("BarMute");Check(Math.Abs(vm.Volume-.64)<.001 && slider("PanelVolume").Value>0,"Restaurar volume na barra");
        vm.Volume=0;
        click("BarHeart");await Task.Delay(40);
        Check(second.Favorite && Equals(button("PanelHeart").Content,second.Heart),"Favorito da barra para o painel");
        click("PanelHeart");await Task.Delay(40);
        Check(!second.Favorite && Equals(button("BarHeart").Content,second.Heart),"Favorito do painel para a barra");
        click("PanelShuffle");await Task.Delay(40);
        Check(vm.Shuffle && button("BarShuffle").Foreground==window.FindResource("Mint"),"Aleatório no painel");
        click("BarShuffle");await Task.Delay(40);
        Check(!vm.Shuffle && button("PanelShuffle").Foreground!=window.FindResource("Mint"),"Aleatório na barra");
        click("BarRepeat");await Task.Delay(40);
        Check(vm.Repeating && Equals(button("PanelRepeat").ToolTip,vm.RepeatHint),"Repetir fila pela barra");
        click("PanelRepeat");Check(vm.RepeatHint=="Repetir faixa" && Equals(button("BarRepeat").Content,vm.RepeatIcon),"Repetir faixa pelo painel");
        click("PanelRepeat");Check(!vm.Repeating,"Desligar repetição");
        click("PanelPlay");
        double before=vm.Position;
        await Render(window,"fase5-baixa",1450,595);
        await Render(window,"fase5-compacta",940,595);
        var frame=(Grid)window.FindName("Frame");
        var space=(Border)window.FindName("PageSpace");
        var volume=slider("BarVolume");
        var pt=toggle.TranslatePoint(new Point(),frame);
        Check(pt.X>volume.TranslatePoint(new Point(volume.ActualWidth,0),frame).X && pt.X+toggle.ActualWidth<=941 &&
            toggle.ActualWidth>=32 && volume.ActualWidth>60 && panel.ActualWidth>=220 &&
            space.ActualWidth>=470 && vm.HasTracks,"Janela mínima com biblioteca, painel e botão após volume");
        click("NavHome");await Render(window,"fase5-inicio",940,595);
        click("NavLibrary");await Render(window,"fase5-ampliada",1450,840);
        Check(vm.Current==second && vm.Position>before && vm.Playing && vm.PanelOpen,"Navegar e redimensionar sem interrupção");
        before=vm.Position;
        click("PanelToggle");await Render(window,"fase5-recolhido",940,595);
        Check(!vm.PanelOpen && panel.Visibility==Visibility.Collapsed && vm.Playing && vm.Position>=before &&
            AutomationProperties.GetName(toggle)=="Mostrar painel de reprodução" &&
            (string)toggle.ToolTip==vm.PanelHint,"Recolher sem perder posição e atualizar nome acessível");
        click("BarPrevious");await Task.Delay(160);
        Check(vm.Current==second && vm.Position<2,"Anterior reinicia após quatro segundos");
        click("BarPrevious");await WaitForMusic(vm);
        Check(vm.Current==first && !vm.PanelOpen,"Trocar faixa não reabre o painel");
        window.Close();

        window=new MainWindow();vm=(Shell)window.DataContext;
        await vm.SwitchFolder(music);
        vm.Volume=0;vm.PlaySet(tracks,second);await WaitForMusic(vm);
        await Render(window,"fase5-reinicio");
        Check(!vm.PanelOpen && vm.Playing,"Preferência recolhida após reinício");
        before=vm.Position;
        click("PanelToggle");await Task.Delay(550);
        Check(vm.PanelOpen && vm.Playing && vm.Current==second && vm.Position>before,"Reabertura manual sem reiniciar a música");
        vm.Position=0;click("PanelPrevious");await WaitForMusic(vm);
        Check(vm.Current==first && vm.PanelOpen,"Anterior pelo painel");
        click("PanelNext");await WaitForMusic(vm);
        Check(vm.Current==second && vm.PanelOpen,"Próxima pelo painel");
        window.Close();
        window=new MainWindow();vm=(Shell)window.DataContext;
        vm.Volume=0;vm.PlaySet(tracks,second);await WaitForMusic(vm);
        Check(vm.PanelOpen,"Preferência aberta após reinício");
        window.Close();
        using(var db=new Store())Check(db.Get("playerPanel","")=="open" && !db.Cached()[file].Favorite,
            "Estado do painel e favorito persistidos no banco isolado");
        string previous=Path.Combine(work,"distribuicao-anterior","Vitra-2.exe");
        if(!File.Exists(previous)){Console.WriteLine("Perfil 2.0 não testado · binário anterior ausente.");return;}
        Paths.Root=Directory.CreateDirectory(Path.Combine(root,"Perfil anterior")).FullName;
        var old=System.Reflection.Assembly.LoadFile(previous);
        old.GetType("SoundFlow.Paths").GetField("Root").SetValue(null,Paths.Root);
        var store=old.GetType("SoundFlow.Store");
        using(var db=(IDisposable)Activator.CreateInstance(store))
            store.GetMethod("Set").Invoke(db,new object[]{"folder",music});
        // Both assemblies have the same WPF resource URI. Reopen only the store and session here.
        using(var db=new Store())
        using(var migrated=CreatePhaseShell(db,runner))
        {
            migrated.Volume=0;migrated.PlaySet(tracks,second);await WaitForMusic(migrated);
            Check(!migrated.PanelOpen && migrated.Folder==music,"Perfil 2.0 preserva a biblioteca e inicia com o painel recolhido");
        }
    }
}
