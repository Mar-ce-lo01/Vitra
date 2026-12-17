using System;
using System.IO;
namespace SoundFlow
{
    public sealed class VideoItem : Observable
    {
        public string FileName { get; set; }
        public string Title { get; set; }
        public string Art { get; set; }
        public long Size,Stamp,LastSeen;
        public int Width,Height;
        public double Seconds;
        bool favorite;
        double position;
        public bool Favorite { get { return favorite; } set { Change(ref favorite,value); Notify("Heart"); } }
        public string Heart { get { return Favorite ? "\uEB52" : "\uEB51"; } }
        public double Position { get { return position; } set { position=Math.Max(0,value); Notify(); Notify("Percent"); Notify("Remaining"); } }
        public double Percent { get { return Seconds<=0?0:Math.Min(100,100*Position/Seconds); } }
        public bool CanResume { get { return Position > .5 && Position < Seconds - .5; } }
        public string Remaining { get { return "Retomar em " + Display.Clock(Position); } }
        public string Duration { get { return Seconds>0 ? Display.Clock(Seconds) : "—"; } }
        public string Detail { get { return (Height>0?Width + " × " + Height : "MP4") + "   ·   " + Display.Bytes(Size); } }
    }
}
