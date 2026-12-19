using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Collections.Generic;

namespace SoundFlow
{
    public sealed class Track : Observable
    {
        public string FileName { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public string Album { get; set; }
        public string Art { get; set; }
        public long Size { get; set; }
        public long Modified { get; set; }
        public double Seconds { get; set; }
        public DateTime Added { get; set; }
        public bool Probed { get; set; }
        bool favorite;
        public bool Favorite { get { return favorite; } set { if (Change(ref favorite, value)) Notify("Heart"); } }
        public string Heart { get { return Favorite ? "\uEB52" : "\uEB51"; } }
        public string Duration { get { return Seconds <= 0 ? "—" : Display.Clock(Seconds); } }
        public string Format { get { return Path.GetExtension(FileName).TrimStart('.').ToUpperInvariant(); } }
        public string Detail { get { return Format + "   ·   " + Display.Bytes(Size) + "   ·   " + Added.ToString("dd/MM/yyyy"); } }
        public string Byline { get { return string.IsNullOrEmpty(Album) ? Artist : Artist + "   ·   " + Album; } }
        public override string ToString() { return Title; }
    }

    public sealed class Entry : Observable
    {
        public string Link, Key, Playlist;
        public string ImageUrl;
        string art;
        public string Art { get { return art; } set { Change(ref art,value); } }
        public int[] Heights = new int[0];
        public long Estimate;
        public Dictionary<int,long> SizeByHeight=new Dictionary<int,long>();
        long previewSize;
        public void PreviewSize(string format,int rate,int height)
        {
            long size=0;
            if(format=="MP4")
            {
                int available=Heights.Where(h=>height==0 || h<=height).DefaultIfEmpty(0).Max();
                if(!SizeByHeight.TryGetValue(available,out size))size=Estimate;
            }
            else if(Seconds>0)
            {
                int kbps=format=="MP3"?rate:format=="M4A"?192:format=="OPUS"?160:0;
                if(kbps>0)size=(long)(Seconds*kbps*125);
            }
            previewSize=size;
            Notify("Summary");
        }
        public string Summary { get { return string.Join("   ·   ",new[]{ Artist, Duration, previewSize>0 ? "≈ " + Display.Bytes(previewSize) : Estimate>0?"Fonte ≈ "+Display.Bytes(Estimate):"" }.Where(x => !string.IsNullOrEmpty(x) && x != "—")); } }
        public int Index;
        public string Title { get; set; }
        public string Artist { get; set; }
        public double Seconds;
        public string Duration { get { return Seconds > 0 ? Display.Clock(Seconds) : "—"; } }
        bool selected = true;
        public bool Selected { get { return selected; } set { Change(ref selected, value); } }
    }

    public sealed class Job : Observable
    {
        public Entry Source { get; set; }
        string folder;
        public string Folder {get{return folder;}set{if(Change(ref folder,value))Notify("Details");}}
        public string Output;
        internal string DownloadStep;
        public string Format { get; set; }
        public bool Video { get { return Format == "MP4"; } }
        public int Rate, Height, SpeedLimit, ActualHeight;
        public bool Rename, PauseRequested;
        public string Ticket = Guid.NewGuid().ToString("N");
        public string Id { get { return Paths.Hash(Source.Key + "|" + Format + "|" + Folder.ToUpperInvariant()); } }
        public string Quality { get { return Video ? QualityOption.Video(ActualHeight > 0 ? ActualHeight : Height).Short :
            Format == "MP3" ? QualityOption.Audio(Rate).Short : Format=="WAV"?"PCM 16 bits":Format=="M4A"?"192 kbps":Format=="OPUS"?"160 kbps":"Sem perdas"; } }
        public string Fallback { get { return Video && Height > 0 && ActualHeight > 0 && ActualHeight < Height ?
            "A fonte ofereceu " + ActualHeight + "p em vez de " + Height + "p." : ""; } }
        public string Details { get { return Format + "  ·  " + Quality + "  ·  " + Folder; } }
        public CancellationTokenSource Stop = new CancellationTokenSource();
        string state = "Na fila", info = "";
        double progress = -1;
        public string State { get { return state; } set { state = value; Notify(); Notify("Active"); Notify("Retryable"); Notify("HasProgress"); Notify("Pausable"); Notify("Resumable"); Notify("Playable"); Notify("Quality"); Notify("CanCancel"); Notify("Details"); Notify("DisplayState"); Notify("Fallback"); Notify("StatusColor"); } }
        public string DisplayState { get { return State == "Na fila" ? "Aguardando" : State; } }
        public string StatusColor { get { switch (State) {
            case "Erro": return "#FF9894"; case "Pausado": return "#FAD590"; case "Convertendo": return "#C4A7E7";
            case "Baixando": return "#7CEAC6"; case "Analisando": return "#90CCFF"; case "Concluído": return "#79F2BC"; default: return "#A2B5B0";
        } } }
        public bool Retryable { get { return State == "Erro" || State == "Cancelado"; } }
        public bool Active { get { return State == "Na fila" || State == "Baixando" || State == "Analisando" || State == "Convertendo"; } }
        public bool Resumable { get { return State == "Pausado"; } }
        public bool CanCancel { get { return Active || Resumable; } }
        public bool Pausable { get { return State == "Baixando" || State == "Na fila" || State == "Analisando"; } }
        public bool Playable { get { return !Active && File.Exists(Output); } }
        public double Progress { get { return progress; } set { progress = value; Notify(); Notify("HasProgress"); Notify("Percent"); } }
        public string Percent { get { return Progress < 0 ? "" : Progress.ToString("0.#") + "%"; } }
        public bool HasProgress { get { return Active && Progress >= 0 && State == "Baixando"; } }
        public string Info { get { return info; } set { Change(ref info, value); } }
    }
    public sealed class QualityOption
    {
        public int Value { get; set; }
        public string Label { get; set; }
        public string Short { get { return Value == 0 ? "Melhor disponível" : Label.Split('(')[0].Trim(); } }
        public override string ToString() { return Label; }
        public static QualityOption Audio(int rate)
        {
            return new QualityOption { Value=rate, Label=rate == 0 ? "Melhor disponível" : rate + " kbps" };
        }
        public static QualityOption Video(int height)
        {
            string label = height == 720 ? " (HD)" : height == 1080 ? " (Full HD)" : height == 1440 ? " (QHD)" : height == 2160 ? " (4K)" : "";
            return new QualityOption { Value=height, Label=height == 0 ? "Melhor disponível" : height + "p" + label };
        }
    }
    public sealed class EventItem
    {
        public string Title { get; set; }
        public string Detail { get; set; }
        public string FileName { get; set; }
        public bool Available { get { return !string.IsNullOrEmpty(FileName) && File.Exists(FileName); } }
    }
    public sealed class Mix
    {
        public string Name { get; set; }
        public int Count { get; set; }
        public string Label { get { return Name + "  (" + Count + ")"; } }
        public override string ToString() { return Name; }
    }
}
