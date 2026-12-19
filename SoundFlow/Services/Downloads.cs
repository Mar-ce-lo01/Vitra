using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Text;

namespace SoundFlow
{
    public interface IDownloads
    {
        Task<List<Entry>> Inspect(string url, bool playlist, CancellationToken token);
        Task<string> Download(Job job, IProgress<Action> changes);
    }
    public sealed partial class Downloads : IDownloads
    {
        readonly Tools tools;
        readonly IRunner run;
        readonly Store db;
        public Downloads(Tools tools, IRunner run, Store db) { this.tools = tools; this.run = run; this.db = db; }

        List<string> Options()
        {
            var args = new List<string> { "--ignore-config", "--no-update", "--no-plugin-dirs", "--no-js-runtimes",
                "--encoding", "utf-8", "--socket-timeout","20","--retries","2","--no-cache-dir","--no-warnings" };
            if (tools.FF != null) args.AddRange(new[] { "--ffmpeg-location", Path.GetDirectoryName(tools.FF) });
            return args;
        }
        public async Task<List<Entry>> Inspect(string url, bool playlist, CancellationToken token)
        {
            url = Paths.Url(url);
            var args = Options();
            args.AddRange(new[] { "--flat-playlist", "--dump-single-json", "--skip-download",
                playlist ? "--yes-playlist" : "--no-playlist", "--",url });
            string text = await run.Run(tools.Yt, args, token).ConfigureAwait(false);
            return Parse(text, url);
        }
        public static List<Entry> Parse(string text, string url)
        {
            var info = Json.Parse(text);
            var result = new List<Entry>();
            bool list = info.Value("entries") != null;
            string group = list ? Paths.Clean(info.Text("title","playlist_title","id"), 65) : "";
            int n = 0;
            foreach (var item in list ? info.Items("entries") : new[] { info })
            {
                n++;
                string title = item.Text("track","title","id");
                if (title == "" || item.Text("availability") == "private" || item.Text("is_live") == "True" || item.Text("has_drm") == "True") continue;
                string link = url;
                int index = 0;
                if (list)
                {
                    try { link = Paths.Url(item.Text("webpage_url","url","original_url")); }
                    catch (ArgumentException)
                    {
                        if (!int.TryParse(item.Text("playlist_index"), out index) || index < 1) index = n;
                    }
                }
                string id = item.Text("id");
                string extractor = item.Text("extractor_key","ie_key","extractor");
                string key = id.Length == 0 || extractor.Length == 0 || extractor.Equals("Generic",StringComparison.OrdinalIgnoreCase)
                    ? link + "#" + index : extractor.ToLowerInvariant() + ":" + id;
                var formats = item.Items("formats").Where(f=>f.Text("has_drm")!="True" && f.Text("vcodec")!="none").ToList();
                var heights = formats.Select(f=>(int)Display.Number(f.Text("height"))).Where(h=>h>0).Distinct().OrderBy(h=>h).ToArray();
                if (heights.Length==0 && item.Text("height")!="") heights=new[]{(int)Display.Number(item.Text("height"))};
                string image = item.Text("thumbnail");
                if (image=="") image=item.Items("thumbnails").Select(th=>th.Text("url")).LastOrDefault();
                var estimate = (long)Display.Number(item.Text("filesize","filesize_approx"));
                if (estimate<=0) estimate = item.Items("requested_formats").Sum(f=>(long)Display.Number(f.Text("filesize","filesize_approx")));
                var sourceSizes=item.Items("formats").Where(f=>f.Text("has_drm")!="True" && f.Text("vcodec")=="none")
                    .Select(f=>(long)Display.Number(f.Text("filesize","filesize_approx"))).DefaultIfEmpty().Max();
                var sizes=new Dictionary<int,long>();
                foreach(var f in formats)
                {
                    int h=(int)Display.Number(f.Text("height"));
                    long size=(long)Display.Number(f.Text("filesize","filesize_approx"));
                    if(h>0 && size>0)sizes[h]=size+(f.Text("acodec")=="none"?sourceSizes:0);
                }
                result.Add(new Entry { Title = title, Link = link, Index = index, Key = key, Playlist = group, Heights=heights,ImageUrl=image,Estimate=estimate,SizeByHeight=sizes,
                    Artist = item.Text("artist","creator","uploader","channel"), Seconds = Display.Number(item.Text("duration")) });
            }
            if (result.Count == 0) throw new InvalidDataException("Nenhuma faixa disponível. Confira o link e as permissões da fonte.");
            return result;
        }

