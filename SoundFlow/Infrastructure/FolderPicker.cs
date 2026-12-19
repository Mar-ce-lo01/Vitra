using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace SoundFlow
{
    static class FolderPicker
    {
        [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
        class FileOpenDialog { }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("42F85136-DB7E-439C-85F1-E4075D135FC8")]
        interface IDialog
        {
            [PreserveSig] int Show(IntPtr hwnd);
            void SetFileTypes(uint count,IntPtr value);
            void SetFileTypeIndex(uint value);
            void GetFileTypeIndex(out uint value);
            void Advise(IntPtr sink,out uint id);
            void Unadvise(uint id);
            void SetOptions(uint flags);
            void GetOptions(out uint flags);
            void SetDefaultFolder(IShellItem folder);
            void SetFolder(IShellItem folder);
            void GetFolder(out IShellItem folder);
            void GetCurrentSelection(out IShellItem item);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)]string value);
            void GetFileName(out IntPtr value);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)]string value);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)]string value);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)]string value);
            void GetResult(out IShellItem item);
        }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
        interface IShellItem
        {
            void BindToHandler(IntPtr a,IntPtr b,IntPtr c,out IntPtr d);
            void GetParent(out IShellItem parent);
            void GetDisplayName(uint sigdn,[MarshalAs(UnmanagedType.LPWStr)]out string name);
        }
        public static string Pick(bool video)
        {
            var dialog = (IDialog)new FileOpenDialog();
            try
            {
                uint flags;
                dialog.GetOptions(out flags);
                dialog.SetOptions(flags | 0x20 | 0x40 | 0x800);
                dialog.SetTitle(video?"Escolher pasta de vídeos":"Escolher pasta de músicas");
                dialog.SetOkButtonLabel("Usar esta pasta");
                int result = dialog.Show(new WindowInteropHelper(Application.Current.MainWindow).Handle);
                if (result == unchecked((int)0x800704C7)) return null;
                Marshal.ThrowExceptionForHR(result);
                IShellItem item;
                dialog.GetResult(out item);
                try { string name; item.GetDisplayName(0x80058000, out name); return name; }
                finally { Marshal.ReleaseComObject(item); }
            }
            finally { Marshal.ReleaseComObject(dialog); }
        }
    }
}
