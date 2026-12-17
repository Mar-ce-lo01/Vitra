using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class BuildIcon
{
    public static void Main(string[] args)
    {
        var sizes = new[]{16,24,32,48,64,128,256};
        var images = new List<byte[]>();
        foreach (var size in sizes)
        using (var canvas = new Bitmap(size,size))
        using (var g = Graphics.FromImage(canvas))
        using (var png = new MemoryStream())
        using (var background = new GraphicsPath())
        using (var gradient = new LinearGradientBrush(new Point(20,10),new Point(215,240),Color.FromArgb(17,62,59),Color.FromArgb(5,19,24)))
        using (var pen = new Pen(Color.FromArgb(96,247,180),17))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(size / 256f,size / 256f);
            PointF[] left = { new PointF(4,26),new PointF(69,26),new PointF(128,128),new PointF(95,184) };
            PointF[] right = { new PointF(128,128),new PointF(187,26),new PointF(252,26), new PointF(160,184),new PointF(95,184) };
            using(var a = new LinearGradientBrush(new Point(20,26),new Point(92,173),Color.FromArgb(126,255,191),Color.FromArgb(21,144,95)))
            using(var b = new LinearGradientBrush(new Point(211,26),new Point(132,177),Color.FromArgb(141,255,200),Color.FromArgb(47,183,123)))
            using(var c = new SolidBrush(Color.FromArgb(119,240,180)))
            {
                g.FillPolygon(a,left); g.FillPolygon(b,right);
                g.FillPolygon(c,new[] {new Point(69,128),new Point(187,128),new Point(128,230)});
            }
            canvas.Save(png,ImageFormat.Png);
            images.Add(png.ToArray());
        }
        using(var file = new BinaryWriter(File.Create(args[0])))
        {
            file.Write((ushort)0); file.Write((ushort)1); file.Write((ushort)sizes.Length);
            int offset = 6 + sizes.Length * 16;
            for(int i=0;i<sizes.Length;i++)
            {
                file.Write((byte)sizes[i]); file.Write((byte)sizes[i]);
                file.Write((ushort)0); file.Write((ushort)1); file.Write((ushort)32);
                file.Write(images[i].Length); file.Write(offset); offset += images[i].Length;
            }
            foreach(var bytes in images) file.Write(bytes);
        }
    }
}
