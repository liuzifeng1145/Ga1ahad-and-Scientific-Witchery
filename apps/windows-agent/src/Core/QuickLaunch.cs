using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace GASW.Core
{
    /// <summary>
    /// User-defined quick-launch shortcuts. The list starts empty; every entry is
    /// explicitly added and removed by the user, so uninstalling an app never
    /// breaks unrelated shortcuts.
    /// </summary>
    internal static class QuickLaunch
    {
        static Config _cfg;

        public static void Attach(Config cfg) { _cfg = cfg; }

        public static List<Dictionary<string, object>> List()
        {
            var result = new List<Dictionary<string, object>>();
            if (_cfg == null) return result;
            foreach (var item in _cfg.QuickLaunch)
                result.Add(Json.O("id", item.Id, "name", item.Name, "path", item.Path));
            return result;
        }

        public static string Add(string name, string path, out string id)
        {
            id = null;
            if (_cfg == null) return "not_ready";
            string n = (name ?? "").Trim();
            string p = (path ?? "").Trim().Trim('"');
            if (n.Length < 1 || n.Length > 40) return "bad_name";
            if (p.Length < 3) return "bad_path";
            try
            {
                if (!File.Exists(p)) return "not_found";
                if (_cfg.QuickLaunch.Exists(x => string.Equals(x.Path, p, StringComparison.OrdinalIgnoreCase))) return "duplicate";
                var item = new QuickLaunchItem { Name = n, Path = p };
                _cfg.QuickLaunch.Add(item);
                _cfg.Save();
                id = item.Id;
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        public static string Remove(string id)
        {
            if (_cfg == null) return "not_ready";
            int removed = _cfg.QuickLaunch.RemoveAll(x => x.Id == id);
            if (removed == 0) return "not_found";
            _cfg.Save();
            return null;
        }

        public static string Launch(string id)
        {
            if (_cfg == null) return "not_ready";
            var item = _cfg.QuickLaunch.Find(x => x.Id == id || string.Equals(x.Name, id, StringComparison.OrdinalIgnoreCase));
            if (item == null) return "unknown_target";
            try
            {
                Process.Start(new ProcessStartInfo(item.Path) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(item.Path) ?? "" });
                Log.Info("quick launch: " + item.Name);
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }
    }
}
