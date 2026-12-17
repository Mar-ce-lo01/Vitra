using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows.Threading;
using Windows.Media;

namespace SoundFlow
{
    // The desktop interop factory binds one Windows transport session to this WPF window.
    internal sealed class MediaControls : IDisposable
    {
        [ComImport,Guid("ddb0472d-c911-4a1f-86d9-dc3d71a95f5a"),InterfaceType(ComInterfaceType.InterfaceIsIInspectable)]
        interface IWindowControls
        {
            [return: MarshalAs(UnmanagedType.IInspectable)]
            object GetForWindow(IntPtr handle,ref Guid iid);
        }
        readonly Shell shell;
        readonly Dispatcher dispatcher;
        SystemMediaTransportControls controls;
        object published;
        public MediaControls(IntPtr window,Shell vm)
        {
            shell=vm;
            dispatcher=Dispatcher.CurrentDispatcher;
            var factory=(IWindowControls)WindowsRuntimeMarshal.GetActivationFactory(typeof(SystemMediaTransportControls));
            var iid=new Guid("99fa3ff4-1742-42a6-902e-087d41f965ec");
            controls=(SystemMediaTransportControls)factory.GetForWindow(window,ref iid);
            controls.IsPlayEnabled=controls.IsPauseEnabled=true;
            controls.IsEnabled=false;
            controls.ButtonPressed+=Pressed;
            shell.PropertyChanged+=Update;
            shell.Cinema.PropertyChanged+=Update;
            Update(null,new PropertyChangedEventArgs(""));
        }
        void Update(object sender,PropertyChangedEventArgs e)
        {
            if(controls==null)return;
            if(!string.IsNullOrEmpty(e.PropertyName) && e.PropertyName!="Active" && e.PropertyName!="Current" &&
                e.PropertyName!="Playing" && e.PropertyName!="HasQueue")return;
            try
            {
                bool video=shell.Cinema.Active;
                object item=video?(object)shell.Cinema.Current:shell.Current;
                controls.IsEnabled=item!=null;
                if(published!=item)
                {
                    var info=controls.DisplayUpdater;
                    info.ClearAll();
                    if(video)
                    {
                        info.Type=MediaPlaybackType.Video;
                        info.VideoProperties.Title=shell.Cinema.Current.Title ?? "";
                    }
                    else if(item!=null)
                    {
                        info.Type=MediaPlaybackType.Music;
                        info.MusicProperties.Title=shell.Current.Title ?? "";
                        info.MusicProperties.Artist=shell.Current.Artist ?? "";
                        info.MusicProperties.AlbumTitle=shell.Current.Album ?? "";
                    }
                    info.Update();
                    published=item;
                }
                controls.IsNextEnabled=controls.IsPreviousEnabled=!video && shell.HasQueue;
                controls.PlaybackStatus=item==null?MediaPlaybackStatus.Closed :
                    (video?shell.Cinema.Playing:shell.Playing)?MediaPlaybackStatus.Playing:MediaPlaybackStatus.Paused;
            }
            catch(Exception ex){ Paths.Log(ex);Dispose(); }
        }
        void Pressed(SystemMediaTransportControls sender,SystemMediaTransportControlsButtonPressedEventArgs args)
        {
            var button=args.Button;
            if(!dispatcher.HasShutdownStarted)
                dispatcher.BeginInvoke(new Action(()=>Handle(button)));
        }
        void Handle(SystemMediaTransportControlsButton button)
        {
            if(controls==null)return;
            bool video=shell.Cinema.Active;
            if(button==SystemMediaTransportControlsButton.Play || button==SystemMediaTransportControlsButton.Pause)
            {
                if((video?shell.Cinema.Playing:shell.Playing)==(button==SystemMediaTransportControlsButton.Play))return;
                if(video)shell.Cinema.Toggle();
                else if(shell.Current!=null && shell.PlayPause.CanExecute(null))shell.PlayPause.Execute(null);
            }
            else if(!video && shell.HasQueue)
            {
                if(button==SystemMediaTransportControlsButton.Next)shell.Next.Execute(null);
                else if(button==SystemMediaTransportControlsButton.Previous)shell.Previous.Execute(null);
            }
        }
        public void Dispose()
        {
            shell.PropertyChanged-=Update;
            shell.Cinema.PropertyChanged-=Update;
            var session=controls;
            if(session==null)return;
            controls=null;
            try
            {
                session.ButtonPressed-=Pressed;
                session.PlaybackStatus=MediaPlaybackStatus.Closed;
                session.IsEnabled=false;
            }
            catch(Exception ex){Paths.Log(ex);}
        }
    }
}
