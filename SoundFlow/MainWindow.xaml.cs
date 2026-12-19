using System;
using System.ComponentModel;
using System.Windows.Input;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Shell;
using Forms=System.Windows.Forms;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace SoundFlow
{
    public partial class MainWindow : Window
    {
        readonly Store store;
        readonly Shell vm;
        MediaControls mediaControls;
        public MainWindow()
        {
            InitializeComponent();
            AllowDrop = true;
            PreviewDragOver += (s,e) => {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.Copy; e.Handled = true; }
            };
            Drop += OnDrop;
            var work = SystemParameters.WorkArea;
            double scale = Math.Min(1,Math.Min(work.Width / MinWidth,work.Height / MinHeight));
            if (scale > 0 && scale < 1)
            {
                Frame.LayoutTransform = new System.Windows.Media.ScaleTransform(scale,scale);
                MinWidth = Math.Floor(MinWidth * scale);
                MinHeight = Math.Floor(MinHeight * scale);
                var chrome = (System.Windows.Shell.WindowChrome)System.Windows.Shell.WindowChrome.GetWindowChrome(this).Clone();
                chrome.CaptionHeight = 35 * scale;
                System.Windows.Shell.WindowChrome.SetWindowChrome(this,chrome);
            }
            else scale = 1;
            Width = Math.Min(Width,work.Width);
            Height = Math.Min(Height,work.Height);
            var tools = new Tools();
            tools.Detect();
            var processes = new Processes();
            store = new Store();
            vm = new Shell(store,tools,new Library(tools,store,processes),new Downloads(tools,processes,store),new Player(tools,processes));
            DataContext = vm;
            vm.CloseForUpdate=()=>{forceExit=true;Close();};
            SizeChanged += (s,e) => ResizeHeader(ActualWidth / scale);
            StateChanged += (s,e) => {
                Frame.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness();
                Zoom.Content = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
            };
            Loaded += async (s,e) => {
                if(mediaControls==null)
                    try { mediaControls=new MediaControls(new WindowInteropHelper(this).Handle,vm); }
                    catch(Exception ex) { Paths.Log(ex); }
                SetUpTray();
                bool trial=App.Trial!=null;
                if(trial || App.Restored)vm.RestoreSession();
                var initialize=vm.Initialize();
                if(trial)
                {
                    IsEnabled=false;
                    await Dispatcher.InvokeAsync(()=>UpdateLayout(),DispatcherPriority.ApplicationIdle);
                    if(!vm.Tools.Ready)throw new InvalidOperationException("Ferramentas ausentes.");
                    using(var ready=System.Threading.EventWaitHandle.OpenExisting("Local\\Vitra-"+App.Trial))ready.Set();
                    for(int i=0;i<100 && vm.recovery.Pending;i++)await Task.Delay(100);
                    if(vm.recovery.Pending){forceExit=true;Close();return;}
                    App.Trial=null;IsEnabled=true;
                }
                if(trial || App.Restored)store.Set("updateSession","");
                await initialize;
                await vm.StartUpdates(trial || App.Restored);
            };
            vm.Cinema.PropertyChanged+=(s,e)=>{
                if(e.PropertyName=="" || e.PropertyName=="Active")
                {
                    if(!vm.Cinema.Active){ if(fullscreen) Screen(false); controls.Stop(); }
                    else WakeVideo(null,null);
                }
            };
            controls.Tick+=(s,e)=>{
                if(vm.Cinema.Playing && !Transport.IsMouseOver)
                    MovieControls.Visibility=Visibility.Hidden;
            };
            PreviewKeyDown+=MovieKeys;
            StateChanged+=(s,e)=>{if(WindowState==WindowState.Minimized && vm.ToTray && tray!=null)HideToTray();};
            Closing += OnClosing;
            Closed += (s,e) => { controls.Stop(); if(mediaControls!=null)mediaControls.Dispose(); if(tray!=null)tray.Dispose(); vm.Dispose(); store.Dispose(); };
        }

        void PlayerAreaSize(object sender,SizeChangedEventArgs e)
        {
            double width=e.NewSize.Width;
            NowPanel.Width=Math.Max(228,Math.Min(400,Math.Min((width+226)*.26,width-670)));
        }

        void PageSpaceSize(object sender,SizeChangedEventArgs e)
        {
            // Keep the existing pages usable at the minimum window size without covering them.
            double scale=Math.Min(1,Math.Max(.70,e.NewSize.Width/670));
            PageContent.LayoutTransform=scale==1?System.Windows.Media.Transform.Identity:
                new System.Windows.Media.ScaleTransform(scale,scale);
        }

        public void ResizeHeader(double width)
        {
            Hero.Height = Math.Max(106,Math.Min(188,(width-226)*.119));
        }
        void FocusLink(object sender,RoutedEventArgs e)
        {
            vm.Page = "Início";
            Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(() => { UrlBox.Focus(); UrlBox.SelectAll(); UrlBox.BringIntoView(); }));
        }
        async void OnDrop(object sender, DragEventArgs e)
        {
            try
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length == 0 || vm.HasOverlay) return;
                string movie=Array.Find(files,path=>System.IO.Path.GetExtension(path).Equals(".mp4",StringComparison.OrdinalIgnoreCase));
                if(movie!=null){ e.Handled=true; await vm.OpenMedia(movie);return; }
                var music = Array.FindAll(files,path => System.IO.File.Exists(path) && Library.Supported(path));
                if (music.Length == 0) { vm.Message("Arraste arquivos de áudio compatíveis.",true); return; }
                e.Handled = true;
                await vm.OpenPaths(music);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { vm.Error(ex); }
        }
        void Minimize(object sender,RoutedEventArgs e) { SystemCommands.MinimizeWindow(this); }
        void Maximize(object sender,RoutedEventArgs e)
        {
            if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
            else SystemCommands.MaximizeWindow(this);
        }
        void ExitWindow(object sender,RoutedEventArgs e) { Close(); }
        Forms.NotifyIcon tray;
        bool forceExit, fullscreen;
        WindowState prior;
        Rect oldBounds;
        WindowChrome originalChrome;
        readonly DispatcherTimer controls=new DispatcherTimer {Interval=TimeSpan.FromSeconds(3)};
        void SetUpTray()
        {
            if(tray!=null)return;
            tray=new Forms.NotifyIcon { Text="Vitra",Icon=System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location) };
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("Abrir Vitra",null,(s,e)=>RestoreFromTray());
            menu.Items.Add("Reproduzir ou pausar",null,(s,e)=>{if(vm.Cinema.Active)vm.Cinema.Toggle();else vm.PlayPause.Execute(null);});
            menu.Items.Add("Sair",null,(s,e)=>{forceExit=true;Close();});
            tray.ContextMenuStrip=menu;
            tray.DoubleClick+=(s,e)=>RestoreFromTray();
            tray.BalloonTipClicked+=(s,e)=>{RestoreFromTray();vm.Page="Downloads";};
            tray.BalloonTipClosed+=(s,e)=>{if(IsVisible && tray!=null)tray.Visible=false;};
            vm.Completed+=title=>{
                try
                {
                    tray.Visible=true;
                    tray.ShowBalloonTip(3500,"Vitra · Download concluído",Paths.Short(title,170),Forms.ToolTipIcon.Info);
                }
                catch(Exception ex){Paths.Log(ex);}
            };
        }
        void RestoreFromTray(){ Show();WindowState=WindowState.Normal;Activate();tray.Visible=false; }
        void HideToTray(){if(tray==null)return; tray.Visible=true;Hide();}
        void VideoGridSize(object sender,SizeChangedEventArgs e)
        {
            var shell=DataContext as Shell;
            if(shell!=null && e.NewSize.Width>0)shell.SizeCards(e.NewSize.Width);
        }
        void WakeVideo(object sender,MouseEventArgs e)
        {
            MovieControls.Visibility=Visibility.Visible;controls.Stop();controls.Start();
        }
        void VideoClick(object sender,MouseButtonEventArgs e)
        {
            if(e.ClickCount==2)Screen(!fullscreen);else vm.Cinema.Toggle();
            WakeVideo(null,null);
        }
        void MovieKeys(object sender,KeyEventArgs e)
        {
            if(!vm.Cinema.Active)return;
            switch(e.Key)
            {
                case Key.F:Screen(!fullscreen);break;
                case Key.Escape:if(fullscreen)Screen(false);else vm.ControlVideo.Execute("back");break;
                case Key.MediaPlayPause:case Key.Space:vm.Cinema.Toggle();break;
                case Key.M:vm.Cinema.Mute();break;
                case Key.Right:vm.ControlVideo.Execute("forward");break;
                case Key.Left:vm.ControlVideo.Execute("rewind");break;
                case Key.Up:vm.ControlVideo.Execute("up");break;
                case Key.Down:vm.ControlVideo.Execute("down");break;
                default:return;
            }
            e.Handled=true;WakeVideo(null,null);
        }
        void ToggleScreen(object sender,RoutedEventArgs e){Screen(!fullscreen);}
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
        void Screen(bool full)
        {
            if(fullscreen==full)return;
            fullscreen=full;
            if(full)
            {
                prior=WindowState;
                var handle=new WindowInteropHelper(this).Handle;
                var bounds=Forms.Screen.FromHandle(handle).Bounds;
                WindowState=WindowState.Normal;oldBounds=new Rect(Left,Top,Width,Height);
                originalChrome=WindowChrome.GetWindowChrome(this);
                WindowChrome.SetWindowChrome(this,null);
                WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
                Grid.SetRow(Theater,0);Grid.SetRowSpan(Theater,3);
                // The window is already visible during playback. Preserve visibility and focus.
                SetWindowPos(handle,IntPtr.Zero,bounds.Left,bounds.Top,bounds.Width,bounds.Height,0x0010);
            }
            else
            {
                Grid.SetRow(Theater,1);Grid.SetRowSpan(Theater,2);
                WindowStyle=WindowStyle.SingleBorderWindow;ResizeMode=ResizeMode.CanResize;
                WindowChrome.SetWindowChrome(this,originalChrome);
                Left=oldBounds.X;Top=oldBounds.Y;Width=oldBounds.Width;Height=oldBounds.Height;
                WindowState=prior;
            }
        }
        void OnClosing(object sender,CancelEventArgs e)
        {
            if(!forceExit && tray!=null && vm.CloseMode=="Minimizar para a bandeja")
            {e.Cancel=true;HideToTray();return;}
            if(tray!=null && (vm.Busy || (!forceExit && vm.CloseMode=="Perguntar")))
            {
                var result=MessageBox.Show(this,vm.Busy?"Encerrar o Vitra e pausar a fila de downloads?":"Encerrar o Vitra?",
                    "Vitra",MessageBoxButton.YesNo,MessageBoxImage.Question);
                if(result!=MessageBoxResult.Yes){forceExit=false;e.Cancel=true;}
            }
        }
    }
}