        static void Report(Job job, string line, IProgress<Action> changes)
        {
            string[] p = line.Split('|');
            if (p.Length < 6) return;
            double count = Display.Number(p[1]), size = Display.Number(p[2]), speed = Display.Number(p[4]);
            bool estimate = size <= 0;
            if (estimate) size = Display.Number(p[3]);
            string text = Display.Bytes(count);
            if (size > 0) text += " de " + (estimate ? "≈ " : "") + Display.Bytes(size);
            if (speed > 0) text += "   ·   " + Display.Bytes(speed) + "/s";
            if (Display.Number(p[5]) > 0) text += "   ·   faltam " + Display.Clock(Display.Number(p[5]));
            changes.Report(() => { if (job.State != "Baixando") return; job.Progress = size > 0 ? Math.Min(100,100 * count / size) : -1; job.Info = text; });
        }

        public async Task<string> Download(Job job, IProgress<Action> changes)
        {
            job.DownloadStep="Preparação";
            if (!tools.Ready) throw new InvalidOperationException("Confira as ferramentas em Configurações.");
            var token = job.Stop.Token;
            var entry = job.Source;
            string link = Paths.Url(entry.Link);
            string known = db.Copy(job.Id);
            string stem = Paths.Clean((string.IsNullOrEmpty(entry.Artist) ? "" : entry.Artist + " - ") + entry.Title);
            string ext = "." + job.Format.ToLowerInvariant();
            string dest = Path.Combine(job.Folder, stem + ext);
            if (!job.Rename && (File.Exists(known) || File.Exists(dest)))
            { job.Output = File.Exists(known) ? known : dest; return "Já existe"; }
            job.DownloadStep="Pasta de destino";
            Directory.CreateDirectory(job.Folder);
            if ((new DirectoryInfo(job.Folder).Attributes & FileAttributes.ReparsePoint) != 0 && !string.IsNullOrEmpty(entry.Playlist))
                throw new IOException("A subpasta da playlist é um link. Escolha outra pasta.");
            CheckSpace(job);
            job.DownloadStep="Pasta temporária";
            string stage = Stage(job);
            Directory.CreateDirectory(stage);
            if ((new DirectoryInfo(stage).Attributes & FileAttributes.ReparsePoint)!=0) throw new IOException("Pasta temporária inválida.");
            bool success = false;
            try
            {
                var args = Options();
                if (entry.Index > 0) args.AddRange(new[] { "--yes-playlist","--playlist-items",entry.Index.ToString() });
                else args.Add("--no-playlist");
                if (job.SpeedLimit>0) args.AddRange(new[]{"--limit-rate",job.SpeedLimit+"K"});
                if (job.Video) args.AddRange(new[]{"--merge-output-format","mkv"});
                args.AddRange(new[] { "-f",job.Video ? VideoSelector(job.Height) : "bestaudio/best",
                    "--continue","--no-simulate","--no-overwrites","--newline","--progress",
                    "--progress-delta","0.3", "--progress-template","download:SF|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|%(progress.speed)s|%(progress.eta)s",
                    "--print","before_dl:META%(.{title,track,artist,album,creator,uploader,height,filesize,filesize_approx})j","--print","after_move:FILE%(filepath)s",
                    "--write-thumbnail","-o","source.%(ext)s","--",link });
                string source = null;
                Dictionary<string,object> meta = null;
                job.DownloadStep="Transferência (yt-dlp)";
                await run.Run(tools.Yt, args, token, line =>
                {
                    if (line.StartsWith("SF|")) Report(job, line, changes);
                    if (line.StartsWith("META"))
                    {
                        meta = Json.Parse(line.Substring(4));
                        changes.Report(() => { job.State="Baixando"; job.Info="Recebendo dados…"; });
                    }
                    if (line.StartsWith("FILE")) source = Path.Combine(stage, Path.GetFileName(line.Substring(4)));
                },stage).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                job.DownloadStep="Arquivo recebido";
                if (!File.Exists(source)) throw new IOException("O yt-dlp não entregou o arquivo de mídia.");
                changes.Report(() => { job.State = "Convertendo"; job.Info = job.Format; });
                string cover = Directory.GetFiles(stage).FirstOrDefault(f => new[] { ".jpg",".jpeg",".png",".webp",".avif" }.Contains(Path.GetExtension(f).ToLowerInvariant()));
                string converted = Path.Combine(stage, "final" + ext);
                Paths.RemoveTemp(converted);
                // Let the encoder write to a private working file on the same volume.
                // Vitra alone publishes the result into the chosen library.
                var temp=Path.GetTempPath();
                var encodePath=string.Equals(Path.GetPathRoot(temp),Path.GetPathRoot(converted),StringComparison.OrdinalIgnoreCase)
                    ? Path.Combine(temp,"Vitra-"+Guid.NewGuid().ToString("N")+ext) : converted;
                try
                {
                    job.DownloadStep="Conversão (FFmpeg)";
                    if (job.Video) await ConvertVideo(job,source,encodePath,token).ConfigureAwait(false);
                    else await ConvertAudio(source, encodePath, cover, job.Format, job.Rate, meta, entry, token).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    job.DownloadStep="Gravação temporária";
                    if(encodePath!=converted)File.Move(encodePath,converted);
                }
                finally { if(encodePath!=converted)Paths.RemoveTemp(encodePath); }
                job.DownloadStep="Validação (FFprobe)";
                string probe = await run.Run(tools.Probe, new[] { "-v","error","-select_streams",job.Video?"v:0":"a:0",
                    "-show_entries",job.Video?"stream=height":"stream=codec_name","-of","csv=p=0",converted },token).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(probe)) throw new InvalidDataException("Não foi possível validar a mídia convertida.");
                if (job.Video) job.ActualHeight=(int)Display.Number(probe.Split(',')[0]);
                token.ThrowIfCancellationRequested();
                job.DownloadStep="Gravação final";
                lock (publish)
                {
                    if (job.Rename)
                    {
                        for (int n=2;File.Exists(dest);n++) dest=Path.Combine(job.Folder,Paths.Short(stem,98)+" ("+n+")"+ext);
                    }
                    if (File.Exists(dest)) { success=true; job.Output=dest; return "Já existe"; }
                    File.Move(converted,dest);
                }
                job.Output = dest;
                success=true;
                job.DownloadStep="Registro local";
                db.Remember(job.Id,dest);
                return "Concluído";
            }
            finally
            {
                if (success || (token.IsCancellationRequested && !job.PauseRequested)) CleanStage(job);
            }
        }

