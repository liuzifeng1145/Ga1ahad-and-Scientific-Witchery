using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using GASW.Sensors;

namespace GASW.Core
{
    /// <summary>
    /// Online update source: the public Gitee release feed. No token is needed
    /// for a public repository; assets are the normal Gitee download URLs.
    /// </summary>
    public static class UpdateService
    {
        const string Api = "https://gitee.com/api/v5/repos/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases?per_page=20";
        const string ReleasePage = "https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases";
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        static Dictionary<string, object> _cache;
        static DateTime _cacheAt = DateTime.MinValue;

        public static Dictionary<string, object> Check()
        {
            if (_cache != null && (DateTime.UtcNow - _cacheAt).TotalSeconds < 300) return _cache;
            var result = new Dictionary<string, object>
            {
                { "ok", true },
                { "source", "gitee" },
                { "current", SensorHub.AgentVersion },
                { "available", false },
                { "releaseUrl", ReleasePage },
            };
            try
            {
                string text;
                using (var response = Http.GetAsync(Api).GetAwaiter().GetResult())
                {
                    text = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    if (!response.IsSuccessStatusCode)
                        throw new InvalidOperationException("Gitee HTTP " + (int)response.StatusCode);
                }
                var list = Json.Parse(text) as List<object>;
                if (list == null) throw new InvalidOperationException("Gitee release feed is not a list");
                foreach (var item in list)
                {
                    var release = item as Dictionary<string, object>;
                    if (release == null) continue;
                    string tag = Str(release, "tag_name");
                    string name = Str(release, "name");
                    var assets = release.ContainsKey("assets") ? release["assets"] as List<object> : null;
                    string download = null, assetName = null;
                    if (assets != null)
                    {
                        foreach (var a in assets)
                        {
                            var asset = a as Dictionary<string, object>;
                            if (asset == null) continue;
                            string an = Str(asset, "name");
                            if (an.StartsWith("GASW-Setup-", StringComparison.OrdinalIgnoreCase)
                                && an.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                            {
                                assetName = an;
                                download = Str(asset, "browser_download_url");
                                break;
                            }
                        }
                    }
                    if (string.IsNullOrEmpty(download)) continue;
                    string latest = Normalize(tag);
                    result["latest"] = latest;
                    result["tag"] = tag;
                    result["name"] = name;
                    result["notes"] = Str(release, "body");
                    result["downloadUrl"] = download;
                    result["asset"] = assetName;
                    result["releaseUrl"] = string.IsNullOrEmpty(Str(release, "html_url")) ? ReleasePage : Str(release, "html_url");
                    result["available"] = IsNewer(latest, SensorHub.AgentVersion);
                    break;
                }
            }
            catch (Exception ex)
            {
                result["ok"] = false;
                result["error"] = ex.Message;
            }
            _cache = result;
            _cacheAt = DateTime.UtcNow;
            return result;
        }

        public static Dictionary<string, object> Install()
        {
            var info = Check();
            if (!(info["available"] is bool) || !(bool)info["available"])
                return Json.O("ok", false, "error", "当前已是最新版本");
            string url = Convert.ToString(info["downloadUrl"]);
            if (string.IsNullOrEmpty(url)) return Json.O("ok", false, "error", "没有可下载的安装包");
            try
            {
                string dir = Path.Combine(Path.GetTempPath(), "GASW-update");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, Convert.ToString(info["asset"]));
                if (!File.Exists(file) || new FileInfo(file).Length < 1024L)
                {
                    byte[] bytes = Http.GetByteArrayAsync(url).GetAwaiter().GetResult();
                    if (bytes.Length < 1024) throw new InvalidOperationException("下载文件为空");
                    File.WriteAllBytes(file, bytes);
                }
                Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
                return Json.O("ok", true, "started", true, "file", file, "version", info["latest"]);
            }
            catch (Exception ex)
            {
                return Json.O("ok", false, "error", ex.Message);
            }
        }

        static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            return d != null && d.TryGetValue(key, out v) && v != null ? Convert.ToString(v) : "";
        }

        static string Normalize(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return "";
            return tag.Trim().TrimStart('v', 'V');
        }

        static bool IsNewer(string latest, string current)
        {
            if (string.IsNullOrEmpty(latest) || string.IsNullOrEmpty(current)) return false;
            var a = Numbers(latest);
            var b = Numbers(current);
            for (int i = 0; i < Math.Max(a.Count, b.Count); i++)
            {
                int av = i < a.Count ? a[i] : 0;
                int bv = i < b.Count ? b[i] : 0;
                if (av != bv) return av > bv;
            }
            bool aDev = latest.IndexOf("dev", StringComparison.OrdinalIgnoreCase) >= 0;
            bool bDev = current.IndexOf("dev", StringComparison.OrdinalIgnoreCase) >= 0;
            if (aDev != bDev) return !aDev;
            return string.Compare(latest, current, StringComparison.OrdinalIgnoreCase) > 0;
        }

        static List<int> Numbers(string s)
        {
            var result = new List<int>();
            int i = 0;
            while (i < s.Length)
            {
                while (i < s.Length && !char.IsDigit(s[i])) i++;
                int start = i;
                while (i < s.Length && char.IsDigit(s[i])) i++;
                if (i > start) result.Add(int.Parse(s.Substring(start, i - start)));
            }
            return result;
        }
    }
}
