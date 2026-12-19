using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SoundFlow
{
    public interface IRunner
    {
        Task<string> Run(string executable, IEnumerable<string> arguments, CancellationToken token, Action<string> onLine = null, string working = null);
    }

    public sealed class Processes : IRunner
    {
        // Framework 4.8 exposes only Arguments. Encode each argv item by the Win32 quoting rules.
        public static string Quote(string value)
        {
            if (value == null || value.Contains('\0')) throw new ArgumentException("Argumento inválido.");
            var s = new StringBuilder("\"");
            int slashes = 0;
            foreach (char ch in value)
            {
                if (ch == '\\') { slashes++; continue; }
                if (ch == '"') s.Append('\\', slashes + 1);
                s.Append('\\', slashes).Append(ch);
                slashes = 0;
            }
            return s.Append('\\', slashes * 2).Append('"').ToString();
        }

        [DllImport("kernel32.dll")] static extern IntPtr CreateJobObject(IntPtr attr, string name);
        [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll")] static extern bool TerminateJobObject(IntPtr job, uint code);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

        public Task<string> Run(string executable, IEnumerable<string> arguments, CancellationToken token, Action<string> onLine = null, string working = null)
        {
            if (string.IsNullOrEmpty(executable) || !File.Exists(executable))
                throw new FileNotFoundException("Ferramenta ausente. Abra Configurações para instalar.");
            var start = new ProcessStartInfo {
                FileName = Path.GetFullPath(executable), Arguments = string.Join(" ", arguments.Select(Quote)),
                WorkingDirectory = working ?? Paths.Root, CreateNoWindow = true, UseShellExecute = false,
                RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            return Task.Run(() =>
            {
                token.ThrowIfCancellationRequested();
                var output = new StringBuilder();
                var errors = new StringBuilder();
                using (var proc = new Process { StartInfo = start })
                {
                    proc.OutputDataReceived += (s, e) => {
                        if (e.Data == null) return;
                        if (onLine == null) output.AppendLine(e.Data);
                        else { try { onLine(e.Data); } catch (Exception ex) { Paths.Log(ex); } }
                    };
                    proc.ErrorDataReceived += (s, e) => {
                        if (e.Data == null) return;
                        if (errors.Length > 12000) errors.Clear();
                        errors.AppendLine(e.Data);
                    };
                    var job = CreateJobObject(IntPtr.Zero, null);
                    try
                    {
                        proc.Start();
                        bool assigned = job != IntPtr.Zero && AssignProcessToJobObject(job, proc.Handle);
                        proc.StandardInput.Close();
                        proc.BeginOutputReadLine();
                        proc.BeginErrorReadLine();
                        using (token.Register(() =>
                        {
                            try
                            {
                                if (assigned && TerminateJobObject(job, 1)) return;
                                if (!proc.HasExited) proc.Kill();
                            }
                            catch (Exception ex) { Paths.Log(ex); }
                        }))
                        {
                            proc.WaitForExit();
                            token.ThrowIfCancellationRequested();
                        }
                        if (proc.ExitCode != 0)
                        {
                            string msg = Paths.Redact(errors.ToString().Trim());
                            int last = msg.LastIndexOf("ERROR:", StringComparison.Ordinal);
                            if (last >= 0) msg = msg.Substring(last);
                            if (msg.Length > 800) msg = msg.Substring(msg.Length - 800);
                            var failure=new IOException(Path.GetFileNameWithoutExtension(executable) + " · " + (msg.Length > 0 ? msg : "código " + proc.ExitCode));
                            failure.Data["ExitCode"]=proc.ExitCode;
                            throw failure;
                        }
                        return output.ToString().Trim();
                    }
                    finally { if (job != IntPtr.Zero) CloseHandle(job); }
                }
            }, token);
        }
    }
}
