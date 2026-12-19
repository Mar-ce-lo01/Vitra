using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace SoundFlow
{
    internal sealed class Release
    {
        internal const string Repository="Mar-ce-lo01/Vitra";
        internal const string History="https://github.com/"+Repository+"/releases";
        internal const string Package="Vitra-Update-x64.zip", Checks="SHA256SUMS.txt";
        internal Version Version;
        internal string Notes,BaseUrl;
        internal long Size;
        internal bool Compatible {get{return Size>0 && Size<=Recovery.Limit;}}

        internal static Release Latest(string json)
        {
            var rows=new JavaScriptSerializer {MaxJsonLength=4194304}.Deserialize<Dictionary<string,object>[]>(json);
            Release latest=null;
            foreach(var row in rows)
            {
                string tag=row.Text("tag_name");
                Version v;
                if(!object.Equals(row.Value("draft"),false) || !object.Equals(row.Value("prerelease"),false) ||
                   !Regex.IsMatch(tag,@"^v[0-9]+\.[0-9]+\.[0-9]+$") || !Version.TryParse(tag.Substring(1),out v) ||
                   tag!="v"+v || (latest!=null && v<=latest.Version))continue;
                string url=History+"/download/"+tag+"/";
                latest=new Release{Version=v,Notes=Paths.Short(row.Text("body"),5000),BaseUrl=url};
                var assets=row.Items("assets").Where(a=>a.Text("state")=="uploaded" &&
                    a.Text("browser_download_url")==url+a.Text("name")).ToList();
                long size;
                if(assets.Count(a=>a.Text("name")==Checks)==1 && assets.Count(a=>a.Text("name")==Package)==1 &&
                    long.TryParse(assets.First(a=>a.Text("name")==Package).Text("size"),out size))latest.Size=size;
            }
            return latest;
        }
    }

    internal sealed class ReleaseClient : IDisposable
    {
        readonly HttpClient http;
        internal ReleaseClient(HttpMessageHandler handler=null)
        {
            http=new HttpClient(handler??new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,
                SslProtocols=System.Security.Authentication.SslProtocols.Tls12});
            http.DefaultRequestHeaders.UserAgent.ParseAdd(VitraVersion.UserAgent);
        }
        public void Dispose(){http.Dispose();}
        async Task Read(string url,Stream output,long limit,CancellationToken token,Action<double> progress=null)
        {
            Uri uri=new Uri(url);
            for(int i=0;i<4;i++)
            {
                if(uri.Scheme!="https" || !uri.IsDefaultPort || uri.UserInfo!="" ||
                    !(uri.Host=="api.github.com" || uri.Host=="github.com" ||
                      uri.Host=="release-assets.githubusercontent.com" || uri.Host=="objects.githubusercontent.com"))
                    throw new InvalidDataException("Origem da atualização recusada.");
                using(var response=await http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false))
                {
                    if((int)response.StatusCode>=300 && (int)response.StatusCode<400)
                    {
                        var next=response.Headers.Location;
                        if(next==null || !next.IsAbsoluteUri || (next.Host!="release-assets.githubusercontent.com" &&
                            next.Host!="objects.githubusercontent.com"))throw new InvalidDataException("Redirecionamento recusado.");
                        uri=next;continue;
                    }
                    response.EnsureSuccessStatusCode();
                    var expected=response.Content.Headers.ContentLength;
                    if(expected>limit)throw new InvalidDataException("Arquivo maior que o esperado.");
                    using(token.Register(response.Dispose))
                    using(var input=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    {
                        var buffer=new byte[81920];
                        long total=0;
                        int count;
                        while((count=await input.ReadAsync(buffer,0,buffer.Length,token).ConfigureAwait(false))>0)
                        {
                            total+=count;
                            if(total>limit)throw new InvalidDataException("Tamanho inválido.");
                            await output.WriteAsync(buffer,0,count,token).ConfigureAwait(false);
                            if(progress!=null)progress(100.0*total/limit);
                        }
                        if((expected.HasValue && total!=expected) || (progress!=null && total!=limit))
                            throw new IOException("Transferência incompleta.");
                    }
                    return;
                }
            }
            throw new IOException("Redirecionamentos em excesso.");
        }
        async Task<string> Text(string url,int limit,CancellationToken token)
        {
            using(var data=new MemoryStream())
            {
                await Read(url,data,limit,token).ConfigureAwait(false);
                return Encoding.UTF8.GetString(data.ToArray());
            }
        }
        internal async Task<Release> Check(CancellationToken token)
        {
            var release=Release.Latest(await Text("https://api.github.com/repos/"+Release.Repository+
                "/releases?per_page=100",4194304,token).ConfigureAwait(false));
            if(release==null)throw new InvalidDataException("Nenhuma versão estável confirmada.");
            return release;
        }
        internal async Task<string> Download(Release release,Recovery recovery,Action<double> progress,CancellationToken token)
        {
            if(!release.Compatible || release.BaseUrl!=Release.History+"/download/v"+release.Version+"/")
                throw new InvalidDataException("Pacote incompatível.");
            recovery.CheckInstall();
            recovery.Space(release.Size+Recovery.Limit);
            string sums=await Text(release.BaseUrl+Release.Checks,131072,token).ConfigureAwait(false);
            var matches=Regex.Matches(sums,@"(?im)^([a-f0-9]{64})[ \t]+\*?Vitra-Update-x64\.zip[ \t]*\r?$");
            if(matches.Count!=1)throw new InvalidDataException("SHA-256 ausente ou ambíguo.");
            string dir=recovery.NewStage();
            string zip=Path.Combine(dir,"download.tmp");
            try
            {
                using(var file=new FileStream(zip,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    await Read(release.BaseUrl+Release.Package,file,release.Size,token,progress).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                string binary=Path.Combine(dir,"candidate.bin");
                string digest;
                using(var archive=ZipFile.OpenRead(zip))
                {
                    if(!string.Equals(Recovery.Hash(zip),matches[0].Groups[1].Value,StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("SHA-256 incorreto. Pacote recusado.");
                    var meta=archive.GetEntry("compatibility.txt");
                    var item=archive.GetEntry("Vitra.exe");
                    if(archive.Entries.Count!=2 || meta==null || item==null || meta.Length>512 ||
                       item.Length>Recovery.Limit)throw new InvalidDataException("Conteúdo do pacote inválido.");
                    using(var reader=new StreamReader(meta.Open()))
                    {
                        var line=new char[513];
                        if(new string(line,0,reader.ReadBlock(line,0,line.Length)).Trim()!=recovery.Contract(release.Version))
                            throw new InvalidDataException("Versão, arquitetura, configuração ou dados incompatíveis.");
                    }
                    using(var input=item.Open())
                    using(var output=new FileStream(binary,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
                    {
                        var buffer=new byte[81920];int n;
                        while((n=input.Read(buffer,0,buffer.Length))>0)
                        {
                            if(output.Length+n>item.Length)throw new InvalidDataException("Executável inválido.");
                            output.Write(buffer,0,n);
                        }
                        if(output.Length!=item.Length)throw new InvalidDataException("Executável incompleto.");
                        output.Position=0;
                        using(var sha=System.Security.Cryptography.SHA256.Create())
                            digest=BitConverter.ToString(sha.ComputeHash(output)).Replace("-","");
                    }
                }
                if(Recovery.VersionOf(binary)!=release.Version || release.Version<=Recovery.VersionOf(recovery.Exe))
                    throw new InvalidDataException("Versão do executável inválida.");
                return recovery.Prepare(dir,false,digest);
            }
            finally{if(File.Exists(zip))File.Delete(zip);}
        }
    }
}
