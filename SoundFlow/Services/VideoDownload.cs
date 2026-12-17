using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
namespace SoundFlow
{
    public sealed partial class Downloads
    {
        static readonly object publish = new object();
        static string Stage(Job j)
        {
            Guid ticket;
            if (!Guid.TryParseExact(j.Ticket,"N",out ticket)) throw new InvalidDataException("Identificador inválido.");
            return Path.Combine(j.Folder, ".soundflow-" + ticket.ToString("N"));
        }
        public static void CleanStage(Job job)
        {
            try
            {
                var dir = new DirectoryInfo(Stage(job));
                if (!dir.Exists || (dir.Attributes & FileAttributes.ReparsePoint)!=0) return;
                foreach(var file in dir.GetFiles())
                    if (file.Name.StartsWith("source.") || file.Name.StartsWith("final.")) file.Delete();
                if (!dir.EnumerateFileSystemInfos().Any()) dir.Delete();
            }
            catch (Exception ex) { Paths.Log(ex); }
        }
        static void CheckSpace(Job j)
        {
            var drive = Path.GetPathRoot(Path.GetFullPath(j.Folder));
            if (drive.StartsWith(@"\\")) return;
            var d = new DriveInfo(drive);
            double expected = j.Source.Estimate;
            if (!j.Video && j.Source.Seconds > 0)
                expected += j.Source.Seconds * (j.Format=="WAV" ? 192000 : j.Format=="FLAC" ? 125000 : (j.Rate<=0 ? 320 : j.Rate)*125);
            else expected *= 2;
            if (d.IsReady && d.AvailableFreeSpace < expected + 8*1024*1024)
                throw new IOException("Espaço insuficiente para o download e a conversão na unidade " + drive);
        }
        public static string VideoSelector(int height)
        {
            string cap = height>0 ? "[height<=" + height + "]" : "";
            return "bestvideo*" + cap + "+bestaudio/best"+cap+"/bestvideo"+cap+
                (height>0 ? "/bestvideo[height<=?"+height+"]+bestaudio/best[height<=?"+height+"]/worstvideo+bestaudio/worst" : "");
        }
        async Task ConvertVideo(Job job,string source,string target,CancellationToken token)
        {
            var data = Json.Parse(await run.Run(tools.Probe,new[]{"-v","error","-protocol_whitelist","file,pipe","-show_streams","-of","json",source},token).ConfigureAwait(false));
            var video = data.Items("streams").FirstOrDefault(s=>s.Text("codec_type")=="video" && (s.Value("disposition") as Dictionary<string,object>).Text("attached_pic")!="1");
            if (video==null) throw new InvalidDataException("O link não contém vídeo. Escolha Áudio (MP3).");
            var audio = data.Items("streams").FirstOrDefault(s=>s.Text("codec_type")=="audio");
            bool down = job.Height>0 && Display.Number(video.Text("height"))>job.Height;
            bool copy = !down && video.Text("codec_name")=="h264" && (video.Text("pix_fmt")=="yuv420p" || video.Text("pix_fmt")=="yuvj420p");
            var args = new List<string>{"-nostdin","-v","error","-n","-protocol_whitelist","file,pipe","-i",source,
                "-map","0:"+video.Text("index"),"-map","0:a:0?","-map_metadata","0","-metadata","title="+Paths.Clean(job.Source.Title,250)};
            if (copy) args.AddRange(new[]{"-c:v","copy"});
            else
            {
                string filter = down ? "scale=-2:"+(job.Height/2*2) : "pad=ceil(iw/2)*2:ceil(ih/2)*2";
                args.AddRange(new[]{"-vf",filter,"-c:v","libx264","-preset","veryfast","-crf","19","-pix_fmt","yuv420p","-threads","4"});
            }
            if (audio.Text("codec_name")=="aac") args.AddRange(new[]{"-c:a","copy"});
            else args.AddRange(new[]{"-c:a","aac","-b:a","192k"});
            args.AddRange(new[]{"-movflags","+faststart",target});
            await run.Run(tools.FF,args,token).ConfigureAwait(false);
        }

        static readonly SemaphoreSlim images = new SemaphoreSlim(4);
        static readonly HttpClient http = new HttpClient(new HttpClientHandler { UseCookies=false }) {Timeout=TimeSpan.FromSeconds(10),MaxResponseContentBufferSize=4194304};
        public static async Task FetchArt(Entry item,CancellationToken token)
        {
            if (string.IsNullOrEmpty(item.ImageUrl)) return;
            await images.WaitAsync(token).ConfigureAwait(false);
            try
            {
                string address = Paths.Url(item.ImageUrl);
                string path = Path.Combine(Paths.Sub("Miniaturas"),Paths.Hash(address)+".jpg");
                if (!File.Exists(path))
                {
                    var bytes = await http.GetByteArrayAsync(address).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    using (var stream = new MemoryStream(bytes))
                    using (var picture = System.Drawing.Image.FromStream(stream))
                    {
                        if ((long)picture.Width*picture.Height>20000000) return;
                        using (var thumb = new System.Drawing.Bitmap(picture,320,Math.Max(1,Math.Min(640,320*picture.Height/picture.Width))))
                            thumb.Save(path,System.Drawing.Imaging.ImageFormat.Jpeg);
                    }
                }
                item.Art=path;
            }
            catch (Exception ex) { if (!(ex is OperationCanceledException)) Paths.Log(ex); }
            finally { images.Release(); }
        }
    }
}