        // Ogg Opus uses a FLAC picture block in a Vorbis comment, not a separate video stream.
        async Task<string> OpusPicture(string art, string target, CancellationToken token)
        {
            string picture = target + ".cover.jpg";
            string metadata = target + ".ffmeta";
            try
            {
                await run.Run(tools.FF,new[] { "-v","error","-nostdin","-n","-i",art,"-frames:v","1","-vf",
                    "scale=480:480:force_original_aspect_ratio=decrease",picture },token).ConfigureAwait(false);
                byte[] data = File.ReadAllBytes(picture);
                using (var block = new MemoryStream())
                using (var image = System.Drawing.Image.FromFile(picture))
                {
                    Action<int> integer = n => { var bytes = BitConverter.GetBytes(System.Net.IPAddress.HostToNetworkOrder(n)); block.Write(bytes,0,4); };
                    var type = Encoding.ASCII.GetBytes("image/jpeg");
                    integer(3); integer(type.Length); block.Write(type,0,type.Length); integer(0);
                    integer(image.Width); integer(image.Height); integer(24); integer(0);
                    integer(data.Length); block.Write(data,0,data.Length);
                    File.WriteAllText(metadata,";FFMETADATA1\nMETADATA_BLOCK_PICTURE=" + Convert.ToBase64String(block.ToArray()) + "\n",new UTF8Encoding(false));
                }
                return metadata;
            }
            catch (IOException ex) { Paths.Log(ex); return null; }
            finally { Paths.RemoveTemp(picture); }
        }

