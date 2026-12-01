using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace Excalibur.Core
{
    public static class Util
    {
        public static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern ulong GetTickCount64();

        /// <summary>Machine uptime since the last boot (works past the 24.8 day int wrap).</summary>
        public static TimeSpan Uptime
        {
            get
            {
                try { return TimeSpan.FromMilliseconds(GetTickCount64()); }
                catch { return TimeSpan.FromMilliseconds(Environment.TickCount); }
            }
        }

        public static double Now() => (DateTime.UtcNow - Epoch).TotalSeconds;

        public static long NowMs() => (long)(Now() * 1000);

        public static string Sha1Base64(string text)
        {
            using (var sha = SHA1.Create())
            {
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(text)));
            }
        }

        public static string RandomHex(int bytes)
        {
            var buf = new byte[bytes];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(buf);
            var sb = new StringBuilder(bytes * 2);
            foreach (byte b in buf) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        public static string RandomDigits(int count)
        {
            var sb = new StringBuilder(count);
            using (var rng = RandomNumberGenerator.Create())
            {
                var buf = new byte[count];
                for (int i = 0; i < count; i++)
                {
                    rng.GetBytes(buf);
                    sb.Append((char)('0' + (buf[i] % 10)));
                }
            }
            return sb.ToString();
        }

        public static void AtomicWrite(string path, string content)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content, new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        public static string ReadOrNull(string path)
        {
            try { return File.Exists(path) ? File.ReadAllText(path) : null; }
            catch { return null; }
        }

        public static string HumanBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            double v = bytes; string[] u = { "KB", "MB", "GB", "TB" };
            int i = -1;
            while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
            return v.ToString(v >= 100 ? "0" : "0.0", CultureInfo.InvariantCulture) + " " + u[i];
        }

        public static string Slug(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            bool dash = false;
            foreach (char c in s.ToLowerInvariant())
            {
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) { sb.Append(c); dash = false; }
                else if (!dash && sb.Length > 0) { sb.Append('.'); dash = true; }
            }
            return sb.ToString().Trim('.');
        }

        public static string CleanName(string s)
        {
            if (s == null) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (char.IsControl(c)) continue;
                sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        public static string GetRegistryString(RegistryKey root, string path, string name)
        {
            try
            {
                using (var key = root.OpenSubKey(path))
                {
                    return key?.GetValue(name) as string;
                }
            }
            catch { return null; }
        }

        public static object GetRegistryValue(RegistryKey root, string path, string name)
        {
            try
            {
                using (var key = root.OpenSubKey(path))
                {
                    return key?.GetValue(name);
                }
            }
            catch { return null; }
        }

        public static string Env(string name, string fallback = null)
        {
            string v = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrEmpty(v) ? fallback : v;
        }
    }

    public enum LogLevel { Debug = 0, Info = 1, Warn = 2, Error = 3 }

    public static class Log
    {
        static readonly object Gate = new object();
        static string _path;
        static LogLevel _min = LogLevel.Info;

        public static void Init(string dir, LogLevel min, bool echo)
        {
            _min = min;
            _echo = echo;
            try
            {
                Directory.CreateDirectory(dir);
                _path = Path.Combine(dir, "agent.log");
                if (File.Exists(_path) && new FileInfo(_path).Length > 2 * 1024 * 1024)
                {
                    string old = Path.Combine(dir, "agent.1.log");
                    if (File.Exists(old)) File.Delete(old);
                    File.Move(_path, old);
                }
            }
            catch { }
        }

        static bool _echo;

        public static void Debug(string msg) => Write(LogLevel.Debug, msg);
        public static void Info(string msg) => Write(LogLevel.Info, msg);
        public static void Warn(string msg) => Write(LogLevel.Warn, msg);
        public static void Error(string msg) => Write(LogLevel.Error, msg);
        public static void Error(string msg, Exception ex) => Write(LogLevel.Error, msg + " :: " + ex.GetType().Name + ": " + ex.Message + Environment.NewLine + ex.StackTrace);

        static void Write(LogLevel level, string msg)
        {
            if (level < _min) return;
            string line = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " +
                          level.ToString().ToUpperInvariant().PadRight(5) + " " + msg;
            lock (Gate)
            {
                if (_echo)
                {
                    try { Console.WriteLine(line); } catch { }
                    Debug2(line);
                }
                if (_path != null)
                {
                    try { File.AppendAllText(_path, DateTime.Now.ToString("yyyy-MM-dd ", CultureInfo.InvariantCulture) + line + Environment.NewLine); }
                    catch { }
                }
            }
        }

        [Conditional("DEBUG")]
        static void Debug2(string line) { }
    }
}
