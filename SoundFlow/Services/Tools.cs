using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace SoundFlow
{
    public sealed class Tools : Observable
    {
        public string Yt { get; private set; }
        public string FF { get; private set; }
        public string Probe { get; private set; }
        public bool Ready { get { return Yt != null && FF != null && Probe != null; } }
        public string YtStatus { get { return Yt ?? "Ausente"; } }
        public string FFStatus { get { return FF ?? "Ausente"; } }
        public string ProbeStatus { get { return Probe ?? "Ausente"; } }

        public static string Find(string name, IEnumerable<string> folders)
        {
            foreach (string folder in folders)
            {
                try
                {
                    string dir = Environment.ExpandEnvironmentVariables(folder.Trim(' ', '"'));
                    if (!Path.IsPathRooted(dir)) continue;
                    string file = Path.Combine(dir, name + ".exe");
                    if (File.Exists(file)) return Path.GetFullPath(file);
                }
                catch (ArgumentException) { }
                catch (NotSupportedException) { }
            }
            return null;
        }
        public void Detect(IEnumerable<string> only = null)
        {
            var dirs = only ?? new[] {
                Path.Combine(Paths.Root, "Ferramentas"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WinGet\Links")
            }.Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'));
            Yt = Find("yt-dlp", dirs);
            FF = Find("ffmpeg", dirs);
            Probe = Find("ffprobe", dirs);
            Notify("");
        }

        const string YtBase = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/";
        const string FFBase = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";
        public static void Verify(string file, string manifest, bool yt)
        {
            var match = Regex.Match(manifest, yt ? @"(?im)^([0-9a-f]{64})[ \t]+\*?yt-dlp\.exe\s*$" : @"(?i)^\s*([0-9a-f]{64})\b");
            using (var hash = SHA256.Create())
            using (var input = File.OpenRead(file))
            {
                if (!match.Success || !string.Equals(BitConverter.ToString(hash.ComputeHash(input)).Replace("-", ""), match.Groups[1].Value, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("O SHA-256 não confere. Instalação interrompida.");
            }
        }
        static void Publish(string file, string dest)
        {
            if (File.Exists(dest)) File.Replace(file, dest, null);
            else File.Move(file, dest);
        }
        async Task<string> VersionOf(string exe,CancellationToken token)
        {
            if (exe==null)return "ausente";
            try
            {
                var args=exe==Yt?new[]{"--ignore-config","--no-update","--no-plugin-dirs","--version"}:new[]{"-version"};
                string line=(await new Processes().Run(exe,args,token)).Split('\n')[0].Trim();
                return exe==Yt?line:line.Split(' ').ElementAtOrDefault(2)??line;
            }
            catch(Exception ex){Paths.Log(ex);return "indisponível";}
        }
        public async Task<string> Versions(CancellationToken token)
        {
            var parts=await Task.WhenAll(VersionOf(Yt,token),VersionOf(FF,token),VersionOf(Probe,token));
            return "yt-dlp  "+parts[0]+"    ·    FFmpeg  "+parts[1]+"    ·    FFprobe  "+parts[2];
        }
        public async Task<string> CompareReleases(CancellationToken token)
        {
            using(var client=new HttpClient{Timeout=TimeSpan.FromSeconds(25)})
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd(VitraVersion.UserAgent);
                var tag=Json.Parse(await client.GetStringAsync("https://api.github.com/repos/yt-dlp/yt-dlp/releases/latest")).Text("tag_name");
                var ff=(await client.GetStringAsync(FFBase+".ver")).Trim();
                token.ThrowIfCancellationRequested();
                return "Versões estáveis publicadas  ·  yt-dlp "+tag+"   ·   FFmpeg "+Paths.Short(ff,36);
            }
        }
        public async Task Install(bool yt, IProgress<string> status, CancellationToken token)
        {
            string dir = Paths.Sub("Ferramentas");
            string stage = Directory.CreateDirectory(Path.Combine(dir, Guid.NewGuid().ToString("N"))).FullName;
            string file = Path.Combine(stage, yt ? "yt-dlp.exe" : "ffmpeg.zip");
            try
            {
                using (var client = new HttpClient { Timeout = TimeSpan.FromMinutes(15) })
                {
                    client.DefaultRequestHeaders.UserAgent.ParseAdd(VitraVersion.UserAgent);
                    string manifest;
                    using (var sums = await client.GetAsync(yt ? YtBase + "SHA2-256SUMS" : FFBase + ".sha256", token))
                    {
                        sums.EnsureSuccessStatusCode();
                        manifest = await sums.Content.ReadAsStringAsync();
                    }
                    using (var response = await client.GetAsync(yt ? YtBase + "yt-dlp.exe" : FFBase, HttpCompletionOption.ResponseHeadersRead, token))
                    {
                        response.EnsureSuccessStatusCode();
                        using (var stream = await response.Content.ReadAsStreamAsync())
                        using (var output = File.Create(file))
                        {
                            byte[] data = new byte[81920];
                            long total = 0, last = 0;
                            int len;
                            while ((len = await stream.ReadAsync(data, 0, data.Length, token)) != 0)
                            {
                                await output.WriteAsync(data, 0, len, token);
                                total += len;
                                if (total > 500000000) throw new InvalidDataException("Pacote maior que o esperado.");
                                if (total - last > 524288) { last = total; status.Report("Recebidos " + Display.Bytes(total)); }
                            }
                        }
                    }
                    status.Report("Verificando SHA-256…");
                    await Task.Run(() =>
                    {
                        Verify(file, manifest, yt);
                        token.ThrowIfCancellationRequested();
                        if (yt) Publish(file, Path.Combine(dir, "yt-dlp.exe"));
                        else
                        {
                            var names = new[] { "ffmpeg.exe", "ffprobe.exe" };
                            using (var archive = ZipFile.OpenRead(file))
                            {
                                foreach (var name in names)
                                {
                                    var item = archive.Entries.Single(z => z.FullName.EndsWith("/bin/" + name, StringComparison.OrdinalIgnoreCase));
                                    item.ExtractToFile(Path.Combine(stage, name));
                                }
                            }
                            token.ThrowIfCancellationRequested();
                            foreach (var name in names) Publish(Path.Combine(stage, name), Path.Combine(dir, name));
                        }
                    }, token);
                }
            }
            finally { try { Directory.Delete(stage, true); } catch (IOException ex) { Paths.Log(ex); } }
        }
    }
}
