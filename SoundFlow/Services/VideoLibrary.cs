using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace SoundFlow
{
    public sealed class VideoLibrary
    {
        readonly Store db;
        readonly Tools tools;
        readonly IRunner run;
        public VideoLibrary(Store db,Tools tools,IRunner runner) { this.db=db; this.tools=tools; run=runner; }
        static IEnumerable<FileInfo> Files(string root)
        {
            var folders=new Stack<DirectoryInfo>();
            folders.Push(new DirectoryInfo(root));
            while (folders.Count>0)
            {
                var dir=folders.Pop();
                FileInfo[] files;
                try
                {
                    files=dir.GetFiles("*.mp4");
                    foreach(var d in dir.GetDirectories())
                        if ((d.Attributes & FileAttributes.ReparsePoint)==0 && !d.Name.StartsWith(".soundflow-") &&
                            d.Name!=".build" && !d.FullName.Equals(Paths.Root,StringComparison.OrdinalIgnoreCase)) folders.Push(d);
                }
                catch (Exception ex) { Paths.Log(ex); continue; }
                foreach(var f in files) if (f.Extension.Equals(".mp4",StringComparison.OrdinalIgnoreCase)) yield return f;
            }
        }
        public Task<List<VideoItem>> Scan(string root,CancellationToken token)
        {
            return Task.Run(async ()=>{
                var index=db.Videos();
                var items=new List<VideoItem>();
                if (!Directory.Exists(root)) return items;
                foreach(var f in Files(root))
                {
                    token.ThrowIfCancellationRequested();
                    VideoItem old;
                    index.TryGetValue(f.FullName,out old);
                    try { items.Add(await Read(f,old,token)); }
                    catch(OperationCanceledException) { throw; }
                    catch(Exception ex) { Paths.Log(ex); }
                }
                return items;
            },token);
        }
        public async Task<VideoItem> Read(FileInfo file,VideoItem old,CancellationToken token)
        {
            if (old!=null && old.Stamp==file.LastWriteTimeUtc.Ticks && old.Size==file.Length && File.Exists(old.Art)) return old;
            var v=new VideoItem { FileName=file.FullName,Title=Path.GetFileNameWithoutExtension(file.Name),Size=file.Length,
                Stamp=file.LastWriteTimeUtc.Ticks,Favorite=old!=null && old.Favorite, Position=old==null?0:old.Position,LastSeen=old==null?0:old.LastSeen };
            using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                timeout.CancelAfter(30000);
                try
                {
                    var json=await run.Run(tools.Probe,new[]{"-v","error","-protocol_whitelist","file,pipe","-show_entries",
                        "format=duration:format_tags=title:stream=width,height,codec_type:stream_disposition=attached_pic","-of","json",v.FileName},timeout.Token).ConfigureAwait(false);
                    var map=Json.Parse(json);
                    var fmt=map.Value("format") as Dictionary<string,object>;
                    var title=(fmt.Value("tags") as Dictionary<string,object>).Text("title");
                    if (title!="") v.Title=title;
                    v.Seconds=Display.Number(fmt.Text("duration"));
                    var stream=map.Items("streams").FirstOrDefault(s=>s.Text("codec_type")=="video" && (s.Value("disposition") as Dictionary<string,object>).Text("attached_pic")!="1");
                    if (stream==null) throw new InvalidDataException("MP4 sem imagem.");
                    v.Width=(int)Display.Number(stream.Text("width")); v.Height=(int)Display.Number(stream.Text("height"));
                    string art=Path.Combine(Paths.Sub("Miniaturas"),Paths.Hash(v.FileName+v.Stamp)+".jpg");
                    if(!File.Exists(art))
                    {
                        var offset=Math.Min(12,v.Seconds*.22).ToString("0.###",System.Globalization.CultureInfo.InvariantCulture);
                        await run.Run(tools.FF,new[]{"-v","error","-nostdin","-protocol_whitelist","file,pipe","-ss",offset,"-i",v.FileName,
                            "-map","0:V:0","-frames:v","1","-vf","scale=512:288:force_original_aspect_ratio=increase,crop=512:288","-y",art},timeout.Token).ConfigureAwait(false);
                    }
                    if (File.Exists(art)) v.Art=art;
                }
                catch(Exception ex) { token.ThrowIfCancellationRequested(); Paths.Log(ex); }
            }
            token.ThrowIfCancellationRequested();
            db.SaveVideo(v);
            return v;
        }
    }
}
