using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace SoundFlow
{
    public static class Json
    {
        public static Dictionary<string, object> Parse(string s)
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = 67108864, RecursionLimit = 128 };
            return serializer.Deserialize<Dictionary<string, object>>(s);
        }
        public static object Value(this Dictionary<string, object> map, string key)
        {
            object value;
            if (map == null) return null;
            if (map.TryGetValue(key, out value)) return value;
            return map.FirstOrDefault(e => string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase)).Value;
        }
        public static string Text(this Dictionary<string, object> map, params string[] keys)
        {
            foreach (string key in keys)
            {
                string s = Convert.ToString(map.Value(key), CultureInfo.InvariantCulture);
                if (!string.IsNullOrWhiteSpace(s)) return s.Trim();
            }
            return "";
        }
        public static IEnumerable<Dictionary<string, object>> Items(this Dictionary<string, object> map, string key)
        {
            var sequence = map.Value(key) as IEnumerable;
            return sequence == null ? Enumerable.Empty<Dictionary<string, object>>() : sequence.OfType<Dictionary<string, object>>();
        }
    }

    public interface ILibrary
    {
        Task<List<Track>> Scan(string root, CancellationToken token, IProgress<int> progress);
        Task<Track> Read(string path, CancellationToken token);
    }
    public sealed class Library : ILibrary
    {
        readonly Tools tools;
        readonly Store db;
        readonly IRunner runner;
        static readonly HashSet<string> Extensions = new HashSet<string>(new[] { ".mp3", ".m4a", ".wav", ".opus", ".ogg", ".flac", ".wma", ".aac", ".aif", ".aiff" }, StringComparer.OrdinalIgnoreCase);
        public Library(Tools tools, Store db, IRunner runner) { this.tools = tools; this.db = db; this.runner = runner; }
        public static bool Supported(string path) { return Extensions.Contains(Path.GetExtension(path)); }

        public Task<Track> Read(string path, CancellationToken token)
        {
            return Task.Run(async () =>
            {
                Track previous;
                db.Cached().TryGetValue(path,out previous);
                return await ReadFile(new FileInfo(path),previous,token);
            },token);
        }

        async Task<Track> ReadFile(FileInfo file, Track previous, CancellationToken token)
        {
            if (previous != null && previous.Size == file.Length && previous.Modified == file.LastWriteTimeUtc.Ticks &&
                (previous.Probed || tools.Probe == null) && (string.IsNullOrEmpty(previous.Art) || File.Exists(previous.Art))) return previous;
            var t = new Track { FileName = file.FullName, Title = Path.GetFileNameWithoutExtension(file.Name),
                Size = file.Length, Modified = file.LastWriteTimeUtc.Ticks, Artist = "Artista desconhecido",
                Added = previous == null ? DateTime.Now : previous.Added, Favorite = previous != null && previous.Favorite };
            if (tools.Probe != null)
            {
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    timeout.CancelAfter(25000);
                    try { await Probe(t, timeout.Token); }
                    catch (Exception ex) { token.ThrowIfCancellationRequested(); Paths.Log(ex); }
                }
            }
            token.ThrowIfCancellationRequested();
            db.Save(t);
            return t;
        }

        static IEnumerable<FileInfo> Files(string root)
        {
            var stack = new Stack<DirectoryInfo>();
            stack.Push(new DirectoryInfo(root));
            while (stack.Count > 0)
            {
                var folder = stack.Pop();
                FileInfo[] files;
                try
                {
                    files = folder.GetFiles();
                    foreach (var child in folder.GetDirectories())
                    {
                        if ((child.Attributes & FileAttributes.ReparsePoint) != 0 || child.Name.StartsWith(".soundflow-") || child.Name == ".build" ||
                            string.Equals(child.FullName, Paths.Root, StringComparison.OrdinalIgnoreCase)) continue;
                        stack.Push(child);
                    }
                }
                catch (Exception ex) { Paths.Log(ex); continue; }
                foreach (var f in files) if (Extensions.Contains(f.Extension)) yield return f;
            }
        }
        public Task<List<Track>> Scan(string root, CancellationToken token, IProgress<int> progress)
        {
            return Task.Run(async () =>
            {
                var cache = db.Cached();
                var result = new List<Track>();
                foreach (var file in Files(root))
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        Track previous;
                        cache.TryGetValue(file.FullName, out previous);
                        result.Add(await ReadFile(file,previous,token));
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex) { Paths.Log(ex); }
                    if (progress != null && result.Count % 10 == 0) progress.Report(result.Count);
                }
                return result;
            }, token);
        }

        async Task Probe(Track t, CancellationToken token)
        {
            string json = await runner.Run(tools.Probe, new[] { "-v","error","-protocol_whitelist","file,pipe",
                "-show_entries","format=duration:format_tags=title,artist,album,album_artist:stream=codec_type:stream_disposition=attached_pic:stream_tags=title,artist,album",
                "-of","json",t.FileName },token);
            var data = Json.Parse(json);
            var fmt = data.Value("format") as Dictionary<string,object>;
            var audio = data.Items("streams").FirstOrDefault(s => s.Text("codec_type") == "audio");
            if (audio == null) throw new InvalidDataException("Sem áudio em " + t.FileName);
            var tags = (fmt.Value("tags") ?? audio.Value("tags")) as Dictionary<string,object>;
            t.Seconds = Display.Number(fmt.Text("duration"));
            if (tags.Text("title") != "") t.Title = tags.Text("title");
            if (tags.Text("artist","album_artist") != "") t.Artist = tags.Text("artist","album_artist");
            t.Album = tags.Text("album");
            t.Probed = true;
            if (tools.FF != null && data.Items("streams").Any(s => (s.Value("disposition") as Dictionary<string,object>).Text("attached_pic") == "1"))
            {
                string art = Path.Combine(Paths.Sub("Capas"), Paths.Hash(t.FileName + t.Modified) + ".jpg");
                if (!File.Exists(art))
                    await runner.Run(tools.FF, new[] { "-nostdin","-loglevel","error","-protocol_whitelist","file,pipe","-i",t.FileName,
                        "-map","0:v:0","-frames:v","1","-vf","scale=240:240:force_original_aspect_ratio=decrease","-y",art },token);
                t.Art = art;
            }
        }
    }
}
