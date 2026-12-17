using System;
using System.IO;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Globalization;
using System.Collections.Generic;

namespace SoundFlow
{
    public abstract class Observable : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        protected void Notify([CallerMemberName] string name = "")
        {
            var handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(name));
        }
        protected bool Change<T>(ref T field, T value, [CallerMemberName] string name = "")
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            Notify(name);
            return true;
        }
    }

    public sealed class Command : ICommand
    {
        readonly Func<object, Task> action;
        readonly Action<Exception> error;
        readonly Func<bool> can;
        public Command(Func<object, Task> execute, Action<Exception> onError, Func<bool> enabled = null)
        {
            action = execute; error = onError; can = enabled;
        }
        public bool CanExecute(object parameter) { return can == null || can(); }
        public async void Execute(object parameter)
        {
            if (!CanExecute(parameter)) return;
            try { await action(parameter); }
            catch (OperationCanceledException) { }
            catch (Exception ex) { error(ex); }
        }
        public event EventHandler CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }
    }

    public static class Paths
    {
        public static string Root = File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "portable.flag"))
            ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Dados")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SoundFlow");
        public static string Sub(string name) { return Directory.CreateDirectory(Path.Combine(Root, name)).FullName; }
        public static string DefaultMusic()
        {
            string preferred = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Music");
            if (Directory.Exists(preferred)) return preferred;
            var music = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic, Environment.SpecialFolderOption.DoNotVerify);
            return string.IsNullOrWhiteSpace(music) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Music") : music;
        }
        public static string Short(string value, int count)
        {
            if (value.Length <= count) return value;
            return value.Substring(0, char.IsHighSurrogate(value[count-1]) ? count-1 : count);
        }
        public static string Clean(string name, int limit = 105)
        {
            var text = Regex.Replace(name ?? "", @"[\x00-\x1f<>:""/\\|?*]", "_").Trim(' ', '.');
            text = Short(text, limit).TrimEnd(' ', '.');
            if (text.Length == 0) return "Sem título";
            if (Regex.IsMatch(text, @"^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]) *(\.|$)", RegexOptions.IgnoreCase)) text = "_" + text;
            return text;
        }
        public static string Url(string value)
        {
            Uri uri;
            string s = (value ?? "").Trim();
            if (s.Length > 8192 || Regex.IsMatch(s, @"[\s""\\\x00-\x1f]") || !Uri.TryCreate(s, UriKind.Absolute, out uri)
                || (uri.Scheme != "http" && uri.Scheme != "https") || uri.Host.Length == 0 || uri.UserInfo.Length > 0)
                throw new ArgumentException("Use um link http ou https válido, sem usuário nem senha.");
            return uri.AbsoluteUri;
        }
        public static string Redact(string text)
        {
            return Regex.Replace(text ?? "", @"(?i)https?://[^\s]+", "[link]");
        }
        static readonly object locker = new object();
        public static void Log(Exception ex)
        {
            try
            {
                lock (locker)
                {
                    string file = Path.Combine(Sub("Logs"), "soundflow.log");
                    if (File.Exists(file) && new FileInfo(file).Length > 2000000) File.WriteAllText(file, "");
                    File.AppendAllText(file, DateTime.Now.ToString("s") + " " + Redact(ex.ToString()) + Environment.NewLine);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        public static void RemoveTemp(string file)
        {
            try { if (file != null && File.Exists(file)) File.Delete(file); } catch (Exception ex) { Log(ex); }
        }
        public static string Hash(string text)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "");
        }
    }
    public static class Display
    {
        public static string Clock(double seconds)
        {
            if (seconds < 0 || double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds > 100000000) return "—";
            var t = TimeSpan.FromSeconds(seconds);
            return (t.TotalHours >= 1 ? ((int)t.TotalHours) + ":" + t.Minutes.ToString("00") : t.Minutes.ToString()) + ":" + t.Seconds.ToString("00");
        }
        public static string Bytes(double bytes)
        {
            if (bytes <= 0) return "";
            if (bytes < 1048576) return (bytes / 1024).ToString("0.#") + " KB";
            if (bytes < 1073741824) return (bytes / 1048576).ToString("0.#") + " MB";
            return (bytes / 1073741824).ToString("0.##") + " GB";
        }
        public static double Number(string s)
        {
            double n;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out n) && !double.IsInfinity(n) && !double.IsNaN(n) ? n : 0;
        }
    }
}
