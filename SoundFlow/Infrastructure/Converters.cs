using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media.Imaging;
namespace SoundFlow
{
    public class NotVisible : IValueConverter
    {
        public object Convert(object v,Type t,object p,CultureInfo c) { return v is bool && (bool)v ? Visibility.Collapsed : Visibility.Visible; }
        public object ConvertBack(object v,Type t,object p,CultureInfo c) { throw new NotSupportedException(); }
    }
    public class Match : IValueConverter, IMultiValueConverter
    {
        public object Convert(object v,Type t,object p,CultureInfo c) { return Equals(v,p) ? Visibility.Visible : Visibility.Collapsed; }
        public object Convert(object[] v,Type t,object p,CultureInfo c) { return v.Length == 2 && Equals(v[0],v[1]); }
        public object ConvertBack(object v,Type t,object p,CultureInfo c) { throw new NotSupportedException(); }
        public object[] ConvertBack(object v,Type[] t,object p,CultureInfo c) { throw new NotSupportedException(); }
    }
    public class ArtConverter : IValueConverter
    {
        public object Convert(object v,Type t,object p,CultureInfo c)
        {
            string art = v as string;
            if (!File.Exists(art)) return null;
            try
            {
                var image = new BitmapImage();
                image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = 480;
                image.UriSource = new Uri(art,UriKind.Absolute);
                image.EndInit(); image.Freeze();
                return image;
            }
            catch (Exception ex) { Paths.Log(ex); return null; }
        }
        public object ConvertBack(object v,Type t,object p,CultureInfo c) { throw new NotSupportedException(); }
    }
}