        public async Task ConvertAudio(string file, string target, string art, string format, int rate,
            Dictionary<string,object> meta, Entry entry, CancellationToken token)
        {
            string pic = null;
            if (format == "OPUS" && art != null) pic = await OpusPicture(art,target,token).ConfigureAwait(false);
            try { await Encode(file,target,art,format,rate,meta,entry,token,pic).ConfigureAwait(false); }
            finally { if (pic != null) Paths.RemoveTemp(pic); }
        }
        async Task Encode(string file, string target, string art, string format, int rate,
            Dictionary<string,object> meta, Entry entry, CancellationToken token, string pic)
        {
            var args = new List<string> { "-hide_banner","-nostdin","-loglevel","error","-n","-protocol_whitelist","file,pipe","-i",file };
            bool artwork = format == "MP3" || format == "M4A" || format == "FLAC";
            if (artwork && art != null) args.AddRange(new[] { "-i",art });
            if (pic != null) args.AddRange(new[] { "-f","ffmetadata","-i",pic });
            args.AddRange(new[] { "-map","0:a:0","-map_metadata","0" });
            if (pic != null) args.AddRange(new[] { "-map_metadata:s:a:0","1:g" });
            if (artwork && art != null) args.AddRange(new[] { "-map","1:v:0","-c:v","mjpeg","-disposition:v","attached_pic","-metadata:s:v","title=Cover","-metadata:s:v","comment=Cover (front)" });
            else if (artwork) args.AddRange(new[] { "-map","0:v:disp:attached_pic?","-c:v","mjpeg","-disposition:v","attached_pic" });
            else args.Add("-vn");
            switch (format)
            {
                case "MP3": args.AddRange(new[] { "-c:a","libmp3lame",rate==0?"-q:a":"-b:a",rate==0?"0":rate + "k","-id3v2_version","3","-ar","44100" }); break;
                case "M4A": args.AddRange(new[] { "-c:a","aac","-b:a","192k","-movflags","+faststart" }); break;
                case "FLAC": args.AddRange(new[] { "-c:a","flac" }); break;
                case "WAV": args.AddRange(new[] { "-c:a","pcm_s16le" }); break;
                case "OPUS": args.AddRange(new[] { "-c:a","libopus","-b:a","160k" }); break;
                default: throw new ArgumentException("Formato desconhecido.");
            }
            var title = meta.Text("track","title");
            var artist = meta.Text("artist","creator","uploader");
            var album = meta.Text("album");
            if (title == "") title = entry.Title;
            if (artist == "") artist = entry.Artist;
            if (album == "") album = entry.Playlist;
            foreach (var pair in new Dictionary<string,string> { { "title",title }, { "artist",artist }, { "album",album } })
                if (!string.IsNullOrWhiteSpace(pair.Value)) args.AddRange(new[] { "-metadata",pair.Key + "=" + Paths.Short(pair.Value.Replace("\0",""), 500) });
            args.Add(target);
            List<string> fallback;
            try { await run.Run(tools.FF, args, token).ConfigureAwait(false); return; }
            catch (IOException ex)
            {
                if (!artwork && pic == null) throw;
                Paths.Log(format=="MP3" ? new IOException("MP3 · FFmpeg · falha ao codificar com capa.") : ex);
                Paths.RemoveTemp(target);
                fallback = new List<string>(args.Take(args.IndexOf(file)+1));
                fallback.AddRange(new[] { "-map","0:a:0","-map_metadata","0","-vn" });
                fallback.AddRange(args.Skip(args.IndexOf("-c:a")));
            }
            await run.Run(tools.FF, fallback, token).ConfigureAwait(false);
        }
    }
}
